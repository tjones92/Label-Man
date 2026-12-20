using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Live audition scoring and fixed-input playlist decisions. Resolve seats the captured
/// bids without drawing randomness, advancing demand or reading future outcomes.</summary>
public static class PlaylistMeeting {
	// Use the launch's local name recognition as the chance that this programmer knows the act.
	// A station hears successive singles by the same act with the same familiarity draw.
	internal static bool KnowsAct(ulong seed, string artist, string station, float recognition) =>
		recognition > 0f && !string.IsNullOrEmpty(artist)
		&& PhiloxCounterRandom.Unit(seed, artist, station, 0, 0x4E414D45U) < recognition;

	public sealed record NameAudition(string Artist, string Title, string Song, float RegionalShare, float Threshold,
		float UnknownBid, float KnownBid, bool KnownOnName);

	internal static double AuditionScore(double heard, double logBar, bool earEligible, bool knowsAct, out bool onName,
		double localReportDiscount = 0, bool rankNameTrialsByHeard = false) {
		double ranked = heard - localReportDiscount;
		if (earEligible && heard >= logBar && (!knowsAct || ranked >= logBar)) {
			onName = false;
			return Math.Exp(ranked);
		}
		onName = knowsAct;
		return onName ? Math.Exp(rankNameTrialsByHeard ? Math.Min(logBar, heard) : logBar) : 0d;
	}

	public sealed class Candidate {
		public string Id { get; set; }
		public SpinTier Prior { get; set; }
		public float Score { get; set; }
		public float PickScore { get; set; }
		public bool Readd { get; set; }
		public bool Admit { get; set; }
		public bool ActiveTrial { get; set; }
		[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
		public bool NameTrial { get; set; }
		[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
		public NameAudition Audition { get; set; }
		[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
		public float ListenerRequestSupport { get; set; }
		[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
		public float? SameSongMultiplier { get; set; }
		public int TrialStart { get; set; } = -1;
		public string Rejection { get; set; }
		public int LocalRank { get; set; }
		public int ReleaseAge { get; set; }
		public bool LaunchExposed { get; set; }
		public int ExposureAge { get; set; }
		public string ExposureCause { get; set; }
		public bool ResearchOffer { get; set; }
		public bool TipMayAudition { get; set; }
		public bool ResearchActive { get; set; }
		public bool ResearchHistory { get; set; }
		public bool ResearchAccepted { get; set; }
		public int ResearchStart { get; set; } = -1;
		public float ResearchScore { get; set; }
		[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
		public float TrackCredit { get; set; }
		[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
		public bool TrackEligible { get; set; }
		[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
		public bool TrackAdded { get; set; }
		// Week of this station's track-record add while the record is still seated; null otherwise.
		[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
		public int? TrackHoldStart { get; set; }
		public int? LocalHoldWeeks { get; set; }
		public bool RequestedExtension { get; set; }
		internal int HoldLength(Input input) => (LocalHoldWeeks ?? input.TrackHoldWeeks) +
			(input.ListenerRequests && RequestedExtension ? 1 : 0);
	}
	public sealed class Input {
		public int Week { get; set; }
		public int Year { get; set; }
		public string StationId { get; set; }
		public string City { get; set; }
		public string RegionId { get; set; }
		public int RankWeek { get; set; }
		public int High { get; set; }
		public int Mid { get; set; }
		public int Light { get; set; }
		public int PickSlots { get; set; }
		public SpinTier PickTier { get; set; }
		public bool Extra { get; set; }
		public int TrialWeeks { get; set; }
		[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
		public bool PreferFitTrials { get; set; }
		[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
		public bool ListenerRequests { get; set; }
		[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
		public int MaxRequestWeeks { get; set; }
		public float ReaddMargin { get; set; } = 1.2f;
		public int AdvocacySlots { get; set; }
		public int ResearchSlots { get; set; }
		public int ResearchWeeks { get; set; } = 3;
		[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
		public int TrackRecordSlots { get; set; }
		[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
		public int TrackHoldWeeks { get; set; }
		public bool LimitTrackHolds { get; set; }
		public List<string> Advocacy { get; set; } = new();
		public List<Candidate> Candidates { get; set; } = new();
	}
	public sealed class Seat {
		public string Id { get; set; }
		public SpinTier Tier { get; set; }
		public string Source { get; set; }
		public int TrialStart { get; set; } = -1;
	}
	public sealed class Result {
		public List<Seat> Seats { get; set; } = new();
		public Dictionary<string, string> Rejections { get; set; } = new();
		public float ReaddCutoff { get; set; }
	}
	public sealed class Capture {
		public Input Input { get; set; }
		public Result Result { get; set; }
	}
	private static bool CanTakeResearchSeat(Candidate candidate, Input meeting) {
		bool newOffer = candidate.ResearchOffer && !candidate.ResearchHistory;
		if (candidate.Rejection != null)
			return newOffer && candidate.TipMayAudition && candidate.Rejection is ("awaiting-arrival" or "city-not-reached");
		return newOffer || (candidate.ResearchActive && meeting.Week - candidate.ResearchStart < meeting.ResearchWeeks);
	}
	// Audit only. Find the first representable score that survives the entire meeting,
	// including late re-add challenges. Keep admission bids and all rivals fixed.
	internal static float? GraduationThreshold(Input input, Candidate candidate) {
		if (!candidate.ActiveTrial || candidate.Rejection != null || candidate.Readd) return null;
		float original = candidate.Score;
		bool Graduates(float score) {
			candidate.Score = score;
			return Resolve(input).Seats.Any(s => s.Id == candidate.Id && s.Source == "graduated");
		}
		try {
			if (!Graduates(float.MaxValue)) return null;
			int low = 0, high = BitConverter.SingleToInt32Bits(float.MaxValue);
			// Nonnegative IEEE floats sort in the same order as their integer bits.
			while (high - low > 1) {
				int mid = low + (high - low) / 2;
				if (Graduates(BitConverter.Int32BitsToSingle(mid))) high = mid;
				else low = mid;
			}
			return BitConverter.Int32BitsToSingle(high);
		} finally {
			candidate.Score = original;
		}
	}

	public static Result Resolve(Input input) {
		var result = new Result();
		var seated = new HashSet<string>(StringComparer.Ordinal);
		void Add(Candidate c, SpinTier tier, string source) {
			seated.Add(c.Id);
			result.Seats.Add(new Seat { Id = c.Id, Tier = tier, Source = source,
				TrialStart = source == "research-trial" ? (c.ResearchActive ? c.ResearchStart : input.Week)
					: source is "trial" or "name-trial" ? (c.ActiveTrial ? c.TrialStart : input.Week) : c.TrialStart });
		}
		var eligible = input.Candidates.Where(c => c.Rejection == null).ToList();
		int high = input.High, mid = input.Mid, light = input.Light;
		int researchSlots = Math.Min(input.ResearchSlots, light);
		light -= researchSlots;
		int slots = input.PickSlots;
		if (!input.Extra) {
			if (input.PickTier == SpinTier.High) { slots = Math.Min(slots, high); high -= slots; }
			else if (input.PickTier == SpinTier.Mid) { slots = Math.Min(slots, mid); mid -= slots; }
			else { slots = Math.Min(slots, light); light -= slots; }
		}
		int advocacy = input.AdvocacySlots;
		foreach (string id in input.Advocacy) {
			if (advocacy <= 0 || light <= 0) break;
			// A player's explicit commitment retains its existing override of circulation/cooldown.
			var c = input.Candidates.Find(c => c.Id == id && c.Rejection != "format");
			if (c == null || seated.Contains(id)) continue;
			Add(c, SpinTier.Light, "advocacy"); light--; advocacy--;
		}
		// Station track record: continuing holds and new adds reserve Light seats before the ranked fill.
		// A held or added record that ranks into the sheet on its own takes a ranked seat instead.
		List<Candidate> track = null;
		int trackReserve = 0;
		if (input.TrackRecordSlots > 0) {
			track = eligible.Where(c => c.Prior != SpinTier.None && c.TrackHoldStart is int start && input.Week - start < c.HoldLength(input))
				.OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
			track.AddRange(eligible.Where(c => c.TrackAdded && c.Prior == SpinTier.None)
				.OrderByDescending(c => c.TrackCredit).ThenBy(c => c.Id, StringComparer.Ordinal).Take(input.TrackRecordSlots));
			trackReserve = Math.Min(track.Count, light);
			if (input.LimitTrackHolds) trackReserve = Math.Min(trackReserve, input.TrackRecordSlots);
			light -= trackReserve;
		}
		string RankedSource(Candidate c) => c.ResearchActive ? "research-graduated" : c.ActiveTrial ? "graduated"
			: c.TrackHoldStart is int start && input.Week - start == c.HoldLength(input) ? "track-record-graduated" : "ranked";
		var primary = eligible.Where(c => !c.Readd && c.Score > 0 && (!c.ResearchHistory || c.ResearchAccepted)).ToList();
		primary.Sort((a, b) => b.Score.CompareTo(a.Score));
		int filled = 0;
		foreach (var c in primary) {
			if (seated.Contains(c.Id)) continue;
			if (filled >= high + mid + light) break;
			Add(c, filled < high ? SpinTier.High : filled < high + mid ? SpinTier.Mid : SpinTier.Light, RankedSource(c));
			filled++;
		}
		if (trackReserve > 0) {
			foreach (var c in track) {
				if (trackReserve <= 0) break;
				if (seated.Contains(c.Id)) continue;
				Add(c, SpinTier.Light, "track-record"); trackReserve--;
			}
			// Unused reservations return to the ranked fill.
			foreach (var c in primary) {
				if (trackReserve <= 0) break;
				if (seated.Contains(c.Id)) continue;
				Add(c, SpinTier.Light, RankedSource(c)); trackReserve--;
			}
		}
		foreach (var c in input.Candidates.Where(c => CanTakeResearchSeat(c, input))
			.OrderByDescending(c => c.ResearchActive).ThenByDescending(c => c.ResearchScore).ThenBy(c => c.Id, StringComparer.Ordinal)) {
			if (researchSlots <= 0) break;
			if (seated.Contains(c.Id)) continue;
			Add(c, SpinTier.Light, "research-trial"); researchSlots--;
		}
		if (input.ListenerRequests) {
			foreach (var c in eligible.Where(c => c.ActiveTrial && c.ListenerRequestSupport > 0 && !c.ResearchHistory
				&& (input.MaxRequestWeeks <= 0 || c.TrialStart >= 0 && input.Week - c.TrialStart < input.MaxRequestWeeks))
				.OrderByDescending(c => c.ListenerRequestSupport).ThenBy(c => c.Id, StringComparer.Ordinal)) {
				if (slots <= 0) break;
				if (seated.Contains(c.Id)) continue;
				Add(c, input.PickTier, "request-continued"); slots--;
			}
		}
		// Continuing probation has priority over new admissions, after merit-based graduation.
		var picks = eligible.Where(c => !c.ResearchHistory && (input.TrialWeeks > 0
			? c.ActiveTrial && input.Week - c.TrialStart < input.TrialWeeks || c.Admit && c.PickScore > 0
			: c.Admit && c.PickScore > 0)).ToList();
		picks.Sort((a, b) => {
			if (input.TrialWeeks > 0 && a.ActiveTrial != b.ActiveTrial) return a.ActiveTrial ? -1 : 1;
			if (input.PreferFitTrials && a.NameTrial != b.NameTrial) return a.NameTrial ? 1 : -1;
			return b.PickScore.CompareTo(a.PickScore);
		});
		foreach (var c in picks) {
			if (slots <= 0) break;
			if (seated.Contains(c.Id)) continue;
			Add(c, input.PickTier, c.NameTrial ? "name-trial" : "trial"); slots--;
		}
		// Reserved and advocacy seats are protected; re-adds challenge only ordinary Light seats.
		// Unfilled reservations remain reserved, matching the admission capacity contract.
		var lightSeats = result.Seats.Where(s => s.Tier == SpinTier.Light && (s.Source == "ranked" || s.Source == "graduated" || s.Source == "research-graduated" || s.Source == "track-record-graduated")).ToList();
		int free = light - lightSeats.Count;
		var scores = eligible.ToDictionary(c => c.Id, c => c.Score, StringComparer.Ordinal);
		float Cutoff() => Math.Max(.05f, lightSeats.Count == 0 ? .05f : lightSeats.Min(s => scores[s.Id]) * input.ReaddMargin);
		result.ReaddCutoff = Cutoff();
		var readds = eligible.Where(c => c.Readd && c.Score > 0 && (!c.ResearchHistory || c.ResearchAccepted)).ToList();
		readds.Sort((a, b) => b.Score.CompareTo(a.Score));
		foreach (var c in readds) {
			if (seated.Contains(c.Id) || c.Score < Cutoff()) continue;
			if (free <= 0) {
				var weakest = lightSeats.OrderBy(s => scores[s.Id]).FirstOrDefault();
				if (weakest == null) continue;
				result.Seats.Remove(weakest); seated.Remove(weakest.Id); lightSeats.Remove(weakest);
			} else free--;
			Add(c, SpinTier.Light, "readd"); lightSeats.Add(result.Seats[^1]);
		}
		foreach (var c in input.Candidates) if (!seated.Contains(c.Id))
			result.Rejections[c.Id] = c.Rejection ?? (c.Readd ? "readd-cutoff" : c.ActiveTrial ? "trial-expired-or-capacity" : "below-cutoff");
		return result;
	}
}
