using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// All-women vocal groups: how many the opening world holds, what they are called, and that rolling them leaves every
/// other draw where it was.
///   --path . SimTools/GirlGroupChecks.tscn -- --seed=1001 --default-simulation-profile --enable-genre-market-v2 --enable-artist-population-lifecycle
/// </summary>
public partial class GirlGroupChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			Report(ArtistManager.Instance.GetAllArtists().ToList());

			const int Count = 6000;
			ArtistManager.AuditGirlGroups = false;
			var off = ArtistManager.GenerateRuntimeArtistsForProbe(1962, 1001, Count);
			ArtistManager.AuditGirlGroups = true;
			var on = ArtistManager.GenerateRuntimeArtistsForProbe(1962, 1001, Count);

			// Everything the population stream decides, apart from the sex this roll overrides.
			static string Shape(SimulatedArtist a) => $"{a.type}|{a.primaryGenre}|{a.secondaryGenre}|{a.homeRegion}|" +
				string.Join(",", a.members.Select(m => $"{m.birthYear}:{m.primaryRole}:{m.isLeadVocalist}:{m.technicalSkill:R}:{m.stagePresence:R}:{m.ego:R}"));
			// A new girl group may differ in size (GroupComposition), so only its place in the stream is compared.
			static string Place(SimulatedArtist a) => $"{a.type}|{a.primaryGenre}|{a.secondaryGenre}|{a.homeRegion}|{a.members[0].personId}|{a.members[0].birthYear}|{a.members[0].creativity:R}";
			int moved = Enumerable.Range(0, Count).Count(i => Place(off[i]) != Place(on[i]) ||
				!ArtistManager.IsAllWomanGroup(on[i]) && Shape(off[i]) != Shape(on[i]));
			Check(moved == 0, $"the roll moves no other draw ({moved} of {Count} acts differ)");
			Check(Enumerable.Range(0, Count).All(i => ArtistManager.IsAllWomanGroup(on[i]) ||
				on[i].members.Select(m => m.isMale).SequenceEqual(off[i].members.Select(m => m.isMale))),
				"every other act keeps its men and women");

			foreach (Genre g in new[] { Genre.TeenPop, Genre.Soul, Genre.RnB, Genre.DooWop }) {
				var groups = on.Where(a => a.type == ArtistType.VocalGroup && a.primaryGenre == g).ToList();
				float share = groups.Count(ArtistManager.IsAllWomanGroup) / (float)Math.Max(1, groups.Count);
				Check(groups.Count < 60 || Math.Abs(share - ArtistManager.AllWomanGroupShare(g, 1962)) < .1f,
					$"{g}: {share:P0} of {groups.Count} vocal groups are all women");
			}

			GD.Print($"GirlGroupChecks: {checks} checks passed");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PrintErr(e.ToString());
			GetTree().Quit(1);
		}
	}

	private void Report(List<SimulatedArtist> world) {
		var vocal = world.Where(a => a.type == ArtistType.VocalGroup).ToList();
		var girls = vocal.Where(ArtistManager.IsAllWomanGroup).ToList();
		var threePlus = world.Where(a => a.members.Count >= 3).ToList();
		GD.Print($"opening world: {world.Count} acts, {threePlus.Count} with three or more members, " +
			$"{vocal.Count} vocal groups, {girls.Count} all women ({girls.Count / (float)Math.Max(1, vocal.Count):P1})");
		foreach (var g in vocal.GroupBy(a => a.primaryGenre).OrderByDescending(g => g.Count()))
			GD.Print($"  {g.Key}: {g.Count(ArtistManager.IsAllWomanGroup)} of {g.Count()}");
		foreach (var g in vocal.GroupBy(a => a.cohort).OrderBy(g => g.Key))
			GD.Print($"  {g.Key}: {g.Count(ArtistManager.IsAllWomanGroup)} of {g.Count()}");
		int numbered = girls.Count(a => System.Text.RegularExpressions.Regex.IsMatch(a.stageName, @"\s(II|III|IV|V|VI|VII|VIII|IX|X|\d+)$"));
		GD.Print($"  girl-group names: {girls.Select(a => a.stageName).Distinct().Count()} distinct of {girls.Count}, {numbered} numbered");
		GD.Print("  " + string.Join("; ", girls.Take(30).Select(a => a.stageName)));
		Check(girls.Count >= vocal.Count * .05f && girls.Count <= vocal.Count * .3f, "the opening world has a sensible number of all-women groups");
	}
}
