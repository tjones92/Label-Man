using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The audience ledger (GenreRollAndFameHandoff.md, "F1 design"), observe only: one account of who holds an act, per
/// cell (region x audience segment x birth cohort), read from today's three stores. <see cref="Read"/> never writes
/// to the act, its fanbase or its following, and draws no RNG.
///
/// Rungs are counts of people, nested: die-hard &lt;= fan &lt;= likes &lt;= knows &lt;= reach.
///   fan    ArtistFanbase heads (returning buyers), already in cells.
///   likes  media followers (the casual stock), mapped to cells: a young follower joined at about 16, so join year - 16
///          is the birth year; adults are spread over cohorts aged 22 and over. Segments follow the act's genre route
///          weighted by the cell's reach. Then likes = max(followers, fans) per cell.
///   knows  publicRecognition, which has no geography or age: recognition x reach x shape, where shape per region is
///          half the act's likes distribution and half population (mean 1 over reach). Then max(likes, that), capped at
///          reach. Provisional (author, 2026-12-03); F5 writes this rung from encounters.
///   reach  the people who buy or listen in the cell: the region's record-buying population x the segment's share x
///          the cohort's share of that segment (FanCohorts.Mix).
/// </summary>
public static class AudienceLedger {
	public const int Knows = 0, Likes = 1, Fan = 2, DieHard = 3, Rungs = 4;
	public static readonly string[] RungNames = { "knows", "likes", "fans", "diehard" };
	public const double FollowerJoinAge = 16, AdultFollowerAge = 22;

	/// <summary>One act's ledger at one moment. Indexed [region][segment][cohort][rung]; regions and segments in ordinal order.</summary>
	public sealed class View {
		public string[] Regions;
		public string[] Segments;
		public double[,,,] Rung;     // [region, segment, cohort, rung]
		public double[,,] Reach;     // [region, segment, cohort]
		public double[] RecognitionShape;
		/// <summary>Cells where the followers mapped below the fans (likes raised to fans).</summary>
		public int LikesRaised;
		/// <summary>Cells where recognition x reach x shape fell below likes (knows raised to likes).</summary>
		public int KnowsRaised;
		/// <summary>Cells where a rung exceeded reach before the cap.</summary>
		public int OverReach;
		public double Followers, FanHeads, Recognition, Standing;

		public double Total(int rung) {
			double t = 0;
			for (int r = 0; r < Regions.Length; r++) for (int s = 0; s < Segments.Length; s++) for (int c = 0; c < FanCohorts.Count; c++) t += Rung[r, s, c, rung];
			return t;
		}
	}

	private static string[] segmentKeys;
	private static string[] SegmentKeys => segmentKeys ??= Enum.GetNames(typeof(AudienceSegment)).OrderBy(s => s, StringComparer.Ordinal).ToArray();

	/// <summary>Reach per cell for every region, [region, segment, cohort].</summary>
	public static double[,,] ReachCells(IReadOnlyList<MarketRegion> regions, int year) {
		var segs = SegmentKeys;
		var reach = new double[regions.Count, segs.Length, FanCohorts.Count];
		for (int r = 0; r < regions.Count; r++) {
			var cap = ArtistFanbase.Capacity(regions[r], year, store: false);
			for (int s = 0; s < segs.Length; s++) {
				double people = cap.GetValueOrDefault(segs[s]) / ArtistFanbase.CohortCapacityShare;
				if (people <= 0) continue;
				var mix = FanCohorts.Mix(regions[r].regionId, segs[s], year);
				for (int c = 0; c < FanCohorts.Count; c++) reach[r, s, c] = people * mix[c];
			}
		}
		return reach;
	}

	/// <summary>The cohort a birth year falls in (FanCohorts order, youngest first); the oldest band takes everyone earlier.</summary>
	public static int CohortOf(int birthYear) {
		for (int c = 0; c < FanCohorts.Count; c++) if (birthYear >= FanCohorts.BirthFirst[c]) return c;
		return FanCohorts.Count - 1;
	}

	/// <summary>A cohort's mid-band age in a year.</summary>
	public static double MidAge(int cohort, int year) => year - (FanCohorts.BirthFirst[cohort] + FanCohorts.BirthLast[cohort]) / 2d;

	/// <summary>The act's ledger. regions must be the market's regions in a fixed order (callers sort by id); reach may be
	/// passed in when reading many acts in one week.</summary>
	public static View Read(SimulatedArtist artist, IReadOnlyList<MarketRegion> regions, int year, double[,,] reach = null,
		MediaFollowingState following = null, bool captureRecognition = false) {
		var segs = SegmentKeys;
		reach ??= ReachCells(regions, year);
		following ??= MediaAtmosphereService.FollowingFor(artist?.artistId);
		int nr = regions.Count, ns = segs.Length, nc = FanCohorts.Count;
		var v = new View { Regions = regions.Select(r => r.regionId).ToArray(), Segments = segs, Rung = new double[nr, ns, nc, Rungs], Reach = reach,
			Recognition = artist?.publicRecognition ?? 0, Standing = artist?.culturalStanding ?? 0 };
		if (captureRecognition) v.RecognitionShape = new double[nr];
		var fans = artist?.fanbase;

		for (int r = 0; r < nr; r++) {
			string region = v.Regions[r];
			// Fans: the cohort split as stored, rescaled to the head; a head without a split splits by the capacity mix.
			if (fans?.regions != null && fans.regions.TryGetValue(region, out var heads))
				for (int s = 0; s < ns; s++) {
					double h = heads.GetValueOrDefault(segs[s]);
					if (h <= 0) continue;
					v.FanHeads += h;
					double[] split = null;
					if (fans.cells != null && fans.cells.TryGetValue(region, out var bySeg) && bySeg.TryGetValue(segs[s], out var stored)
						&& stored?.Length == nc && stored.Sum() > 0) split = stored;
					double sum = split?.Sum() ?? 1;
					var mix = split ?? FanCohorts.Mix(region, segs[s], year);
					for (int c = 0; c < nc; c++) v.Rung[r, s, c, Fan] = h * mix[c] / sum;
				}

			// Followers -> likes.
			if (following?.Regions != null && following.Regions.TryGetValue(region, out var fr)) {
				var route = artist != null ? ArtistFanbase.RouteFor(artist.primaryGenre, regions[r], year) : null;
				foreach (var pair in fr.Young.OrderBy(p => p.Key)) {
					if (pair.Value <= 0) continue;
					v.Followers += pair.Value;
					Spread(v, r, route, pair.Value, c => c == CohortOf(pair.Key - (int)FollowerJoinAge));
				}
				if (fr.Adult > 0) {
					v.Followers += fr.Adult;
					Spread(v, r, route, fr.Adult, c => MidAge(c, year) >= AdultFollowerAge);
				}
			}
		}

		// likes >= fans
		for (int r = 0; r < nr; r++) for (int s = 0; s < ns; s++) for (int c = 0; c < nc; c++)
			if (v.Rung[r, s, c, Likes] < v.Rung[r, s, c, Fan]) {
				if (v.Rung[r, s, c, Fan] - v.Rung[r, s, c, Likes] > 1e-9) v.LikesRaised++;
				v.Rung[r, s, c, Likes] = v.Rung[r, s, c, Fan];
			}

		// Knows: recognition over the cells, shaped half by where the act is liked and half by population.
		double reachAll = 0, likesAll = v.Total(Likes);
		var regionReach = new double[nr];
		var regionLikes = new double[nr];
		for (int r = 0; r < nr; r++) for (int s = 0; s < ns; s++) for (int c = 0; c < nc; c++) {
			regionReach[r] += reach[r, s, c]; regionLikes[r] += v.Rung[r, s, c, Likes];
		}
		foreach (double x in regionReach) reachAll += x;
		for (int r = 0; r < nr; r++) {
			double shape = 1;
			if (likesAll > 0 && regionReach[r] > 0) shape = .5 * (regionLikes[r] / likesAll) / (regionReach[r] / reachAll) + .5;
			if (captureRecognition) v.RecognitionShape[r] = shape;
			// --heard-knows: people who heard the act's records learned the name; 0 when off.
			double heardKnows = NameRecognitionFloor.HeardKnowsShare(artist, v.Regions[r]);
			// --cell-exposure: knowledge per cell from what each demographic cell heard; the milestone deposits are
			// retired for this rung, leaving only the opening stock. Off: null, and recognition reads as before.
			var cellKnows = CellExposure.Enabled ? CellExposure.LedgerShares(artist, regions[r], year) : null;
			double stock = CellExposure.Enabled ? CellExposure.OpeningRecognition(artist) : v.Recognition;
			for (int s = 0; s < ns; s++) for (int c = 0; c < nc; c++) {
				double know = Math.Max(stock * reach[r, s, c] * shape, heardKnows * reach[r, s, c]);
				if (cellKnows != null) know = Math.Max(know, cellKnows[s, c] * reach[r, s, c]);
				double likes = v.Rung[r, s, c, Likes];
				if (know < likes) { if (likes - know > 1e-9) v.KnowsRaised++; know = likes; }
				if (know > reach[r, s, c]) {
					if (know - reach[r, s, c] > 1e-9 * Math.Max(1, reach[r, s, c])) v.OverReach++;
					know = reach[r, s, c];
					// Nested: nothing below knows may exceed it.
					for (int k = Likes; k < Rungs; k++) v.Rung[r, s, c, k] = Math.Min(v.Rung[r, s, c, k], know);
				}
				v.Rung[r, s, c, Knows] = know;
				if (FanAttachment.Enabled) v.Rung[r, s, c, DieHard] = v.Rung[r, s, c, Fan] * FanAttachment.DieHardShare;
			}
		}
		return v;
	}

	/// <summary>Spreads followers over one region's cells: segments by the act's genre route x reach, cohorts where
	/// <paramref name="cohort"/> holds. With no routed reach the followers go by reach alone, then by cohort persons.</summary>
	private static void Spread(View v, int r, IReadOnlyDictionary<string, double> route, double n, Func<int, bool> cohort) {
		int ns = v.Segments.Length, nc = FanCohorts.Count;
		var w = new double[ns, nc];
		double total = 0;
		for (int pass = 0; pass < 2 && total <= 0; pass++)
			for (int s = 0; s < ns; s++) {
				double rw = pass == 0 ? (route?.GetValueOrDefault(v.Segments[s]) ?? 0) : 1;
				if (rw <= 0) continue;
				for (int c = 0; c < nc; c++) if (cohort(c)) total += w[s, c] = rw * v.Reach[r, s, c];
			}
		if (total <= 0) return; // nobody of that age buys in the region: the followers are not placed (counted in Followers)
		for (int s = 0; s < ns; s++) for (int c = 0; c < nc; c++) if (w[s, c] > 0) v.Rung[r, s, c, Likes] += n * w[s, c] / total;
	}

	/// <summary>Rung totals over the cells a genre reaches (route weight above zero) in every region; with
	/// <paramref name="also"/>, the cells either genre reaches.</summary>
	public static double[] InReach(View v, IReadOnlyList<MarketRegion> regions, Genre genre, int year, out double reachInReach, Genre? also = null) {
		var t = new double[Rungs];
		reachInReach = 0;
		for (int r = 0; r < v.Regions.Length; r++) {
			var route = ArtistFanbase.RouteFor(genre, regions[r], year);
			var other = also is Genre g ? ArtistFanbase.RouteFor(g, regions[r], year) : null;
			for (int s = 0; s < v.Segments.Length; s++) {
				if (route.GetValueOrDefault(v.Segments[s]) <= 0 && (other?.GetValueOrDefault(v.Segments[s]) ?? 0) <= 0) continue;
				for (int c = 0; c < FanCohorts.Count; c++) {
					reachInReach += v.Reach[r, s, c];
					for (int k = 0; k < Rungs; k++) t[k] += v.Rung[r, s, c, k];
				}
			}
		}
		return t;
	}
}
