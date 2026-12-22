using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Instincts in the fog (SigningExperienceAudit §3.6, inner-life §7): the player hears the music with the Ear and the
/// room with the Street. Checks that
///   - the instinct is the main part of the fog: over every set on today's bills in every scene town, heard by many
///     labels' blind spots in their own rooms, a read lands in the wrong word band far more often at 1 than at 5;
///   - a hired listener (ability, not instinct) reads exactly as before;
///   - a set heard at the desk is read at the instincts held that night (Ear for voice, playing, material; Street for
///     stage presence), and raising an instinct afterwards never rewrites what was heard;
///   - per heard set and axis, a higher instinct is never further off, the error keeps its direction (the blind spot
///     shrinks, it doesn't move), and the Ear never touches the stage read nor the Street the music.
///   --path . SimTools/FogInstinctChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle [--set-city=detroit]
/// Add --measure-upgrades to compare adjacent ranks over the first week's booked live sets, with fresh, full-set reads.
/// Add --measure-two-sets to compare the first two nights booked for the same unsigned act.
/// Prints FOG_INSTINCT_CHECKS_PASS / _FAIL.
/// </summary>
public partial class FogInstinctChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }
	private static string Key(ScenePerformanceSnapshot s) => $"{s.Vocals:R}|{s.Execution:R}|{s.Material:R}|{s.Communication:R}";

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			for (int s = 1; s < 6; s++) Check(PlayerDesk.InstinctNoise(s + 1) < PlayerDesk.InstinctNoise(s), $"The fog narrows from {s} to {s + 1}");

			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			if (OS.GetCmdlineUserArgs().Contains("--measure-two-sets")) {
				MeasureTwoSets(clock.CurrentDate);
				GD.Print("EAR_TWO_SET_MEASUREMENTS_DONE");
				GetTree().Quit(0);
				return;
			}
			if (OS.GetCmdlineUserArgs().Contains("--measure-upgrades")) {
				MeasureUpgrades(clock.CurrentDate);
				GD.Print("INSTINCT_UPGRADE_MEASUREMENTS_DONE");
				GetTree().Quit(0);
				return;
			}
			string city = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--set-city="))?.Substring("--set-city=".Length) ?? "nashville";
			Check(desk.FoundLabel("Fog Instinct Checks", city, out string message), message);
			desk.DismissLienMorning();
			// A new label wakes worn, which fogs the Ear on its own. Sleep it off so only the instincts are measured.
			clock.EndDay();
			Check(desk.FatigueState == LabelManFatigueState.Fresh, "Rested after a quiet night");
			var profileNow = desk.BaseInstinctProfile;
			// Heard at Ear 2, Street 5: different on purpose, so a crossed wire shows.
			profileNow.TheEar = 2; profileNow.TheStreet = 5;
			var bills = LocalSceneRoomService.Calendar(city, clock.CurrentDate)
				.Where(b => b.Status == SceneBillStatus.Scheduled).OrderBy(b => b.StartHour).ToList();
			var heard = new List<(ScenePerformanceSnapshot live, string eventId, string artistId)>();
			foreach (var bill in bills) foreach (var slot in bill.Appearances.Where(a => a.EndHour <= clock.HardStopHour).OrderBy(a => a.StartHour)) {
				if (heard.Count >= 6 || slot.StartHour < clock.CurrentHour) continue;
				clock.RestoreClock(LocalSceneRoomService.Date(bill.Day), slot.StartHour);
				string eventId = ScenePerformanceService.EventId(bill, slot);
				if (desk.ListenSceneAppearance(bill.Id, eventId, out message)) heard.Add((LocalSceneRoomService.Bill(bill.Id)?.Appearances.FirstOrDefault(a => ScenePerformanceService.EventId(bill, a) == eventId)?.Performance, eventId, slot.ArtistId));
			}
			Check(heard.Count >= 2 && heard.All(h => h.live != null), $"Heard {heard.Count} sets on the first day in {city}, each with its performance");

			string labelId = desk.Label.labelId;
			int samples = 0, moved = 0;
			foreach (var (live, eventId, artistId) in heard) {
				var obs = desk.ScoutingDossiers.First(d => d.ArtistId == artistId).Observations
					.Last(o => o.Kind == ScoutingEvidenceKind.Performance && o.EventId == eventId);
				var room = SceneRoomCatalog.Get(obs.RoomId).Kind;
				ScenePerformanceSnapshot At(int ear, int street) => ScenePerformanceService.InterpretAt(live, labelId,
					PlayerDesk.InstinctNoise(ear), PlayerDesk.InstinctNoise(street), obs.Coverage, room);
				Check(Key(obs.Interpretation) == Key(At(2, 5)), $"{obs.ArtistName}: heard at Ear 2 for the music and Street 5 for the room");
				float a = .5f, n = .08f + .20f * (1 - a);
				Check(Key(ScenePerformanceService.Interpret(live, labelId, a, obs.Coverage, room)) ==
					Key(ScenePerformanceService.InterpretAt(live, labelId, n, n, obs.Coverage, room)), $"{obs.ArtistName}: a hired listener reads exactly as before");

				// Raising the instincts after the night doesn't rewrite the notes.
				string before = Key(obs.Interpretation);
				profileNow.TheEar = 5; profileNow.TheStreet = 1;
				desk.BuildSetScene(artistId); desk.ScoutingPlayerNotes(artistId);
				var again = desk.ScoutingDossiers.First(d => d.ArtistId == artistId).Observations.Last(o => o.EventId == eventId);
				Check(Key(again.Interpretation) == before, $"{obs.ArtistName}: a later instinct leaves what was heard alone");
				profileNow.TheEar = 2; profileNow.TheStreet = 5;

				var axes = new (string name, Func<ScenePerformanceSnapshot, float?> get, bool street)[] {
					("vocals", s => s.Vocals, false), ("playing", s => s.Execution, false), ("material", s => s.Material, false), ("stage", s => s.Communication, true) };
				foreach (var (name, get, street) in axes) {
					if (get(live) is not float truth) continue;
					for (int s = 1; s <= 5; s++) {
						float lo = get(street ? At(3, s) : At(s, 3)).Value, hi = get(street ? At(3, s + 1) : At(s + 1, 3)).Value;
						Check(Math.Abs(hi - truth) <= Math.Abs(lo - truth) + 1e-6f, $"{obs.ArtistName} {name}: {s + 1} is no further off than {s}");
						if (Math.Abs(hi - truth) > 1e-4f && hi > 0 && hi < 1) Check(Math.Sign(hi - truth) == Math.Sign(lo - truth), $"{obs.ArtistName} {name}: the error keeps its direction from {s} to {s + 1}");
						samples++; if (Math.Abs(hi - lo) > 1e-6f) moved++;
						// The other instinct is inert on this axis.
						float other = get(street ? At(1, s) : At(s, 1)).Value, other5 = get(street ? At(5, s) : At(s, 5)).Value;
						Check(other == other5, $"{obs.ArtistName} {name}: the {(street ? "Ear" : "Street")} doesn't move it");
					}
					GD.Print($"  {obs.ArtistName} {name}: true {truth:0.000}; read at 1..5 " +
						string.Join(" ", Enumerable.Range(1, 5).Select(s => get(street ? At(3, s) : At(s, 3)).Value.ToString("0.000"))));
				}
			}
			Check(moved > samples / 2, $"An instinct point moves most reads ({moved} of {samples})");

			// The whole first day across the map: every performance as it would be resolved, read at full coverage in its
			// own room by 24 different blind spots (the bias is keyed per label and axis).
			int Band(float v) => v >= ScoutingImpressionPhrases.High ? 2 : v >= ScoutingImpressionPhrases.Middle ? 1 : 0;
			var lives = new List<(ScenePerformanceSnapshot live, SceneRoomKind room)>();
			foreach (var place in ScenePlaceRegistry.All) foreach (var bill in LocalSceneRoomService.Calendar(place.Id, clock.CurrentDate))
				foreach (var slot in bill.Appearances) {
					var artist = ArtistManager.Instance.GetArtist(slot.ArtistId); var kind = SceneRoomCatalog.Get(bill.RoomId)?.Kind;
					if (artist != null && kind.HasValue) lives.Add((ScenePerformanceService.Resolve(bill, slot, artist), kind.Value));
				}
			Check(lives.Count >= 200, $"{lives.Count} performances on today's bills across the scene towns");
			var observers = Enumerable.Range(0, 24).Select(i => $"fog-observer-{i}").ToArray();
			var music = new double[7]; var stage = new double[7]; var musicErr = new double[7];
			for (int s = 1; s <= 6; s++) {
				int mw = 0, mn = 0, sw = 0, sn = 0; double me = 0;
				foreach (var (live, room) in lives) foreach (string who in observers) {
					var read = ScenePerformanceService.InterpretAt(live, who, PlayerDesk.InstinctNoise(s), PlayerDesk.InstinctNoise(s), 1, room);
					foreach (var (t, r) in new[] { (live.Vocals, read.Vocals), (live.Execution, read.Execution), (live.Material, read.Material) })
						if (t is float tv && r is float rv) { mn++; me += Math.Abs(rv - tv); if (Band(rv) != Band(tv)) mw++; }
					sn++; if (Band(read.Communication) != Band(live.Communication)) sw++;
				}
				music[s] = (double)mw / mn; stage[s] = (double)sw / sn; musicErr[s] = me / mn;
				GD.Print($"  instinct {s}: music wrong band {music[s]:P0} (mean error {musicErr[s]:0.000}), stage presence wrong band {stage[s]:P0}");
			}
			for (int s = 1; s < 6; s++) Check(music[s + 1] < music[s] && stage[s + 1] < stage[s], $"Fewer wrong bands at {s + 1} than {s}");
			Check(music[1] >= .25 && music[5] <= .10 && music[1] - music[5] >= .2, $"Ear 1 misreads the music often ({music[1]:P0}), Ear 5 rarely ({music[5]:P0})");
			Check(stage[1] - stage[5] >= .2, $"Street 1 misreads the room often ({stage[1]:P0}), Street 5 rarely ({stage[5]:P0})");
			GD.Print($"FOG_INSTINCT_CHECKS_PASS {checks}");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PrintErr("FOG_INSTINCT_CHECKS_FAIL " + e.Message + "\n" + e.StackTrace);
			GetTree().Quit(1);
		}
	}

	private readonly record struct ReadBands(int? Vocals, int Playing, int Material, int Stage, int PreviousOverall, PlayerDesk.EarSetGrade EarVerdict) {
		private static int Band(float value) => value >= ScoutingImpressionPhrases.High ? 2 :
			value >= ScoutingImpressionPhrases.Middle ? 1 : 0;

		public static ReadBands From(ScenePerformanceSnapshot read) {
			float sum = read.Execution + read.Material + read.Communication + (read.Vocals ?? 0f);
			return new(read.Vocals.HasValue ? Band(read.Vocals.Value) : null, Band(read.Execution),
				Band(read.Material), Band(read.Communication), Band(sum / (read.Vocals.HasValue ? 4 : 3)),
				PlayerDesk.GradeSetMusic(read.Vocals, read.Execution, read.Material));
		}
	}

	private sealed class UpgradeCounts {
		public int Changed, Closer, Further, Mixed;

		public void Add(int before, int after, int truth) {
			int change = Compare(before, after, truth);
			Add(before != after, change < 0, change > 0);
		}

		public void Add(bool changed, bool closer, bool further) {
			if (changed) Changed++;
			if (closer && further) Mixed++;
			else if (closer) Closer++;
			else if (further) Further++;
		}

		public static int Compare(int before, int after, int truth) => Math.Abs(after - truth).CompareTo(Math.Abs(before - truth));
	}

	private sealed record BookedSet(ScenePerformanceSnapshot Live, SceneRoomKind Room, string ArtistId, string PlaceId, int Day, int Hour, bool Unsigned);

	private static IEnumerable<BookedSet> BookedSets(GameDate start, int days) {
		int lastDay = LocalSceneRoomService.Day(start) + days - 1;
		var seen = new HashSet<string>();
		foreach (var place in ScenePlaceRegistry.All) {
			foreach (var bill in LocalSceneRoomService.Calendar(place.Id, start).Where(b => b.Day <= lastDay && b.Status == SceneBillStatus.Scheduled)) {
				var room = SceneRoomCatalog.Get(bill.RoomId);
				if (room?.IsPerformance != true) continue;
				foreach (var slot in bill.Appearances) {
					var artist = ArtistManager.Instance.GetArtist(slot.ArtistId);
					if (artist == null) continue;
					var live = ScenePerformanceService.Resolve(bill, slot, artist);
					if (seen.Add(live.Id)) yield return new(live, room.Kind, artist.artistId, room.PlaceId, bill.Day, slot.StartHour,
						string.IsNullOrEmpty(artist.labelId) && artist.lifecycleStatus == ArtistLifecycleStatus.Active);
				}
			}
		}
	}

	private static IEnumerable<string> ObserverKeys() => Enumerable.Range(0, 24).Select(i => $"fog-observer-{i}");

	private static ScenePerformanceSnapshot Hear(BookedSet set, string observer, int ear, int street) =>
		ScenePerformanceService.InterpretAt(set.Live, observer, PlayerDesk.InstinctNoise(ear), PlayerDesk.InstinctNoise(street), 1f, set.Room);

	private void MeasureUpgrades(GameDate start) {
		var shows = BookedSets(start, 7).ToArray();

		const int maxRank = PlayerDesk.InstinctPointCap;
		var observers = ObserverKeys().ToArray();
		int total = shows.Length * observers.Length;
		Check(shows.Length >= 200, $"Measured {shows.Length} unique booked live sets with {observers.Length} observer keys");
		string[] metrics = { "ear-any-music-band", "ear-previous-overall-band", "ear-verdict", "street-stage-band" };
		var counts = new UpgradeCounts[maxRank - 1, metrics.Length];
		for (int rank = 0; rank < maxRank - 1; rank++)
			for (int read = 0; read < counts.GetLength(1); read++) counts[rank, read] = new();

		foreach (var show in shows) foreach (string who in observers) {
			var truth = ReadBands.From(show.Live);
			ReadBands At(int ear, int street) => ReadBands.From(Hear(show, who, ear, street));
			var before = At(1, 3);
			for (int rank = 1; rank < maxRank; rank++) {
				var after = At(rank + 1, 3);
				int vocal = truth.Vocals.HasValue ? UpgradeCounts.Compare(before.Vocals.Value, after.Vocals.Value, truth.Vocals.Value) : 0;
				int playing = UpgradeCounts.Compare(before.Playing, after.Playing, truth.Playing);
				int material = UpgradeCounts.Compare(before.Material, after.Material, truth.Material);
				counts[rank - 1, 0].Add(before.Vocals != after.Vocals || before.Playing != after.Playing || before.Material != after.Material,
					vocal < 0 || playing < 0 || material < 0, vocal > 0 || playing > 0 || material > 0);
				counts[rank - 1, 1].Add(before.PreviousOverall, after.PreviousOverall, truth.PreviousOverall);
				counts[rank - 1, 2].Add((int)before.EarVerdict, (int)after.EarVerdict, (int)truth.EarVerdict);
				before = after;
			}
			before = At(3, 1);
			for (int rank = 1; rank < maxRank; rank++) {
				var after = At(3, rank + 1);
				counts[rank - 1, 3].Add(before.Stage, after.Stage, truth.Stage);
				before = after;
			}
		}

		for (int rank = 1; rank < maxRank; rank++) for (int read = 0; read < metrics.Length; read++) {
			var c = counts[rank - 1, read];
			GD.Print($"INSTINCT_UPGRADE {metrics[read]} {rank}->{rank + 1} total={total} changed={c.Changed} closer={c.Closer} further={c.Further} mixed={c.Mixed}");
		}
		foreach (int modifier in new[] { -1, 0, 2 }) {
			var odds = Enumerable.Range(1, maxRank).Select(rank => PlayerDesk.CheckOdds(rank + modifier, (int)CheckDifficulty.Challenging));
			GD.Print($"INSTINCT_UPGRADE fixer-challenging modifier={modifier}: {string.Join(" / ", odds.Select(value => $"{value:P1}"))}");
		}
	}

	private static PlayerDesk.EarMove Direction(PlayerDesk.EarAdvice advice) =>
		advice.Move == PlayerDesk.EarMove.Rehearsal ? PlayerDesk.EarMove.Listen : advice.Move;

	private sealed class AdviceCounts {
		public int GradeOnly, DirectionChanged, NewFocus, Rehearsal, Confirmation, AnyNew, RightBefore, RightAfter;

		public void Add(ScenePerformanceSnapshot beforeRead, ScenePerformanceSnapshot afterRead, PlayerDesk.EarAdvice before,
			PlayerDesk.EarAdvice after, PlayerDesk.EarMove reference) {
			if (Direction(PlayerDesk.AdviseOnSet(2, beforeRead)) != Direction(PlayerDesk.AdviseOnSet(2, afterRead))) GradeOnly++;
			bool moved = Direction(before) != Direction(after);
			bool focus = Direction(after) == PlayerDesk.EarMove.Listen && after.Focus != ScoutingQuestion.None && after.Focus != before.Focus;
			bool rehearsal = after.Move == PlayerDesk.EarMove.Rehearsal && before.Move != after.Move;
			bool confirmed = !before.ComparedTwoSets && after.ComparedTwoSets && !moved && Direction(after) != PlayerDesk.EarMove.Listen;
			if (moved) DirectionChanged++;
			if (focus) NewFocus++;
			if (rehearsal) Rehearsal++;
			if (confirmed) Confirmation++;
			if (moved || focus || rehearsal || confirmed) AnyNew++;
			if (Direction(before) == reference) RightBefore++;
			if (Direction(after) == reference) RightAfter++;
		}
	}

	private void MeasureTwoSets(GameDate start) {
		var pairs = BookedSets(start, 14).Where(show => show.Unsigned)
			.GroupBy(show => (show.ArtistId, show.PlaceId))
			.Select(group => group.OrderBy(show => show.Day).ThenBy(show => show.Hour).ThenBy(show => show.Live.Id, StringComparer.Ordinal)
				.GroupBy(show => show.Day).Take(2).Select(day => day.First()).ToArray())
			.Where(pair => pair.Length == 2).ToArray();
		var observers = ObserverKeys().ToArray();
		int total = pairs.Length * observers.Length;
		Check(pairs.Length > 0, $"Measured {pairs.Length} unsigned act-and-town pairs on separate dates with {observers.Length} observer keys");
		foreach (int night in new[] { 1, 2 }) for (int rank = 2; rank < PlayerDesk.InstinctPointCap; rank++) {
			var counts = new AdviceCounts();
			foreach (var pair in pairs) foreach (string observer in observers) {
				var show = pair[night - 1];
				var previous = night == 2 ? pair[0] : null;
				var beforeRead = Hear(show, observer, rank, 3);
				var afterRead = Hear(show, observer, rank + 1, 3);
				var before = PlayerDesk.AdviseOnSet(rank, beforeRead, previous == null ? null : Hear(previous, observer, rank, 3));
				var after = PlayerDesk.AdviseOnSet(rank + 1, afterRead, previous == null ? null : Hear(previous, observer, rank + 1, 3));
				var reference = Direction(PlayerDesk.AdviseOnSet(4, show.Live, previous?.Live));
				counts.Add(beforeRead, afterRead, before, after, reference);
			}
			GD.Print($"EAR_TWO_SET night={night} {rank}->{rank + 1} total={total} gradeOnly={counts.GradeOnly} direction={counts.DirectionChanged} " +
				$"focus={counts.NewFocus} rehearsal={counts.Rehearsal} confirmation={counts.Confirmation} any={counts.AnyNew} " +
				$"rightBefore={counts.RightBefore} rightAfter={counts.RightAfter}");
		}
	}
}
