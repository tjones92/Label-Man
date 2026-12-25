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
			GD.Print($"ActPatienceChecks: {checks} checks passed");
			GetTree().Quit(0);
		} catch (Exception e) { GD.PrintErr(e.ToString()); GetTree().Quit(1); }
	}
}
