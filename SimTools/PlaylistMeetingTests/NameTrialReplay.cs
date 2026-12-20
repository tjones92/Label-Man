using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualBasic.FileIO;

internal static class NameTrialReplay {
	// The old captures store the final bid, including geography, format and competing
	// versions. Only a positive named bid can be repriced without inventing inputs.
	internal static IEnumerable<string[]> Columns(string path, params string[] names) {
		using var file = File.OpenRead(path);
		using var stream = new GZipStream(file, CompressionMode.Decompress);
		using var csv = new TextFieldParser(stream);
		csv.SetDelimiters(",");
		string[] header = csv.ReadFields();
		int Col(string key) {
			int index = Array.IndexOf(header, key);
			if (index < 0) throw new InvalidDataException("Missing " + key);
			return index;
		}
		int[] indices = names.Select(Col).ToArray();
		while (!csv.EndOfData) {
			var row = csv.ReadFields();
			yield return indices.Select(i => row[i]).ToArray();
		}
	}

	internal static void Run(IEnumerable<string> captures, string runPrefix, ulong seed) {
		var artists = Columns(runPrefix + "-single-launch-quality.csv.gz", "singleId", "artistId")
			.ToDictionary(row => row[0], row => row[1]);
		var recognition = Columns(runPrefix + "-single-demand-stages.csv.gz", "age", "recordId", "region", "knowsShare")
			.Where(row => row[0] == "1")
			.ToDictionary(row => (row[1], row[2]), row => float.Parse(row[3], CultureInfo.InvariantCulture));
		int bids = 0, before = 0, after = 0, lost = 0, gained = 0;
		int unpriced = 0, upperSeats = 0, unknownAudience = 0;
		foreach (string line in captures) {
			var capture = JsonSerializer.Deserialize<PlaylistMeeting.Capture>(line);
			foreach (var c in capture.Input.Candidates.Where(c => c.NameTrial && c.PickScore > 0)) {
				float share = recognition[(c.Id, capture.Input.RegionId)];
				bool known = PlaylistMeeting.KnowsAct(seed, artists[c.Id], capture.Input.StationId, share);
				// The two formulas share the same bar. Evaluate their ratio at a log bar of zero.
				double revised = PlaylistMeeting.AuditionScore(0, 0, false, known, out _);
				c.PickScore = (float)(c.PickScore * revised / Math.Exp(share));
				bids++;
			}
			var oldSeats = capture.Result.Seats;
			var newSeats = PlaylistMeeting.Resolve(capture.Input).Seats;
			before += oldSeats.Count(s => s.Source == "name-trial");
			after += newSeats.Count(s => s.Source == "name-trial");
			lost += oldSeats.Select(s => s.Id).Except(newSeats.Select(s => s.Id)).Count();
			gained += newSeats.Select(s => s.Id).Except(oldSeats.Select(s => s.Id)).Count();
			// A zero bid does not record the station's raw form/format multiplier or every
			// veto. Count a ceiling by letting every possible new name win its pick contest.
			foreach (var c in capture.Input.Candidates.Where(c => c.Admit && !c.NameTrial && c.PickScore == 0 &&
				c.Rejection == null && c.Prior == SpinTier.None && !c.Readd && c.TrialStart < 0 &&
				!c.ResearchHistory && c.ReleaseAge is 1 or 2)) {
				if (!artists.TryGetValue(c.Id, out var artist) || !recognition.TryGetValue((c.Id, capture.Input.RegionId), out float share))
					unknownAudience++;
				else if (!PlaylistMeeting.KnowsAct(seed, artist, capture.Input.StationId, share)) continue;
				c.NameTrial = true;
				c.PickScore = float.MaxValue;
				unpriced++;
			}
			upperSeats += PlaylistMeeting.Resolve(capture.Input).Seats.Count(s => s.Source == "name-trial");
		}
		Console.WriteLine($"Repriced {bids} recorded name bids. Name seats {before} -> {after}. "
			+ $"Displaced {lost} seats and gained {gained} on the same meeting inputs.");
		Console.WriteLine($"Including {unpriced} unpriced possible bids ({unknownAudience} without launch evidence), "
			+ $"fixed-meeting name seats range from {after} to at most {upperSeats}.");
	}
}
