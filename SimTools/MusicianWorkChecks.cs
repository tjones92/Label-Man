using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// LiveTouringDirective.md Phase 1 short checks (§9): work lands the day it is done, signing doesn't slow anyone,
/// nothing counts twice against January, rust comes and goes, tightness belongs to the line-up.
///   --path . SimTools/MusicianWorkChecks.tscn -- --default-simulation-profile --seed=1001
/// Prints MUSICIAN_WORK_CHECKS_PASS / _FAIL.
/// </summary>
public partial class MusicianWorkChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			Check(BandLife.MusicianWork && BandLife.GrowthEnabled, "The default profile turns musician work on");
			Check(!BandLife.AiLiveGrowth && !BandLife.AiLineUpTightness, "The AI switches ship off");
			Check(desk.FoundLabel("Work Checks", "detroit", FoundingArchetype.ExMusician, out var message), "Found: " + message);
			desk.Label.cashReserves = 5000f;
			int year = clock.CurrentDate.year;

			var bands = ArtistManager.Instance.GetAllArtists()
				.Where(a => a.isActive && string.IsNullOrEmpty(a.labelId)
					&& BandLifeService.IsClubFamilyGenre(a.primaryGenre) && a.members.Count(m => m.isActive && m.lifeState == MemberLifeState.Active) >= 4)
				.OrderBy(a => a.artistId, StringComparer.Ordinal).Take(2).ToList();
			Check(bands.Count == 2, "Two working club bands to sign");
			var act = bands[0];
			foreach (var a in bands) {
				desk.Label.SignArtist(a, year, desk.Label.GenerateTermSheet(a, year));
				ArtistManager.Instance.SignArtist(a, desk.Label.labelId, year);
			}

			// ---- the signing fault: four weeks signed with nothing booked ----
			var people = act.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToList();
			foreach (var m in people) MemberGrowthService.Prepare(m, act, year);
			var before = people.ToDictionary(m => m.personId, m => (m.effectiveHours, m.stageHours, m.instrumentalSkill, m.stagePresence));
			for (int i = 0; i < 29; i++) clock.EndDay();
			foreach (var m in people.Where(m => m.lifeState == MemberLifeState.Active)) {
				float room = m.hoursByKind[(int)WorkKind.ClubSet], rehearsal = m.hoursByKind[(int)WorkKind.Rehearsal];
				Check(room >= MemberGrowthService.ClubRoomHours / 52f * 3.9f && rehearsal > 0f,
					$"{m.firstName}: {room:F0} club hours and {rehearsal:F0} of rehearsal in four weeks signed");
				Check(m.effectiveHours > before[m.personId].effectiveHours && m.stagePresence >= before[m.personId].stagePresence
					&& m.liveCovered > 0.07f && m.liveCovered < 0.09f, $"{m.firstName}: learned day by day, {m.liveCovered:P0} of the year counted off January");
			}
			Check(people.All(m => m.handRust == 0f), "A working band does not rust");
			Check(act.playedTogether is { Count: > 0 }, "The act has time played together on the books");

			// ---- the same work however it is divided ----
			Musician Twin() {
				var m = JsonSerializer.Deserialize<Musician>(JsonSerializer.Serialize(people[0], new JsonSerializerOptions { IncludeFields = true }),
					new JsonSerializerOptions { IncludeFields = true });
				return m;
			}
			Musician whole = Twin(), pieces = Twin();
			Check(whole.effectiveHours == people[0].effectiveHours && whole.ceilingStage == people[0].ceilingStage, "Work survives a save round trip");
			var solo = new SimulatedArtist { artistId = "check_solo", members = new List<Musician> { whole } };
			MusicianWorkService.Credit(solo, solo.members, WorkKind.ClubSet, 40f, year);
			var other = new SimulatedArtist { artistId = "check_solo2", members = new List<Musician> { pieces } };
			for (int i = 0; i < 40; i++) MusicianWorkService.Credit(other, other.members, WorkKind.ClubSet, 1f, year);
			Check(Math.Abs(whole.effectiveHours - pieces.effectiveHours) < .01f && Math.Abs(whole.instrumentalSkill - pieces.instrumentalSkill) < .0001f,
				"Forty hours at once and forty single hours end the same");

			// ---- kinds of work ----
			Musician club = Twin(), package = Twin();
			var c = new SimulatedArtist { artistId = "check_club", members = new List<Musician> { club } };
			var p = new SimulatedArtist { artistId = "check_pkg", members = new List<Musician> { package } };
			MusicianWorkService.Credit(c, c.members, WorkKind.ClubSet, 180f, year);
			MusicianWorkService.Credit(p, p.members, WorkKind.OneNighter, 60f, year);
			Check(club.effectiveHours > package.effectiveHours, "Club nights teach more playing than one-nighters");
			Check((package.stageHours - people[0].stageHours) / 60f > (club.stageHours - people[0].stageHours) / 180f, "A one-nighter teaches more stagecraft an hour");
			Check(club.instrumentalSkill <= Math.Max(club.ceilingInstrumental, club.formationInstrumental) + .0001f
				&& club.stagePresence <= Math.Max(club.ceilingStage, club.formationStage) + .0001f, "Nobody passes a ceiling");

			// ---- rust ----
			Musician idle = Twin();
			for (int d = 0; d < 14; d++) MusicianWorkService.EndDay(idle);
			Check(idle.handRust == 0f, "Two weeks off does nothing");
			for (int d = 14; d < 182; d++) MusicianWorkService.EndDay(idle);
			float audible = MusicianWorkService.HandPenalty(idle), rust = idle.handRust, learned = idle.instrumentalSkill;
			Check(audible > .02f && audible <= MusicianWorkService.RustGreenCost, $"Six months off is audible ({audible:F3} off tonight)");
			for (int d = 0; d < 10; d++) { idle.dayPlayHours = 2f; MusicianWorkService.EndDay(idle); }
			Check(idle.handRust < rust * .25f && idle.instrumentalSkill == learned, "Twenty hours of work mostly repairs it, and nothing learned was lost");

			// ---- time off rusts a signed act through the desk's own days ----
			var resting = bands[1];
			desk.GiveTimeOffForChecks(resting, 12);
			for (int i = 0; i < 70; i++) clock.EndDay();
			var restingPeople = resting.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToList();
			Check(restingPeople.Count > 0 && restingPeople.All(m => m.handRust > 0f), "Ten weeks sent home: they've got rusty");

			// ---- tightness belongs to the line-up ----
			float tight = MusicianWorkService.Tightness(act);
			var active = act.members.Where(m => m.isActive).ToList();
			Musician leaver = active.FirstOrDefault(m => m.primaryRole == MusicianRole.Drums) ?? active[^1];
			Musician stranger = Twin(); stranger.personId = "check_new_drummer"; stranger.primaryRole = leaver.primaryRole; stranger.joinedYear = year;
			leaver.isActive = false; act.members.Add(stranger);
			float broken = MusicianWorkService.Tightness(act);
			Check(broken < tight - .02f, $"A new player breaks his pairs: {tight:F2} -> {broken:F2}");
			leaver.isActive = true; stranger.isActive = false;
			Check(Math.Abs(MusicianWorkService.Tightness(act) - tight) < .001f, "The old line-up still has its time together");

			// ---- a dated set as it is played ----
			float played = people[0].hoursByKind[(int)WorkKind.ClubSet], hours = people[0].effectiveHours;
			MusicianWorkService.CreditSet(act, people.Select(m => m.personId).ToList(), 2f, false, LocalSceneRoomService.Day(clock.CurrentDate), year);
			Check(people[0].hoursByKind[(int)WorkKind.ClubSet] == played + 2f && people[0].effectiveHours > hours, "A set played tonight teaches tonight");

			// ---- the save keeps the time played together ----
			var fields = new JsonSerializerOptions { IncludeFields = true };
			var loaded = JsonSerializer.Deserialize<List<LineUpPair>>(JsonSerializer.Serialize(act.playedTogether, fields), fields);
			Check(loaded.Count == act.playedTogether.Count && loaded[0].hours == act.playedTogether[0].hours, "Pair history survives a save");

			// ---- hearing them again ----
			ScoutingObservation Heard(int day, float playing) => new() { Id = "h" + day, EventId = "h" + day, Kind = ScoutingEvidenceKind.Performance,
				OccurredDay = day, Coverage = 1f, PersonIds = new() { "a" },
				Interpretation = new ScenePerformanceSnapshot { Execution = playing, Communication = .5f } };
			var dossier = new ScoutingDossier { ArtistId = "check", Observations = new() { Heard(10, .40f) } };
			Check(PlayerDesk.SinceLastHeard(dossier) == null, "One hearing compares with nothing");
			dossier.Observations.Add(Heard(120, .65f));
			string since = PlayerDesk.SinceLastHeard(dossier);
			Check(since != null && since.Contains("surer"), "Two hearings: " + since);
			dossier.Observations[1] = Heard(120, .44f);
			Check(PlayerDesk.SinceLastHeard(dossier).Contains("about the same"), "A small difference is about the same");

			// ---- AI acts: fifty-two weekly shares come to one January pass ----
			var sample = ArtistManager.Instance.GetAllArtists().First(a => a.isActive && string.IsNullOrEmpty(a.labelId)
				&& a.prospectMarketStatus == ProspectMarketStatus.Seeking && a.members.Any(m => m.isActive));
			BandLife.Switches saved = BandLife.CaptureSwitches();
			BandLife.RestoreSwitches(new BandLife.Switches(true, true, false, LineupChurnScope.World, true, true, false, true, true,
				continuousStrain: true, aiGrowth: true));
			try {
				List<Musician> Copies() => sample.members.Where(m => m.isActive).Select(m => {
					var json = new JsonSerializerOptions { IncludeFields = true };
					var copy = JsonSerializer.Deserialize<Musician>(JsonSerializer.Serialize(m, json), json);
					MemberGrowthService.Prepare(copy, sample, year);
					copy.liveYear = 0; copy.liveCovered = 0f; copy.lifeState = MemberLifeState.Active;
					return copy;
				}).ToList();
				var weeklyPeople = Copies(); var januaryPeople = Copies();
				for (int w = 0; w < 52; w++) {
					MemberGrowthService.OnActWeek(sample, weeklyPeople, .45f, 0, year);
					MemberGrowthService.EndPass(weekly: true);
				}
				var live = weeklyPeople.Select(m => (m.effectiveHours, m.stageHours)).ToList();
				MemberGrowthService.OnActYear(sample, januaryPeople, .45f, 0, year);
				MemberGrowthService.EndPass();
				Check(live.Zip(januaryPeople).All(p => Math.Abs(p.First.effectiveHours - p.Second.effectiveHours) < .5f
					&& Math.Abs(p.First.stageHours - p.Second.stageHours) < .5f), $"52 weekly shares equal one year ({live[0].effectiveHours:F1} vs {januaryPeople[0].effectiveHours:F1} h)");
				float had = weeklyPeople[0].effectiveHours;
				MemberGrowthService.OnActYear(sample, weeklyPeople, .45f, 0, year);
				MemberGrowthService.EndPass();
				Check(Math.Abs(weeklyPeople[0].effectiveHours - had) < .5f, "January does not count the credited weeks again");
			} finally {
				BandLife.RestoreSwitches(saved);
			}

			RehearsalRoomChecks(desk, clock, act, year);

			GD.Print($"MUSICIAN_WORK_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PrintErr("MUSICIAN_WORK_CHECKS_FAIL: " + e);
			GetTree().Quit(3);
		}
	}

	// ---- Phase 2: the rehearsal room -----------------------------------------------------------------------------------
	private void RehearsalRoomChecks(PlayerDesk desk, TimeManager clock, SimulatedArtist act, int year) {
		Check(BandLife.RehearsalRoom && !BandLife.WriterGrowth, "The profile opens the rehearsal room; writer growth ships off");
		desk.Label.cashReserves = 5000f;
		var people = act.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToList();
		Check(RehearsalRoomRules.Diligence(.2f) < .5f && RehearsalRoomRules.Diligence(.8f) > 1.3f, "Sloppy bands rehearse far less than driven ones");

		Musician pupil = people[0];
		pupil.ego = 0f;
		RehearsalRoomRules.EnsureReading(pupil, year);
		float read = pupil.sightReading, cash = desk.Label.cashReserves;
		Check(desk.PayTeacher(act, pupil, LessonSubject.Reading, out var message), "A teacher: " + message);
		Check(desk.Label.cashReserves < cash && !desk.PayTeacher(act, pupil, LessonSubject.Reading, out _), "Paid once, one course at a time");

		Musician caller = people[1];
		caller.technicalSkill = .3f;   // technical is re-derived from the formation value on each work day
		Check(!desk.SetSessionWork(act, caller, true, out message), "No session calls yet: " + message);
		caller.technicalSkill = caller.formationTechnical = .8f; caller.sightReading = .6f; caller.ceilingReading = 0f;
		Check(desk.SetSessionWork(act, caller, true, out message), "Session work: " + message);
		float studio = caller.studioHours;

		cash = desk.Label.cashReserves;
		float rehearsed = people[2].hoursByKind[(int)WorkKind.Rehearsal];
		Check(desk.BookRehearsalWeek(act, RehearsalFocus.TightenSet, out message), "A rehearsal week: " + message);
		Check(desk.Label.cashReserves < cash, "The room is paid for");
		for (int i = 0; i < 8; i++) clock.EndDay();
		float week = people[2].hoursByKind[(int)WorkKind.Rehearsal] - rehearsed;
		Check(week > MusicianWorkService.RehearsalWeekHours * 2f, $"The paid week is far more rehearsal than the usual one ({week:F1} h)");
		for (int i = 0; i < 50; i++) clock.EndDay();
		if (pupil.lifeState == MemberLifeState.Active)
			Check(pupil.sightReading > read && pupil.sightReading <= pupil.ceilingReading + .0001f, $"Reading is learned: {read:F2} -> {pupil.sightReading:F2}");
		if (caller.lifeState == MemberLifeState.Active)
			Check(caller.hoursByKind[(int)WorkKind.SessionWork] >= 9f && caller.studioHours > studio && caller.sightReading > .6f, $"Session work teaches {caller.firstName} reading and the studio");

		// tiredness and the voice
		Musician singer = people.FirstOrDefault(RehearsalRoomRules.Sings) ?? people[0];
		singer.tiredness = .9f; singer.dawnTiredness = .9f;
		Check(MusicianWorkService.TiredFactor(singer) == RehearsalRoomRules.SpentLearning && RehearsalRoomRules.TiredPenalty(singer) > .05f,
			"Spent players learn almost nothing and play worse");
		singer.voiceWear = .7f;
		Check(RehearsalRoomRules.HoarsePenalty(singer) > .05f && desk.ConditionNotes(act).Any(l => l.Contains("hoarse")), "A tired voice is heard, in words");
		Check(desk.SendHome(act, 2, out message), "Sent home: " + message);
		Check(!desk.BookRehearsalWeek(act, RehearsalFocus.Harmonies, out _), "No rehearsal for an act sent home");
		for (int i = 0; i < 10; i++) clock.EndDay();
		Check(singer.tiredness < .5f && singer.voiceWear < .4f, $"Ten days at home: tiredness {singer.tiredness:F2}, voice {singer.voiceWear:F2}");

		// a loud room
		var loud = people.FirstOrDefault(RehearsalRoomRules.Sings) ?? people[0];
		int day = LocalSceneRoomService.Day(clock.CurrentDate);
		var ids = new List<string> { loud.personId };
		loud.voiceWear = 0f;
		MusicianWorkService.CreditSet(act, ids, 3f, false, day, year);
		float quiet = loud.voiceWear;
		loud.voiceWear = 0f;
		MusicianWorkService.CreditSet(act, ids, 3f, false, day, year, loudRoom: true);
		Check(!RehearsalRoomRules.Sings(loud) || loud.voiceWear > quiet * 1.3f, $"A loud room wears the voice more: {quiet:F3} against {loud.voiceWear:F3}");

		// what you've heard: the booker
		Check(PlayerDesk.BookerSays((2, 20, 1.4f), null) == null, "Two nights is too few for a booker to judge");
		var then = new ActRemark { Sets = 4, Arrivals = 20, Stayed = 2.0f };
		Check(PlayerDesk.BookerSays((4, 20, 2.0f), null).StartsWith("They do all right"), "A booker's first word");
		Check(PlayerDesk.BookerSays((8, 60, 5.0f), then) == "They used to thin my room out. Now people stay.", "He notices they hold the room now");
		Check(PlayerDesk.BookerSays((5, 25, 2.5f), then) == null, "Nothing new after one more night");

		// what you've heard: a date with breakdowns and a hired producer
		Musician breaker = people[1], producer = ArtistManager.Instance.GetAllArtists().SelectMany(a => a.members)
			.First(m => m.isActive && !act.members.Contains(m) && ArtistManager.Instance.GetMusician(m.personId) != null);
		PlayerDesk.SessionTake Take(int n, bool broke) => new() { Number = n, Incomplete = broke, FaultPersonId = broke ? breaker.personId : null };
		var cut = new PlayerDesk.SessionCut { Choice = new PlayerDesk.MaterialChoice { Title = "Check Song" } };
		cut.Takes.AddRange(new[] { Take(1, true), Take(2, true), Take(3, false) });
		var date = new PlayerDesk.PendingSession { ArtistId = act.artistId, SessionId = "check", ParticipantIds = people.Select(m => m.personId).ToList() };
		date.Cuts.Add(cut);
		date.Hires.Add(new StudioSessionHire { Kind = StudioHireKind.Producer, PersonId = producer.personId, Name = producer.FullName, Skill = .8f });
		desk.StudioDateRemarks(date);
		var said = desk.RemarksFor(act.artistId);
		var takes = said.FirstOrDefault(r => r.Source == RemarkSource.Takes);
		Check(takes != null && takes.Text.Contains("3 takes") && takes.Text.Contains("2 broke down") && takes.Text.Contains(breaker.firstName), "The takes: " + takes?.Text);
		var opinion = said.FirstOrDefault(r => r.Source == RemarkSource.Producer);
		Check(opinion != null && opinion.From == producer.FullName, "The producer: " + opinion?.Text);

		// writers who improve
		BandLife.Switches saved = BandLife.CaptureSwitches();
		BandLife.RestoreSwitches(new BandLife.Switches(true, true, false, LineupChurnScope.World, true, true, false, true, true,
			continuousStrain: true, writers: true));
		try {
			Musician writer = people[2];
			writer.ceilingWriting = 0f; writer.birthYear = year - 19;
			MemberGrowthService.RestoreWriterCentre(0f);
			float craft = writer.creativity;
			for (int i = 0; i < 40; i++) MemberGrowthService.WriterLesson(writer, 1f, year);
			Check(writer.creativity >= craft && writer.creativity <= writer.ceilingWriting + .0001f,
				$"Forty songs teach: {craft:F3} -> {writer.creativity:F3}, ceiling {writer.ceilingWriting:F3}");
			Musician other = people[0];
			other.ceilingWriting = 0f; other.writerLessons = 0f; other.writerGain = 0f;
			float idle = other.creativity, learned = writer.creativity;
			MemberGrowthService.RecentreWriters(new List<(Musician, float)> { (writer, 1f), (other, 1f) }, year);
			Check(other.creativity <= idle && writer.creativity <= learned && writer.writerGain + other.writerGain < .002f,
				$"The average is held: the learner nets {writer.writerGain:+0.000;-0.000}, the other {other.writerGain:+0.000;-0.000}");
		} finally {
			BandLife.RestoreSwitches(saved);
		}
	}
}
