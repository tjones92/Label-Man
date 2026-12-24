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

			GD.Print($"GroupLineUpChecks: {checks} checks passed");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PrintErr(e.ToString());
			GetTree().Quit(1);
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
