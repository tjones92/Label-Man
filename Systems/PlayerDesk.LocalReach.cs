using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// TownHitsDesign.md phase 1: the player's singles join the local systems rivals' already live in (city reach, the
/// arrival hold, the launch deposit, campaign focus and local promotion). Each of those starts from a rival label's
/// territory; the player's starting points are things the player has done: the home town, a station holding a copy,
/// people who bought one, a wholesale line, and where he or his people have been lately. On in the default profile. No draws.
/// </summary>
public partial class PlayerDesk {
	public const string LocalReachSwitch = "--player-local-reach";
	private static bool? localReach;
	public static bool PlayerLocalReach => localReach ??= ReadLocalReach(SimulationArguments.Get());

	private static bool ReadLocalReach(IReadOnlyCollection<string> arguments) {
		// Turning the reception off takes this with it, so one switch gives the old player launch.
		if (!arguments.Contains(LocalReachSwitch) || arguments.Contains("--no-player-record-reception")) return false;
		// Without a reception of its own a player single has nothing to hold back or carry to the next town.
		if (!arguments.Contains(SingleCommercialFit.PlayerRecordsSwitch))
			throw new ArgumentException(LocalReachSwitch + " requires " + SingleCommercialFit.PlayerRecordsSwitch + ".");
		return true;
	}

	/// <summary>Checks only; null reads the command line again.</summary>
	internal static void SetLocalReachForChecks(bool? on) => localReach = on;

	/// <summary>Whether the local systems treat this record as they do a rival's, from the player's own starting points.</summary>
	public static bool LocalReachApplies(RecordRuntimeData record) =>
		PlayerLocalReach && record?.baseRecord is { isPlayerOwned: true, format: ReleaseFormat.Single };

	// ---- city reach ----

	/// <summary>The towns where people have bought this single, by city id, and the towns whose stations hold a copy, by name.</summary>
	internal (HashSet<string> Bought, HashSet<string> Serviced) TownsWorked(string recordId) {
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		var bought = new HashSet<string>(StringComparer.Ordinal);
		foreach (PlayerStop stop in EnsureStops().Values)
			if (stop.CityId != null && stop.TableCrowds.ContainsKey(recordId) && TableBought(stop, recordId, today) >= 1f) bought.Add(stop.CityId);
		var serviced = new HashSet<string>(StringComparer.Ordinal);
		foreach (var row in servicing)
			if (row.RecordId == recordId && IsServiced(recordId, row.StationId) &&
				ChartManager.Instance?.GetRadioStation(row.StationId)?.cityName is { } city) serviced.Add(city);
		return (bought, serviced);
	}

	// ---- local promotion ----

	private const int VisitMemoryWeeks = 4;

	/// <summary>Where the label can push a record this week: home, and markets whose stations or shops he or his people have
	/// been in during the last four weeks.</summary>
	internal HashSet<string> PromotionRegions() {
		var regions = new HashSet<string>(StringComparer.Ordinal);
		if (!string.IsNullOrEmpty(Label?.homeRegion)) regions.Add(Label.homeRegion);
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		foreach (PlayerStop stop in EnsureStops().Values)
			if (stop.Kind != StopKind.Venue && stop.LastVisitWeek > 0 && week - stop.LastVisitWeek <= VisitMemoryWeeks &&
				DistanceModel.GetCityById(stop.CityId)?.parentRegionId is { } region) regions.Add(region);
		return regions;
	}

	// ---- the counter ----

	/// <summary>The release deposit already raised the public's awareness for the act's following, and a counter sale reads
	/// that awareness at 0.6 x 0.3. Taken back here so one night's crowd isn't paid twice on the same copy.</summary>
	private float FollowingCountedInBuzz(RecordRuntimeData record, string cityId) {
		if (!LocalReachApplies(record) || !RegionalAudience.HometownAudience) return 0f;
		int day = LocalSceneRoomService.Day(TimeManager.Instance?.CurrentDate ?? GameDate.StartDate);
		return 0.30f * 0.6f * RegionalAudience.FollowingLaunchAwareness *
			RegionalAudience.RegionalFollowing(record.baseRecord.artistId, DistanceModel.GetCityById(cityId)?.parentRegionId, day);
	}

	// ---- home first ----

	internal const int LineProofWeeks = 8;

	// Cumulative sales at each of the last weekly turns, by "recordId|regionId".
	private readonly Dictionary<string, List<int>> regionSalesHistory = new(StringComparer.Ordinal);

	private void NoteRegionSales() {
		if (!PlayerLocalReach) return;
		var live = new HashSet<string>(StringComparer.Ordinal);
		foreach (RecordRuntimeData record in ReleasedRecords) {
			if (!LocalReachApplies(record)) continue;
			foreach (var (regionId, data) in record.regionalData) {
				if (data == null || data.unitsSoldTotal <= 0) continue;
				string key = record.baseRecord.recordId + "|" + regionId;
				live.Add(key);
				if (!regionSalesHistory.TryGetValue(key, out var weeks)) regionSalesHistory[key] = weeks = new();
				weeks.Add(data.unitsSoldTotal);
				while (weeks.Count > LineProofWeeks) weeks.RemoveAt(0);
			}
		}
		foreach (string key in regionSalesHistory.Keys.Where(k => !live.Contains(k)).ToList()) regionSalesHistory.Remove(key);
	}

	/// <summary>Copies this market has taken in the last eight weeks.</summary>
	private int RecentRegionSales(string recordId, string regionId, int total) =>
		regionSalesHistory.TryGetValue(recordId + "|" + regionId, out var weeks) && weeks.Count >= LineProofWeeks ? total - weeks[0] : total;
}
