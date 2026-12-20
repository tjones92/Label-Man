using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;

static class Program {
	static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
	static PlaylistMeeting.Candidate C(string id, float score, bool readd = false) => new() { Id = id, Score = score, Readd = readd };
	static void Main(string[] args) {
		if (args.Length == 0) AudienceChecks.Run();
		if (args.Length == 5 && args[1] == "--followup-airplay-exact") {
			CapturedFollowupReplay.Run(ReadCaptureLines(args[0]), args[2], ulong.Parse(args[3]), args[4]);
			return;
		}
		if (args.Length > 0) {
			int count = 0;
			foreach (var line in ReadCaptureLines(args[0])) {
				var capture = JsonSerializer.Deserialize<PlaylistMeeting.Capture>(line);
				var replay = PlaylistMeeting.Resolve(capture.Input);
				Check(JsonSerializer.Serialize(replay) == JsonSerializer.Serialize(capture.Result), $"Replay mismatch at meeting {count}");
				count++;
			}
			Check(count > 0, "Empty capture");
			Console.WriteLine($"{count} captured meetings reproduced exactly; frozen scores and prior state, no demand forecast.");
			if (args.Length == 3 && args[1] == "--requests-off")
				WriteRequestSeatChanges(args[0], args[2]);
			if (args.Length == 4 && args[1] == "--reprice-names") {
				NameTrialReplay.Run(ReadCaptureLines(args[0]), args[2], ulong.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture));
				return;
			}
			if (args.Length is 5 or 6 && args[1] == "--followup-airplay") {
				FollowupAirplayReplay.Run(ReadCaptureLines(args[0]), args[2], ulong.Parse(args[3]), args[4],
					args.Length == 6 ? args[5] : null);
				return;
			}
			// Only after the unchanged replay passes, write one-meeting policy sensitivities.
			// Prior state and scores stay captured: these are not a multiweek simulation.
			if (args.Length is 4 or 5) {
				int duration = int.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture);
				float margin = float.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture);
				Check(duration > 0 && float.IsFinite(margin) && margin >= 1, "Use positive trial weeks and margin >= 1");
				// Optional "extra": picks are added on top of the tier instead of reserved from it.
				Check(args.Length == 4 || args[4] == "extra", "Fifth argument may only be extra");
				bool extra = args.Length == 5;
				Check(!string.Equals(Path.GetFullPath(args[0]), Path.GetFullPath(args[1]), StringComparison.OrdinalIgnoreCase), "Output must differ from input");
				using var output = new StreamWriter(args[1]);
				foreach (var line in ReadCaptureLines(args[0])) {
					var capture = JsonSerializer.Deserialize<PlaylistMeeting.Capture>(line);
					capture.Input.TrialWeeks = duration;
					capture.Input.ReaddMargin = margin;
					if (extra) capture.Input.Extra = true;
					capture.Result = PlaylistMeeting.Resolve(capture.Input);
					output.WriteLine(JsonSerializer.Serialize(capture));
				}
			}
			return;
		}
		var m = new PlaylistMeeting.Input { Week = 10, Light = 2, PickTier = SpinTier.Light };
		var memory = new StationActMemory();
		memory.Settle(8, 4, new[] { ("act", "previous", SpinTier.Light), ("act", "candidate", SpinTier.High) });
		double priorSpins = memory.PriorSpins("act", "candidate", 9, 4);
		memory.Settle(9, 4, new[] { ("act", "previous", SpinTier.High) });
		memory.Settle(9, 4, new[] { ("act", "previous", SpinTier.High) });
		var saveOptions = new JsonSerializerOptions { IncludeFields = true };
		var restoredMemory = JsonSerializer.Deserialize<StationRuntime>(
			JsonSerializer.Serialize(new StationRuntime { actMemory = memory }, saveOptions), saveOptions).actMemory;
		Check(Math.Abs(priorSpins - .2) < 1e-7 && memory.PriorSpins("act", "candidate", 9, 4) == priorSpins &&
			restoredMemory.PriorSpins("act", "candidate", 10, 4) == priorSpins * Math.Pow(.5, .25) + 1 &&
			StationActMemory.Recognition(.2f, 0, 3) == .2f &&
			StationActMemory.Recognition(.2f, priorSpins, 3) > .2f,
			"Station memory uses previous rotations, excludes the audition, and survives repeated settlement and restore");
		Check(JsonSerializer.Deserialize<StationRuntime>("{}", saveOptions).actMemory == null,
			"Legacy stations start with regional recognition alone");
		Check(!PlaylistMeeting.KnowsAct(1001, "act", "station", 0) && PlaylistMeeting.KnowsAct(1001, "act", "station", 1),
			"Zero and universal recognition bound the programmer's name audition");
		var stations = Enumerable.Range(0, 1000).Select(i => "station-" + i).ToList();
		var familiar = stations.Where(s => PlaylistMeeting.KnowsAct(1001, "act", s, .19f)).ToList();
		Check(familiar.Count > 0 && familiar.Count < stations.Count && familiar.All(s => PlaylistMeeting.KnowsAct(1001, "act", s, .20f)),
			"Locally recognized acts can earn a hearing below 20 percent and keep those programmers as recognition rises");
		Check(PlaylistMeeting.AuditionScore(-2, 0, false, true, out bool onName) == 1 && onName &&
			PlaylistMeeting.AuditionScore(-2, 0, true, false, out onName) == 0 && !onName &&
			PlaylistMeeting.AuditionScore(0, 0, true, true, out onName) == 1 && !onName,
			"Unknown releases need the station's ear and clearing the bar never lowers the score");
		Check(PlaylistMeeting.AuditionScore(.1, 0, true, true, out onName, .5) == 1 && onName &&
			PlaylistMeeting.AuditionScore(.1, 0, true, false, out onName, .5) == Math.Exp(.1 - .5) && !onName,
			"A weak store report can lower the ordinary bid while a recognized act retains its name audition");
		double weakNameBid = PlaylistMeeting.AuditionScore(-2, 0, false, true, out onName, rankNameTrialsByHeard: true);
		Check(onName && PlaylistMeeting.AuditionScore(-.05, 0, false, true, out onName, rankNameTrialsByHeard: true) > weakNameBid
			&& onName, "Heard-fit ranking gives near misses priority within name trials");
		var nameMeeting = new PlaylistMeeting.Input { Week = 10, Light = 2, PickSlots = 1, PickTier = SpinTier.Light };
		var name = C("known", .25f);
		name.Admit = name.NameTrial = true;
		name.PickScore = 1;
		nameMeeting.Candidates.AddRange(new[] { C("current", 1), name });
		var trial = PlaylistMeeting.Resolve(nameMeeting).Seats.Single(s => s.Id == name.Id);
		Check(trial.Source == "name-trial" && trial.TrialStart == 10, "Name trial uses a reserved pick and records admission");
		var fitPick = C("fit-pick", 0);
		fitPick.Admit = true;
		fitPick.PickScore = .75f;
		nameMeeting.Candidates.Add(fitPick);
		nameMeeting.PreferFitTrials = true;
		Check(PlaylistMeeting.Resolve(nameMeeting).Seats.Any(seat => seat.Id == fitPick.Id && seat.Source == "trial"),
			"Protecting fit picks lets a name audition fill only an otherwise vacant trial seat");
		nameMeeting.Candidates.Remove(fitPick);
		Check(PlaylistMeeting.Resolve(nameMeeting).Seats.Any(seat => seat.Id == name.Id && seat.Source == "name-trial"),
			"A name audition still fills a trial seat when no fit pick is available");
		nameMeeting.PreferFitTrials = false;
		name.Admit = name.NameTrial = false;
		name.ActiveTrial = true;
		name.TrialStart = trial.TrialStart;
		nameMeeting.Week++;
		Check(PlaylistMeeting.Resolve(nameMeeting).Seats.All(s => s.Id != name.Id), "Name trial expires without support");
		var challenger = C("next-pick", 0);
		challenger.Admit = true;
		challenger.PickScore = 2;
		nameMeeting.Candidates.Add(challenger);
		name.ListenerRequestSupport = 3;
		Check(PlaylistMeeting.Resolve(nameMeeting).Seats.Any(s => s.Id == challenger.Id), "Requests are opt-in");
		nameMeeting.ListenerRequests = true;
		var continued = PlaylistMeeting.Resolve(nameMeeting).Seats.Single(s => s.Id != "current");
		Check(continued.Id == name.Id && continued.Source == "request-continued" && continued.TrialStart == 10,
			"Request continuation spends an existing pick and keeps the original trial start");
		var visit = C("visit", .1f);
		visit.ActiveTrial = true;
		visit.TrialStart = 10;
		visit.ReleaseAge = 5;
		visit.ListenerRequestSupport = 2;
		nameMeeting.Candidates.Add(visit);
		float cutoff = PlaylistMeeting.GraduationThreshold(nameMeeting, visit).Value;
		Check((cutoff == 1f || cutoff == MathF.BitIncrement(1f)) && visit.Score == .1f,
			"Graduation audit measures the ranked seat, restores the bid and ignores request support");
		visit.Score = MathF.BitDecrement(cutoff);
		Check(!PlaylistMeeting.Resolve(nameMeeting).Seats.Any(s => s.Id == visit.Id && s.Source == "graduated"),
			"The score immediately below the graduation threshold loses");
		visit.Score = cutoff;
		Check(PlaylistMeeting.Resolve(nameMeeting).Seats.Any(s => s.Id == visit.Id && s.Source == "graduated"),
			"The measured score wins regular rotation");
		visit.Score = .1f;
		var returning = C("returning", 2.4f, true);
		nameMeeting.Candidates.Add(returning);
		var challenged = PlaylistMeeting.GraduationThreshold(nameMeeting, visit).Value;
		Check(challenged >= 2f && challenged < 2.001f && visit.Score == .1f,
			"Threshold includes re-add challenges after primary ranking");
		nameMeeting.Candidates.Remove(returning);
		visit.Rejection = "format";
		Check(PlaylistMeeting.GraduationThreshold(nameMeeting, visit) == null, "Rejection has no score threshold");
		visit.Rejection = null;
		Check(PlaylistMeeting.Resolve(nameMeeting).Seats.Single(s => s.Id != "current").Id == name.Id,
			"A stronger name request retains the contested slot");
		visit.ListenerRequestSupport = 4;
		var withVisit = PlaylistMeeting.Resolve(nameMeeting);
		Check(withVisit.Seats.Count == 2 && withVisit.Seats.Any(s => s.Id == visit.Id &&
			s.Source == "request-continued" && s.TrialStart == 10), "Visit continuation uses the same request ranking and capacity");
		visit.ListenerRequestSupport = 0;
		Check(PlaylistMeeting.Resolve(nameMeeting).Seats.Single(s => s.Id != "current").Id == name.Id,
			"Removing only visit support restores the displaced name request");
		nameMeeting.Candidates.Remove(visit);
		nameMeeting.MaxRequestWeeks = 3;
		nameMeeting.Week = 12;
		Check(PlaylistMeeting.Resolve(nameMeeting).Seats.Any(s => s.Id == name.Id && s.Source == "request-continued"),
			"Requests can continue a trial inside its extension window");
		nameMeeting.Week = 13;
		Check(PlaylistMeeting.Resolve(nameMeeting).Seats.Any(s => s.Id == challenger.Id),
			"A trial at the extension limit releases its reserved pick");
		name.Score = 2;
		var graduated = PlaylistMeeting.Resolve(nameMeeting);
		Check(graduated.Seats.Single(s => s.Id == name.Id).Source == "graduated" && graduated.Seats.Any(s => s.Id == challenger.Id),
			"Ordinary graduation preserves the reserved pick for a challenger");
		var radioRuntime = new StationRuntime();
		radioRuntime.activeNameTrials.Add(name.Id);
		var stationJson = new JsonSerializerOptions { IncludeFields = true };
		var loaded = JsonSerializer.Deserialize<StationRuntime>(JsonSerializer.Serialize(radioRuntime, stationJson), stationJson);
		Check(loaded.activeNameTrials.SetEquals(new[] { name.Id }), "Checkpoint retains which trial can receive requests");
		Check(JsonSerializer.Deserialize<StationRuntime>("{}", stationJson).activeNameTrials.Count == 0,
			"An older checkpoint starts with no request-eligible trials");
		var probe = new PlaylistMeeting.Input { Week = 10, Light = 2, ResearchSlots = 1 };
		var audition = C("audition", 1000);
		audition.ResearchHistory = true; audition.ResearchActive = true; audition.ResearchStart = 9;
		probe.Candidates.AddRange(new[] { C("ordinary", 1), audition });
		var pr = PlaylistMeeting.Resolve(probe);
		Check(pr.Seats.Count == 2 && pr.Seats.Single(s => s.Id == "audition").Source == "research-trial", "National score cannot graduate an unaccepted research trial");
		probe.Week = 12;
		Check(PlaylistMeeting.Resolve(probe).Seats.All(s => s.Id != "audition"), "Research trial expires without destination acceptance");
		audition.ResearchAccepted = true;
		Check(PlaylistMeeting.Resolve(probe).Seats.Single(s => s.Id == "audition").Source == "research-graduated", "Destination acceptance permits graduation");
		audition.ResearchAccepted = false; audition.ResearchActive = false; audition.ResearchOffer = true;
		Check(PlaylistMeeting.Resolve(probe).Seats.All(s => s.Id != "audition"), "Expired research trial cannot restart on a repeated offer");
		audition.ResearchHistory = false; audition.Score = 0; audition.ResearchScore = 2;
		Check(PlaylistMeeting.Resolve(probe).Seats.Count == 2, "New research audition uses reserved capacity");
		audition.Rejection = "cooldown";
		Check(PlaylistMeeting.Resolve(probe).Seats.All(s => s.Id != "audition"), "Research recommendations respect eligibility exclusions");
		audition.TipMayAudition = true;
		audition.Score = 999;
		foreach (string veto in new[] { "format", "not-circulating", "cooldown" }) {
			audition.Rejection = veto;
			Check(PlaylistMeeting.Resolve(probe).Seats.All(s => s.Id != audition.Id), $"A tip must respect {veto}");
		}
		foreach (string geography in new[] { "awaiting-arrival", "city-not-reached" }) {
			audition.Rejection = geography;
			audition.TipMayAudition = false;
			Check(PlaylistMeeting.Resolve(probe).Seats.All(s => s.Id != audition.Id), "Serviced-only control respects the geographic veto");
			audition.TipMayAudition = true;
			Check(PlaylistMeeting.Resolve(probe).Seats.Single(s => s.Id == audition.Id).Source == "research-trial",
				"A tipped DJ may try a record outside distribution only in the reserved seat");
			probe.ResearchSlots = 0;
			Check(PlaylistMeeting.Resolve(probe).Seats.All(s => s.Id != audition.Id), "A tip cannot claim ordinary rotation");
			probe.ResearchSlots = 1;
		}
		audition.ResearchOffer = false;
		Check(PlaylistMeeting.Resolve(probe).Seats.All(s => s.Id != audition.Id), "A closed city needs an actual tip");
		m.Candidates.AddRange(new[] { C("incumbent", 1), C("weak", .5f), C("return", .7f, true) });
		var r = PlaylistMeeting.Resolve(m);
		Check(r.Seats.Count == 2 && r.Seats.Any(s => s.Id == "return") && r.Seats.All(s => s.Id != "weak"), "Full sheet must admit a convincing return");
		m.Candidates[2].Score = .59f;
		Check(PlaylistMeeting.Resolve(m).Seats.All(s => s.Id != "return"), "Hysteresis must hold");
		m.Candidates[2].Score = 9;
		m.Candidates[2].Rejection = "cooldown";
		Check(PlaylistMeeting.Resolve(m).Seats.All(s => s.Id != "return"), "Locked return must stay out");
		m.Candidates[2].Rejection = null;
		m.High = 1; m.Light = 0;
		Check(PlaylistMeeting.Resolve(m).Seats.All(s => s.Id != "return"), "Return cannot displace High");
		m.High = 0; m.Light = 2; m.PickSlots = 1; m.TrialWeeks = 3;
		m.Candidates[1].ActiveTrial = true; m.Candidates[1].TrialStart = 8;
		m.Candidates[1].PickScore = .1f;
		m.Candidates[2].Score = 0;
		r = PlaylistMeeting.Resolve(m);
		Check(r.Seats.Any(s => s.Id == "weak" && s.Source == "trial"), "Third station week must retain trial beyond release age");
		m.Week = 11;
		Check(PlaylistMeeting.Resolve(m).Seats.All(s => s.Id != "weak"), "Trial must expire after three station weeks");
		m.Candidates[1].Score = 2;
		Check(PlaylistMeeting.Resolve(m).Seats.Any(s => s.Id == "weak" && s.Source == "graduated"), "Trial must graduate on merit");
		m.Week = 10; m.Candidates[1].Score = .5f; m.Candidates[2].Score = 9;
		Check(PlaylistMeeting.Resolve(m).Seats.Any(s => s.Id == "weak" && s.Source == "trial"), "Return must not displace protected trial");
		m.Advocacy.Add("incumbent"); m.AdvocacySlots = 1;
		Check(PlaylistMeeting.Resolve(m).Seats.Count == 2, "Advocacy and reservations must not overfill Light");
		m.Extra = true;
		Check(PlaylistMeeting.Resolve(m).Seats.Count <= 3, "Extra trial capacity must be bounded");
		// Capturing and reading float scores must preserve decisions and ordering exactly.
		var captureTest = new PlaylistMeeting.Capture { Input = m, Result = PlaylistMeeting.Resolve(m) };
		var roundtrip = JsonSerializer.Deserialize<PlaylistMeeting.Capture>(JsonSerializer.Serialize(captureTest));
		Check(JsonSerializer.Serialize(PlaylistMeeting.Resolve(roundtrip.Input)) == JsonSerializer.Serialize(roundtrip.Result), "Capture round trip");
		Console.WriteLine("Playlist checks passed: displacement, hysteresis, cooldown, tiers, probation, graduation, capacity, replay.");
		ExposureChecks.Run();
	}

	internal static IEnumerable<string> ReadCaptureLines(string path) {
		using var file = File.OpenRead(path);
		using var reader = new StreamReader(path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase)
			? new GZipStream(file, CompressionMode.Decompress) : file);
		while (reader.ReadLine() is string line) yield return line;
	}

	static void WriteRequestSeatChanges(string capturePath, string outputPath) {
		using var output = new StreamWriter(new FileStream(outputPath, FileMode.CreateNew));
		foreach (var line in ReadCaptureLines(capturePath)) {
			var capture = JsonSerializer.Deserialize<PlaylistMeeting.Capture>(line);
			if (!capture.Input.ListenerRequests) continue;
			capture.Input.ListenerRequests = false;
			var on = capture.Result.Seats.ToDictionary(seat => seat.Id, StringComparer.Ordinal);
			var off = PlaylistMeeting.Resolve(capture.Input).Seats.ToDictionary(seat => seat.Id, StringComparer.Ordinal);
			foreach (string record in on.Keys.Union(off.Keys, StringComparer.Ordinal)) {
				on.TryGetValue(record, out var withRequests);
				off.TryGetValue(record, out var withoutRequests);
				if (withRequests?.Source == withoutRequests?.Source && withRequests?.Tier == withoutRequests?.Tier
					&& withRequests?.TrialStart == withoutRequests?.TrialStart) continue;
				output.WriteLine(JsonSerializer.Serialize(new {
					week = capture.Input.Week, stationId = capture.Input.StationId, recordId = record,
					withRequests, withoutRequests
				}));
			}
		}
	}
}
