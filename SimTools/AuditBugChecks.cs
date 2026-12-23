using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// Five faults from the period audit, through the real desk: a date survives hiring a producer, a sold master takes the
/// runner's carton, packing is time at the desk, dead stock comes back by freight, and the masters clause is carried out.
///   --path . SimTools/AuditBugChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// </summary>
public partial class AuditBugChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }
	private static bool Near(float a, float b, float by = .02f) => Math.Abs(a - b) < by;

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance; var firms = CompetitorManager.Instance;
			const string city = "detroit";
			Check(desk.FoundLabel("Audit Checks", city, out string message), message);
			desk.DismissLienMorning();
			int Today() => LocalSceneRoomService.Day(clock.CurrentDate);
			void NextDay() {
				clock.EndDay();
				if (GetTree().Root.FindChild("MorningPaper", true, false) is Control paper) paper.Visible = false;
			}
			void Morning() {
				while (LocalSceneRoomService.Date(Today()).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) NextDay();
				clock.RestoreClock(clock.CurrentDate, 10);
			}
			void Reload(Action<PlayerSaveData> change = null) {
				var state = JsonSerializer.Deserialize<PlayerSaveData>(JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
				change?.Invoke(state);
				Check(desk.RestoreState(state, out string why), "reloaded: " + why);
			}
			NextDay();
			desk.Label.cashReserves = 20000f;
			string actId = ArtistManager.Instance.GetAllArtists().First(a => a.isActive && string.IsNullOrEmpty(a.labelId) && a.members.Count(m => m.isActive) >= 2).artistId;
			SimulatedArtist Act() => ArtistManager.Instance.GetArtist(actId);
			Act().labelId = desk.Label.labelId;
			Act().artistCreativeControl = false;
			desk.Label.roster.Add(Act());
			void Release(string id, string title) => Check(firms.ReleasePlayerRecord(desk.Label, Act(), new Record {
				recordId = id, title = title, artistId = actId, artistName = Act().stageName, format = ReleaseFormat.Single, primaryGenre = Genre.RnB,
				hookStrength = .6f, productionQuality = .6f }, 0f, 0f, clock.CurrentDate), "released " + title);

			// ---- 1. an arranger's signed date, and a producer hired after it ----
			OfficeCrewMember Person(OfficeRole role, string name) => new() { Role = role, Name = name, Skills = new() { 60, 60, 60, 60, 60 }, Practice = new(), StartDay = Today() };
			foreach (var cover in desk.CoverCatalogFor(Act()).Take(2)) {
				Morning();
				Check(desk.TeachCover(Act(), cover.SongId, out message), message);
				for (int i = 0; i < 20 && desk.MaterialOptionsFor(Act()).All(c => c.SongId != cover.SongId); i++) NextDay();
			}
			Morning();
			desk.Office.Storefront = true;
			desk.Office.Crew.Add(Person(OfficeRole.Arranger, "Ada Reed"));
			string room = desk.StudioRoomIds().First(id => desk.StudioRoom(id, actId) is { Specialist: false } r && r.CityId == city);
			int on = Today() + 1;
			while (LocalSceneRoomService.Date(on).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) on++;
			Check(desk.BookProducerDate(actId, desk.MaterialOptionsFor(Act()).Take(1).ToList(), room, on, 600, 3, 500f, out message), message);
			desk.Office.Crew.Insert(0, Person(OfficeRole.Producer, "Lou Banks"));
			int masters = desk.Masters.Count;
			NextDay();
			while (Today() < on) NextDay();
			NextDay();
			Check(desk.Field.Date == null && desk.Masters.Count == masters + 1 && desk.Office.Papers.Any(p => p.Title == "Ada Reed's session report") &&
				desk.Office.Papers.All(p => p.Title != "Date not held"), "Ada Reed ran the date she signed for with a producer hired since");
			Check(desk.DateLeader.Name == "Lou Banks", "the producer takes the next one");
			Morning();
			Check(desk.BookProducerDate(actId, desk.MaterialOptionsFor(Act()).Take(1).ToList(), room, NextWorkday(), 600, 3, 500f, out message), message);
			desk.Office.Crew.RemoveAll(m => m.Name == "Lou Banks");
			for (int i = 0; i < 5 && desk.Field.Date != null; i++) NextDay();
			Check(desk.Field.Date == null && desk.Office.Papers.Any(p => p.Title == "Date not held"), "a date still falls through when whoever signed it has left");
			desk.Office.Crew.Clear();
			int NextWorkday() { int d = Today() + 1; while (LocalSceneRoomService.Date(d).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) d++; return d; }

			// ---- 2. the runner's carton ----
			Release("bug_sold", "Sold Side"); Release("bug_kept", "Kept Side");
			desk.DebugSetPressStock("bug_sold", 200, 10, 210, 0f);
			desk.DebugSetPressStock("bug_kept", 300, 10, 310, 0f);
			Reload(s => s.Runner = new PlayerRunnerSaveData());
			Morning();
			Check(!desk.TakeCartonFromRunner(out message), message);
			Check(desk.HandCartonToRunner("bug_kept", 50, out message), message);
			Check(!desk.HandCartonToRunner("bug_sold", 10, out _), "one title at a time");
			Check(desk.TakeCartonFromRunner(out message) && desk.RunnerCartonRemaining == 0 && desk.StockFor("bug_kept").Remaining == 300, message);
			Check(desk.HandCartonToRunner("bug_sold", 60, out message), message);
			var shop = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.Shop);
			desk.StageFieldStockForChecks("bug_sold", shop, 20);
			var buyer = firms.GetAllLabels().Where(l => l.IsActive && l.tier == LabelTier.Major && !l.isPlayerOwned).OrderByDescending(l => firms.AvailableDistributionFunding(l)).First();
			var offer = new MasterDealOffer { Id = "bug_offer", BuyerLabelId = buyer.labelId, BuyerName = buyer.labelName, RecordId = "bug_sold", Title = "Sold Side", ArtistId = actId, Released = true,
				MadeDay = Today(), ExpiresDay = Today() + 20, Read = .5f, Terms = { new MasterDealTerms { Kind = MasterDealKind.Sale, Advance = 500f } } };
			desk.StageMasterOfferForChecks(offer);
			int counted = desk.MasterStockValue("bug_sold").Copies;
			Check(counted == desk.StockFor("bug_sold").Remaining + 10 + 60 + shop.OnHand["bug_sold"].Remaining, $"the buyer pays for {counted} copies, the runner's 60 among them");
			Check(desk.AcceptMasterOffer("bug_offer", 0, out message) && desk.MasterDeals.Last().StockCopies == counted, message);
			Check(desk.RunnerCartonRemaining == 0 && desk.RunnerCartonRecordId == null, "the runner has none left to sell");
			Check(desk.HandCartonToRunner("bug_kept", 10, out message) && desk.TakeCartonFromRunner(out _), "and can take another title");

			// ---- 3. packing is time at the desk ----
			Morning();
			shop = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.Shop);
			var second = desk.StopsInCity(city).Where(s => s.Kind == PlayerDesk.StopKind.Shop).Skip(1).First();
			PendingRing Ring(PlayerDesk.PlayerStop stop, int minutes) {
				stop.LastVisitWeek = 1;
				desk.QueueRingForChecks(stop, "bug_kept");
				var ring = desk.PendingRingsForChecks.Single(r => r.StopId == stop.StopId && r.RecordId == "bug_kept");
				ring.Day = Today(); ring.Tries = new() { desk.NowMinute + minutes }; ring.Qty = 40; ring.RepeatOrder = true;
				return ring;
			}
			Ring(shop, 1);
			Check(desk.PassTime(1, out message), message);
			var order = desk.OrdersAt(shop.StopId, "bug_kept").Single();
			Check(desk.ReserveOfficeOrder(order, 40, out message), message);
			Ring(second, 8);
			int answered = desk.RingsAnswered, missed = desk.MissedRingsForChecks.Count, packedAt = desk.NowMinute;
			Check(desk.DispatchOfficeOrder(order, out message) && desk.NowMinute >= packedAt + PlayerDesk.OfficePackingMinutes(40), message);
			Check(desk.RingsAnswered == answered + 1 && desk.MissedRingsForChecks.Count == missed && desk.OrdersAt(second.StopId, "bug_kept").Any(),
				"a shop that rang while you were packing was answered");
			Check(desk.OfficeShipments.Count(p => p.RecordId == "bug_kept") == 1, "and the carton still went once");
			while (desk.OfficeShipments.Count > 0) NextDay();

			// ---- 4. dead stock ----
			int lostOfOne = Enumerable.Range(0, 400).Sum(i => desk.ScuffedCopies(1, "shop" + i, "r")), lostOfSix = Enumerable.Range(0, 400).Sum(i => desk.ScuffedCopies(6, "shop" + i, "r"));
			Check(lostOfOne is > 5 and < 45 && lostOfSix is > 80 and < 165 && desk.ScuffedCopies(100, "a", "b") == 5, $"scuffs are one in twenty at any size: {lostOfOne} of 400 singles, {lostOfSix} of 2,400 in sixes, 5 of 100");
			void Dead(PlayerDesk.PlayerStop stop, int copies) => stop.OnHand["bug_kept"] = new PlayerDesk.ConsignmentLot { Remaining = copies, Placed = copies, ReturnRequested = true };
			var far = desk.StopsInCity("chicago").First(s => s.Kind == PlayerDesk.StopKind.Shop);
			Morning();
			Dead(far, 40);
			int free = desk.StockFor("bug_kept").Remaining;
			float cash = desk.Label.cashReserves, freight = desk.ReturnFreightQuote(far.StopId, 40).Charge;
			desk.Label.cashReserves = freight - .5f;
			Check(!desk.AcceptReturn(far.StopId, "bug_kept", out message) && far.OnHand["bug_kept"].Remaining == 40, "refused, nothing moved: " + message);
			desk.Label.cashReserves = cash;
			Check(desk.AcceptReturn(far.StopId, "bug_kept", out message) && !desk.AcceptReturn(far.StopId, "bug_kept", out _), message);
			var back = desk.OfficeReturns.Single();
			Check(Near(desk.Label.cashReserves, cash - freight) && desk.StockFor("bug_kept").Remaining == free && back.ArrivalDay > Today() + 1, $"${freight:F2} freight, nothing in stock yet");
			Check(desk.OfficeStockBook().Single(r => r.RecordId == "bug_kept").InTransit == back.Copies && desk.MasterStockValue("bug_kept").Copies >= free + back.Copies, "the stock book has it on the road");
			Check(!far.OnHand["bug_kept"].ReturnRequested, "the shop can take a fresh lot");
			Reload();
			Check(desk.OfficeReturns.Single() == back, "it survives a reload");
			while (Today() < back.ArrivalDay - 1) NextDay();
			Check(desk.OfficeReturns.Count == 1, "still on the road the day before");
			free = desk.StockFor("bug_kept").Remaining;
			NextDay();
			Check(desk.OfficeReturns.Count == 0 && desk.StockFor("bug_kept").Remaining == free + back.Copies, $"{back.Copies} back on the day it was due");
			Morning();
			shop = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.Shop);
			Dead(shop, 1);
			free = desk.StockFor("bug_kept").Remaining;
			int lost = desk.ScuffedCopies(1, shop.StopId, "bug_kept");
			Check(desk.PickUpCounterReturn(shop.StopId, "bug_kept", out message) && desk.StockFor("bug_kept").Remaining == free + 1 - lost && desk.OfficeReturns.Count == 0, "in person it comes with you: " + message);

			// ---- 5. the masters clause ----
			Release("bug_new", "Term Side");
			desk.DebugSetPressStock("bug_new", 80, 0, 80, 0f);
			int week = ChartManager.Instance.GetCurrentChartWeek();
			DistributionDeal Deal(bool takes) {
				var deal = new DistributionDeal { distributorId = buyer.labelId, reachGranted = .4f, marginSkim = .2f, ownsMasters = takes, signedWeek = week - 48, termWeeks = 52, grantedRegions = Array.Empty<string>() };
				deal.Cover("bug_new");
				return deal;
			}
			desk.Label.tier = LabelTier.Small;
			desk.Label.activeDeal = Deal(false);
			Check(!desk.MasterPledged("bug_new") && desk.ShoppableMaster("bug_new").Block == null, "no clause: it is yours to shop");
			desk.Label.activeDeal = Deal(true);
			Check(desk.MasterPledged("bug_new") && !desk.MasterPledged("bug_kept") && desk.PledgedMasterIds.Single() == "bug_new", "the clause covers what they carry and nothing older");
			Check(desk.ShoppableMaster("bug_new").Block != null && !desk.ShoppableMasterIds().Contains("bug_new") && !desk.IsMasterOut("bug_new"), "you can sell the record, not the master: " + desk.ShoppableMaster("bug_new").Block);
			var day = clock.CurrentDate;
			bool clauseRead = false;
			void Dawn() { day = day.AddDays(1); clock.RestoreClock(day, 10); desk.MailAtDawnForChecks(day); foreach (var l in desk.UnopenedLetters.ToList()) { clauseRead |= l.Body?.Any(b => b.Contains("masters clause")) == true; desk.OpenLetter(l); } }
			for (int i = 0; i < 8 && desk.RenewalPaper == null; i++) Dawn();
			Check(clauseRead, "their letter says so");
			clock.RestoreClock(day, 10);
			while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) Dawn();
			Check(desk.SignRenewal(out message), message);
			int guard = 0;
			while (desk.Office.RenewalPaper != null && guard++ < 40) Dawn();
			Check(desk.Label.activeDeal is { ownsMasters: true } && !desk.IsMasterOut("bug_new") && desk.MasterPledged("bug_new"), "renewed: the clause goes on and nothing changes hands");
			desk.Label.activeDeal.signedWeek = week - 48;
			Dawn();
			guard = 0;
			while (desk.Label.activeDeal != null && guard++ < 45) Dawn();
			var taken = desk.MasterDeals.Last();
			Check(desk.Label.activeDeal == null && taken.RecordId == "bug_new" && taken.Status == MasterDealStatus.Permanent && taken.BuyerLabelId == buyer.labelId && desk.IsMasterOut("bug_new"), "it ran out: the master is theirs");
			Check(desk.ReleasedRecords.All(r => r.baseRecord.recordId != "bug_new") && desk.ReleasedRecords.Any(r => r.baseRecord.recordId == "bug_kept") && desk.StockFor("bug_new") == null, "off your list and shelves; the older record stays");
			Check(taken.StockCopies == 80 && Near(taken.StockValue, 80 * PlayerDesk.MasterStockPerCopy) && desk.Office.Checks.Any(c => Near(c.Amount, taken.StockValue)) && taken.LedgerAgrees(), $"they pay ${taken.StockValue:F2} for the 80 copies");
			Check(firms.GetLabel(buyer.labelId) is { } owner && ChartManager.Instance.GetRecordRuntimeData("bug_new").baseRecord.labelId == owner.labelId, "their settlement carries it now");
			Reload();
			Check(desk.IsMasterOut("bug_new"), "and after a reload");
			desk.Label.activeDeal = Deal(true); desk.Label.activeDeal.coveredRecordIds = new() { "bug_kept" };
			desk.Label.activeDeal = null;
			Dawn();
			Check(!desk.IsMasterOut("bug_kept"), "a distributor that goes under takes nothing");
			GD.Print($"AUDIT_BUG_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PrintErr("AUDIT_BUG_CHECKS_FAIL " + e);
			GetTree().Quit(1);
		}
	}
}
