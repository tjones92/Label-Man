using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// The distributor's paper and money (SimTools/PeriodPaperworkDirective.md step 3, Systems/PlayerDesk.DistributionPapers.cs):
/// the monthly account and its check, the renewal letter, signing, asking, letting it lapse, and selling the label.
///   --path . SimTools/DistributionPapersChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// </summary>
public partial class DistributionPapersChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }
	private static bool Near(float a, float b, float by = .05f) => Math.Abs(a - b) < by;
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
		var button = Nodes(GetTree().Root).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && !b.Disabled && b.Text.Contains(text, StringComparison.Ordinal));
		Check(button != null, $"there is a live \"{text}\" button");
		button.EmitSignal(BaseButton.SignalName.Pressed);
		await Frame();
	}

	private async Task Screenshot(string name) {
		if (DisplayServer.GetName() == "headless") return;
		if (Nodes(GetTree().Root).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && b.Text.Contains("SIGN THE NEW PAPER")) is { } target)
			for (Node n = target; n != null; n = n.GetParent()) if (n is ScrollContainer scroll) { scroll.EnsureControlVisible(target); break; }
		await ToSignal(GetTree().CreateTimer(0.6), Timer.SignalName.Timeout);
		await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
		GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://SimLogs/distribution-papers-" + name + ".png"));
	}

	public override async void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			await Frame();
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance; var firms = CompetitorManager.Instance; var chart = ChartManager.Instance;
			Check(desk.FoundLabel("Paper Checks", "detroit", out string message), message);
			desk.DismissLienMorning();
			void At(GameDate day, int minute = 600) => clock.RestoreClock(day, minute / 60, minute % 60);
			void Dawn(GameDate day) { At(day); desk.MailAtDawnForChecks(day); }
			void Reload() {
				string json = JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions);
				Check(desk.RestoreState(JsonSerializer.Deserialize<PlayerSaveData>(json, SaveGameService.TestJsonOptions), out string why), "reloaded: " + why);
			}
			void OpenAll() { foreach (var l in desk.UnopenedLetters.ToList()) desk.OpenLetter(l); }
			var major = firms.GetAllLabels().Where(l => l.IsActive && l.tier == LabelTier.Major && !l.isPlayerOwned && l.homeCityId != "detroit").OrderByDescending(l => firms.AvailableDistributionFunding(l)).First();
			desk.Label.cashReserves = 5000f;

			// ---- the advance is a check, and no income ----------------------------------------------------------
			var act = ArtistManager.Instance.GetAllArtists().First(a => a.royaltyRate > 0f);
			var record = new Record { recordId = "paper-fixture", title = "Paper Fixture", artistId = act.artistId, artistName = act.stageName, labelId = desk.Label.labelId, isPlayerOwned = true,
				format = ReleaseFormat.Single, primaryGenre = act.primaryGenre, hookStrength = .8f, productionQuality = .8f };
			var monday = new GameDate(1960, 5, 2);
			At(monday);
			Check(firms.ReleasePlayerRecord(desk.Label, act, record, 0f, 0f, monday), "released the fixture");
			var runtime = desk.ReleasedRecords.Single(r => r.baseRecord.recordId == record.recordId);
			var regions = chart.GetAllRegions().Select(r => r.regionId).Take(2).ToList();
			int week = chart.GetCurrentChartWeek();
			DistributionDeal Deal(float advance, int started = 0) {
				var deal = new DistributionDeal { distributorId = major.labelId, reachGranted = .5f, marginSkim = .2f, advance = advance, unrecoupedAdvance = advance,
					grantedRegions = new[] { regions[0] }, signedWeek = week - started, termWeeks = 52 };
				deal.Cover(record.recordId);
				return deal;
			}
			float bank = desk.Label.cashReserves, income = desk.Label.monthlyRevenue, theirs = major.cashReserves;
			desk.DebugSetPendingDistributionOffer(Deal(300f));
			Check(desk.AcceptDistributionOffer(out message) && message.Contains("in the mail"), message);
			var advance = desk.Office.Checks.Single();
			Check(desk.Label.cashReserves == bank && Near(advance.Amount, 300f) && Near(major.cashReserves, theirs - 300f, 2f), "the advance has left them and isn't in the bank");
			var day = monday;
			void BankEverything() {
				while (desk.Office.Checks.Count > 0) {
					day = day.AddDays(1); Dawn(day);
					if (desk.BankBlocked() == null) { bank -= desk.ErrandTransit.Fare; Check(desk.BankChecks(out string m), m); }
				}
			}
			BankEverything();
			Check(Near(desk.Label.cashReserves, bank + 300f) && Near(desk.Label.monthlyRevenue, income), "it counts as cash, not income");

			// ---- the same three weeks, wired and by check ---------------------------------------------------------
			var settlement = new ChartManager.CompletedWeekSettlement { SettlementId = 900001, Date = day };
			(float Cash, float Income, float Advance) Weeks(int count) {
				float cash = desk.Label.cashReserves, taken = desk.Label.monthlyRevenue;
				for (int i = 0; i < count; i++) {
					runtime.regionalData.Clear();
					var sold = new List<ChartManager.CompletedWeekSettlementRegion>();
					foreach (var (region, units) in new[] { (regions[0], 600), (regions[1], 200) }) {
						runtime.regionalData[region] = new RegionalRecordData(region) { unitsSoldThisWeek = units };
						sold.Add(new() { RegionId = region, FinalCleared = units });
					}
					settlement = new ChartManager.CompletedWeekSettlement { SettlementId = settlement.SettlementId + 1, Date = day, Entries = new[] { new ChartManager.CompletedWeekSettlementEntry {
						Record = runtime, RecordId = record.recordId, LabelId = desk.Label.labelId, Format = ReleaseFormat.Single, Units = 800, Regions = sold } } };
					firms.SettleWeekForChecks(settlement);
				}
				return (desk.Label.cashReserves - cash, desk.Label.monthlyRevenue - taken, desk.Label.activeDeal.unrecoupedAdvance);
			}
			void Fresh() {
				desk.Label.activeDeal = Deal(300f); act.unrecoupedAdvance = 0f;
				desk.Label.wholesaleReceivables.Clear(); desk.Label.outstandingWholesaleReceivables = 0f;
			}
			Fresh(); PlayerDesk.ChecksByMail = false;
			var wired = Weeks(3);
			Check(desk.Office.DistributorAccounts.Count == 0 && wired.Cash > 0f, $"wired: ${wired.Cash:N2} reaches the bank");
			Fresh(); PlayerDesk.ChecksByMail = true;
			var mailed = Weeks(3);
			var account = desk.Office.DistributorAccounts.Single();
			Check(mailed.Advance == wired.Advance && account.Withheld > 0f && Near(account.Withheld, 300f - mailed.Advance), $"${account.Withheld:N2} is kept against the advance, as before");
			Check(Near(mailed.Cash + account.Due, wired.Cash, .5f) && account.Due > 0f, $"${account.Due:N2} waits with the distributor and ${mailed.Cash:N2} doesn't: the same money");
			Check(Near(mailed.Income + account.Due - account.Royalties, wired.Income, .5f) && account.Royalties > 0f, "the income is the same once the check counts");
			Check(Near(account.Units, 1800f) && Near(account.Fee, (account.Sales + account.Fee) * .2f, .5f), $"1,800 copies, ${account.Fee:N2} to them");
			Check(Near(desk.DistributorAccountDue, account.Due) && desk.CashOptions().Any(o => o.Route == "Distributor's account" && Near(o.Expected, account.Due)), "the cash card shows it");
			Reload();
			account = desk.Office.DistributorAccounts.Single(); act = ArtistManager.Instance.GetArtist(act.artistId);
			float due = account.Due, notIncome = account.Royalties;
			bank = desk.Label.cashReserves; income = desk.Label.monthlyRevenue;
			while (day.day != 1) { Check(desk.Office.Checks.Count == 0, $"nothing is sent on {day.ToHeadlineString()}"); day = day.AddDays(1); Dawn(day); }
			var month = desk.Office.Checks.Single(); var letter = desk.Office.Letters.Single();
			Check(Near(month.Amount, due) && month.ArrivesDay == letter.ArrivesDay && month.ArrivesDay > desk.SceneDay && desk.Office.DistributorAccounts.Count == 0, "on the 1st a statement and its check go out together");
			Check(letter.Body.Any(b => b.Contains("Copies sold: 1,800") && b.Contains("Held against the advance")), "the statement shows copies, their share and the advance");
			BankEverything(); OpenAll();
			Check(Near(desk.Label.cashReserves, bank + due) && Near(desk.Label.monthlyRevenue, income + due - notIncome), $"counted once, {day.ToHeadlineString()}");

			// ---- four weeks out, a letter --------------------------------------------------------------------------
			void Term(int started, float owned = 0f) {
				desk.Office.RenewalPaper = null; desk.Office.Letters.Clear(); desk.Office.Checks.Clear();
				desk.Label.tier = LabelTier.Small; desk.Label.ownedReach = owned;
				desk.Label.activeDeal = Deal(0f, started);
			}
			void UntilOpen() { for (int i = 0; i < 6 && desk.RenewalPaper == null; i++) { day = day.AddDays(1); Dawn(day); OpenAll(); } }
			GameDate LastDay() => LocalSceneRoomService.Date(desk.Office.RenewalPaper.LastDay);
			Term(47); day = day.AddDays(1); Dawn(day);
			Check(desk.Office.RenewalPaper == null, "five weeks out, nothing");
			Term(48); day = day.AddDays(1); Dawn(day);
			Check(desk.Office.RenewalPaper != null && desk.RenewalPaper == null && !desk.SignRenewal(out message), "four weeks out the paper is in the mail, and can't be signed unread: " + message);
			Reload(); UntilOpen();
			var paper = desk.RenewalPaper;
			Check(Near(paper.MarginSkim, .25f, .001f) && Near(paper.ReachGranted, .465f, .001f) && desk.RenewalIsHarder && paper.BuyOut == 0f, "a label that leans on them gets 5 points more and a little less reach, as the AI labels do");
			Check(LocalSceneRoomService.Day(LastDay()) - LocalSceneRoomService.Day(day) is >= 24 and <= 28, "there are about four weeks to answer");

			// ---- asking once ---------------------------------------------------------------------------------------
			while (desk.DistributorCallBlocked() != null) { day = day.AddDays(1); Dawn(day); }
			int tolls = desk.Office.Tolls.Count;
			Check(desk.AskForOldTerms(out message) && desk.Office.Tolls.Count == tolls + 1, message);
			Check(!desk.AskForOldTerms(out string again) && (message.Contains("old terms") ? !desk.RenewalIsHarder && Near(paper.MarginSkim, .2f, .001f) : desk.RenewalIsHarder), "one answer, and it holds: " + again);

			// ---- signed --------------------------------------------------------------------------------------------
			Check(desk.SignRenewal(out message) && !desk.SignRenewal(out _) && Near(desk.Label.activeDeal.marginSkim, .2f, .001f), message);
			Reload(); paper = desk.RenewalPaper;
			var last = LastDay();
			while (day != last) { day = day.AddDays(1); Dawn(day); }
			Check(desk.Office.RenewalPaper != null, "the old terms run through the last day");
			day = day.AddDays(1); Dawn(day);
			Check(desk.Label.activeDeal is { } renewed && Near(renewed.marginSkim, paper.MarginSkim, .001f) && renewed.signedWeek == week && desk.Office.RenewalPaper == null, "the day after, the new terms run");
			day = day.AddDays(1); Dawn(day);
			Check(desk.Office.RenewalPaper == null, "and no second letter comes");

			// ---- never opened --------------------------------------------------------------------------------------
			Term(48); desk.Label.activeDeal.unrecoupedAdvance = desk.Label.activeDeal.advance = 100f;
			float cashBefore = desk.Label.cashReserves;
			day = day.AddDays(1); Dawn(day);
			last = LastDay();
			while (day <= last) { Check(desk.Label.activeDeal != null, "still carried " + day.ToHeadlineString()); day = day.AddDays(1); Dawn(day); }
			Check(desk.Label.activeDeal == null && Near(desk.Label.ownedReach, .25f, .001f) && desk.Office.Letters.Count == 0, "unsigned, it ends, and half the reach stays");
			Check(desk.Label.cashReserves <= cashBefore && desk.Log.Any(l => l.Contains("has run out")), $"${cashBefore - desk.Label.cashReserves:N0} of the advance went back");

			// ---- less dependent, and outgrown ----------------------------------------------------------------------
			Term(48, owned: .9f); day = day.AddDays(1); Dawn(day); UntilOpen();
			Check(Near(desk.RenewalPaper.MarginSkim, .2f, .001f) && !desk.RenewalIsHarder && !desk.AskForOldTerms(out message), "a label with its own reach is offered the same terms: " + message);
			Term(48); desk.Label.tier = LabelTier.MidTier; day = day.AddDays(1); Dawn(day); UntilOpen();
			Check(desk.RenewalPaper.Outgrown && !desk.SignRenewal(out message), "one that has outgrown them is told so: " + message);

			// ---- 1966: an offer for the label, never a sale by silence ----------------------------------------------
			firms.MarkChartedForChecks(desk.Label.labelId);
			runtime = desk.ReleasedRecords.Single(r => r.baseRecord.recordId == "paper-fixture");
			runtime.lifetimeLabelNet = 40000f; runtime.weeksSinceRelease = 5;
			GameDate Try(int year) {
				var start = new GameDate(year, 3, 2);
				for (int i = 0; i < 12; i++) { Term(48 + i % 4); desk.Label.activeDeal.signedWeek -= i; day = start.AddDays(i); Dawn(day); if (desk.Office.RenewalPaper.BuyOut > 0f) break; }
				return day;
			}
			Try(1965); Check(desk.Office.RenewalPaper.BuyOut == 0f, "in 1965 nobody writes to buy it");
			Try(1966);
			float price = desk.Office.RenewalPaper.BuyOut;
			Check(price is > 1000f and <= 72000f && desk.Office.RenewalPaper.MarginSkim > 0f, $"in 1966 they offer ${price:N0} for the label, with new paper beside it");
			UntilOpen();

			// ---- on the desk ---------------------------------------------------------------------------------------
			var panel = new Node();
			AddChild(panel);
			panel.AddChild(GD.Load<PackedScene>("res://MainMenu.tscn").Instantiate());
			await Frame();
			var ui = Nodes(GetTree().Root).OfType<PlayerDeskPanel>().First();
			while (desk.DistributorCallBlocked() != null) { day = day.AddDays(1); Dawn(day); }
			ui.OpenDistributionDealsForChecks(); await Frame();
			if (Shows("PUT IT ON THE DESK")) await Press("PUT IT ON THE DESK");
			Check(Shows("New paper from " + major.labelName) && Shows("SIGN THE NEW PAPER") && Shows("ASK FOR THE OLD TERMS") && Shows($"${price:N0}"), "the page has the paper, the call and the offer");
			await Screenshot("page");
			await Press("SELL THEM THE LABEL");
			Check(Shows("SELL THE LABEL?") && !desk.IsGameOver, "selling asks first");
			await Press("KEEP IT");
			Check(!desk.IsGameOver && desk.Label.activeDeal != null, "keeping it changes nothing");
			await Press("SIGN THE NEW PAPER");
			Check(Shows("The new paper is signed") && !Shows("SELL THEM THE LABEL"), "signed, the page says so and the offer is gone");

			// ---- sold ----------------------------------------------------------------------------------------------
			desk.RenewalPaper.Signed = false;
			float had = desk.Label.cashReserves, proceeds = desk.BuyOutProceeds;
			Check(proceeds <= price && desk.SellLabelToDistributor(out message), message);
			Check(desk.IsGameOver && desk.Label.ownerLabelId == major.labelId && Near(desk.Label.cashReserves, had + proceeds) && desk.GameOverTitle == "SOLD TO A MAJOR" && desk.Label.activeDeal == null, "a signature sells it, and the run ends");
			await Frame();
			Check(Shows("THE LABEL CHANGED HANDS"), "the last page says so");

			GD.Print($"DISTRIBUTION_PAPERS_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception ex) {
			GD.PrintErr($"DISTRIBUTION_PAPERS_CHECKS_FAIL after {checks} checks: {ex.Message}\n{ex.StackTrace}");
			GetTree().Quit(1);
		}
	}
}
