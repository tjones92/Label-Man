using System;
using System.Collections.Generic;

/// <summary>
/// --cell-tv: television appearances write per-cell knowledge (SimTools/StationTrackRecordDesign.md, answer 5's network
/// TV row). Each airing's fresh reach in a region is split over that region's cells by viewer group (the audience's
/// <see cref="ExposureEstimate.AverageByGroup"/> over the group's persons), and a share <see cref="TvLearn"/> of viewers
/// who don't know the name learn it, with the network-TV tier weights (TV breaks out of the heavy-listener bubble).
/// Viewers also count one hearing for currency and enter buzz for --cell-peer-talk.
///
/// Provisional: TvLearn; viewer groups by age (child under 13, teen 13-17, young adult 18-34, adult 35 and over, read
/// off BroadcastExposure.GroupShare); Black cells x .85 for lower TV ownership in 1960 (non-white households 72.6% against
/// about 88%). Under-12s see TV but learn nothing here, as for radio.
/// </summary>
internal static partial class CellExposure {
	internal const string TvSwitch = "--cell-tv";
	internal static bool Tv { get; private set; }
	internal const double TvLearn = .6, TvBlackAccess = .85;
	internal static readonly double[] TvTierWeight = { 1.05, 1.0, .97 };
	private static double tvLearnedPersons, tvSeenPersons;
	private static long tvAirings;

	/// <summary>Share of a cell's birth years in each viewer group in a year.</summary>
	private static double[] ViewerGroupShares(in DemographicCells.Cell cell, int year) {
		var g = new double[4];
		int years = FanCohorts.BirthLast[cell.Cohort] - FanCohorts.BirthFirst[cell.Cohort] + 1;
		for (int b = FanCohorts.BirthFirst[cell.Cohort]; b <= FanCohorts.BirthLast[cell.Cohort]; b++) {
			double age = year - b;
			g[age < 13 ? 0 : age < 18 ? 1 : age < 35 ? 2 : 3] += 1d / years;
		}
		return g;
	}

	/// <summary>One airing's fresh audience into the act's cells. <paramref name="fresh"/> is the airing's newly reached
	/// people (the tally's fresh), split over regions as its ReachByRegion.</summary>
	internal static void TvAiring(SimulatedArtist artist, ExposureEstimate exposure, double fresh, int year) {
		if (!Enabled || !Tv || artist?.artistId == null || exposure?.ReachByRegion == null || exposure.UniqueReach <= 0 || fresh <= 0) return;
		double groupTotal = 0;
		foreach (double x in exposure.AverageByGroup) groupTotal += x;
		if (groupTotal <= 0) return;
		double freshShare = Math.Clamp(fresh / exposure.UniqueReach, 0, 1);
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		tvAirings++;
		double[] face = null;
		if (DemographicResponse) {
			face = new double[FanCohorts.Count];
			for (int c = 0; c < face.Length; c++) face[c] = Appeal(artist, year, AudienceLedger.MidAge(c, year));
		}
		foreach (var (regionId, reach) in exposure.ReachByRegion) {
			var cs = DemographicCells.For(regionId);
			if (cs == null || reach <= 0) continue;
			var shares = new double[DemographicCells.PerRegion][];
			var groupPersons = new double[4];
			for (int d = 0; d < DemographicCells.PerRegion; d++) {
				shares[d] = ViewerGroupShares(cs[d], year);
				for (int g = 0; g < 4; g++) groupPersons[g] += cs[d].Persons * shares[d][g];
			}
			var state = KnowsIn(artist, regionId, week, year, create: true);
			double viewers = reach * freshShare;
			double entry = BuzzEntry * LikeWeight(state, count: false);
			for (int d = 0; d < DemographicCells.PerRegion; d++) {
				if (cs[d].Persons <= 0) continue;
				double seen = 0;
				for (int g = 1; g < 4; g++) // children see it but learn nothing here
					if (groupPersons[g] > 0) seen += shares[d][g] * viewers * (exposure.AverageByGroup[g] / groupTotal) / groupPersons[g];
				seen = Math.Min(1, seen * (cs[d].Race == 0 ? TvBlackAccess : 1));
				if (seen <= 0) continue;
				tvSeenPersons += seen * cs[d].Persons;
				if (state.h != null) state.h[d] += (float)seen;
				double buzzIn = 0, newKnows = 0;
				double learn = TvLearn * (1 + (face != null && cs[d].Sex == 0 ? face[cs[d].Cohort] : 0));
				for (int t = 0; t < DemographicCells.Tiers; t++) {
					int i = d * DemographicCells.Tiers + t;
					double gain = (1 - state.k[i]) * Math.Min(1, seen * learn * TvTierWeight[t]);
					state.k[i] = (float)(state.k[i] + gain);
					newKnows += DemographicCells.TierShare[t] * gain;
					buzzIn += DemographicCells.TierShare[t] * TalkTierWeight[t] * gain;
				}
				tvLearnedPersons += newKnows * cs[d].Persons;
				if (state.b != null) {
					state.b[d] = (float)Math.Min(1, state.b[d] + GroupEntry(state, d, entry) * buzzIn);
					buzzing.Add((artist.artistId, regionId));
				}
			}
		}
	}
}
