using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

internal static class FollowupAirplayReplay {
	private static int Integer(string value) => int.Parse(value, CultureInfo.InvariantCulture);
	private static float Float(string value) => float.Parse(value, CultureInfo.InvariantCulture);

	internal static void Run(IEnumerable<string> captures, string prefix, ulong seed, string outputPath, string correctedPath) {
		var artists = NameTrialReplay.Columns(prefix + "-artist-project-identity.csv.gz", "recordId", "artistId")
			.ToLookup(row => row[0], row => row[1]);
		string Artist(string record) => artists[record].FirstOrDefault();
		var titles = NameTrialReplay.Columns(prefix + "-records.csv.gz", "recordId", "title")
			.ToLookup(row => row[0], row => row[1]);
		var priors = NameTrialReplay.Columns(prefix + "-records.csv.gz", "week", "recordId", "artistId", "currentPosition")
			.Where(row => Integer(row[3]) is >= 1 and <= 40).GroupBy(row => row[1])
			.Select(group => (Artist: group.First()[2], Week: group.Min(row => Integer(row[0]))))
			.ToLookup(hit => hit.Artist, hit => hit.Week);
		var recognition = NameTrialReplay.Columns(prefix + "-single-demand-stages.csv.gz", "age", "recordId", "region", "knowsShare")
			.Where(row => row[0] == "1").ToDictionary(row => (row[1], row[2]), row => Float(row[3]));
		var corrected = correctedPath == null ? null : NameTrialReplay.Columns(correctedPath, "recordId", "region", "knowsShare")
			.ToDictionary(row => (row[0], row[1]), row => Float(row[2]));
		var rotations = NameTrialReplay.Columns(prefix + "-gatekeeper-seats.csv.gz", "week", "stationId", "recordId", "tier")
			.Select(row => (Week: Integer(row[0]), Station: row[1], Record: row[2], Tier: Enum.Parse<SpinTier>(row[3])))
			.ToLookup(row => (row.Station, row.Week));
		var starts = rotations.SelectMany(rows => rows).GroupBy(row => (row.Station, row.Record))
			.ToDictionary(group => group.Key, group => group.Min(row => row.Week));
		var response = NameTrialReplay.Columns(prefix + "-single-demand-stages.csv.gz", "week", "recordId", "region", "listenerPanel")
			.Where(row => Float(row[3]) > 0).Select(row => (Integer(row[0]), row[1], row[2])).ToHashSet();
		var cases = new List<(string Name, double HalfLife, double HalfStrength, bool Weekly)> {
			("station-short", 4, 3, false), ("station-long", 16, 3, false), ("station-long-low-dose", 16, 1, false)
		};
		if (corrected != null) {
			cases.Add(("weekly", 0, 1, true));
			cases.Add(("weekly-and-station", 4, 3, true));
		}
		var meetings = captures.Select(line => JsonSerializer.Deserialize<PlaylistMeeting.Capture>(line))
			.OrderBy(capture => capture.Input.Week).ToList();
		using var output = new StreamWriter(outputPath);
		foreach (var policy in cases) {
			var history = new Dictionary<string, (StationActMemory Memory, int LastWeek, int MissingWeeks)>(StringComparer.Ordinal);
			var gainedTitles = new HashSet<string>();
			var changedStations = new HashSet<string>();
			int gained = 0, lost = 0, unpriced = 0, bound = 0, missingLaunch = 0, missingWeeks = 0, observed = 0;
			foreach (var capture in meetings) {
				var meeting = capture.Input;
				string station = meeting.StationId;
				int week = meeting.Week;
				if (!history.TryGetValue(station, out var state)) state = (new(), 0, 0);
				for (int w = state.LastWeek + 1; w < week; w++) {
					var playlist = rotations[(station, w)];
					if (!playlist.Any()) state.MissingWeeks++;
					else if (policy.HalfLife > 0)
						state.Memory.Settle(w, policy.HalfLife, playlist.Select(row => (Artist(row.Record), row.Record, row.Tier)));
				}
				history[station] = (state.Memory, week - 1, state.MissingWeeks);
				if (state.MissingWeeks > 0) missingWeeks++;
				var bids = new List<(PlaylistMeeting.Candidate Candidate, float Archived, bool WasName, float Control, float Revised,
					double Spins, bool Exact)>();
				foreach (var c in meeting.Candidates) {
					if (!c.Admit || c.Rejection != null || c.Prior != SpinTier.None || c.Readd || c.TrialStart >= 0 ||
						c.ResearchHistory || c.ReleaseAge is not (1 or 2) || !c.NameTrial && c.PickScore != 0) continue;
					string artist = Artist(c.Id);
					if (artist == null || !recognition.TryGetValue((c.Id, meeting.RegionId), out float regional)) {
						missingLaunch++;
						continue;
					}
					float weekly = regional;
					if (policy.Weekly && !corrected.TryGetValue((c.Id, meeting.RegionId), out weekly)) {
						missingLaunch++;
						weekly = regional;
					}
					double spins = policy.HalfLife > 0 ? state.Memory.PriorSpins(artist, c.Id, week, policy.HalfLife) : 0;
					float revised = StationActMemory.Recognition(weekly, spins, policy.HalfStrength);
					bool controlKnows = PlaylistMeeting.KnowsAct(seed, artist, station, regional);
					bool revisedKnows = PlaylistMeeting.KnowsAct(seed, artist, station, revised);
					if (!c.NameTrial && controlKnows == revisedKnows) continue;
					bids.Add((c, c.PickScore, c.NameTrial, regional, revised, spins, c.NameTrial && c.PickScore > 0));
					if (!c.NameTrial) continue;
					c.PickScore = controlKnows ? (float)(c.PickScore / Math.Exp(regional)) : 0;
					c.NameTrial = controlKnows;
				}
				var control = PlaylistMeeting.Resolve(meeting);
				foreach (var bid in bids.Where(b => b.Exact)) {
					bid.Candidate.NameTrial = PlaylistMeeting.KnowsAct(seed, Artist(bid.Candidate.Id), station, bid.Revised);
					bid.Candidate.PickScore = bid.Candidate.NameTrial ? (float)(bid.Archived / Math.Exp(bid.Control)) : 0;
				}
				var revisedResult = PlaylistMeeting.Resolve(meeting);
				var added = revisedResult.Seats.Where(s => !control.Seats.Any(old => old.Id == s.Id)).ToArray();
				var removed = control.Seats.Where(s => !revisedResult.Seats.Any(newSeat => newSeat.Id == s.Id)).ToArray();
				gained += added.Length;
				lost += removed.Length;
				if (added.Length + removed.Length > 0) {
					changedStations.Add(station);
					foreach (var seat in added) gainedTitles.Add(seat.Id);
					var changes = added.Select(seat => {
						var bid = bids.Find(b => b.Candidate.Id == seat.Id);
						bool aired = rotations[(station, week)].Any(row => row.Record == seat.Id);
						bool responseObserved = aired && response.Contains((week, seat.Id, meeting.RegionId));
						if (responseObserved) observed++;
						return new { seat.Id, Title = titles[seat.Id].FirstOrDefault(), Artist = Artist(seat.Id),
							PriorHits = priors[Artist(seat.Id)].Count(hit => hit < week - (bid.Candidate?.ReleaseAge ?? 1) + 1),
							FirstKnownPlay = !starts.TryGetValue((station, seat.Id), out int first) || first >= week,
							bid.Spins, bid.Control, bid.Revised, ResponseObserved = responseObserved,
							Retained = responseObserved && rotations[(station, week + 1)].Any()
								? (bool?)rotations[(station, week + 1)].Any(row => row.Record == seat.Id) : null };
					}).ToArray();
					output.WriteLine(JsonSerializer.Serialize(new { Kind = "seat-change", seed, policy.Name, week, station,
						Added = changes, Removed = removed, EmptySeatsFilled = Math.Max(0, added.Length - removed.Length),
						CompetingBids = meeting.Candidates.Where(c => c.Admit && c.PickScore > 0)
							.Select(c => new { c.Id, c.PickScore, c.SameSongMultiplier }) }));
				}
				foreach (var bid in bids.Where(b => !b.Exact &&
					PlaylistMeeting.KnowsAct(seed, Artist(b.Candidate.Id), station, b.Revised))) {
					bid.Candidate.NameTrial = true;
					bid.Candidate.PickScore = float.MaxValue;
					unpriced++;
				}
				bound += PlaylistMeeting.Resolve(meeting).Seats.Count(s => s.Source == "name-trial" &&
					!revisedResult.Seats.Any(priced => priced.Id == s.Id));
				foreach (var bid in bids) {
					bid.Candidate.NameTrial = bid.WasName;
					bid.Candidate.PickScore = bid.Archived;
				}
			}
			var summary = JsonSerializer.Serialize(new { Kind = "summary", seed, policy.Name, policy.HalfLife, policy.HalfStrength,
				Meetings = meetings.Count, gained, lost, UniqueGainedTitles = gainedTitles.Count, ChangedStations = changedStations.Count,
				observed, unpriced, UnpricedSeatCapacity = bound, missingLaunch, MeetingsWithMissingPlaylistWeeks = missingWeeks });
			output.WriteLine(summary);
			Console.WriteLine(summary);
		}
	}
}
