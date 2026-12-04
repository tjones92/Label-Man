using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;

// The audience ledger, F1 (GenreRollAndFameHandoff.md, "F1 design"): telemetry only. Nothing here writes to an act, its
// fanbase, its following or its clocks, and nothing draws RNG; --skip-telemetry=audience-ledger-launch (and -cohorts,
// -regions) turns each table off.
//   <run>-audience-ledger-launch.csv    one row per AI single launch: the act's rungs nationally and in reach of the
//                                       record's genre, its hit clocks and recognition
//   <run>-audience-ledger-cohorts.csv   every 13 weeks, per act: rungs by birth cohort (artistId _reach: the reach)
//   <run>-audience-ledger-regions.csv   every 13 weeks, per act: rungs by region
// Each quarter prints AUDIENCE_LEDGER with how often the stores contradict the nesting. Read with SimTools/ledger_report.py.
public partial class ChartAuditRunner {
	private StreamWriter ledgerLaunchWriter, ledgerCohortWriter, ledgerRegionWriter;

	private void OpenAudienceLedgerOutputs(string directory) {
		string launch = Path.Combine(directory, $"{runName}-audience-ledger-launch.csv");
		if (!SkipTelemetry(launch)) {
			ledgerLaunchWriter = CreateWriter(launch);
			ledgerLaunchWriter.WriteLine("week,year,recordId,artistId,genre,genre2,quality,weeksSinceTop40,weeksSinceTop10,actRecordAtLaunch," +
				"recognition,standing,followers,fanHeads,knows,likes,fans,reach,knowsIn,likesIn,fansIn,reachIn,knowsIn2,likesIn2,fansIn2,reachIn2," +
				"topRegionFanShare,claimName,claimUnit,claimTopMember,likesRaised,knowsRaised,overReach");
		}
		string cohorts = Path.Combine(directory, $"{runName}-audience-ledger-cohorts.csv");
		if (!SkipTelemetry(cohorts)) {
			ledgerCohortWriter = CreateWriter(cohorts);
			ledgerCohortWriter.WriteLine("week,year,artistId,cohort,knows,likes,fans");
		}
		string regions = Path.Combine(directory, $"{runName}-audience-ledger-regions.csv");
		if (!SkipTelemetry(regions)) {
			ledgerRegionWriter = CreateWriter(regions);
			ledgerRegionWriter.WriteLine("week,year,artistId,region,knows,likes,fans");
		}
	}

	private static List<MarketRegion> LedgerRegions() =>
		(ChartManager.Instance?.GetAllRegions() ?? new List<MarketRegion>()).OrderBy(r => r.regionId, StringComparer.Ordinal).ToList();

	/// <summary>Weeks since the act's last Top 40 without seeding the clock (HitActCadence.WeeksSinceTop40 writes an unset
	/// clock): an unset clock reads the opening career's last pre-1960 Top 40 as mid-year, as the seed would. -1: never.</summary>
	private static int LedgerWeeksSinceTop40(SimulatedArtist a, int week) {
		int at = a.hitCadenceLastTop40Week;
		if (at == HitActCadence.Unset) {
			int lastYear = a.publicHistory?.Where(e => e.peakPosition > 0 && e.peakPosition <= 40).Select(e => e.year).DefaultIfEmpty(0).Max() ?? 0;
			if (lastYear <= 0) return -1;
			at = (lastYear - 1960) * 52 + 26;
		}
		return Math.Max(0, week - at);
	}

	private void CaptureLedgerLaunch(RecordRuntimeData runtime, string artistId, int year) {
		if (ledgerLaunchWriter == null) return;
		SimulatedArtist a = ArtistManager.Instance?.GetArtist(artistId);
		if (a == null || a.isPlayerOwned) return;
		Record record = runtime.baseRecord;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? currentAuditWeek;
		var regions = LedgerRegions();
		var v = AudienceLedger.Read(a, regions, year);
		var inReach = AudienceLedger.InReach(v, regions, record.primaryGenre, year, out double reachIn);
		// The cells either of the record's genres reaches (the second genre is the act's own, ApplyProjectGenre).
		var inReach2 = AudienceLedger.InReach(v, regions, record.primaryGenre, year, out double reachIn2, record.secondaryGenre);
		double fans = v.Total(AudienceLedger.Fan);
		double topRegion = 0;
		for (int r = 0; r < v.Regions.Length; r++) {
			double t = 0;
			for (int s = 0; s < v.Segments.Length; s++) for (int c = 0; c < FanCohorts.Count; c++) t += v.Rung[r, s, c, AudienceLedger.Fan];
			topRegion = Math.Max(topRegion, t);
		}
		var (name, unit, member) = LedgerClaimShares(a.fanbase);
		int since10 = a.hypeLastTop10Week <= HitActHype.NeverHit ? -1 : Math.Max(0, week - a.hypeLastTop10Week);
		ledgerLaunchWriter.WriteLine(string.Join(",", new[] {
			currentAuditWeek.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture), Csv(record.recordId), Csv(artistId),
			Csv(record.primaryGenre.ToString()), Csv(record.secondaryGenre.ToString()), F(runtime.GetQuality()),
			LedgerWeeksSinceTop40(a, week).ToString(CultureInfo.InvariantCulture), since10.ToString(CultureInfo.InvariantCulture),
			runtime.actChartRecordAtLaunch.HasValue ? F(runtime.actChartRecordAtLaunch.Value) : "",
			F(v.Recognition), F(v.Standing), F(v.Followers), F(v.FanHeads),
			F(v.Total(AudienceLedger.Knows)), F(v.Total(AudienceLedger.Likes)), F(fans), F(TotalReach(v)),
			F(inReach[AudienceLedger.Knows]), F(inReach[AudienceLedger.Likes]), F(inReach[AudienceLedger.Fan]), F(reachIn),
			F(inReach2[AudienceLedger.Knows]), F(inReach2[AudienceLedger.Likes]), F(inReach2[AudienceLedger.Fan]), F(reachIn2),
			F(fans > 0 ? topRegion / fans : 0), name < 0 ? "" : F(name), unit < 0 ? "" : F(unit), member < 0 ? "" : F(member),
			v.LikesRaised.ToString(CultureInfo.InvariantCulture), v.KnowsRaised.ToString(CultureInfo.InvariantCulture), v.OverReach.ToString(CultureInfo.InvariantCulture)
		}));
	}

	private static double TotalReach(AudienceLedger.View v) {
		double t = 0;
		for (int r = 0; r < v.Regions.Length; r++) for (int s = 0; s < v.Segments.Length; s++) for (int c = 0; c < FanCohorts.Count; c++) t += v.Reach[r, s, c];
		return t;
	}

	/// <summary>Fame claims' split of the fan heads: the name's, the unit's and the largest member's share; -1 without claims.
	/// Reads the claims as stored (FameClaims.Holders would add empty entries).</summary>
	private static (double Name, double Unit, double Member) LedgerClaimShares(ArtistFanbaseData fans) {
		if (fans?.claims == null || fans.claims.Count == 0) return (-1, -1, -1);
		var byHolder = new Dictionary<string, double>(StringComparer.Ordinal);
		double total = 0;
		foreach (var bySegment in fans.claims.Values) foreach (var holders in bySegment.Values) foreach (var h in holders) {
			double t = h.Value?.Sum() ?? 0;
			byHolder[h.Key] = byHolder.GetValueOrDefault(h.Key) + t; total += t;
		}
		if (total <= 0) return (-1, -1, -1);
		double member = byHolder.Where(p => p.Key.StartsWith("m:", StringComparison.Ordinal)).Select(p => p.Value).DefaultIfEmpty(0).Max();
		return (byHolder.GetValueOrDefault("name") / total, byHolder.GetValueOrDefault("unit") / total, member / total);
	}

	private void WriteLedgerQuarter(int week, int year) {
		if (ledgerCohortWriter == null && ledgerRegionWriter == null) return;
		var regions = LedgerRegions();
		var reach = AudienceLedger.ReachCells(regions, year);
		int acts = 0, likesRaised = 0, knowsRaised = 0, overReach = 0, cellsRead = 0;
		double knowsAll = 0, likesAll = 0, fansAll = 0;
		if (ledgerCohortWriter != null) {
			var nat = new double[FanCohorts.Count];
			for (int r = 0; r < regions.Count; r++) for (int s = 0; s < reach.GetLength(1); s++) for (int c = 0; c < FanCohorts.Count; c++) nat[c] += reach[r, s, c];
			for (int c = 0; c < FanCohorts.Count; c++)
				ledgerCohortWriter.WriteLine(string.Join(",", week, year, "_reach", Csv(FanCohorts.Labels[c]), F(nat[c]), F(nat[c]), F(nat[c])));
		}
		foreach (SimulatedArtist a in ArtistManager.Instance.GetAllArtists().OrderBy(x => x.artistId, StringComparer.Ordinal)) {
			if (a == null || a.isPlayerOwned) continue;
			var following = MediaAtmosphereService.FollowingFor(a.artistId);
			bool hasFans = a.fanbase != null && ArtistFanbase.Heads(a.fanbase) >= 1;
			bool hasFollowers = following?.Regions?.Values.Any(r => r.Adult + r.YoungTotal() >= 1) == true;
			if (!hasFans && !hasFollowers && a.publicRecognition < .005f) continue;
			var v = AudienceLedger.Read(a, regions, year, reach, following);
			acts++; likesRaised += v.LikesRaised; knowsRaised += v.KnowsRaised; overReach += v.OverReach;
			cellsRead += regions.Count * v.Segments.Length * FanCohorts.Count;
			var byCohort = new double[FanCohorts.Count, 3];
			var byRegion = new double[regions.Count, 3];
			for (int r = 0; r < regions.Count; r++) for (int s = 0; s < v.Segments.Length; s++) for (int c = 0; c < FanCohorts.Count; c++)
				for (int k = 0; k < 3; k++) { double x = v.Rung[r, s, c, k]; byCohort[c, k] += x; byRegion[r, k] += x; }
			for (int c = 0; c < FanCohorts.Count; c++) {
				knowsAll += byCohort[c, 0]; likesAll += byCohort[c, 1]; fansAll += byCohort[c, 2];
				if (byCohort[c, 0] <= 0) continue;
				ledgerCohortWriter?.WriteLine(string.Join(",", week, year, Csv(a.artistId), Csv(FanCohorts.Labels[c]),
					F(byCohort[c, 0]), F(byCohort[c, 1]), F(byCohort[c, 2])));
			}
			for (int r = 0; r < regions.Count; r++) {
				if (byRegion[r, 0] <= 0) continue;
				ledgerRegionWriter?.WriteLine(string.Join(",", week, year, Csv(a.artistId), Csv(regions[r].regionId),
					F(byRegion[r, 0]), F(byRegion[r, 1]), F(byRegion[r, 2])));
			}
		}
		GD.Print(FormattableString.Invariant(
			$"AUDIENCE_LEDGER week={week} acts={acts} knows={knowsAll:0} likes={likesAll:0} fans={fansAll:0} cells={cellsRead} likesRaised={likesRaised} knowsRaised={knowsRaised} overReach={overReach}"));
	}
}
