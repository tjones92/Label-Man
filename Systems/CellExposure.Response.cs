using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

internal static partial class CellExposure {
	internal const string ResponseSwitch = "--cell-demographic-response";
	internal const string ReplaySwitch = "--cell-response-replay";
	internal static bool Replay { get; private set; }
	internal static bool Relationships, GroupDraws, Enthusiasm;
	internal static bool RequestCutoff;
	internal static double GroupVariance;
	internal static bool GenreVariance, ActAffinity;
	internal static bool StrongAffinity;
	private static int affinityLaunches, affinityGroups;
	private static double absoluteAffinity;

	// Provisional contrast. Keep all other styles at the common setting.
	internal static double VarianceFor(Record record, double baseline, double residual) {
		bool youth = (record.genreTagIds?.Contains("girl-group") ?? false) ||
			record.primaryGenre is Genre.TeenPop or Genre.GirlGroup or Genre.BritishInvasion or Genre.BritishBeat or Genre.Bubblegum;
		double offset = youth ? .10 : record.primaryGenre is Genre.EasyListening or Genre.TraditionalPop ? -.10 : 0;
		return Math.Clamp(baseline + offset, 0, residual);
	}

	internal static float AffinityRetention(int weeks) {
		if (weeks <= 0) return 1f;
		return weeks < affinityRetainTable.Length ? affinityRetainTable[weeks] : (float)Math.Pow(.5, weeks / 52d);
	}

	// DaypartSharesAll returns one immutable table per region and month. Records of the same
	// youth share use the same daypart mix, regardless of their spins or actual listener counts.
	private static readonly Dictionary<(double[][] Days, double Youth, bool Music), double[]> affinityShares = new();
	private static (int Year, int Month) affinityMonth;

	private static double[] AffinityShares(double[][] days, double youth) {
		var key = (days, youth, MusicHours);
		if (affinityShares.TryGetValue(key, out var shares)) return shares;
		shares = new double[days.Length * FormatCount];
		for (int d = 0; d < days.Length; d++) {
			for (int f = 0; f < FormatCount; f++) {
				var format = DemographicCells.Formats[f];
				double share = 0;
				for (int t = 0; t < DemographicCells.Dayparts; t++)
					share += days[d][t] * DemographicCells.BlockFactor(format, t, youth)
						* (MusicHours ? DemographicCells.MusicShare(format, t) : 1);
				shares[d * FormatCount + f] = share;
			}
		}
		return affinityShares[key] = shares;
	}

	// Local music radio is the evidence source. Learn from the record's own response,
	// excluding the act's prior affinity, chart position, purchases and other regions.
	private static void LearnAffinity(CellKnows state, List<Note> tracks, DemographicCells.Cell[] cells,
			double[,] listen, string region, int year, double[] hoursTable, double[][] allDayparts,
			double[] noteRotations, double[] noteYouth) {
		int nc = tracks.Count;
		if (nc == 0) return;
		if (!groupPersonsCache.TryGetValue(region, out var personsArr)) {
			personsArr = new double[Groups];
			for (int d = 0; d < cells.Length; d++) personsArr[Group(cells[d])] += cells[d].Persons;
			groupPersonsCache[region] = personsArr;
		}
		Span<double> plays = stackalloc double[Groups];
		Span<double> response = stackalloc double[Groups];
		plays.Clear(); response.Clear();
		int formats = FormatCount;
		for (int ni = 0; ni < nc; ni++) {
			var track = tracks[ni];
			var resp = track.Response;
			if (resp == null) continue;
			var shares = allDayparts == null ? null : AffinityShares(allDayparts, noteYouth[ni]);
			double sumResp = 0;
			for (int i = 0; i < resp.Length; i++) sumResp += resp[i];
			double center = (float)(sumResp / resp.Length);
			int baseOff = ni * formats;
			for (int d = 0; d < cells.Length; d++) {
				if (cells[d].Persons <= 0) continue;
				double hours = hoursTable[d >> 1];
				if (hours <= 0) continue;
				int g = Group(cells[d]);
				double rate = 0;
				for (int f = 0; f < formats; f++) {
					double rot = noteRotations[baseOff + f];
					double lf = listen[d, f];
					if (rot <= 0 || lf <= 0) continue;
					double share = shares == null ? 1 : shares[d * formats + f];
					rate += rot * lf * share;
				}
				double heard = 7 * hours * PlaysPerHour * rate * cells[d].Persons / personsArr[g];
				plays[g] += heard;
				response[g] += heard * Math.Clamp(resp[g] - center, -1, 1);
			}
		}
		for (int g = 0; g < Groups; g++) {
			if (plays[g] <= 0) continue;
			state.affinity ??= new float[Groups];
			state.affinity[g] = UpdateAffinity(state.affinity[g], response[g] / plays[g], plays[g]);
		}
	}

	internal static float UpdateAffinity(double prior, double preference, double plays) =>
		(float)(prior + (Math.Clamp(preference, -1, 1) - prior) * (1 - Math.Pow(.5, plays / 8)));

	internal static float[] LaunchAffinity(SimulatedArtist artist, string region, int week, double continuity, bool strong = false) {
		affinityLaunches++;
		affinityGroups += Groups;
		if (artist.cellKnows?.GetValueOrDefault(region) is not { affinity: { } learned } state) return null;
		var shifts = new float[Groups];
		double strength = (strong ? .70 : .35) * continuity * AffinityRetention(week - state.week);
		for (int i = 0; i < Groups; i++) {
			shifts[i] = (float)(strength * learned[i]);
			absoluteAffinity += Math.Abs(shifts[i]);
		}
		return shifts;
	}
	internal static bool DemographicResponse { get; private set; }
	internal const int Groups = FanCohorts.Count * DemographicCells.Sexes;
	private static int Group(in DemographicCells.Cell cell) => cell.Cohort * DemographicCells.Sexes + cell.Sex;

	// Keep the two isolated treatments at launch, even if the lineup changes before airplay.
	internal sealed class ReleaseReplay {
		internal readonly float[] Genre, Performer;
		internal readonly float[] Control = new float[Groups];
		internal readonly float[] Deterministic;
		private readonly HashSet<string> seen = new();
		private readonly string[] results = new string[4];
		internal ReleaseReplay(SimulatedArtist artist, Record record, int year) {
			Deterministic = DrawShifts(artist, record, year);
			Genre = DrawShifts(artist, record, year, performer: false);
			Performer = DrawShifts(artist, record, year, genre: false);
			if (GroupDraws) {
				SingleCommercialFit.AddGroupTaste(record, Control);
				SingleCommercialFit.AddGroupTaste(record, Genre);
				SingleCommercialFit.AddGroupTaste(record, Performer);
			}
		}
		internal bool Begin(string region) => seen.Add(region);
		internal void Add(int arm, double conversion, double listener, double connected) =>
			results[arm] = FormattableString.Invariant($"{conversion:R},{listener:R},{connected:R}");
		internal void Write(Record record, string region, double z, double threshold) =>
			GD.Print(FormattableString.Invariant(
				$"CELL_REPLAY {record.recordId},{region},{record.primaryGenre},{z:R},{threshold:R},{string.Join(",", results)}"));
	}

	// Provisional shifts in standard deviations. Tags take precedence over the primary genre.
	internal static double Taste(Record record) {
		var tags = record.genreTagIds ?? Array.Empty<string>();
		if (tags.Contains("girl-group")) return .25;
		if (tags.Contains("instrumental") || tags.Contains("hot-rod")) return -.2;
		return record.primaryGenre switch {
			Genre.TeenPop or Genre.GirlGroup or Genre.BritishBeat or Genre.BritishInvasion
				or Genre.Bubblegum or Genre.SunshinePop => .2,
			Genre.DooWop when tags.Contains("romantic") || tags.Contains("ballad") => .15,
			Genre.SurfRock or Genre.GarageRock or Genre.HardRock or Genre.BluesRock or Genre.BritishBlues => -.2,
			_ => 0
		};
	}

	internal static double Appeal(SimulatedArtist artist, int year, double age) {
		if (age < 12 || age >= 30 || artist?.members == null) return 0;
		double sum = 0, total = 0;
		foreach (var m in artist.members) {
			if (m == null || !m.isActive || m.birthYear <= 0) continue;
			double weight = m.isLeadVocalist ? 4 : m.isBandLeader ? 2 : 1;
			int performerAge = m.GetAge(year);
			double youth = Math.Clamp((32 - performerAge) / 9d, 0, 1);
			double proximity = Math.Clamp((12 - Math.Abs(performerAge - age - 3)) / 8, 0, 1);
			double presence = Math.Clamp((m.stagePresence - .4) / .6, 0, 1);
			sum += weight * youth * proximity * presence * (m.isMale ? .45 : .18);
			total += weight;
		}
		return total > 0 ? sum / total : 0;
	}

	internal static float[] DrawShifts(SimulatedArtist artist, Record record, int year, bool genre = true, bool performer = true) {
		var shifts = new float[Groups];
		double taste = genre ? Taste(record) : 0;
		for (int c = 0; c < FanCohorts.Count; c++) {
			double age = AudienceLedger.MidAge(c, year);
			double fade = age < 12 ? 0 : Math.Clamp((30 - age) / 11, 0, 1);
			shifts[2*c] = (float)(fade * (taste + (performer ? Appeal(artist, year, age) : 0)));
			shifts[2*c+1] = (float)(-fade * taste);
		}
		return shifts;
	}

	// Ledger heads are observed by segment and cohort. Infer sex within each from exposure.
	// Retain the measured knowledge and spread any extra recognition over the remaining people.
	internal static double[][] RelationshipsAtLaunch(SimulatedArtist artist, MarketRegion region, int year,
			AudienceLedger.View ledger, int r, double[] fallback) {
		var cells = DemographicCells.For(region.regionId);
		var people = DemographicCells.Raked(region, year);
		var heard = CellShares(artist, region.regionId, ChartManager.Instance?.GetCurrentChartWeek() ?? 0, year);
		var result = new[] { new double[Groups], new double[Groups], new double[Groups], new double[Groups] };
		for (int s = 0; s < ledger.Segments.Length; s++) {
			var split = ArtistFanbase.FemaleShares(artist.fanbase, region.regionId, ledger.Segments[s]);
			bool initialize = split == null;
			var mass = new double[Groups];
			var known = new double[Groups];
			for (int d = 0; d < cells.Length; d++) {
				int i = Group(cells[d]);
				mass[i] += people[d, s];
				known[i] += people[d, s] * (heard?[d] ?? 0);
			}
			for (int i = 0; i < Groups; i++) {
				int c = i / 2;
				double reach = ledger.Reach[r,s,c];
				if (reach <= 0) continue;
				double total = mass[i] + mass[i ^ 1];
				double groupReach = reach * (total > 0 ? mass[i] / total : fallback[i] + fallback[i ^ 1] > 0
					? fallback[i] / (fallback[i] + fallback[i ^ 1]) : .5);
				double k = ledger.Rung[r,s,c,AudienceLedger.Knows];
				double l = ledger.Rung[r,s,c,AudienceLedger.Likes];
				double f = ledger.Rung[r,s,c,AudienceLedger.Fan];
				double observed = known[i] + known[i ^ 1];
				double groupKnown = total <= 0 ? k * groupReach / reach
					: observed >= total || observed * reach >= k * total
						? (observed > 0 ? k * known[i] / observed : 0)
						: known[i] * reach / total + (k - observed * reach / total) * (mass[i] - known[i]) / (total - observed);
				if (f > 0) {
					split ??= ArtistFanbase.FemaleShares(artist.fanbase, region.regionId, ledger.Segments[s], true);
					if (initialize && i % 2 == 0) split[c] = Math.Clamp(groupKnown / k, 0, 1);
				}
				double sexShare = split?[c] ?? .5;
				double groupFans = f * (i % 2 == 0 ? sexShare : 1 - sexShare);
				// Respect both sex capacities even if the population mix changed since recruitment.
				double maxFans = Math.Min(f, groupReach);
				groupFans = Math.Clamp(groupFans, Math.Min(maxFans, Math.Max(0, f - (reach - groupReach))), maxFans);
				double lower = Math.Max(groupFans, k - (reach - groupReach));
				groupKnown = Math.Clamp(groupKnown, lower, Math.Max(lower, Math.Min(groupReach, k - f + groupFans)));
				double share = k > f ? (groupKnown - groupFans) / (k - f) : 0;
				result[0][i] += Math.Max(0, groupReach - groupKnown);
				result[1][i] += share * (k - l);
				result[2][i] += share * (l - f);
				result[3][i] += groupFans;
			}
		}
		for (int j = 0; j < result.Length; j++) {
			double sum = result[j].Sum();
			if (sum <= 0) result[j] = fallback;
			else for (int i = 0; i < Groups; i++) result[j][i] /= sum;
		}
		return result;
	}

	// Race and urban status affect reach, but all cells of one sex and cohort share a draw.
	internal static double[] BuyerMix(MarketRegion region, int year, AudienceLedger.View ledger, int r) {
		var cells = DemographicCells.For(region.regionId);
		if (cells == null) return null;
		var buyers = BuyerWeights(region, year, ledger, r);
		var mix = new double[Groups];
		double total = buyers.Sum();
		if (total <= 0) return null;
		for (int d = 0; d < buyers.Length; d++) mix[Group(cells[d])] += buyers[d] / total;
		return mix;
	}

	private sealed class ResponseStats {
		public double buyers, response, crossedUp, crossedDown;
	}
	private static readonly Dictionary<(Genre Genre, int Sex), ResponseStats> responseStats = new();

	internal static void NoteResponse(Record record, int group, double weight, float rate, bool connected, bool baseline) {
		if (DemographicCells.AgeGroup(group / 2, record.releaseDate.year) != 1) return;
		var key = (record.primaryGenre, group % 2);
		if (!responseStats.TryGetValue(key, out var stats)) responseStats[key] = stats = new();
		stats.buyers += weight;
		stats.response += rate * weight;
		if (connected && !baseline) stats.crossedUp += weight;
		if (!connected && baseline) stats.crossedDown += weight;
	}

	private static void ReportResponse() {
		foreach (var (key, s) in responseStats.OrderBy(x => x.Key.Genre).ThenBy(x => x.Key.Sex))
			GD.Print(FormattableString.Invariant(
				$"CELL_RESPONSE genre={key.Genre} teen={DemographicCells.SexKeys[key.Sex]} weight={s.buyers:0.###} meanStranger={s.response/s.buyers:0.#####} crossedUp={s.crossedUp/s.buyers:0.#####} crossedDown={s.crossedDown/s.buyers:0.#####}"));
	}
}
