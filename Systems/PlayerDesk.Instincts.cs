using System;
using System.Collections.Generic;
using System.Linq;

// ============================================================================================
// INSTINCT GROWTH: THE DECEMBER POINT (SimTools/LabelManInnerLifeDirective.md §4.3, Phase 5 first slice).
//
// Instincts stop being frozen. The first legible channel: every December sitting that rolls the lien (any bar met) earns one
// point. Higher upgrades cost two points, and the final rank requires a career feat and one point.
// Convictions affect the live score and the ledger. Fatigue applies separately at the read or action.
//
// The profile is the run's own copy: the archetype's table is shared static data and is never written. Player-only.
// ============================================================================================
public partial class PlayerDesk {
	/// <summary>The highest base rank available before earning a career feat.</summary>
	public const int InstinctPointCap = 5;

	public sealed class InstinctChange {
		public GameDate Date;
		public ExecutiveVoice Voice;
		public int From, To;
		public string Why;
		public bool Temporary;
	}

	/// <summary>December points earned and not yet spent.</summary>
	public int InstinctPoints { get; private set; }
	private readonly List<InstinctChange> instinctLedger = new();
	public IReadOnlyList<InstinctChange> InstinctLedger => instinctLedger;

	private static ExecutiveInstinctProfile CopyInstincts(ExecutiveInstinctProfile p) => new() {
		TheEar = p?.TheEar ?? 1, TheStreet = p?.TheStreet ?? 1, TheSuit = p?.TheSuit ?? 1, TheFixer = p?.TheFixer ?? 1,
	};

	/// <summary>How far off an instinct can be on one hearing: the spread of a read before the room and partial coverage
	/// add their own. The instinct is the main part of the fog (signing audit §3.11): a read lands in the wrong word band
	/// (under .48 / .48–.72 / from .72) about 31% of the time at 1, 16% at 3 and 4% at 5. The blind spot's direction
	/// (keyed per label and axis) stays put as a point narrows it. Instincts in the fog (inner-life §7). Player-only.</summary>
	public static float InstinctNoise(int score) => score switch { <= 1 => .45f, 2 => .33f, 3 => .22f, 4 => .13f, 5 => .06f, _ => .03f };
	/// <summary>The Ear hears the music: voice, playing, material, and the songs.</summary>
	public float EarNoise => FatigueInstinctNoise(EffectiveInstinct(ExecutiveVoice.Ear));
	/// <summary>The Street reads the room: how the crowd takes the act (stage presence).</summary>
	public float StreetNoise => FatigueInstinctNoise(EffectiveInstinct(ExecutiveVoice.Street));
	public float SuitNoise => ContractObjectionFogBand(EffectiveInstinct(ExecutiveVoice.Suit));
	public float FixerNoise => FatigueInstinctNoise(EffectiveInstinct(ExecutiveVoice.Fixer));

	public int BaseScore(ExecutiveVoice voice) => InstinctScore(BaseInstinctProfile, voice);
	public int EffectiveInstinct(ExecutiveVoice voice) => voice == ExecutiveVoice.None ? 0 :
		Math.Clamp(BaseScore(voice) + HeldConvictionInstinctDelta(voice), 1, 6);
	internal ExecutiveInstinctProfile EffectiveInstinctProfile() => new() {
		TheEar = EffectiveInstinct(ExecutiveVoice.Ear), TheStreet = EffectiveInstinct(ExecutiveVoice.Street),
		TheSuit = EffectiveInstinct(ExecutiveVoice.Suit), TheFixer = EffectiveInstinct(ExecutiveVoice.Fixer)
	};
	internal float InstinctAbility(ExecutiveVoice voice) => (EffectiveInstinct(voice) - 1) / 5f;
	internal float PlayerScoutingConfidence => InstinctAbility(ExecutiveVoice.Ear);
	internal float PlayerProducerCraft => (Label.productionQuality + InstinctAbility(ExecutiveVoice.Ear)) * .5f;
	internal float PlayerPromotionAbility => (Label.marketingPower + InstinctAbility(ExecutiveVoice.Fixer)) * .5f;
	private float PlayerScoutingRead(SimulatedArtist artist, int window, int fatigueSteps = 0) =>
		ScoutingPerception.PerceivedQuality(artist, Label, window, fatigueSteps, PlayerScoutingConfidence);

	private float FatigueInstinctNoise(int score) {
		int effective = score - FatigueFogSteps;
		return InstinctNoise(effective) + .10f * Math.Max(0, Math.Min(score, 1) - effective);
	}

	public static int InstinctScore(ExecutiveInstinctProfile p, ExecutiveVoice v) => v switch {
		ExecutiveVoice.Ear => p.TheEar, ExecutiveVoice.Street => p.TheStreet, ExecutiveVoice.Suit => p.TheSuit, ExecutiveVoice.Fixer => p.TheFixer, _ => 0,
	};

	private static void SetInstinct(ExecutiveInstinctProfile p, ExecutiveVoice v, int value) {
		switch (v) {
			case ExecutiveVoice.Ear: p.TheEar = value; break;
			case ExecutiveVoice.Street: p.TheStreet = value; break;
			case ExecutiveVoice.Suit: p.TheSuit = value; break;
			case ExecutiveVoice.Fixer: p.TheFixer = value; break;
		}
	}

	internal void AddTrustForChecks(Musician m, float delta) => AddTrust(m, delta);
	internal void AddMasterForChecks(Record record) => masters.Add(new Master { Record = record, ArtistId = record.artistId, SongTitle = record.title, Cut = TimeManager.Instance.CurrentDate });
	internal void ShipForChecks(string a, string b) => FireRelease(new PlannedRelease { Master = masters.First(m => m.Record.recordId == a), BSide = masters.First(m => m.Record.recordId == b) }, TimeManager.Instance.CurrentDate);
	internal void PirateForChecks(string recordId, string regionId) => industryJobs.Add(new() { Kind = DecisionCallKind.BootlegAlert, RecordId = recordId, RegionId = regionId, Day = SceneDay, Until = SceneDay + 21 });
	internal void BustForChecks(string station) => NotePayolaBust(station);
	internal void PlantBillForChecks() => SettlePlantCreditIfDue();
	internal void MonthEndForChecks() => OnMonthChanged(TimeManager.Instance.CurrentDate);
	internal void OweForChecks(string payee, float amount) => Legal.Debts.Add(new() { Matter = 900 + Legal.Debts.Count, Payee = payee, What = "A ruling", Remaining = amount, Instalment = Money(amount / 10f), DueDay = SceneDay + 30 });
	internal void CrewForChecks(OfficeRole role, string name, int skill) => Office.Crew.Add(new() { Role = role, Name = name, Skills = new() { skill, skill, skill, skill, skill }, Guarantee = 1f, StartDay = SceneDay, PaidThrough = SceneDay + 4000 });
	internal void OpenMatterForChecks(LegalMatter m) => OpenMatter(m);
	internal void LegalDawnForChecks() => CreditorsAtDawn();
	internal void AccrueExciseForChecks(int week, float gross, GameDate date) => AccruePlayerExciseWeek(week, gross, date);
	internal void AccruePayrollForChecks(float wages) => AccruePayrollWithholding(wages);
	internal void TaxesAtDawnForChecks() => TaxesAtDawn();
	internal void AddVisitForChecks(BandVisit v) => bandVisits.Add(v);
	internal void SetInstinctForChecks(ExecutiveVoice v, int value) => SetInstinct(BaseInstinctProfile, v, value);

	public static readonly ExecutiveVoice[] InstinctVoices = { ExecutiveVoice.Ear, ExecutiveVoice.Street, ExecutiveVoice.Suit, ExecutiveVoice.Fixer };

	/// <summary>Whether a point can still go anywhere: some instinct is below the cap.</summary>
	private bool AnyInstinctBelowCap => InstinctVoices.Any(v => BaseScore(v) < InstinctCap(v));
	private int InstinctCap(ExecutiveVoice voice) => HasGoldInstinctFeat(voice) ? 6 : InstinctPointCap;

	/// <summary>December points required to raise a base instinct by one.</summary>
	public static int InstinctUpgradeCost(int currentBaseScore) => currentBaseScore switch {
		<= 2 => 1,
		<= 4 => 2,
		_ => 1
	};

	/// <summary>A sitting rolled the lien: a year survived earns a point, if there's anywhere left to spend it.</summary>
	private void AwardDecemberPoint(int year) {
		if (!AnyInstinctBelowCap) return;
		InstinctPoints++;
		Note($"You got through {year}'s sitting. You earned a December point. Open Label Man from the Office to see your instincts.");
	}

	/// <summary>Why a point can't go on this instinct, or null.</summary>
	public string InstinctPointBlock(ExecutiveVoice v) {
		if (!InstinctVoices.Contains(v)) return "That isn't an instinct.";
		int score = BaseScore(v);
		if (score >= InstinctCap(v)) return score >= 6 ? "Already at Gold Record rank." : GoldInstinctFeatRequirement(v);
		int cost = InstinctUpgradeCost(score);
		if (InstinctPoints < cost) return cost == 1 && InstinctPoints == 0 ? "No point to spend." :
			$"Raising from {score} to {score + 1} takes {cost} points (you have {InstinctPoints}).";
		return null;
	}

	/// <summary>Spend a December point: one instinct up by one, on the ledger.</summary>
	public bool SpendInstinctPoint(ExecutiveVoice v, out string message) {
		message = InstinctPointBlock(v);
		if (message != null) return false;
		int from = BaseScore(v);
		SetInstinct(BaseInstinctProfile, v, from + 1);
		InstinctPoints -= InstinctUpgradeCost(from);
		instinctLedger.Add(new InstinctChange { Date = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate, Voice = v, From = from, To = from + 1,
			Why = from == 5 ? "Gold Record feat" : "December point" });
		message = v switch {
			ExecutiveVoice.Ear => $"The Ear: {from} to {from + 1}. A year of listening to what sold and what didn't.",
			ExecutiveVoice.Street => $"The Street: {from} to {from + 1}. You know more people than you did a year ago, and more of them know you.",
			ExecutiveVoice.Suit => $"The Suit: {from} to {from + 1}. A year of reading paper you didn't write.",
			_ => $"The Fixer: {from} to {from + 1}. You've seen how things actually get done.",
		};
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// ── save ───────────────────────────────────────────────────────────────────────────────────────

	private List<InstinctChangeSaveData> CaptureInstinctLedger() =>
		instinctLedger.Select(c => new InstinctChangeSaveData { Date = DateSave.From(c.Date), Voice = (int)c.Voice, From = c.From, To = c.To,
			Why = c.Why, Temporary = c.Temporary }).ToList();

	private void RestoreInstinctGrowth(int points, List<InstinctChangeSaveData> ledger) {
		InstinctPoints = System.Math.Max(0, points);
		instinctLedger.Clear();
		foreach (var c in ledger ?? new())
			if (c?.Date?.Valid == true) instinctLedger.Add(new InstinctChange { Date = c.Date.ToDate(), Voice = (ExecutiveVoice)c.Voice,
				From = c.From, To = c.To, Why = c.Why, Temporary = c.Temporary });
	}

	// ── checks ─────────────────────────────────────────────────────────────────────────────────────

	internal void SetInstinctPointsForChecks(int points) => InstinctPoints = points;
	internal (int Points, List<InstinctChangeSaveData> Ledger) CaptureInstinctsForChecks() => (InstinctPoints, CaptureInstinctLedger());
	internal void RestoreInstinctsForChecks(int points, List<InstinctChangeSaveData> ledger) => RestoreInstinctGrowth(points, ledger);
}

/// <summary>One instinct change (§4.3): when, which, from and to, and why. Absent in older saves.</summary>
public sealed class InstinctChangeSaveData {
	public DateSave Date { get; set; }
	public int Voice { get; set; }
	public int From { get; set; }
	public int To { get; set; }
	public string Why { get; set; }
	public bool Temporary { get; set; }
}
