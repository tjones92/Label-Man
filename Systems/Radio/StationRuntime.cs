using System.Collections.Generic;

public enum SpinTier { None, Light, Mid, High }

/// <summary>
/// All mutable per-station state (design doc b). Lives on the ~63 station objects, NOT on the
/// ~3,500 RegionalRecordData instances - the many-to-many playlist relationship is materialized
/// only station->record (sparse), never record->station.
///
/// PHASE NOTE: break-claim tracking (design doc c) is added in Phase 4; the base rotation +
/// relationship + reputation state is here from Phase 1 so roster generation and the aggregation
/// have somewhere to hang their weather.
/// </summary>
[System.Text.Json.Serialization.JsonObjectCreationHandling(System.Text.Json.Serialization.JsonObjectCreationHandling.Populate)]
public sealed class StationRuntime {
	// recordId -> current tier. Sparse: only records this station actually plays (~35 entries).
	public readonly Dictionary<string, SpinTier> playlist = new(System.StringComparer.Ordinal);
	// recordId -> weeks the record has been in THIS station's rotation (drives burn).
	public readonly Dictionary<string, int> weeksInPlaylist = new(System.StringComparer.Ordinal);
	// recordId -> week this station last dropped it (drives re-add hysteresis).
	public readonly Dictionary<string, int> droppedOnWeek = new(System.StringComparer.Ordinal);

	// Trial history prevents restarting an expired or graduated audition.
	public readonly Dictionary<string, int> trialStartedWeek = new(System.StringComparer.Ordinal);
	// --station-track-record: recordId -> week of this station's track-record add (the hold start), or
	// StationTrackRecord.Declined / BlockedBeforeArrival. Absent until the station first weighs the record.
	public readonly Dictionary<string, int> trackRecordWeek = new(System.StringComparer.Ordinal);
	public readonly HashSet<string> activeTrials = new(System.StringComparer.Ordinal);
	public readonly HashSet<string> activeNameTrials = new(System.StringComparer.Ordinal);
	public readonly HashSet<string> requestContinuations = new(System.StringComparer.Ordinal);
	// A station can receive one word-of-mouth recommendation per title, including a tip it declined.
	public readonly HashSet<string> heardDjTips = new(System.StringComparer.Ordinal);
	public readonly Dictionary<string, int> sustainedWeeks = new(System.StringComparer.Ordinal);

	// Relationships (the cultivation surface).
	public readonly Dictionary<string, float> labelRapport = new(System.StringComparer.Ordinal);
	public readonly Dictionary<string, float> artistLoyalty = new(System.StringComparer.Ordinal);
	public StationActMemory actMemory;
	// --station-track-record credit: this station's own decayed, tier-weighted rotation per act.
	public StationActMemory trackMemory;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public StationPreference preference;

	// Break-claims (design doc c): records this station committed to (High tier) while they were
	// still nationally un-validated, with the evidence to judge prescience retroactively. Settled at
	// the payoff (a genuine, regionally-sourced national hit) into reputation.
	public readonly Dictionary<string, BreakClaim> breakClaims = new(System.StringComparer.Ordinal);

	public struct BreakClaim {
		public int firstHighWeek;             // sim week this station first put it in High rotation
		public int chartPosAtFirstHigh;       // national chart position at commit (0 = uncharted)
		public float regionalStrengthAtClaim; // the record's regional breakout strength when committed
		public bool settled;                  // credit already paid for this record
	}

	// Lifecycle reputation.
	public float reputation = 0.5f;
	public float reachModifier = 1f;   // derived from reputation; multiplies effective reach
	public float scandalHeat;          // payola exposure, decays

	public float Rapport(string labelId) =>
		labelId != null && labelRapport.TryGetValue(labelId, out float v) ? v : 0f;
	public float Loyalty(string artistId) =>
		artistId != null && artistLoyalty.TryGetValue(artistId, out float v) ? v : 0f;
	public SpinTier TierOf(string recordId) =>
		recordId != null && playlist.TryGetValue(recordId, out SpinTier t) ? t : SpinTier.None;
}
