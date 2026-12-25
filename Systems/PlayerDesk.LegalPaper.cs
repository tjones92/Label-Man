using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>The printed form's small lines. Each favours the label until a manager strikes it.</summary>
public enum FinePrint { UnissuedMasters, Approval, Recutting, ActName, LeavingMembers, Inspection, Guarantee }

/// <summary>The small lines of one act's contract as signed. An act with nothing on file signed the label's form.</summary>
public sealed record ActPaper {
	public string ArtistId { get; set; }
	public int SignedDay { get; set; }
	public List<FinePrint> Struck { get; set; } = new();
	/// <summary>What the label must pay the act every year whatever it sells; 0 for nothing.</summary>
	public float Guarantee { get; set; }
	public float EarnedAtYear { get; set; }
	public float AdvancePaid { get; set; }
	/// <summary>Members who were under twenty-one the day it was signed.</summary>
	public List<string> Minors { get; set; } = new();
	public int CourtDay { get; set; }
	public bool CourtApproved { get; set; }
	/// <summary>Royalties held back for a minor by order of the court.</summary>
	public float TrustHeld { get; set; }
	public int TrustDueDay { get; set; }
	public bool Has(FinePrint line) => Struck.Contains(line);
	public bool Inspect => Has(FinePrint.Inspection);
}

/// <summary>A departed act's hit, cut again for the label it went to.</summary>
public sealed record Recut { public string RecordId { get; set; } public string Rival { get; set; } public int Day { get; set; } }

/// <summary>One recording you control, for the vault page.</summary>
public sealed record VaultRow(string RecordId, string Title, string ArtistId, string Act, bool Departed, bool Issued, int Sold, float Worth, bool NeedsConsent, bool Pledged, string ReturnsNote);

// ============================================================================================
// FINE PRINT AND THE VAULT (LegalDepartmentDesign.md §4 and §8), and signing the young (slice 5).
//
// Without a manager the act signs your form. A manager strikes one or two lines, the same ones every time for that act, and
// they're on the page before you table anything. Putting one back costs you elsewhere in the package. What the lines do is
// only felt later: when the act leaves, when a tape is worth issuing, when somebody turns twenty-one.
// ============================================================================================
public partial class PlayerDesk {
	private const float FinePrintWeight = .05f, ManagerGuarantee = 1000f;
	public const float CourtFee = 85f, TrustRate = .25f;
	private const int CourtDays = 30, TrustDays = 30, RecutDays = 60, RecutHurtDays = 365, ConsentQuietDays = 90, OfAge = 21;

	private static readonly ActPaper PrintedForm = new();
	public ActPaper PaperFor(string artistId) => secretary?.Account?.Legal?.ActPapers.LastOrDefault(p => p.ArtistId == artistId) ?? PrintedForm;

	// ---- the lines --------------------------------------------------------------------------------------------------

	public static string PrintName(FinePrint line) => line switch {
		FinePrint.UnissuedMasters => "Tapes never issued", FinePrint.Approval => "A say in what comes out", FinePrint.Recutting => "Recording the same songs again",
		FinePrint.ActName => "The act's name", FinePrint.LeavingMembers => "Members who leave", FinePrint.Inspection => "Looking at the books", _ => "Money every year"
	};

	/// <summary>The line as printed, or as the manager has it. Always the words, never what they're worth.</summary>
	public static string PrintText(FinePrint line, bool struck, float guarantee = ManagerGuarantee) => (line, struck) switch {
		(FinePrint.UnissuedMasters, false) => "All recordings made hereunder, whether or not issued, shall be the sole property of the Company in perpetuity.",
		(FinePrint.UnissuedMasters, true) => "Recordings not issued during the term shall not be issued thereafter without the written consent of the Artist.",
		(FinePrint.Approval, false) => "The Company shall determine in its sole discretion which recordings shall be issued.",
		(FinePrint.Approval, true) => "No recording shall be issued without the written approval of the Artist.",
		(FinePrint.Recutting, false) => "The Artist shall not record for any other company any selection recorded hereunder within five years after the term.",
		(FinePrint.Recutting, true) => "Upon expiration of the term the Artist may record any selection for any person.",
		(FinePrint.ActName, false) => "The professional name of the Artist is and shall remain the property of the Artist.",
		(FinePrint.ActName, true) => "The professional name of the Artist shall be the property of the Artist's manager.",
		(FinePrint.LeavingMembers, false) => "The Company shall have the option of the exclusive services of any member who withdraws from the group.",
		(FinePrint.LeavingMembers, true) => "A member who withdraws from the group shall be free of all obligation hereunder.",
		(FinePrint.Inspection, false) => "Statements rendered by the Company shall be binding upon the Artist.",
		(FinePrint.Inspection, true) => "The Artist may at any time cause the books of the Company to be examined by an accountant of the Artist's choosing.",
		(_, false) => "The Company shall be under no obligation to pay other than as royalties accrue.",
		_ => $"The Company guarantees that the Artist shall receive not less than ${guarantee:N0} in each year of the term."
	};

	/// <summary>The one or two lines this act's manager won't have. The same for the same act and manager.</summary>
	public static IReadOnlyList<FinePrint> ManagerStrikes(SimulatedArtist act) {
		if (act == null) return Array.Empty<FinePrint>();
		bool second = MixedUnit($"{BandLife.WorldSeed}|fine|{act.artistId}") < .5f;
		return act.manager switch {
			ManagerArchetype.LocalHustler => new[] { second ? FinePrint.Inspection : FinePrint.LeavingMembers },
			ManagerArchetype.Shark => second ? new[] { FinePrint.Inspection, FinePrint.Guarantee } : new[] { FinePrint.Inspection, FinePrint.Recutting },
			ManagerArchetype.Svengali => second ? new[] { FinePrint.ActName, FinePrint.LeavingMembers } : new[] { FinePrint.ActName },
			ManagerArchetype.Visionary => second ? new[] { FinePrint.Approval, FinePrint.UnissuedMasters } : new[] { FinePrint.UnissuedMasters, FinePrint.Recutting },
			_ => Array.Empty<FinePrint>()
		};
	}

	private List<FinePrint> PutBack(string artistId) => Legal.PutBack.TryGetValue(artistId, out var lines) ? lines : new();
	public bool LinePutBack(string artistId, FinePrint line) => PutBack(artistId).Contains(line);
	/// <summary>What insisting on your own form costs the rest of the package.</summary>
	private float FinePrintCost(string artistId) => artistId == null || secretary?.Account?.Legal == null ? 0f : PutBack(artistId).Count * FinePrintWeight;

	/// <summary>Puts one of your lines back before tabling, or lets it go again. Free until the offer is on the table.</summary>
	public void ToggleLine(SimulatedArtist act, FinePrint line) {
		if (act == null || !ManagerStrikes(act).Contains(line)) return;
		if (!Legal.PutBack.TryGetValue(act.artistId, out var lines)) Legal.PutBack[act.artistId] = lines = new();
		if (!lines.Remove(line)) lines.Add(line);
		if (lines.Count == 0) Legal.PutBack.Remove(act.artistId);
		Changed?.Invoke();
	}

	/// <summary>Files the small lines the day a contract is signed. A renewal is new paper: what was struck is argued again, and
	/// anybody who has since come of age has now signed for themself.</summary>
	private void FileActPaper(SimulatedArtist act, float advance) {
		var struck = ManagerStrikes(act).Where(l => !PutBack(act.artistId).Contains(l)).ToList();
		float trust = PaperFor(act.artistId).TrustHeld;
		Legal.ActPapers.RemoveAll(p => p.ArtistId == act.artistId);
		Legal.PutBack.Remove(act.artistId);
		Legal.ActPapers.Add(new() { ArtistId = act.artistId, SignedDay = SceneDay, Struck = struck, Guarantee = struck.Contains(FinePrint.Guarantee) ? ManagerGuarantee : 0f, EarnedAtYear = act.totalRoyaltyEarnings,
			AdvancePaid = advance, Minors = MinorsOf(act).Select(m => m.personId).ToList(), TrustHeld = trust });
		act.contractLeavingMemberOption = !struck.Contains(FinePrint.LeavingMembers);
	}

	private ActPaper OwnPaper(string artistId) {
		if (Legal.ActPapers.LastOrDefault(p => p.ArtistId == artistId) is { } paper) return paper;
		var act = ActOf(artistId);
		paper = new() { ArtistId = artistId, SignedDay = SceneDay, EarnedAtYear = act?.totalRoyaltyEarnings ?? 0f };
		Legal.ActPapers.Add(paper);
		return paper;
	}

	/// <summary>Guarantees an act so much a year of your own accord. In California it's what lets a judge hold it to the contract.</summary>
	public bool GuaranteeYear(string artistId, float amount, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var act = ActOf(artistId);
		if (!OnRoster(act)) { message = "That act isn't on your roster."; return false; }
		var paper = OwnPaper(artistId);
		if (amount <= paper.Guarantee) { message = "They have that already."; return false; }
		if (!DeskSpendMinutes(20)) { message = "There isn't time today."; return false; }
		paper.Guarantee = amount;
		foreach (var member in act.members.Where(m => m.isActive)) member.loyalty = Math.Min(1f, member.loyalty + .05f);
		message = $"{act.stageName} {ActGrammar.Verb(act, "is", "are")} guaranteed ${amount:N0} a year. What the records don't earn, you make up.";
		AddOfficePaper("Guarantee", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Once a year on the day it was signed: what the records didn't earn goes on the next statement.</summary>
	private void GuaranteesAtDawn() {
		foreach (var paper in Legal.ActPapers.Where(p => p.Guarantee > 0f && SceneDay > p.SignedDay && (SceneDay - p.SignedDay) % 365 == 0)) {
			var act = ActOf(paper.ArtistId);
			if (!OnRoster(act)) continue;
			float earned = Math.Max(0f, act.totalRoyaltyEarnings - paper.EarnedAtYear) + paper.AdvancePaid;
			paper.EarnedAtYear = act.totalRoyaltyEarnings;
			paper.AdvancePaid = 0f;
			float shortBy = Money(paper.Guarantee - earned);
			if (shortBy <= 0f) continue;
			OweRoyalty(act.artistId, shortBy);
			Label.monthlyExpenses += shortBy;
			Note($"{act.stageName} earned ${earned:N0} of the ${paper.Guarantee:N0} you guaranteed. ${shortBy:N2} goes on the next statement.");
		}
	}

	// ---- the vault --------------------------------------------------------------------------------------------------

	/// <summary>The contract this act signed says you have to ask before this comes out.</summary>
	public bool ConsentNeeded(Record record) {
		if (record == null || Label == null || ActOf(record.artistId) is not { } act || Legal.Consents.Contains(record.recordId)) return false;
		var paper = PaperFor(act.artistId);
		return paper.Has(FinePrint.Approval) || !OnRoster(act) && paper.Has(FinePrint.UnissuedMasters);
	}

	/// <summary>Every recording the label controls, issued or not, and whoever made it. Departed acts first.</summary>
	public List<VaultRow> Vault() {
		var rows = new List<VaultRow>();
		void Add(Record r, string title, bool issued, int sold) {
			var act = ActOf(r.artistId);
			var paper = PaperFor(r.artistId);
			rows.Add(new(r.recordId, title, r.artistId, act?.stageName ?? r.artistName, !OnRoster(act), issued, sold, MasterWorth(r.recordId), !issued && ConsentNeeded(r), MasterPledged(r.recordId),
				!OnRoster(act) && paper.Has(FinePrint.Recutting) ? "They may record it again elsewhere." : null));
		}
		foreach (var m in masters.Where(m => !m.Released && m.Record != null && !MasterGone(m.Record.recordId))) Add(m.Record, m.SongTitle, false, 0);
		foreach (var r in ReleasedRecords.Where(r => r.baseRecord is { playerMasterDealId: null } && !MasterGone(r.baseRecord.recordId))) Add(r.baseRecord, r.baseRecord.title, true, (int)r.totalUnitsSold);
		return rows.OrderByDescending(r => r.Departed).ThenBy(r => r.Issued).ThenByDescending(r => r.Worth).ThenBy(r => r.RecordId, StringComparer.Ordinal).ToList();
	}

	private Record VaultRecord(string recordId) => masters.FirstOrDefault(m => m.Record?.recordId == recordId)?.Record ?? FindReleasedRecord(recordId)?.baseRecord;

	public CheckRead ConsentRead(Record record, bool withMoney) {
		var act = ActOf(record.artistId);
		var read = new CheckRead { Voice = ExecutiveVoice.Suit, Instinct = EffectiveInstinct(ExecutiveVoice.Suit), Difficulty = CheckDifficulty.Medium,
			Key = $"{BandLife.WorldSeed}|legal|consent|{record.recordId}|{withMoney}|{SceneDay / ConsentQuietDays}" };
		if (withMoney) read.Modifiers.Add(("there's a cheque with it", 3));
		if ((record.hookStrength + record.productionQuality) * .5f >= .6f) read.Modifiers.Add(("it's good, and they know it", 2));
		else if ((record.hookStrength + record.productionQuality) * .5f < .4f) read.Modifiers.Add(("they never liked it", -2));
		if (act != null && ActLoyalty(act) >= .6f) read.Modifiers.Add(("they think well of you", 1));
		if (Legal.Matters.Any(m => m.ArtistId == record.artistId && !m.Yours && m.Outcome is MatterOutcome.Lost or MatterOutcome.Default)) read.Modifiers.Add(("you've been in court together", -3));
		return read;
	}
	public float ConsentCash(string recordId) => Money(Math.Max(50f, MasterWorth(recordId) * .5f));
	private int RefusedOn(string recordId) => Legal.Refusals.TryGetValue(recordId, out int day) ? day : int.MinValue / 2;

	public string ConsentBlock(string recordId, bool withMoney) => VaultRecord(recordId) is not { } r || !ConsentNeeded(r) ? "Nobody has to be asked."
		: SceneDay - RefusedOn(recordId) < ConsentQuietDays ? $"They said no. Leave it until {DayText(RefusedOn(recordId) + ConsentQuietDays)}."
		: withMoney && Label.cashReserves < ConsentCash(recordId) ? $"You'd want ${ConsentCash(recordId):N2} to send with it." : null;

	/// <summary>Asks the act for its consent, with a cheque or without. A no holds for a quarter.</summary>
	public bool AskConsent(string recordId, bool withMoney, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (ConsentBlock(recordId, withMoney) is { } block) { message = block; return false; }
		if (!DeskSpendMinutes(20)) { message = "There isn't time today."; return false; }
		var record = VaultRecord(recordId);
		var read = ConsentRead(record, withMoney);
		var (a, b) = CheckDice(read.Key);
		string who = ActName(record.artistId);
		if (CheckPasses(a, b, read.Bonus, (int)read.Difficulty)) {
			if (withMoney) OfficeExpense(ConsentCash(recordId));
			Legal.Consents.Add(recordId);
			message = $"{who} signed the consent for “{record.title}”.";
			AddOfficePaper("Consent to release", message);
		} else {
			Legal.Refusals[recordId] = SceneDay;
			message = $"{who} won't have “{record.title}” come out.";
		}
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Called as a record ships. Going ahead without the consent the contract asks for is on the file from that day.</summary>
	private void NoteUnconsented(Record a, string bSideId) {
		foreach (var record in new[] { a, masters.FirstOrDefault(m => m.Record?.recordId == bSideId)?.Record }.Where(r => r != null && ConsentNeeded(r))) Legal.Unconsented[record.recordId] = a.recordId;
	}

	private void FindVaultMatters() {
		foreach (var (id, single) in Legal.Unconsented.OrderBy(x => x.Key, StringComparer.Ordinal).ToList()) {
			var rec = FindReleasedRecord(single);
			if (rec?.baseRecord == null || HasMatter(MatterKind.VaultRelease, recordId: single) || SceneDay - LocalSceneRoomService.Day(rec.baseRecord.releaseDate) < 10) continue;
			var record = VaultRecord(id) ?? rec.baseRecord;
			if (ActOf(record.artistId) is not { } act || !RoomForMatter()) return;
			float gross = (int)rec.totalUnitsSold * .1f;
			OpenMatter(new LegalMatter { Kind = MatterKind.VaultRelease, Other = SpeaksFor(act), OtherId = act.artistId, ArtistId = act.artistId, RecordId = single,
				Cause = $"You put out “{record.title}” without {act.stageName}'s consent, and the contract says you need it.",
				Claim = $"Your company has issued “{record.title}” without the written consent of {act.stageName}, which the agreement between you expressly requires. My client does not consider the performance fit for issue. " +
					"We require that it be withdrawn from sale at once, that all copies be recalled and destroyed, and that my client be compensated.",
				Principal = Math.Max(100f, gross), Demand = Math.Max(150f, gross * 1.5f), Exposure = Math.Max(600f, gross * 4f), Strength = .9f }, "Attorneys at Law");
		}
	}

	private void WatchRecuts() {
		foreach (var gone in rosterDepartures.Where(d => d.Kind == RosterDepartureKind.SignedElsewhere && SceneDay - d.Day == RecutDays)) {
			var act = ActOf(gone.ArtistId);
			var rival = CompetitorManager.Instance?.GetLabel(act?.labelId);
			var hit = ReleasedRecords.Where(r => r.baseRecord?.artistId == gone.ArtistId && r.totalUnitsSold >= HitCopies && !MasterGone(r.baseRecord.recordId)).OrderByDescending(r => r.totalUnitsSold)
				.ThenBy(r => r.baseRecord.recordId, StringComparer.Ordinal).FirstOrDefault();
			if (rival == null || hit == null || rival.isPlayerOwned) continue;
			if (!PaperFor(gone.ArtistId).Has(FinePrint.Recutting)) { Note($"{rival.labelName} asked about {act.stageName} cutting “{hit.baseRecord.title}” over again. Your contract says not for five years."); continue; }
			Legal.Recuts.Add(new() { RecordId = hit.baseRecord.recordId, Rival = rival.labelName, Day = SceneDay });
			Note($"{act.stageName} {ActGrammar.Verb(act, "has", "have")} cut “{hit.baseRecord.title}” again for {rival.labelName}. Their contract with you let them, and it'll cost your version.");
		}
	}

	/// <summary>A rival's new cut of the same hit takes a part of what yours would have sold.</summary>
	private float RecutDemand(string recordId) => Legal.Recuts.Any(r => r.RecordId == recordId && SceneDay - r.Day < RecutHurtDays) ? .7f : 1f;

	// ---- signing the young ------------------------------------------------------------------------------------------

	/// <summary>A person's birthday: the same one always, and never the 29th of February.</summary>
	public static (int Month, int Day) BirthdayOf(Musician m) => BirthdayOf(m.personId);
	public static (int Month, int Day) BirthdayOf(string personId) {
		int n = (int)(MixedUnit($"{BandLife.WorldSeed}|birthday|{personId}") * 365f), month = 1;
		foreach (int length in new[] { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 }) { if (n < length) break; n -= length; month++; }
		return (month, n + 1);
	}
	private static int ComesOfAge(Musician m) { var (month, day) = BirthdayOf(m); return LocalSceneRoomService.Day(new GameDate(m.birthYear + OfAge, month, day)); }
	public IEnumerable<Musician> MinorsOf(SimulatedArtist act) => act?.members?.Where(m => m is { isActive: true, birthYear: > 0 } && ComesOfAge(m) > SceneDay) ?? Enumerable.Empty<Musician>();

	/// <summary>What the contract page says about a member too young to sign alone.</summary>
	public string MinorNote(SimulatedArtist act) {
		var young = MinorsOf(act).ToList();
		if (young.Count == 0) return null;
		string names = string.Join(" and ", young.Select(m => m.FullName));
		return $"{names} {(young.Count == 1 ? "is" : "are")} under twenty-one. A parent signs beside {(young.Count == 1 ? "them" : "each of them")}.";
	}

	public string CourtBlock(string artistId) {
		bool california = Label?.homeCityId is "los_angeles" or "san_francisco";
		bool newYork = Label?.homeCityId == "new_york";
		if (!california && !newYork) return "Only the New York and California courts do this.";
		if (newYork && YearNow < 1961) return "There's no such law in New York until 1961.";
		return PaperFor(artistId) is not { Minors.Count: > 0 } paper || !OnRoster(ActOf(artistId)) ? "There's nobody under twenty-one on that contract." : paper.CourtApproved ? "The court has approved it."
			: paper.CourtDay > 0 ? $"It's before the judge on {DayText(paper.CourtDay)}." : Label.cashReserves < CourtFee ? $"It costs ${CourtFee:F0}." : null;
	}

	/// <summary>Asks the court to approve a minor's contract. It holds past twenty-one, and in return the judge caps it at three
	/// years and has a quarter of the royalties put aside.</summary>
	public bool AskCourt(string artistId, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (CourtBlock(artistId) is { } block) { message = block; return false; }
		if (!DeskSpendMinutes(60)) { message = "There isn't time today."; return false; }
		OfficeExpense(CourtFee);
		OwnPaper(artistId).CourtDay = OfficeBusinessDay(SceneDay + CourtDays, 1);
		message = $"The petition for {ActName(artistId)}'s contract is filed. It's heard on {DayText(PaperFor(artistId).CourtDay)}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private void MinorsAtDawn() {
		foreach (var paper in Legal.ActPapers.ToList()) {
			var act = ActOf(paper.ArtistId);
			if (act == null) continue;
			if (paper.CourtDay > 0 && paper.CourtDay <= SceneDay && !paper.CourtApproved && OnRoster(act)) ApproveContract(paper, act);
			foreach (var m in act.members.Where(m => paper.Minors.Contains(m.personId))) {
				int day = ComesOfAge(m);
				if (day - SceneDay == 60 && OnRoster(act) && !paper.CourtApproved) {
					Note($"{m.FullName} turns twenty-one on {DayText(day)}. They signed with you as a minor.");
					FlagSkipStop($"{m.FullName} turns twenty-one on {DayText(day)}", EventType.Reminder);
				}
				if (day == SceneDay && paper.TrustHeld > 0f && paper.TrustDueDay == 0) {
					paper.TrustDueDay = SceneDay + TrustDays;
					Note($"{m.FullName} is twenty-one. The ${paper.TrustHeld:N2} you've been holding is due by {DayText(paper.TrustDueDay)}.");
					FlagSkipStop("Money held for a minor falls due", EventType.Reminder);
				}
			}
			if (paper.TrustHeld > 0f && paper.TrustDueDay == 0 && !OnRoster(act)) paper.TrustDueDay = SceneDay + TrustDays;
			FindMinorMatters(paper, act);
		}
	}

	private void ApproveContract(ActPaper paper, SimulatedArtist act) {
		paper.CourtApproved = true;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0, most = week + Math.Max(0, 156 - (SceneDay - paper.SignedDay) / 7);
		string cut = "";
		if (act.contractExpiresWeek > most) { act.contractExpiresWeek = most; act.contractExpiresYear = Math.Min(act.contractExpiresYear, YearNow + (most - week + 51) / 52); cut = " The judge cut it to three years."; }
		if (act.royaltyRate < .03f) { act.royaltyRate = .03f; cut += " The judge raised the royalty to 3%."; }
		string text = $"The court has approved {act.stageName}'s contract. It holds past twenty-one.{cut} A quarter of the royalties are to be held until then.";
		AddOfficePaper("Order approving a minor's contract", text);
		Note(text);
		FlagSkipStop("The court approved the contract", EventType.Reminder);
	}

	/// <summary>The part of a quarter's cheques that stays with you under court orders. It isn't your money.</summary>
	private float HoldTrusts(int quarter) {
		float held = 0f;
		foreach (var paper in Legal.ActPapers.Where(p => p.CourtApproved && p.TrustDueDay == 0)) {
			if (ActOf(paper.ArtistId) is not { } act || !act.members.Any(m => paper.Minors.Contains(m.personId) && ComesOfAge(m) > SceneDay)) continue;
			float part = Money(Catalog.Owed.Where(o => o.Quarter == quarter && o.ArtistId == paper.ArtistId).Sum(o => o.Amount) * TrustRate);
			paper.TrustHeld = Money(paper.TrustHeld + part);
			held += part;
		}
		return held;
	}
	public float TrustsHeld => Money(Legal.ActPapers.Sum(p => p.TrustHeld));

	public bool PayTrust(string artistId, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		var paper = Legal.ActPapers.LastOrDefault(p => p.ArtistId == artistId && p.TrustHeld > 0f);
		if (paper == null) { message = "You aren't holding anything for them."; return false; }
		if (paper.TrustDueDay == 0) { message = "It isn't due until they're twenty-one."; return false; }
		if (Label.cashReserves < paper.TrustHeld) { message = $"It should be ${paper.TrustHeld:N2}, and you have ${Label.cashReserves:N2}."; return false; }
		if (!DeskSpendMinutes(5)) { message = "There isn't time today."; return false; }
		LabelCompanyAccounts.ChangeCash(Label, -paper.TrustHeld, LabelCashKind.Financing);
		message = $"{ActName(artistId)} has the ${paper.TrustHeld:N2} you held.";
		paper.TrustHeld = 0f;
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private void FindMinorMatters(ActPaper paper, SimulatedArtist act) {
		if (paper.TrustHeld > 0f && paper.TrustDueDay > 0 && SceneDay > paper.TrustDueDay && !HasMatter(MatterKind.MissingTrust, artistId: act.artistId) && RoomForMatter())
			OpenMatter(new LegalMatter { Kind = MatterKind.MissingTrust, Other = SpeaksFor(act), OtherId = act.artistId, ArtistId = act.artistId,
				Cause = $"The court had you hold ${paper.TrustHeld:N2} for {act.stageName}. It fell due {DayText(paper.TrustDueDay)} and it hasn't been paid.",
				Claim = $"By order of the court your company undertook to hold one quarter of the royalties of {act.stageName}. The sum of ${paper.TrustHeld:N2} is overdue. We should like to know where it is.",
				Principal = paper.TrustHeld, Demand = paper.TrustHeld * 1.1f, Exposure = paper.TrustHeld * 2.5f + 200f, Strength = .97f }, "Attorneys at Law");
		if (paper.CourtApproved || !OnRoster(act) || ActCopies(act.artistId) < HitCopies || HasMatter(MatterKind.OfAge, artistId: act.artistId)) return;
		var grown = act.members.FirstOrDefault(m => m.isActive && paper.Minors.Contains(m.personId) && ComesOfAge(m) <= SceneDay && SceneDay - ComesOfAge(m) < 365);
		if (grown == null || act.contractExpiresWeek - (ChartManager.Instance?.GetCurrentChartWeek() ?? 0) < 13 || !RoomForMatter()) return;
		float bonus = Math.Max(250f, ActCopies(act.artistId) * .01f);
		OpenMatter(new LegalMatter { Kind = MatterKind.OfAge, Other = SpeaksFor(act), OtherId = act.artistId, ArtistId = act.artistId,
			Cause = $"{grown.FullName} signed with you under age, turned twenty-one on {DayText(ComesOfAge(grown))}, and no court had approved the contract.",
			Claim = $"{grown.FullName} attained the age of twenty-one years on {DayText(ComesOfAge(grown))} and does not consider themself bound by a paper signed as a child. Other companies have expressed an interest. " +
				$"{grown.firstName} would sooner stay where they started, and would sign again for ${bonus:N0} and a fairer share.",
			Principal = bonus, Demand = bonus, Exposure = bonus, Strength = .93f }, "Artist's representative");
	}

	/// <summary>Signed again of age: nobody on it is a minor any more.</summary>
	private void Ratify(string artistId) {
		var paper = OwnPaper(artistId);
		paper.Minors.RemoveAll(id => ActOf(artistId)?.members.FirstOrDefault(m => m.personId == id) is not { } m || ComesOfAge(m) <= SceneDay);
	}

	// ---- two contracts ----------------------------------------------------------------------------------------------

	/// <summary>Whose unexpired paper this act was still under when you signed it. Read before the new terms are written.</summary>
	private (AILabel Label, int Weeks)? StillSignedTo(SimulatedArtist act) {
		int left = (act?.contractExpiresWeek ?? 0) - (ChartManager.Instance?.GetCurrentChartWeek() ?? 0);
		if (act == null || left < 13 || act.lastDropReason != ArtistDropReason.Voluntary || string.IsNullOrEmpty(act.royaltyAccountLabelId) || act.royaltyAccountLabelId == Label?.labelId) return null;
		return CompetitorManager.Instance?.GetLabel(act.royaltyAccountLabelId) is { IsActive: true, isPlayerOwned: false } old ? (old, left) : null;
	}

	private void FindContractMatters() {
		foreach (var (artistId, claim) in Legal.OldPaper.OrderBy(x => x.Key, StringComparer.Ordinal).ToList()) {
			var act = ActOf(artistId);
			var old = CompetitorManager.Instance?.GetLabel(claim);
			if (!OnRoster(act) || old is not { IsActive: true }) { Legal.OldPaper.Remove(artistId); continue; }
			// They only care once it sells.
			if (ActCopies(artistId) < HitCopies / 3 || !RoomForMatter()) continue;
			Legal.OldPaper.Remove(artistId);
			float worth = Math.Max(300f, ActCopies(artistId) * .03f);
			OpenMatter(new LegalMatter { Kind = MatterKind.TwoContracts, Other = old.labelName, OtherId = old.labelId, ArtistId = artistId,
				Cause = $"{act.stageName} still had time to run on a contract with {old.labelName} the day you signed them.",
				Claim = $"{act.stageName} is under contract to this company, which has not released them. Your issue of their recordings is in disregard of that contract. We are prepared to discuss terms on which we should give them up.",
				Principal = worth * .5f, Demand = worth, Exposure = worth * 2.5f, Strength = .75f }, "Legal Department");
		}
	}

	private void ClosePaperMatter(LegalMatter m) {
		bool lost = m.Outcome is MatterOutcome.Lost or MatterOutcome.Default;
		var act = ActOf(m.ArtistId);
		switch (m.Kind) {
			case MatterKind.VaultRelease:
				if (lost) { PullRecord(m.RecordId); GiveUpMaster(m.RecordId); }
				else if (m.Outcome is MatterOutcome.Paid or MatterOutcome.Settled && !RecordPulled(m.RecordId))
					foreach (string id in Legal.Unconsented.Where(x => x.Value == m.RecordId).Select(x => x.Key).ToList()) Legal.Consents.Add(id);
				foreach (string id in Legal.Unconsented.Where(x => x.Value == m.RecordId).Select(x => x.Key).ToList()) Legal.Unconsented.Remove(id);
				break;
			case MatterKind.OfAge:
				if (lost) LetActGo(act, "They were under age when they signed, and they're not now.");
				else if (OnRoster(act)) Ratify(m.ArtistId);
				break;
			case MatterKind.TwoContracts when lost: LetActGo(act, $"{m.Other} had them first."); break;
			case MatterKind.MissingTrust when m.Outcome is not MatterOutcome.Dropped and not MatterOutcome.Won:
				if (Legal.ActPapers.LastOrDefault(p => p.ArtistId == m.ArtistId) is { } paper) paper.TrustHeld = 0f;
				break;
		}
	}
}
