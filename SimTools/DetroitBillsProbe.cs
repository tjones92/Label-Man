using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

/// <summary>
/// Who is on the bills in the first two weeks, and how good they are (author's question 2026-12-30: is a town of five weak
/// acts a realistic town?). Founds a player label and reads the opening calendar, which is drawn at world start, so no day is
/// played. Read-only. Grades are PlayerDesk.GradeSetMusic on the set itself and on 40 imaginary listeners at Ear 3.
/// One row per bill slot (scene-bills-SEED.csv) and one per act present in any town (scene-acts-SEED.csv), in --out=DIR.
///   --path . SimTools/DetroitBillsProbe.tscn -- --seed=6006 --home=detroit --out=DIR
/// </summary>
public partial class DetroitBillsProbe : Node {
	private const int Days = 14, Listeners = 40;

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var args = OS.GetCmdlineUserArgs();
			string Arg(string name, string or) => args.FirstOrDefault(a => a.StartsWith(name + "="))?[(name.Length + 1)..] ?? or;
			string home = Arg("--home", "detroit"), seed = Arg("--seed", "0"), dir = Arg("--out", "SimLogs");
			var desk = PlayerDesk.Instance; var now = TimeManager.Instance.CurrentDate;
			if (!desk.FoundLabel("Bills Probe", home, out string message)) throw new InvalidOperationException(message);
			int slotCount = Write(dir, seed, now);
			GD.Print($"DETROIT_BILLS_PROBE_OK seed {seed} {now.ToHeadlineString()}: {slotCount} slots; player Ear noise {desk.EarNoise}");
			GetTree().Quit(0);
		} catch (Exception e) { GD.PrintErr("DETROIT_BILLS_PROBE_FAIL: " + e); GetTree().Quit(1); }
	}

	/// <summary>Every town's next fortnight and resident acts, as files. Reads only. ChartAuditRunner's --scene-room-audit writes the same at
	/// the end of a run, so a year's supply can be set beside the opening's.</summary>
	internal static int Write(string dir, string seed, GameDate now) {
			int year = now.year, today = LocalSceneRoomService.Day(now);
			string Q(string s) => "\"" + (s ?? "").Replace("\"", "'") + "\"";
			string F(double v) => v.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
			string Tier(SimulatedArtist a) => string.IsNullOrEmpty(a.labelId) ? "" : ChartManager.Instance.GetLabelById(a.labelId)?.tier.ToString() ?? "?";
			string Family(SimulatedArtist a) => GenreCatalog.Get(GenreCatalog.MapLegacy(a.primaryGenre, year)).Family.ToString();
			float Mean(ScenePerformanceSnapshot s) => s.Vocals is float v ? (v + s.Execution + s.Material) / 3f : (s.Execution + s.Material) / 2f;

			using var bills = new StreamWriter(Path.Combine(dir, $"scene-bills-{seed}.csv"));
			using var acts = new StreamWriter(Path.Combine(dir, $"scene-acts-{seed}.csv"));
			bills.WriteLine("seed,place,room,kind,day,weekday,start,role,residency,artist,name,genre,family,members,tier,career,vocals,execution,material,communication,mean,grade,heardStrong,heardListen,originals,audience,capacity,backers,backerPlay,singers");
			acts.WriteLine("seed,place,artist,name,genre,family,members,tier,career,cohort,level,fulltime,quality,vocal,musicianship,songwriting,live,reputation,meanAge,basis,slots,type,ethnicity,instrumental,playing,voiceSkill,cohortKind,homeRegion,hits,secondary,formed");
			var players = LocalPlayers();
			float? Backing(SceneAppearance slot) {
				var found = (slot.BackingPersonIds ?? new()).Select(id => players.GetValueOrDefault(id)).Where(m => m != null).ToArray();
				return found.Length == 0 ? null : found.Average(m => m.axesVersion > 0 ? m.instrumentalSkill : m.technicalSkill);
			}
			int slotCount = 0;
			foreach (string place in SceneRoomCatalog.All.Select(r => r.PlaceId).Distinct().OrderBy(p => p, StringComparer.Ordinal)) {
				string scene = LocalScenePersistenceService.SceneIdFor(place);
				var seen = new Dictionary<string, int>(StringComparer.Ordinal);
				var list = Enumerable.Range(0, Days).SelectMany(d => LocalSceneRoomService.Calendar(place, now.AddDays(d))).DistinctBy(b => b.Id)
					.Where(b => b.Day >= today && b.Day < today + Days).OrderBy(b => b.Day).ToList();
				foreach (var bill in list) {
					var room = SceneRoomCatalog.Get(bill.RoomId);
					foreach (var slot in bill.Appearances) {
						var a = ArtistManager.Instance.GetArtist(slot.ArtistId);
						if (a == null) continue;
						seen[a.artistId] = seen.GetValueOrDefault(a.artistId) + 1; slotCount++;
						var set = ScenePerformanceService.Resolve(bill, slot, a);
						int strong = 0, listen = 0;
						for (int i = 0; i < Listeners; i++) {
							var heard = ScenePerformanceService.InterpretAt(set, "probe-listener-" + i * 7919, PlayerDesk.InstinctNoise(3), PlayerDesk.InstinctNoise(3), 1, room.Kind);
							var g = PlayerDesk.GradeSetMusic(heard.Vocals, heard.Execution, heard.Material);
							if (g == PlayerDesk.EarSetGrade.Strong) strong++;
							else if (g is PlayerDesk.EarSetGrade.Promising or PlayerDesk.EarSetGrade.Capable) listen++;
						}
						bills.WriteLine(string.Join(",", seed, place, bill.RoomId, room.Kind, bill.Day, LocalSceneRoomService.Date(bill.Day).DayOfWeek, slot.StartHour, slot.Role, slot.Residency,
							a.artistId, Q(a.stageName), a.primaryGenre, Family(a), slot.PersonIds.Count, Tier(a), a.careerState,
							set.Vocals is float v ? F(v) : "", F(set.Execution), F(set.Material), F(set.Communication), F(Mean(set)),
							PlayerDesk.GradeSetMusic(set.Vocals, set.Execution, set.Material), F(strong / (double)Listeners), F(listen / (double)Listeners),
							slot.Set?.Count(s => s.Original) ?? 0, bill.ExpectedAudience, bill.Capacity,
							slot.BackingPersonIds?.Count ?? 0, Backing(slot) is float bp ? F(bp) : "", a.members.Count(m => slot.PersonIds.Contains(m.personId) && MemberAxesService.IsSinger(m))));
					}
				}
				foreach (string id in LocalScenePersistenceService.MembersOf(scene)) {
					var a = ArtistManager.Instance.GetArtist(id);
					if (a == null || !LocalScenePersistenceService.Present(a, scene, today / 7)) continue;
					var people = a.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToArray();
					if (people.Length == 0) continue;
					var part = a.sceneParticipations.FirstOrDefault(p => p.sceneId == scene && !p.endWeek.HasValue);
					var voices = people.Where(m => m.isLeadVocalist).ToArray();
					float playing = people.Average(m => m.axesVersion > 0 ? m.instrumentalSkill : m.technicalSkill);
					float? voice = voices.Length == 0 ? null : voices.Average(m => m.axesVersion > 0 ? (m.vocalPower + m.vocalControl) / 2 : m.technicalSkill);
					float basis = Mean(new() { Vocals = voice, Execution = playing, Material = a.songwritingAbility });
					acts.WriteLine(string.Join(",", seed, place, id, Q(a.stageName), a.primaryGenre, Family(a), people.Length, Tier(a), a.careerState, part?.relationship.ToString() ?? "", part?.performanceLevel.ToString() ?? "",
						LocalSceneRoomService.FullTime(a, today), F(a.CalculateBaseQuality()), F(a.vocalPower), F(a.musicianship), F(a.songwritingAbility), F(a.livePerformance), F(a.reputation),
						F(people.Average(m => year - m.birthYear)), F(basis), seen.GetValueOrDefault(id),
						a.type, people[0].ethnicity, a.instrumentalPerformance, F(playing), voice is float vs ? F(vs) : "", a.cohort, Q(a.homeRegion), a.top40Hits, a.secondaryGenre, a.formedYear));
				}
			}
			WriteTowns(dir, seed, year);
			Roads(dir, seed, year);
			return slotCount;
	}

	/// <summary>How far each act's own manager already sends it: nights a year on the road and near home, by the live game's booking rule
	/// (AiTouringService). The game pays these weeks but names no town for them. Uncharted draw, so hit acts are understated.</summary>
	private static void Roads(string dir, string seed, int year) {
		using var w = new System.IO.StreamWriter(System.IO.Path.Combine(dir, $"scene-roads-{seed}.csv"));
		w.WriteLine("seed,artist,place,genre,family,signed,draw,roadNights,roadWeeks,localNights");
		foreach (var a in ArtistManager.Instance.GetAllArtists().OrderBy(a => a.artistId, StringComparer.Ordinal)) {
			if (!a.isActive || a.isPlayerOwned || a.lifecycleStatus != ArtistLifecycleStatus.Active) continue;
			bool signed = !string.IsNullOrEmpty(a.labelId);
			if (!signed && a.prospectMarketStatus != ProspectMarketStatus.Seeking) continue; // Idle acts carry no road load.
			var present = a.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToList();
			if (present.Count == 0) continue;
			float draw = TourRules.Draw(a, 0, 0);
			int road = 0, weeks = 0, local = 0;
			for (int week = 0; week < 52; week++) {
				var (kind, nights) = AiTouringService.Book(a, present, draw, year, week);
				if (kind is AiTouringService.Week.OnTheRoad or AiTouringService.Week.Package) { road += nights; weeks++; } else local += nights;
			}
			w.WriteLine(string.Join(",", seed, a.artistId, a.geography?.basePlaceId, a.primaryGenre, GenreCatalog.Get(GenreCatalog.MapLegacy(a.primaryGenre, year)).Family,
				signed, draw.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), road, weeks, local));
		}
	}

	private static Dictionary<string, Musician> LocalPlayers() {
		var map = new Dictionary<string, Musician>(StringComparer.Ordinal);
		foreach (string place in SceneRoomCatalog.All.Select(r => r.PlaceId).Distinct())
			foreach (string id in LocalScenePersistenceService.MembersOf(LocalScenePersistenceService.SceneIdFor(place)))
				foreach (var m in ArtistManager.Instance.GetArtist(id)?.members ?? new List<Musician>())
					if (!string.IsNullOrEmpty(m.personId)) map[m.personId] = m;
		foreach (PooledPerson p in PersonPool.Ordered()) if (!string.IsNullOrEmpty(p.person?.personId)) map[p.person.personId] = p.person;
		return map;
	}

	/// <summary>The other things a town's sound comes from: its labels, its stations, and the placement and buyer-taste tables.</summary>
	private static void WriteTowns(string dir, string seed, int year) {
		using var w = new StreamWriter(Path.Combine(dir, $"scene-towns-{seed}.csv"));
		w.WriteLine("seed,kind,place,name,a,b,value,value2");
		string C(string s) => "\"" + (s ?? "").Replace("\"", "'") + "\"";
		foreach (var l in ChartManager.Instance.GetAllLabels().Where(l => !l.isPlayerOwned))
			w.WriteLine(string.Join(",", seed, "label", l.homeCityId, C(l.labelName), l.tier, l.preferredGenres?.Length > 0 ? l.preferredGenres[0].ToString() : "", l.CurrentRosterSize, l.archetype));
		foreach (var s in ChartManager.Instance.AllReporterStations)
			w.WriteLine(string.Join(",", seed, "station", DistanceModel.GetCityByName(s.cityName)?.cityId ?? s.cityName, C(s.callsign), s.format, s.regionId, s.regionReachShare.ToString(System.Globalization.CultureInfo.InvariantCulture), s.wattage));
		// What the town's listeners want: each genre's national audience times the town's taste for it. Shares of the town's whole.
		foreach (var city in ScenePlaceRegistry.All.Where(p => p.CountryCode == "US" && p.Id == p.PlayableCityId)) {
			var want = GenreCatalog.All.Where(p => p.EmergenceYear <= year && GenreCatalog.MapLegacy(p.Genre, year) == p.Genre && p.GetBaseline(year) > 0)
				.Select(p => (p.Genre, Value: (double)p.GetBaseline(year) * RegionalGenreTaste.Station(p.Genre, city.Name, city.MarketRegionId, year))).ToArray();
			foreach (var (g, value) in want)
				w.WriteLine(string.Join(",", seed, "want", city.Id, C(city.Name), g, GenreCatalog.Get(g).Family, (value / want.Sum(x => x.Value)).ToString(System.Globalization.CultureInfo.InvariantCulture), ""));
		}
		foreach (var city in ScenePlaceRegistry.All.Where(p => p.CountryCode == "US" && p.Id == p.PlayableCityId))
			foreach (Genre g in Enum.GetValues<Genre>().Where(g => SceneCityPlacement.Weight("new_york", g, year) > 0))
				w.WriteLine(string.Join(",", seed, "table", city.Id, C(city.Name), g, "", SceneCityPlacement.Weight(city.Id, g, year).ToString(System.Globalization.CultureInfo.InvariantCulture),
					RegionalGenreTaste.Station(GenreCatalog.MapLegacy(g, year), city.Name, city.MarketRegionId, year).ToString(System.Globalization.CultureInfo.InvariantCulture)));
	}
}
