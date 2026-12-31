using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>The game menu: a file box on the shelf for every save, the one you've picked lying in front of it, and a slip to file
/// the game you're in.</summary>
public partial class PlayerDeskPanel {
	private string pickedSave;
	private LineEdit saveNameBox;

	private void PageSaves(PlayerDesk desk) {
		if (pageStain != null) pageStain.Modulate = Colors.Transparent;   // it fell across the save slip
		var top = new HBoxContainer();
		top.AddThemeConstantOverride("separation", 12);
		content.AddChild(top);
		var back = Primary("RESUME");
		back.CustomMinimumSize = new Vector2(170, 40);
		back.TooltipText = "Escape does the same.";
		back.Pressed += ClosePanel;
		top.AddChild(back);
		if (desk.HasLabel && !desk.IsGameOver) {
			var fresh = Btn("NEW SAVE");
			fresh.CustomMinimumSize = new Vector2(150, 40);
			fresh.TooltipText = "Name a new save and file this game in it.";
			fresh.Pressed += () => { contentScroll.ScrollVertical = 0; saveNameBox?.GrabFocus(); };
			top.AddChild(fresh);
		}
		var exit = Btn("EXIT GAME");
		exit.CustomMinimumSize = new Vector2(140, 40);
		exit.Pressed += () => {
			var confirm = PaperModal.Open(this, "EXIT GAME?", 540);
			confirm.AddText("Exit to the desktop? Your progress will be saved to an autosave slot.");
			confirm.AddButton("STAY HERE", null);
			confirm.AddButton("EXIT GAME", () => {
				if (UIManager.Instance is { } ui)
					ui.RunWithDeskProgress("SAVING…", "Autosaving before exit.", () => {
						PlayerDesk.Instance?.AutosaveOnExit();
						GetTree().Quit();
					});
				else {
					PlayerDesk.Instance?.AutosaveOnExit();
					GetTree().Quit();
				}
			}, PaperModal.ButtonKind.Danger);
		};
		top.AddChild(exit);

		// The slot you are playing on first, then the rolling autosaves, then everything else newest-first.
		string current = SaveGameService.CurrentSlot;
		var saves = SaveGameService.ListSaves()
			.OrderBy(info => info.Slot == current ? 0 : SaveGameService.IsAutosaveSlot(info.Slot) ? 1 : 2)
			.ThenByDescending(info => info.SavedAtUtc).ToList();
		if (saves.All(s => s.Slot != pickedSave)) pickedSave = saves.Count > 0 ? saves[0].Slot : null;

		var front = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		front.AddThemeConstantOverride("separation", 22);
		content.AddChild(front);
		VBoxContainer Side(float share) {
			var side = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = share };
			front.AddChild(side);
			return side;
		}
		var cover = Side(1.7f);
		WriteOn(Side(1f), () => SaveSlip(desk));
		void ShowCover() {
			foreach (Node old in cover.GetChildren()) { cover.RemoveChild(old); old.QueueFree(); }
			WriteOn(cover, () => {
				if (pickedSave == null) SmallPrint("The shelf is empty. A game you save is kept here.");
				else FileCover(saves.First(s => s.Slot == pickedSave));
			});
		}
		ShowCover();
		if (saves.Count == 0) return;

		var shelf = new PanelContainer { Name = "FileShelf", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		shelf.AddThemeStyleboxOverride("panel", VaultShelving.Bay(wood: true));
		content.AddChild(shelf);
		float room = contentScroll.Size.X > 400 ? contentScroll.Size.X - 80 : 900;
		var rows = new GridContainer { Columns = Mathf.Max(6, Mathf.FloorToInt((room + 3) / (FileSpine.Wide + 3))) };
		rows.AddThemeConstantOverride("h_separation", 3);
		rows.AddThemeConstantOverride("v_separation", 30);
		shelf.AddChild(rows);
		VaultShelving.Shelves(rows, wood: true);
		foreach (var info in saves) {
			var spine = new FileSpine { Name = "Save_" + rows.GetChildCount(), Picked = info.Slot == pickedSave }.Set(info);
			spine.SetMeta("save", info.Slot);
			// Picking one up only turns the cover: reading the whole shelf off the disk again would be slow.
			spine.Pressed += () => {
				pickedSave = info.Slot;
				foreach (var other in rows.GetChildren().OfType<FileSpine>()) other.Picked = other == spine;
				ShowCover();
				contentScroll.ScrollVertical = 0;
			};
			rows.AddChild(spine);
		}
	}

	private void FileCover(SaveGameService.SaveInfo info) {
		string slot = info.Slot;
		bool auto = SaveGameService.IsAutosaveSlot(slot);
		OnPaper(FileCoverStyle.Make(auto ? new Color("a39a83") : info.Brand.Pair.Ground), () => {
			var head = new HBoxContainer();
			head.AddThemeConstantOverride("separation", 18);
			content.AddChild(head);
			head.AddChild(new LabelCrest().Set(info.Brand, info.LabelName, 78));
			var names = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
			names.AddThemeConstantOverride("separation", 0);
			head.AddChild(names);
			WriteOn(names, () => {
				if (slot == SaveGameService.CurrentSlot || auto) SlipHead(auto ? "AUTOSAVE" : "YOU'RE PLAYING THIS ONE", Heard);
				Line(info.Brand.DisplayName(info.LabelName), 28, PaperTheme.Lettering(info.Brand.Lettering), info.Brand.Pair.Ink);
			});
			SlipRule();
			TermLine("SAVED AS", slot);
			TermLine("IN THE GAME", info.InGameDate.ToHeadlineString());
			TermLine("SAVED ON", info.SavedAtUtc.ToLocalTime().ToString("MMM d, yyyy, h:mm tt", System.Globalization.CultureInfo.InvariantCulture));
			var row = FootButtons();
			var load = Primary("LOAD");
			load.CustomMinimumSize = new Vector2(150, 40);
			load.Pressed += () => {
				bool ok = SaveGameService.Load(slot, out string message); Say(message, ok);
				if (ok) { UIManager.Instance?.OnClick_CloseAll(); ClosePanel(); } else Refresh();
			};
			row.AddChild(load);
			if (!auto && PlayerDesk.Instance is { HasLabel: true, IsGameOver: false }) {
				var over = Btn("SAVE OVER IT");
				over.CustomMinimumSize = new Vector2(150, 40);
				over.TooltipText = "File the game you're in under this name, after asking.";
				over.Pressed += () => SaveUnder(slot);
				row.AddChild(over);
			}
			var delete = Btn("DELETE");
			delete.CustomMinimumSize = new Vector2(120, 40);
			delete.Pressed += () => {
				var confirm = PaperModal.Open(this, "DELETE THIS SAVE?", 520);
				confirm.AddText($"Permanently delete the save \"{slot}\"? This can't be undone.");
				confirm.AddButton("KEEP IT", null);
				confirm.AddButton("DELETE IT", () => {
					bool deleted = SaveGameService.Delete(slot);
					Say(deleted ? $"Deleted \"{slot}\"." : $"Couldn't delete \"{slot}\".", deleted);
					Refresh();
				}, PaperModal.ButtonKind.Danger);
			};
			row.AddChild(delete);
		}, 7).Name = "FileCover";
	}

	/// <summary>A name nothing on the shelf has yet: the label and the month, numbered if need be.</summary>
	private static string FreshSaveName(PlayerDesk desk) {
		var date = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		string label = new string(desk.Label.labelName.Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '\'').ToArray()).Trim();
		string stem = $"{label[..Math.Min(label.Length, 32)].Trim()} {date.ShortMonthName} {date.year}".Trim();
		string name = stem;
		for (int i = 2; SaveGameService.HasSave(name); i++) name = $"{stem} ({i})";
		return name;
	}

	/// <summary>Writes <paramref name="slot"/>, asking first if there is already a save of that name.</summary>
	private void SaveUnder(string slot) {
		if (!SaveGameService.IsValidSlotName(slot, out string reason)) { Say(reason, false); return; }
		void Write() {
			bool ok = SaveGameService.Save(slot, out string message);
			Say(message, ok);
			if (ok) pickedSave = slot;
			Refresh();
		}
		if (!SaveGameService.HasSave(slot)) { Write(); return; }
		var overwrite = PaperModal.Open(this, "REPLACE THIS SAVE?", 560);
		overwrite.AddText($"A save named \"{slot}\" already exists. Replace it with the current label and date?");
		overwrite.AddButton("KEEP THE OLD SAVE", null);
		overwrite.AddButton("REPLACE IT", Write, PaperModal.ButtonKind.Primary);
	}

	private void SaveSlip(PlayerDesk desk) => OnPaper(Slip("f4efda", x: 20, y: 16), () => {
		SlipHead("NEW SAVE", CardPrint);
		if (!desk.HasLabel || desk.IsGameOver) {
			Line(desk.IsGameOver ? "The label has folded. You can only load from here." : "Open a label before you can save.", 16);
			return;
		}
		Line(desk.Label.labelName, 18, PaperTheme.Elite);
		Line((TimeManager.Instance?.CurrentDate ?? GameDate.StartDate).ToHeadlineString());
		SlipRule();
		Line("Type a name for it:", 16);
		var name = new LineEdit { Name = "SaveName", PlaceholderText = "Name this save", Text = FreshSaveName(desk), MaxLength = 48,
			SelectAllOnFocus = true, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 42) };
		foreach (string state in new[] { "normal", "focus" }) name.AddThemeStyleboxOverride(state, new StyleBoxFlat {
			BgColor = new Color("fffdf4"), BorderColor = state == "focus" ? Rust : new Color(Ink, .75f),
			BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
			ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 4, ContentMarginBottom = 4 });
		name.AddThemeFontOverride("font", PaperTheme.Typed);
		name.AddThemeFontSizeOverride("font_size", 18);
		name.AddThemeColorOverride("font_color", Ink);
		content.AddChild(name);
		var save = Primary("SAVE AS A NEW FILE");
		save.Name = "SaveButton";
		save.CustomMinimumSize = new Vector2(0, 44);
		save.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		void Relabel() => save.Text = SaveGameService.HasSave(name.Text.Trim()) ? "REPLACE THAT SAVE" : "SAVE AS A NEW FILE";
		name.TextChanged += _ => Relabel();
		name.TextSubmitted += _ => SaveUnder(name.Text.Trim());
		save.Pressed += () => SaveUnder(name.Text.Trim());
		content.AddChild(save);
		Relabel();
		saveNameBox = name;
	}, 6);
}
