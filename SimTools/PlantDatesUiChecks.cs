using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// The plant's papers on the real desk: the Catalog card carries the test pressing and the call to the plant, the sample is
/// played and rejected through its sheet, and a run that slipped untold reads late until the owner rings.
///   --path . --resolution 1600x902 SimTools/PlantDatesUiChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// Screenshots go to SimLogs/plant-dates-*.png when not headless. Prints PLANT_DATES_UI_CHECKS_PASS / _FAIL.
/// </summary>
public partial class PlantDatesUiChecks : Node {
	private int checks;
	private IEnumerable<Node> Nodes(Node root) {
		if (root.IsQueuedForDeletion()) yield break;
		yield return root;
		foreach (Node child in root.GetChildren()) foreach (var node in Nodes(child)) yield return node;
	}
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }
	private static string TextOf(Node n) => n switch { Label l => l.Text, RichTextLabel r => r.Text, Button b => b.Text, _ => null };
	private bool Shows(string text) => Nodes(GetTree().Root).OfType<CanvasItem>().Any(c => c.IsVisibleInTree() && TextOf(c)?.Contains(text, StringComparison.Ordinal) == true);
	private async Task Frame() {
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		await ToSignal(GetTree().CreateTimer(0.05), Timer.SignalName.Timeout);
		if (GetTree().Root.FindChild("MorningPaper", true, false) is CanvasItem paper) paper.Visible = false;
	}
	private async Task Press(string text) {
		var button = Nodes(GetTree().Root).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && !b.Disabled && b.Text.Contains(text, StringComparison.Ordinal));
		Check(button != null, $"there is a live \"{text}\" button");
		button.EmitSignal(BaseButton.SignalName.Pressed);
		await Frame();
	}
	private async Task OpenRow(string recordId) {
		var row = Nodes(GetTree().Root).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && b.HasMeta("record_id") && b.GetMeta("record_id").AsString() == recordId);
		Check(row != null, "the record is in the Catalog's log");
		row.EmitSignal(BaseButton.SignalName.Pressed);
		await Frame();
	}
	private async Task Screenshot(string name, string scrollTo = null) {
		if (DisplayServer.GetName() == "headless") return;
		if (scrollTo != null && Nodes(GetTree().Root).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && b.Text.Contains(scrollTo)) is { } target)
			for (Node n = target; n != null; n = n.GetParent()) if (n is ScrollContainer scroll) { scroll.EnsureControlVisible(target); break; }
		await ToSignal(GetTree().CreateTimer(0.6), Timer.SignalName.Timeout);
		await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
		GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://SimLogs/plant-dates-" + name + ".png"));
	}

	public override async void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			await Frame();
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			Check(desk.FoundLabel("Plant Papers", "detroit", out string message), message);
			desk.DismissLienMorning();
			AddChild(GD.Load<PackedScene>("res://MainMenu.tscn").Instantiate());
			await Frame();
			var panel = Nodes(this).OfType<PlayerDeskPanel>().Single();
			desk.Label.cashReserves = 1200f;
			while (clock.CurrentDate.DayOfWeek != DayOfWeek.Monday) clock.EndDay();
			clock.RestoreClock(clock.CurrentDate, 10, 0);
			await Frame();
			var today = clock.CurrentDate;

			// Find a title whose sample wavers, then put the sample on the desk this morning.
			string id = Enumerable.Range(0, 400).Select(i => "plant-ui-" + i).First(candidate => desk.TestPressingFaultForChecks(
				new PlayerDesk.PressOrder { RecordId = candidate, Ordered = today, SampleDay = 1 }) == TestPressingFault.OffCentre);
			desk.ClearPressingForChecks();
			var order = desk.PressFirstSingleForChecks(id, 500, 128f, today, today.AddDays(12));
			var act = ArtistManager.Instance.GetAllArtists().First();
			var cut = desk.Planned.Single().Master;
			cut.ArtistId = cut.Record.artistId = act.artistId; cut.Record.artistName = act.stageName;
			order.QueueComplete = today.AddDays(9);
			order.SampleDay = LocalSceneRoomService.Day(today);
			order.SampleBy = LocalSceneRoomService.Day(today) + 8;
			var due = order.Arrives;

			panel.OpenAtTab("CATALOG"); await Frame();
			Check(Shows("Sample here"), "the log says a sample is waiting");
			await OpenRow(id);
			Check(Shows("RING THE PLANT"), "the Catalog card offers a call to the plant");
			await Screenshot("card", "TEST PRESSING");
			await Press("TEST PRESSING");
			Check(Shows("grease pencil") && !Shows("PASS IT"), "the sheet asks for a listen before an answer");
			await Screenshot("sheet");
			await Press("PLAY IT");
			Check(Shows("waver") && Shows("PASS IT") && Shows("MAIL IT BACK"), "after the listen it describes the sound and takes an answer");
			await Screenshot("heard");
			await Press("RING AND REJECT IT");
			Check(order.Arrives == due.AddDays(3) && !Shows("TEST PRESSING ·"), "rejecting it moves the date and clears the paper");

			// The run slips untold, and its day comes.
			order.Arrives = today.AddDays(7); order.SlipDays = 7;
			panel.OpenAtTab("CATALOG"); await Frame();
			Check(Shows("Late"), "the log reads late on the quoted day");
			await OpenRow(id);
			Check(Shows("LATE"), "the card reads late on the quoted day");
			Check(!Shows(order.Arrives.ToHeadlineString()), "nothing on the card gives the real date away");
			await Screenshot("late", "RING THE PLANT");
			await Press("RING THE PLANT");
			Check(order.SlipDays == 0 && Shows(order.Arrives.ToHeadlineString()), "ringing puts the real date on the card");

			// The mail tray: a check, a returned check and a letter; then the bank.
			var shop = desk.StopsInCity("detroit").First(s => s.Kind == PlayerDesk.StopKind.Shop);
			desk.Office.Checks.Add(new MailedCheck { Id = "ui-check", StopId = shop.StopId, From = shop.DisplayName + ", Detroit", Amount = 41.58f, State = MailedCheckState.Here });
			desk.Office.Checks.Add(new MailedCheck { Id = "ui-bad", StopId = shop.StopId, From = shop.DisplayName + ", Detroit", Amount = 12.60f, State = MailedCheckState.Returned, Deposits = 1 });
			var sender = CompetitorManager.Instance.GetAllLabels().First(l => !l.isPlayerOwned && l.IsActive);
			desk.Office.Letters.Add(new MailLetter { From = sender.labelName, LabelId = sender.labelId, Subject = "Pink Pedal Pushers", Text = "about \"Pink Pedal Pushers\": offer.",
				ArrivesDay = LocalSceneRoomService.Day(today), Body = new() { "Thank you for sending us \"Pink Pedal Pushers\". We have played it.", "I hear a record.",
				"We would lease the master for $400, against a royalty of 5%. Or we would buy the master outright for $750.",
				"This stands until Jan 25, 1960. Call this office if you want to go ahead." } });
			panel.OpenAtTab("OFFICE"); await Frame();
			await Press("THE MAIL");
			Check(Shows("$41.58") && Shows("Forty-one and 58/100") && Shows("The bank sent it back.") && Shows("A letter from " + sender.labelName), "the tray holds the check, the bad one and the letter");
			await Screenshot("mail");
			await Press("OPEN IT");
			Check(Shows("Gentlemen:") && Shows("I hear a record.") && Shows("Very truly yours,"), "the letter opens as a letter");
			await Screenshot("letter");
			await Press("PUT IT IN THE FILE");
			await Press("THE MAIL");
			await Press("PUT IT ON THEIR ACCOUNT");
			Check(!Shows("The bank sent it back.") && shop.OpenBalance >= 12.6f, "the bad check goes back on the account");
			await Press("BANK IT");
			Check(desk.ChecksAtBank > 41f && !Shows("THE MAIL"), "the check is at the bank and the tray is empty");
			GD.Print($"PLANT_DATES_UI_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception ex) {
			GD.PrintErr($"PLANT_DATES_UI_CHECKS_FAIL after {checks} checks: {ex.Message}\n{ex.StackTrace}");
			GetTree().Quit(1);
		}
	}
}
