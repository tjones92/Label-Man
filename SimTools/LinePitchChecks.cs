using System;
using System.Linq;
using Godot;

/// <summary>
/// The cold wholesale pitch reads the label's standing and the single (PlayerDesk.LinePitch): no record, no pitch; a strong
/// record beats a weak one; standing, local action and a trade pick each help; a house's pass stands on the same case, costs
/// nothing to be told about, and reopens when the case improves; another single is a fresh hearing; proof still takes the
/// line; no global random number is drawn; passes survive a save.
///   --headless --path . SimTools/LinePitchChecks.tscn -- --default-simulation-profile --seed=1001
/// Prints LINE_PITCH_CHECKS_PASS / _FAIL.
/// </summary>
public partial class LinePitchChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			Check(desk.FoundLabel("Line Checks", "memphis", FoundingArchetype.ExMusician, out var message), "Found: " + message);
			desk.Label.cashReserves = 5000f;
			// A trading day with the two hours a house takes still ahead of closing.
			void OpenHouse() {
				while (!PlayerDesk.ShopDay(LocalSceneRoomService.Day(clock.CurrentDate)) ||
					desk.NowMinute + PlayerDesk.DistributionMinutes > clock.NightStartHour * 60) clock.EndDay();
			}
			OpenHouse();
			string home = desk.Label.homeRegion;
			Check(!PlayerDesk.FlatLinePitch, "The new pitch is the default");
			Check(desk.LinePitchBlock(home) != null && !desk.PlaceLine(home, out message), "No record, no pitch: " + message);

			var act = ArtistManager.Instance.GetAllArtists().First(a => string.IsNullOrEmpty(a.labelId) && a.isActive && a.members?.Count > 0
				&& ChartManager.Instance.GetRegionById(home).GetGenreAcceptance(a.primaryGenre, 1960) >= .4f);
			act.labelId = desk.Label.labelId; act.isPlayerOwned = true; desk.Label.roster.Add(act);
			var weak = desk.StageShelfMasterForChecks(act, "chk_weak", "Weak Side", .20f, .20f);
			var strong = desk.StageShelfMasterForChecks(act, "chk_strong", "Strong Side", .95f, .90f);
			desk.CutAcetate("chk_weak", out _); desk.CutAcetate("chk_strong", out _);
			foreach (var (m, flip) in new[] { (weak, "f1"), (strong, "f2") })
				Check(desk.AssembleSingle(m, desk.StageShelfMasterForChecks(act, flip, "Flip " + flip, .3f, .3f), out _), $"Assembled {m.SongTitle}");
			Check(desk.LinePitchSingles().Count == 2, "An acetate is enough to play them");

			var bad = desk.LineCaseFor(home, "chk_weak"); var good = desk.LineCaseFor(home, "chk_strong");
			GD.Print($"cases: weak {bad}\n       strong {good}");
			Check(good.Total > bad.Total + .2f, "The single carries most of the case");
			Check(desk.LinePitchPick(home) == "chk_strong", "Left alone, the founder takes the best single");
			var houses = CompetitorManager.Instance.GetIndependentDistributorsInRegion(home).Where(h => h.HasCapacity).ToList();
			Check(houses.All(h => !PlayerDesk.HouseTakes(h.distributorId, bad)), "No house takes a weak record from an unknown label");

			// A pass costs the trip, stands on the same case, and is free to be told about afterwards.
			var stream = GameRandomState();
			for (int i = 0; i < houses.Count; i++) {
				OpenHouse();
				Check(desk.PlaceLine(home, out message, recordId: "chk_weak") && !desk.Label.HasDistributionInRegion(home), "Passed: " + message);
			}
			OpenHouse();
			int hour = desk.NowMinute;
			Check(!desk.PlaceLine(home, out message, recordId: "chk_weak") && desk.NowMinute == hour, "Every house has passed, no hours spent: " + message);
			Check(desk.HousesListening(home, "chk_strong") == houses.Count, "Another single is a fresh hearing");

			// Passes survive a save.
			var saved = desk.CaptureState();
			Check(saved.LinePasses.Count == houses.Count, $"{saved.LinePasses.Count} passes saved");
			var json = System.Text.Json.JsonSerializer.Deserialize<LinePass>(System.Text.Json.JsonSerializer.Serialize(saved.LinePasses[0]));
			Check(json.HouseId == saved.LinePasses[0].HouseId && Math.Abs(json.Case - saved.LinePasses[0].Case) < 1e-6f, "A pass reads back the same");

			// Home first: the same record is a harder sell next door and harder still far off, until it sells somewhere.
			string near = DistanceModel.GetAdjacentRegions(home)[0];
			string distant = ChartManager.Instance.GetAllRegions().Select(r => r.regionId).First(r => r != home && !DistanceModel.GetAdjacentRegions(home).Contains(r));
			var here = desk.LineCaseFor(home, "chk_strong"); var next = desk.LineCaseFor(near, "chk_strong"); var away = desk.LineCaseFor(distant, "chk_strong");
			Check(here.Distance == 0f && next.Distance > .1f && away.Distance > next.Distance, $"Home {here.Total:F2}, next door {next.Total:F2}, far {away.Total:F2}");
			Check(desk.LinePitchFacts(distant, "chk_strong").Contains("nearer home") && !desk.LinePitchFacts(home, "chk_strong").Contains("nearer home"), "The sheet says why: " + desk.LinePitchFacts(distant, "chk_strong"));
			var shops = desk.StopsInCity(desk.Label.homeCityId).Where(s => s.Kind == PlayerDesk.StopKind.Shop).Take(3).ToList();
			foreach (var shop in shops) shop.TableCrowds["chk_strong"] = new PlayerDesk.TableCrowd { Bought = 10f, LastSale = clock.CurrentDate };
			Check(Mathf.Abs(desk.CopiesBoughtIn("chk_strong", cityId: desk.Label.homeCityId) - 30f) < .01f, "Three shops, ten kids each: 30 copies bought in town");
			Check(desk.LineCaseFor(home, "chk_strong").Local > here.Local + .08f, "which the home house can hear");
			Check(desk.LineCaseFor(near, "chk_strong").Distance == next.Distance, "but thirty copies at home don't move a house next door before the record is out");
			foreach (var shop in shops) shop.TableCrowds.Remove("chk_strong");

			// Standing and the trades move the case.
			float before = desk.LineCaseFor(home, "chk_weak").Total;
			desk.DebugAddTradeSubmission(new TradeSubmission { RecordId = "chk_weak", Outcome = TradeOutcome.Spotlight, PickExpiresWeek = 9999 });
			var picked = desk.LineCaseFor(home, "chk_weak");
			Check(picked.Trades > 0 && picked.Total >= before + PlayerDesk.LineReopenGain, "A Spotlight strengthens the case");
			Check(desk.HousesListening(home, "chk_weak") == houses.Count, "and the houses will hear it again");
			float name0 = desk.LineCaseFor(home, "chk_strong").Name;
			desk.CreditRenownForChecks("chk_old_hit", "Old Hit", 4);
			Check(desk.LineCaseFor(home, "chk_strong").Name > name0 + .05f, "A Top 40 record behind the label strengthens every pitch");
			Check(desk.LineCaseFor(distant, "chk_strong").Distance < away.Distance - .05f, "and a known label travels better");

			// The new path draws nothing from the world's stream.
			ulong a0 = GameRandomState();
			OpenHouse(); a0 = GameRandomState();
			Check(desk.PlaceLine(home, out message, recordId: "chk_strong"), message);
			Check(GameRandomState() == a0, "A cold pitch draws no world random number");

			// A house that takes the line puts the record in its local DJs' hands; elsewhere somebody has to send one.
			var station = ChartManager.Instance.AllReporterStations.First(s => s.regionId == home);
			var far = ChartManager.Instance.AllReporterStations.First(s => !desk.Label.HasDistributionInRegionForRecord(s.regionId, "chk_strong"));
			var side = new RecordRuntimeData(strong.Record) { weeksSinceRelease = 6 };
			Check(!desk.IsServiced("chk_strong", station.stationId) && desk.CopyAge(side, station.stationId, home) == 0, "The house's copy is new to its DJs, however old the record");
			Check(desk.CopyAge(side, far.stationId, far.regionId) == null, "A DJ with no house and no copy has nothing to hear");
			desk.DebugServiceStation("chk_strong", far.stationId, .2f, ServicingSource.Mailed);
			Check(desk.CopyAge(side, far.stationId, far.regionId) == 0, "A mailed copy gives him one");
			Check(desk.CaptureState().LineWeeks.ContainsKey(home), "The week the line began is saved");

			// The DJ pitch: an unknown with an ordinary first single keeps the old odds; the song, the act and the label's record all move it.
			RolodexCallContext Pitch(float song, float actFame = 0f, float labelName = 0f) => new() { djGenreAffinity = 1f, djTaste = .5f,
				recordQuality = song, actFame = actFame, labelName = labelName, instincts = new ExecutiveInstinctProfile() };
			float Odds(RolodexCallContext c) => PlayerDesk.SongPitch(c.recordQuality, c);
			float ordinary = (.65f + .55f + .50f) / 3f, oldTerm = (ordinary - .5f) * .40f + Pitch(ordinary).instincts.TheEar * .045f;
			Check(Mathf.Abs(Odds(Pitch(ordinary)) - oldTerm) < .01f, "An unknown label's ordinary first single pitches as it did before");
			Check(Odds(Pitch(.8f)) - Odds(Pitch(.4f)) > .25f, "A great song is worth much more than a poor one");
			Check(Odds(Pitch(ordinary, actFame: 1f)) > Odds(Pitch(ordinary)) + .1f && Odds(Pitch(ordinary, labelName: 1f)) > Odds(Pitch(ordinary)) + .1f,
				"A famous act and a known label both help");
			Check(PlayerDesk.ActFame01(null) == 0f && PlayerDesk.ActFame01(new SimulatedArtist { publicRecognition = .10f }) == 0f
				&& PlayerDesk.ActFame01(new SimulatedArtist { publicRecognition = .60f }) > .95f, "An unheard-of act brings no fame, a household name all of it");
			var worked = Pitch(ordinary); worked.townSales = 1f;
			Check(Mathf.Abs(Odds(worked) - Odds(Pitch(ordinary)) - PlayerDesk.PitchTownSales) < .001f, "A record his own town is buying is easier to pitch him");
			Check(desk.LabelName01() > .2f, "The Top 40 record behind this label counts as a name");
			GD.Print($"LINE_PITCH_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception e) { GD.PushError("LINE_PITCH_CHECKS_FAIL " + e); GetTree().Quit(3); }
	}

	private static ulong GameRandomState() => GameRandom.State;
}
