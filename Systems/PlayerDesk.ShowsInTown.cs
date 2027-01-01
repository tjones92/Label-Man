using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Who you met on the road (LiveTouringDirective.md §5). Saved by number: add at the end.</summary>
public enum RoadContactRole { BusDriver, AgentAssistant, Bandleader }

/// <summary>A real AI touring act passing through your town (SceneRelationship.TouringGuest).</summary>
public sealed class TownShow {
	public string Id { get; set; }
	public string ArtistId { get; set; }
	public string ArtistName { get; set; }
	public string LabelId { get; set; }
	public int Genre { get; set; }
	public int ChartPosition { get; set; }
	public string PlaceId { get; set; }
	public int ArrivalDay { get; set; }
	public int DepartureDay { get; set; }
	public int RoomSize { get; set; }
	public string Promoter { get; set; }
	public string OpenedByArtistId { get; set; }
	public bool BackstageDone { get; set; }
	public string BackstageVia { get; set; }
	public string HeardLine { get; set; }
	public bool Tampered { get; set; }
	public string BorrowedPersonId { get; set; }
	public string BorrowedName { get; set; }
	public bool MetRoad { get; set; }
	/// <summary>The nights it plays and the room, from the road diary (TouringOnStageDirective.md §6); no room means a hall. Null on a show the game sent along itself.</summary>
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public List<int> Nights { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public string RoomId { get; set; }
	/// <summary>The other acts on the same package bill. Null when it isn't one.</summary>
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public List<string> With { get; set; }
}

/// <summary>Someone from the touring world you actually met.</summary>
public sealed class RoadContact {
	public string Id { get; set; }
	public string Name { get; set; }
	public RoadContactRole Role { get; set; }
	public string MetPlaceId { get; set; }
	public int MetDay { get; set; }
	public string FromShowArtist { get; set; }
	public float Goodwill { get; set; }
}

/// <summary>Temporary, local effect of a visiting show: drain during the night, separate afterglow afterward.</summary>
public sealed class TownCompetition {
	public string PlaceId { get; set; }
	public int Genre { get; set; }
	public int FromDay { get; set; }
	public int ThroughDay { get; set; }
	public int AfterglowThroughDay { get; set; }
	public float Drain { get; set; }
	public float Afterglow { get; set; }
	public string HeadlinerName { get; set; }
}

/// <summary>
/// LiveTouringDirective.md Phase 6 (--shows-in-town): AI touring acts actually visit the player's town via
/// SceneRelationship.TouringGuest. Open on the bill (following the headliner's audience), compete locally (drain vs
/// afterglow), go backstage through someone you know, tamper with real legal/reputation risk, borrow a player
/// (contract, union fee, fatigue), and meet road people. Player acts only.
/// </summary>
public partial class PlayerDesk {
	public const float UnionPermitFee = 15f;
	public const float LocalOpenerBaseFee = 25f;
	public const int AfterglowDays = 7;

	private static readonly string[] RoadFirst = { "Al", "Gus", "Ray", "Bennie", "Del", "Toby", "Norm", "Carl", "Shirley", "Faye" };
	private static readonly string[] RoadLast = { "Hollis", "Madden", "Keller", "Raines", "Bragg", "Boyd", "Vickers", "Tate", "Odom", "Pace" };

	private readonly List<TownShow> townShows = new();
	private readonly List<RoadContact> roadContacts = new();
	private readonly List<TownCompetition> townCompetitions = new();

	public IReadOnlyList<RoadContact> RoadContacts => roadContacts.AsReadOnly();

	/// <summary>Visiting shows currently in (or arriving within a week of) the player's town.</summary>
	public IReadOnlyList<TownShow> VisitingShowsNow(string placeId = null) {
		string city = placeId ?? CurrentCityId;
		int today = SceneDay;
		return townShows
			.Where(s => s.PlaceId == city && s.DepartureDay >= today && s.ArrivalDay <= today + 7)
			.OrderBy(s => s.ArrivalDay).ThenBy(s => s.ChartPosition).ToList();
	}

	/// <summary>Called each morning from MusicianWorkAtDawn: brings real AI touring acts into the player's town and
	/// records them as SceneRelationship.TouringGuest.</summary>
	private void TownShowsAtDawn(int day) {
		if (!BandLife.ShowsInTown || Label == null) return;
		string city = CurrentCityId;
		if (string.IsNullOrEmpty(city)) return;
		// Prune stale shows and competition windows.
		townShows.RemoveAll(s => s.DepartureDay < day - 14);
		townCompetitions.RemoveAll(c => c.AfterglowThroughDay < day);

		if (LocalSceneRoomService.RoadDiary) { RealShowsAtDawn(city, day); return; }
		if (day % 7 != 0) return;
		if (townShows.Any(s => s.PlaceId == city && s.DepartureDay >= day)) return;
		if (!BandLife.Chance($"town-show|{city}|{day}", .65f)) return;
		BringVisitingShow(city, day);
	}

	/// <summary>Picks a real AI act with a charting record and schedules it as a TouringGuest in town.</summary>
	internal TownShow BringVisitingShow(string city, int day, SimulatedArtist forced = null, int forcedPosition = 0) {
		var place = ScenePlaceRegistry.Get(city);
		if (place == null) return null;
		int year = LocalSceneRoomService.Date(day).year;
		SimulatedArtist star = forced;
		int position = forcedPosition;
		if (star == null) {
			var candidates = new List<(SimulatedArtist Act, int Pos)>();
			for (int pos = 1; pos <= 60; pos++) {
				var rec = ChartManager.Instance?.GetRecordAtPosition(pos);
				if (rec?.baseRecord == null || rec.baseRecord.isPlayerOwned) continue;
				var a = ArtistManager.Instance?.GetArtist(rec.baseRecord.artistId);
				if (a == null || !a.isActive || a.members.All(m => !m.isActive || m.lifeState != MemberLifeState.Active)) continue;
				if (a.geography?.basePlaceId == city) continue;
				if (candidates.Any(c => c.Act.artistId == a.artistId)) continue;
				candidates.Add((a, pos));
			}
			if (candidates.Count == 0) return null;
			var pick = candidates[Math.Min(candidates.Count - 1, (int)(BandLife.Unit($"visit-pick|{city}|{day}") * candidates.Count))];
			star = pick.Act; position = pick.Pos;
		}
		if (position <= 0) position = 25;
		int arrival = day + 1 + (int)(BandLife.Unit($"visit-arr|{city}|{day}") * 3);
		int departure = arrival + (position <= 10 ? 1 : 0);
		var prom = TourRules.Promoter(place.MarketRegionId ?? "eastcoast", (int)(BandLife.Unit($"visit-prom|{city}|{day}") * 4));
		var show = new TownShow {
			Id = $"show|{city}|{star.artistId}|{day}",
			ArtistId = star.artistId,
			ArtistName = star.stageName,
			LabelId = star.labelId,
			Genre = (int)star.primaryGenre,
			ChartPosition = position,
			PlaceId = city,
			ArrivalDay = arrival,
			DepartureDay = departure,
			RoomSize = TourRules.HeadlinerRoom(position, year),
			Promoter = prom.Name
		};
		townShows.Add(show);

		// Actually put the touring act in the town's scene as TouringGuest (§5).
		LocalScenePersistenceService.RecordGuestPresence(
			star.artistId, place, arrival / 7, departure / 7, SceneRelationship.TouringGuest, $"Tour stop {show.Id}");

		// Separate local, temporary competition effect: drain during the show, afterglow for the week after.
		AddCompetition(show);
		AddOfficePaper("In town", $"{show.ArtistName} {(show.ChartPosition <= 10 ? "(Top Ten) " : "") + ActGrammar.Verb(star, "is", "are")} coming through {TourTown(city)}, {LocalSceneRoomService.Date(arrival).ToShortString()}. {show.Promoter} is promoting.");
		Note($"{show.ArtistName} {ActGrammar.Verb(star, "is", "are")} coming to {TourTown(city)}, {LocalSceneRoomService.Date(arrival).ToHeadlineString()}.");
		return show;
	}

	private void AddCompetition(TownShow show) {
		float pull = Mathf.Clamp(.22f - .0025f * show.ChartPosition, .06f, .20f);
		townCompetitions.Add(new TownCompetition {
			PlaceId = show.PlaceId, Genre = show.Genre, FromDay = show.ArrivalDay, ThroughDay = show.DepartureDay,
			AfterglowThroughDay = show.DepartureDay + AfterglowDays, Drain = pull, Afterglow = pull * .45f,
			HeadlinerName = show.ArtistName
		});
	}

	/// <summary>Separate local temporary effects of visiting shows on rooms of the same genre family.</summary>
	public (float Drain, float Afterglow) TownCompetitionEffect(string placeId, Genre genre, int day) {
		if (!BandLife.ShowsInTown || placeId == null) return (0f, 0f);
		int year = LocalSceneRoomService.Date(day).year;
		var family = GenreCatalog.Get(GenreCatalog.MapLegacy(genre, year)).Family;
		float drain = 0f, afterglow = 0f;
		foreach (var c in townCompetitions.Where(x => x.PlaceId == placeId)) {
			if (GenreCatalog.Get(GenreCatalog.MapLegacy((Genre)c.Genre, year)).Family != family) continue;
			if (day >= c.FromDay && day <= c.ThroughDay) drain = Math.Max(drain, c.Drain);
			else if (day > c.ThroughDay && day <= c.AfterglowThroughDay) afterglow = Math.Max(afterglow, c.Afterglow);
		}
		return (drain, afterglow);
	}

	public string TownCompetitionWord(string placeId, Genre genre, int day) {
		var (drain, afterglow) = TownCompetitionEffect(placeId, genre, day);
		if (drain > 0f) return "A big visiting show is pulling crowds from similar rooms tonight.";
		if (afterglow > 0f) return "Last week's big show left people wanting more of that sound.";
		return null;
	}

	// ---- 1. Get your act on the opening bill --------------------------------------------------------------------

	public bool GetOnVisitingBill(TownShow show, SimulatedArtist act, out string message) {
		if (!BandLife.ShowsInTown || show == null || act == null || act.labelId != Label?.labelId) {
			message = "Pick one of your acts and a show in town."; return false;
		}
		if (show.DepartureDay < SceneDay) { message = "That show has already moved on."; return false; }
		if (OpeningSlotBlocked(show) is { } filled) { message = filled; return false; }
		if (RoadBlock(act.artistId, show.ArrivalDay) is { } block) { message = block; return false; }
		if (!RequireMinutes(20, out message)) return false;
		SpendMinutes(20);

		int year = LocalSceneRoomService.Date(show.ArrivalDay).year;
		var actFam = GenreCatalog.Get(GenreCatalog.MapLegacy(act.primaryGenre, year)).Family;
		var headFam = GenreCatalog.Get(GenreCatalog.MapLegacy((Genre)show.Genre, year)).Family;
		bool sameFamily = actFam == headFam;
		bool knowsRoad = roadContacts.Any(c => c.MetPlaceId == show.PlaceId) || BackstageConnection(show) != null;

		// Follow the headliner's audience, not their fame.
		float chance = (sameFamily ? .60f : .22f) + (knowsRoad ? .20f : 0f) + .12f * act.momentum;
		if (!BandLife.Chance($"{show.Id}|open|{act.artistId}", Mathf.Clamp(chance, .1f, .92f))) {
			message = $"{show.Promoter} passed on {act.stageName} for the opener. \"Wrong crowd for this room.\"";
			Changed?.Invoke(); return false;
		}

		show.OpenedByArtistId = act.artistId;
		var people = act.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToList();
		float fee = MathF.Round(LocalOpenerBaseFee * Mathf.Lerp(1f, 2f, Mathf.Clamp((year - 1960) / 9f, 0f, 1f)));
		if (people.Count > 0) {
			foreach (var m in people) m.wealth += fee / people.Count;
			MusicianWorkService.Credit(act, people, WorkKind.OneNighter, .75f, year, learn: .9f);
		}
		if (BandLife.LiveFans) {
			int crowd = Math.Min(show.RoomSize, (int)(show.RoomSize * Mathf.Clamp(.65f - .005f * show.ChartPosition, .25f, .95f)));
			var setting = headFam == GenreFamily.Country ? LiveSetting.CommunityHall : LiveSetting.Theatre;
			var turnout = LiveTurnout(act, show.PlaceId, setting, show.ArrivalDay);
			var slot = new SceneAppearance { ArtistId = act.artistId, PersonIds = people.Select(m => m.personId).ToList(), StartHour = 19 };
			float quality = LiveAudience.Quality(ScenePerformanceService.Resolve(new SceneBill { Id = show.Id + "|open" }, slot, act));
			PlayToCrowd(act, show.PlaceId, setting, show.ArrivalDay, 19, crowd, turnout, quality, 20, (Genre)show.Genre);
		}
		message = $"{show.Promoter} put {act.stageName} on to open for {show.ArtistName} (${fee:N0} for the night).";
		AddOfficePaper("Opening slot", message);
		AddRemark(new ActRemark { ArtistId = act.artistId, Day = SceneDay, Source = RemarkSource.Road, From = show.Promoter, Text = $"Opened for {show.ArtistName} in {TourTown(show.PlaceId)}." });
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// ---- 2. Go backstage (through a person you know, never a free menu) -----------------------------------------

	/// <summary>Returns who can get you past the door, or null if nobody you know has a way in.</summary>
	public string BackstageConnection(TownShow show) {
		if (show == null) return null;
		var road = roadContacts.FirstOrDefault(c => c.Goodwill >= .3f);
		if (road != null) return road.Name;
		var station = TownStation(show.PlaceId);
		if (station != null && rolodex.FirstOrDefault(e => e.stationId == station.stationId && (e.state >= DiscoveryState.Known || e.theyOweThem)) is { } dj)
			return dj.displayName;
		var room = SceneRoomCatalog.All.FirstOrDefault(r => r.PlaceId == show.PlaceId
			&& Roster.Any(a => LocalSceneRoomService.ShowsAt(r.Id, a.artistId) > 0));
		if (room != null) return room.ContactName;
		return null;
	}

	public bool GoBackstage(TownShow show, out string message) {
		if (!BandLife.ShowsInTown || show == null) { message = "No show to visit."; return false; }
		if (show.BackstageDone) { message = show.HeardLine ?? "You've already been backstage."; return false; }
		if (NotHereYet(show) is { } early) { message = early; return false; }
		if (show.DepartureDay < SceneDay) { message = "They've already left town."; return false; }
		string via = BackstageConnection(show);
		if (via == null) { message = "Nobody you know can get you past the door. Build rapport with a local DJ or meet someone on the road."; return false; }
		if (!RequireMinutes(30, out message)) return false;
		SpendMinutes(30);

		var star = ArtistManager.Instance?.GetArtist(show.ArtistId);
		var clues = new List<string>();
		if (star != null) {
			var unhappy = star.members.FirstOrDefault(m => m.isActive && m.departureStage != DepartureStage.Content);
			if (unhappy != null) clues.Add($"{unhappy.firstName} isn't happy ({CauseWord(unhappy.stageCause)}).");
			int week = ChartWeekNow;
			if (star.contractStartWeek >= 0 && week - star.contractStartWeek >= 45)
				clues.Add("Word is their contract is coming up.");
			string region = ScenePlaceRegistry.Get(show.PlaceId)?.MarketRegionId;
			if (region != null) {
				var heldBack = ChartManager.Instance?.GetRecordsForLabel(star.labelId ?? "")
					?.FirstOrDefault(r => r.baseRecord?.artistId == star.artistId && r.weeksSinceRelease <= 40
						&& !r.regionalData.Any(p => SceneRegionAdapter.ToId(p.Key) == region && p.Value.awareness >= .1f));
				if (heldBack != null) clues.Add($"They have a side (\"{heldBack.baseRecord.title}\") nobody is pushing in this region.");
			}
		}
		show.BackstageDone = true;
		show.BackstageVia = via;
		show.HeardLine = clues.Count > 0 ? string.Join(" ", clues) : "Nothing unusual backstage — tight outfit, nobody talking.";
		message = $"{via} got you backstage with {show.ArtistName}. {show.HeardLine}";
		AddOfficePaper("Backstage", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// ---- 3. Tamper, or don't (real legal & reputation risk) -----------------------------------------------------

	public bool TamperBackstage(TownShow show, out string message) {
		if (!BandLife.ShowsInTown || show == null || !show.BackstageDone) { message = "Get backstage first."; return false; }
		if (show.Tampered) { message = "You already made your pitch to them."; return false; }
		var star = ArtistManager.Instance?.GetArtist(show.ArtistId);
		if (star == null || string.IsNullOrEmpty(star.labelId)) { message = "They aren't signed to anyone to tamper with."; return false; }
		if (star.labelId == Label?.labelId) { message = "They're already on your roster."; return false; }
		if (!RequireMinutes(30, out message)) return false;
		SpendMinutes(30);
		show.Tampered = true;

		// Bigger/higher-charting acts carry sharper risk of their label hearing about it.
		float caughtChance = Mathf.Clamp(.55f - .004f * show.ChartPosition, .22f, .55f);
		bool caught = BandLife.Chance($"{show.Id}|tamper-caught", caughtChance);
		if (caught) {
			string otherLabel = ChartManager.Instance?.GetLabelById(star.labelId)?.labelName ?? "their label";
			float demand = show.ChartPosition <= 10 ? 250f : 100f;
			if (RoomForMatter()) {
				OpenMatter(new LegalMatter {
					Kind = MatterKind.TwoContracts,
					Other = otherLabel,
					OtherId = star.labelId,
					ArtistId = star.artistId,
					Cause = $"You talked contract terms with {star.stageName} backstage in {TourTown(show.PlaceId)} while they were signed to {otherLabel}.",
					Claim = $"{otherLabel} demands you stop inducing {star.stageName} to break their deal.",
					Principal = demand,
					Demand = demand,
					Exposure = demand * 2f,
					Strength = .70f,
					Mood = .75f,
					DeadlineDay = SceneDay + 14
				}, "Legal");
			} else {
				OfficeExpense(Math.Min(Label.cashReserves, demand));
			}
			message = $"{otherLabel} heard about your backstage talk with {star.stageName}. Expect a lawyer's letter.";
		} else {
			foreach (var m in star.members.Where(m => m.isActive)) AddTrust(m, .08f);
			message = $"You slipped your card to {star.stageName} backstage. Nobody from their office saw.";
		}
		AddOfficePaper("Backstage", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// ---- 4. Borrow a visiting player (sit-in or quiet session; contracts, union & fatigue apply) ----------------

	public bool BorrowVisitingPlayer(TownShow show, SimulatedArtist yourAct, bool forSession, out string message) {
		if (!BandLife.ShowsInTown || show == null || yourAct == null || yourAct.labelId != Label?.labelId) {
			message = "Pick one of your acts and a visiting show."; return false;
		}
		if (show.BorrowedPersonId != null) { message = "You already borrowed someone from this bill."; return false; }
		if (NotHereYet(show) is { } early) { message = early; return false; }
		if (show.DepartureDay < SceneDay) { message = "They've already left town."; return false; }
		var star = ArtistManager.Instance?.GetArtist(show.ArtistId);
		var visitor = star?.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active)
			.OrderByDescending(m => m.technicalSkill).FirstOrDefault();
		if (visitor == null) { message = "Nobody from that band is free to play."; return false; }
		if (visitor.tiredness >= .75f) { message = $"{visitor.firstName} is too worn out from the bus to sit in."; return false; }

		bool signed = !string.IsNullOrEmpty(star.labelId);
		float fee = UnionPermitFee + (forSession ? 25f : 12f) + (signed ? 10f : 0f);
		if (Label.cashReserves < fee) { message = $"Union permit and fee come to ${fee:N0}."; return false; }
		if (!RequireMinutes(20, out message)) return false;
		SpendMinutes(20);
		OfficeExpense(fee);
		visitor.tiredness = Math.Min(1f, visitor.tiredness + (forSession ? .10f : .07f));
		show.BorrowedPersonId = visitor.personId;
		show.BorrowedName = visitor.FullName;

		if (forSession) {
			var replace = yourAct.members.FirstOrDefault(m => m.isActive && m.primaryRole == visitor.primaryRole) ?? yourAct.members.FirstOrDefault(m => m.isActive);
			sessionPlayers[yourAct.artistId] = new SessionPlayerBooking {
				ArtistId = yourAct.artistId, ReplacesPersonId = replace?.personId, Name = visitor.FullName,
				PersonId = visitor.personId, Role = visitor.primaryRole, Skill = visitor.technicalSkill,
				SightReading = visitor.sightReading, Fee = fee, ArrivesDay = SceneDay
			};
			message = $"{visitor.FullName} (from {show.ArtistName}) agreed to a quiet session for {yourAct.stageName} (${fee:N0} incl. union permit).";
		} else {
			int year = LocalSceneRoomService.Date(SceneDay).year;
			var yours = yourAct.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToList();
			if (yours.Count > 0) MusicianWorkService.Credit(yourAct, yours, WorkKind.ClubSet, 1.5f, year, learn: 1.05f);
			message = $"{visitor.FullName} (from {show.ArtistName}) sat in with {yourAct.stageName} tonight (${fee:N0} incl. union permit).";
		}
		AddOfficePaper("Sit-in", message);
		AddRemark(new ActRemark { ArtistId = yourAct.artistId, Day = SceneDay, Source = RemarkSource.Road, From = show.ArtistName, Text = message });
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// ---- 5. Get to know the road --------------------------------------------------------------------------------

	public bool MeetRoadPerson(TownShow show, out string message) {
		if (!BandLife.ShowsInTown || show == null) { message = "No show in town."; return false; }
		if (show.MetRoad) { message = "You already met their road crew."; return false; }
		if (NotHereYet(show) is { } early) { message = early; return false; }
		if (show.DepartureDay < SceneDay) { message = "They've already left town."; return false; }
		if (!RequireMinutes(30, out message)) return false;
		SpendMinutes(30);
		show.MetRoad = true;
		string key = show.Id + "|road";
		int Pick(string salt, int n) => Math.Min(n - 1, (int)(BandLife.Unit(key + salt) * n));
		var role = (RoadContactRole)Pick("|role", 3);
		string roleWord = role switch { RoadContactRole.BusDriver => "the bus driver", RoadContactRole.AgentAssistant => "the agent's assistant", _ => "a bandleader wanting off the road" };
		string name = $"{RoadFirst[Pick("|f", RoadFirst.Length)]} {RoadLast[Pick("|l", RoadLast.Length)]}";
		roadContacts.Add(new RoadContact {
			Id = key, Name = name, Role = role, MetPlaceId = show.PlaceId, MetDay = SceneDay,
			FromShowArtist = show.ArtistName, Goodwill = .45f
		});
		message = $"You spent half an hour talking with {name}, {roleWord} on the {show.ArtistName} tour.";
		AddOfficePaper("Road contact", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}
}
