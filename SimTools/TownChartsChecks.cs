using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// TownHitsDesign.md phase 2: the lists are a split of the week's settled sales and nothing else, they survive a save, and the
/// Breakouts box lists only what has never charted. Also reports the phase's three measures over the run (report, don't tune).
///   --headless --path . SimTools/TownChartsChecks.tscn -- --default-simulation-profile --seed=1001 [--weeks=30]
/// Prints TOWN_CHARTS_CHECKS_PASS / _FAIL.
/// </summary>
public partial class TownChartsChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance; var chart = ChartManager.Instance;
			Check(TownSales.Enabled, "Town charts are on");
			Check(desk.FoundLabel("Town Checks", "memphis", FoundingArchetype.ExMusician, out var message), "Found: " + message);
			desk.Label.cashReserves = 5000f;
			int weeks = 30;
			foreach (string a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--weeks=")) weeks = int.Parse(a["--weeks=".Length..]);

			var townList = new List<string>();
			var sizes = new Dictionary<string, int>();
			// record -> whether it was ever on the Hot 100, for every record a town list or the box printed
			var listed = new HashSet<string>(); var boxed = new HashSet<string>(); var charted = new HashSet<string>();
			double sharedSum = 0; int sharedCount = 0, boxRows = 0, surveys = 0, newBoxed = 0;
			int localTens = 0, tenRows = 0;
			// One line per town and record, as the history counts a station's list: (first week listed, best place).
			var pairs = new Dictionary<(string Town, string Id), (int First, int Best)>();
			var places_ = new List<(string Id, int Week, int Rank)>();
			// --levers: other rankings of the same weeks, each tallied as above. The lists feed nothing back, so the worlds are identical.
			var labs = !OS.GetCmdlineUserArgs().Contains("--levers") ? new List<Lab>() : new List<Lab> {
				new("game", new TownLevers(TownSales.AirplayBonus, TownSales.UnreachedShare, TownSales.FadeWeeks)),
				new("nofade", new TownLevers(TownSales.AirplayBonus, TownSales.UnreachedShare)),
				new("fade8", new TownLevers(TownSales.AirplayBonus, TownSales.UnreachedShare, FadeWeeks: 8f)),
				new("fade4", new TownLevers(TownSales.AirplayBonus, TownSales.UnreachedShare, FadeWeeks: 4f)),
				new("fade3", new TownLevers(TownSales.AirplayBonus, TownSales.UnreachedShare, FadeWeeks: 3f)),
				new("fade2", new TownLevers(TownSales.AirplayBonus, TownSales.UnreachedShare, FadeWeeks: 2f)),
				new("fade4+unplayed.5", new TownLevers(TownSales.AirplayBonus, TownSales.UnreachedShare, FadeWeeks: 4f, Unplayed: .5f)),
				new("fade3+unplayed.5", new TownLevers(TownSales.AirplayBonus, TownSales.UnreachedShare, FadeWeeks: 3f, Unplayed: .5f)) };
			var timer = new Stopwatch(); double settleMs = 0, weekMs = 0;
			while (chart.GetCurrentChartWeek() < weeks) {
				timer.Restart(); clock.DebugAdvanceWeek(); weekMs += timer.Elapsed.TotalMilliseconds;
				TownSurveyWeek survey = TownSales.Latest;
				foreach (Lab lab in labs) lab.Add(TownSales.Build(chart, chart.GetAllRecords(), chart.GetCurrentChartWeek(), clock.CurrentDate.year, lab.Levers));
				foreach (var r in chart.GetAllRecords()) if (r.peakPosition > 0) charted.Add(r.baseRecord.recordId);
				Check0(survey != null && survey.Week == chart.GetCurrentChartWeek(), "A survey for every week");
				surveys++;
				foreach (var r in chart.GetAllRecords()) if (r.currentPosition > 0 && r.currentPosition <= 100) charted.Add(r.baseRecord.recordId);
				foreach (var rows in survey.Towns.Values) {
					Check0(rows.Count <= TownSales.ListSize && rows.All(r => r.Copies >= TownSales.MinimumCopies), "Lists hold up to 40 records of 10+ copies");
					Check0(rows.Zip(rows.Skip(1)).All(p => p.First.Score >= p.Second.Score), "Ordered by score");
					foreach (var row in rows) listed.Add(row.RecordId);
				}
				// Rivals only: a region's towns never add up to more than the region sold.
				var places = RegionalGenreTaste.Places().Where(p => !p.Id.EndsWith(":rest")).GroupBy(p => p.RegionId);
				foreach (var region in places) {
					var total = new Dictionary<string, float>();
					foreach (var place in region)
						foreach (var row in TownSales.List(place.CityId))
							total[row.RecordId] = total.GetValueOrDefault(row.RecordId) + row.Copies;
					foreach (var pair in total) {
						var record = chart.GetRecordRuntimeData(pair.Key);
						if (record.baseRecord.isPlayerOwned) continue;
						int sold = LocalPromotion.Units(record.regionalData[region.Key], LocalPromotion.FeedbackGroup.Audience);
						Check0(pair.Value <= sold + .5f, $"{region.Key}: towns {pair.Value:F0} within the region's {sold}");
					}
				}
				foreach (var rows in survey.Towns.Values) foreach (var row in rows.Take(10)) { tenRows++; if (row.Local) localTens++; }
				foreach (var town in survey.Towns)
					for (int i = 0; i < town.Value.Count; i++) {
						var key = (town.Key, town.Value[i].RecordId);
						pairs[key] = pairs.TryGetValue(key, out var held) ? (held.First, Math.Min(held.Best, i + 1)) : (survey.Week, i + 1);
						places_.Add((key.Item2, survey.Week, i + 1));
					}
				foreach (var r in chart.GetAllRecords()) if (r.peakPosition > 0) charted.Add(r.baseRecord.recordId);
				var tens = survey.Towns.Values.Select(rows => rows.Take(10).Select(r => r.RecordId).ToHashSet()).Where(s => s.Count == 10).ToList();
				for (int i = 0; i < tens.Count; i++)
					for (int j = i + 1; j < tens.Count; j++) { sharedSum += tens[i].Count(tens[j].Contains) / 10.0; sharedCount++; }
				var box = TownSales.Breakouts(id => chart.GetRecordRuntimeData(id) is { } r && r.peakPosition == 0);
				Check0(box.Count <= TownSales.BreakoutSize && box.All(b => b.Rank <= TownSales.BreakoutRank
					&& chart.GetRecordRuntimeData(b.RecordId).peakPosition == 0), "The box: ten at most, Top 20 in a town, never charted");
				boxRows += box.Count;
				foreach (var b in box) if (boxed.Add(b.RecordId)) newBoxed++;
			}
			timer.Restart();
			TownSales.Settle(chart, chart.GetAllRecords(), chart.GetCurrentChartWeek() + 1, clock.CurrentDate.year);
			settleMs = timer.Elapsed.TotalMilliseconds;
			Check(surveys > 0, $"{surveys} weekly surveys: lists bounded and ordered, towns within their region, box honest");

			var latest = TownSales.Latest.Towns;
			foreach (var town in latest.OrderByDescending(t => t.Value.Count)) sizes[town.Key] = town.Value.Count;
			GD.Print("List sizes: " + string.Join(", ", sizes.Select(s => $"{s.Key} {s.Value}")));
			Check(sizes.GetValueOrDefault("new_york") + sizes.GetValueOrDefault("new-york") >= sizes.GetValueOrDefault("billings"),
				"New York's list is at least as long as Billings's");

			// The trade lists and the paper read the same survey.
			Check(desk.ReadableTowns().FirstOrDefault() == desk.Label.homeCityId, "The home town's list is readable");
			var view = TradeCharts.Build(TradeChartKind.TownSurvey, desk.Label.homeCityId, clock.CurrentDate);
			Check(view.Rows.Count == TownSales.List(desk.Label.homeCityId).Count && view.Rows.Count > 0, $"The home survey prints {view.Rows.Count}");
			var breakouts = TradeCharts.Build(TradeChartKind.Breakouts, null, clock.CurrentDate);
			GD.Print("Breakouts: " + string.Join("; ", breakouts.Rows.Select(r => $"{r.Record.baseRecord.title} ({r.Mark})")));

			// The player's trunk copies count in the town where they were sold.
			var rival = TownSales.List(desk.Label.homeCityId)[0].RecordId;
			float before = TownSales.List(desk.Label.homeCityId)[0].Copies;
			TownSales.CountTrunk(rival, desk.Label.homeCityId, 100000);
			TownSales.Settle(chart, chart.GetAllRecords(), chart.GetCurrentChartWeek() + 2, clock.CurrentDate.year);
			var top = TownSales.List(desk.Label.homeCityId)[0];
			Check(top.RecordId == rival && top.Copies >= before + 99999f, "Trunk copies go to their town");

			// The player's own single, sold from the trunk at home, takes a place, is remembered and makes the paper.
			string home = desk.Label.homeCityId;
			var act = ArtistManager.Instance.GetAllArtists().First(a => string.IsNullOrEmpty(a.labelId) && a.isActive && a.members?.Count > 0
				&& RegionalAudience.HomeRegionId(a) == desk.Label.homeRegion);
			act.labelId = desk.Label.labelId; act.isPlayerOwned = true; desk.Label.roster.Add(act);
			var master = desk.StageShelfMasterForChecks(act, "town_mine", "town_mine", .8f, .8f);
			Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, master.Record, 0f, 100f, clock.CurrentDate), "Released a player single");
			TownSales.CountTrunk("town_mine", home, 100000);
			clock.DebugAdvanceWeek();
			Check(TownSales.Place("town_mine", home) == 1 && TownSales.Best("town_mine", home) == 1, "Sold at home, it tops the home list and the best place is kept");
			var printed = TradeCharts.Build(TradeChartKind.TownSurvey, home, clock.CurrentDate).Rows[0];
			Check(printed.Mark == "YOURS" && printed.Evidence.Contains("best here #1"), "The list marks it: " + printed.Evidence);
			Check(TownSales.Breakouts(id => chart.GetRecordRuntimeData(id) is { } r && r.peakPosition == 0).Any(b => b.RecordId == "town_mine")
				== (chart.GetRecordRuntimeData("town_mine").peakPosition == 0), "It is in the Breakouts box unless it has charted");

			// Save and load give the same lists.
			var saved = WorldStateService.Capture();
			string json = JsonSerializer.Serialize(saved.TownSales);
			TownSales.Restore(JsonSerializer.Deserialize<TownSalesSaveData>(json));
			Check(JsonSerializer.Serialize(TownSales.Capture()) == json, $"The survey survives a save ({json.Length / 1024} KB)");

			TownSales.SetForChecks(false);
			Check(TownSales.Capture() == null && WorldStateService.Capture().TownSales == null, "Switch off: nothing saved");
			TownSales.SetForChecks(true);

			int Never(HashSet<string> set) => set.Count(id => !charted.Contains(id));
			GD.Print($"MEASURE weeks={weeks} townListRecords={listed.Count} neverChartNationally={(double)Never(listed) / Math.Max(1, listed.Count):P1} " +
				$"topTenShared={sharedSum / Math.Max(1, sharedCount):P0} boxedRecords={boxed.Count} boxedLaterChart={1 - (double)Never(boxed) / Math.Max(1, boxed.Count):P0} " +
				$"boxPerWeek={(double)boxRows / surveys:F1} newPerWeek={(double)newBoxed / surveys:F1} localInTopTens={(double)localTens / Math.Max(1, tenRows):P1} pull={TownSales.HomePullWeeks}");
			// Only lines first listed with at least 12 weeks left to chart in.
			string Share(IEnumerable<bool> never) { var l = never.ToList(); return l.Count == 0 ? "-" : $"{(double)l.Count(x => x) / l.Count:P1}"; }
			var early = pairs.Where(p => p.Value.First <= weeks - 12).ToList();
			string Lines(int best, Func<string, bool> town) => Share(early.Where(p => p.Value.Best <= best && town(p.Key.Town)).Select(p => !charted.Contains(p.Key.Id)));
			string[] history = { "los_angeles", "chicago", "minneapolis", "new_york" };
			GD.Print($"PAIRS lines={early.Count} neverTop40={Lines(40, _ => true)} neverTop20={Lines(20, _ => true)} neverTop10={Lines(10, _ => true)} " +
				$"historyCities={Lines(40, history.Contains)} distinctRecords={Share(early.Select(p => p.Key.Id).Distinct().Select(id => !charted.Contains(id)))} " +
				"places " + string.Join(" ", new[] { 1, 11, 21, 31 }.Select(lo => $"{lo}-{lo + 9}={Share(places_.Where(x => x.Week <= weeks - 12 && x.Rank >= lo && x.Rank < lo + 10).Select(x => !charted.Contains(x.Id)))}")));
			foreach (Lab lab in labs) GD.Print(lab.Report(weeks, charted));
			GD.Print($"TIMING settleMs={settleMs:F0} meanWeekMs={weekMs / surveys:F0}");
			GD.Print($"TOWN_CHARTS_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception e) { GD.PushError("TOWN_CHARTS_CHECKS_FAIL " + e); GetTree().Quit(3); }
	}

	/// <summary>One ranking's tally over the run, in the history's terms.</summary>
	private sealed class Lab {
		private readonly string name;
		public readonly TownLevers Levers;
		private readonly Dictionary<(string Town, string Id), (int First, int Best)> pairs = new();
		private readonly Dictionary<(string Town, string Id), int> listedWeeks = new();
		private readonly List<(string Id, int Week, int Rank)> places = new();
		private readonly HashSet<string> boxed = new();
		private TownSurveyWeek previous;
		private double shared, boxRows; private int sharedCount, weeksSeen;

		public Lab(string name, TownLevers levers) { this.name = name; Levers = levers; }

		public void Add(TownSurveyWeek survey) {
			weeksSeen++;
			foreach (var town in survey.Towns)
				for (int i = 0; i < town.Value.Count; i++) {
					var key = (town.Key, town.Value[i].RecordId);
					pairs[key] = pairs.TryGetValue(key, out var held) ? (held.First, Math.Min(held.Best, i + 1)) : (survey.Week, i + 1);
					listedWeeks[key] = listedWeeks.GetValueOrDefault(key) + 1;
					places.Add((key.Item2, survey.Week, i + 1));
				}
			var tens = survey.Towns.Values.Select(rows => rows.Take(10).Select(r => r.RecordId).ToHashSet()).Where(s => s.Count == 10).ToList();
			for (int i = 0; i < tens.Count; i++)
				for (int j = i + 1; j < tens.Count; j++) { shared += tens[i].Count(tens[j].Contains) / 10.0; sharedCount++; }
			var box = TownSales.Breakouts(survey, previous, id => ChartManager.Instance.GetRecordRuntimeData(id) is { } r && r.peakPosition == 0);
			boxRows += box.Count;
			foreach (var b in box) boxed.Add(b.RecordId);
			previous = survey;
		}

		public string Report(int weeks, HashSet<string> charted) {
			string Share(IEnumerable<bool> flags) { var l = flags.ToList(); return l.Count == 0 ? "-" : $"{(double)l.Count(x => x) / l.Count:P1}"; }
			var early = pairs.Where(p => p.Value.First <= weeks - 12).ToList();
			string Lines(int best) => Share(early.Where(p => p.Value.Best <= best).Select(p => !charted.Contains(p.Key.Id)));
			// Weeks a line stayed listed: history 4.5 on average, 7.2 for Top 10 lines, 2.6 for never-charting ones.
			string Stay(Func<KeyValuePair<(string Town, string Id), (int First, int Best)>, bool> which) =>
				early.Where(p => p.Value.First >= 2 && which(p)).Select(p => (double)listedWeeks[p.Key]).DefaultIfEmpty(0).Average().ToString("F1");
			return $"LEVER {name} weeks={Stay(_ => true)} weeksTop10={Stay(p => p.Value.Best <= 10)} weeksNever={Stay(p => !charted.Contains(p.Key.Id))} neverTop40={Lines(40)} neverTop20={Lines(20)} neverTop10={Lines(10)} boxPerWeek={boxRows / weeksSeen:F1} " +
				$"boxedLaterChart={Share(boxed.Select(charted.Contains))} topTenShared={shared / Math.Max(1, sharedCount):P0} " +
				$"places31-40={Share(places.Where(x => x.Week <= weeks - 12 && x.Rank > 30).Select(x => !charted.Contains(x.Id)))}";
		}
	}

	// A check repeated every week prints only when it fails.
	private static void Check0(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); }
}
