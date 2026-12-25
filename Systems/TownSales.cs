using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

/// <summary>One printed line of a town's list. Copies are fractional: rivals' are a split of their regional sales.</summary>
public sealed class TownRow {
	public string RecordId { get; set; }
	public float Copies { get; set; }
	public float Score { get; set; }
	public bool Local { get; set; }
}

public sealed class TownSurveyWeek {
	public int Week { get; set; }
	public Dictionary<string, List<TownRow>> Towns { get; set; } = new(StringComparer.Ordinal);
}

/// <summary>A place the player's single held, kept while it can still open a door.</summary>
public sealed class TownPlace {
	public string RecordId { get; set; }
	public string CityId { get; set; }
	public int Rank { get; set; }
	public int Week { get; set; }
}

/// <summary>The last week a rival's single was in the Top 10 and Top 20 of a town it calls home (--town-rivals).</summary>
public sealed class TownHomeHold {
	public string RecordId { get; set; }
	public int Top10Week { get; set; }
	public int Top20Week { get; set; }
}

public sealed class TownSalesSaveData {
	public List<TownSurveyWeek> Weeks { get; set; } = new();
	/// <summary>"recordId|cityId" to the player's single's best place in that town.</summary>
	public Dictionary<string, int> PlayerBest { get; set; } = new(StringComparer.Ordinal);
	/// <summary>"recordId|cityId" to copies sold from the trunk since the last survey.</summary>
	public Dictionary<string, int> PendingTrunk { get; set; } = new(StringComparer.Ordinal);
	public List<TownPlace> Recent { get; set; } = new();
	public bool InvoiceTold { get; set; }
	public List<TownHomeHold> HomeHolds { get; set; } = new();
}

/// <summary>
/// Town Top 40s (SimTools/TownHitsDesign.md phase 2). After each settled week every region's reported single sales are
/// divided over its places by population, the town's taste for the genre and whether the record has reached it; the
/// player's trunk copies go to the town where they were sold. A region's places add up to the region's own total: no copy
/// is made or moved. Nothing in the simulation reads these lists, there are no draws, and nothing is kept without a
/// player label. On in the default profile.
/// </summary>
/// <summary>What ranks a town's list, so a check can score other settings on the same week's sales. The defaults are the game's.</summary>
/// <param name="Airplay">A town station's top rotation adds this share to a record's score.</param>
/// <param name="Unreached">The weight of a place the record has not reached.</param>
/// <param name="FadeWeeks">After four weeks a record's score falls by exp(-weeks past / this); 0 is no fade.</param>
/// <param name="Unplayed">Multiplier on a record no station in town is spinning; 1 is none.</param>
internal readonly record struct TownLevers(float Airplay = TownSales.AirplayBonus, float Unreached = TownSales.UnreachedShare, float FadeWeeks = 0f, float Unplayed = 1f);

public static class TownSales {
	public const string Switch = "--town-charts";
	public const int ListSize = 40, BreakoutRank = 20, BreakoutSize = 10, KeptWeeks = 4;
	public const float MinimumCopies = 10f, UnreachedShare = .25f, AirplayBonus = .25f;

	private static bool? enabled;
	public static bool Enabled => enabled ??= SimulationArguments.Get().Contains(Switch);
	/// <summary>Checks only; null reads the command line again.</summary>
	internal static void SetForChecks(bool? on) => enabled = on;

	/// <summary>--town-home-pull=WEEKS: in its own region a new single's copies lean to the act's home town, by
	/// exp(-age / WEEKS): all of them in the release week, fading to the plain split. 3.5 in the default profile; 0 is off.</summary>
	public const string HomePullPrefix = "--town-home-pull=";
	private static float? homePull;
	public static float HomePullWeeks => homePull ??= SimulationArguments.Get().FirstOrDefault(a => a.StartsWith(HomePullPrefix, StringComparison.Ordinal)) is { } a
		? float.Parse(a[HomePullPrefix.Length..], System.Globalization.CultureInfo.InvariantCulture) : 0f;

	/// <summary>--town-fade=WEEKS: after four weeks a record's score on a town list falls by exp(-weeks past / WEEKS), as a
	/// station dropped old records. 3 in the default profile; 0 is off.</summary>
	public const string FadePrefix = "--town-fade=";
	private static float? fade;
	public static float FadeWeeks => fade ??= SimulationArguments.Get().FirstOrDefault(a => a.StartsWith(FadePrefix, StringComparison.Ordinal)) is { } a
		? float.Parse(a[FadePrefix.Length..], System.Globalization.CultureInfo.InvariantCulture) : 0f;

	private static TownSalesSaveData state = new();

	internal static TownSalesSaveData Capture() =>
		!Enabled || state.Weeks.Count == 0 && state.PendingTrunk.Count == 0 ? null : new TownSalesSaveData {
			Weeks = state.Weeks.ToList(),
			PlayerBest = new(state.PlayerBest, StringComparer.Ordinal),
			PendingTrunk = new(state.PendingTrunk, StringComparer.Ordinal),
			Recent = state.Recent.ToList(),
			InvoiceTold = state.InvoiceTold,
			HomeHolds = state.HomeHolds.ToList()
		};

	internal static void Restore(TownSalesSaveData saved) => state = saved == null ? new() : new() {
		Weeks = saved.Weeks?.ToList() ?? new(),
		PlayerBest = new(saved.PlayerBest ?? new(), StringComparer.Ordinal),
		PendingTrunk = new(saved.PendingTrunk ?? new(), StringComparer.Ordinal),
		Recent = saved.Recent?.ToList() ?? new(),
		InvoiceTold = saved.InvoiceTold,
		HomeHolds = saved.HomeHolds?.ToList() ?? new()
	};

	internal static void CountTrunk(string recordId, string cityId, int units) {
		if (!Enabled || recordId == null || cityId == null || units == 0) return;
		string key = recordId + "|" + cityId;
		state.PendingTrunk[key] = state.PendingTrunk.GetValueOrDefault(key) + units;
	}

	// ---- doors (phase 3): what the player's places are worth to people elsewhere ----

	public const int PlaceHoldsWeeks = 4;

	/// <summary>The record's places still worth showing: on a list now, or within the last four weeks.</summary>
	public static IEnumerable<TownPlace> RecentPlaces(string recordId) => !Enabled || Latest == null ? Enumerable.Empty<TownPlace>()
		: state.Recent.Where(p => p.RecordId == recordId && p.Week >= Latest.Week - PlaceHoldsWeeks);

	/// <summary>Towns where the record has ever made the Top 20. Only grows.</summary>
	internal static IEnumerable<string> TownsEverTop20(string recordId) => state.PlayerBest
		.Where(p => p.Value <= BreakoutRank && p.Key.StartsWith(recordId + "|", StringComparison.Ordinal)).Select(p => p.Key[(recordId.Length + 1)..]);

	internal static bool InvoiceTold { get => state.InvoiceTold; set => state.InvoiceTold = value; }

	/// <summary>Checks only: a place without playing it out.</summary>
	internal static void PlaceForChecks(string recordId, string cityId, int rank) {
		if (Latest == null) state.Weeks.Add(new TownSurveyWeek());
		state.Recent.Add(new TownPlace { RecordId = recordId, CityId = cityId, Rank = rank, Week = Latest.Week });
		string key = recordId + "|" + cityId;
		if (!state.PlayerBest.TryGetValue(key, out int best) || rank < best) state.PlayerBest[key] = rank;
	}
	internal static void ClearPlacesForChecks() { state.Recent.Clear(); state.PlayerBest.Clear(); }

	// ---- rivals (phase 4): what their home-town places are worth to them ----

	public const string RivalsSwitch = "--town-rivals";
	private static bool? rivals;
	public static bool RivalsRead => (rivals ??= SimulationArguments.Get().Contains(RivalsSwitch)) && Enabled;
	/// <summary>Checks only; null reads the command line again.</summary>
	internal static void SetRivalsForChecks(bool? on) => rivals = on;

	private static void NoteHomeHolds(TownSurveyWeek survey, HashSet<string> mine, int week) {
		var held = state.HomeHolds.ToDictionary(h => h.RecordId, StringComparer.Ordinal);
		foreach (var rows in survey.Towns.Values)
			for (int i = 0; i < rows.Count && i < BreakoutRank; i++) {
				TownRow row = rows[i];
				if (!row.Local || mine.Contains(row.RecordId)) continue;
				if (!held.TryGetValue(row.RecordId, out var hold))
					held[row.RecordId] = hold = new TownHomeHold { RecordId = row.RecordId, Top10Week = -100 };
				hold.Top20Week = week;
				if (i < 10) hold.Top10Week = week;
			}
		state.HomeHolds = held.Values.Where(h => h.Top20Week >= week - PlaceHoldsWeeks)
			.OrderBy(h => h.RecordId, StringComparer.Ordinal).ToList();
	}

	/// <summary>Whether the record has been in its home town's Top 10 now or in the last four weeks.</summary>
	internal static bool HomeTop10(string recordId) => RivalsRead && Latest != null
		&& state.HomeHolds.Any(h => h.RecordId == recordId && h.Top10Week >= Latest.Week - PlaceHoldsWeeks);

	/// <summary>Records in a home town's Top 20 now or in the last four weeks, in record order.</summary>
	internal static IEnumerable<string> HomeTop20Records() => !RivalsRead ? Enumerable.Empty<string>() : state.HomeHolds.Select(h => h.RecordId);

	// ---- the lists ----

	public static TownSurveyWeek Latest => state.Weeks.Count > 0 ? state.Weeks[^1] : null;
	public static TownSurveyWeek Previous => state.Weeks.Count > 1 ? state.Weeks[^2] : null;

	public static IReadOnlyList<TownRow> List(string cityId) =>
		cityId != null && Latest?.Towns.GetValueOrDefault(cityId) is { } rows ? rows : Array.Empty<TownRow>();

	/// <summary>The record's place on a town's latest list, 0 when it isn't on it.</summary>
	public static int Place(string recordId, string cityId) => PlaceIn(Latest, recordId, cityId);

	private static int PlaceIn(TownSurveyWeek week, string recordId, string cityId) =>
		cityId != null && week?.Towns.GetValueOrDefault(cityId) is { } rows ? rows.FindIndex(r => r.RecordId == recordId) + 1 : 0;

	public static int PreviousPlace(string recordId, string cityId) => PlaceIn(Previous, recordId, cityId);

	public static int Best(string recordId, string cityId) => state.PlayerBest.GetValueOrDefault(recordId + "|" + cityId);

	/// <summary>Singles that have never been on the Hot 100 and stand in a town's Top <see cref="BreakoutRank"/>, each with its
	/// best town: the ones new this week first, then the highest placed.</summary>
	public static List<(string RecordId, string CityId, int Rank)> Breakouts(Func<string, bool> neverCharted) => Breakouts(Latest, Previous, neverCharted);

	internal static List<(string RecordId, string CityId, int Rank)> Breakouts(TownSurveyWeek latest, TownSurveyWeek previous, Func<string, bool> neverCharted) {
		var now = Candidates(latest, neverCharted);
		var before = Candidates(previous, neverCharted);
		return now.Select(p => (RecordId: p.Key, p.Value.CityId, p.Value.Rank))
			.OrderBy(c => before.ContainsKey(c.RecordId)).ThenBy(c => c.Rank).ThenBy(c => c.RecordId, StringComparer.Ordinal)
			.Take(BreakoutSize).ToList();
	}

	private static Dictionary<string, (string CityId, int Rank)> Candidates(TownSurveyWeek week, Func<string, bool> neverCharted) {
		var best = new Dictionary<string, (string CityId, int Rank)>(StringComparer.Ordinal);
		if (week == null) return best;
		foreach (var town in week.Towns.OrderBy(t => t.Key, StringComparer.Ordinal))
			for (int i = 0; i < Math.Min(BreakoutRank, town.Value.Count); i++) {
				string id = town.Value[i].RecordId;
				if (neverCharted(id) && (!best.TryGetValue(id, out var held) || i + 1 < held.Rank)) best[id] = (town.Key, i + 1);
			}
		return best;
	}

	// ---- the weekly survey ----

	internal static void Settle(ChartManager charts, IReadOnlyList<RecordRuntimeData> records, int week, int year) {
		if (!Enabled || charts == null || !RivalsRead && PlayerDesk.Instance?.Label == null) return;
		if (Latest != null && week <= Latest.Week) state = new() { PendingTrunk = state.PendingTrunk, InvoiceTold = state.InvoiceTold };
		TownSurveyWeek survey = Build(charts, records, week, year, new TownLevers(AirplayBonus, UnreachedShare, FadeWeeks));
		var mine = records.Where(r => r?.baseRecord?.isPlayerOwned == true).Select(r => r.baseRecord.recordId).ToHashSet(StringComparer.Ordinal);
		foreach (var town in survey.Towns)
			for (int i = 0; i < town.Value.Count; i++) {
				if (!mine.Contains(town.Value[i].RecordId)) continue;
				string key = town.Value[i].RecordId + "|" + town.Key;
				if (!state.PlayerBest.TryGetValue(key, out int best) || i + 1 < best) state.PlayerBest[key] = i + 1;
				state.Recent.Add(new TownPlace { RecordId = town.Value[i].RecordId, CityId = town.Key, Rank = i + 1, Week = week });
			}
		state.Weeks.Add(survey);
		if (state.Weeks.Count > KeptWeeks) state.Weeks.RemoveAt(0);
		state.Recent.RemoveAll(p => p.Week < week - PlaceHoldsWeeks);
		if (RivalsRead) NoteHomeHolds(survey, mine, week);
		state.PendingTrunk.Clear();
	}

	private static IReadOnlyList<(string Id, string RegionId, string CityId, float Population)> cachedPlaces;
	private static Dictionary<string, ((string Id, string RegionId, string CityId, float Population) p, int i, MarketCity Town)[]> cachedByRegion;
	private static readonly Dictionary<string, string> cityIdByName = new(StringComparer.Ordinal);
	private static readonly Dictionary<(string CityId, string RecordId), float> airplayScratch = new();

	/// <summary>The lists for one settled week, with nothing kept.</summary>
	internal static TownSurveyWeek Build(ChartManager charts, IReadOnlyList<RecordRuntimeData> records, int week, int year, TownLevers levers) {

		var places = RegionalGenreTaste.Places();
		if (!ReferenceEquals(places, cachedPlaces)) {
			cachedPlaces = places;
			cachedByRegion = places.Select((p, i) => (p, i)).GroupBy(x => x.p.RegionId)
				.ToDictionary(g => g.Key, g => g.Select(x => (x.p, x.i, Town: x.p.Id.EndsWith(":rest", StringComparison.Ordinal)
					? null : DistanceModel.GetCityById(x.p.CityId))).ToArray(), StringComparer.Ordinal);
			cityIdByName.Clear();
		}
		var byRegion = cachedByRegion;
		// Each town's stations: the best rotation any of them gives a record.
		var airplay = airplayScratch;
		airplay.Clear();
		foreach (RadioStation station in charts.AllReporterStations) {
			if (station.rt == null || station.cityName == null) continue;
			if (!cityIdByName.TryGetValue(station.cityName, out string city)) {
				city = DistanceModel.GetCityByName(station.cityName)?.cityId;
				cityIdByName[station.cityName] = city;
			}
			if (city == null) continue;
			foreach (var spin in station.rt.playlist) {
				float weight = spin.Value switch { SpinTier.High => 1f, SpinTier.Mid => .6f, SpinTier.Light => .3f, _ => 0f };
				var key = (city, spin.Key);
				if (weight > airplay.GetValueOrDefault(key)) airplay[key] = weight;
			}
		}
		Dictionary<string, Dictionary<string, int>> trunk = null;
		if (state.PendingTrunk.Count > 0) {
			trunk = new(StringComparer.Ordinal);
			foreach (var p in state.PendingTrunk) {
				int sep = p.Key.IndexOf('|');
				string recId = p.Key[..sep];
				string cId = p.Key[(sep + 1)..];
				if (!trunk.TryGetValue(recId, out var byCity)) trunk[recId] = byCity = new(StringComparer.Ordinal);
				byCity[cId] = p.Value;
			}
		}

		var towns = new Dictionary<string, List<TownRow>>(StringComparer.Ordinal);
		var weights = new float[places.Count];
		var copies = new Dictionary<string, float>(StringComparer.Ordinal);
		foreach (RecordRuntimeData record in records) {
			Record single = record?.baseRecord;
			if (single == null || single.format == ReleaseFormat.Album) continue;
			copies.Clear();
			AILabel label = charts.GetLabelById(single.labelId);
			SimulatedArtist artist = null;
			string home = null;
			bool homeRead = false;
			float pull = 0f;
			if (HomePullWeeks > 0f && record.regionalData.Count > 0) {
				artist = ArtistManager.Instance?.GetArtist(single.artistId);
				home = CityReach.HomeCityId(label, artist);
				homeRead = true;
				pull = MathF.Exp(-record.weeksSinceRelease / HomePullWeeks);
			}
			Genre genre = GenreCatalog.MapLegacy(single.primaryGenre, year);
			bool hasTrunk = trunk != null && trunk.ContainsKey(single.recordId);
			foreach (var pair in record.regionalData) {
				int units = LocalPromotion.Units(pair.Value, LocalPromotion.FeedbackGroup.Audience);
				if (units <= 0 || !byRegion.TryGetValue(pair.Key, out var region)) continue;
				// A town can't hold more than its region sold, so a region this small prints nowhere.
				if (units < MinimumCopies && !hasTrunk) continue;
				float total = 0f;
				foreach (var (p, i, town) in region) {
					float taste = town == null ? RegionalGenreTaste.Demand(genre, genre, p.RegionId, year)
						: RegionalGenreTaste.Station(genre, town.name, p.RegionId, year);
					weights[i] = p.Population * taste * (CityReach.PlaceReached(record, i) ? 1f : levers.Unreached);
					total += weights[i];
				}
				if (total <= 0f) continue;
				float homeShare = 0f;
				if (pull > 0f)
					foreach (var (p, i, town) in region) if (town?.cityId == home) homeShare = weights[i] / total;
				foreach (var (p, i, town) in region) {
						if (town == null) continue;
						float share = weights[i] / total;
						// Only in the home town's own region: it gains what its neighbours give up.
						if (homeShare > 0f) share = town.cityId == home ? share + (1f - share) * pull : share * (1f - pull);
						copies[town.cityId] = copies.GetValueOrDefault(town.cityId) + units * share;
					}
			}
			if (trunk != null && trunk.TryGetValue(single.recordId, out var sold))
				foreach (var pair in sold) copies[pair.Key] = copies.GetValueOrDefault(pair.Key) + pair.Value;

			string labelHome = label?.homeCityId;
			foreach (var pair in copies) {
				if (pair.Value < MinimumCopies) continue;
				if (!homeRead) {
					artist = ArtistManager.Instance?.GetArtist(single.artistId);
					home = CityReach.HomeCityId(label, artist);
					homeRead = true;
				}
				if (!towns.TryGetValue(pair.Key, out var rows)) towns[pair.Key] = rows = new();
				rows.Add(new TownRow { RecordId = single.recordId, Copies = pair.Value,
					Score = pair.Value * (1f + levers.Airplay * airplay.GetValueOrDefault((pair.Key, single.recordId)))
						* (airplay.ContainsKey((pair.Key, single.recordId)) ? 1f : levers.Unplayed)
						* (levers.FadeWeeks > 0f && record.weeksSinceRelease > 4 ? MathF.Exp(-(record.weeksSinceRelease - 4) / levers.FadeWeeks) : 1f),
					Local = pair.Key == home || pair.Key == labelHome });
			}
		}

		var survey = new TownSurveyWeek { Week = week };
		foreach (var town in towns)
			survey.Towns[town.Key] = town.Value.OrderByDescending(r => r.Score).ThenBy(r => r.RecordId, StringComparer.Ordinal).Take(ListSize).ToList();
		return survey;
	}
}
