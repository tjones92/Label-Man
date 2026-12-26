using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

/// <summary>
/// Opening hit audit: can a founder find somebody to sign? For every founding city, week by week with no player activity: acts
/// in the local scene, how many are unsigned, nights with a bill, and different unsigned acts on those bills. Reads only.
///   --headless --path . SimTools/OpeningSceneCensus.tscn -- --default-simulation-profile --seed=1001 [--days=182] [--run=NAME]
/// Writes SimLogs/&lt;run&gt;-scene-census.csv and prints OPENING_SCENE_CENSUS_DONE.
/// </summary>
public partial class OpeningSceneCensus : Node {
	private int days = 182, dayIndex, lastWeek = -1;
	private string run;
	private readonly List<string> rows = new() { "seed,city,week,members,unsigned,nights,unsignedNights,unsignedActs" };
	private readonly Dictionary<string, (int Nights, int UnsignedNights, HashSet<string> Acts)> week = new(StringComparer.Ordinal);
	private List<string> cities;

	public override void _Ready() {
		string Arg(string key, string fallback) => SimulationArguments.Get().LastOrDefault(a => a.StartsWith("--" + key + "=", StringComparison.Ordinal))?.Split('=', 2)[1] ?? fallback;
		days = int.Parse(Arg("days", "182"), CultureInfo.InvariantCulture);
		run = Arg("run", "osc-" + SimulationSeedBootstrap.RequestedSeed);
		PlayerDesk.AutosaveOffForChecks = true;
		cities = DistanceModel.GetCities().Select(c => c.cityId).OrderBy(id => id, StringComparer.Ordinal).ToList();
		if (!PlayerDesk.Instance.FoundLabel("Scene Census", "billings", FoundingArchetype.ExMusician, out var message)) { GD.Print("OPENING_SCENE_CENSUS_FAIL " + message); GetTree().Quit(1); }
	}

	public override void _Process(double delta) {
		try {
			for (int i = 0; i < 7; i++) {
				CountTonight();
				if (dayIndex % 7 == 6) CloseWeek();
				if (++dayIndex >= days) { Finish(); return; }
				PlayerDesk.Instance.Label.cashReserves = 5000f;   // the empty label must outlast the count
				TimeManager.Instance.EndDay();
			}
		} catch (Exception e) { GD.Print("OPENING_SCENE_CENSUS_FAIL " + e); GetTree().Quit(1); }
	}

	private static bool Unsigned(string id) => ArtistManager.Instance.GetArtist(id) is { } a && string.IsNullOrEmpty(a.labelId);

	private void CountTonight() {
		var date = TimeManager.Instance.CurrentDate;
		foreach (string city in cities) {
			var on = new HashSet<string>(StringComparer.Ordinal); bool open = false;
			foreach (var room in SceneRoomCatalog.ForPlace(city).Where(r => r.IsPerformance))
				for (int hour = 17; hour <= 23; hour++)
					if (LocalSceneRoomService.CurrentBill(room.Id, date, hour) is { } bill) { open = true; foreach (var slot in bill.Appearances) if (Unsigned(slot.ArtistId)) on.Add(slot.ArtistId); }
			var w = week.GetValueOrDefault(city, (0, 0, new HashSet<string>(StringComparer.Ordinal)));
			w.Item3.UnionWith(on);
			week[city] = (w.Item1 + (open ? 1 : 0), w.Item2 + (on.Count > 0 ? 1 : 0), w.Item3);
		}
	}

	private void CloseWeek() {
		foreach (string city in cities) {
			var members = LocalScenePersistenceService.MembersOf(city);
			var w = week[city];
			rows.Add($"{SimulationSeedBootstrap.RequestedSeed},{city},{dayIndex / 7},{members.Count},{members.Count(Unsigned)},{w.Nights},{w.UnsignedNights},{w.Acts.Count}");
		}
		week.Clear();
	}

	private void Finish() {
		System.IO.File.WriteAllLines(ProjectSettings.GlobalizePath($"res://SimLogs/{run}-scene-census.csv"), rows);
		GD.Print($"OPENING_SCENE_CENSUS_DONE run={run} rows={rows.Count - 1}");
		SetProcess(false); GetTree().Quit();
	}
}
