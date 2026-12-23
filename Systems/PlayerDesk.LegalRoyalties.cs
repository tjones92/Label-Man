using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Your quarter with one act: what it earned, and what the statement will say if it's shaded.</summary>
public sealed record ShadeRead(int Quarter, string ArtistId, string Act, float Owed, float Cut);

/// <summary>An act that left with time still on its contract, and whether you've sued.</summary>
public sealed record WalkOut {
	public string ArtistId { get; set; }
	public string Act { get; set; }
	public string RivalId { get; set; }
	public string Rival { get; set; }
	public int Day { get; set; }
	public float Unrecouped { get; set; }
	public float Royalty { get; set; }
	public int WeeksLeft { get; set; }
	public bool InBreach { get; set; }
	public bool Sued { get; set; }
}

// ============================================================================================
// ROYALTY TROUBLE (LegalDepartmentDesign.md slice 3).
//
// Everything here starts from the royalty ledger in PlayerDesk.Royalties.cs: a quarter that was never paid, a statement that was
// shaded, or copies that came back after the act had been paid for them. A broken contract is one the act can leave, and an act
// that leaves with time on a sound one can be sued.
// ============================================================================================
public partial class PlayerDesk {
	private const int UnpaidPatienceDays = 10, AuditDaysAfterClose = 20, SuitWindowDays = 90;
	public const float ShadeFraction = .25f, SuitFilingFee = 75f, StoppableGuarantee = 6000f;
	private const float WalkOutLoyalty = .2f;
	private const int WalkOutCopies = 15000;

	private static SimulatedArtist ActOf(string artistId) => artistId == null ? null : ArtistManager.Instance?.GetArtist(artistId);
	private bool OnRoster(SimulatedArtist act) => act != null && Label != null && act.labelId == Label.labelId;
	private static string SpeaksFor(SimulatedArtist act) => !string.IsNullOrEmpty(act?.managerName) ? act.managerName : act?.stageName ?? "The act";
	private float LongOverdue(string artistId) => Catalog.Owed.Where(o => o.ArtistId == artistId && SceneDay > RoyaltyDueDay(o.Quarter) + UnpaidPatienceDays).Sum(o => o.Amount);
	private float Overdue(string artistId) => Catalog.Owed.Where(o => o.ArtistId == artistId && SceneDay > RoyaltyDueDay(o.Quarter)).Sum(o => o.Amount);
	private int ActCopies(string artistId) => (int)Math.Min(int.MaxValue, ReleasedRecords.Where(r => r.baseRecord?.artistId == artistId).Sum(r => (long)r.totalUnitsSold));
	private static float ActLoyalty(SimulatedArtist act) => act.members.Where(m => m.isActive).Select(m => m.loyalty).DefaultIfEmpty(.5f).Average();

	// ---- a quarter nobody paid --------------------------------------------------------------------------------------

	private void FindRoyaltyMatters() {
		foreach (string id in Catalog.Owed.Select(o => o.ArtistId).Where(id => !string.IsNullOrEmpty(id)).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList()) {
			if (ActOf(id) is not { } act) continue;
			float owed = Money(LongOverdue(id));
			if (owed < 25f || Legal.Matters.Any(m => m.Kind == MatterKind.UnpaidRoyalties && m.ArtistId == id && Live(m))) continue;
			// A broken contract doesn't wait for a quiet desk, but the first year's letters are still counted.
			if (!RoomForMatter()) return;
			var quarters = RoyaltyBills().Where(b => b.Overdue && Catalog.Owed.Any(o => o.Quarter == b.Quarter && o.ArtistId == id)).Select(b => b.Name).ToList();
			OpenMatter(new LegalMatter { Kind = MatterKind.UnpaidRoyalties, Other = SpeaksFor(act), OtherId = id, ArtistId = id,
				Cause = $"{act.stageName} {ActGrammar.Verb(act, "is", "are")} owed ${owed:N2} for {string.Join(" and ", quarters)}, and the cheque never went out.",
				Claim = $"Under the recording agreement with {act.stageName} your company was obliged to account and pay within forty-five days of the close of each quarter. No payment has been received for {string.Join(" and ", quarters)}. " +
					$"By our reckoning ${owed:N2} is due. Failing payment my client will regard the agreement as broken, and will consider themselves at liberty.",
				Principal = owed, Demand = owed, Exposure = owed * 1.75f + 250f, Strength = .95f }, "Artist's representative");
		}
	}

	/// <summary>The cheques went out through the files after the letter came. There's nothing left to argue about.</summary>
	private void WatchRoyaltyMatters() {
		foreach (var m in Legal.Matters.Where(m => Live(m) && m.Kind == MatterKind.UnpaidRoyalties && Overdue(m.ArtistId) < .01f).ToList()) {
			m.Paid += m.Principal;
			CloseMatter(m, MatterOutcome.Paid, $"{m.Other} has the cheque and has dropped it.");
		}
	}

	/// <summary>Whatever was paid under the folder settles the back quarters. They were booked as a cost when the copies sold, so
	/// they aren't booked twice.</summary>
	private void SettleBackRoyalties(LegalMatter m) {
		var lines = Catalog.Owed.Where(o => o.ArtistId == m.ArtistId && SceneDay > RoyaltyDueDay(o.Quarter)).ToList();
		float cleared = Money(lines.Sum(o => o.Amount));
		foreach (var line in lines) Catalog.Owed.Remove(line);
		Label.monthlyExpenses -= Math.Min(cleared, m.Paid + (Legal.Debts.FirstOrDefault(d => d.Matter == m.Number)?.Remaining ?? 0f));
	}

	// ---- the act goes -----------------------------------------------------------------------------------------------

	/// <summary>The act is free of its contract. Its records stay yours.</summary>
	private void LetActGo(SimulatedArtist act, string why) {
		if (!OnRoster(act)) return;
		ArtistManager.Instance?.DropArtist(act, YearNow, Label, ArtistDropReason.Voluntary);
		maturedNotified.Remove(act.artistId);
		if (PendingRenewal?.Artist == act) PendingRenewal = null;
		Note($"{act.stageName} {ActGrammar.Verb(act, "is", "are")} off the label. {why}");
	}

	/// <summary>The label that would take this act tomorrow. Reads; signs nobody.</summary>
	private AILabel WhoWouldTake(SimulatedArtist act) {
		// Rivals only look at an act that's free, so for the length of the question it is.
		var (home, state, reason) = (act.labelId, act.careerState, act.lastDropReason);
		(act.labelId, act.careerState, act.lastDropReason) = (null, CareerState.Dropped, ArtistDropReason.Voluntary);
		try { return RosterManager.Instance?.FindRivalToPlayer(act, TimeManager.Instance.CurrentDate); }
		finally { (act.labelId, act.careerState, act.lastDropReason) = (home, state, reason); }
	}

	/// <summary>Once a month: an act with a hit, time left on its paper and no loyalty left goes to whoever will have it.</summary>
	private void WatchWalkOuts() {
		if (LocalSceneRoomService.Date(SceneDay).day != 1 || Label.roster == null) return;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		foreach (var act in Label.roster.Where(a => a != null).OrderBy(a => a.artistId, StringComparer.Ordinal).ToList()) {
			int left = act.contractExpiresWeek - week;
			if (left < 13 || ActCopies(act.artistId) < WalkOutCopies || ActLoyalty(act) >= WalkOutLoyalty || ActStopped(act.artistId)) continue;
			if (WhoWouldTake(act) is not { } rival) continue;
			WalkOutTo(act, rival, left);
			return;
		}
	}

	private void WalkOutTo(SimulatedArtist act, AILabel rival, int weeksLeft) {
		bool breach = Overdue(act.artistId) > .01f || Legal.Matters.Any(m => Live(m) && m.ArtistId == act.artistId && m.Kind is MatterKind.UnpaidRoyalties or MatterKind.Audit);
		Legal.WalkOuts.Add(new() { ArtistId = act.artistId, Act = act.stageName, RivalId = rival.labelId, Rival = rival.labelName, Day = SceneDay, Unrecouped = Money(act.unrecoupedAdvance),
			Royalty = act.royaltyRate, WeeksLeft = weeksLeft, InBreach = breach });
		LetActGo(act, "");
		RosterManager.Instance?.TrySignAsRivalToPlayer(act, TimeManager.Instance.CurrentDate, rival.labelId);
		string text = $"{act.stageName} {ActGrammar.Verb(act, "has", "have")} walked out with {weeksLeft / 52f:0.#} years left on the contract and signed with {rival.labelName}." +
			(breach ? " You hadn't paid them, so there isn't much a judge will do for you." : $" You have {SuitWindowDays / 30} months to sue. The folder is under STAFF → LEGAL.");
		AddOfficePaper("An act has walked out", text);
		Note(text);
		FlagSkipStop($"{act.stageName} walked out", EventType.Reminder);
	}

	public IEnumerable<WalkOut> WalkOutsToSue => Legal.WalkOuts.Where(w => !w.Sued && SceneDay - w.Day <= SuitWindowDays);

	/// <summary>Whether a judge will hold this act to its paper. California won't without a yearly guarantee.</summary>
	private bool JudgeCanHold(string artistId) => Label?.homeCityId is not ("los_angeles" or "san_francisco") || PaperFor(artistId).Guarantee >= StoppableGuarantee;

	public string SuitPrimer(WalkOut w) => (w.InBreach ? "They'll say you broke it first, and they'd be right. " : "The contract was good and it had time to run. ") +
		(JudgeCanHold(w.ArtistId) ? "A judge can hold them to it." : $"A California judge won't stop a singer working for somebody else unless you guaranteed ${StoppableGuarantee:N0} a year. All you can get is money.");

	public bool SueWalkOut(string artistId, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var w = WalkOutsToSue.LastOrDefault(x => x.ArtistId == artistId);
		if (w == null) { message = "It's too late to sue over that one."; return false; }
		if (!SpendOnSuit(out message)) return false;
		w.Sued = true;
		float worth = Money(Math.Max(500f, w.Unrecouped + ActCopies(artistId) * .02f));
		OpenSuit(new LegalMatter { Kind = MatterKind.WalkOut, Other = w.Rival, OtherId = w.RivalId, ArtistId = artistId, Principal = w.Unrecouped, Demand = worth, Exposure = worth * 1.5f,
			Strength = w.InBreach ? .12f : .72f, Cause = $"{w.Act} left for {w.Rival} with {w.WeeksLeft} weeks still on your contract." }, out message);
		return true;
	}

	private bool SpendOnSuit(out string message) {
		message = null;
		if (Label.cashReserves < SuitFilingFee) { message = $"It costs ${SuitFilingFee:F0} to file."; return false; }
		if (!DeskSpendMinutes(60)) { message = "It takes an hour to draw up, and there isn't one left today."; return false; }
		OfficeExpense(SuitFilingFee);
		return true;
	}

	/// <summary>A suit of your own: filed today, heard on the court's calendar.</summary>
	private LegalMatter OpenSuit(LegalMatter m, out string message) {
		m.Number = ++Legal.LastNumber;
		m.Yours = true;
		m.Stage = MatterStage.Filed;
		m.OpenedDay = m.FiledDay = SceneDay;
		m.Demand = Money(m.Demand); m.Exposure = Money(m.Exposure); m.Principal = Money(m.Principal);
		m.Strength = Math.Clamp(m.Strength, .02f, .98f);
		m.Public = RulesFor(m.Kind).Weight >= MatterWeight.Dangerous;
		Legal.Matters.Add(m);
		var rules = RulesFor(m.Kind);
		m.HearingDay = m.DeadlineDay = OfficeBusinessDay(SceneDay + rules.HearFrom + (int)(MatterUnit(m, "calendar") * (rules.HearTo - rules.HearFrom)), 1);
		message = $"You've sued {m.Other}. It's heard on {DayText(m.HearingDay)}.";
		m.Log.Add($"{DayText(SceneDay)}: {m.Cause}");
		m.Log.Add($"{DayText(SceneDay)}: {message}");
		AddOfficePaper("Complaint filed", message);
		Note(message);
		Changed?.Invoke();
		return m;
	}

	/// <summary>Offers to settle your own suit for part of the money before it's heard.</summary>
	public bool SettleYourSuit(int number, out string message) {
		if (!TryMatter(number, 20, out var m, out message)) return false;
		if (!m.Yours || m.Bargained.HasValue) { message = "They've given you their answer."; return false; }
		DeskSpendMinutes(20);
		m.Bargained = BargainOffer.LessMoney;
		if (MatterUnit(m, "settle") < m.Strength * .8f + (m.Counsel ? .1f : 0f)) {
			float got = CollectFrom(m, m.Demand * .5f);
			message = $"{m.Other} paid ${got:N2} to be rid of it.";
			CloseMatter(m, MatterOutcome.Settled, message);
		} else {
			message = $"{m.Other} would sooner see you in court.";
			m.Log.Add($"{DayText(SceneDay)}: {message}");
			Note(message);
		}
		Changed?.Invoke();
		return true;
	}

	/// <summary>Money from the other side, out of their own bank and never more than half of what's in it.</summary>
	private float CollectFrom(LegalMatter m, float amount) {
		var firm = CompetitorManager.Instance?.GetLabel(m.OtherId);
		float got = Money(firm == null ? amount * .4f : Math.Clamp(firm.cashReserves * .5f, 0f, amount));
		if (firm != null && got > 0f) CompetitorManager.Instance.RecordExpense(firm, got);
		Label.cashReserves += got;
		Label.monthlyRevenue += got;
		m.Paid += got;
		return got;
	}

	private void RuleYourSuit(LegalMatter m, bool won) {
		if (!won) { CloseMatter(m, MatterOutcome.Lost, $"The judge found for {m.Other}. You get nothing."); return; }
		float got = CollectFrom(m, Math.Max(m.Principal, m.Exposure * (.5f + .5f * MatterUnit(m, "award"))));
		string back = m.Kind == MatterKind.WalkOut ? HoldToPaper(m) : null;
		CloseMatter(m, MatterOutcome.Won, $"The judge found for you against {m.Other}. You collected ${got:N2}.{(back == null ? "" : " " + back)}");
	}

	/// <summary>The judge holds the act to the time it had left. It comes back, and it isn't pleased.</summary>
	private string HoldToPaper(LegalMatter m) {
		var w = Legal.WalkOuts.LastOrDefault(x => x.ArtistId == m.ArtistId);
		var act = ActOf(m.ArtistId);
		if (w == null || act == null || act.labelId != w.RivalId || act.lifecycleStatus != ArtistLifecycleStatus.Active || !Label.HasRosterSpace) return null;
		if (!JudgeCanHold(m.ArtistId)) return $"{act.stageName} {ActGrammar.Verb(act, "stays", "stay")} where they are.";
		var rival = CompetitorManager.Instance?.GetLabel(w.RivalId);
		ArtistManager.Instance.DropArtist(act, YearNow, rival, ArtistDropReason.Voluntary);
		int years = Math.Max(1, (int)Math.Ceiling(w.WeeksLeft / 52f));
		Label.SignArtist(act, YearNow, new ContractTermSheet(0f, w.Royalty, years, 0, act.labelOwnsPublishing, act.artistCreativeControl, 0f, act.manager, act.managerName, ""));
		ArtistManager.Instance.SignArtist(act, Label.labelId, YearNow);
		foreach (var member in act.members.Where(x => x.isActive)) member.loyalty = Math.Max(member.loyalty, WalkOutLoyalty + .05f);
		return $"{act.stageName} {ActGrammar.Verb(act, "has", "have")} to finish the contract with you.";
	}

	// ---- two sets of books ------------------------------------------------------------------------------------------

	/// <summary>Quarters just closed and not yet paid whose statements could be shaded, by act.</summary>
	public IEnumerable<ShadeRead> ShadeReads() => !SchemeOpen(SchemeKind.TwoSetsOfBooks) ? Enumerable.Empty<ShadeRead>()
		: Catalog.Owed.Where(o => SceneDay >= QuarterEnd(o.Quarter) && o.Amount >= 20f && ActOf(o.ArtistId) != null && !Legal.Schemes.Any(s => s.Kind == SchemeKind.TwoSetsOfBooks && s.SubjectId == o.ArtistId && s.Quarter == o.Quarter))
			.Select(o => new ShadeRead(o.Quarter, o.ArtistId, ActOf(o.ArtistId).stageName, Money(o.Amount), Money(o.Amount * ShadeFraction)));

	public SchemeOffer ShadeOffer(ShadeRead read) => read == null || !SchemeOpen(SchemeKind.TwoSetsOfBooks) ? null : new(SchemeKind.TwoSetsOfBooks, $"SHADE IT BY ${read.Cut:N0}",
		$"One set of books for you and one for {read.Act}. A few thousand copies never got sold. Who's going to count them?",
		SuitSays($"You'd save ${read.Cut:N0}. If their accountant finds it, a judge can give them three times that and the act, and it's in your own handwriting."));

	public bool ShadeStatement(int quarter, string artistId, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var read = ShadeReads().FirstOrDefault(r => r.Quarter == quarter && r.ArtistId == artistId);
		if (read == null) { message = "There's no statement there to change."; return false; }
		if (!DeskSpendMinutes(45)) { message = "There isn't time today."; return false; }
		var due = Catalog.Owed.First(o => o.Quarter == quarter && o.ArtistId == artistId);
		due.Amount -= read.Cut;
		Label.monthlyExpenses -= read.Cut;
		var scheme = WriteScheme(SchemeKind.TwoSetsOfBooks, artistId, null, read.Cut, $"{read.Act}'s Q{quarter % 4 + 1} {quarter / 4} statement came out low.", RoyaltyClerkName, RoyaltyClerkName == null ? FrontDeskName : null);
		scheme.Quarter = quarter;
		message = $"{read.Act}'s statement now says ${read.Owed - read.Cut:N2}. The real one is in your bottom drawer.";
		Changed?.Invoke();
		return true;
	}

	public float ShadedFrom(string artistId) => Money(Legal.Schemes.Where(s => s.Kind == SchemeKind.TwoSetsOfBooks && s.SubjectId == artistId && s.FoundDay == 0).Sum(s => s.Amount));

	/// <summary>Puts the money back on the next statement, before anybody asks.</summary>
	public bool MakeStatementGood(string artistId, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		float amount = ShadedFrom(artistId);
		if (amount <= 0f) { message = "Their statements are right."; return false; }
		if (Legal.Matters.Any(m => Live(m) && m.Kind == MatterKind.Audit && m.ArtistId == artistId)) { message = "It's too late for that. Their accountant has it."; return false; }
		if (!DeskSpendMinutes(20)) { message = "There isn't time today."; return false; }
		OweRoyalty(artistId, amount);
		Label.monthlyExpenses += amount;
		ClearShade(artistId);
		message = $"${amount:N2} goes back on {ActOf(artistId)?.stageName}'s next statement as a correction.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private void ClearShade(string artistId) {
		foreach (var s in Legal.Schemes.Where(s => s.Kind == SchemeKind.TwoSetsOfBooks && s.SubjectId == artistId && s.FoundDay == 0)) s.FoundDay = SceneDay;
	}

	// ---- the audit --------------------------------------------------------------------------------------------------

	/// <summary>How likely somebody is to go through the books this quarter: who manages the act, what the contract says, who has
	/// left your office knowing, and how big the gap is.</summary>
	private float AuditChance(SimulatedArtist act) {
		float chance = act.manager switch { ManagerArchetype.Shark => .3f, ManagerArchetype.Visionary => .22f, ManagerArchetype.Svengali => .12f, ManagerArchetype.LocalHustler => .06f, _ => .02f };
		if (PaperFor(act.artistId).Inspect) chance += .15f;
		var shades = Legal.Schemes.Where(s => s.Kind == SchemeKind.TwoSetsOfBooks && s.SubjectId == act.artistId && s.FoundDay == 0).ToList();
		if (shades.Any(s => s.Loose != null)) chance += .3f;
		return Math.Min(.85f, chance + .05f * shades.Count);
	}

	private void AuditsAtDawn() {
		int quarter = QuarterOf(SceneDay) - 1;
		if (SceneDay != QuarterEnd(quarter) + AuditDaysAfterClose) return;
		var acts = Catalog.Owed.Select(o => o.ArtistId).Concat(Legal.Schemes.Where(s => s.Kind == SchemeKind.TwoSetsOfBooks).Select(s => s.SubjectId)).Concat(Label.roster.Where(a => a != null).Select(a => a.artistId))
			.Where(id => !string.IsNullOrEmpty(id)).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList();
		foreach (var act in acts.Select(ActOf).Where(a => a != null)) {
			if (ActCopies(act.artistId) < HitCopies || Legal.Matters.Any(m => Live(m) && m.ArtistId == act.artistId)) continue;
			if (MixedUnit($"{BandLife.WorldSeed}|audit|{Label.labelId}|{act.artistId}|{quarter}") >= AuditChance(act)) continue;
			RunAudit(act);
			if (Legal.Matters.Count > 0 && Legal.Matters[^1].OpenedDay == SceneDay) return;
		}
	}

	/// <summary>Their accountant reads the ledger. It shows what's there: a shaded statement, an overpayment, or nothing.</summary>
	private void RunAudit(SimulatedArtist act) {
		float shaded = ShadedFrom(act.artistId), over = Legal.Overpaid.TryGetValue(act.artistId, out float o) ? Money(o) : 0f;
		if (shaded > 0f) {
			if (!RoomForMatter()) return;
			var found = Legal.Schemes.Where(s => s.Kind == SchemeKind.TwoSetsOfBooks && s.SubjectId == act.artistId && s.FoundDay == 0).ToList();
			bool told = found.Any(s => s.Loose != null);
			float claim = Math.Max(0f, shaded - over);
			OpenMatter(new LegalMatter { Kind = MatterKind.Audit, Other = SpeaksFor(act), OtherId = act.artistId, ArtistId = act.artistId,
				Cause = $"{Plural.Of(found.Count, "statement")} to {act.stageName} came out ${shaded:N2} low." + (told ? $" {found.First(s => s.Loose != null).Loose} used to work for you, and told them where to look." : ""),
				Claim = $"Our accountants have compared your statements to {act.stageName} with the pressing and shipping records. They find an understatement of ${claim:N2} over {Plural.Of(found.Count, "quarter")}. " +
					"We should be interested to hear how it came about. In the meantime we require payment of the deficiency with the cost of the examination.",
				Principal = claim, Demand = claim * 1.25f + 100f, Exposure = claim * 3f + 400f, Strength = Math.Min(.95f, .55f + .1f * found.Count + (told ? .2f : 0f)) }, "Certified public accountants");
			return;
		}
		string text = over >= 1f
			? $"{SpeaksFor(act)}'s accountant went through your books. You've overpaid {act.stageName} ${over:N2}, on copies that came back after the cheque went out. It comes off what they earn next."
			: $"{SpeaksFor(act)}'s accountant went through your books on {act.stageName} and found them right.";
		if (over >= 1f) { RoyaltyAccounts.Adjust(act, Label.labelId, over); Legal.Overpaid.Remove(act.artistId); }
		AddOfficePaper("The accountant's report", text);
		Note(text);
	}

	/// <summary>Copies came back after the act had been paid for them.</summary>
	private void NoteOverpaid(string artistId, float amount) {
		if (amount < .01f || string.IsNullOrEmpty(artistId) || secretary?.Account?.Legal is not { } book || ActOf(artistId) == null) return;
		book.Overpaid[artistId] = Money((book.Overpaid.TryGetValue(artistId, out float was) ? was : 0f) + amount);
	}

	// ---- have a word, and it was never signed -----------------------------------------------------------------------

	public SchemeOffer WordOffer(LegalMatter m) => m == null || m.Yours || !Live(m) || m.Demand <= 0f || m.Kind == MatterKind.Payola || !SchemeOpen(SchemeKind.HadAWord) || Label.cashReserves < WordCash(m) ? null
		: new(SchemeKind.HadAWord, $"HAVE A WORD · ${WordCash(m):N0}", $"I know a fellow who knows {m.Other}. They'll take ${WordCash(m):N0} and be glad to.",
			SuitSays("It'll work. And everybody they know will hear how it was done."));
	public float WordCash(LegalMatter m) => Money(Math.Max(20f, m.Demand * .35f));

	/// <summary>Settles for a third of it, today. It costs their regard and becomes a story.</summary>
	public bool HaveAWord(int number, out string message) {
		if (!TryMatter(number, 30, out var m, out message)) return false;
		if (WordOffer(m) == null) { message = "It won't work on this one."; return false; }
		DeskSpendMinutes(30);
		float cash = WordCash(m);
		OfficeExpense(cash);
		m.Paid += cash;
		WriteScheme(SchemeKind.HadAWord, m.ArtistId ?? m.OtherId, m.RecordId, cash, $"Somebody had a word with {m.Other}.", m.Other);
		if (ActOf(m.ArtistId) is { } act)
			foreach (var member in act.members.Where(x => x.isActive)) { member.loyalty = Math.Max(0f, member.loyalty - .2f); AddTrust(member, -.2f); }
		message = $"{m.Other} took ${cash:N2} and signed the release without looking up.";
		CloseMatter(m, MatterOutcome.Settled, message);
		Changed?.Invoke();
		return true;
	}

	private static bool TurnsOnPaper(MatterKind kind) => kind is MatterKind.UnpaidRoyalties or MatterKind.RealWriter or MatterKind.VaultRelease or MatterKind.TwoContracts or MatterKind.MissingTrust or MatterKind.ActName;

	public SchemeOffer NeverSignedOffer(LegalMatter m) => m == null || m.Yours || !Live(m) || m.Forged || m.Stage != MatterStage.Filed || !TurnsOnPaper(m.Kind) || !SchemeOpen(SchemeKind.NeverSigned) ? null
		: new(SchemeKind.NeverSigned, "IT WAS NEVER SIGNED", "What paper? There's a paper that says something else. It'll be ready Thursday.",
			SuitSays($"That's not shading a figure. That's a forged contract in front of a judge. If it comes out you owe ${m.Exposure * ForgeryPenalty:N0} and nobody signs with you again."));
	private const float ForgeryPenalty = 3f;

	/// <summary>A paper that was never written. It can win a losing case. If it comes out, it's the worst thing in the building.</summary>
	public bool SayItWasNeverSigned(int number, out string message) {
		if (!TryMatter(number, 60, out var m, out message)) return false;
		if (NeverSignedOffer(m) == null) { message = "There's no paper in it."; return false; }
		DeskSpendMinutes(60);
		m.Forged = true;
		WriteScheme(SchemeKind.NeverSigned, m.ArtistId ?? m.OtherId, m.RecordId, m.Demand, $"A paper was made up for {m.Other}'s suit.", FrontDeskName);
		message = "There's a different paper in the folder now.";
		m.Log.Add($"{DayText(SceneDay)}: {message}");
		Changed?.Invoke();
		return true;
	}

	/// <summary>What the paper in the folder does to their case.</summary>
	private float SchemeWeight(LegalMatter m) => m.Forged ? -.5f : 0f;

	/// <summary>Somebody looked hard at the paper before the judge did.</summary>
	private bool ForgeryFound(LegalMatter m) => m.Forged && MatterUnit(m, "paper") < .3f + (Legal.Schemes.Any(s => s.Kind == SchemeKind.NeverSigned && s.Loose != null) ? .35f : 0f);

	// ---- something they'd rather have -------------------------------------------------------------------------------

	/// <summary>What a master is worth across a table: what it's sold, faded by how well the act is remembered.</summary>
	public float MasterWorth(string recordId) {
		var rec = FindReleasedRecord(recordId);
		if (rec?.baseRecord == null) return 40f;
		float fame = Math.Clamp(ActOf(rec.baseRecord.artistId)?.publicRecognition ?? 0f, 0f, 1f);
		return Money(Math.Max(40f, (int)rec.totalUnitsSold * .03f * (.35f + .65f * fame)));
	}

	/// <summary>Your masters, most valuable first; an act's own where the quarrel is with the act.</summary>
	private List<string> MastersAtStake(string artistId) => ReleasedRecords.Where(r => r.baseRecord is { playerMasterDealId: null } b && (artistId == null || b.artistId == artistId) && !MasterGone(b.recordId) && !MasterPledged(b.recordId))
		.OrderByDescending(r => MasterWorth(r.baseRecord.recordId)).ThenBy(r => r.baseRecord.recordId, StringComparer.Ordinal).Select(r => r.baseRecord.recordId).ToList();

	/// <summary>The master they'd take: the best one, or enough of them to make up the sum.</summary>
	private List<string> MastersFor(string artistId, float sum, bool anything = false) {
		var give = new List<string>();
		float worth = 0f;
		foreach (string id in MastersAtStake(artistId)) {
			if (give.Count > 0 && worth >= sum || give.Count == 4) break;
			give.Add(id);
			worth += MasterWorth(id);
		}
		return anything || worth >= sum * .5f ? give : new();
	}

	/// <summary>The master is theirs, with the copies on hand. Nothing more is sold on it for you.</summary>
	private void GiveUpMaster(string recordId) {
		HandOverStock(recordId);
		soldMasterRecordIds.Add(recordId);
		PullRecord(recordId);
		masterOffers.RemoveAll(o => o.RecordId == recordId);
		masterPostings.RemoveAll(p => p.RecordId == recordId);
	}
	private string TitleList(IEnumerable<string> ids) => string.Join(", ", ids.Select(id => $"“{TitleForRecord(id)}”"));

	/// <summary>What a creditor who has stopped being paid would take instead: the act's contract, or masters.</summary>
	public (string ArtistId, List<string> Masters)? SwapFor(LegalDebt debt) {
		if (debt is not { SwapOffered: true }) return null;
		string artist = Matter(debt.Matter)?.ArtistId;
		if (OnRoster(ActOf(artist))) return (artist, new());
		var masters = MastersFor(null, debt.Remaining, true);
		return masters.Count == 0 ? null : (null, masters);
	}
	/// <summary>What taking it settles: a creditor who has waited this long counts a master at half again its worth.</summary>
	private float SwapCredit(LegalDebt debt, (string ArtistId, List<string> Masters) swap) => swap.ArtistId != null ? debt.Remaining : Money(Math.Min(debt.Remaining, swap.Masters.Sum(MasterWorth) * 1.5f));
	public string SwapText(LegalDebt debt) => SwapFor(debt) is not { } s ? null : s.ArtistId != null ? $"LET {ActName(s.ArtistId).ToUpperInvariant()} GO" : $"GIVE THEM {TitleList(s.Masters).ToUpperInvariant()} FOR ${SwapCredit(debt, s):N0} OF IT";

	public bool TakeSwap(int matter, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var debt = Legal.Debts.FirstOrDefault(d => d.Matter == matter);
		if (SwapFor(debt) is not { } swap) { message = "They want the money."; return false; }
		if (!DeskSpendMinutes(30)) { message = "There isn't time today."; return false; }
		float credit = SwapCredit(debt, swap);
		debt.Remaining = Money(debt.Remaining - credit);
		debt.PaidSoFar += credit;
		debt.Missed = 0;
		debt.SwapOffered = false;
		string rest = debt.Remaining <= 0f ? "" : $" ${debt.Remaining:N2} to go.";
		if (swap.ArtistId != null) { LetActGo(ActOf(swap.ArtistId), "That settles it."); message = $"{debt.Payee} let the ${credit:N2} go."; }
		else { message = $"{debt.Payee} took {TitleList(swap.Masters)} for ${credit:N2} of it.{rest}"; foreach (string id in swap.Masters) GiveUpMaster(id); }
		if (debt.Remaining <= 0f) Legal.Debts.Remove(debt);
		AddOfficePaper("Settled in kind", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Twice missed, and they say what they'd take instead. Four times, and it goes to everybody you owe.</summary>
	private void OnDebtMissed(LegalDebt debt) {
		if (debt.Missed >= 2 && !debt.SwapOffered) {
			debt.SwapOffered = true;
			string what = SwapFor(debt) is not { } s ? "They want the money." : s.ArtistId != null ? $"They'd take {ActName(s.ArtistId)}'s contract instead." : $"They'd take {TitleList(s.Masters)} instead.";
			string text = $"{debt.Payee} hasn't been paid in two months. {what} Miss two more and they'll go to everybody else you owe.";
			AddOfficePaper("Time is running out", text);
			Note(text);
		}
		if (debt.Missed >= 4) CallCreditors($"{debt.Payee} hasn't been paid in four months");
	}

	// ---- what the folder does when it closes ------------------------------------------------------------------------

	private void CloseRoyaltyMatter(LegalMatter m) {
		var act = ActOf(m.ArtistId);
		bool lost = m.Outcome is MatterOutcome.Lost or MatterOutcome.Default;
		if (m.Kind == MatterKind.UnpaidRoyalties && m.Outcome is not MatterOutcome.Dropped and not MatterOutcome.Won) SettleBackRoyalties(m);
		if (m.Kind == MatterKind.Audit && m.Outcome is not MatterOutcome.Dropped) ClearShade(m.ArtistId);
		if (lost && (m.Kind is MatterKind.UnpaidRoyalties or MatterKind.Audit)) LetActGo(act, "The judge says you broke the contract, so they don't have to keep it.");
	}

	// ---- what gets round --------------------------------------------------------------------------------------------

	/// <summary>What an act has heard about you and the courts: a suit over an act's own money, told by anybody they know who was
	/// in it, or a serious one that's in the trade papers now.</summary>
	private float LawsuitCredit(SimulatedArtist artist, List<string> stated) {
		if (secretary?.Account?.Legal is not { } book) return 0f;
		foreach (var m in book.Matters.Where(m => !m.Yours && m.ArtistId != artist.artistId && m.Kind is MatterKind.UnpaidRoyalties or MatterKind.Audit or MatterKind.MissingTrust &&
				m.Stage == MatterStage.Closed && m.Outcome is MatterOutcome.Lost or MatterOutcome.Default or MatterOutcome.Settled && SceneDay - m.ClosedDay <= WordOfMouthDays).OrderByDescending(m => m.ClosedDay)) {
			if (ActOf(m.ArtistId) is not { } other) continue;
			bool told = m.Public || m.Outcome != MatterOutcome.Settled;
			if (!told && Connection(artist, other, othersFormer: true) == null) continue;
			stated.Add($"They've heard {other.stageName} had to go to a lawyer to get paid by you.");
			return -.03f;
		}
		if (CreditorsActive) { stated.Add("They've heard you're behind with everybody you owe."); return -.02f; }
		if (book.Matters.FirstOrDefault(m => Live(m) && !m.Yours && m.Public) is not { } open) return 0f;
		stated.Add($"They've read that {open.Other} is suing you.");
		return -.015f;
	}

	/// <summary>Another label's lawsuit, when there's a reason for one: a record on the chart that's built like an older song.</summary>
	private void AddLawsuitNews(List<RecordRuntimeData> chart) {
		foreach (var r in chart.Select(x => x.baseRecord).Where(b => b is { isPlayerOwned: false } && b.originality < .3f && !string.IsNullOrEmpty(b.songId) && !CoverSource(b.songSource))) {
			if (MixedUnit($"{BandLife.WorldSeed}|suit-news|{r.recordId}") >= .2f || paperBreakoutsShown.Contains("suit|" + r.recordId)) continue;
			var song = CompositionCatalogService.GetSong(r.songId);
			var label = CompetitorManager.Instance?.GetLabel(r.labelId);
			if (label == null || song == null || NearestOlderSong(song, song.primaryGenre) is not { } older) continue;
			paperBreakoutsShown.Add("suit|" + r.recordId);
			tradeNews.Add($"{PublisherOf(older.songId, null)} has sued {label.labelName}, claiming “{r.title}” is “{older.title}” with a new title.");
			return;
		}
	}
}
