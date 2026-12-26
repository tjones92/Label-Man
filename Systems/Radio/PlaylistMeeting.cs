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
		internal void Reset() {
			Id = null;
			Prior = SpinTier.None;
			Score = 0f;
			PickScore = 0f;
			Readd = false;
			Admit = false;
			ActiveTrial = false;
			NameTrial = false;
			Audition = null;
			ListenerRequestSupport = 0f;
			SameSongMultiplier = null;
			TrialStart = -1;
			Rejection = null;
			LocalRank = 0;
			ReleaseAge = 0;
			LaunchExposed = false;
			ExposureAge = 0;
			ExposureCause = null;
			ResearchOffer = false;
			TipMayAudition = false;
			ResearchActive = false;
			ResearchHistory = false;
			ResearchAccepted = false;
			ResearchStart = -1;
			ResearchScore = 0f;
			TrackCredit = 0f;
			TrackEligible = false;
			TrackAdded = false;
			TrackHoldStart = null;
			LocalHoldWeeks = null;
			RequestedExtension = false;
		}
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
		internal void Reset() {
			Week = 0;
			Year = 0;
			StationId = null;
			City = null;
			RegionId = null;
			RankWeek = 0;
			High = 0;
			Mid = 0;
			Light = 0;
			PickSlots = 0;
			PickTier = SpinTier.None;
			Extra = false;
			TrialWeeks = 0;
			PreferFitTrials = false;
			ListenerRequests = false;
			MaxRequestWeeks = 0;
			ReaddMargin = 1.2f;
			AdvocacySlots = 0;
			ResearchSlots = 0;
			ResearchWeeks = 3;
			TrackRecordSlots = 0;
			TrackHoldWeeks = 0;
			LimitTrackHolds = false;
			Advocacy.Clear();
			Candidates.Clear();
		}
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

	[ThreadStatic] private static HashSet<string> seatedScratch;
	[ThreadStatic] private static List<Candidate> eligibleScratch;
	[ThreadStatic] private static List<Candidate> primaryScratch;
	[ThreadStatic] private static List<Candidate> picksScratch;
	[ThreadStatic] private static List<Candidate> readdsScratch;
	[ThreadStatic] private static List<Seat> lightSeatsScratch;
	[ThreadStatic] private static Dictionary<string, float> scoresScratch;

	private static Seat FindWeakestLightSeat(List<Seat> lightSeats, Dictionary<string, float> scores) {
		if (lightSeats.Count == 0) return null;
		Seat weakest = lightSeats[0];
		float minScore = scores[weakest.Id];
		for (int i = 1; i < lightSeats.Count; i++) {
			Seat s = lightSeats[i];
			float score = scores[s.Id];
			if (score < minScore) {
				minScore = score;
				weakest = s;
			}
		}
		return weakest;
	}

	public static Result Resolve(Input input, bool recordRejections = true) {
		var result = new Result();
		var seated = seatedScratch ??= new HashSet<string>(StringComparer.Ordinal);
		seated.Clear();
		void Add(Candidate c, SpinTier tier, string source) {
			seated.Add(c.Id);
			result.Seats.Add(new Seat { Id = c.Id, Tier = tier, Source = source,
				TrialStart = source == "research-trial" ? (c.ResearchActive ? c.ResearchStart : input.Week)
					: source is "trial" or "name-trial" ? (c.ActiveTrial ? c.TrialStart : input.Week) : c.TrialStart });
		}
		var eligible = eligibleScratch ??= new List<Candidate>();
		eligible.Clear();
		var allCandidates = input.Candidates;
		for (int i = 0; i < allCandidates.Count; i++) {
			var c = allCandidates[i];
			if (c.Rejection == null) eligible.Add(c);
		}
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
			var c = allCandidates.Find(c => c.Id == id && c.Rejection != "format");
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
		var primary = primaryScratch ??= new List<Candidate>();
		primary.Clear();
		for (int i = 0; i < eligible.Count; i++) {
			var c = eligible[i];
			if (!c.Readd && c.Score > 0 && (!c.ResearchHistory || c.ResearchAccepted)) primary.Add(c);
		}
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
		if (researchSlots > 0) {
			foreach (var c in allCandidates.Where(c => CanTakeResearchSeat(c, input))
				.OrderByDescending(c => c.ResearchActive).ThenByDescending(c => c.ResearchScore).ThenBy(c => c.Id, StringComparer.Ordinal)) {
				if (researchSlots <= 0) break;
				if (seated.Contains(c.Id)) continue;
				Add(c, SpinTier.Light, "research-trial"); researchSlots--;
			}
		}
		if (input.ListenerRequests && slots > 0) {
			foreach (var c in eligible.Where(c => c.ActiveTrial && c.ListenerRequestSupport > 0 && !c.ResearchHistory
				&& (input.MaxRequestWeeks <= 0 || c.TrialStart >= 0 && input.Week - c.TrialStart < input.MaxRequestWeeks))
				.OrderByDescending(c => c.ListenerRequestSupport).ThenBy(c => c.Id, StringComparer.Ordinal)) {
				if (slots <= 0) break;
				if (seated.Contains(c.Id)) continue;
				Add(c, input.PickTier, "request-continued"); slots--;
			}
		}
		// Continuing probation has priority over new admissions, after merit-based graduation.
		if (slots > 0) {
			var picks = picksScratch ??= new List<Candidate>();
			picks.Clear();
			for (int i = 0; i < eligible.Count; i++) {
				var c = eligible[i];
				if (!c.ResearchHistory && (input.TrialWeeks > 0
					? c.ActiveTrial && input.Week - c.TrialStart < input.TrialWeeks || c.Admit && c.PickScore > 0
					: c.Admit && c.PickScore > 0))
					picks.Add(c);
			}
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
		}
		// Reserved and advocacy seats are protected; re-adds challenge only ordinary Light seats.
		// Unfilled reservations remain reserved, matching the admission capacity contract.
		var lightSeats = lightSeatsScratch ??= new List<Seat>();
		lightSeats.Clear();
		for (int i = 0; i < result.Seats.Count; i++) {
			var s = result.Seats[i];
			if (s.Tier == SpinTier.Light && (s.Source == "ranked" || s.Source == "graduated" || s.Source == "research-graduated" || s.Source == "track-record-graduated"))
				lightSeats.Add(s);
		}
		int free = light - lightSeats.Count;
		var readds = readdsScratch ??= new List<Candidate>();
		readds.Clear();
		for (int i = 0; i < eligible.Count; i++) {
			var c = eligible[i];
			if (c.Readd && c.Score > 0 && (!c.ResearchHistory || c.ResearchAccepted)) readds.Add(c);
		}
		Dictionary<string, float> scores = null;
		if (readds.Count > 0 || lightSeats.Count > 0) {
			scores = scoresScratch ??= new Dictionary<string, float>(StringComparer.Ordinal);
			scores.Clear();
			for (int i = 0; i < eligible.Count; i++) {
				var c = eligible[i];
				scores[c.Id] = c.Score;
			}
		}
		float Cutoff() {
			if (lightSeats.Count == 0) return .05f;
			Seat weakest = FindWeakestLightSeat(lightSeats, scores);
			return Math.Max(.05f, scores[weakest.Id] * input.ReaddMargin);
		}
		result.ReaddCutoff = Cutoff();
		if (readds.Count > 0) {
			readds.Sort((a, b) => b.Score.CompareTo(a.Score));
			foreach (var c in readds) {
				if (seated.Contains(c.Id) || c.Score < Cutoff()) continue;
				if (free <= 0) {
					var weakest = FindWeakestLightSeat(lightSeats, scores);
					if (weakest == null) continue;
					result.Seats.Remove(weakest); seated.Remove(weakest.Id); lightSeats.Remove(weakest);
				} else free--;
				Add(c, SpinTier.Light, "readd"); lightSeats.Add(result.Seats[^1]);
			}
		}
		if (recordRejections) {
			for (int i = 0; i < allCandidates.Count; i++) {
				var c = allCandidates[i];
				if (!seated.Contains(c.Id))
					result.Rejections[c.Id] = c.Rejection ?? (c.Readd ? "readd-cutoff" : c.ActiveTrial ? "trial-expired-or-capacity" : "below-cutoff");
			}
		}
		return result;
	}
}
