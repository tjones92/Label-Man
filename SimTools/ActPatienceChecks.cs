using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// How long acts look for a deal, rest, and when they give up (ActPatience): the spread, who lasts longest, and that no
/// week of the opening world sends a crowd in or out.
///   --path . SimTools/ActPatienceChecks.tscn -- --seed=1001 --default-simulation-profile --enable-genre-market-v2 --enable-artist-population-lifecycle --personal-search-clocks --unsigned-acts-quit
/// </summary>
public partial class ActPatienceChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }
	private static string Spread(IEnumerable<int> values) {
		int[] v = values.OrderBy(x => x).ToArray();
		return "p10/25/50/75/90 " + string.Join(" ", new[] { .1, .25, .5, .75, .9 }.Select(p => v[(int)(v.Length * p)]));
	}

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var world = ArtistManager.Instance.GetAllArtists().ToList();
			var acts = ArtistManager.GenerateRuntimeArtistsForProbe(1962, 1001, 6000).ToList();
			ActPatience.Personal = ActPatience.Quits = false;
			Check(acts.All(a => ActPatience.SearchWeeks(a, 1962) == 78 && ActPatience.RestWeeks(a, 1962) == 52 && !ActPatience.GivesUpForGood(a, 1962)),
				"switched off, every act keeps the old clocks");
			ActPatience.Personal = ActPatience.Quits = true;

			var search = acts.ToDictionary(a => a, a => ActPatience.SearchWeeks(a, 1962));
			var rest = acts.ToDictionary(a => a, a => ActPatience.RestWeeks(a, 1962));
			GD.Print($"search weeks {Spread(search.Values)}; rest weeks {Spread(rest.Values)}; give up for good {acts.Average(a => ActPatience.QuitChance(a, 1962)):P0}; " +
				$"drive {acts.SelectMany(a => a.members).Average(ActPatience.Drive):F3} pull {acts.SelectMany(a => a.members).Average(m => ActPatience.Pull(m, 1962)):F3}");
			foreach (var g in acts.GroupBy(a => a.type).OrderBy(g => g.Key))
				GD.Print($"  {g.Key}: {g.Count()} acts, search {Spread(g.Select(a => search[a]))}, quit {g.Average(a => ActPatience.QuitChance(a, 1962)):P0}");
			int[] sorted = search.Values.OrderBy(x => x).ToArray();
			Check(sorted[3000] is >= 60 and <= 95, $"the middle act still looks about a year and a half ({sorted[3000]} weeks)");
			Check(sorted[4500] - sorted[1500] >= 30, "acts differ widely in how long they look");
			Check(search.Values.GroupBy(x => x).Max(g => g.Count()) < 180, "no single length is common to 3% of acts");
			Check(acts.All(a => ActPatience.SearchWeeks(a, 1962) == search[a]), "the same act gives the same answer twice");

			var byWill = acts.OrderBy(a => ActPatience.Resolve(a, 1962)).ToList();
			var weak = byWill.Take(1500).ToList(); var strong = byWill.Skip(4500).ToList();
			Check(strong.Average(a => search[a]) > 1.3 * weak.Average(a => search[a]),
				$"determined acts look longer ({strong.Average(a => search[a]):F0} weeks against {weak.Average(a => search[a]):F0})");
			Check(strong.Average(a => rest[a]) < weak.Average(a => rest[a]), "and come back sooner");
			Check(strong.Average(a => ActPatience.QuitChance(a, 1962)) < weak.Average(a => ActPatience.QuitChance(a, 1962)) - .15,
				$"and give up less ({strong.Average(a => ActPatience.QuitChance(a, 1962)):P0} against {weak.Average(a => ActPatience.QuitChance(a, 1962)):P0})");
			int quit = acts.Count(a => ActPatience.GivesUpForGood(a, 1962));
			Check(Math.Abs(quit / 6000f - acts.Average(a => ActPatience.QuitChance(a, 1962))) < .03f, $"the keyed rolls match the chance ({quit / 6000f:P0})");
			foreach (var a in acts) a.prospectMarketSpellCount = 1;
			Check(acts.Average(a => ActPatience.SearchWeeks(a, 1962)) < search.Values.Average(), "a second search is shorter");
			foreach (var a in acts) { a.contractSequence = 1; }
			Check(!acts.Any(a => ActPatience.GivesUpForGood(a, 1962)), "an act that once had a deal keeps its own ending");

			var reserve = world.Where(a => a.cohort == ArtistCohort.EnabledInitialReserve).ToList();
			var back = reserve.GroupBy(a => ActPatience.RestWeeks(a, 1960) - (int)(ActPatience.RestWeeks(a, 1960) * ActPatience.OpeningProgress(a))).ToDictionary(g => g.Key, g => g.Count());
			GD.Print("opening reserve comes back, by 13 weeks: " + string.Join(" ", back.GroupBy(k => (k.Key - 1) / 13).OrderBy(g => g.Key).Select(g => g.Sum(k => k.Value))));
			Check(reserve.Count > 3000 && back.Values.Max() < reserve.Count * .05f, $"no week brings back 5% of the {reserve.Count} opening unsigned acts (most: {back.Values.Max()})");
			// Birthdays: today is early in 1960, so nearly everybody's is still to come and few have turned a year older.
			var people = world.SelectMany(a => a.members).ToList(); GameDate today = TimeManager.Instance.CurrentDate;
			int ahead = people.Count(m => m.GetAge(today.year) == today.year - m.birthYear - 1);
			Check(ahead > people.Count * .9f && people.All(m => m.GetAge(today.year + 1) == today.year + 1 - m.birthYear),
				$"{ahead} of {people.Count} people have their 1960 birthday ahead of them on {today.month}/{today.day}");
			Check(people.GroupBy(m => PlayerDesk.BirthdayOf(m)).Max(g => g.Count()) < people.Count * .01f, "no birthday is shared by 1% of people");
			// The formation year: each curve averages 1, so a year still forms its quota.
			var days = Enumerable.Range(0, 365).Select(d => new GameDate(1962, 1, 1).AddDays(d)).ToList();
			foreach (bool school in new[] { true, false }) {
				float mean = days.Average(d => FormationSeason.Rate(school, d));
				Check(Math.Abs(mean - 1f) < .015f, $"{(school ? "school-age" : "working")} acts form at {mean:F3} of the flat rate over a year");
				Check(days.Zip(days.Skip(1)).All(p => Math.Abs(FormationSeason.Rate(school, p.First) - FormationSeason.Rate(school, p.Second)) < .05f), "with no jump from one day to the next");
			}
			Check(FormationSeason.Rate(true, new GameDate(1962, 7, 15)) > 2.5f * FormationSeason.Rate(true, new GameDate(1962, 12, 15)), "teenagers start groups in July, not December");
			// The signing year: 300 labels with an opening all year, visit by visit.
			var visits = new List<GameDate>();
			for (int l = 0; l < 300; l++) {
				GameDate day = new GameDate(1962, 1, 2).AddDays(l % 7);
				for (int n = 0; day.year == 1962; n++) { visits.Add(day); day = SigningSeason.NextVisit($"label_{l:D4}", n, day); }
			}
			int[] month = Enumerable.Range(1, 12).Select(m => visits.Count(v => v.month == m)).ToArray();
			GD.Print("scouting visits by month: " + string.Join(" ", month) + $"; {visits.Count / 300f:F1} a label");
			Check(visits.Count / 300f is > 47f and < 57f, "a label still goes looking about once a week over the year");
			Check(month[8] > 1.8f * month[11] && month[0] > 1.8f * month[11], "January and September are busy, December is quiet");
			Check(!visits.Any(v => v.month == 12 && v.day >= 24), "nobody scouts over Christmas");
			Check(visits.GroupBy(v => v.DayOfWeek).Max(g => g.Count()) < visits.Count * .19f, "no weekday owns the scouting");
			// Label calendars.
			var ids = Enumerable.Range(0, 600).Select(i => $"label_{i:D4}").ToList();
			var off = ids.GroupBy(LabelCalendar.ReviewOffset).Select(g => g.Count()).ToList();
			Check(off.Count == 3 && off.Min() > 150, $"a third of labels are reviewed each month ({string.Join("/", off)})");
			Check(Math.Abs(ids.Average(LabelCalendar.OpeningSpread)) < 1.2 && ids.Min(LabelCalendar.OpeningSpread) == -10 && ids.Max(LabelCalendar.OpeningSpread) == 10,
				"opening labels prove themselves over 8 to 28 months, 18 on average");
			var firms = ids.Select(i => new AILabel { labelId = i }).ToList();
			var month30 = Enumerable.Range(1, 30).Select(d => new GameDate(1962, 6, d)).ToList();
			int[] held = month30.Select(d => firms.Count(f => LabelCalendar.ReviewsRosterToday(f, d, .5f))).ToArray();
			Check(held.Sum() is > 255 and < 345 && held.Max() < 30, $"about half of labels look over their rosters in a month, at most {held.Max()} of 600 on a day");
			Check(firms.All(f => LabelCalendar.ShutsBy(f, month30[27])), "a failed label is shut before the month is out");
			LabelCalendar.VariedSingleGap = true;
			var waits = acts.Select(a => { a.labelId = ids[Math.Abs(a.artistId.GetHashCode()) % 600]; return LabelCalendar.ExtraSingleWeeks(a, 100); }).ToList();
			GD.Print("extra weeks between singles: " + string.Join(" ", waits.GroupBy(w => w).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count() / 6000f:P0}")));
			Check(waits.Min() == 0 && waits.Max() <= 5 && waits.Average() is > 1.5 and < 2.5, "acts wait six to eleven weeks at least, about eight on average");
			GD.Print($"ActPatienceChecks: {checks} checks passed");
			GetTree().Quit(0);
		} catch (Exception e) { GD.PrintErr(e.ToString()); GetTree().Quit(1); }
	}
}
