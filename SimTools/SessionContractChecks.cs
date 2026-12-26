using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// The union session contract (SimTools/PeriodPaperworkDirective.md step 4, Systems/PlayerDesk.SessionContract.cs): the scale
/// floor, the leader's double, overtime, signing, leaving it, the local's bill, and union players staying away until it is paid.
///   --path . SimTools/SessionContractChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// </summary>
public partial class SessionContractChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }
	private static bool Near(float a, float b, float by = .02f) => Math.Abs(a - b) < by;
	private IEnumerable<Node> Nodes(Node root) {
		if (root.IsQueuedForDeletion()) yield break;
		yield return root;
		foreach (Node child in root.GetChildren()) foreach (var node in Nodes(child)) yield return node;
	}
	private static string TextOf(Node n) => n switch { Label l => l.Text, RichTextLabel r => r.Text, Button b => b.Text, _ => null };
	private bool Shows(string text) => Nodes(GetTree().Root).OfType<CanvasItem>().Any(c => c.IsVisibleInTree() && TextOf(c)?.Contains(text, StringComparison.Ordinal) == true);
	private async Task Frame() {
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		await ToSignal(GetTree().CreateTimer(0.05), Timer.SignalName.Timeout);
		if (GetTree().Root.FindChild("MorningPaper", true, false) is CanvasItem paper) paper.Visible = false;
	}
	private async Task Press(string text) {
		var button = Nodes(GetTree().Root).OfType<Button>().LastOrDefault(b => b.IsVisibleInTree() && !b.Disabled && b.Text.Contains(text, StringComparison.Ordinal));
		Check(button != null, $"there is a live \"{text}\" button");
		button.EmitSignal(BaseButton.SignalName.Pressed);
		await Frame();
	}
	private async Task Screenshot(string name) {
		if (DisplayServer.GetName() == "headless") return;
		await ToSignal(GetTree().CreateTimer(0.6), Timer.SignalName.Timeout);
		await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
		GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://SimLogs/session-contract-" + name + ".png"));
	}

	public override async void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			await Frame();
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			Check(desk.FoundLabel("Scale Checks", "detroit", out string message), message);
			desk.DismissLienMorning();
			desk.Label.cashReserves = 20000f;
			void At(GameDate day, int minute = 600) => clock.RestoreClock(day, minute / 60, minute % 60);
			void Dawn(GameDate day) { At(day); desk.UnionAtDawnForChecks(day); }
			void Reload() {
				string json = JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions);
				Check(desk.RestoreState(JsonSerializer.Deserialize<PlayerSaveData>(json, SaveGameService.TestJsonOptions), out string why), "reloaded: " + why);
			}

			// The arithmetic (confirmed 1960 AFM 3-hour sideman scale: $51.50).
			float scale = PlayerDesk.UnionScale(1960);
			Check(Near(scale, 51.50f), "scale is $51.50 for three hours in 1960");
			Check(Near(PlayerDesk.UnionScale(1961), 53.50f) && Near(PlayerDesk.UnionScale(1962), 56.00f) && Near(PlayerDesk.UnionScale(1964), 61.00f),
				"AFM scale steps follow 1961 ($53.50), 1962 ($56.00), and 1964 ($61.00)");
			Check(PlayerDesk.SessionOvertimeCalls(180) == 0f && Near(PlayerDesk.SessionOvertimeCalls(181), .25f) && Near(PlayerDesk.SessionOvertimeCalls(211), .5f) &&
				Near(PlayerDesk.SessionOvertimeCalls(300), 1f) && Near(PlayerDesk.SessionOvertimeCalls(360), 1f) && Near(PlayerDesk.SessionOvertimeCalls(361), 1.25f),
				"overtime runs by the half hour at time and a half, and never costs more than a second call");
			var lines = PlayerDesk.SessionContractLines(new[] {
				("Cheap Horn", MusicianRole.Saxophone, .5f, 30f, new List<int> { 60 }),
				("Good Reader", MusicianRole.Bass, .9f, 70f, new List<int> { 240 }),
				("Plain Reader", MusicianRole.Drums, .6f, 51.50f, new List<int> { 240 }) }, 1960);
			SessionContractLine Line(string name) => lines.Single(l => l.Name == name);
			Check(Near(Line("Cheap Horn").Total, 51.50f) && Near(Line("Cheap Horn").Due, 21.50f), "a fee under scale is made up to scale");
			Check(Line("Good Reader").Leader && lines.Count(l => l.Leader) == 1 && Near(Line("Good Reader").Total, (70f + 35f) * 2), "one leader gets double, overtime included, at a fee above scale");
			Check(Near(Line("Plain Reader").Total, 77.25f) && Near(Line("Plain Reader").Due, 25.75f), "an hour over is half a call more");
			var twoDays = PlayerDesk.SessionContractLines(new[] { ("Two Days", MusicianRole.Drums, .6f, 51.50f, new List<int> { 180, 120 }) }, 1960)[0];
			Check(Near(twoDays.Total, 206f), "each day of a lockout is its own call");
			Check(PlayerDesk.LocalHearsChance(0) < .005f && PlayerDesk.LocalHearsChance(100_000) > 10 * PlayerDesk.LocalHearsChance(500) / 3 && PlayerDesk.LocalHearsChance(long.MaxValue) <= .25f,
				"the local is likelier to hear of a record that sells");

			// A date with nobody hired, and one with a session man from the Band Room.
			var day = clock.CurrentDate.AddDays(1);
			while (day.DayOfWeek != DayOfWeek.Tuesday) day = day.AddDays(1);
			var bands = ArtistManager.Instance.GetAllArtists().Where(a => a.labelId != null && a.lifecycleStatus == ArtistLifecycleStatus.Active && !a.instrumentalPerformance &&
				a.members.Any(m => m.isActive && m.lifeState == MemberLifeState.Active && m.primaryRole == MusicianRole.Drums)).OrderBy(a => a.artistId, StringComparer.Ordinal).ToList();
			SimulatedArtist act = null;
			void Sign() {
				act = bands.First(a => a != act && LocalSceneRoomService.StudioParticipantsFree(desk.Label.labelId, a.members.Select(m => m.personId), day, 0, 1440) &&
					LocalSceneRoomService.StudioParticipantsFree(desk.Label.labelId, a.members.Select(m => m.personId), day.AddDays(1), 0, 1440));
				ChartManager.Instance.GetLabelById(act.labelId)?.roster.Remove(act);
				act.labelId = desk.Label.labelId; act.artistCreativeControl = false;
				desk.Label.roster.Add(act);
			}
			bool Start(int hours) {
				var room = desk.StudioRoomIds().Select(id => desk.StudioOffer(id, act.artistId)).First(o => o.Local && o.Locked == null && !o.Room.Specialist);
				bool ok = desk.StartSession(act, new List<PlayerDesk.MaterialChoice> { new() { Kind = PlayerDesk.MaterialKind.Original, Title = "Scale Side", Detail = "their own" } },
					room.Tier, hours, out message, overrideRefusal: true, roomId: room.Room.Id);
				Check(ok, "date booked: " + message);
				return ok;
			}
			void Keep() {
				for (int i = 0; i < 30 && desk.Session.Cuts[0].Takes.All(t => t.Incomplete); i++) desk.CutStudioTake(0, out message);
				desk.DelegateTakeSelection();
			}
			Musician Drummer() => act.members.First(m => m.isActive && m.primaryRole == MusicianRole.Drums);
			void Book() {
				At(day);
				Check(desk.BookSessionPlayer(act, Drummer(), out message), "session man booked: " + message);
				if (desk.SessionPlayerFor(act.artistId).ArrivesDay > 0) day = day.AddDays(1);
				At(day);
			}
			At(day); Sign();
			Start(3); Keep();
			Check(desk.PrintSession(out message) && desk.PianoContract == null, "nobody hired, no contract: " + message);

			day = day.AddDays(2); Book();
			var booking = desk.SessionPlayerFor(act.artistId);
			float fee = booking.Fee - booking.TravelFee, estimate = desk.SessionContractEstimate(null, booking, 5, 1);
			Start(5);
			Check(desk.Session.Hires.Single().Travel == booking.TravelFee, "travel is kept apart from the fee");
			// A horn called in later is only on the clock from when they arrive.
			bool horn = desk.StudioHornOffer() != null && desk.HireStudioCrew(StudioHireKind.Horn, out message);
			float hornFee = horn ? desk.Session.Hires.Last().Fee : 0f;
			if (horn) Check(desk.Session.Hires.Last().FromMinute == desk.Session.ElapsedMinutes, "the horn player's time starts on arrival");
			Keep();
			Reload(); act = ArtistManager.Instance.GetArtist(act.artistId);
			int worked = desk.Session.ElapsedMinutes;
			float before = desk.Label.cashReserves;
			Check(desk.PrintSession(out message), "printed: " + message);
			var c = desk.PianoContract;
			Check(c != null && c.Lines.Count == (horn ? 2 : 1) && c.Minutes == worked && c.TitleList() == "\"Scale Side\"" && c.RecordIds.Count == 1, "the form is on the piano: who, the hours and the title");
			Check(desk.Label.cashReserves == before, "nothing is charged until it is signed");
			var lead = c.Lines.Single(l => l.Leader);
			Check(lead.Name == booking.Name && lead.Paid == fee && Near(lead.Total, Math.Max(scale, fee) * (1 + PlayerDesk.SessionOvertimeCalls(worked)) * 2), $"the session man led it: ${lead.Total:N2} for {worked} minutes, ${fee:N0} paid");
			if (horn) Check(!c.Lines[1].Leader && c.Lines[1].Paid == hornFee && Near(c.Lines[1].Scale, scale), "the horn player is made up to scale");
			Check(horn || c.Owed() <= estimate + .01f, $"the booking page's figure (${estimate:N0}) covers it (${c.Owed():N0})");
			Reload();
			c = desk.PianoContract;
			Check(c != null && Near(c.Owed(), c.Lines.Sum(l => l.Due)), "a form not yet answered survives a save");

			// Signing it.
			float owed = c.Owed();
			var master = desk.Masters.Single(m => m.Record?.recordId == c.RecordIds[0]);
			float cost = master.ProductionCost;
			desk.Label.cashReserves = owed - 1f;
			Check(!desk.SignSessionContract(out message) && desk.PianoContract != null, "it can't be signed without the money: " + message);
			desk.Label.cashReserves = 5000f;
			AddChild(GD.Load<PackedScene>("res://MainMenu.tscn").Instantiate());
			await Frame();
			var panel = Nodes(GetTree().Root).OfType<PlayerDeskPanel>().First();
			panel.OpenAtTab("CATALOG"); await Frame();
			if (Shows("PUT IT ON THE DESK")) await Press("PUT IT ON THE DESK");
			panel.OpenPianoContractForChecks(); await Frame();
			Check(Shows("RECORDING CONTRACT") && Shows(booking.Name) && Shows("Scale Side"), "the form names the player and the title");
			await Screenshot("form");
			await Press("SIGN IT");
			Check(Near(desk.Label.cashReserves, 5000f - owed) && desk.PianoContract == null && desk.Office.UnsignedDates.Count == 0, $"signed: ${owed:N2} went to the players");
			Check(Near(master.ProductionCost, cost + owed) && desk.Office.Papers[0].Title.StartsWith("Union contract", StringComparison.Ordinal), "it goes on the master's cost and a carbon is filed");

			// Leaving it. Then the local hears.
			day = day.AddDays(2); Book(); Start(4); Keep();
			UIManager.Instance.OpenStudio(act.artistId); await Frame();
			await Press("FINISH & PRINT MASTERS");
			Check(desk.Session == null && desk.PianoContract != null && Shows("RECORDING CONTRACT"), "printing the masters brings up the form");
			Nodes(GetTree().Root).OfType<PaperModal>().Last().Cancel(); await Frame();
			Check(!Shows("RECORDING CONTRACT") && desk.PianoContract != null, "closing it is not an answer");
			UIManager.Instance.OpenStudio(act.artistId); await Frame();
			await Press("LOOK AT THE UNION CONTRACT");
			Check(Shows("SIGN IT"), "the studio still has it");
			Nodes(GetTree().Root).OfType<PaperModal>().Last().Cancel(); await Frame();
			float cash = desk.Label.cashReserves;
			Dawn(day.AddDays(1));
			Check(desk.PianoContract == null && desk.Office.UnsignedDates.Count == 1 && desk.Label.cashReserves == cash, "gone home without signing: nothing charged, no paper");
			Check(!desk.UnionRefuses && !desk.UnionBills.Any(), "nobody tells you anything");
			var unsigned = desk.Office.UnsignedDates[0];
			// Its weekly draw is fixed, so give the date many lives and see how many the local hears of.
			var blank = unsigned with { RecordIds = new() };
			desk.Office.UnsignedDates.Clear();
			for (int i = 0; i < 600; i++) desk.Office.UnsignedDates.Add(blank with { Id = $"union|fixture|{i}|end" });
			for (int d = 1; d <= 364; d++) desk.UnionAtDawnForChecks(day.AddDays(d));
			int quiet = desk.Office.UnsignedDates.Count(u => u.BilledDay > 0);
			Check(quiet is > 30 and < 95, $"with nothing released the local hears of about one date in ten in a year ({quiet} of 600)");
			desk.UnionAtDawnForChecks(day.AddDays(365));
			Check(desk.Office.UnsignedDates.All(u => u.BilledDay > 0), "after a year nobody asks any more");
			desk.Office.UnsignedDates.Clear(); desk.Office.Letters.Clear();

			var record = new Record { recordId = "scale_hit", title = "Scale Side", artistId = act.artistId, artistName = act.stageName, format = ReleaseFormat.Single, primaryGenre = Genre.RnB, hookStrength = .5f, productionQuality = .5f };
			Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, record, 0f, 0f, day), "a released fixture");
			desk.ReleasedRecords.Single(r => r.baseRecord.recordId == "scale_hit").totalUnitsSold = 100_000;
			for (int i = 0; i < 100; i++) desk.Office.UnsignedDates.Add(blank with { Id = $"union|hit|{i}|end", RecordIds = new() { "scale_hit" } });
			for (int d = 1; d <= 182; d++) desk.UnionAtDawnForChecks(day.AddDays(d));
			int loud = desk.Office.UnsignedDates.Count(u => u.BilledDay > 0);
			Check(loud > 85, $"on a hit it nearly always does ({loud} of 100 in half a year)");
			var bill = desk.Office.UnsignedDates.Where(u => u.BilledDay > 0).OrderBy(u => u.BilledDay).First();
			desk.Office.UnsignedDates.RemoveAll(u => u != bill);
			desk.Office.Letters.RemoveAll(l => l.Item != bill.Id);

			// The bill, and what it does until it is paid.
			Check(desk.Office.Letters.Count == 1 && desk.Office.Letters[0].From.Contains("Local", StringComparison.Ordinal), "one letter, from the local");
			var special = desk.StudioRoomIds().Select(id => desk.StudioOffer(id, act.artistId)).FirstOrDefault(o => o.Room.Specialist)?.Room;
			var arrives = LocalSceneRoomService.Date(bill.BilledDay);
			At(arrives.AddDays(-1));
			Check(!desk.UnionRefuses, "union players come until the letter does");
			At(arrives);
			Check(desk.UnionRefuses && !desk.UnionBills.Any(), "from the day it comes they don't, and the desk shows no bill until it is opened");
			Reload(); act = ArtistManager.Instance.GetArtist(act.artistId);
			Check(desk.UnionRefuses, "the refusal survives a save");
			Check(!desk.BookSessionPlayer(act, Drummer(), out message), "no session man: " + message);
			if (special != null) {
				var loose = bands.First(a => a.studioPerformance < PlayerDesk.StudioOwnPlayersAfterVisit && !a.artistCreativeControl);
				var house = desk.StudioHouseBand(special, loose, clock.CurrentDate, 600, 1200);
				Check(!house.Insists || house.Locked != null, "a house that insists on its players is shut: " + (house.Locked ?? house.Reason));
			}
			var letter = desk.UnopenedLetters.Single();
			Check(letter.Body[1].Contains(bill.Lines[0].Name, StringComparison.Ordinal) && letter.Body[2].Contains($"${bill.Owed():N2}", StringComparison.Ordinal), "the letter names the players and the sum");
			panel.OpenAtTab("OFFICE"); await Frame();
			await Press("THE MAIL"); await Press("OPEN IT");
			Check(Shows("No contract for that date was filed"), "the letter can be read");
			await Screenshot("letter");
			await Press("PUT IT IN THE FILE");
			Check(desk.UnionBills.Single().Id == bill.Id, "and now the bill is on the desk");
			desk.Label.cashReserves = 5f;
			Check(!desk.PayUnionBill(bill.Id, out message) && desk.UnionRefuses, "it can't be paid without the money: " + message);
			desk.Label.cashReserves = 1000f;
			Check(!desk.PayUnionBill(bill.Id, out message) && message.Contains("Return to the office"), "nor from the studio: " + message);
			Check(desk.TravelInTown(PlayerDesk.TownOffice, desk.DefaultTownMode(PlayerDesk.TownOffice), out message), "back at the office: " + message);
			desk.Label.cashReserves = 1000f;
			UIManager.Instance.OpenStudioCatalog();
			panel.OpenAtTab("OFFICE"); await Frame();
			await Screenshot("bill");
			await Press("MAIL THE UNION");
			bill = desk.Office.UnsignedDates.Single();
			Check(Near(desk.Label.cashReserves, 1000f - bill.Owed()) && bill.ClearsDay > desk.SceneDay && desk.UnionRefuses, "paid by mail: they stay away until the check gets there");
			Check(!desk.PayUnionBill(bill.Id, out _), "it isn't paid twice");
			Dawn(LocalSceneRoomService.Date(bill.ClearsDay));
			Check(!desk.UnionRefuses && desk.Office.UnsignedDates.Count == 0, "and then they come back");

			// An abandoned date still had players on it.
			day = LocalSceneRoomService.Date(desk.SceneDay + 7); Sign(); Book(); Start(3);
			UIManager.Instance.OpenStudio(act.artistId); await Frame();
			await Press("ABANDON DATE…"); await Press("ABANDON DATE");
			Check(Shows("RECORDING CONTRACT"), "so does walking out");
			Check(desk.PianoContract is { } dropped && dropped.Titles.Count == 0 && dropped.Lines.Count == 1, "walking out leaves a form too");
			await Press("LEAVE IT UNSIGNED");
			Check(desk.PianoContract == null && desk.Office.UnsignedDates.Count == 1 && !Shows("RECORDING CONTRACT"), "left unsigned");
			// Older saves have none of this.
			var old = desk.CaptureState(); old.Secretary.Account.UnsignedDates = null; old.Secretary.Account.PianoContract = null;
			Check(desk.RestoreState(old, out message) && desk.Office.UnsignedDates.Count == 0, "a save from before the form loads");
			GD.Print($"SESSION_CONTRACT_CHECK_PASS checks={checks}");
			GetTree().Quit();
		} catch (Exception ex) { GD.PrintErr("SESSION_CONTRACT_CHECK_FAIL " + ex); GetTree().Quit(1); }
	}
}
