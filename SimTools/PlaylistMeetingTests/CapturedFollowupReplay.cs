using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

internal static class CapturedFollowupReplay {
	private sealed record Policy(string Name, bool Weekly, double HalfLife, double HalfStrength);
	private sealed class Summary {
		public int Gained, Lost, FirstPlaysGained, FirstPlaysLost, Followups, NoPriorHits, CompetingVersions, Observed, Retained;
		public int LostWithResponse, LostRetained, AdditionalAfterWeekly, DisplacedAfterWeekly, CombinedOnly;
		public HashSet<string> Titles = new(), Stations = new();
	}
	private static readonly Policy[] Policies = {
		new("weekly", true, 0, 1),
		new("station-short", false, 4, 3),
		new("both-short", true, 4, 3),
		new("station-long", false, 16, 3),
		new("both-long", true, 16, 3),
		new("station-long-low-dose", false, 16, 1),
		new("both-long-low-dose", true, 16, 1)
	};
	private static int Integer(string value) => int.Parse(value, CultureInfo.InvariantCulture);

	internal static void Run(IEnumerable<string> lines, string prefix, ulong seed, string outputPath) {
		var recognition = new CapturedRecognitionReplay(Program.ReadCaptureLines(prefix + "-followup-recognition.jsonl.gz"));
		var artists = NameTrialReplay.Columns(prefix + "-artist-project-identity.csv.gz", "recordId", "artistId")
			.ToLookup(row => row[0], row => row[1]);
		var hits = NameTrialReplay.Columns(prefix + "-records.csv.gz", "week", "recordId", "artistId", "currentPosition")
			.Where(row => Integer(row[3]) is >= 1 and <= 40).GroupBy(row => row[1])
			.Select(group => (Artist: group.First()[2], Week: group.Min(row => Integer(row[0]))))
			.ToLookup(hit => hit.Artist, hit => hit.Week);
		var spins = NameTrialReplay.Columns(prefix + "-gatekeeper-seats.csv.gz", "week", "stationId", "recordId")
			.Select(row => (Week: Integer(row[0]), Station: row[1], Record: row[2])).ToHashSet();
		var debutByStation = spins.GroupBy(row => (row.Record, row.Station))
			.ToLookup(group => group.Key.Record, group => group.Min(row => row.Week));
		string responsePath = prefix + "-listener-requests.csv.gz";
		var observed = File.Exists(responsePath)
			? NameTrialReplay.Columns(responsePath, "week", "stationId", "recordId")
				.Select(row => (Integer(row[0]), row[1], row[2])).ToHashSet() : new();
		var summaries = Policies.ToDictionary(policy => policy.Name, _ => new Summary());
		var histories = new Dictionary<(string Station, double HalfLife), StationActMemory>();
		var played = new HashSet<(string Station, string Record)>();
		var lastMeeting = new Dictionary<string, int>(StringComparer.Ordinal);
		int meetings = 0, auditions = 0, unknownPlayCredits = 0, missingPriorMeetings = 0, observedControlDebuts = 0, retainedControlDebuts = 0;
		using var output = new StreamWriter(outputPath);
		void Write(object row) => output.WriteLine(JsonSerializer.Serialize(row));
		foreach (var (record, launch) in recognition.Launches)
			Write(new { Kind = "launch", record, launch.Week, launch.Artist, launch.Control, launch.Weekly, Delta = launch.Weekly - launch.Control });
		foreach (string line in lines) {
			var capture = JsonSerializer.Deserialize<PlaylistMeeting.Capture>(line);
			var meeting = capture.Input;
			int week = meeting.Week;
			string station = meeting.StationId;
			if (week <= lastMeeting.GetValueOrDefault(station)) throw new InvalidDataException("Station meetings are out of order.");
			missingPriorMeetings += week - lastMeeting.GetValueOrDefault(station) - 1;
			lastMeeting[station] = week;
			var control = PlaylistMeeting.Resolve(meeting);
			if (JsonSerializer.Serialize(control) != JsonSerializer.Serialize(capture.Result))
				throw new InvalidDataException($"Archived control mismatch for {station} in week {week}.");
			meetings++;
			var candidates = meeting.Candidates.Where(c => c.Audition != null).ToArray();
			auditions += candidates.Length;
			var credits = candidates.ToDictionary(c => c.Id, c => c.Audition);
			var original = candidates.Select(c => (c.PickScore, c.NameTrial)).ToArray();
			var actualIds = control.Seats.Select(seat => seat.Id).ToHashSet();
			foreach (string record in actualIds)
				if (!played.Contains((station, record)) && observed.Contains((week + 1, station, record))) {
					observedControlDebuts++;
					if (spins.Contains((week + 1, station, record))) retainedControlDebuts++;
				}
			var changedByPolicy = new Dictionary<string, HashSet<string>>();
			HashSet<string> weeklyIds = null;
			float Regional(PlaylistMeeting.Candidate c, bool weekly) {
				var (controlShare, weeklyShare) = recognition.Probability[(c.Id, meeting.RegionId)];
				if (Math.Abs(controlShare - c.Audition.RegionalShare) > .000002f)
					throw new InvalidDataException($"Regional launch mismatch for {c.Id} at {station} in week {week}.");
				return weekly ? weeklyShare : c.Audition.RegionalShare;
			}
			foreach (var halfLife in Policies.Select(policy => policy.HalfLife).Where(value => value > 0).Distinct())
				histories.TryAdd((station, halfLife), new StationActMemory());
			for (int i = 0; i < candidates.Length; i++) {
				var c = candidates[i];
				var bid = c.Audition;
				float regional = Regional(c, false);
				bool knows = regional >= bid.Threshold && PlaylistMeeting.KnowsAct(seed, bid.Artist, station, regional);
				if ((knows ? bid.KnownBid : bid.UnknownBid) != c.PickScore || (knows && bid.KnownOnName) != c.NameTrial)
					throw new InvalidDataException($"Captured bids cannot price the control for {c.Id} at {station} in week {week}.");
			}
			foreach (var policy in Policies) {
				var memory = policy.HalfLife > 0 ? histories[(station, policy.HalfLife)] : null;
				var evidence = new Dictionary<string, (float Regional, float Probability, double Spins)>();
				bool changedBids = false;
				for (int i = 0; i < candidates.Length; i++) {
					var c = candidates[i];
					var bid = c.Audition;
					float regional = Regional(c, policy.Weekly);
					double localSpins = memory?.PriorSpins(bid.Artist, c.Id, week, policy.HalfLife) ?? 0;
					float probability = StationActMemory.Recognition(regional, localSpins, policy.HalfStrength);
					bool knows = regional >= bid.Threshold && PlaylistMeeting.KnowsAct(seed, bid.Artist, station, probability);
					c.PickScore = knows ? bid.KnownBid : bid.UnknownBid;
					c.NameTrial = knows && bid.KnownOnName;
					changedBids |= (c.PickScore, c.NameTrial) != original[i];
					evidence.Add(c.Id, (regional, probability, localSpins));
				}
				var revised = changedBids ? PlaylistMeeting.Resolve(meeting) : control;
				var revisedIds = revised.Seats.Select(seat => seat.Id).ToHashSet();
				if (policy.Name == "weekly") weeklyIds = revisedIds;
				var total = summaries[policy.Name];
				if (policy.Weekly && memory != null) {
					var extra = revisedIds.Except(weeklyIds).ToArray();
					var displaced = weeklyIds.Except(revisedIds).ToArray();
					total.AdditionalAfterWeekly += extra.Length;
					total.DisplacedAfterWeekly += displaced.Length;
					if (extra.Length + displaced.Length > 0)
						Write(new { Kind = "compared-with-weekly", seed, policy.Name, week, station, Gained = extra, Lost = displaced });
				}
				var gained = revised.Seats.Where(seat => !actualIds.Contains(seat.Id)).ToArray();
				var lost = control.Seats.Where(seat => !revisedIds.Contains(seat.Id)).ToArray();
				changedByPolicy.Add(policy.Name, gained.Select(seat => seat.Id).Concat(lost.Select(seat => seat.Id)).ToHashSet());
				if (gained.Length + lost.Length == 0) continue;
				total.Gained += gained.Length;
				total.Lost += lost.Length;
				total.Stations.Add(station);
				total.Titles.UnionWith(gained.Select(seat => seat.Id));
				var changed = gained.Select(seat => (Seat: seat, Gained: true)).Concat(lost.Select(seat => (Seat: seat, Gained: false)));
				foreach (var (seat, added) in changed) {
					bool firstPlay = !played.Contains((station, seat.Id));
					bool response = observed.Contains((week + 1, station, seat.Id));
					bool? retained = response ? spins.Contains((week + 1, station, seat.Id)) : null;
					var bid = credits.GetValueOrDefault(seat.Id);
					var candidate = meeting.Candidates.Find(c => c.Id == seat.Id);
					var (regional, probability, localSpins) = evidence.GetValueOrDefault(seat.Id);
					var launch = recognition.Launches.GetValueOrDefault(seat.Id);
					int? priors = launch.Artist == null ? null : hits[launch.Artist].Count(hit => hit < launch.Week);
					bool competing = candidate.SameSongMultiplier is < 1;
					if (firstPlay && added) {
						total.FirstPlaysGained++;
						if (priors > 0) total.Followups++;
						if (priors == 0) total.NoPriorHits++;
						if (competing) total.CompetingVersions++;
						if (response) total.Observed++;
						if (retained == true) total.Retained++;
					}
					if (firstPlay && !added) {
						total.FirstPlaysLost++;
						if (response) total.LostWithResponse++;
						if (retained == true) total.LostRetained++;
					}
					Write(new { Kind = "seat", seed, policy.Name, week, station, Added = added, seat.Id, seat.Source, seat.Tier,
						Title = bid?.Title, Artist = bid?.Artist ?? launch.Artist, Song = bid?.Song, priors, firstPlay,
						StationsPreviouslyPlaying = debutByStation[seat.Id].Count(first => first < week),
						LocalSpins = bid == null ? (double?)null : localSpins, bid?.RegionalShare,
						WeeklyShare = bid == null ? (float?)null : regional,
						DecisionProbability = bid == null ? (float?)null : probability, response, retained,
						SameSongMultiplier = candidate.SameSongMultiplier,
						Bids = meeting.Candidates.Where(c => c.Admit && c.PickScore > 0).Select(c => new { c.Id, c.PickScore, c.NameTrial }),
						Displaced = added ? lost.Select(s => s.Id) : null, EmptySeatsFilled = Math.Max(0, gained.Length - lost.Length) });
				}
			}
			for (int i = 0; i < candidates.Length; i++)
				(candidates[i].PickScore, candidates[i].NameTrial) = original[i];
			foreach (var policy in Policies.Where(policy => policy.Weekly && policy.HalfLife > 0))
				foreach (var combined in changedByPolicy[policy.Name]) {
					if (changedByPolicy["weekly"].Contains(combined) || changedByPolicy["station" + policy.Name[4..]].Contains(combined)) continue;
					summaries[policy.Name].CombinedOnly++;
					Write(new { Kind = "combined-only", seed, policy.Name, week, station, Id = combined });
				}
			var playlist = control.Seats.Select(seat =>
				(Artist: credits.GetValueOrDefault(seat.Id)?.Artist ?? artists[seat.Id].FirstOrDefault(),
					Record: seat.Id, Tier: seat.Tier)).ToArray();
			unknownPlayCredits += playlist.Count(row => row.Artist == null);
			foreach (double halfLife in new[] { 4d, 16d })
				histories[(station, halfLife)].Settle(week, halfLife, playlist);
			foreach (string record in actualIds) played.Add((station, record));
		}
		if (meetings == 0 || auditions == 0 || recognition.Launches.Count == 0) throw new InvalidDataException("Capture contains no replayable evidence.");
		var header = new { Kind = "coverage", seed, meetings, auditions, Launches = recognition.Launches.Count, recognition.Deposits,
			recognition.ExitDeposits, recognition.WeeklyDeposits, recognition.Retentions, recognition.ExitRaw, recognition.WeeklyRaw,
			unknownPlayCredits, missingPriorMeetings, observedControlDebuts, retainedControlDebuts };
		Write(header);
		Console.WriteLine(JsonSerializer.Serialize(header));
		foreach (var (name, total) in summaries) {
			var summary = new { Kind = "summary", seed, Name = name, total.Gained, total.Lost, total.FirstPlaysGained,
				total.FirstPlaysLost, UniqueTitles = total.Titles.Count, Stations = total.Stations.Count, total.Followups,
				total.NoPriorHits, total.CompetingVersions, total.Observed, total.Retained, total.LostWithResponse,
				total.LostRetained, total.AdditionalAfterWeekly, total.DisplacedAfterWeekly, total.CombinedOnly };
			Write(summary);
			Console.WriteLine(JsonSerializer.Serialize(summary));
		}
	}
}
