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

			TourChecks(desk, clock, act, year);

			LiveFanChecks(desk, clock, act);

			TourAskChecks(desk, clock, act);

			SupportSlotChecks(desk, clock, act);

			WorkTheTourChecks(desk, clock, act);

			GD.Print($"MUSICIAN_WORK_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PrintErr("MUSICIAN_WORK_CHECKS_FAIL: " + e);
			GetTree().Quit(3);
		}
	}

	// ---- Phase 3: real tours -------------------------------------------------------------------------------------------
	private void TourChecks(PlayerDesk desk, TimeManager clock, SimulatedArtist act, int year) {
		Check(BandLife.RealTours, "The profile turns real tours on");
		Check(TourRules.SongTeaches(0, 0) == 1f && TourRules.SongTeaches(200, 1) < .4f, "A new song teaches, a worn one hardly");
		Check(TourRules.SongTeaches(200, 4 * 365) > TourRules.SongTeaches(200, 1) + .3f, "Revived after four years, it is relearned");
		Check(TourRules.NightFee(3, 1969).Low > TourRules.NightFee(3, 1960).High, "A 1969 fee is never in a 1960 offer");
		var temper = TourRules.Temper(act);
		Check(temper == TourRules.Temper(act), "A manager is the same person each time you ask");

		for (int i = 0; i < 20; i++) clock.EndDay();
		while (desk.OpenTour(act.artistId) != null) clock.EndDay();   // start from an empty diary
		// Followings are kept by American region, so a British draw is moved over.
		if (ScenePlaceRegistry.Get(act.geography.basePlaceId)?.CountryCode != "US") act.geography.basePlaceId = "memphis";
		var people = act.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToList();
		Tour tour = null;
		for (int attempt = 0; attempt < 12 && tour?.Status != TourStatus.Booked; attempt++) {
			foreach (var m in people) { m.tiredness = 0f; m.voiceWear = 0f; }
			tour = desk.OpenTour(act.artistId) ?? desk.MakeOffer(act, LocalSceneRoomService.Day(clock.CurrentDate), TourKind.OneNighters);
			if (attempt == 0) {
				Check(tour.Status == TourStatus.Offered && tour.Dates.Count >= 3, "An offer with dates: " + PlayerDesk.DateSpan(tour));
				Check(tour.Dates.Select(d => d.Day).Distinct().Count() == tour.Dates.Count, "Never two dates on one day");
				Check(tour.Dates.Select(d => d.PlaceId).Distinct().Count() >= 3, "A tour goes to more than one town");
				var away = ArtistManager.Instance.GetAllArtists().First(a => a.isActive && string.IsNullOrEmpty(a.labelId)
					&& ScenePlaceRegistry.Get(a.geography?.basePlaceId)?.CountryCode == "US" && a.members.Any(m => m.isActive && m.lifeState == MemberLifeState.Active));
				var american = desk.MakeOffer(away, LocalSceneRoomService.Day(clock.CurrentDate), TourKind.OneNighters);
				Check(american.Dates.Select(d => d.PlaceId).Distinct().Count() >= 3
					&& american.Dates.All(d => ScenePlaceRegistry.Get(d.PlaceId).CountryCode == "US"), "An American act plays American towns: " + desk.OfferLetter(american));
				Check(TourRules.Miles("indianapolis", "tacoma") > 1000 && TourRules.Miles("indianapolis", "gary") < 200, "Tacoma is not next to Indianapolis");
				Check(desk.OfferLetter(tour).Contains("$"), "The letter: " + desk.OfferLetter(tour));
				Check(desk.SayAboutTour(tour, TourWish.Longer, out var said) && !desk.SayAboutTour(tour, TourWish.Object, out _), "One say: " + said);
			}
			for (int i = 0; i < PlayerDesk.OfferAnswerDays + 1; i++) clock.EndDay();
		}
		Check(tour.Status == TourStatus.Booked, "Their manager answers: " + tour.Answer);

		float wealth = people.Sum(m => m.wealth), hours = people[0].hoursByKind[(int)WorkKind.OneNighter];
		while (LocalSceneRoomService.Day(clock.CurrentDate) <= tour.Dates[0].Day) clock.EndDay();
		int today = LocalSceneRoomService.Day(clock.CurrentDate);
		if (desk.OnTheRoad(act.artistId, today)) {
			Check(!desk.BookRehearsalWeek(act, RehearsalFocus.NewSongs, out var why), "No rehearsal room while they're out: " + why);
			Check(desk.RoadBlock(act.artistId, today) != null, "One body, one place");
		}
		while (LocalSceneRoomService.Day(clock.CurrentDate) <= tour.Dates[^1].Day + 1) clock.EndDay();
		Check(tour.Status == TourStatus.Finished && tour.Dates.All(d => d.Played && d.Crowd > 0), $"All {tour.Dates.Count} dates played");
		Check(people.Sum(m => m.wealth) != wealth, $"The money is theirs: {tour.Take:F0} between them after costs");
		Check(people[0].hoursByKind[(int)WorkKind.OneNighter] > hours, "The road teaches as one-nighters");
		var letters = desk.RemarksFor(act.artistId).Where(r => r.Source == RemarkSource.Road).ToList();
		Check(letters.Count > 0, "A letter home: " + letters.FirstOrDefault()?.Text);

		var json = new JsonSerializerOptions { IncludeFields = true };
		var back = JsonSerializer.Deserialize<Tour>(JsonSerializer.Serialize(tour, json), json);
		Check(back.Dates.Count == tour.Dates.Count && back.Status == tour.Status && back.Dates[^1].Paid == tour.Dates[^1].Paid, "A tour survives a save");
	}

	// ---- live fans (§14) -----------------------------------------------------------------------------------------------
	private void LiveFanChecks(PlayerDesk desk, TimeManager clock, SimulatedArtist act) {
		Check(BandLife.LiveFans, "The profile turns live fans on");
		var region = ChartManager.Instance.GetAllRegions().First(r => r.regionId == "westcoast");
		var friday = new GameDate(1961, 3, 17);
		var hop = LiveAudience.Mix(region, LiveSetting.Hop, Genre.TeenPop, friday, 20);
		var supper = LiveAudience.Mix(region, LiveSetting.SupperRoom, Genre.TeenPop, friday, 20);
		Check(hop.YoungShare > .95f && supper.YoungShare < .15f, $"A hop is young, a supper room isn't ({hop.YoungShare:F2} vs {supper.YoungShare:F2})");
		Check(hop.YoungFit > 0f && LiveAudience.Mix(region, LiveSetting.Hop, Genre.TeenPop, friday, 22).YoungShare > 0f, "Tastes and hours are read");
		double pool = LiveAudience.CircuitPool("memphis"), rate = LiveAudience.WinRate(.6f, 45, false);
		var first = LiveAudience.Won(hop, 200, 0, 0, pool, rate);
		var known = LiveAudience.Won(hop, 200, 0, pool * .95, pool, rate);
		Check(first.Young + first.Adult > 3 * (known.Young + known.Adult), $"A town that knows them has few left to win ({first.Young + first.Adult:F0} vs {known.Young + known.Adult:F0})");
		Check(LiveAudience.WinRate(.8f, 45, false) > 3 * LiveAudience.WinRate(.4f, 45, false), "A good night wins far more than a poor one");
		Check(LiveAudience.WinRate(.6f, 12, true) < .5 * rate, "Twelve minutes on a package wins less");
		Check(LiveAudience.CircuitPool("new_york") > 5 * pool, "New York takes longer to use up than Memphis");

		var fs = MediaAtmosphereService.FollowingFor(act.artistId);
		float Total() => MediaAtmosphereService.FollowingFor(act.artistId) is { } f ? f.Regions.Values.Sum(r => r.YoungTotal() + r.Adult) : 0f;
		Check(fs != null && Total() > 20f, $"The tour left them a following ({Total():F0})");
		for (int i = 0; i < 28; i++) clock.EndDay();
		Check(Total() > 20f, $"A small following is kept ({Total():F0})");

		var today = clock.CurrentDate;
		string home = "seattle";
		var before = desk.LiveTurnout(act, home, LiveSetting.Club, LocalSceneRoomService.Day(today));
		MediaAtmosphereService.WinLiveFans(act, "westcoast", 4000f, 2000f, 500f, today);
		var after = desk.LiveTurnout(act, home, LiveSetting.Club, LocalSceneRoomService.Day(today));
		Check(after.Came > before.Came + 10 && after.Friends > 0, $"Followers in Seattle turn out with friends ({after.Came} and {after.Friends})");
		Check(MediaFollowing.SilenceScale(0f, 5000f) == 1f && MediaFollowing.SilenceScale(5000f, 5000f) == MediaFollowing.SilenceFloor,
			"A working act loses fewer to silence, never none");
	}

	// ---- route, free date, road money (§4.2, §4.6) ----------------------------------------------------------------------
	private void TourAskChecks(PlayerDesk desk, TimeManager clock, SimulatedArtist act) {
		var people = act.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToList();
		desk.Label.cashReserves = 5000f;
		Tour Fresh() {
			while (desk.OpenTour(act.artistId) != null) clock.EndDay();
			foreach (var m in people) { m.tiredness = 0f; m.voiceWear = 0f; }
			return desk.MakeOffer(act, LocalSceneRoomService.Day(clock.CurrentDate), TourKind.OneNighters);
		}
		void Answer(Tour t) { for (int i = 0; i <= PlayerDesk.OfferAnswerDays && t.Status == TourStatus.Offered; i++) clock.EndDay(); }

		bool routed = false, freed = false, lent = false, given = false;
		for (int attempt = 0; attempt < 30 && !(routed && freed && lent && given); attempt++) {
			Tour t = Fresh();
			if (!routed) {
				var towns = desk.RouteChoices(t);
				Check(towns.Count > 0 && !towns.Any(p => t.Dates.Any(d => d.PlaceId == p)), "Towns near the route can be asked for");
				string want = towns[attempt % towns.Count];
				Check(desk.AskRoute(t, want, out var said) && !desk.AskFreeDate(t, t.Dates[0].Day, out _), "One say: " + said);
				Answer(t);
				routed = t.Status == TourStatus.Booked && t.Dates.Any(d => d.PlaceId == want);
				if (routed) Check(t.Answer.Contains(PlayerDesk.TourTown(want)), "The town goes in: " + t.Answer);
			} else if (!freed) {
				int day = t.Dates[1].Day;
				Check(desk.AskFreeDate(t, day, out var said), said);
				Answer(t);
				freed = t.Status == TourStatus.Booked && t.FreeDay == day;
				if (freed) Check(t.Dates.All(d => d.Day != day) && desk.OnTheRoad(act.artistId, day) != t.HomeThatDay, "The day is left open: " + t.Answer);
			} else {
				var help = lent ? RoadHelp.Gift : RoadHelp.Loan;
				float cash = desk.Label.cashReserves;
				Check(desk.HelpWithTour(t, help, out var said) && !desk.HelpWithTour(t, help, out _), said);
				Check(desk.Label.cashReserves == cash, "A promise costs nothing until they go");
				Answer(t);
				if (t.Status != TourStatus.Booked) { Check(t.SupportPaid == 0f, "Nothing paid for a tour turned down"); continue; }
				Check(t.SupportPaid > 0f && t.Support <= t.SupportPaid, "Paid on booking: " + t.Answer);
				float owed = desk.RoadLoanOwed(act.artistId);
				while (t.Status == TourStatus.Booked) clock.EndDay();
				if (help == RoadHelp.Loan) {
					Check(owed >= t.SupportPaid - .01f && desk.RoadLoanOwed(act.artistId) <= owed, $"The loan is on the books ({owed:F0}, then {desk.RoadLoanOwed(act.artistId):F0})");
					lent = true;
				} else { Check(desk.RoadLoanOwed(act.artistId) <= owed, "A gift is never owed"); given = true; }
			}
		}
		// On a tour already booked the money moves at once.
		Tour now = null;
		for (int attempt = 0; attempt < 12 && now?.Status != TourStatus.Booked; attempt++) { now = Fresh(); Answer(now); }
		float had = desk.Label.cashReserves;
		Check(desk.HelpWithTour(now, RoadHelp.Gift, out var gave) && Math.Abs(had - desk.Label.cashReserves - now.SupportPaid) < .01f && now.SupportPaid > 0f, "Paid at once: " + gave);

		Check(routed && freed && lent && given, $"Every ask gets granted sometimes (route {routed}, free {freed}, loan {lent}, gift {given})");
	}

	// ---- Phase 2: the rehearsal room -----------------------------------------------------------------------------------
	// ---- support slots (§16) --------------------------------------------------------------------------------------------
	private void SupportSlotChecks(PlayerDesk desk, TimeManager clock, SimulatedArtist act) {
		Check(BandLife.SupportSlots, "The profile turns support slots on");
		Check(LiveAudience.WinRate(.6f, 20, true) < .7 * LiveAudience.WinRate(.6f, 20, false), "A lower-billed set wins less");
		var region = ChartManager.Instance.GetAllRegions().First(r => r.regionId == "westcoast");
		var friday = new GameDate(1961, 3, 17);
		var own = LiveAudience.Mix(region, LiveSetting.Theatre, Genre.Country, friday, 20);
		var theirs = LiveAudience.Mix(region, LiveSetting.Theatre, Genre.Country, friday, 20, Genre.TeenPop);
		Check(theirs.YoungShare > own.YoungShare, $"A teen headliner fills the room with the young ({own.YoungShare:F2} -> {theirs.YoungShare:F2})");

		var people = act.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToList();
		Tour t = null;
		for (int attempt = 0; attempt < 16 && t?.Status != TourStatus.Booked; attempt++) {
			while (desk.OpenTour(act.artistId) != null) clock.EndDay();
			foreach (var m in people) { m.tiredness = 0f; m.voiceWear = 0f; }
			t = desk.MakeOffer(act, LocalSceneRoomService.Day(clock.CurrentDate), TourKind.SupportSlot);
			Check(t != null && t.HeadlinerId != null && t.HeadlinerId != act.artistId && t.RoomSize >= 1200, "A headliner to open for: " + t?.HeadlinerName);
			Check(desk.RouteChoices(t).Count == 0 && desk.OfferLetter(t).Contains(t.HeadlinerName), "The letter: " + desk.OfferLetter(t));
			for (int i = 0; i <= PlayerDesk.OfferAnswerDays && t.Status == TourStatus.Offered; i++) clock.EndDay();
		}
		Check(t.Status == TourStatus.Booked, "Their manager answers: " + t.Answer);
		while (t.Status == TourStatus.Booked) clock.EndDay();
		Check(t.Dates.All(d => d.Played && d.Crowd > 500), $"Somebody else's crowd: {string.Join(", ", t.Dates.Select(d => d.Crowd))}");
		var json = new JsonSerializerOptions { IncludeFields = true };
		var back = JsonSerializer.Deserialize<Tour>(JsonSerializer.Serialize(t, json), json);
		Check(back.HeadlinerName == t.HeadlinerName && back.Room == t.Room, "The bill survives a save");
	}

	// ---- working the tour (Phase 4) -------------------------------------------------------------------------------------
	private void WorkTheTourChecks(PlayerDesk desk, TimeManager clock, SimulatedArtist act) {
		Check(BandLife.WorkTheTour, "The profile turns working the tour on");
		desk.DismissLienMorning();
		while (desk.OpenTour(act.artistId) != null) clock.EndDay();
		act.geography.basePlaceId = "detroit";
		var people = act.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToList();
		desk.Label.cashReserves = 5000f;
		const string single = "chk_road_single";
		Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, new Record {
			recordId = single, title = "Road Single", artistId = act.artistId, artistName = act.stageName,
			format = ReleaseFormat.Single, primaryGenre = act.primaryGenre, hookStrength = .7f, productionQuality = .6f
		}, 0f, 0f, clock.CurrentDate), "A single out to work");
		desk.DebugSetPressStock(single, 3000, 40, 3040, 0f);
		int Today() => LocalSceneRoomService.Day(clock.CurrentDate);
		void Answer(Tour t) { for (int i = 0; i <= PlayerDesk.OfferAnswerDays && t.Status == TourStatus.Offered; i++) clock.EndDay(); }
		void Rest() { foreach (var m in people) { m.tiredness = 0f; m.voiceWear = 0f; } }
		Tour Book(Action<Tour> before = null) {
			for (int attempt = 0; attempt < 20; attempt++) {
				while (desk.OpenTour(act.artistId) != null) clock.EndDay();
				Rest();
				var t = desk.MakeOffer(act, Today(), TourKind.OneNighters);
				before?.Invoke(t);
				Answer(t);
				if (t.Status == TourStatus.Booked && t.Dates.Count >= 3) return t;
				desk.Field.Date = null;
				if (t.Status == TourStatus.Booked) while (t.Status == TourStatus.Booked) clock.EndDay();
			}
			throw new InvalidOperationException("No tour was taken");
		}

		Tour tour = Book();
		Check(desk.PlugRecord(act.artistId)?.baseRecord.recordId == single, "The single is what they're out there for");
		var first = tour.Dates[0];
		var last = tour.Dates[^1];
		Check(desk.TownStation(first.PlaceId) != null, "A station in reach of " + PlayerDesk.TourTown(first.PlaceId));
		float cash = desk.Label.cashReserves;
		foreach (var lever in new[] { DateLever.Posters, DateLever.Contest, DateLever.PromoMan, DateLever.Interview })
			Check(desk.ArrangeForDate(tour, first.Day, lever, out var said), said);
		Check(!desk.ArrangeForDate(tour, first.Day, DateLever.FreeHop, out var both), "One favour for the jock: " + both);
		Check(Math.Abs(cash - desk.Label.cashReserves - (PlayerDesk.PosterCost + PlayerDesk.ContestCost + PlayerDesk.PromoManCost)) < .01f, "Paid for what was arranged");
		Check(!desk.ArrangeForDate(tour, first.Day, DateLever.Posters, out _), "Not twice");

		int onHand = desk.StockFor(single).Remaining;
		Check(desk.ShipAhead(tour, last.Day, single, 100, out var shipped), shipped);
		Check(desk.StockFor(single).Remaining == onHand - 100, "They left the office");
		Check(!desk.ShipAhead(tour, Today() - 1, single, 100, out _), "Not to a date that has gone");

		while (Today() < first.Day + 1) clock.EndDay();
		Check(first.Settled && first.Ledger != null && first.Ledger.StartsWith(PlayerDesk.TourTown(first.PlaceId)), "The ledger: " + first.Ledger);
		while (tour.Status == TourStatus.Booked || !last.Settled) clock.EndDay();
		var shipment = tour.Shipments.Single();
		Check(shipment.Arrived && last.Copies > 0 && last.Sold > 0 && last.Sold <= last.Copies, $"Sold the morning after: {last.Ledger}");
		Check(tour.Dates.All(d => d.Sold <= d.Copies), "Nothing sold that wasn't in the shops");
		int beforeReturn = desk.StockFor(single).Remaining;
		while (Today() <= last.Day + PlayerDesk.ShipReturnDays) clock.EndDay();
		Check(shipment.Returned, $"Unsold copies came home ({desk.StockFor(single).Remaining - beforeReturn})");

		var json = new JsonSerializerOptions { IncludeFields = true };
		var back = JsonSerializer.Deserialize<Tour>(JsonSerializer.Serialize(tour, json), json);
		Check(back.Shipments.Count == 1 && back.Dates[0].Ledger == first.Ledger && back.Dates[0].Levers.Count == first.Levers.Count, "The ledger survives a save");

		// A day already signed for in the studio stays theirs.
		int held = -1;
		Tour kept = Book(t => {
			held = t.Dates[1].Day;
			desk.Field.Date = new OfficeProducerDate { ArtistId = act.artistId, ActName = act.stageName, Producer = "A producer", Day = held };
			Check(desk.OfferLetter(t).Contains("studio"), "The letter says so: " + desk.OfferLetter(t));
		});
		desk.Field.Date = null;
		Check(kept.Dates.All(d => d.Day != held) && (kept.Dates[^1].Day < held || kept.Answer.Contains("studio")), "The studio day is kept: " + kept.Answer);

		// Recording on the road: the act is in a town, so are you, and its rooms are open to you.
		var date = kept.Dates.FirstOrDefault(d => d.Day > Today() && DistanceModel.GetCityById(d.PlaceId) != null) ?? Book().Dates[1];
		while (Today() < date.Day) clock.EndDay();
		if (desk.CurrentCityId != date.PlaceId) Check(desk.DriveTo(date.PlaceId, out var drove), "To " + PlayerDesk.TourTown(date.PlaceId) + ": " + drove);
		Check(desk.RoadStudioTown(act.artistId) == date.PlaceId, "You're where they are");
		Check(desk.StudioRoomIds().Any(id => id.Contains(":" + date.PlaceId + ":")), "A strange room to cut in");
		float tired = people.Average(m => m.tiredness);
		var song = new List<PlayerDesk.MaterialChoice> { new() { Kind = PlayerDesk.MaterialKind.Original, Title = "Motel Side", Detail = "their own" } };
		// Any room there with a free day: a busy one is the studio's own rule.
		var open = desk.StudioRoomIds().Select(id => desk.StudioOffer(id, act.artistId)).FirstOrDefault(o => o?.Locked == null);
		Check(open != null, "A room with time today");
		Check(desk.StartSession(act, song, open.Tier, PlayerDesk.MinSessionHours, out var cut, overrideRefusal: true, roomId: open.Room.Id), "Recorded on the road: " + cut);
		Check(people.Average(m => m.tiredness) > tired, "And they're the worse for it");
	}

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
		// A tour may have been offered and taken while the weeks went by; let it finish first.
		while (desk.OpenTour(act.artistId)?.Status == TourStatus.Booked) clock.EndDay();
		singer.voiceWear = .7f; singer.tiredness = .9f;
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
			writer.ceilingWriting = 0f; writer.birthYear = year - 19; writer.creativity = .4f;
			MemberGrowthService.RestoreWriterCentre(0f);
			float craft = writer.creativity;
			for (int i = 0; i < 40; i++) MemberGrowthService.WriterLesson(writer, 1f, year);
			Check(writer.creativity >= craft && writer.creativity <= writer.ceilingWriting + .0001f,
				$"Forty songs teach: {craft:F3} -> {writer.creativity:F3}, ceiling {writer.ceilingWriting:F3}");
			Musician other = people[0];
			other.creativity = .5f;   // room to give up the average, whoever this is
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
