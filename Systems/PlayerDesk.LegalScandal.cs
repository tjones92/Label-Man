using System;
using System.Collections.Generic;
using System.Linq;

public enum BanStance { Open, StoodBy, Changed, Pulled }

/// <summary>A record some town won't have. <see cref="Regions"/> are the markets that dropped it.</summary>
public sealed record RecordBan {
	public string RecordId { get; set; }
	public List<string> Regions { get; set; } = new();
	public string Tag { get; set; }
	public string Evidence { get; set; }
	public string By { get; set; }
	public int Day { get; set; }
	public int Until { get; set; }
	public BanStance Stance { get; set; }
	public int StanceDay { get; set; }
	/// <summary>What the fuss is worth where it isn't banned, .02 to .2.</summary>
	public float Curiosity { get; set; }
}

public sealed record PayolaBust { public int Day { get; set; } public string Station { get; set; } }

// ============================================================================================
// GOVERNMENT AND SCANDAL (LegalDepartmentDesign.md §6), and the suits a label brings over its own trade.
//
// A ban needs a big record and words somebody can point at (SongContentTags); it takes a market away, and the fuss can sell the
// record everywhere else. Libel needs an accusing lyric. Loose talk needs a figure you really gave a reporter. The government
// comes only after a real payola bust. Everybody who writes is invented. No draws: every chance is keyed on the record.
// ============================================================================================
public partial class PlayerDesk {
	private const int BanCopies = 12000, BanDays = 120, BanSpreadDays = 21, CuriosityDays = 70, CleanVersionDays = 14, LibelCopies = 15000, FederalCounterfeitDay = 5;
	public const float CleanVersionCost = 140f, PirateFilingFee = 60f;
	private const float BannedShare = .5f;

	// ---- "what are they singing?" -----------------------------------------------------------------------------------

	public RecordBan BanOn(string recordId) => secretary?.Account?.Legal?.Bans.LastOrDefault(b => b.RecordId == recordId);
	public IEnumerable<RecordBan> OpenBans => Legal.Bans.Where(b => b.Stance == BanStance.Open && b.Until > SceneDay);
	private static string RegionText(string id) => ChartManager.Instance?.GetRegionById(id)?.regionName ?? id;
	public string BanPlaces(RecordBan b) => string.Join(" and ", b.Regions.Select(RegionText));

	/// <summary>The words somebody could point at: one strong one, or two that add up. Drink never got a record banned.</summary>
	private static (string Tag, string Evidence, bool Marked)? Offence(RecordRuntimeData rec) {
		var found = MediaStandards.FindingsFor(rec).Where(f => f.Tag is not SongContentTags.Alcohol and not SongContentTags.ViolenceCrime).ToList();
		if (found.Where(f => f.Severity == ContentSeverity.Marked).Select(f => (SongContentTags.Finding?)f).FirstOrDefault() is { } strong) return (strong.Tag, strong.Evidence, true);
		return found.Count >= 2 ? (found[0].Tag, found[0].Evidence, false) : null;
	}

	private static string OffenceText(string tag) => tag switch {
		SongContentTags.SexualSuggestion => "what it's suggesting", SongContentTags.DrugReference => "what it's about, and they mean dope", SongContentTags.ExplicitLanguage => "the language",
		SongContentTags.ReligiousProvocation => "what it says about religion", _ => "its politics"
	};

	private void WatchBans() {
		foreach (var b in Legal.Bans.Where(b => b.Until > SceneDay && b.Stance == BanStance.StoodBy && b.StanceDay + BanSpreadDays == SceneDay && b.Regions.Count == 1).ToList()) {
			if (MixedUnit($"{BandLife.WorldSeed}|ban-spread|{b.RecordId}") >= .4f || BanRegion(FindReleasedRecord(b.RecordId), b.Tag, b.Regions) is not { } next) continue;
			b.Regions.Add(next);
			b.Until = SceneDay + BanDays;
			Note($"Stations around {RegionText(next)} have dropped “{TitleForRecord(b.RecordId)}” too.");
		}
		foreach (var rec in ReleasedRecords.Where(r => r.baseRecord is { format: ReleaseFormat.Single, playerMasterDealId: null } && r.totalUnitsSold >= BanCopies && r.weeksSinceRelease <= 30)
				.OrderBy(r => r.baseRecord.recordId, StringComparer.Ordinal)) {
			string id = rec.baseRecord.recordId;
			if (Legal.Bans.Any(b => b.RecordId == id) || IsMasterOut(id) || Offence(rec) is not { } offence) continue;
			if (MixedUnit($"{BandLife.WorldSeed}|ban|{id}") >= (offence.Marked ? .65f : .25f) || BanRegion(rec, offence.Tag, null) is not { } region) continue;
			string by = new[] { "the parents' league", "a church council", "the school board", "the police juvenile bureau" }[(int)(MixedUnit($"{BandLife.WorldSeed}|ban-by|{id}") * 4)];
			Legal.Bans.Add(new() { RecordId = id, Regions = new() { region }, Tag = offence.Tag, Evidence = offence.Evidence, By = by, Day = SceneDay, Until = SceneDay + BanDays,
				Curiosity = .02f + .18f * MixedUnit($"{BandLife.WorldSeed}|ban-buzz|{id}") });
			string text = $"Stations around {RegionText(region)} have dropped “{TitleForRecord(id)}” after a complaint from {by} over {OffenceText(offence.Tag)} ({offence.Evidence}). Shops there are sending it back under the counter. " +
				"Stand by it, change it or pull it: the paper is under STAFF → LEGAL.";
			AddOfficePaper("A record banned", text);
			Note(text);
			FlagSkipStop($"“{TitleForRecord(id)}” has been banned", EventType.Reminder);
			return;
		}
	}

	/// <summary>The market most likely to drop it: the South first over sex and religion, then wherever its number comes up.</summary>
	private static string BanRegion(RecordRuntimeData rec, string tag, List<string> already) => rec?.regionalData?.Where(p => p.Value is { awareness: >= .08f } && already?.Contains(p.Key) != true)
		.OrderByDescending(p => (p.Key == "deepsouth" && tag is SongContentTags.ReligiousProvocation or SongContentTags.SexualSuggestion ? 1f : 0f) + MixedUnit($"{BandLife.WorldSeed}|ban-where|{rec.baseRecord.recordId}|{p.Key}"))
		.ThenBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key).FirstOrDefault();

	/// <summary>What a ban does to sales in one market: half gone where it's banned, a little more where it's only talked about.</summary>
	private float BanDemand(string recordId, string regionId) {
		if (Legal.Bans.LastOrDefault(b => b.RecordId == recordId && b.Until > SceneDay) is not { } ban) return 1f;
		if (ban.Regions.Contains(regionId)) return BannedShare;
		int since = SceneDay - ban.Day;
		if (ban.Stance is BanStance.Changed or BanStance.Pulled || since >= CuriosityDays) return 1f;
		return 1f + ban.Curiosity * (ban.Stance == BanStance.StoodBy ? 1f : .5f);
	}

	private bool TryBan(string recordId, int minutes, out RecordBan ban, out string message) {
		ban = OpenBans.LastOrDefault(b => b.RecordId == recordId);
		if (!RequirePhysicalOffice(out message)) return false;
		if (ban == null) { message = "Nobody's waiting to hear about that one."; return false; }
		if (!DeskSpendMinutes(minutes)) { message = "There isn't time today."; return false; }
		return true;
	}

	private bool Took(RecordBan ban, BanStance stance, string said, float loyalty, out string message) {
		ban.Stance = stance;
		ban.StanceDay = SceneDay;
		if (ActOf(FindReleasedRecord(ban.RecordId)?.baseRecord?.artistId) is { } act) foreach (var m in act.members.Where(m => m.isActive)) m.loyalty = Math.Clamp(m.loyalty + loyalty, 0f, 1f);
		message = said;
		Note(said);
		Changed?.Invoke();
		return true;
	}

	public bool StandByRecord(string recordId, out string message) => TryBan(recordId, 20, out var ban, out message) &&
		Took(ban, BanStance.StoodBy, $"You've told the papers “{TitleForRecord(recordId)}” is a clean record and it stays out. {BanPlaces(ban)} won't play it. Everybody else wants to know why.", .04f, out message);

	/// <summary>New words over the same track. The town takes it back in a fortnight, and nobody's curious any more.</summary>
	public bool ChangeRecord(string recordId, out string message) {
		if (Label.cashReserves < CleanVersionCost) { message = $"New words and new lacquers cost ${CleanVersionCost:F0}."; return false; }
		if (!TryBan(recordId, 60, out var ban, out message)) return false;
		OfficeExpense(CleanVersionCost);
		ban.Until = SceneDay + CleanVersionDays;
		return Took(ban, BanStance.Changed, $"There's a clean “{TitleForRecord(recordId)}” on the way to the stations. {BanPlaces(ban)} will have it back in a couple of weeks.", -.03f, out message);
	}

	public bool PullBanned(string recordId, out string message) {
		if (!TryBan(recordId, 10, out var ban, out message)) return false;
		PullRecord(recordId);
		return Took(ban, BanStance.Pulled, $"“{TitleForRecord(recordId)}” is off the market.", -.08f, out message);
	}

	// ---- libel and loose talk ---------------------------------------------------------------------------------------

	private string Invented(string key) => LivingAuthor(new SongComposition { songId = key });

	private void FindScandalMatters() {
		foreach (var rec in ReleasedRecords.Where(r => r.baseRecord is { format: ReleaseFormat.Single, playerMasterDealId: null } && r.totalUnitsSold >= LibelCopies).OrderBy(r => r.baseRecord.recordId, StringComparer.Ordinal).ToList()) {
			var r = rec.baseRecord;
			var song = CompositionCatalogService.GetSong(r.songId);
			if (song?.demoTaxonomy?.lyricModes?.Contains(SongLyricMode.InvectiveAccusation) != true || CoverSource(r.songSource) || HasMatter(MatterKind.Libel, recordId: r.recordId) ||
				MixedUnit($"{BandLife.WorldSeed}|libel|{r.recordId}") >= .2f) continue;
			if (!RoomForMatter()) return;
			string who = Invented("libel|" + r.recordId);
			string job = new[] { "a county sheriff", "a used-car dealer", "a dance-hall owner", "a city councilman" }[(int)(MixedUnit($"{BandLife.WorldSeed}|libel-job|{r.recordId}") * 4)];
			OpenMatter(new LegalMatter { Kind = MatterKind.Libel, Other = who, RecordId = r.recordId, SongId = r.songId, ArtistId = r.artistId,
				Cause = $"“{r.title}” accuses somebody, and {who}, {job}, says everybody at home knows who.",
				Claim = $"I am told by a good many people that the party your record “{r.title}” calls what it does is me. I have a business and a family in this town. I want that record off the machines, and I want it said in the newspaper that it is a lie.",
				Principal = 250f, Demand = 600f, Exposure = Math.Max(2500f, (int)rec.totalUnitsSold * .1f), Strength = .12f + .28f * MixedUnit($"{BandLife.WorldSeed}|libel-like|{r.recordId}") }, "");
		}
		foreach (var talk in MediaAtmosphereService.Inquiries.Where(i => i.Kind == InquiryKind.OrdersQuestion && i.ClaimedUnits > i.ActualUnits && SceneDay - i.Day is >= 14 and < 90).ToList()) {
			if (FindReleasedRecord(talk.RecordId)?.baseRecord is not { } r || HasMatter(MatterKind.LooseTalk, recordId: r.recordId)) continue;
			if (!RoomForMatter()) return;
			var outside = OutsideSides(r.recordId).FirstOrDefault();
			var act = ActOf(r.artistId);
			if (outside == null && act == null) continue;
			float gap = talk.ClaimedUnits - talk.ActualUnits, owed = gap * (outside != null ? StatutoryRate : act.royaltyRate * .9f);
			OpenMatter(new LegalMatter { Kind = MatterKind.LooseTalk, Other = outside?.Publisher ?? SpeaksFor(act), RecordId = r.recordId, ArtistId = r.artistId,
				Cause = $"You told a reporter “{r.title}” had sold {talk.ClaimedUnits:N0}. It had sold {talk.ActualUnits:N0}.",
				Claim = $"We read with great interest your statement to the trade press that “{r.title}” has sold {talk.ClaimedUnits:N0} copies. Your statement to us shows a good many fewer. We look forward to your cheque for the difference.",
				Principal = 0f, Demand = Math.Max(20f, owed), Exposure = Math.Max(20f, owed), Strength = .1f }, "");
		}
		FindPayolaMatter();
	}

	/// <summary>New words for a song somebody says is about them. It ends the letter.</summary>
	public bool ChangeWords(int number, out string message) {
		if (!TryMatter(number, 60, out var m, out message)) return false;
		if (m.Kind != MatterKind.Libel) { message = "Nobody's asking for new words."; return false; }
		if (Label.cashReserves < CleanVersionCost) { message = $"New words and new lacquers cost ${CleanVersionCost:F0}."; return false; }
		DeskSpendMinutes(60);
		OfficeExpense(CleanVersionCost);
		m.Paid += CleanVersionCost;
		message = $"“{TitleForRecord(m.RecordId)}” has a new second verse, and {m.Other} has nothing to complain about.";
		CloseMatter(m, MatterOutcome.Settled, message);
		Changed?.Invoke();
		return true;
	}

	// ---- the government ---------------------------------------------------------------------------------------------

	/// <summary>47 U.S.C. § 508 took effect Sept. 13, 1960, making undisclosed payola a federal crime (up to $10,000 / 1 yr).</summary>
	public static readonly GameDate PayolaStatuteDate = new(1960, 9, 13);
	public bool CriminalPayolaLaw => TimeManager.Instance.CurrentDate >= PayolaStatuteDate;

	/// <summary>An order to stop, signed or entered against you. A second time costs money.</summary>
	public bool UnderOrder => Legal.OrderSigned > 0;

	public bool HasNoPayolaAffidavit(string stationId) =>
		!string.IsNullOrEmpty(stationId) && secretary?.Account?.Legal?.NoPayolaAffidavits?.Contains(stationId) == true;

	/// <summary>Signs a station's mandatory written "no-payola" affidavit. Gives station compliance trust (+rapport and
	/// +12% promo mailing landing chance post-Sept. 1960), while paying cash afterward converts a § 508 bust into a willful
	/// false-affidavit violation.</summary>
	public bool SignNoPayolaAffidavit(string stationId, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (string.IsNullOrEmpty(stationId)) { message = "Pick a station first."; return false; }
		if (HasNoPayolaAffidavit(stationId)) { message = "Your affidavit is already on file with that station."; return false; }
		if (!DeskSpendMinutes(5)) { message = "There isn't time to sign it today."; return false; }
		Legal.NoPayolaAffidavits.Add(stationId);
		var station = ChartManager.Instance?.GetRadioStation(stationId);
		if (station?.rt != null && Label != null) {
			float prev = station.rt.labelRapport.GetValueOrDefault(Label.labelId);
			station.rt.labelRapport[Label.labelId] = Math.Min(1f, prev + 0.08f);
		}
		string call = station?.callsign ?? stationId;
		message = $"Signed and mailed a written no-payola affidavit to {call}. Compliance opens their door — paying cash there now risks willful § 508 charges.";
		AddOfficePaper($"No-payola affidavit · {call}", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private void NotePayolaBust(string station) => Legal.Busts.Add(new() { Day = SceneDay, Station = station });

	private void FindPayolaMatter() {
		if (Legal.Busts.LastOrDefault() is not { } bust || Legal.Matters.Any(m => m.Kind == MatterKind.Payola && (Live(m) || m.OpenedDay >= bust.Day)) || SceneDay - bust.Day < 20) return;
		bool again = UnderOrder && bust.Day > Legal.OrderSigned;
		if (UnderOrder && !again) return;
		bool criminal = LocalSceneRoomService.Date(bust.Day) >= PayolaStatuteDate;
		string stationId = ChartManager.Instance?.AllReporterStations?.FirstOrDefault(s => s.callsign == bust.Station)?.stationId;
		bool brokeAffidavit = criminal && HasNoPayolaAffidavit(stationId);
		if (criminal) {
			float fine = brokeAffidavit ? 5000f : again ? 3500f : 2500f;
			OpenMatter(new LegalMatter { Kind = MatterKind.Payola, Other = "U.S. Department of Justice",
				Cause = $"Undisclosed payment at {bust.Station} on {DayText(bust.Day)} after 47 U.S.C. § 508 took effect." +
					(brokeAffidavit ? " A signed no-payola affidavit was on file with the station." : again ? " You were already under an FTC order." : ""),
				Claim = "Pursuant to 47 U.S.C. § 508 (effective Sept. 13, 1960), undisclosed payment to induce broadcast airplay is a federal offense punishable by up to $10,000 fine and/or one year imprisonment per violation." +
					(brokeAffidavit ? " A false written no-payola affidavit was submitted to the licensee." : ""),
				Principal = fine * 0.5f, Demand = fine, Exposure = 10000f, Strength = brokeAffidavit ? .95f : .88f }, "Criminal Division");
			return;
		}
		OpenMatter(new LegalMatter { Kind = MatterKind.Payola, Other = "The Federal Trade Commission",
			Cause = $"You were caught paying at {bust.Station} on {DayText(bust.Day)}." + (again ? " You were already under an order to stop." : ""),
			Claim = "The Commission has reason to believe that your company has made payments to disc jockeys to induce the broadcast of phonograph records without disclosure to the listening public, which is an unfair and deceptive practice. " +
				(again ? "Your company is already subject to an order in this matter." : "Your company may consent to an order requiring that it cease and desist."),
			Principal = again ? 500f : 0f, Demand = again ? 1000f : 0f, Exposure = again ? 5000f : 0f, Strength = .85f }, "Bureau of Litigation");
	}

	/// <summary>Signs the order: no admission, no fine, and a promise with teeth.</summary>
	public bool SignOrder(int number, out string message) {
		if (!TryMatter(number, 10, out var m, out message)) return false;
		if (m.Kind != MatterKind.Payola || m.Demand > 0f) { message = "There's nothing to sign."; return false; }
		DeskSpendMinutes(10);
		message = "You've signed it. You admit nothing, and you've promised to stop. If they catch you again it's money.";
		CloseMatter(m, MatterOutcome.Settled, message);
		Changed?.Invoke();
		return true;
	}

	private void CloseScandalMatter(LegalMatter m) {
		if (m.Kind == MatterKind.Payola && m.Outcome is not MatterOutcome.Won and not MatterOutcome.Dropped) Legal.OrderSigned = Math.Max(1, SceneDay);
		if (m.Kind == MatterKind.Libel && m.Outcome is MatterOutcome.Lost or MatterOutcome.Default) PullRecord(m.RecordId);
	}

	// ---- suits over your own trade ----------------------------------------------------------------------------------

	/// <summary>Records of yours somebody is pressing without you, and where.</summary>
	public IEnumerable<(string RecordId, string RegionId, string Title, string Region)> PiratedRecords => industryJobs.Where(j => j.Kind == DecisionCallKind.BootlegAlert && j.Until > SceneDay)
		.Select(j => (j.RecordId, j.RegionId, TitleForRecord(j.RecordId), RegionText(j.RegionId)));
	/// <summary>A counterfeit label became a federal crime on Oct. 9, 1962 (Public Law 87-773, 18 U.S.C. § 2318).</summary>
	public bool FederalCounterfeitLaw => TimeManager.Instance.CurrentDate >= new GameDate(1962, 10, 9);

	public bool CallFederalMen(string recordId, string regionId, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		var job = industryJobs.FirstOrDefault(j => j.Kind == DecisionCallKind.BootlegAlert && j.Until > SceneDay && j.RecordId == recordId && j.RegionId == regionId);
		if (job == null) { message = "The copies are gone."; return false; }
		if (!FederalCounterfeitLaw) { message = "It isn't a federal crime yet. You'd have to sue him."; return false; }
		if (!DeskSpendMinutes(15)) { message = "There isn't time today."; return false; }
		job.Until = Math.Min(job.Until, SceneDay + FederalCounterfeitDay);
		message = $"The federal men have the name of the shop. The copies in {RegionText(regionId)} should be gone by {DayText(job.Until)}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool SuePirate(string recordId, string regionId, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var job = industryJobs.FirstOrDefault(j => j.Kind == DecisionCallKind.BootlegAlert && j.Until > SceneDay && j.RecordId == recordId && j.RegionId == regionId);
		if (job == null) { message = "The copies are gone."; return false; }
		if (Legal.Matters.Any(m => m.Kind == MatterKind.Counterfeit && m.RecordId == recordId && m.OtherId == null && SceneDay - m.OpenedDay < 60)) { message = "You've sued him."; return false; }
		if (!SpendOnSuit(out message)) return false;
		job.Until = Math.Min(job.Until, SceneDay + 10);
		float lost = Math.Max(150f, (FindReleasedRecord(recordId)?.regionalData.GetValueOrDefault(regionId)?.unitsSoldThisWeek ?? 0) * 3 * .35f * .3f);
		OpenSuit(new LegalMatter { Kind = MatterKind.Counterfeit, Other = Invented($"pirate|{recordId}|{regionId}"), RecordId = recordId, Principal = lost, Demand = lost * 1.5f, Exposure = lost * 3f, Strength = .7f,
			Cause = $"Somebody in {RegionText(regionId)} pressed “{TitleForRecord(recordId)}” while your shelves were bare." }, out message);
		return true;
	}

	/// <summary>Out-of-state distributors escape home-court personal jurisdiction (Tiffany Records v. M. B. Krupp, 1969),
	/// forcing the label to retain local counsel in the defaulting distributor's state.</summary>
	public const float LocalCounselRetainer = 175f;
	public bool IsOutOfStateHouse(string distributorId) =>
		HouseFor(distributorId) is { } h && !string.IsNullOrEmpty(h.regionId) && !string.Equals(h.regionId, Label?.homeRegion, StringComparison.Ordinal);
	public float ShortSuitCost(OfficeShortPayment item) =>
		SuitFilingFee + (item != null && IsOutOfStateHouse(item.DistributorId) ? LocalCounselRetainer : 0f);

	/// <summary>A house that paid short and wouldn't make it good.</summary>
	public string ShortSuitBlock(OfficeShortPayment item) {
		float cost = ShortSuitCost(item);
		bool foreign = IsOutOfStateHouse(item.DistributorId);
		if (item.Owed < cost) return foreign ? $"Out-of-state suit takes local counsel (${cost:F0}); not worth chasing ${item.Owed:F2}." : "It isn't worth the filing fee.";
		return Label.cashReserves < cost ? (foreign ? $"Out-of-state suit needs ${cost:F0} (${SuitFilingFee:F0} filing + ${LocalCounselRetainer:F0} local counsel)." : $"It costs ${cost:F0} to file.") : null;
	}

	public bool SueShortHouse(string id, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var item = Office.ShortPayments.FirstOrDefault(s => s.Id == id);
		if (item == null) { message = "That's settled."; return false; }
		if (ShortSuitBlock(item) is { } block) { message = block; return false; }
		bool foreign = IsOutOfStateHouse(item.DistributorId);
		if (!SpendOnSuit(out message)) return false;
		if (foreign) OfficeExpense(LocalCounselRetainer);
		Office.ShortPayments.Remove(item);
		string where = foreign ? " (filed via local counsel in their state)" : "";
		OpenSuit(new LegalMatter { Kind = MatterKind.FalseCount, Other = item.House, OtherId = item.DistributorId, Principal = item.Owed, Demand = item.Owed, Exposure = item.Owed * 1.5f, Strength = foreign ? .72f : .78f,
			Cause = $"{item.House} paid ${item.Face - item.Owed:N2} on an invoice for ${item.Face:N2}, and you have the receipts.{where}" }, out message);
		if (foreign) message += $" Local counsel retainer: ${LocalCounselRetainer:F0}.";
		return true;
	}
}
