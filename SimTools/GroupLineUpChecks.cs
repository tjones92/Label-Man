using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Who is in the game's groups: sizes, parts and sexes by genre, and that rolling them (GroupComposition) leaves every other
/// draw of the population stream where it was.
///   --path . SimTools/GroupLineUpChecks.tscn -- --seed=1001 --default-simulation-profile
/// </summary>
public partial class GroupLineUpChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var world = ArtistManager.Instance.GetAllArtists().ToList();
			Report("opening world", world);
			Check(world.All(a => a.members.Count > 0 && !string.IsNullOrWhiteSpace(a.stageName) && !a.stageName.Contains("soloAct")), "every act has members and a name");

			const int Count = 6000;
			ArtistManager.AuditFixedLineUps = true;
			var old = ArtistManager.GenerateRuntimeArtistsForProbe(1966, 1001, Count);
			ArtistManager.AuditFixedLineUps = false;
			var now = ArtistManager.GenerateRuntimeArtistsForProbe(1966, 1001, Count);
			Report("formed in 1966, fixed line-ups", old);
			Report("formed in 1966", now);

			// The front person is drawn before any seat matters, so an act that kept its place in the stream has the same one.
			// Technical skill is left out: ActPersona gives a front person who now plays, not sings, an instrumentalist's practice.
			static string Front(SimulatedArtist a) => $"{a.type}|{a.primaryGenre}|{a.secondaryGenre}|{a.homeRegion}|{a.members[0].personId}|" +
				$"{a.members[0].birthYear}|{a.members[0].creativity:R}|{a.members[0].ego:R}";
			int moved = Enumerable.Range(0, Count).Count(i => Front(old[i]) != Front(now[i]));
			foreach (int i in Enumerable.Range(0, Count).Where(i => Front(old[i]) != Front(now[i])).Take(8)) GD.Print($"  differs: {Front(old[i])}  /  {Front(now[i])}");
			Check(moved == 0, $"line-ups move no other draw ({moved} of {Count} acts differ)");
			var groups = now.Where(a => a.members.Count > 1).ToList();
			Check(now.SelectMany(a => a.members).GroupBy(m => m.personId).All(g => g.Count() == 1), "every member has an id of their own");
			Check(groups.All(a => a.members.Count(m => m.isBandLeader) == 1), "every group has one leader");
			var bands = groups.Where(a => a.type == ArtistType.Band).ToList();
			Check(bands.All(a => a.members.Count is >= 3 and <= 8), "bands are three to eight people");
			foreach (var g in bands.GroupBy(a => a.primaryGenre).Where(g => g.Count() >= 60))
				Check(g.GroupBy(a => a.members.Count).Max(x => x.Count()) < g.Count() * .8f, $"{g.Key} bands are not all one size");
			var vocal = groups.Where(a => a.type == ArtistType.VocalGroup).ToList();
			Check(vocal.Count(a => a.members.Select(m => m.isMale).Distinct().Count() > 1) < vocal.Count * .3f, "most vocal groups are one sex");

			if (PeriodLineUps.Enabled) PeriodChecks();
			GD.Print($"GroupLineUpChecks: {checks} checks passed");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PrintErr(e.ToString());
			GetTree().Quit(1);
		}
	}

	/// <summary>--period-line-ups and --women-by-genre, on acts formed in 1961 and in 1966.</summary>
	private void PeriodChecks() {
		var early = ArtistManager.GenerateRuntimeArtistsForProbe(1961, 2002, 9000);
		var late = ArtistManager.GenerateRuntimeArtistsForProbe(1966, 2002, 6000);
		static float Share(IReadOnlyCollection<SimulatedArtist> of, Func<SimulatedArtist, bool> f) => of.Count == 0 ? 0f : of.Count(f) / (float)of.Count;
		static bool Plays(SimulatedArtist a, MusicianRole role) => a.members.Any(m => m.primaryRole == role);
		List<SimulatedArtist> Of(IReadOnlyList<SimulatedArtist> acts, ArtistType type, params Genre[] genres) =>
			acts.Where(a => a.type == type && genres.Contains(a.primaryGenre)).ToList();

		var rock = Of(early, ArtistType.Band, Genre.RockAndRoll); var surf = Of(early, ArtistType.Band, Genre.SurfRock);
		GD.Print($"  bands that only play, 1961: surf {Share(surf, a => a.instrumentalPerformance):P0} of {surf.Count}, rock and roll {Share(rock, a => a.instrumentalPerformance):P0} of {rock.Count}");
		Check(surf.Count > 20 && Share(surf, a => a.instrumentalPerformance) is > .35f and < .85f, "about half the surf bands only play");
		Check(rock.Count > 100 && Share(rock, a => a.instrumentalPerformance) is > .14f and < .32f, "some rock and roll bands only play");
		Check(rock.Concat(surf).All(a => a.instrumentalPerformance == a.members.All(m => !m.isLeadVocalist)), "a band that only plays has no lead singer");
		foreach (var a in surf.Where(a => a.instrumentalPerformance).Take(5)) GD.Print($"    {a.stageName}: {string.Join(", ", a.members.Select(m => m.primaryRole))}");

		float organ61 = Share(Of(early, ArtistType.Band, Genre.RockAndRoll, Genre.TeenPop), a => Plays(a, MusicianRole.Organ));
		float organ66 = Share(Of(late, ArtistType.Band, Genre.RockAndRoll, Genre.TeenPop, Genre.GarageRock), a => Plays(a, MusicianRole.Organ));
		GD.Print($"  rock and pop bands with an organ: {organ61:P0} formed in 1961, {organ66:P0} in 1966");
		Check(organ61 < .12f && organ66 > .18f, "the combo organ comes in with the middle sixties");

		var classical = early.Concat(late).Where(a => a.primaryGenre == Genre.Classical && a.members.Count == 1 && a.type != ArtistType.Orchestra).ToList();
		GD.Print($"  classical soloists who play: {Share(classical, a => a.instrumentalPerformance):P0} of {classical.Count}");
		Check(classical.Count < 15 || Share(classical, a => a.instrumentalPerformance) > .4f, "most classical soloists play");

		static int Span(SimulatedArtist a) => a.members.Max(m => m.birthYear) - a.members.Min(m => m.birthYear);
		var groups = early.Where(a => a.members.Count == 4).ToList();
		var young = groups.Where(a => a.primaryGenre is Genre.SurfRock or Genre.DooWop or Genre.TeenPop).ToList();
		GD.Print($"  four-pieces ten years or more apart: {Share(groups, a => Span(a) >= 10):P0}; surf, doo-wop and teen pop {Share(young, a => Span(a) >= 10):P0}, " +
			$"with someone under 18 {Share(young, a => a.members.Any(m => 1961 - m.birthYear < 18)):P0}, leader 27 or more {Share(young, a => 1961 - a.members[0].birthYear >= 27):P0}");
		Check(Share(groups, a => Span(a) >= 10) < .25f && Share(young, a => Span(a) >= 10) < .08f, "bandmates are about one age");
		Check(Share(young, a => 1961 - a.members[0].birthYear >= 27) < .02f, "young groups are young");
		Check(early.All(a => a.members.All(m => 1961 - m.birthYear >= 14)), "nobody is a child");

		var mixed = early.Concat(late).Where(a => a.type == ArtistType.VocalGroup && a.members.Any(m => m.isMale) && a.members.Any(m => !m.isMale)).ToList();
		float led = Share(mixed, a => a.members.Any(m => m.isLeadVocalist && !m.isMale));
		GD.Print($"  mixed vocal groups a woman leads: {led:P0} of {mixed.Count}");
		Check(led is > .4f and < .7f && mixed.All(a => a.members.Count(m => m.isLeadVocalist) == 1), "women lead about half of the mixed vocal groups, one lead each");

		if (!PeriodArtistTypeMix.WomenEnabled) return;
		foreach (var (genre, low, high) in new[] { (Genre.Country, .08f, .22f), (Genre.Jazz, .08f, .30f), (Genre.LatinPop, .03f, .18f) })
			foreach (int year in new[] { 1960, 1963, 1966 }) {
				float[] p = LocalTypeMix.Chart(genre, year);
				GD.Print($"  {genre} {year}: women {p[1] / (p[0] + p[1]):P0} of soloists, {p[1]:P0} of acts");
				Check(p[1] / (p[0] + p[1]) >= low && p[1] / (p[0] + p[1]) <= high, $"{genre} {year}: the soloists' split is near the source");
			}
	}

	private static void Report(string title, IReadOnlyList<SimulatedArtist> acts) {
		GD.Print($"{title}: {acts.Count} acts");
		foreach (ArtistType type in new[] { ArtistType.Duo, ArtistType.VocalGroup, ArtistType.Band }) {
			var of = acts.Where(a => a.type == type).ToList();
			if (of.Count == 0) continue;
			float P(Func<SimulatedArtist, bool> f) => 100f * of.Count(f) / of.Count;
			GD.Print($"  {type}: {of.Count}; men {P(a => a.members.All(m => m.isMale)):F0}%, women {P(a => a.members.All(m => !m.isMale)):F0}%, " +
				$"both {P(a => a.members.Select(m => m.isMale).Distinct().Count() > 1):F0}%");
			if (type == ArtistType.Duo) continue;
			foreach (var g in of.GroupBy(a => a.primaryGenre).OrderByDescending(g => g.Count()).Take(12))
				GD.Print($"    {g.Key} ({g.Count()}): " + string.Join(", ", g.GroupBy(a => a.members.Count).OrderBy(x => x.Key).Select(x => $"{x.Key}: {100f * x.Count() / g.Count():F0}%")) +
					$"  e.g. {string.Join("; ", g.Take(4).Select(a => a.stageName))}");
		}
	}
}
