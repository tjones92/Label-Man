using System;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// The morning mail (SimTools/PeriodPaperworkDirective.md step 2, Systems/PlayerDesk.Mail.cs): statements, checks, the bank,
/// and the ones that come back. Every dollar owed ends up in exactly one place.
///   --path . SimTools/MailChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// </summary>
public partial class MailChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }
	private static bool Near(float a, float b) => Math.Abs(a - b) < .05f;

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			Check(desk.FoundLabel("Mail Checks", "detroit", out string message), message);
			desk.DismissLienMorning();
			desk.Label.cashReserves = 5000f;
			PlayerDesk.PlayerStop Find(PlayerDesk.PlayerStop s) => desk.StopsInCity(s.CityId).Single(x => x.StopId == s.StopId);
			void At(GameDate day, int minute = 600) => clock.RestoreClock(day, minute / 60, minute % 60);
			void Dawn(GameDate day) { At(day); desk.MailAtDawnForChecks(day); }
			void Reload() {
				string json = JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions);
				Check(desk.RestoreState(JsonSerializer.Deserialize<PlayerSaveData>(json, SaveGameService.TestJsonOptions), out string why), "reloaded: " + why);
			}

			// ---- the month: only the mail runs, so nothing else touches the money -------------------------------
			var shops = desk.KnownAccounts().Concat(desk.StopsInCity("detroit")).Concat(desk.StopsInCity("chicago")).Concat(desk.StopsInCity("cleveland"))
				.Where(s => s.Kind is PlayerDesk.StopKind.Shop or PlayerDesk.StopKind.Op).Distinct().ToList();
			Check(shops.Count >= 12, $"{shops.Count} accounts to bill");
			foreach (var s in shops) s.OpenBalance = 50f;
			float owed = shops.Sum(s => s.OpenBalance), cash = desk.Label.cashReserves;
			float Total() => shops.Sum(s => s.OpenBalance) + desk.ChecksOutstanding + desk.Label.cashReserves - cash;
			var day = new GameDate(1960, 1, 28);
			while (day.month == 1) { Dawn(day); day = day.AddDays(1); }
			Check(desk.Label.cashReserves == cash && Near(shops.Sum(s => s.OpenBalance), owed), "nothing is wired any more");
			Dawn(day);
			Check(shops.All(s => s.StatementDue == 50f), "the 1st closes each balance onto a statement");
			foreach (var s in shops) s.OpenBalance += 10f;   // sold after the statement closed
			owed += 10f * shops.Count;
			var collected = shops[0];
			cash -= 0f; collected.OpenBalance = 0f; owed -= 60f;   // paid in person before the check was written
			Reload();
			shops = shops.Select(s => Find(s)).ToList();
			Check(shops.Skip(1).All(s => s.StatementDue == 50f), "the statement survives a save");
			int firstMailed = 0, lastMailed = 0;
			for (day = day.AddDays(1); day.day <= 18; day = day.AddDays(1)) {
				int before = desk.Office.Checks.Count;
				Dawn(day);
				if (desk.Office.Checks.Count > before) { if (firstMailed == 0) firstMailed = day.day; lastMailed = day.day; }
				Check(Near(Total(), owed), $"Feb {day.day}: every dollar is on an account or a check");
			}
			int skipped = shops.Skip(1).Count(s => s.OpenBalance > 50f), sent = desk.Office.Checks.Count;
			Check(firstMailed >= 8 && lastMailed <= 12, $"checks are mailed between the 8th and the 12th ({firstMailed} to {lastMailed})");
			Check(sent + skipped == shops.Count - 1 && sent > skipped, $"{sent} paid the statement, {skipped} skipped the month, and the one you collected from sent nothing");
			Check(desk.Office.Checks.All(c => c.Amount == 50f && c.State == MailedCheckState.Here), "each check is for the statement, not what sold since");
			Check(desk.Label.cashReserves == cash, "a check in the tray isn't money yet");
			Check(desk.CashOptions().Any(o => o.Route == "Bank the checks" && Near(o.Expected, sent * 50f)), "the cash card says to bank them");

			// ---- the bank ---------------------------------------------------------------------------------------
			var friday = new GameDate(1960, 2, 19);
			At(friday.AddDays(1)); Check(!desk.BankChecks(out message), "not on a Saturday: " + message);
			At(friday, 14 * 60 + 45); Check(!desk.BankChecks(out message), "not at a quarter to three: " + message);
			At(friday);
			var transit = desk.ErrandTransit;
			Check(desk.BankChecks(out message) && desk.NowMinute == 600 + PlayerDesk.BankTripMinutes + transit.Minutes, "banked them: " + message);
			cash -= transit.Fare;
			Check(Near(desk.Label.cashReserves, cash) && !desk.BankChecks(out _), "the money doesn't count that day, and can't be banked twice");
			Dawn(friday.AddDays(1)); Dawn(friday.AddDays(2));
			Check(Near(desk.Label.cashReserves, cash), "nor over the weekend");
			Dawn(friday.AddDays(3));
			Check(Near(desk.Label.cashReserves, cash), "nor on Monday, which is Washington's Birthday");
			Dawn(friday.AddDays(4));
			Check(Near(desk.Label.cashReserves, cash + sent * 50f) && desk.ChecksOutstanding == 0f, "it counts on Tuesday");
			for (int i = 4; i < 12; i++) Dawn(friday.AddDays(i));
			foreach (var c in desk.ChecksReturned.ToList()) Check(desk.ChargeBackCheck(c.Id, out message), message);
			Check(Near(Total(), owed), "after any returned ones go back on account, every dollar is still there once");

			// ---- a bad check ------------------------------------------------------------------------------------
			var shop = shops[1];
			foreach (bool twice in new[] { false, true }) {
				desk.Office.Checks.Clear();
				foreach (var s in shops) { var live = Find(s); live.OpenBalance = live.StatementDue = 0f; }
				shop.OpenBalance = 0f;
				var monday = new GameDate(1960, 3, 7);
				At(monday);
				desk.Office.Checks.Add(new MailedCheck { Id = desk.CheckIdThatBounces("bad-" + twice, twice), StopId = shop.StopId, From = shop.DisplayName, Amount = 80f, State = MailedCheckState.Here });
				float start = desk.Label.cashReserves;
				Check(desk.BankChecks(out message), message);
				start -= desk.ErrandTransit.Fare;
				Dawn(monday.AddDays(1));
				Check(Near(desk.Label.cashReserves, start + 80f), "a bad check counts at first");
				Reload(); shop = Find(shop);
				for (int i = 2; i <= 7; i++) Dawn(monday.AddDays(i));
				Check(Near(desk.Label.cashReserves, start) && desk.ChecksReturned.Count() == 1 && desk.Log.Any(l => l.Contains("NOT SUFFICIENT FUNDS")), "a week later the bank takes it back");
				var bad = desk.ChecksReturned.Single();
				At(monday.AddDays(7));
				Check(desk.RedepositCheck(bad.Id, out message) && desk.BankChecks(out _), "it can be tried again: " + message);
				start -= desk.ErrandTransit.Fare;
				for (int i = 8; i <= 15; i++) Dawn(monday.AddDays(i));
				if (!twice) { Check(Near(desk.Label.cashReserves, start + 80f) && desk.Office.Checks.Count == 0, $"the second time it was good (${desk.Label.cashReserves:N2} against ${start + 80f:N2}; {string.Join("; ", desk.Office.Checks)})"); continue; }
				Check(Near(desk.Label.cashReserves, start) && !desk.RedepositCheck(bad.Id, out message), "bounced twice, the bank won't look at it: " + message);
				Check(desk.ChargeBackCheck(desk.ChecksReturned.Single().Id, out message) && Near(shop.OpenBalance, 80f) && desk.Office.Checks.Count == 0, "they still owe it: " + message);
			}

			// ---- wholesale houses and one-stops pay by check ------------------------------------------------------
			desk.Office.Checks.Clear(); desk.Office.Letters.Clear(); desk.Office.ShortPayments.Clear();
			var label = desk.Label; var firms = CompetitorManager.Instance;
			var house = firms.GetIndependentDistributors().Where(h => h.reliability < .9f).OrderBy(h => h.distributorId, StringComparer.Ordinal).First();
			int week = ChartManager.Instance.GetCurrentChartWeek();
			var oneStop = desk.StopsInCity("chicago").First();
			var friday2 = new GameDate(1960, 4, 1);
			At(friday2, 17 * 60);
			label.wholesaleReceivables.Clear();
			label.wholesaleReceivables.Add(new WholesaleReceivable(week, house.distributorId, 1000f));
			label.wholesaleReceivables.Add(new WholesaleReceivable(week, "onestop_" + oneStop.StopId, 200f));
			label.wholesaleReceivables.Add(new WholesaleReceivable(week + 3, house.distributorId, 500f));
			label.outstandingWholesaleReceivables = 1700f;
			float bank = label.cashReserves, revenue = label.monthlyRevenue;
			Check(firms.CollectMaturedWholesaleReceivables(label) == 0f && label.cashReserves == bank && label.wholesaleReceivables.Single().Amount == 500f && Near(label.outstandingWholesaleReceivables, 500f),
				"what falls due leaves the invoice book and doesn't reach the bank");
			var big = desk.Office.Checks.Single(c => c.StopId == house.distributorId);
			var small = desk.Office.Checks.Single(c => c.StopId != house.distributorId);
			Check(Near(small.Amount, 200f) && small.From.Contains(oneStop.DisplayName) && small.From.Contains("Chicago"), $"the one-stop's check is its own: {small.From}");
			Check(big.Amount is > 500f and < 1000f && big.From.Contains(house.distributorName) && big.Town != null && Near(desk.HouseChecksDue, 1200f), $"the house's is short, and nobody knows yet: {big.From}, ${big.Amount:N2}");
			Check(desk.Office.ShortPayments.Count == 0 && desk.CashOptions().Any(o => o.Route == "Check in the mail" && Near(o.Expected, 1000f)), "the cash card expects the invoice in full");
			Reload();
			int waited = 0;
			var post = friday2;
			while (desk.HouseChecksDue > 0f && waited++ < 10) { post = post.AddDays(1); Dawn(post); }
			Check(waited is >= 1 and <= 4 && desk.Office.ShortPayments.Count == 1 && Near(desk.Office.ShortPayments[0].Face, 1000f), $"both came within {waited} days, and the short one shows when it is opened");
			float due2 = desk.ChecksHere.Sum(c => c.Amount), fares = 0f;
			while (desk.BankBlocked() != null) { post = post.AddDays(1); Dawn(post); }
			Check(desk.BankChecks(out message), message); fares += desk.ErrandTransit.Fare;
			while (desk.Office.Checks.Count > 0) { post = post.AddDays(1); Dawn(post); }
			int delay = LocalSceneRoomService.Day(post) - LocalSceneRoomService.Day(friday2);
			Check(Near(desk.Label.cashReserves, bank - fares + due2) && Near(desk.Label.monthlyRevenue, revenue + due2) && delay <= 7, $"counted once, ${due2:N2}, {delay} days after it fell due");
			foreach (int i in Enumerable.Range(0, 300)) desk.Office.Checks.Add(new MailedCheck { Id = "firm" + i, StopId = house.distributorId, From = "x", Firm = true, Amount = 1f, State = MailedCheckState.Here });
			At(new GameDate(1960, 4, 18)); Check(desk.BankChecks(out _) && desk.Office.Checks.All(c => c.BounceDay == 0), "a house's check never bounces");
			desk.Office.Checks.Clear();

			// ---- a hit through every house: one invoice a week from each, banked as soon as it comes --------------
			desk.Office.ShortPayments.Clear(); label = desk.Label;
			foreach (var s in shops) { var live = Find(s); live.OpenBalance = live.StatementDue = 0f; }   // no shop's check in the count
			var houses = firms.GetIndependentDistributors().OrderBy(h => h.distributorId, StringComparer.Ordinal).ToList();
			label.wholesaleReceivables.Clear();
			float billed = 0f, drawer = 0f, writtenOff = label.lifetimeWholesaleWriteOffs, spent = 0f; bank = label.cashReserves;
			var lags = new System.Collections.Generic.List<int>();
			var hit = new GameDate(1960, 4, 22);
			for (int d = 0; d < 12 * 7 + 14; d++, hit = hit.AddDays(1)) {
				int day0 = LocalSceneRoomService.Day(hit);
				lags.AddRange(desk.Office.Checks.Where(c => c.State == MailedCheckState.Banked && !c.Credited && c.CreditDay <= day0).Select(c => c.CreditDay - c.WrittenDay));
				Dawn(hit);
				if (d % 7 == 0 && d < 12 * 7) {
					foreach (var h in houses) { label.wholesaleReceivables.Add(new WholesaleReceivable(week, h.distributorId, 400f)); billed += 400f; }
					label.outstandingWholesaleReceivables = 400f * houses.Count;
					firms.CollectMaturedWholesaleReceivables(label);
				}
				if (desk.BankBlocked() == null) { spent += desk.ErrandTransit.Fare; desk.BankChecks(out _); }
				drawer = Math.Max(drawer, desk.ChecksOutstanding);
			}
			Check(desk.Office.Checks.Count == 0 && Math.Abs(label.cashReserves - bank + spent + (label.lifetimeWholesaleWriteOffs - writtenOff) - billed) < 1f, $"a hit's ${billed:N0} in invoices all lands or is written off");
			Check(lags.Count == 12 * houses.Count && lags.Max() <= 7, $"{lags.Count} checks counted {lags.Min()} to {lags.Max()} days after the due date, {lags.Average():F1} on average; at most ${drawer:N0} was on paper at once");
			desk.Office.ShortPayments.Clear();

			// ---- a label's answer stays in its envelope ----------------------------------------------------------
			var buyer = firms.GetOperatingLabels().First(l => !l.isPlayerOwned && l.IsActive && l.homeCityId != "detroit");
			int now = LocalSceneRoomService.Day(clock.CurrentDate);
			desk.StageMasterOfferForChecks(new MasterDealOffer { Id = "sealed", BuyerLabelId = buyer.labelId, BuyerName = buyer.labelName, RecordId = "r1", Title = "Sealed", Answer = "", MadeDay = now, ExpiresDay = now + 21,
				Route = MasterRoute.Post, Terms = { new MasterDealTerms { Kind = MasterDealKind.Lease, Advance = 200f, RoyaltyRate = .07f } } });
			desk.StageMasterPassForChecks(new MasterPass { BuyerLabelId = buyer.labelId, RecordId = "r2", Day = now, Reason = "no" });
			desk.StagePlacementOfferForChecks(new SongPlacementOffer { Id = "sealed-song", BuyerLabelId = buyer.labelId, BuyerName = buyer.labelName, SongId = "s1", Title = "Song", Answer = "", MadeDay = now, ExpiresDay = now + 21, Advance = 50f, HoldDays = 56 });
			Check(desk.MasterOffers.Count == 1 && desk.MasterPasses.Count == 1 && desk.PlacementOffers.Count == 1, "without a letter they show");
			foreach (string item in new[] { "r1", "r2", "s1" }) desk.Office.Letters.Add(new MailLetter { From = buyer.labelName, LabelId = buyer.labelId, Item = item, Subject = item, Text = "text " + item, ArrivesDay = now });
			Reload();
			Check(desk.MasterOffers.Count == 0 && desk.MasterPasses.Count == 0 && desk.PlacementOffers.Count == 0 && desk.CashOptions().All(o => o.Route is not ("Master offer" or "Song offer")),
				"behind an unopened letter, neither an offer nor a pass shows, and a save keeps it so");
			Check(!desk.AcceptMasterOffer("sealed", 0, out message) && !desk.AcceptPlacementOffer("sealed-song", out _), "nor can it be signed unread: " + message);
			OpenAll();
			Check(desk.MasterOffers.Count == 1 && desk.MasterPasses.Count == 1 && desk.PlacementOffers.Count == 1, "opened, they are on the books");

			// ---- signed by phone, and signed at theirs ------------------------------------------------------------
			void OpenAll() { foreach (var l in desk.UnopenedLetters.ToList()) desk.OpenLetter(l); }
			desk.Office.Checks.Clear();
			bank = desk.Label.cashReserves;
			var lease = new MasterDeal { Id = "mail-lease", BuyerLabelId = buyer.labelId, BuyerName = buyer.labelName, RecordId = "r3", Title = "Leased", ArtistId = "nobody", ArtistName = "Act", Status = MasterDealStatus.Out,
				Units = 1000, Earned = 300f, Recouped = 200f, ExpiresDay = now + 300, NextStatementDay = now, ActUnitsUnsettled = 1000, Terms = new MasterDealTerms { Kind = MasterDealKind.Lease, Advance = 200f, RoyaltyRate = .07f } };
			desk.StageMasterDealForChecks(lease);
			desk.ProcessMasterDealsForChecks();
			var royalty = desk.Office.Checks.Single(); var statement = desk.Office.Letters.Single();
			Check(Near(royalty.Amount, 100f) && royalty.PayOut > 0f && royalty.ArrivesDay == statement.ArrivesDay && statement.ArrivesDay > now && desk.Label.cashReserves == bank && !desk.UnopenedLetters.Any(),
				$"a statement and its check travel together, and the act's ${royalty.PayOut:N2} waits for it");
			float share = royalty.PayOut;
			post = clock.CurrentDate;
			while (!desk.ChecksHere.Any()) { post = post.AddDays(1); Dawn(post); }
			Check(desk.UnopenedLetters.Count() == 1, "they arrive the same morning");
			while (desk.BankBlocked() != null) { post = post.AddDays(1); Dawn(post); }
			Check(desk.BankChecks(out message), message); bank -= desk.ErrandTransit.Fare;
			while (desk.Office.Checks.Count > 0) { post = post.AddDays(1); Dawn(post); }
			Check(Near(desk.Label.cashReserves, bank + 100f - share), "the act is paid when the check counts");

			GD.Print($"MAIL_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception ex) {
			GD.PrintErr($"MAIL_CHECKS_FAIL after {checks} checks: {ex.Message}\n{ex.StackTrace}");
			GetTree().Quit(1);
		}
	}
}
