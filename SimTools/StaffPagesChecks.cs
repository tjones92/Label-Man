using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;

/// <summary>The Vault, Legal, Back Room and Field pages, empty and with plenty on them: everything is on the page, stays on its
/// own paper, and does what it did. Add --photos (with a window) to save pictures in tmp/.
/// Prints STAFF_PAGES_CHECKS_PASS / _FAIL.</summary>
public partial class StaffPagesChecks : Node {
	protected const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
	private int checks, failed;
	protected PlayerDeskPanel panel;
	protected void Check(bool ok, string why) { checks++; if (!ok) failed++; GD.Print((ok ? "ok: " : "FAIL: ") + why); }
	protected static IEnumerable<Node> Nodes(Node n) => n.GetChildren().SelectMany(c => Nodes(c).Prepend(c));
	protected async Task Frame(double s = .15) => await ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
	protected Control Page => (Control)typeof(PlayerDeskPanel).GetField("content", Any).GetValue(panel);
	protected bool Shows(string text) => Nodes(Page).Any(n => n is Label l && l.IsVisibleInTree() && l.Text.Contains(text) || n is Button b && b.IsVisibleInTree() && b.Text.Contains(text));
	protected Button Find(string text) => Nodes(Page).OfType<Button>().First(b => b.IsVisibleInTree() && b.Text.StartsWith(text));

	private async Task Open(string view) {
		panel.OpenAtTab("STAFF");
		var file = typeof(PlayerDeskPanel);
		file.GetMethod("OpenStaffView", Any).Invoke(panel, new[] { Enum.Parse(file.GetNestedType("StaffView", BindingFlags.NonPublic), view) });
		await Frame();
	}

	/// <summary>Nothing printed runs off the sheet it's on, and no button is squeezed to nothing.</summary>
	protected void Tidy(string page) {
		foreach (var sheet in Nodes(Page).OfType<PanelContainer>().Where(s => s.IsVisibleInTree()))
			foreach (var item in Nodes(sheet).OfType<Control>().Where(c => c is Label or Button && c.IsVisibleInTree()))
				if (!sheet.GetGlobalRect().Grow(2).Encloses(item.GetGlobalRect())) Check(false, $"{page}: “{(item as Label)?.Text ?? (item as Button)?.Text}” runs off its paper");
		var width = Page.GetGlobalRect();
		Check(Nodes(Page).OfType<Control>().Where(c => c.IsVisibleInTree()).All(c => c.GetGlobalRect().End.X <= width.End.X + 2), page + ": everything stays on its paper and on the page");
	}

	protected async Task Photos(string name) {
		if (!OS.GetCmdlineUserArgs().Contains("--photos") || DisplayServer.GetName() == "headless") return;
		var scroll = (ScrollContainer)typeof(PlayerDeskPanel).GetField("contentScroll", Any).GetValue(panel);
		for (int shot = 0; shot < 6; shot++) {
			int at = shot * 440;
			scroll.ScrollVertical = at;
			await Frame(.25);
			if (shot > 0 && scroll.ScrollVertical <= at - 440) break;
			await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
			GetViewport().GetTexture().GetImage().SavePng($"res://tmp/conviction-t-{name}{shot}.png");
			if (scroll.ScrollVertical < at) break;
		}
		scroll.ScrollVertical = 0;
	}

	/// <summary>The one-word name a run reports itself by.</summary>
	protected virtual string Report => "STAFF_PAGES";

	public override async void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			await Frame();
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			Check(desk.FoundLabel("Staff Page Records", "detroit", FoundingArchetype.PromoMan, out string message), message);
			desk.DismissLienMorning();
			clock.EndDay();
			clock.RestoreClock(clock.CurrentDate, 10);
			int today = LocalSceneRoomService.Day(clock.CurrentDate);
			var office = GD.Load<PackedScene>("res://MainMenu.tscn").Instantiate<UIManager>();
			AddChild(office); office.OnClick_CloseAll();
			await Frame(.6);
			if (GetTree().Root.FindChild("MorningPaper", true, false) is Control paper) paper.Visible = false;
			panel = Nodes(office).OfType<PlayerDeskPanel>().Single();

			await Pages(desk, clock, today);
			GD.Print(failed == 0 ? $"{Report}_CHECKS_PASS checks={checks}" : $"{Report}_CHECKS_FAIL {failed} of {checks}");
			GetTree().Quit(failed == 0 ? 0 : 1);
		} catch (Exception e) {
			GD.PrintErr(Report + "_CHECKS_FAIL " + e);
			GetTree().Quit(1);
		}
	}

	protected virtual async Task Pages(PlayerDesk desk, TimeManager clock, int today) {
		string message;
		foreach (var (view, says) in new[] { ("Vault", "The shelves are empty"), ("Legal", "Nobody is asking you"), ("BackRoom", "Nothing waiting to be packed"), ("Field", "Nobody waiting") }) {
			await Open(view);
			Check(Shows(says), $"{view} with nothing on it says so");
			Tidy(view + ", empty");
			await Photos("empty-" + view);
		}

		// ---- plenty of business ---------------------------------------------------------------------------------------
		desk.Label.cashReserves = 60000f;
		var acts = ArtistManager.Instance.GetAllArtists().Where(a => a.isActive && string.IsNullOrEmpty(a.labelId) && a.members.Count(m => m.isActive) >= 2).Take(5).ToList();
		foreach (var a in acts) { a.labelId = desk.Label.labelId; a.artistCreativeControl = false; desk.Label.roster.Add(a); }
		for (int i = 0; i < 2; i++)
			Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, acts[i], new Record {
				recordId = "spc_out" + i, title = i == 0 ? "Don't You Go Telling Everybody" : "Rain", bSideTitle = "Flip " + i, songId = "spc_a" + i, bSideSongId = "spc_b" + i,
				publishingControl = PublishingControlType.LabelAffiliate, publishingControllerLabelId = desk.Label.labelId, bSidePublishingControl = PublishingControlType.ExternalPublisher, bSideSongSource = SongMaterialSource.CoverRecentHit,
				artistId = acts[i].artistId, artistName = acts[i].stageName, format = ReleaseFormat.Single, primaryGenre = Genre.RnB, hookStrength = .7f, productionQuality = .6f
			}, 0f, 0f, clock.CurrentDate), "released single " + i);
		desk.DebugSetPressStock("spc_out0", 800, 40, 840, 0f);
		var left = acts[4];
		desk.Legal.ActPapers.Add(new() { ArtistId = left.artistId, SignedDay = today, Struck = new() { FinePrint.UnissuedMasters } });
		desk.Legal.ActPapers.Add(new() { ArtistId = acts[1].artistId, SignedDay = today, Struck = new() { FinePrint.Inspection, FinePrint.Guarantee }, Guarantee = 1000f });
		desk.Legal.ActPapers.Add(new() { ArtistId = acts[2].artistId, SignedDay = today, Minors = new() { "x" }, TrustHeld = 112.5f, TrustDueDay = today + 20 });
		ArtistManager.Instance.DropArtist(left, 1960, desk.Label, ArtistDropReason.Voluntary);
		for (int i = 0; i < 7; i++) {
			var a = i % 3 == 2 ? left : acts[i % 3];
			desk.AddMasterForChecks(new Record { recordId = "spc_tape" + i, title = new[] { "Late Bus", "The Only Light On In The Whole Of Hamtramck", "Mercy", "Two Dollars", "My Brother's Coat", "Sunday Shoes", "Rooftop" }[i],
				artistId = a.artistId, artistName = a.stageName, format = ReleaseFormat.Single, primaryGenre = a.primaryGenre, hookStrength = .6f, productionQuality = .6f, originality = .6f, publishingControl = PublishingControlType.PublicDomain });
		}
		LegalMatter Matter(int n, MatterKind kind, string who, MatterStage stage, float demand) => new() { Number = n, Kind = kind, Other = who, Stage = stage, Demand = demand, Principal = demand,
			Cause = "The books show a song pressed with no licence on file.", Claim = "We represent the publisher.", OpenedDay = today, DeadlineDay = today + 14, Strength = .6f, RecordId = "spc_out0" };
		desk.Legal.Matters.Add(Matter(801, MatterKind.UnlicensedSong, "Brill & Kornfeld Music", MatterStage.Letter, 340f));
		var suit = Matter(802, MatterKind.UnpaidRoyalties, "The attorney for the late Clarence Whitcomb and his estate", MatterStage.Filed, 1875.5f); suit.HearingDay = today + 60;
		desk.Legal.Matters.Add(suit);
		desk.Legal.Matters.Add(Matter(803, MatterKind.SoundAlike, "Otis Farrow", MatterStage.SecondLetter, 500f));
		var done = Matter(804, MatterKind.LooseTalk, "Radio Digest", MatterStage.Closed, 0f); done.Outcome = MatterOutcome.Lost; done.ClosedDay = today - 1; done.Paid = 120f;
		desk.Legal.Matters.Add(done);
		desk.OweForChecks("Otis Farrow", 600f);
		desk.Legal.Schemes.Add(new() { Day = today, What = "The second letter from Otis Farrow went missing.", Amount = 40f, Knew = new() { "Marian Wallace" }, Loose = "Marian Wallace" });
		desk.Legal.WalkOuts.Add(new() { ArtistId = left.artistId, Act = left.stageName, RivalId = "x", Rival = "Majestic Records", Day = today - 1, WeeksLeft = 30, InBreach = true });
		desk.Legal.Bans.Add(new() { RecordId = "spc_out1", Regions = new() { "deep_south" }, By = "a church group", Evidence = "the second verse", Day = today, Until = today + 90 });
		desk.Legal.Units.Add(new() { ArtistId = acts[0].artistId, Act = acts[0].stageName, PersonId = "z", Person = "Leroy Vance", Day = today });
		var shops = desk.StopsInCity("detroit").Where(s => s.Kind == PlayerDesk.StopKind.Shop).Take(3).ToList();
		for (int i = 0; i < 3; i++) desk.Office.PickTickets.Add(new() { Number = 41 + i, StopId = shops[i].StopId, RecordId = "spc_out0", Worker = i == 0 ? "Ed Doyle" : null, Minutes = 40 });
		desk.Office.Claims.Add(new(12, shops[0].StopId, "spc_out0", 25, 3.4f, today));
		desk.Office.ShortPayments.Add(new() { Id = "sp1", House = "Great Lakes Record Distributors", Face = 410f, Owed = 61.5f, Day = today, FlaggedBy = "Marian Wallace" });
		for (int i = 0; i < 3; i++) desk.Office.Papers.Add(new(today, "Letter to a shop", "Twenty-five copies went out by courier. The shop has thirty days."));
		desk.CrewForChecks(OfficeRole.Producer, "Hal Brenner", 70);
		desk.CrewForChecks(OfficeRole.ShippingClerk, "Ed Doyle", 60);
		desk.CrewForChecks(OfficeRole.RoadRep, "Walt Simms", 60);
		desk.CrewForChecks(OfficeRole.NationalPromo, "Gus Tolliver", 60);
		for (int i = 0; i < 3; i++) desk.Field.WalkIns.Add(new() { Number = 900 + i, ArtistId = acts[0].artistId, Name = new[] { "The Velvet Tones", "Maudie Pickett & Her Gospel Travelers", "Sonny Reese" }[i], Day = today, Tape = i < 2, Scouted = i == 2,
			ReceivedBy = "Marian Wallace", State = i == 1 ? WalkInState.Heard : WalkInState.Waiting, HeardBy = i == 1 ? "Hal Brenner" : null, Verdict = i == 1 ? "Worth a second listen" : null });

		// ---- the vault --------------------------------------------------------------------------------------------------
		await Open("Vault");
		var vault = desk.Vault();
		var shelves = (Control)panel.FindChild("VaultShelves", true, false);
		Check(vault.Count >= 9 && vault.All(row => Nodes(shelves).OfType<Label>().Any(l => l.Text.Contains(row.Title))), $"every one of {vault.Count} recordings has a box on the shelf");
		Check(vault.Any(r => r.NeedsConsent) && Shows("ASK FOR THEIR CONSENT") == vault.Any(r => r.NeedsConsent && desk.ConsentBlock(r.RecordId, false) == null), "a tape that needs consent can ask for it from its box");
		Tidy("Vault"); await Photos("Vault");
		Find("Acts who have left").EmitSignal(Button.SignalName.Pressed); await Frame();
		Check(!Shows("“Rain”") && Shows("“Mercy”"), "the shelf can show only acts who have left");
		Find("Everything").EmitSignal(Button.SignalName.Pressed); await Frame();
		Check(Shows("“Rain”"), "and everything again");
		Check(Nodes(panel.FindChild("OpenContract", true, false)).OfType<Label>().Any(l => l.Text.Contains(acts[2].stageName)) && Shows("PAY THEM THE $112.50"), "the contract with money due lies open first");
		((Button)panel.FindChild("Contract_" + acts[1].artistId, true, false)).EmitSignal(Button.SignalName.Pressed); await Frame();
		Check(Nodes(panel.FindChild("OpenContract", true, false)).OfType<Label>().Any(l => l.Text.Contains("not less than $1,000")), "another unfolds when it's picked up");
		Tidy("Contracts");

		// ---- legal ------------------------------------------------------------------------------------------------------
		await Open("Legal");
		foreach (string says in new[] { "Brill & Kornfeld", "They want $1,875.50.", "PAYING OFF", "BANNED", "STAND BY IT", "Majestic", "Leroy Vance", "Who knows", "Radio Digest", "THE PAPER FOR “FLIP", "WHO DOES YOUR LEGAL WORK" }) Check(Shows(says), "Legal shows " + says);
		Tidy("Legal"); await Photos("Legal");
		((Button)panel.FindChild("Folder_801", true, false)).EmitSignal(Button.SignalName.Pressed); await Frame(.3);
		Check(PaperModal.IsOpen, "pressing a letter opens its folder");
		Nodes(GetTree().Root).OfType<Button>().First(b => b.IsVisibleInTree() && b.Text.Contains("LEAVE IT IN THE BASKET")).EmitSignal(Button.SignalName.Pressed); await Frame(.3);
		desk.Legal.Creditors.Stage = CreditorStage.Called; desk.Legal.Creditors.Why = "A ruling you can't pay"; desk.Legal.Creditors.AnswerBy = today + 10;
		desk.Legal.Creditors.Claims.Add(new("Motor City Pressing", "a plant bill", 900f));
		await Open("Legal");
		Check(Shows("YOUR CREDITORS") && Shows("PAY ALL OF IT OVER"), "the creditors' notice comes first, with its answers");
		Tidy("Creditors"); await Photos("Creditors");
		desk.Legal.Creditors.Stage = CreditorStage.None;

		// ---- the back room ----------------------------------------------------------------------------------------------
		await Open("BackRoom");
		foreach (string says in new[] { "PULL TICKET 41", "PULL TICKET 43", "FILE THE CARRIER CLAIM", "REVIEW GREAT LAKES", "SIGN THE STANDING ORDER", "BOOK A SATURDAY PACKER" }) Check(Shows(says), "the back room shows " + says);
		Find("FILED CARBONS").EmitSignal(Button.SignalName.Pressed); await Frame();
		Check(Shows("Letter to a shop"), "the filed carbons open");
		Tidy("Back room"); await Photos("BackRoom");
		Find("SIGN THE STANDING ORDER").EmitSignal(Button.SignalName.Pressed); await Frame(.3);
		Check(desk.Office.Standing != null && Shows("REVOKE THE STANDING ORDER"), "the standing order can be signed on its form");
		Find("PULL TICKET 43").EmitSignal(Button.SignalName.Pressed); await Frame(.3);
		Check(desk.Office.PickTickets.All(t => t.Number != 43), "a ticket is pulled from its tag");

		var shop = shops[2];
		shop.LastVisitWeek = 1;
		desk.QueueRingForChecks(shop, "spc_out0");
		var ring = desk.PendingRingsForChecks.Single(r => r.StopId == shop.StopId && r.RecordId == "spc_out0");
		ring.Day = today; ring.Tries = new() { desk.NowMinute + 1 }; ring.Qty = 125; ring.RepeatOrder = true;
		Check(desk.PassTime(1, out message) && desk.OfficeSignatureBasket().Any(), "a reorder over the limit comes in: " + message);
		await Open("BackRoom");
		Check(Shows("125 of") && Shows("125 requested today"), "it waits in the signature basket with the difference on it");
		Tidy("Signature basket"); await Photos("Basket");

		// ---- the field --------------------------------------------------------------------------------------------------
		await Open("Field");
		foreach (string says in new[] { "HEAR THE VELVET TONES", "Worth a second listen", "FILE THE CARD", "SIGN THE DATE", desk.WorkedCities.Any() ? "SIGN FOUR WEEKS" : "The promoter will only work a town", "NATIONAL CAMPAIGN" }) Check(Shows(says), "the field shows " + says);
		Tidy("Field"); await Photos("Field");
		var hours = Find("6h"); hours.EmitSignal(Button.SignalName.Pressed); await Frame();
		Check((int)typeof(PlayerDeskPanel).GetField("dateHours", Any).GetValue(panel) == 6 && Find("6h").GetThemeStylebox("normal") is TickBoxStyle { Ticked: true }, "ticking a box on the session order fills it in");
		var promoTowns = (List<string>)typeof(PlayerDeskPanel).GetField("promoTowns", Any).GetValue(panel);
		if (desk.WorkedCities.Any()) {
			string town = DistanceModel.GetCityById(desk.WorkedCities.OrderBy(id => id, StringComparer.Ordinal).First()).name;
			bool had = promoTowns.Count > 0;
			Nodes(Page).OfType<Button>().Last(b => b.Text == town).EmitSignal(Button.SignalName.Pressed); await Frame();
			Nodes(Page).OfType<Button>().Last(b => b.Text == town).EmitSignal(Button.SignalName.Pressed); await Frame();
			Check(promoTowns.Count > 0 == had, "a ticked town can be unticked");
		}
	}
}
