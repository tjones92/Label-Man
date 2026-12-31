using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// An ordinary save must keep where each live single has been reached (TownHitsDesign.md phase 0). Run through
/// SaveLoadRoundTripRunner on the game's profile:
///   Godot_console.exe --headless --path . SimTools/SaveLoadRoundTripRunner.tscn -- --default-simulation-profile \
///     --seed=1001 --weeks=8 --city-reach-save-check
/// The reach state is cleared before the load, as it is in a game that has just been started.
/// </summary>
public static class CityReachSaveChecks {
	public static void Run() {
		if (!CityReach.Enabled) throw new InvalidOperationException("City reach is off; run with the game's profile.");
		Dictionary<string, float> before = Read();
		int held = before.Count(p => p.Value < 1f);
		if (held == 0) throw new InvalidOperationException("No single is held anywhere; run more weeks.");

		JsonSerializerOptions options = SaveGameService.TestJsonOptions;
		string saved = JsonSerializer.Serialize(WorldStateService.Capture(), options);
		GameDate date = TimeManager.Instance.CurrentDate;

		CityReach.RestoreContinuation(null);
		WorldStateService.Apply(JsonSerializer.Deserialize<WorldSaveData>(saved, options), date, SimulationSeedBootstrap.RequestedSeed);
		Dictionary<string, float> after = Read();

		int lost = before.Count(p => !after.TryGetValue(p.Key, out float share) || Math.Abs(share - p.Value) > .0001f);
		GD.Print($"CITY_REACH_SAVE records={before.Keys.Select(k => k[..k.IndexOf('|')]).Distinct().Count()} heldPlaces={held} changed={lost}");
		if (lost != 0) throw new InvalidOperationException($"{lost} record-region reaches changed across save and load.");
		GD.Print("CITY_REACH_SAVE_PASS");
	}

	private static Dictionary<string, float> Read() {
		var reach = new Dictionary<string, float>(StringComparer.Ordinal);
		foreach (RecordRuntimeData record in ChartManager.Instance.GetAllRecords()) {
			if (record?.baseRecord?.recordId == null || record.regionalData == null) continue;
			foreach (string region in record.regionalData.Keys)
				reach[record.baseRecord.recordId + "|" + region] = CityReach.Fraction(record, region);
		}
		return reach;
	}
}
