using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Early-game directive V2, Phase 1A (§4.1-4.2, F7 wording): release-completion preflight and the CASH OPTIONS card.
/// Read-only throughout: no state, no randomness, no cash, no clock. It reads the same gates the verbs enforce, so
/// an option shown as executable is one the desk would accept now; it never manufactures demand or a buyer.
/// </summary>
public partial class PlayerDesk {
	// ── Solvency timing (F7): checked on the 1st, after the month's bills ───────────────────────────────

	/// <summary>The rule as one sentence, for tooltips, the books and closure text.</summary>
	public const string SolvencyRuleText =
		"The bank checks your cash on the 1st of each month, after that month's overhead is paid. " +
		"Three checks in a row below $0 close the label; so does any check below the overdraft ceiling. " +
		"Any check at or above $0 resets the count.";

	/// <summary>The next solvency check: its date, everything committed before it (<c>Overhead</c>: wages, signed costs,
	/// one-off bills and the month's overhead), and what cash would read then if nothing else came in or went out.</summary>
	public (GameDate Date, int Days, float Overhead, float CashAfter, bool WouldClose, string Outcome, float BackerPayment, float LienPayment) NextSolvencyCheck(float cashNow) {
		var today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		var first = FirstOfNextMonth(today);
		var payroll = OfficePayrollForecast();
		// Everything the sheet lists as committed: wages, signed costs, one-off bills, the month's overhead and tolls.
		float overhead = BillsBeforeCheck(ref payroll, first, cashNow).Where(l => !l.Uncovered).Sum(l => l.Amount);
		float after = cashNow - overhead;
		// A performing-rights statement due that morning is already logged money (OnMonthChanged pays it first).
		after += PerformanceDueBy(LocalSceneRoomService.Day(first));
		// The backer is paid between the overhead and the check, from cash above zero only (§4.3).
		float backerPayment = ForecastBackerPayment(first, after);
		after -= backerPayment;
		float lienPayment = ForecastLienPayment(first, after);
		after -= lienPayment;
		bool close = after < CreditFloor || after < 0f && monthsInTheRed + 1 >= MaxMonthsInTheRed;
		string outcome = after < CreditFloor ? "below the overdraft ceiling: the label closes"
			: after < 0f ? (close ? $"red check {monthsInTheRed + 1} of {MaxMonthsInTheRed}: the label closes" : $"red check {monthsInTheRed + 1} of {MaxMonthsInTheRed}")
			: monthsInTheRed > 0 ? "in the black: the red count resets" : "in the black";
		if (CreditorsActive && after < 0f) {
			close = MastersAtStake(null).Count == 0 && monthsInTheRed + 1 >= BadMonthsToClose;
			outcome = MastersAtStake(null).Count > 0 ? "short: a master is sold to cover it" : close ? "short again with nothing to sell: the label closes" : "short, with nothing left to sell";
		}
		return (first, DaysBetween(today, first), overhead, after, close, outcome, backerPayment, lienPayment);
	}

	/// <summary>The last date money can still count toward survival: the check that would close the label if cash stays
	/// where it is (past it, nothing arriving helps). Null while no check in the visible horizon would close it.</summary>
	public GameDate? ClosureCheckIfNothingChanges() {
		if (Label == null || CreditorsActive) return null;
		var today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		float cash = Label.cashReserves;
		int red = monthsInTheRed;
		var check = FirstOfNextMonth(today);
		var loan = backer != null && !backer.Repaid ? backer.Copy() : null;
		float performanceCounted = 0f;
		var payroll = OfficePayrollForecast();
		for (int i = 0, from = SceneDay; i < 6; i++, check = FirstOfNextMonth(check)) {
			int checkDay = LocalSceneRoomService.Day(check);
			cash -= ForecastOfficeChecks(ref payroll, checkDay - 1, cash);
			var oneOffs = new List<CashLine>();
			AddOneOffBills(oneOffs, from, checkDay);
			from = checkDay;
			cash -= oneOffs.Sum(l => l.Amount) + OverheadOn(checkDay).Overhead;
			if (i == 0) cash -= UnbilledOfficeTolls;
			float performance = PerformanceDueBy(LocalSceneRoomService.Day(check));
			cash += performance - performanceCounted;
			performanceCounted = performance;
			loan?.Settle(check, ref cash);
			if (cash < CreditFloor) return check;
			if (cash < 0f) { if (++red >= MaxMonthsInTheRed) return check; } else red = 0;
		}
		return null;
	}

	private static GameDate FirstOfNextMonth(GameDate d) => d.month == 12 ? new GameDate(d.year + 1, 1, 1) : new GameDate(d.year, d.month + 1, 1);
	private static int DaysBetween(GameDate a, GameDate b) =>
		(int)(new DateTime(b.year, b.month, b.day) - new DateTime(a.year, a.month, a.day)).TotalDays;
	private static GameDate AddDays(GameDate d, int days) { var t = new DateTime(d.year, d.month, d.day).AddDays(days); return new GameDate(t.Year, t.Month, t.Day); }

	// ── §4.1 Release completion preflight ─────────────────────────────────────────────────────────────

	/// <summary>The plant's quoted turnaround for a first run: the forecast plans on the slow end so an overhead date
	/// is not hidden by an optimistic arrival.</summary>
	public const int CompletionPlantDaysForecast = 30;

	public enum CompletionStageKind { Signing, Studio, Pressing }

	/// <summary>One unfunded step on the cheapest credible route to a first deliverable single. Cost is a current quote
	/// where the desk has one and an estimate otherwise (<see cref="Estimate"/>).</summary>
	public sealed record CompletionStage(CompletionStageKind Kind, string Name, float Cost, bool Estimate, string Note);

	public sealed record ReleaseCompletionPlan(float Cash, float SpendNow, IReadOnlyList<CompletionStage> Remaining,
		IReadOnlyList<(GameDate Date, float Overhead)> OverheadBeforeArrival, GameDate LikelyArrival,
		int SellableStock, int PressingsInFlight, float Receivables, string ReadyTitle) {
		public float RemainingCost => Remaining.Sum(s => s.Cost);
		public float CashAfter => Cash - SpendNow;
		/// <summary>Stock on hand, a run in flight or money owed: the warning is qualified, not absolute.</summary>
		public bool HasIncome => SellableStock > 0 || PressingsInFlight > 0 || Receivables > 0.5f;
		public bool Unfunded => Remaining.Count > 0 && CashAfter < RemainingCost;
		/// <summary>The first stage the cash after this spend cannot reach, or null when the route is funded.</summary>
		public CompletionStage FirstUnfunded {
			get {
				float left = CashAfter;
				foreach (var s in Remaining) { if (left < s.Cost) return s; left -= s.Cost; }
				return null;
			}
		}
	}

	/// <summary>
	/// The remaining minimum route to a first deliverable single, read from what the label holds now: an assembled
	/// single needs only its cheapest legal run; two printed masters need a first run; a console session needs nothing
	/// more from the studio; a signed act needs the cheapest bookable local date; no act needs a signing too. Pressings
	/// in flight, stock and receivables are reported alongside so the warning can be qualified (§4.1).
	/// </summary>
	public ReleaseCompletionPlan PreviewReleaseCompletion(float spendNow = 0f, CompletionStageKind? covers = null) {
		if (Label == null || !float.IsFinite(spendNow)) return null;
		var today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		var ownTitles = planned.Select(p => p.Master?.Record?.recordId).Concat(ReleasedRecords.Select(r => r.baseRecord?.recordId))
			.Where(id => id != null && !IsMasterOut(id)).Distinct(StringComparer.Ordinal).ToList();
		int sellable = ownTitles.Sum(id => StockFor(id)?.Remaining ?? 0);
		var inFlight = pressOrders.Where(o => ownTitles.Contains(o.RecordId)).ToList();
		float receivables = EnsureStops().Values.Sum(s => Math.Max(0f, s.OpenBalance)) + (Label.wholesaleReceivables?.Sum(r => r.Amount) ?? 0f) + ChecksOutstanding + DistributorAccountDue;

		var stages = new List<CompletionStage>();
		string readyTitle = null;
		// Assembled and not yet pressed: the cheapest legal run of any of them.
		var unpressed = planned.Where(p => p.Master?.Record != null && !IsMasterOut(p.Master.Record.recordId) &&
			!HasBeenPressed(p.Master.Record.recordId) && PressingOrderFor(p.Master.Record.recordId) == null)
			.Select(p => (Id: p.Master.Record.recordId, Cost: PlayerPressingQuote(MinimumPressRun(p.Master.Record.recordId))))
			.OrderBy(x => x.Cost).ToList();
		bool anyPressed = ownTitles.Any(id => HasBeenPressed(id) || PressingOrderFor(id) != null);
		if (unpressed.Count > 0) {
			readyTitle = TitleForRecord(unpressed[0].Id);
			stages.Add(new(CompletionStageKind.Pressing, $"Press \"{readyTitle}\"", unpressed[0].Cost, false,
				$"first run of {PressMinimumOrder:N0}: ${PressLacquerSetup:N0} lacquers, ${PressShipping:N0} shipping, ${PressVinylPerUnit + PressSleeveLabelPerUnit:F2} a copy"));
		} else if (!anyPressed) {
			bool twoMasters = masters.Count >= 2, onConsole = pendingSession != null;
			if (!twoMasters && !onConsole) {
				var act = Roster.FirstOrDefault();
				if (act == null)
					stages.Add(new(CompletionStageKind.Signing, "Sign an act", 0f, true, "the advance is whatever you agree; the signing reserve must still be left after it"));
				if (covers != CompletionStageKind.Studio) {   // the spend being previewed IS the date: skip quoting rooms
					var quote = CheapestLocalStudioQuote(act);
					stages.Add(new(CompletionStageKind.Studio, "Record an A and a B side", quote.Cost, quote.Estimate, quote.Note));
				}
			}
			stages.Add(new(CompletionStageKind.Pressing, "Press a first run", PlayerPressingQuote(PressMinimumOrder), false,
				$"the plant's minimum of {PressMinimumOrder:N0}; assembling the single costs nothing"));
		}

		GameDate arrival = inFlight.Count > 0 && stages.Count == 0 ? inFlight.Min(o => o.ShownArrives > today ? o.ShownArrives : today) : AddDays(today, CompletionPlantDaysForecast);
		var overhead = new List<(GameDate, float)>();
		var wages = OfficePayrollForecast();
		for (var check = FirstOfNextMonth(today); check <= arrival; check = FirstOfNextMonth(check))
			overhead.Add((check, ForecastOfficeChecks(ref wages, LocalSceneRoomService.Day(check) - 1, Label.cashReserves - spendNow) +
				OfficeMonthlyOverhead + (overhead.Count == 0 ? UnbilledOfficeTolls : 0f)));
		if (covers.HasValue) stages.RemoveAll(s => s.Kind == covers.Value);
		return new ReleaseCompletionPlan(Label.cashReserves, spendNow, stages.AsReadOnly(), overhead.AsReadOnly(), arrival,
			sellable, inFlight.Count, receivables, readyTitle);
	}

	/// <summary>The cheapest date the home sheet would sell for an A and a B side: the cheapest bookable local room at the
	/// minimum hours. Without an act (or with the incremental studio off) it falls back to the budget-room rate.</summary>
	private (float Cost, bool Estimate, string Note) CheapestLocalStudioQuote(SimulatedArtist act) {
		if (act != null && StudioExperience.Enabled) {
			var best = StudioRoomIds().Select(id => StudioOffer(id, act.artistId)).Where(o => o != null && o.Locked == null && o.Local)
				.OrderBy(o => StudioRoomCost(o.Room, MinSessionHours)).FirstOrDefault();
			if (best != null)
				return (StudioBookingRoomCost(best.Room, MinSessionHours, 1, false), false,
					$"{best.Room.Name}, {MinSessionHours}h at ${best.Room.HourlyRate + best.Room.EngineerPremium:N0} an hour; players, singers and extra hours are extra");
		}
		return (SessionCost(StudioTier.Budget, MinSessionHours), true, $"home budget room, {MinSessionHours}h; the actual room quote may differ");
	}

	/// <summary>
	/// The §4.1 warning line for a spend, or null when the route stays funded (or nothing is left to fund). It names the
	/// unfunded stage, and says so plainly when that stage is pressing a single already assembled. Stock, a run in
	/// flight and receivables qualify it. Overhead falling before the likely arrival is named. It never blocks a spend.
	/// </summary>
	public string CompletionWarning(float spendNow, CompletionStageKind? covers = null) {
		var plan = PreviewReleaseCompletion(spendNow, covers);
		if (plan == null || plan.Remaining.Count == 0) return null;
		var gap = plan.FirstUnfunded;
		float overheadDue = plan.OverheadBeforeArrival.Sum(o => o.Overhead);
		bool overheadBites = gap == null && overheadDue > 0f && plan.CashAfter - plan.RemainingCost < overheadDue;
		if (gap == null && !overheadBites) return null;
		string line = gap == null
			? $"After this, the route to a first release is paid for, but ${overheadDue:N0} in bills falls due before a run would arrive ({string.Join(", ", plan.OverheadBeforeArrival.Select(o => o.Date.ToShortString()))})."
			: gap.Kind == CompletionStageKind.Pressing && plan.ReadyTitle != null
				? $"After this, you cannot afford to press any of the singles you have ready (cheapest run ${gap.Cost:N0}, cash after ${plan.CashAfter:N0})."
				: $"After this, {gap.Name.ToLowerInvariant()} is unfunded: the route still needs ${plan.RemainingCost:N0} ({string.Join(" + ", plan.Remaining.Select(s => $"{s.Name.ToLowerInvariant()} ${s.Cost:N0}{(s.Estimate ? " est." : "")}"))}), cash after ${plan.CashAfter:N0}.";
		if (plan.HasIncome)
			line += $" Already working for you: {string.Join(", ", new[] {
				plan.SellableStock > 0 ? $"{plan.SellableStock:N0} copies on hand" : null,
				plan.PressingsInFlight > 0 ? $"{Plural.Of(plan.PressingsInFlight, "run")} at the plant" : null,
				plan.Receivables > 0.5f ? $"${plan.Receivables:N0} owed to you" : null }.Where(s => s != null))}.";
		return line;
	}

	// ── §4.2 Cash options ───────────────────────────────────────────────────────────────────────────

	public enum CashCertainty { Owed, Accepted, Speculative, Blocked }

	/// <summary>One route to cash, as the card shows it. <see cref="Executable"/> means the desk would accept the action
	/// now (prerequisites met, affordable, in reach, and paying before the closing check); the money itself may still
	/// depend on a buyer, as <see cref="Certainty"/> says.</summary>
	public sealed record CashOption(string Route, string Action, string Prerequisite, float Cost, float Expected,
		GameDate? CashDate, CashCertainty Certainty, bool Executable, string Why);

	/// <summary>
	/// The CASH OPTIONS card (§4.2): every current route with its prerequisites, cost, expected cash, date and certainty.
	/// It can be empty -- that is the honest answer for an exhausted business. Speculative routes (a cold pitch, a
	/// distribution pitch) are never shown as assured; a route that pays only after the closing check is marked too late.
	/// </summary>
	public IReadOnlyList<CashOption> CashOptions() {
		var list = new List<CashOption>();
		if (Label == null) return list;
		var today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		GameDate? closing = ClosureCheckIfNothingChanges();
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		string home = Label.homeCityId;
		bool TooLate(GameDate? when) => closing.HasValue && when.HasValue && when.Value >= closing.Value;
		string Late(GameDate? when) => TooLate(when) ? $" Too late: the {closing.Value.ToShortString()} check comes first." : "";
		(int Hours, float Gas) Trip(string cityId) => cityId == CurrentCityId ? (0, 0f) : TravelQuote(CurrentCityId ?? home, cityId); // gas, or the fare

		// Money already owed at the counters: collected by turning up in that town.
		foreach (var town in EnsureStops().Values.Where(s => s.OpenBalance > 0.5f).GroupBy(s => s.CityId)) {
			float owed = town.Sum(s => s.OpenBalance);
			var trip = Trip(town.Key);
			bool reach = trip.Hours == 0 || CanReachCity(town.Key);
			bool afford = town.Key == home || Label.cashReserves >= trip.Gas; // the drive home always goes, on the tab
			var when = trip.Hours > MaxStudioDriveHours ? AddDays(today, 1) : today;
			list.Add(new("Collect account balances", $"Work or revisit {CityName(town.Key)}", trip.Hours == 0 ? "in town" : $"{trip.Hours}h {(ActiveMode switch { TransportMode.Bus => "by bus", TransportMode.Taxi => "by cab", _ => "drive" })}",
				trip.Gas, owed, when, CashCertainty.Owed, reach && afford && !TooLate(when),
				(!reach ? "Out of range." : !afford ? $"{(ActiveMode == TransportMode.Car ? "Gas" : "The fare,")} ${trip.Gas:N0} is more than you have." : "Dealers settle what they owe when you call.") + Late(when)));
		}

		// Checks in the office are paper until the bank has them; the rest of the statement money comes around the 10th.
		if (ChecksHere.Any() && AtHome) {
			int bank = SceneDay;
			while (!BankDay(bank) || bank == SceneDay && NowMinute >= BankCloses) bank++;
			var counts = LocalSceneRoomService.Date(BankBusinessDay(bank, 1));
			list.Add(new("Bank the checks", $"Take {Plural.Of(ChecksHere.Count(), "check")} to the bank", "before 3 PM on a weekday", 0f,
				ChecksHere.Sum(c => c.Amount), counts, CashCertainty.Owed, !TooLate(counts), "The money counts the next business day." + Late(counts)));
		}
		if (ChecksAtBank > 0f) {
			var counts = LocalSceneRoomService.Date(Office.Checks.Where(c => c.State == MailedCheckState.Banked && !c.Credited).Max(c => c.CreditDay));
			list.Add(new("Checks at the bank", "Wait for the deposit to count", "already deposited", 0f, ChecksAtBank, counts, CashCertainty.Owed, !TooLate(counts),
				"Nothing more to do." + Late(counts)));
		}
		foreach (var check in Office.Checks.Where(c => c.State == MailedCheckState.InMail && c.Firm)) {
			var counts = CheckCounts(Math.Max(SceneDay, check.WrittenDay), DistanceModel.GetCityByName(check.Town ?? "")?.cityId);
			list.Add(new("Check in the mail", "Wait for the post", check.From, 0f, Math.Max(check.Face, check.Amount), counts, CashCertainty.Owed, !TooLate(counts),
				(check.Face > 0f ? "The invoice is due. Houses can short-pay." : "They have paid; it has to come and be banked.") + Late(counts)));
		}
		float statements = EnsureStops().Values.Sum(s => Math.Min(s.StatementDue, s.OpenBalance));
		if (statements >= SmallestCheck) {
			var due = new GameDate(today.year, today.month, Math.Max(13, Math.Min(today.day, 28)));
			list.Add(new("Monthly statements", "Wait for the checks", "accounts pay around the 10th", 0f, statements, due, CashCertainty.Owed, !TooLate(due),
				"Some skip a month, and a check has to be banked." + Late(due)));
		}

		foreach (var account in Office.DistributorAccounts.Where(a => a.Due >= .01f)) {
			var counts = CheckCounts(LocalSceneRoomService.Day(NextStatementDay(today)), DistributorOf(account.DistributorId)?.homeCityId);
			list.Add(new("Distributor's account", "Wait for the monthly statement", DistributorName(account.DistributorId), 0f, account.Due, counts, CashCertainty.Owed, !TooLate(counts),
				"They send a statement and a check on the 1st." + Late(counts)));
		}

		// Wholesale paper: due on its own date, or sold now at a discount.
		var ordered = OrderedReceivables();
		for (int i = 0; i < ordered.Count; i++) {
			var r = ordered[i].Receivable;
			var due = AddDays(today, Math.Max(0, r.DueWeek - week) * 7);
			if (ChecksByMail) due = CheckCounts(LocalSceneRoomService.Day(due), HouseTown(r.DistributorId));
			float rate = FactorRatePreview(i);
			list.Add(new("Wholesale invoice", "Wait for the due date", HouseFor(r.DistributorId)?.distributorName ?? "a house", 0f, r.Amount, due,
				CashCertainty.Owed, !TooLate(due), "They mail a check when it falls due, and can short-pay or hold back against returns." + Late(due)));
			list.Add(new("Factor an invoice", "Sell the invoice now", "outstanding wholesale paper", r.Amount * (1f - rate), r.Amount * rate, today,
				CashCertainty.Accepted, true, $"{rate:P0} on the dollar, today."));
		}

		// Orders already placed: dealers asking for copies, COD when delivered.
		foreach (var group in inboundCalls.GroupBy(c => c.RecordId)) {
			int onHand = StockFor(group.Key)?.Remaining ?? 0;
			int asked = group.Sum(c => c.RequestedQty);
			var expires = AddDays(today, Math.Max(0, group.Min(c => c.ExpiresWeek) - week) * 7);
			bool stocked = onHand > 0 && !IsMasterOut(group.Key);
			list.Add(new("Deliver called-in orders", $"Deliver \"{TitleForRecord(group.Key)}\"", $"{Plural.Of(group.Count(), "account")} asked for {asked:N0}",
				0f, Math.Min(asked, onHand) * DealerPrice, today, CashCertainty.Accepted, stocked,
				stocked ? $"Dealers asked; COD or consignment on delivery. Calls lapse around {expires.ToShortString()}."
					: onHand <= 0 ? "Nothing pressed on hand to deliver." : "The master is out."));
		}

		// Stock on hand, sold by pitching at counters: real, but every dealer can pass.
		foreach (string id in planned.Select(p => p.Master?.Record?.recordId).Concat(ReleasedRecords.Select(r => r.baseRecord?.recordId))
			.Where(id => id != null).Distinct(StringComparer.Ordinal)) {
			int onHand = StockFor(id)?.Remaining ?? 0;
			if (onHand <= 0 || IsMasterOut(id)) continue;
			int accounts = StopsInCity(CurrentCityId ?? home).Count(s => s.Kind is StopKind.Shop or StopKind.Op && s.LastApproachDate != today && !s.PassedRecordIds.Contains(id));
			list.Add(new("Sell stock on hand", $"Pitch \"{TitleForRecord(id)}\" at the counters", $"{onHand:N0} copies on hand, {Plural.Of(accounts, "account")} here not yet tried today",
				0f, 0f, today, CashCertainty.Speculative, accounts > 0, accounts > 0 ? "A buyer can take a handful or pass; nothing is promised." : "Every account here has been worked today or passed."));
		}

		// Early-game F1: a table at a room's show night -- cash at list on the night, if the show goes ahead and anyone buys.
		if (PressedSinglesOnHand().Any() && RoomTableNights(CurrentCityId ?? home).FirstOrDefault() is { } tableNight) {
			GameDate night = LocalSceneRoomService.Date(tableNight.Bill.Day);
			list.Add(new("Work a room's table", tableNight.Room.Name, tableNight.OwnAct ? "your act is on the bill" : $"table rights, the room takes {tableNight.Rights.Cut:P0}",
				0f, 0f, night, CashCertainty.Speculative, !TooLate(night), $"{night.ToShortString()} from {Clock12(tableNight.Bill.StartHour - 1)}; sells to whoever came, and nothing if the bill falls through." + Late(night)));
		}

		// Act buy-in: cash today at a deep discount, where an act has enough of its own single on hand.
		foreach (var (artist, recordId, title, onHand) in BuyInEligible()) {
			int take = Math.Min(ArtistBuyInMax, onHand);
			list.Add(new("Artist buy-in", $"{artist.stageName} buys \"{title}\"", $"{onHand:N0} on hand (minimum {ArtistBuyInMin})", 0f, take * ArtistBuyInPrice,
				today, CashCertainty.Accepted, AtHome, AtHome ? $"${ArtistBuyInPrice:F2} a copy, cash today; no chart credit." : "Back at the office only."));
		}

		// §5: master deals -- an open offer is money agreed if you sign; shopping a title is speculative.
		list.AddRange(MasterDealCashOptions(today, TooLate, Late));
		// §7.2: song placements -- an open offer is an advance agreed if you sign; a statement is owed; plugging a song is speculative.
		list.AddRange(PlacementCashOptions(today, TooLate, Late));
		// Radio plays of the label's songs already logged: the publisher's half, owed on the society's next statement.
		list.AddRange(PublishingCashOptions(today, TooLate, Late));
		// The plant's credit run (§1.2).
		foreach (var rec in ReleasedRecords) {
			string id = rec.baseRecord?.recordId;
			if (id == null || IsMasterOut(id)) continue;
			if (PlantCreditEligible(id))
				list.Add(new("Plant credit run", $"\"{TitleForRecord(id)}\"", $"open calls for {OpenCallDemand(id):N0}", 0f, 0f, null, CashCertainty.Accepted, AtHome,
					$"{PlantCreditQuantity:N0} copies with no cash down; ${PlayerPressingQuote(PlantCreditQuantity, HasBeenPressed(id)):N0} is due in {PlantCreditTermWeeks} weeks. Stock, not cash."));
		}

		// F5: nights the label booked pay its commission out of the act's fee, the morning after each set is played. Tours
		// and the performers' own gigs pay the label nothing.
		foreach (var n in BookedNightsAhead()) {
			if (n.Estimate <= 0f) continue;
			var next = LocalSceneRoomService.Date(n.FirstDay + 1);
			list.Add(new("Booked engagements", $"{n.Act.stageName} at {n.Room.Name}: {Plural.Of(n.Nights, "night")}", $"first {LocalSceneRoomService.Date(n.FirstDay).ToShortString()}",
				0f, n.Estimate, next, CashCertainty.Accepted, !TooLate(next),
				$"About ${n.Estimate:N0} in all: {LocalSceneRoomService.BookingCommissionRate:P0} of the act's fee for each night played, paid the morning after. The door sets the fee; a night can fall through." + Late(next)));
		}
		// §7.1: paid demos. A booked one pays its fee when you produce it; tonight's unsigned acts are a pitch.
		foreach (var job in demoJobs.Where(j => j.Status == DemoStatus.Booked)) {
			var day = LocalSceneRoomService.Date(job.Day);
			list.Add(new("Produce a booked demo", $"{job.ArtistName} at {job.RoomName}", $"{day.ToShortString()} from {Clock12(job.StartHour)}, {job.Hours}h; you have to be there",
				0f, job.Fee, day, CashCertainty.Accepted, !TooLate(day),
				$"Their deposit pays the room and the dub; your ${job.Fee:N0} is paid on delivery. Miss it and you pay the room yourself." + Late(day)));
		}
		if (DemoProspects(CurrentCityId ?? home).FirstOrDefault(p => p.Block == null) is { Act: not null } pitch) {
			var quote = DemoQuoteFor(pitch.Act);
			var day = LocalSceneRoomService.Date(quote.Day);
			list.Add(new("Pitch a paid demo", $"{pitch.Act.stageName}, on at {SceneRoomCatalog.Get(pitch.Bill.RoomId)?.Name} tonight", $"{TaskTime(DemoOfferMinutes)} between sets",
				0f, quote.Fee, day, CashCertainty.Speculative, !TooLate(day),
				$"${quote.Gross:N0} to them; your ${quote.Fee:N0} is paid when you produce it on {day.ToShortString()}. They can say no." + Late(day)));
		}

		// §4.3: one backer agreement. An open offer is money agreed if you sign; before the meeting it's an ask.
		if (backer == null && BackerProspectFor() is { } prospect) {
			if (PendingBackerOffer is { } offer) {
				var best = offer.Terms.OrderByDescending(t => t.Principal).First();
				list.Add(new("Backer's offer", $"Sign with {prospect.Name}", string.Join("; ", offer.Terms.Select(t => $"{t.Answer.ToLowerInvariant()}: ${t.Principal:N0} at {t.Rate:P0}")),
					0f, best.Principal, today, CashCertainty.Accepted, true,
					$"Paid over when you shake on it. A loan, not income: {BackerInstallments} monthly payments from {BackerGraceFirsts} months out. Open until {offer.Expires.ToShortString()}."));
			} else {
				string block = BackerMeetingBlock(prospect);
				bool refused = backerRefusal is { } r && r.Evidence == BackerEvidence();
				// He says what he wants up front; a meeting without it is a certain no, so it isn't offered as a route.
				bool unmet = !refused && EvaluateBacker(prospect).Refusal != null;
				list.Add(new("Ask a backer", $"Meet {prospect.Name}, {prospect.Title}", $"{BackerMeetingHours}h {prospect.Where}, {prospect.Hours}; wants {prospect.Wants}",
					0f, prospect.Capacity, today, refused || unmet ? CashCertainty.Blocked : CashCertainty.Speculative, !refused && !unmet && block == null && !TooLate(today),
					(refused ? backerRefusal.Value.Reason : unmet ? $"Not yet: he wants {prospect.Wants}."
						: block ?? $"Up to ${prospect.Capacity:N0}, sized to what finishing a release needs; he may offer less.") + Late(today)));
			}
		}
		return list.AsReadOnly();
	}

	private bool CanReachCity(string cityId) {
		var from = DistanceModel.GetCityById(CurrentCityId ?? Label?.homeCityId); var to = DistanceModel.GetCityById(cityId);
		return from != null && to != null && CanReach(from, to);
	}
}
