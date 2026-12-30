using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>What a folder is about. Each kind has its rules in <see cref="PlayerDesk.RulesFor"/>.</summary>
public enum MatterKind {
	UnlicensedSong, SoundAlike, RealWriter, LivingSource,
	UnpaidRoyalties, Audit, MissingTrust, OfAge, TwoContracts, VaultRelease, ActName, RivalUnit,
	Counterfeit, UnpaidBill, MastersClause, Payola, Libel, Sleeve, LooseTalk, WalkOut, FalseCount, IrsTax
}
public enum MatterStage { Letter, SecondLetter, Filed, Closed }
public enum MatterOutcome { Open, Paid, Settled, Dropped, Won, Lost, Default, Withdrawn }
/// <summary>How bad it can get: a few dollars, a record's profit, the record or the act itself, or more than the label has.</summary>
public enum MatterWeight { Nuisance, Costly, Dangerous, Ruinous }
/// <summary>What you put on the table instead of the figure in their letter.</summary>
public enum BargainOffer { LessMoney, BetterRoyalty, ReleaseAct, SongCredit, Masters, PullRecord }

/// <summary>One folder: the other side, the claim, the fact behind it, the money and the next deadline. Nothing in here is
/// rolled when the folder is opened or read; the judge's roll is keyed on the number.</summary>
public sealed record LegalMatter {
	public int Number { get; set; }
	public MatterKind Kind { get; set; }
	public MatterStage Stage { get; set; }
	public MatterOutcome Outcome { get; set; }
	public string Other { get; set; }
	public string OtherId { get; set; }
	public string RecordId { get; set; }
	public string SongId { get; set; }
	public string ArtistId { get; set; }
	/// <summary>The fact in the books that caused it, in plain words.</summary>
	public string Cause { get; set; }
	/// <summary>Their letter, as they wrote it.</summary>
	public string Claim { get; set; }
	/// <summary>What the claim comes to with nothing added: the fee on the copies, the royalty not paid.</summary>
	public float Principal { get; set; }
	/// <summary>What they'd take today.</summary>
	public float Demand { get; set; }
	/// <summary>The most a judge could give them.</summary>
	public float Exposure { get; set; }
	/// <summary>How good their case is, 0 to 1, read off the facts when it opened. On a suit of your own, how good yours is.</summary>
	public float Strength { get; set; }
	public float Mood { get; set; }
	public int OpenedDay { get; set; }
	public int DeadlineDay { get; set; }
	public int FiledDay { get; set; }
	public int HearingDay { get; set; }
	public bool Denied { get; set; }
	public bool Stalled { get; set; }
	public bool LetterLost { get; set; }
	/// <summary>The offer already tried at this stage. One to a stage.</summary>
	public BargainOffer? Bargained { get; set; }
	/// <summary>The day an order stopping the record or the act takes effect; 0 for none.</summary>
	public int OrderDay { get; set; }
	public bool OrderLifted { get; set; }
	public bool OrderFought { get; set; }
	public float Bond { get; set; }
	/// <summary>A lawyer has read it to you.</summary>
	public bool Explained { get; set; }
	/// <summary>A lawyer is handling it.</summary>
	public bool Counsel { get; set; }
	/// <summary>You brought it.</summary>
	public bool Yours { get; set; }
	public bool Public { get; set; }
	/// <summary>There's a paper in it that was never written.</summary>
	public bool Forged { get; set; }
	/// <summary>The stage the house counsel has dealt with, plus one.</summary>
	public int HouseStage { get; set; }
	public float Paid { get; set; }
	public int ClosedDay { get; set; }
	public List<string> Log { get; set; } = new();
	public string LetterItem => $"matter:{Number}";
}

/// <summary>A ruling or a settlement being paid off by the month. It never comes out of the bank on its own if the money isn't there.</summary>
public sealed record LegalDebt {
	public int Matter { get; set; }
	public string Payee { get; set; }
	public string What { get; set; }
	public float Remaining { get; set; }
	public float Instalment { get; set; }
	public int DueDay { get; set; }
	public int Missed { get; set; }
	public float PaidSoFar { get; set; }
	/// <summary>The record stays stopped until the first payment.</summary>
	public string StopsRecordId { get; set; }
	/// <summary>They've said what they'd take in place of the money.</summary>
	public bool SwapOffered { get; set; }
}

/// <summary><see cref="Counted"/> is the sales already paid on.</summary>
public sealed record SongShare {
	public string SongId { get; set; }
	public string RecordId { get; set; }
	public string Payee { get; set; }
	public float Share { get; set; }
	public int Counted { get; set; }
}

public sealed record LegalBook {
	/// <summary>The first day the book was kept. Songs already pressed then count as licensed.</summary>
	public int Since { get; set; }
	public int LastNumber { get; set; }
	public List<LegalMatter> Matters { get; set; } = new();
	public List<LegalDebt> Debts { get; set; } = new();
	public List<SongLicence> Licences { get; set; } = new();
	/// <summary>Records withdrawn from sale for good.</summary>
	public List<string> Pulled { get; set; } = new();
	/// <summary>A share of one of your songs somebody else now has, by settlement or ruling.</summary>
	public List<SongShare> Shares { get; set; } = new();
	public List<LegalScheme> Schemes { get; set; } = new();
	public List<WalkOut> WalkOuts { get; set; } = new();
	/// <summary>Royalties paid on copies that later came back, by act.</summary>
	public Dictionary<string, float> Overpaid { get; set; } = new();
	public List<ActPaper> ActPapers { get; set; } = new();
	/// <summary>Struck lines the label means to put back, by act, until the contract is signed.</summary>
	public Dictionary<string, List<FinePrint>> PutBack { get; set; } = new();
	public List<string> Consents { get; set; } = new();
	public Dictionary<string, int> Refusals { get; set; } = new();
	/// <summary>Recordings issued without the consent the contract asks for, and the single each came out on.</summary>
	public Dictionary<string, string> Unconsented { get; set; } = new();
	public List<Recut> Recuts { get; set; } = new();
	/// <summary>Acts signed while another label still had them under contract, and which label.</summary>
	public Dictionary<string, string> OldPaper { get; set; } = new();
	public List<RecordBan> Bans { get; set; } = new();
	public List<PayolaBust> Busts { get; set; } = new();
	/// <summary>The day the government's order to stop took effect; 0 for none.</summary>
	public int OrderSigned { get; set; }
	public List<RivalUnit> Units { get; set; } = new();
	/// <summary>The day each singer who left on bad terms was first noticed.</summary>
	public Dictionary<string, int> Left { get; set; } = new();
	public List<string> NameMoves { get; set; } = new();
	public bool Retained { get; set; }
	public int RetainerPaidThrough { get; set; }
	/// <summary>The most the house counsel settles for without you.</summary>
	public float HouseLimit { get; set; } = 250f;
	public CreditorsBook Creditors { get; set; } = new();
	public TaxBook Taxes { get; set; } = new();
	/// <summary>Stations for which the label signed a written "no-payola" affidavit (post-Sept 1960).</summary>
	public List<string> NoPayolaAffidavits { get; set; } = new();
	/// <summary>Titles whose metal fathers/mothers/stampers are held in the pressing plant's vault over arrears.</summary>
	public List<string> PlantVaultFrozen { get; set; } = new();
	/// <summary>Regional hubs holding a duplicate metal stamper for a title (recordId -> list of regionIds).</summary>
	public Dictionary<string, List<string>> RegionalStampers { get; set; } = new();
	/// <summary>Cumulative accrued AFM trust-fund arrears (MPTF / EPF / SPF) for signed union dates.</summary>
	public float UnionFundArrears { get; set; }
	/// <summary>Organized crime visits triggered by payola exposure, Fixer schemes, debt/hit, or Germain's network.</summary>
	public List<MobVisit> MobVisits { get; set; } = new();
	/// <summary>Cumulative cash/value conceded to organized crime visits.</summary>
	public float SyndicateCut { get; set; }
	/// <summary>True once the label cooperated with the District Attorney / McClellan Committee.</summary>
	public bool SyndicateReported { get; set; }
	/// <summary>Imprint abandonment, hit-boom overexpansion, partner deadlock, owner illness, and song-shark schemes.</summary>
	public LabelLifecycleBook Lifecycle { get; set; } = new();
	/// <summary>Player royalty contract deductions: LP packaging allowance and return reserves.</summary>
	public RoyaltyTermsBook RoyaltyTerms { get; set; } = new();
	/// <summary>Annual trade-paper subscriptions (Billboard $15/yr, Cash Box $16/yr).</summary>
	public TradeSubscriptionsBook TradeSubs { get; set; } = new();
	/// <summary>Claims that have bitten you once. They're explained from then on.</summary>
	public List<MatterKind> Learned { get; set; } = new();
}

// ============================================================================================
// MATTERS (SimTools/LegalDepartmentDesign.md §5).
//
// Letter → second letter → filing → hearing → ruling, with pay, bargain, fight, stall or leave it at every step. Each folder
// is opened by a fact already in the save, never by a card. A filing left unanswered is lost by default. An order can stop a
// record within days and be lifted a week later; a ruling is a debt with its own schedule and never closes the label itself.
//
// Player only. Every draw is a keyed hash on the folder's number, so nothing here moves the shared stream.
// ============================================================================================
public partial class PlayerDesk {
	public const int MatterReplyDays = 14, SecondLetterDays = 10, FilingAnswerDays = 20, StallDays = 21, InstalmentDays = 30;
	private const int MaxOpenMatters = 2, FirstYearMatters = 2, LegalMemoryDays = 3 * 365, MaxClosedMatters = 40;
	private const float SmallestInstalment = 25f, InstalmentPremium = .05f;

	public LegalBook Legal => Office.Legal;

	/// <summary>The standing facts of a kind: its name on the folder, whether an order can stop the record or the act, how long a
	/// judge takes, what can be offered, and how bad it gets.</summary>
	public sealed record MatterRules(string Title, MatterWeight Weight, bool StopsRecord, bool StopsAct, int HearFrom, int HearTo, bool SongPaper, BargainOffer[] Offers);

	public static MatterRules RulesFor(MatterKind kind) => kind switch {
		MatterKind.UnlicensedSong => new("A song without a licence", MatterWeight.Dangerous, true, false, 35, 80, true, new[] { BargainOffer.LessMoney, BargainOffer.PullRecord }),
		MatterKind.SoundAlike => new("“That's my song”", MatterWeight.Costly, false, false, 60, 200, true, new[] { BargainOffer.LessMoney, BargainOffer.SongCredit }),
		MatterKind.RealWriter => new("The writer's name", MatterWeight.Costly, false, false, 60, 200, true, new[] { BargainOffer.LessMoney, BargainOffer.SongCredit }),
		MatterKind.LivingSource => new("A “traditional” song", MatterWeight.Costly, false, false, 60, 200, true, new[] { BargainOffer.LessMoney, BargainOffer.SongCredit }),
		MatterKind.UnpaidRoyalties => new("Royalties not paid", MatterWeight.Ruinous, false, true, 60, 180, true, new[] { BargainOffer.LessMoney, BargainOffer.BetterRoyalty, BargainOffer.ReleaseAct, BargainOffer.Masters }),
		MatterKind.Audit => new("The accountant's report", MatterWeight.Dangerous, false, false, 90, 270, true, new[] { BargainOffer.LessMoney, BargainOffer.BetterRoyalty, BargainOffer.ReleaseAct, BargainOffer.Masters }),
		MatterKind.MissingTrust => new("Money held for a minor", MatterWeight.Dangerous, false, false, 60, 150, true, new[] { BargainOffer.LessMoney, BargainOffer.BetterRoyalty }),
		MatterKind.OfAge => new("Signed under age", MatterWeight.Dangerous, false, false, 45, 120, false, new[] { BargainOffer.BetterRoyalty, BargainOffer.LessMoney, BargainOffer.ReleaseAct }),
		MatterKind.TwoContracts => new("Two contracts", MatterWeight.Dangerous, true, true, 45, 150, false, new[] { BargainOffer.LessMoney, BargainOffer.ReleaseAct, BargainOffer.Masters }),
		MatterKind.VaultRelease => new("A tape put out without consent", MatterWeight.Dangerous, true, false, 120, 600, false, new[] { BargainOffer.PullRecord, BargainOffer.LessMoney, BargainOffer.Masters }),
		MatterKind.ActName => new("Whose name is it?", MatterWeight.Costly, false, false, 60, 180, false, new[] { BargainOffer.LessMoney }),
		MatterKind.RivalUnit => new("Another act using the name", MatterWeight.Costly, false, false, 45, 120, false, new[] { BargainOffer.LessMoney }),
		MatterKind.Counterfeit => new("Counterfeit copies", MatterWeight.Costly, false, false, 45, 120, false, new[] { BargainOffer.LessMoney }),
		MatterKind.UnpaidBill => new("An unpaid bill", MatterWeight.Ruinous, false, false, 45, 100, false, new[] { BargainOffer.LessMoney, BargainOffer.Masters }),
		MatterKind.MastersClause => new("Masters under the old agreement", MatterWeight.Dangerous, true, false, 60, 180, false, new[] { BargainOffer.LessMoney, BargainOffer.Masters }),
		MatterKind.Payola => new("The government's questions", MatterWeight.Costly, false, false, 60, 200, false, Array.Empty<BargainOffer>()),
		MatterKind.Libel => new("A name in a song", MatterWeight.Costly, false, false, 90, 300, false, new[] { BargainOffer.PullRecord, BargainOffer.LessMoney }),
		MatterKind.Sleeve => new("A face on the sleeve", MatterWeight.Costly, true, false, 45, 120, false, new[] { BargainOffer.LessMoney }),
		MatterKind.LooseTalk => new("Something said to a reporter", MatterWeight.Nuisance, false, false, 45, 120, false, new[] { BargainOffer.LessMoney }),
		MatterKind.WalkOut => new("An act that walked out", MatterWeight.Dangerous, false, true, 45, 150, false, new[] { BargainOffer.LessMoney }),
		MatterKind.IrsTax => new("Federal tax claim", MatterWeight.Ruinous, false, false, 45, 120, false, Array.Empty<BargainOffer>()),
		_ => new("A distributor's count", MatterWeight.Costly, false, false, 60, 180, true, new[] { BargainOffer.LessMoney })
	};

	public LegalMatter Matter(int number) => Legal.Matters.FirstOrDefault(m => m.Number == number);
	/// <summary>Open and read: their letter has been taken out of the envelope.</summary>
	public bool MatterKnown(LegalMatter m) => m != null && !Sealed(null, m.LetterItem);
	public IEnumerable<LegalMatter> OpenMatters => Legal.Matters.Where(m => m.Stage != MatterStage.Closed && MatterKnown(m)).OrderBy(m => m.DeadlineDay);
	public IEnumerable<LegalMatter> ClosedMatters => Legal.Matters.Where(m => m.Stage == MatterStage.Closed).OrderByDescending(m => m.ClosedDay).ThenByDescending(m => m.Number);
	private static bool Live(LegalMatter m) => m.Stage != MatterStage.Closed;
	private float MatterUnit(LegalMatter m, string tag) => MixedUnit($"{BandLife.WorldSeed}|matter|{Label.labelId}|{m.Number}|{(int)m.Kind}|{tag}");
	private static string DayText(int day) => LocalSceneRoomService.Date(day).ToHeadlineString();

	// ---- opening ----------------------------------------------------------------------------------------------------

	/// <summary>Room on the desk for another claim. Nothing before the first record sells, two letters in the first year, two
	/// folders at a time after that, and none while a serious one is before a judge.</summary>
	private bool RoomForMatter() {
		if (Label == null || !ReleasedRecords.Any(r => r.totalUnitsSold > 0)) return false;
		var open = Legal.Matters.Where(m => Live(m) && !m.Yours).ToList();
		if (open.Count >= MaxOpenMatters || open.Any(m => m.Stage == MatterStage.Filed && RulesFor(m.Kind).Weight >= MatterWeight.Dangerous)) return false;
		return SceneDay - Legal.Since >= 365 || Legal.Matters.Count(m => !m.Yours) < FirstYearMatters;
	}

	/// <summary>Whether this same trouble is already on file, open or settled.</summary>
	private bool HasMatter(MatterKind kind, string recordId = null, string songId = null, string artistId = null) => Legal.Matters.Any(m =>
		m.Kind == kind && (recordId == null || m.RecordId == recordId) && (songId == null || m.SongId == songId) && (artistId == null || m.ArtistId == artistId));

	/// <summary>Opens a folder and puts their letter in the mail. The claim is known when the envelope is opened; the clock
	/// starts when it arrives, whether or not anybody opens it.</summary>
	private LegalMatter OpenMatter(LegalMatter m, string department = "Office of Counsel") {
		m.Number = ++Legal.LastNumber;
		m.OpenedDay = SceneDay;
		m.Principal = Money(m.Principal);
		m.Demand = Money(Math.Max(0f, m.Demand));
		m.Exposure = Money(Math.Max(m.Exposure, m.Demand));
		m.Strength = Math.Clamp(m.Strength, .02f, .98f);
		int arrives = MailDay(SceneDay, 2);
		m.DeadlineDay = arrives + MatterReplyDays;
		m.Log.Add($"{DayText(SceneDay)}: {m.Cause}");
		Legal.Matters.Add(m);
		SendMatterLetter(m, arrives, m.Claim, department);
		return m;
	}

	private void SendMatterLetter(LegalMatter m, int arrives, string text, string department = "Office of Counsel") {
		Office.Letters.RemoveAll(l => l.Item == m.LetterItem);
		Office.Letters.Add(new MailLetter { From = m.Other, Item = m.LetterItem, Department = department, ArrivesDay = arrives,
			Subject = m.RecordId == null ? null : TitleForRecord(m.RecordId),
			Text = $"wants an answer by {DayText(m.DeadlineDay)}: {RulesFor(m.Kind).Title.ToLowerInvariant()}. The folder is under STAFF → LEGAL.",
			Body = new() { text, $"We should appreciate hearing from you not later than {DayText(m.DeadlineDay)}." } });
	}

	// ---- the five answers -------------------------------------------------------------------------------------------

	private bool TryMatter(int number, int minutes, out LegalMatter m, out string message) {
		m = Matter(number);
		if (!RequirePhysicalOffice(out message)) return false;
		if (m == null || !Live(m) || !MatterKnown(m)) { message = "That folder is closed."; return false; }
		if (TimeManager.Instance?.CanAffordMinutes(minutes) != true) { message = "There isn't time for it today."; return false; }
		return true;
	}

	/// <summary>Paid by the month: a twentieth more, in as many payments as it takes to keep each one near a tenth of the bank.</summary>
	public int InstalmentsFor(float amount) => Math.Clamp((int)Math.Ceiling(amount / Math.Max(SmallestInstalment, Math.Max(0f, Label?.cashReserves ?? 0f) * .1f)), 2, 24);

	public string PayBlock(LegalMatter m, bool byTheMonth) {
		if (m.Demand <= 0f) return "There's no figure in it to pay.";
		if (m.Yours) return "It's your suit.";
		if (byTheMonth && CreditorsActive) return "Nobody gives you time while your creditors are waiting.";
		if (byTheMonth) return m.Mood >= .8f ? "They're past waiting. It's the whole sum or a judge." : m.Demand < SmallestInstalment * 2f ? "It's too small to split." : null;
		return Label.cashReserves < m.Demand ? $"The cheque is ${m.Demand:N2} and you have ${Label.cashReserves:N2}." : null;
	}

	/// <summary>Pays what they ask, now or by the month.</summary>
	public bool PayMatter(int number, bool byTheMonth, out string message) {
		if (!TryMatter(number, 10, out var m, out message)) return false;
		if (PayBlock(m, byTheMonth) is { } block) { message = block; return false; }
		DeskSpendMinutes(10);
		float amount = m.Demand;
		if (byTheMonth) AddLegalDebt(m, Money(amount * (1f + InstalmentPremium)), 0f);
		else { OfficeExpense(amount); m.Paid += amount; }
		message = byTheMonth ? $"{m.Other} will take it by the month: {DebtLine(Legal.Debts[^1])}." : $"Paid {m.Other} ${amount:N2}.";
		CloseMatter(m, MatterOutcome.Paid, message);
		Changed?.Invoke();
		return true;
	}

	public static string OfferText(BargainOffer offer) => offer switch {
		BargainOffer.LessMoney => "Offer them less",
		BargainOffer.BetterRoyalty => "Offer a better royalty from here on",
		BargainOffer.ReleaseAct => "Offer to let the act go",
		BargainOffer.SongCredit => "Offer a share of the song",
		BargainOffer.Masters => "Offer the masters",
		_ => "Offer to pull the record"
	};

	/// <summary>The cash that goes with each offer, if they take it.</summary>
	public float OfferCash(LegalMatter m, BargainOffer offer) => Money(offer switch {
		BargainOffer.LessMoney => m.Demand * .6f,
		BargainOffer.PullRecord => Math.Min(m.Demand, m.Principal) * .5f,
		BargainOffer.SongCredit => m.Demand * .25f,
		BargainOffer.BetterRoyalty => Math.Min(m.Demand, m.Principal) * .5f,
		BargainOffer.ReleaseAct when m.Kind == MatterKind.OfAge => 0f,
		BargainOffer.ReleaseAct => Math.Min(m.Demand, m.Principal) * .25f,
		_ => 0f
	});

	public string BargainBlock(LegalMatter m, BargainOffer offer) {
		if (!RulesFor(m.Kind).Offers.Contains(offer)) return "That's no use to them.";
		if (m.Bargained.HasValue) return "You've made your offer. They haven't moved, and neither has the date.";
		if (OfferBlock(m, offer) is { } block) return block;
		float cash = OfferCash(m, offer);
		return Label.cashReserves < cash ? $"You'd need ${cash:N2} in the bank to offer it." : null;
	}

	/// <summary>The odds of an offer: your Suit, and what the folder says, against how good their case is.</summary>
	public CheckRead BargainRead(LegalMatter m, BargainOffer offer) {
		var read = new CheckRead { Voice = ExecutiveVoice.Suit, Instinct = EffectiveInstinct(ExecutiveVoice.Suit),
			Difficulty = m.Strength >= .75f ? CheckDifficulty.Challenging : m.Strength >= .4f ? CheckDifficulty.Medium : CheckDifficulty.Easy,
			Key = $"{BandLife.WorldSeed}|legal|bargain|{m.Number}|{(int)m.Stage}|{(int)offer}" };
		if (offer != BargainOffer.LessMoney) read.Modifiers.Add(("you're giving up something real", 2));
		if (m.Mood >= .5f) read.Modifiers.Add(("they're angry", -2));
		else if (m.Mood >= .25f) read.Modifiers.Add(("they're out of patience", -1));
		if (m.Counsel) read.Modifiers.Add(("a lawyer is writing it", 2));
		if (KnownToFight) read.Modifiers.Add(("they know you'll go to court", 1));
		if (KnownToPay) read.Modifiers.Add(("they've heard you pay up", -1));
		if (m.Stage == MatterStage.Filed) read.Modifiers.Add(("they've paid to file", -1));
		return read;
	}

	/// <summary>One offer at each stage. Taken, it's over; turned down, they're sorer and the date stands.</summary>
	public bool BargainMatter(int number, BargainOffer offer, out string message) {
		if (!TryMatter(number, 20, out var m, out message)) return false;
		if (BargainBlock(m, offer) is { } block) { message = block; return false; }
		DeskSpendMinutes(20);
		var read = BargainRead(m, offer);
		var (a, b) = CheckDice(read.Key);
		m.Bargained = offer;
		float cash = OfferCash(m, offer);
		if (CheckPasses(a, b, read.Bonus, (int)read.Difficulty)) {
			if (cash > 0f) { OfficeExpense(cash); m.Paid += cash; }
			string gave = GiveOffer(m, offer);
			message = $"{m.Other} took it" + (cash > 0f ? $": ${cash:N2}" : "") + (gave == null ? "." : cash > 0f ? $", and {gave}." : $": {gave}.");
			CloseMatter(m, MatterOutcome.Settled, message);
		} else {
			m.Mood = Math.Min(1f, m.Mood + .15f);
			message = $"{m.Other} turned it down. They want their figure by {DayText(m.DeadlineDay)}.";
			m.Log.Add($"{DayText(SceneDay)}: {OfferText(offer)}. {message}");
			Note(message);
		}
		Changed?.Invoke();
		return true;
	}

	/// <summary>Denies it. Before a filing that's a letter, and a weak claim may go away; after one it's an answer to the court,
	/// and a judge hears it.</summary>
	public bool FightMatter(int number, out string message) {
		if (!TryMatter(number, 30, out var m, out message)) return false;
		if (m.HearingDay > 0) { message = $"Your answer is in. It's heard on {DayText(m.HearingDay)}."; return false; }
		if (m.Denied) { message = "You've already told them no."; return false; }
		DeskSpendMinutes(30);
		message = AnswerNo(m, m.Stage == MatterStage.Filed ? "Your answer is filed" : $"You've written to {m.Other} that you owe them nothing");
		Changed?.Invoke();
		return true;
	}

	/// <summary>The denial itself, whoever writes it: a letter, or an answer to the court.</summary>
	private string AnswerNo(LegalMatter m, string done) {
		string message;
		if (m.Stage == MatterStage.Filed) {
			var rules = RulesFor(m.Kind);
			m.HearingDay = OfficeBusinessDay(SceneDay + rules.HearFrom + (int)(MatterUnit(m, "calendar") * (rules.HearTo - rules.HearFrom)), 1);
			m.DeadlineDay = m.HearingDay;
			message = $"{done}. It's heard on {DayText(m.HearingDay)}.";
		} else {
			m.Denied = true;
			m.DeadlineDay = MailDay(SceneDay, 8);
			message = done + ".";
		}
		m.Log.Add($"{DayText(SceneDay)}: {message}");
		Note(message);
		return message;
	}

	public string StallBlock(LegalMatter m) => m.HearingDay > 0 ? "The court has set the date." : m.Denied ? "You've already told them no." : m.Stalled ? "You've had your extra time." : null;

	/// <summary>A polite letter asking for time: three weeks, once at each stage, and they like you less for it.</summary>
	public bool StallMatter(int number, out string message) {
		if (!TryMatter(number, 10, out var m, out message)) return false;
		if (StallBlock(m) is { } block) { message = block; return false; }
		DeskSpendMinutes(10);
		m.Stalled = true;
		m.Mood = Math.Min(1f, m.Mood + .12f);
		m.DeadlineDay += StallDays;
		message = $"You've asked {m.Other} for time to look into it. They'll wait until {DayText(m.DeadlineDay)}.";
		m.Log.Add($"{DayText(SceneDay)}: {message}");
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// ---- the calendar -----------------------------------------------------------------------------------------------

	private void LegalAtDawn() {
		if (Label == null) return;
		if (Legal.Since == 0) StartLegalBook();
		RetainerAtDawn();
		LawyerReads();
		HouseCounselAtDawn();
		foreach (var m in Legal.Matters.Where(Live).OrderBy(m => m.Number).ToList()) {
			WatchOrder(m);
			if (SceneDay >= m.DeadlineDay) AdvanceMatter(m);
			else if (SceneDay == m.DeadlineDay - 3 && MatterKnown(m) && m.HearingDay == 0 && !m.Denied)
				FlagSkipStop($"{m.Other} wants an answer by {DayText(m.DeadlineDay)}", EventType.Reminder);
		}
		CreditorsAtDawn();
		TaxesAtDawn();
		if (IsGameOver) return;
		OrganizedCrimeAtDawn();
		LifecycleAtDawn();
		RoyaltyTermsAtDawn();
		TradeSubscriptionsAtDawn();
		LegalDebtsAtDawn();
		LicenceMailAtDawn();
		PaySongShares();
		WatchRoyaltyMatters();
		AuditsAtDawn();
		WatchWalkOuts();
		WatchRecuts();
		GuaranteesAtDawn();
		MinorsAtDawn();
		WatchBans();
		WatchNames();
		FindMatters();
		if (Legal.Matters.Count(m => !Live(m)) > MaxClosedMatters)
			foreach (var old in Legal.Matters.Where(m => !Live(m) && SceneDay - m.ClosedDay > LegalMemoryDays).OrderBy(m => m.ClosedDay).Take(5).ToList()) Legal.Matters.Remove(old);
	}

	/// <summary>Reads the books for anything somebody would write to you about. No draws: the same books give the same letters.</summary>
	private void FindMatters() {
		FindSongMatters();
		FindRoyaltyMatters();
		FindAuthorshipMatters();
		FindVaultMatters();
		FindContractMatters();
		FindScandalMatters();
	}

	private void AdvanceMatter(LegalMatter m) {
		if (m.HearingDay > 0) { HearMatter(m); return; }
		bool unopened = !MatterKnown(m);
		// A claim they know is thin isn't worth a filing fee.
		bool thin = m.Strength < .35f && MatterUnit(m, "nerve") > m.Strength * 1.6f + (KnownToPay ? .2f : 0f);
		if (m.Stage == MatterStage.Filed) { RuleMatter(m, true); return; }
		if (m.Kind == MatterKind.Payola && !m.Denied && m.Demand <= 0f) { CloseMatter(m, MatterOutcome.Default, "You never answered, so the order was entered without you. If they catch you again it's money."); return; }
		if (m.Denied && (thin || RulesFor(m.Kind).Weight == MatterWeight.Nuisance)) { CloseMatter(m, MatterOutcome.Dropped, $"{m.Other} never wrote back. They've let it drop."); return; }
		if (m.Stage == MatterStage.Letter && !m.Denied) {
			m.Stage = MatterStage.SecondLetter;
			m.Mood = Math.Min(1f, m.Mood + (unopened ? .3f : .2f));
			m.Demand = Money(Math.Min(m.Exposure, m.Demand * 1.5f));
			m.Stalled = false; m.Bargained = null;
			m.DeadlineDay = SceneDay + SecondLetterDays;
			m.Log.Add($"{DayText(SceneDay)}: No answer went out. They've written again and want ${m.Demand:N2}.");
			SendMatterLetter(m, SceneDay, $"We have had no reply to ours of {DayText(m.OpenedDay)}. Unless we have your cheque for ${m.Demand:N2} we shall place the matter with our attorneys without further notice.");
			return;
		}
		if (thin || RulesFor(m.Kind).Weight == MatterWeight.Nuisance) { CloseMatter(m, MatterOutcome.Dropped, $"{m.Other} threatened to sue and never did."); return; }
		FileMatter(m);
	}

	private void FileMatter(LegalMatter m) {
		var rules = RulesFor(m.Kind);
		m.Stage = MatterStage.Filed;
		m.FiledDay = SceneDay;
		m.Denied = false; m.Stalled = false; m.Bargained = null;
		m.Mood = Math.Min(1f, m.Mood + .2f);
		OnFiled(m);
		m.Demand = Money(Math.Min(m.Exposure, Math.Max(m.Demand, m.Principal) * 1.35f + 50f));
		m.DeadlineDay = SceneDay + FilingAnswerDays;
		m.Public = rules.Weight >= MatterWeight.Dangerous;
		if (rules.StopsRecord && m.RecordId != null || rules.StopsAct && m.ArtistId != null) m.OrderDay = MailDay(SceneDay, 3);
		string order = m.OrderDay == 0 ? "" : rules.StopsRecord && m.RecordId != null
			? $" They've asked for an order stopping “{TitleForRecord(m.RecordId)}”. It would take effect {DayText(m.OrderDay)}."
			: $" They've asked for an order keeping {ActName(m.ArtistId)} out of your studio. It would take effect {DayText(m.OrderDay)}.";
		string text = $"{m.Other} has sued you. You have until {DayText(m.DeadlineDay)} to answer, or you lose without a hearing.{order}";
		m.Log.Add($"{DayText(SceneDay)}: {text}");
		// Papers are served by hand: there's no envelope to leave shut.
		Office.Letters.RemoveAll(l => l.Item == m.LetterItem);
		AddOfficePaper("Summons and complaint", text);
		Note(text);
		FlagSkipStop($"{m.Other} has sued you", EventType.Reminder);
	}

	private void HearMatter(LegalMatter m) => RuleMatter(m, false);

	/// <summary>Their chance before a judge: the facts, and who's speaking for you.</summary>
	private float TheirOdds(LegalMatter m) => Math.Clamp((m.Yours ? 1f - m.Strength : m.Strength) + (m.Counsel ? -.12f - HouseEdge(m) : .08f) + SchemeWeight(m), .03f, .97f);

	private void RuleMatter(LegalMatter m, bool byDefault) {
		if (!byDefault && ForgeryFound(m)) {
			byDefault = true;
			m.Exposure = Money(m.Exposure * ForgeryPenalty);
			m.Public = true;
			string caught = $"{m.Other}'s side had the paper looked at. The typewriter it was done on wasn't made until after the date on it.";
			m.Log.Add($"{DayText(SceneDay)}: {caught}");
			AddOfficePaper("The paper was looked at", caught);
			Note(caught);
		}
		bool lost = byDefault && !m.Yours || !(byDefault && m.Yours) && MatterUnit(m, "judge") < TheirOdds(m);
		if (m.Yours) { RuleYourSuit(m, !lost); return; }
		if (!lost) {
			ReturnBond(m);
			CloseMatter(m, MatterOutcome.Won, $"The judge found for you against {m.Other}. You owe them nothing.");
			return;
		}
		// The judge decides how much of the worst he gives them. Nobody there to answer, and they get all of it.
		float award = Money(byDefault ? m.Exposure : Math.Max(m.Principal, m.Exposure * (.5f + .5f * MatterUnit(m, "award"))));
		float left = Money(Math.Max(0f, award - m.Bond));
		bool started = m.Bond > 0f;
		if (m.Bond > 0f) { m.Paid += Math.Min(award, m.Bond); float over = Money(m.Bond - award); m.Bond = 0f; if (over > 0f) { Label.cashReserves += over; Label.monthlyExpenses -= over; } }
		if (left > 0f) AddLegalDebt(m, left, 0f, RulesFor(m.Kind).StopsRecord && !started ? m.RecordId : null);
		string how = byDefault ? m.Forged ? $"The court gave {m.Other} everything they asked for, three times over" : $"Nobody answered {m.Other}'s suit, so the court gave them everything they asked for" : $"The judge found for {m.Other}";
		CloseMatter(m, byDefault ? MatterOutcome.Default : MatterOutcome.Lost, (award > 0f ? $"{how}: ${award:N2}." : $"{how}.") + (left > 0f ? $" {DebtLine(Legal.Debts[^1])}." : ""));
	}

	private void ReturnBond(LegalMatter m) {
		if (m.Bond <= 0f) return;
		Label.cashReserves += m.Bond;
		Label.monthlyExpenses -= m.Bond;
		m.Bond = 0f;
	}

	private void CloseMatter(LegalMatter m, MatterOutcome outcome, string said) {
		if (outcome is not MatterOutcome.Lost and not MatterOutcome.Default) ReturnBond(m);
		m.Outcome = outcome;
		m.Stage = MatterStage.Closed;
		m.ClosedDay = SceneDay;
		m.Log.Add($"{DayText(SceneDay)}: {said}");
		Office.Letters.RemoveAll(l => l.Item == m.LetterItem);
		if (outcome != MatterOutcome.Dropped && !Legal.Learned.Contains(m.Kind)) Legal.Learned.Add(m.Kind);
		OnMatterClosed(m);
		AddOfficePaper($"{RulesFor(m.Kind).Title} · closed", said);
		Note(said);
		FlagSkipStop($"{m.Other}: {RulesFor(m.Kind).Title.ToLowerInvariant()}", EventType.Reminder);
	}

	// ---- what people say about you ----------------------------------------------------------------------------------

	private int RecentMatters(params MatterOutcome[] outcomes) => Legal.Matters.Count(m => !m.Yours && !Live(m) && SceneDay - m.ClosedDay < LegalMemoryDays && outcomes.Contains(m.Outcome));
	/// <summary>Three letters paid on sight in three years. It brings more of them.</summary>
	public bool KnownToPay => secretary?.Account?.Legal != null && RecentMatters(MatterOutcome.Paid) >= 3;
	public bool KnownToFight => secretary?.Account?.Legal != null && RecentMatters(MatterOutcome.Won, MatterOutcome.Lost) >= 2;

	// ---- orders -----------------------------------------------------------------------------------------------------

	private bool OrderInForce(LegalMatter m) => Live(m) && !m.Yours && m.OrderDay > 0 && m.OrderDay <= SceneDay && !m.OrderLifted;

	/// <summary>A court order, or your own word, has this record off the market.</summary>
	public bool RecordStopped(string recordId) => recordId != null && secretary?.Account?.Legal is { } book && (book.Pulled.Contains(recordId) ||
		book.Matters.Any(m => m.RecordId == recordId && RulesFor(m.Kind).StopsRecord && OrderInForce(m)) ||
		book.Debts.Any(d => d.StopsRecordId == recordId && d.PaidSoFar <= 0f));
	public bool RecordPulled(string recordId) => secretary?.Account?.Legal?.Pulled.Contains(recordId) == true;

	/// <summary>A court order has this act out of the studio.</summary>
	public bool ActStopped(string artistId) => artistId != null && secretary?.Account?.Legal is { } book &&
		book.Matters.Any(m => m.ArtistId == artistId && RulesFor(m.Kind).StopsAct && OrderInForce(m));

	/// <summary>Why a record can't be worked just now, to follow "isn't yours to press right now -- ".</summary>
	public string OutReason(string recordId) => MasterGone(recordId) ? "the master's out" : RecordPulled(recordId) ? "you pulled it" : "a court order has stopped it";

	/// <summary>What a stopped record still sells through the houses: what's already on the shelves for a week or two.</summary>
	public static float LegalDemand(Record record, string regionId) {
		var desk = Instance;
		if (desk?.Label == null || record == null || record.labelId != desk.Label.labelId || desk.secretary?.Account?.Legal is not { } book) return 1f;
		if (!desk.RecordStopped(record.recordId)) return desk.RecutDemand(record.recordId) * desk.BanDemand(record.recordId, regionId) * desk.UnitShare(record.artistId);
		var order = book.Matters.FirstOrDefault(m => m.RecordId == record.recordId && desk.OrderInForce(m));
		return order == null ? 0f : desk.SceneDay - order.OrderDay < 7 ? .6f : desk.SceneDay - order.OrderDay < 14 ? .3f : .05f;
	}

	private void WatchOrder(LegalMatter m) {
		if (m.OrderDay != SceneDay || m.OrderLifted) return;
		var rules = RulesFor(m.Kind);
		string text = rules.StopsRecord && m.RecordId != null
			? $"The court has ordered “{TitleForRecord(m.RecordId)}” stopped. You can't press it or ship it until the order is lifted or {m.Other} is satisfied."
			: $"The court has ordered {ActName(m.ArtistId)} to stay out of your studio until {m.Other}'s case is heard.";
		m.Log.Add($"{DayText(SceneDay)}: {text}");
		AddOfficePaper("Court order", text);
		Note(text);
		FlagSkipStop("A court order", EventType.Reminder);
	}

	public string LiftBlock(LegalMatter m, bool bond) => m.OrderDay == 0 || m.OrderLifted ? "There's no order to lift."
		: bond ? Label.cashReserves < m.Demand ? $"The court wants ${m.Demand:N2} put up." : null
		: m.OrderFought ? "The judge has already said no." : null;

	public CheckRead LiftRead(LegalMatter m) {
		var read = new CheckRead { Voice = ExecutiveVoice.Suit, Instinct = EffectiveInstinct(ExecutiveVoice.Suit),
			Difficulty = m.Strength >= .7f ? CheckDifficulty.Challenging : CheckDifficulty.Medium, Key = $"{BandLife.WorldSeed}|legal|lift|{m.Number}" };
		if (m.Counsel) read.Modifiers.Add(("a lawyer is arguing it", 2));
		if (m.Kind == MatterKind.VaultRelease) read.Modifiers.Add(("the harm can't be undone", -1));
		return read;
	}

	/// <summary>Gets an order lifted: put the money up with the court until it's heard, or ask the judge.</summary>
	public bool LiftOrder(int number, bool bond, out string message) {
		if (!TryMatter(number, 30, out var m, out message)) return false;
		if (LiftBlock(m, bond) is { } block) { message = block; return false; }
		DeskSpendMinutes(30);
		if (bond) {
			OfficeExpense(m.Demand);
			m.Bond += m.Demand;
			m.OrderLifted = true;
			message = $"You've put ${m.Bond:N2} up with the court, and the order is lifted. It comes back if you win.";
		} else {
			var read = LiftRead(m);
			var (a, b) = CheckDice(read.Key);
			m.OrderFought = true;
			m.OrderLifted = CheckPasses(a, b, read.Bonus, (int)read.Difficulty);
			message = m.OrderLifted ? "The judge lifted the order until the case is heard." : "The judge let the order stand.";
		}
		m.Log.Add($"{DayText(SceneDay)}: {message}");
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// ---- paying by the month ----------------------------------------------------------------------------------------

	private string DebtLine(LegalDebt d) => $"${d.Remaining:N2} owed to {d.Payee}, ${Math.Min(d.Remaining, d.Instalment):N2} a month from {DayText(d.DueDay)}";
	public string LegalDebtText(LegalDebt d) => DebtLine(d);
	public float LegalDebtOwed => Money(Legal.Debts.Sum(d => d.Remaining));

	private LegalDebt AddLegalDebt(LegalMatter m, float amount, float down, string stops = null) {
		int months = InstalmentsFor(amount);
		var debt = new LegalDebt { Matter = m.Number, Payee = m.Other, What = RulesFor(m.Kind).Title, Remaining = Money(amount - down),
			Instalment = Money((float)Math.Ceiling(amount / months)), DueDay = SceneDay + InstalmentDays, PaidSoFar = down, StopsRecordId = stops };
		Legal.Debts.Add(debt);
		return debt;
	}

	/// <summary>Pays an instalment early, or the lot.</summary>
	public bool PayLegalDebt(int matter, bool all, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		var debt = Legal.Debts.FirstOrDefault(d => d.Matter == matter);
		if (debt == null) { message = "That's paid."; return false; }
		float amount = Money(all ? debt.Remaining : Math.Min(debt.Remaining, debt.Instalment));
		if (Label.cashReserves < amount) { message = $"That's ${amount:N2} and you have ${Label.cashReserves:N2}."; return false; }
		if (!DeskSpendMinutes(5)) { message = "There isn't time to write it today."; return false; }
		TakeInstalment(debt, amount);
		if (!all) debt.DueDay += InstalmentDays;
		message = debt.Remaining <= 0f ? $"{debt.Payee} is paid off." : $"Paid {debt.Payee} ${amount:N2}. ${debt.Remaining:N2} to go.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private void TakeInstalment(LegalDebt debt, float amount) {
		OfficeExpense(amount);
		debt.Remaining = Money(debt.Remaining - amount);
		debt.PaidSoFar += amount;
		debt.Missed = 0;
		if (Matter(debt.Matter) is { } m) m.Paid += amount;
		if (debt.Remaining <= 0f) Legal.Debts.Remove(debt);
	}

	/// <summary>Each payment goes out on its day if the money is there. If it isn't, nothing is taken: it's missed, and noted.</summary>
	private void LegalDebtsAtDawn() {
		foreach (var debt in Legal.Debts.Where(d => SceneDay >= d.DueDay).ToList()) {
			float amount = Money(Math.Min(debt.Remaining, debt.Instalment));
			debt.DueDay += InstalmentDays;
			if (Label.cashReserves >= amount) {
				TakeInstalment(debt, amount);
				Note(debt.Remaining <= 0f ? $"The last payment went to {debt.Payee}: ${amount:N2}." : $"${amount:N2} went to {debt.Payee}. ${debt.Remaining:N2} to go.");
				continue;
			}
			debt.Missed++;
			Note($"You missed the ${amount:N2} due to {debt.Payee}. ({debt.Missed})");
			FlagSkipStop($"Missed a payment to {debt.Payee}", EventType.Reminder);
			OnDebtMissed(debt);
		}
	}

	// ---- extension points for the kinds of claim --------------------------------------------------------------------

	private static string ActName(string artistId) => ActOf(artistId)?.stageName ?? "the act";

	/// <summary>Why this offer can't be made in this folder, or null.</summary>
	private string OfferBlock(LegalMatter m, BargainOffer offer) => offer switch {
		BargainOffer.PullRecord when m.RecordId == null || RecordPulled(m.RecordId) => "There's no record to pull.",
		BargainOffer.BetterRoyalty when !OnRoster(ActOf(m.ArtistId)) => "They aren't on your label.",
		BargainOffer.BetterRoyalty when ActOf(m.ArtistId).royaltyRate >= .12f => "They have as good a royalty as anybody gets.",
		BargainOffer.ReleaseAct when !OnRoster(ActOf(m.ArtistId)) => "They aren't on your label.",
		BargainOffer.Masters when MastersFor(m.ArtistId, m.Demand).Count == 0 => "You haven't a master they'd want.",
		_ => null
	};

	/// <summary>Hands over what was offered. Returns what it was, for the note.</summary>
	private string GiveOffer(LegalMatter m, BargainOffer offer) {
		switch (offer) {
			case BargainOffer.PullRecord:
				PullRecord(m.RecordId);
				return $"“{TitleForRecord(m.RecordId)}” is off the market";
			case BargainOffer.SongCredit: return GiveSongShare(m);
			case BargainOffer.BetterRoyalty:
				var act = ActOf(m.ArtistId);
				act.royaltyRate = Math.Min(.12f, act.royaltyRate + BetterRoyaltyStep);
				return $"{act.stageName} {ActGrammar.Verb(act, "gets", "get")} {act.royaltyRate:P1} from here on";
			case BargainOffer.ReleaseAct:
				string name = ActName(m.ArtistId);
				LetActGo(ActOf(m.ArtistId), "That was the bargain.");
				return $"{name} can sign with anybody";
			case BargainOffer.Masters:
				var give = MastersFor(m.ArtistId, m.Demand);
				string titles = TitleList(give);
				foreach (string id in give) GiveUpMaster(id);
				return $"{titles} went with it";
			default: return null;
		}
	}

	public const float BetterRoyaltyStep = .01f;
	/// <summary>What an offer would cost in particular: which masters, how much royalty.</summary>
	public string OfferDetail(LegalMatter m, BargainOffer offer) => offer switch {
		BargainOffer.Masters => TitleList(MastersFor(m.ArtistId, m.Demand)),
		BargainOffer.BetterRoyalty => ActOf(m.ArtistId) is { } act ? $"{act.royaltyRate:P1} to {Math.Min(.12f, act.royaltyRate + BetterRoyaltyStep):P1}" : null,
		BargainOffer.ReleaseAct => ActName(m.ArtistId),
		_ => null
	};

	private void PullRecord(string recordId) {
		if (recordId != null && !Legal.Pulled.Contains(recordId)) Legal.Pulled.Add(recordId);
	}

	private void OnFiled(LegalMatter m) {
		if (m.Kind == MatterKind.UnlicensedSong) RefigureLicenceClaim(m);
	}

	private void OnMatterClosed(LegalMatter m) {
		if (m.Kind == MatterKind.UnlicensedSong) SettleLicenceClaim(m);
		CloseUnitSuit(m);
		if (m.Yours) return;
		CloseBillMatter(m);
		CloseScandalMatter(m);
		CloseRoyaltyMatter(m);
		ClosePaperMatter(m);
		CloseTaxMatter(m);
		if (m.Kind is MatterKind.SoundAlike or MatterKind.LivingSource or MatterKind.RealWriter && m.Outcome is MatterOutcome.Lost or MatterOutcome.Default) GiveSongShare(m);
	}


	private static LegalBook CopyLegal(LegalBook book) => book == null ? new() : book with {
		Matters = book.Matters?.Select(m => m with { Log = m.Log?.ToList() ?? new() }).ToList() ?? new(),
		Debts = book.Debts?.Select(d => d with { }).ToList() ?? new(), Licences = book.Licences?.Select(l => l with { }).ToList() ?? new(),
		Pulled = book.Pulled?.ToList() ?? new(), Shares = book.Shares?.Select(s => s with { }).ToList() ?? new(),
		Schemes = book.Schemes?.Select(s => s with { Knew = s.Knew?.ToList() ?? new() }).ToList() ?? new(), Learned = book.Learned?.ToList() ?? new(),
		WalkOuts = book.WalkOuts?.Select(w => w with { }).ToList() ?? new(), Overpaid = new(book.Overpaid ?? new()),
		ActPapers = book.ActPapers?.Select(p => p with { Struck = p.Struck?.ToList() ?? new(), Minors = p.Minors?.ToList() ?? new() }).ToList() ?? new(),
		PutBack = book.PutBack?.ToDictionary(x => x.Key, x => x.Value.ToList()) ?? new(), Consents = book.Consents?.ToList() ?? new(), Refusals = new(book.Refusals ?? new()),
		Unconsented = new(book.Unconsented ?? new()), Recuts = book.Recuts?.Select(r => r with { }).ToList() ?? new(), OldPaper = new(book.OldPaper ?? new()),
		Bans = book.Bans?.Select(b => b with { Regions = b.Regions?.ToList() ?? new() }).ToList() ?? new(), Busts = book.Busts?.Select(b => b with { }).ToList() ?? new(),
		Units = book.Units?.Select(u => u with { }).ToList() ?? new(), Left = new(book.Left ?? new()), NameMoves = book.NameMoves?.ToList() ?? new(),
		Creditors = book.Creditors == null ? new() : book.Creditors with { Claims = book.Creditors.Claims?.ToList() ?? new() },
		Taxes = book.Taxes == null ? new() : book.Taxes with { },
		NoPayolaAffidavits = book.NoPayolaAffidavits?.ToList() ?? new(),
		PlantVaultFrozen = book.PlantVaultFrozen?.ToList() ?? new(),
		RegionalStampers = book.RegionalStampers?.ToDictionary(x => x.Key, x => x.Value.ToList()) ?? new(),
		UnionFundArrears = book.UnionFundArrears,
		MobVisits = book.MobVisits?.Select(v => v with { Said = v.Said?.ToList() ?? new() }).ToList() ?? new(),
		SyndicateCut = book.SyndicateCut,
		SyndicateReported = book.SyndicateReported,
		Lifecycle = book.Lifecycle == null ? new() : book.Lifecycle with { AbandonedImprints = book.Lifecycle.AbandonedImprints?.ToList() ?? new() },
		RoyaltyTerms = book.RoyaltyTerms == null ? new() : book.RoyaltyTerms with { },
		TradeSubs = book.TradeSubs == null ? new() : book.TradeSubs with { }
	};
}
