using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Somebody who left an act and went out on the road under its name.</summary>
public sealed record RivalUnit {
	public string ArtistId { get; set; }
	public string Act { get; set; }
	public string PersonId { get; set; }
	public string Person { get; set; }
	public int Day { get; set; }
	public int StoppedDay { get; set; }
	public bool Sued { get; set; }
}

/// <summary>What can be said against putting a single out, from what's on file.</summary>
public sealed record ReleaseRisk(string Text, MatterWeight Weight);

// ============================================================================================
// NAMES, THE RETAINER AND THE HOUSE COUNSEL (LegalDepartmentDesign.md §3, slice 7).
//
// A name is worth more than the people using it, and the contract says whose it is. A lawyer on retainer reads everything
// first and answers letters while you're out. One on the payroll runs the disputes inside a limit you set, and only what's
// over it needs you.
// ============================================================================================
public partial class PlayerDesk {
	private const int UnitDays = 365, UnitDelayDays = 45;
	private const float UnitDemand = .92f, NameMoveLoyalty = .35f;
	public static readonly float[] HouseLimits = { 0f, 100f, 250f, 500f, 1000f };

	// ---- whose name is it -------------------------------------------------------------------------------------------

	private static bool HardFeelings(DepartureKind kind) => kind is DepartureKind.Acrimony or DepartureKind.Fired or DepartureKind.SoloCareer or DepartureKind.WalkedOut;

	/// <summary>A singer who left on bad terms, and an act whose name fills a room without them.</summary>
	private void WatchNames() {
		foreach (var act in Label.roster.Where(a => a?.alumni is { Count: > 0 } && ActCopies(a.artistId) >= HitCopies && !Legal.Units.Any(u => u.ArtistId == a.artistId && UnitWorking(u))).OrderBy(a => a.artistId, StringComparer.Ordinal)) {
			foreach (var gone in act.alumni.Where(x => x.wasLeadVocalist && HardFeelings(x.departureKind) && YearNow - x.leftYear <= 1)) {
				if (Legal.Units.Any(u => u.ArtistId == act.artistId && u.PersonId == gone.personId) || MixedUnit($"{BandLife.WorldSeed}|unit|{act.artistId}|{gone.personId}") >= .55f) continue;
				if (!Legal.Left.TryGetValue(gone.personId, out int seen)) { Legal.Left[gone.personId] = SceneDay; continue; }
				if (SceneDay - seen < UnitDelayDays) continue;
				Legal.Units.Add(new() { ArtistId = act.artistId, Act = act.stageName, PersonId = gone.personId, Person = gone.name, Day = SceneDay });
				string text = $"{gone.name} is working the road with new people as {act.stageName}. Some of the crowds don't know the difference.";
				AddOfficePaper("Two of them", text);
				Note(text);
				FlagSkipStop($"Somebody else is working as {act.stageName}", EventType.Reminder);
				return;
			}
		}
	}

	private bool UnitWorking(RivalUnit u) => u.StoppedDay == 0 && SceneDay - u.Day < UnitDays;
	public IEnumerable<RivalUnit> RivalUnits => Legal.Units.Where(UnitWorking);
	private float UnitShare(string artistId) => Legal.Units.Any(u => u.ArtistId == artistId && UnitWorking(u)) ? UnitDemand : 1f;

	public bool SueUnit(string personId, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var unit = Legal.Units.LastOrDefault(u => u.PersonId == personId && UnitWorking(u));
		if (unit == null || unit.Sued) { message = "That's been seen to."; return false; }
		if (!SpendOnSuit(out message)) return false;
		unit.Sued = true;
		// The act's name is the act's, or the manager's. Either way it isn't the one who left's; a founder has more to say.
		bool founder = ActOf(unit.ArtistId)?.alumni?.FirstOrDefault(a => a.personId == personId) is { } was && was.joinedYear <= (ActOf(unit.ArtistId)?.formedYear ?? 0);
		float strength = (PaperFor(unit.ArtistId).Has(FinePrint.ActName) ? .8f : .7f) - (founder ? .2f : 0f);
		OpenSuit(new LegalMatter { Kind = MatterKind.RivalUnit, Other = unit.Person, OtherId = unit.PersonId, ArtistId = unit.ArtistId, Principal = 100f, Demand = 300f, Exposure = 600f, Strength = strength,
			Cause = $"{unit.Person} left {unit.Act} and has been working the road under the name." }, out message);
		return true;
	}

	private void CloseUnitSuit(LegalMatter m) {
		if (m.Kind != MatterKind.RivalUnit || !m.Yours || m.Outcome is not MatterOutcome.Won and not MatterOutcome.Settled) return;
		foreach (var u in Legal.Units.Where(u => u.PersonId == m.OtherId && u.StoppedDay == 0)) u.StoppedDay = SceneDay;
	}

	/// <summary>Whether the manager who owns the name would clear out everybody using it: the act has had enough of you, or is
	/// suing, and the paper says the name isn't theirs.</summary>
	public string NameMoveBlock(string artistId) {
		var act = ActOf(artistId);
		if (!OnRoster(act) || act.members.Count(m => m.isActive) < 3) return "It isn't that sort of act.";
		if (!PaperFor(artistId).Has(FinePrint.ActName) || act.manager == ManagerArchetype.None) return "The name belongs to the act.";
		if (Legal.NameMoves.Contains(artistId)) return "It's been done once.";
		return ActLoyalty(act) < NameMoveLoyalty || Legal.Matters.Any(m => Live(m) && !m.Yours && m.ArtistId == artistId) ? null : $"{act.managerName} has no quarrel with them.";
	}

	/// <summary>The manager keeps the name and finds new people to use it. The contract, and any claim that was the old ones'
	/// to press, goes on as before.</summary>
	public bool LetManagerReplaceThem(string artistId, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (NameMoveBlock(artistId) is { } block) { message = block; return false; }
		if (!DeskSpendMinutes(30)) { message = "There isn't time today."; return false; }
		var act = ActOf(artistId);
		int year = YearNow;
		var old = act.members.Where(m => m.isActive).ToList();
		foreach (var m in old) {
			BandLifeService.RemoveFromAct(act, m, DepartureKind.Fired, $"{act.managerName} kept the name", year);
			BandLifeService.HireReplacement(act, m, year, out _);
		}
		// Into the pool last, so nobody is hired straight back.
		foreach (var m in old.Where(m => PersonPool.HasCareerToContinue(m, year, CompositionCatalogService.HasAnyWriterCredit(m.personId))))
			PersonPool.Add(new PooledPerson { person = m, lastArtistId = act.artistId, lastStageName = act.stageName, lastGenre = act.primaryGenre, homeRegion = act.homeRegion, sinceYear = year, leftAs = DepartureKind.Fired });
		act.publicRecognition *= .8f;
		foreach (var m in act.members.Where(m => m.isActive)) m.loyalty = Math.Max(m.loyalty, .5f);
		Legal.NameMoves.Add(artistId);
		message = $"{act.managerName} let every one of {act.stageName} go on Friday. {Plural.Of(act.members.Count(m => m.isActive), "new face")} answered to the name on Monday.";
		AddOfficePaper("The same name", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// ---- before it goes out -----------------------------------------------------------------------------------------

	/// <summary>The house counsel, or a lawyer on retainer: somebody who reads everything first.</summary>
	public OfficeCrewMember HouseCounsel => OfficeCrew(OfficeRole.Legal) is { Paused: false } man && SceneDay >= man.StartDay && SceneDay < man.PaidThrough ? man : null;
	public bool OnRetainer => Legal.RetainerPaidThrough > SceneDay;
	private string LawyerName => HouseCounsel?.Name ?? "Your attorney";

	/// <summary>What could come of putting this out, from the paper on file and the songs themselves. Reads only.</summary>
	public List<ReleaseRisk> ReleaseRisks(string aSide, string bSide = null) {
		var risks = new List<ReleaseRisk>();
		foreach (string id in new[] { aSide, bSide }.Where(x => x != null)) {
			if (VaultRecord(id) is not { } record) continue;
			foreach (var side in OutsideSides(id).Where(s => !s.Licensed && s.RecordId == id)) risks.Add(new($"There's no licence for “{side.Title}”. {side.Publisher} can stop the record.", MatterWeight.Dangerous));
			if (ConsentNeeded(record)) risks.Add(new($"{ActName(record.artistId)}'s contract says you need their consent for “{record.title}”.", MatterWeight.Dangerous));
			bool ownSong = PublishesSong(record.publishingControl, record.publishingControllerLabelId, true) && !CoverSource(record.songSource);
			if (ownSong && record.originality < .4f && CompositionCatalogService.GetSong(record.songId) is { } song && NearestOlderSong(song, song.primaryGenre) is { } older)
				risks.Add(new($"“{record.title}” sounds a good deal like “{older.title}”. If it sells you'll hear from {PublisherOf(older.songId, null)}.", MatterWeight.Costly));
			if (Offence(new RecordRuntimeData { baseRecord = record }) is { } offence) risks.Add(new($"Some towns won't play “{record.title}”: {offence.Evidence}.", MatterWeight.Costly));
			if (Legal.OldPaper.TryGetValue(record.artistId, out string old)) risks.Add(new($"{ActName(record.artistId)} still had time to run with {CompetitorManager.Instance?.GetLabel(old)?.labelName} when you signed them.", MatterWeight.Dangerous));
		}
		return risks.GroupBy(r => r.Text).Select(g => g.First()).ToList();
	}
	public bool SomebodyReadsFirst => HouseCounsel != null || OnRetainer;

	// ---- the retainer -----------------------------------------------------------------------------------------------

	/// <summary>$75 to $150 a month, the same firm at the same price every time you ask.</summary>
	public float RetainerFee => 75f + 5f * (int)(MixedUnit($"{BandLife.WorldSeed}|retainer|{Label?.labelId}") * 16f);

	public bool SignRetainer(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (Legal.Retained) { message = "He's on retainer."; return false; }
		if (LawyerBlock(RetainerFee) is { } block) { message = block; return false; }
		if (!DeskSpendMinutes(LawyerVisitMinutes)) { message = "There isn't time today."; return false; }
		OfficeExpense(RetainerFee);
		Legal.Retained = true;
		Legal.RetainerPaidThrough = SceneDay + 30;
		message = $"The attorney is on retainer at ${RetainerFee:F0} a month. He reads everything first, and answers for you while you're out.";
		AddOfficePaper("Retainer agreement", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool EndRetainer(out string message) {
		message = Legal.Retained ? $"The retainer runs out {DayText(Legal.RetainerPaidThrough)}." : "There's nobody on retainer.";
		if (!Legal.Retained) return false;
		Legal.Retained = false;
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private void RetainerAtDawn() {
		if (!Legal.Retained || SceneDay < Legal.RetainerPaidThrough) return;
		if (Label.cashReserves < RetainerFee) {
			Legal.Retained = false;
			Note($"There wasn't ${RetainerFee:F0} for the attorney's retainer, so he's stopped.");
			return;
		}
		OfficeExpense(RetainerFee);
		Legal.RetainerPaidThrough += 30;
	}

	/// <summary>Everything read first, and nothing lost for want of an answer.</summary>
	private void LawyerReads() {
		if (!SomebodyReadsFirst) return;
		foreach (var m in Legal.Matters.Where(m => Live(m) && !m.Yours).OrderBy(m => m.Number).ToList()) {
			m.Explained = true;
			if (HouseCounsel != null) m.Counsel = true;
			if (SceneDay < m.DeadlineDay - 1 || m.HearingDay > 0 || m.Denied) continue;
			if (m.Stage == MatterStage.Filed) { AnswerNo(m, $"{LawyerName} put in an answer for you"); continue; }
			if (m.Stalled) continue;
			m.Stalled = true;
			m.DeadlineDay += StallDays;
			string said = $"{LawyerName} wrote to {m.Other} for more time. They'll wait until {DayText(m.DeadlineDay)}.";
			m.Log.Add($"{DayText(SceneDay)}: {said}");
			Note(said);
		}
	}

	// ---- the house counsel ------------------------------------------------------------------------------------------

	public bool SetHouseLimit(float limit, out string message) {
		Legal.HouseLimit = Math.Clamp(limit, 0f, HouseLimits[^1]);
		message = limit <= 0f ? "Nothing gets paid without you." : $"Anything up to ${Legal.HouseLimit:N0} can be settled without you.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>How much better than a hired lawyer he is before a judge.</summary>
	private float HouseEdge(LegalMatter m) => m.Counsel && HouseCounsel is { Skills.Count: > 3 } man ? Math.Clamp((man.Skills[3] - 50) / 400f, 0f, .1f) : 0f;

	/// <summary>One folder each working day: write back to the bluffs, settle what's inside the limit, answer the suits, and put
	/// what's left on your desk once, with what he'd do.</summary>
	private void HouseCounselAtDawn() {
		if (HouseCounsel is not { } man || !TradeDay(SceneDay)) return;
		foreach (var m in Legal.Matters.Where(m => Live(m) && !m.Yours && m.HearingDay == 0 && !m.Denied).OrderBy(m => m.DeadlineDay).ThenBy(m => m.Number).ToList()) {
			if (m.Kind == MatterKind.Payola || m.HouseStage == (int)m.Stage + 1) continue;
			// Two days to read it.
			if (SceneDay < (m.Stage == MatterStage.Filed ? m.FiledDay : MailDay(m.OpenedDay, 2)) + 2) continue;
			m.HouseStage = (int)m.Stage + 1;
			if (m.Strength < .35f) { AnswerNo(m, $"{man.Name} wrote back that you owe them nothing"); return; }
			if (m.Demand <= Legal.HouseLimit && m.Demand > 0f && Label.cashReserves >= m.Demand) {
				float offer = Money(m.Demand * .6f);
				bool took = m.Bargained == null && RulesFor(m.Kind).Offers.Contains(BargainOffer.LessMoney) && MatterUnit(m, $"house|{(int)m.Stage}") < .2f + man.Skills[2] / 200f;
				float paid = took ? offer : m.Demand;
				OfficeExpense(paid);
				m.Paid += paid;
				CloseMatter(m, took ? MatterOutcome.Settled : MatterOutcome.Paid, $"{man.Name} settled with {m.Other} for ${paid:N2}.");
				return;
			}
			string advice = m.Strength >= .75f ? "settle it" : m.Strength >= .5f ? "offer them less, and mean it" : "let me fight it";
			string text = $"{man.Name}: {m.Other} wants ${m.Demand:N2} over {RulesFor(m.Kind).Title.ToLowerInvariant()}. It's over my limit. I'd say {advice}. It needs your signature by {DayText(m.DeadlineDay)}.";
			m.Log.Add($"{DayText(SceneDay)}: {text}");
			AddOfficePaper("For your signature", text);
			Note(text);
			FlagSkipStop($"{m.Other}: over the lawyer's limit", EventType.Reminder);
			return;
		}
	}
}
