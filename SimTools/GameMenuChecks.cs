using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

/// <summary>The game menu's shelf: a file box for every save, picked up, loaded, saved over and thrown out. It writes saves of its
/// own ("Shelf Check …") and clears them away; it touches no others. Prints GAME_MENU_CHECKS_PASS / _FAIL. Add --photos (with a
/// window) for pictures.</summary>
public partial class GameMenuChecks : StaffPagesChecks {
	protected override string Report => "GAME_MENU";
	private const string Mine = "Shelf Check ";

	private List<FileSpine> Spines => Nodes(Page).OfType<FileSpine>().ToList();
	private FileSpine Spine(string slot) => Spines.FirstOrDefault(s => (string)s.GetMeta("save") == slot);
	private async Task Press(BaseButton button) { button.EmitSignal(BaseButton.SignalName.Pressed); await Frame(.3); }
	private Button InModal(string text) => Nodes(GetTree().Root).OfType<PaperModal>().Where(m => !m.IsQueuedForDeletion()).SelectMany(Nodes).OfType<Button>().First(b => b.IsVisibleInTree() && b.Text == text);
	private bool CoverShows(string text) => Nodes(panel.FindChild("FileCover", true, false)).OfType<Label>().Any(l => l.Text.Contains(text, StringComparison.OrdinalIgnoreCase));

	/// <summary>A file the shelf can list but nobody can load: a sidecar and an empty body.</summary>
	private static void Dummy(string slot, string label, GameDate date, int crest, int palette, int lettering, DateTime saved) {
		DirAccess.MakeDirRecursiveAbsolute("user://saves");
		using (var body = FileAccess.Open($"user://saves/{slot}.json", FileAccess.ModeFlags.Write)) body.StoreString("{}");
		using var meta = FileAccess.Open($"user://saves/{slot}.meta", FileAccess.ModeFlags.Write);
		meta.StoreString($"{{\"Version\":38,\"SavedAtUtc\":\"{saved:o}\",\"Year\":{date.year},\"Month\":{date.month},\"Day\":{date.day},\"LabelName\":\"{label}\",\"BrandCrest\":{crest},\"BrandPalette\":{palette},\"BrandLettering\":{lettering},\"BrandMonogram\":\"\"}}");
	}

	protected override async Task Pages(PlayerDesk desk, TimeManager clock, int today) {
		var others = SaveGameService.ListSaves().Select(s => s.Slot).Where(s => !s.StartsWith(Mine)).ToHashSet();
		var office = UIManager.Instance;
		string first = Mine + "one", second = Mine + "two";
		try {
			office.OpenGameMenu();
			await Frame(.4);
			panel = office.GetNode<PlayerDeskPanel>("GameMenu");
			Check(Shows("RESUME") && Shows("EXIT GAME") && Shows("SAVE THIS GAME"), "the menu has its way back, its way out and the save slip");
			if (others.Count == 0) Check(Shows("The shelf is empty."), "with no saves it says so");
			Tidy("Menu, empty"); await Photos("empty-Menu");

			var names = new[] { "Copper Kettle Records", "Skydive Records", "Tex Records Redux", "The Extremely Long Winded Recording Company", "Bob Records", "Alice Records" };
			for (int i = 0; i < 22; i++) Dummy(Mine + (i == 3 ? "the longest name a save is allowed" : "box " + i), names[i % 6], new GameDate(1960 + i % 9, 1 + i % 12, 1 + i), i % 6, i % 5, i % 5, DateTime.UtcNow.AddDays(-2 - i));

			// An autosave of our own only where nobody has any saves to lose.
			if (others.Count == 0) Dummy("Autosave 1", "Skydive Records", new GameDate(1962, 5, 9), 4, 2, 2, DateTime.UtcNow.AddDays(-1));

			// ---- save ---------------------------------------------------------------------------------------------------
			async Task SaveAs(string slot) {
				((LineEdit)panel.FindChild("SaveName", true, false)).Text = slot;
				await Press(Nodes(Page).OfType<Button>().First(b => b.IsVisibleInTree() && b.Text == "SAVE"));
			}
			await SaveAs("no/slashes");
			Check(!SaveGameService.HasSave("no/slashes") && ((Label)typeof(PlayerDeskPanel).GetField("statusLabel", Any).GetValue(panel)).Text.StartsWith("Use letters"), "a name that can't be used is refused, and it says why");
			await SaveAs(first);
			Check(SaveGameService.HasSave(first) && Spine(first)?.Picked == true && CoverShows(first), "a saved game goes on the shelf and lies in front");
			Check(Spines.Count == SaveGameService.ListSaves().Count && Spines.Count(s => s.Picked) == 1, $"there is a box for each of {Spines.Count} saves, and one is out");
			Tidy("Menu"); await Photos("Menu");
			clock.EndDay();
			clock.RestoreClock(clock.CurrentDate, 10);
			var later = clock.CurrentDate;
			await SaveAs(first);
			Check(PaperModal.IsOpen, "saving over a file asks first");
			await Press(InModal("KEEP THE OLD SAVE"));
			Check(SaveGameService.ListSaves().First(s => s.Slot == first).InGameDate != later, "and keeping it changes nothing");
			await SaveAs(second);
			Check(SaveGameService.ListSaves().First(s => s.Slot == second).InGameDate == later && Spine(second).Picked, "a second game gets its own box");

			// ---- pick up, load, throw out -------------------------------------------------------------------------------
			var box = Spine(first);
			string longest = Mine + "the longest name a save is allowed";
			await Press(Spine(longest));
			Check(CoverShows(longest), "a long name is written out in full on the cover");
			Tidy("Long Menu"); await Photos("long-Menu");
			if (others.Count == 0) {
				await Press(Spine("Autosave 1"));
				Check(CoverShows("AUTOSAVE") && (string)Spines[1].GetMeta("save") == "Autosave 1", "an autosave says so and stands after the game you're playing");
				await Photos("auto-Menu");
				SaveGameService.Delete("Autosave 1");
			}
			await Press(box);
			Check(IsInstanceValid(box) && box.Picked && !Spine(second).Picked && CoverShows(first), "picking another box turns the cover without rebuilding the shelf");
			await Press(Nodes(Page).OfType<Button>().First(b => b.IsVisibleInTree() && b.Text == "LOAD"));
			Check(clock.CurrentDate != later && !panel.Visible && SaveGameService.CurrentSlot == first, "loading goes back to that day and closes the menu");
			office.OpenGameMenu();
			await Frame(.4);
			Check((string)Spines[0].GetMeta("save") == first && Spines[0].Picked && CoverShows("YOU'RE PLAYING THIS ONE"), "the game you're playing stands first on the shelf");
			await Press(Spine(second));
			await Press(Nodes(Page).OfType<Button>().First(b => b.IsVisibleInTree() && b.Text == "DELETE"));
			Check(PaperModal.IsOpen && SaveGameService.HasSave(second), "throwing one out asks first");
			await Press(InModal("DELETE IT"));
			Check(!SaveGameService.HasSave(second) && Spine(second) == null && CoverShows(first), "then it's gone, and the first box is out again");
			await Press(Nodes(Page).OfType<Button>().First(b => b.IsVisibleInTree() && b.Text == "RESUME"));
			Check(!panel.Visible, "resume closes the menu");
			Check(others.SetEquals(SaveGameService.ListSaves().Select(s => s.Slot).Where(s => !s.StartsWith(Mine))), "no other save was touched");
		} finally {
			if (others.Count == 0) SaveGameService.Delete("Autosave 1");
			foreach (var save in SaveGameService.ListSaves().Where(s => s.Slot.StartsWith(Mine))) SaveGameService.Delete(save.Slot);
		}
	}
}
