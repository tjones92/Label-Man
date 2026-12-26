using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>A wholesale house that heard a single and didn't take the line.</summary>
public sealed class LinePass {
	public string HouseId { get; set; }
	public string RecordId { get; set; }
	public int Day { get; set; }
	/// <summary>How strong the case was that day. The house listens again once it is better by <see cref="PlayerDesk.LineReopenGain"/>.</summary>
	public float Case { get; set; }
}

/// <summary>What a cold pitch to a market's wholesale houses rests on. Every term reads real state; the sum meets one bar.</summary>
public readonly record struct LineCase(string RecordId, string Title, float Track, float Fit, float Local, float Elsewhere,
	float Act, float Name, float Trades, float Argument, float Distance = 0f) {
	public float Total => Track + Fit + Local + Elsewhere + Act + Name + Trades + Argument - Distance;
}

/// <summary>
/// The cold wholesale pitch (author, 2026-12-23): a house with no regional proof in front of it goes on the label's real
/// standing and the single being pitched, not a flat 40%. Same shape as the master buyers (PlayerDesk.MasterDeals): each
/// house has its own fixed ear for each record, so a pass stands until the case itself gets better, and asking again is
/// not another roll. A market where the label has regional proof still takes the line (CompetitorManager.PlacePlayerLine).
/// Player-only, and it draws no random numbers. --flat-cold-line-pitch keeps the old 40% roll for comparison.
/// The weights and the bar are authored values.
/// </summary>
public partial class PlayerDesk {
	public const string FlatLinePitchSwitch = "--flat-cold-line-pitch";
	private static bool? flatLinePitch;
	public static bool FlatLinePitch => flatLinePitch ??= SimulationArguments.Get().Contains(FlatLinePitchSwitch);

	/// <summary>--no-home-first: distant houses ask for nothing and town sales don't reach the DJs, for comparison.</summary>
	public const string NoHomeFirstSwitch = "--no-home-first";
	private static bool? homeFirst;
	public static bool HomeFirst => homeFirst ??= !SimulationArguments.Get().Contains(NoHomeFirstSwitch);

	internal const float LineBar = 0.46f, LineEar = 0.15f, LineReopenGain = 0.04f;
	// A house hears the difference between records, not the absolute score: small labels' 1960 singles run .49 to .83 (5th to
	// 95th percentile) on hook .65 / production .35, so the case starts at .35 and is full at .85. From an unknown label that
	// comes to about 1 house in 8 for a typical first record (.60), 1 in 2 for a good one (.72) and 3 in 4 for a strong one (.78).
	private const float LineTrackFloor = 0.35f, LineTrackSpan = 0.50f;
	private const float LineTrackWeight = 0.55f, LineFitWeight = 0.12f, LineLocalWeight = 0.16f, LineSalesWeight = 0.08f,
		LineChartedWeight = 0.10f, LineTop40Weight = 0.20f, LineActWeight = 0.08f, LineNameWeight = 0.22f, LineReputationWeight = 0.10f,
		LineTradeScale = 0.40f;
	private const float LineNamePoints = 8f, LineSalesFull = 1500f, LineLocalCopies = 40f;   // copies people there have bought: a few shops with ten kids each
	// A small label breaks at home first (author, 2026-12-24). A house away from home holds back until something shows the record
	// or the label is real: business in another market (next door counts for more than across the country), a national chart
	// place, a name the trade knows, or the record already selling here because the player worked the town himself.
	private const float LineNearHold = 0.18f, LineFarHold = 0.28f, LineProofCopies = 500f, LineProofBreakout = 0.25f, LineFarProof = 0.6f;

	private readonly List<LinePass> linePasses = new();

	/// <summary>Singles there is a copy of to play: out, off the press, or on an acetate. Newest first.</summary>
	public IReadOnlyList<(string RecordId, string Title)> LinePitchSingles() => Label == null ? Array.Empty<(string, string)>()
		: ReleasedRecords.Where(r => r.baseRecord?.format == ReleaseFormat.Single).OrderBy(r => r.weeksSinceRelease).Select(r => r.baseRecord.recordId)
			.Concat(planned.Select(p => p.Master.Record.recordId).Where(id => StockFor(id)?.TotalPressed > 0 || AcetatesFor(id) > 0))
			.Where(id => !IsMasterOut(id)).Distinct(StringComparer.Ordinal).Select(id => (id, TitleForRecord(id))).ToList();

	/// <summary>The case for one single in one market, as it stands today.</summary>
	public LineCase LineCaseFor(string regionId, string recordId, float argument = 0f) {
		var runtime = ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId);
		var record = runtime?.baseRecord ?? masters.FirstOrDefault(m => m.Record?.recordId == recordId)?.Record;
		if (record == null) return default;
		var region = ChartManager.Instance?.GetRegionById(regionId);
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		var here = runtime?.regionalData?.GetValueOrDefault(regionId);
		int copiesHere = Math.Max(here?.unitsSoldTotal ?? 0, Mathf.RoundToInt(CopiesBoughtIn(recordId, regionId: regionId)));
		float local = Mathf.Clamp(Mathf.Max((here?.breakoutScore ?? 0f) / 0.20f, copiesHere / LineLocalCopies), 0f, 1f);
		int peak = runtime?.peakPosition ?? 0;
		var act = ArtistManager.Instance?.GetArtist(record.artistId);
		float name = LabelName01(), fame = ActFame01(act);
		return new LineCase(recordId, TitleForRecord(recordId),
			Distance: LineHold(regionId) * (1f - Mathf.Max(Mathf.Max(local, peak > 0 ? 1f : LineProofElsewhere(runtime, regionId)),
				Mathf.Max(Mathf.Max(name, fame), TownProofFor(recordId, regionId).Proof))),
			Track: LineTrackWeight * Mathf.Clamp((record.hookStrength * 0.65f + record.productionQuality * 0.35f - LineTrackFloor) / LineTrackSpan, 0f, 1f),
			Fit: LineFitWeight * Mathf.Clamp(region?.GetGenreAcceptance(record.primaryGenre, year) ?? 0f, 0f, 1f),
			Local: LineLocalWeight * local,
			Elsewhere: LineSalesWeight * Mathf.Clamp((runtime?.totalUnitsSold ?? 0) / LineSalesFull, 0f, 1f)
				+ (peak is > 0 and <= 40 ? LineTop40Weight : peak > 0 ? LineChartedWeight : 0f),
			Act: act == null ? 0f : LineActWeight * Mathf.Clamp(Mathf.Max(act.publicRecognition, act.momentum * 0.5f), 0f, 1f),
			Name: LineNameWeight * name + LineReputationWeight * Mathf.Clamp(Label?.reputation ?? 0f, 0f, 1f),
			Trades: LineTradeScale * ActiveTradeOutcome(recordId) switch {
				TradeOutcome.Spotlight => 0.30f, TradeOutcome.FourStar => 0.15f, _ => 0f },
			Argument: LineTradeScale * (RegionalLineBonus(regionId) + argument));
	}

	/// <summary>How much a house in this market holds back from a label based somewhere else, before any proof.</summary>
	private float LineHold(string regionId) => !HomeFirst || regionId == Label?.homeRegion ? 0f
		: DistanceModel.GetAdjacentRegions(Label?.homeRegion).Contains(regionId) ? LineNearHold : LineFarHold;

	/// <summary>The best business the record has done in any other market, 0-1. A market that borders this one counts in full.</summary>
	private float LineProofElsewhere(RecordRuntimeData runtime, string regionId) {
		if (runtime?.baseRecord == null) return 0f;
		var next = DistanceModel.GetAdjacentRegions(regionId);
		float best = 0f;
		foreach (var (other, data) in runtime.regionalData) {
			if (other == regionId || data == null) continue;
			// --player-local-reach: the copies must have gone in eight weeks, and a breakout score no longer stands in for them.
			bool recent = LocalReachApplies(runtime);
			float copies = Mathf.Max(recent ? RecentRegionSales(runtime.baseRecord.recordId, other, data.unitsSoldTotal) : data.unitsSoldTotal,
				CopiesBoughtIn(runtime.baseRecord.recordId, regionId: other));
			float proof = Mathf.Clamp(Mathf.Max(copies / LineProofCopies, recent || TownDoors ? 0f : data.peakBreakoutScore / LineProofBreakout), 0f, 1f);
			best = Mathf.Max(best, next.Contains(other) ? proof : proof * LineFarProof);
		}
		return best;
	}

	/// <summary>Copies people have bought over the counters, routes and tables the player supplies, in one city or one market. It fades
	/// about 5% a week, as the shops' own memory of a title does (PlayerDesk.TableCrowd).</summary>
	internal float CopiesBoughtIn(string recordId, string cityId = null, string regionId = null) {
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		return EnsureStops().Values.Where(s => s.TableCrowds.ContainsKey(recordId) &&
				(cityId != null ? s.CityId == cityId : DistanceModel.GetCityById(s.CityId)?.parentRegionId == regionId))
			.Sum(s => TableBought(s, recordId, today));
	}

	/// <summary>How well the trade knows the label, 0-1, from the hits and work already credited to it. 0 for a label nobody has heard of.</summary>
	internal float LabelName01() => 1f - Mathf.Exp(-CaptureRenown().Values.Sum(credit => credit.Points) / LineNamePoints);

	/// <summary>This house's own ear for this record: fixed for good, so a second visit on the same facts hears the same.</summary>
	private static float HouseEar(string houseId, string recordId) =>
		(MixedUnit($"{BandLife.WorldSeed}|{houseId}|{recordId}|LineEar") * 2f - 1f) * LineEar;

	internal static bool HouseTakes(string houseId, LineCase pitch) => pitch.RecordId != null && pitch.Total + HouseEar(houseId, pitch.RecordId) >= LineBar;

	private bool HouseWillListen(string houseId, LineCase pitch) => pitch.RecordId != null &&
		(linePasses.LastOrDefault(p => p.HouseId == houseId && p.RecordId == pitch.RecordId) is not { } pass || pitch.Total >= pass.Case + LineReopenGain);

	private IEnumerable<IndependentDistributor> OpenHouses(string regionId) =>
		(CompetitorManager.Instance?.GetIndependentDistributorsInRegion(regionId) ?? Array.Empty<IndependentDistributor>())
			.Where(house => house.HasCapacity && !house.CarriesLabel(Label.labelId));

	/// <summary>Houses in the market that would still hear this single today.</summary>
	public int HousesListening(string regionId, string recordId) {
		if (Label == null || recordId == null) return 0;
		var pitch = LineCaseFor(regionId, recordId);
		return OpenHouses(regionId).Count(house => HouseWillListen(house.distributorId, pitch));
	}

	/// <summary>The single to carry into this market: the player's pick, or the best case among those a house there would still hear.</summary>
	public string LinePitchPick(string regionId, string chosen = null) {
		var singles = LinePitchSingles();
		if (chosen != null) return singles.Any(s => s.RecordId == chosen) ? chosen : null;
		return singles.Select(s => LineCaseFor(regionId, s.RecordId))
			.OrderByDescending(c => HousesListening(regionId, c.RecordId) > 0).ThenByDescending(c => c.Total).ThenBy(c => c.RecordId, StringComparer.Ordinal)
			.Select(c => c.RecordId).FirstOrDefault();
	}

	/// <summary>Why a cold pitch there can't be made today, or null. Free to ask; a proven market never blocks.</summary>
	public string LinePitchBlock(string regionId, string chosen = null) {
		if (FlatLinePitch || Label == null || IsProvenInRegion(regionId)) return null;
		string id = LinePitchPick(regionId, chosen);
		if (id == null) return "Bring a record. No house takes a line it can't hear.";
		if (HousesListening(regionId, id) > 0) return null;
		return $"Every house here has passed on \"{TitleForRecord(id)}\". It needs sales, airplay or a chart number they haven't seen, or you need another single.";
	}

	/// <summary>What the houses will go on, from facts the founder can see. The house's opinion of the record isn't one of them.</summary>
	public string LinePitchFacts(string regionId, string recordId) {
		if (recordId == null) return "no record to play them yet";
		var pitch = LineCaseFor(regionId, recordId);
		var facts = new List<string> { $"\"{pitch.Title}\"", $"your name: {ReadRenown().Title}" };
		facts.Add(pitch.Local >= LineLocalWeight * 0.6f ? "it's moving here" : pitch.Local > 0.01f ? "a little action here" : "no action here yet");
		if (ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId)?.peakPosition is int peak and > 0) facts.Add($"charted at #{peak}");
		if (pitch.Trades > 0f) facts.Add("a pick in the trades");
		if (TownProofFor(recordId, regionId).Place is { } placed) facts.Add($"No. {placed.Rank} on the {TownName(placed.CityId)} survey");
		if (pitch.Distance > 0.02f) facts.Add(pitch.Distance >= LineHold(regionId) * 0.7f ? "they'll want to see it sell nearer home first" : "word of it is getting here");
		return string.Join(" · ", facts);
	}

	/// <summary>The house a cold pitch walks into: the first there that hasn't already passed on this case.</summary>
	private (IndependentDistributor House, LineCase Pitch, bool Takes)? ColdVisit(string regionId, string chosen, float argument) {
		string id = LinePitchPick(regionId, chosen);
		if (id == null) return null;
		var pitch = LineCaseFor(regionId, id, argument);
		var house = OpenHouses(regionId).FirstOrDefault(h => HouseWillListen(h.distributorId, pitch));
		return house == null ? null : (house, pitch, HouseTakes(house.distributorId, pitch));
	}

	private void RecordLinePass(IndependentDistributor house, LineCase pitch) {
		linePasses.RemoveAll(p => p.HouseId == house.distributorId && p.RecordId == pitch.RecordId);
		linePasses.Add(new LinePass { HouseId = house.distributorId, RecordId = pitch.RecordId, Day = SceneDay, Case = pitch.Total });
	}

	private static string LinePassWords(LineCase pitch) =>
		pitch.Distance >= 0.08f && pitch.Total + pitch.Distance >= LineBar ? "\"I like it. Come back when it's selling where you live.\""
		: pitch.Track < LineTrackWeight * 0.38f ? "\"It doesn't stay with me.\""
		: pitch.Fit < LineFitWeight * 0.35f ? "\"That's not a sound my shops ask for.\""
		: pitch.Local < LineLocalWeight * 0.3f ? "\"It's not a bad record. Nobody here has asked me for it.\""
		: "\"It's close. I don't know your label well enough to stock it.\"";

	/// <summary>Checks only: a past record's trade standing, without playing it out.</summary>
	internal void CreditRenownForChecks(string recordId, string title, int points) => renownCredits[recordId] = new ReleaseRenownCredit(title, points);
}

public partial class PlayerDesk {
	/// <summary>Whether a market can really hear and buy a single: a wholesale line there, or a live copy with one of its stations.
	/// Under --player-record-reception this is what brings a market into play, as a rival's servicing does at release.</summary>
	public bool HasWorkedMarket(string recordId, string regionId) => Label != null && (Label.AllCoveredRegions().Contains(regionId) ||
		servicing.Any(s => s.RecordId == recordId && IsServiced(recordId, s.StationId) &&
			ChartManager.Instance?.GetRadioStation(s.StationId)?.regionId == regionId));

	// Chart week each market's line began, so a house that takes on a record already out is news to its DJs that week.
	// A line from an older save has no row and counts as always there.
	private readonly Dictionary<string, int> lineWeeks = new(StringComparer.Ordinal);

	/// <summary>Weeks since a station last had a copy of this single put in its hands, or null if nobody has given it one. A copy
	/// comes from the player or the label's people, or from the wholesale house carrying the line there: the house's own man
	/// works the local DJs. Never older than the release.</summary>
	public int? CopyAge(RecordRuntimeData record, string stationId, string regionId) {
		if (record?.baseRecord == null || Label == null) return null;
		string recordId = record.baseRecord.recordId;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		int? arrived = IsServiced(recordId, stationId) ? FindServicingRow(recordId, stationId).Week : null;
		if (Label.HasDistributionInRegionForRecord(regionId, recordId))
			arrived = Math.Max(arrived ?? 0, lineWeeks.GetValueOrDefault(regionId));
		return arrived is int at ? Math.Clamp(week - at, 0, Math.Max(0, record.weeksSinceRelease)) : null;
	}
}
