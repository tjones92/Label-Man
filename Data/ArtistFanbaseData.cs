using System.Collections.Generic;
using System.Text.Json.Serialization;

// Audience equivalents, not identified people or cumulative units. Sparse regional/segment cohorts.
public sealed class ArtistFanbaseData {
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public Dictionary<string, FandomMemory> fandom;
	public Dictionary<string, Dictionary<string, double>> regions = new();
	// Fan cells (BandFameRedesignDirective.md §3.1, Phase 1, observe-only): each region x segment head split by birth
	// cohort (FanCohorts order). Always rescaled to sum to its regions entry; nothing but telemetry reads it.
	public Dictionary<string, Dictionary<string, double[]>> cells = new();
	// Female fraction of each birth cohort. Proportional attrition leaves fractions unchanged.
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public Dictionary<string, Dictionary<string, double[]>> femaleShares;
	// Fame claims (BandFameRedesignDirective.md §3.2, Phase 1, observe-only): region -> segment -> holder ("name", "unit",
	// "m:<personId>") -> head mass by cohort, summing to the cell. Group acts only. See FameClaims.
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public Dictionary<string, Dictionary<string, Dictionary<string, double[]>>> claims;
	// --fame-claims (Phase 2): the act's end has been settled as one event (§3.7); later departures move nothing.
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
	public bool endSettled;
	public int lastDecayWeek;
	public int lastSettlementWeek = -1;
	public double openingHeads, recruitedHeads, departedHeads;
	public double newHeadsThisWeek, returningPurchasesThisWeek;
}

// A leaver's fans while they have no act (BandFameRedesignDirective.md §3.5, --fame-claims). Keyed like the act's
// stores; decays at the fanbase half-life from sinceWeek until it lands on the person's next act. The parent's quality
// and hit-date snapshot is what a solo act built on it starts from (§3.3 C and D).
public sealed class PortableFame {
	public ArtistFanbaseData fans = new();
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public Dictionary<string, FollowingRegion> following;
	public string fromArtistId;
	public int sinceWeek;
	/// <summary>The leaver's act-level claim, and their share of the act's member claims.</summary>
	public double claim, memberShare;
	public float reputation, criticalAcclaim, momentum;
	public int hitCadenceLastTop40Week, hypeLastTop40Week, hypeLastTop10Week, seniorCoolingLastTop40Week;
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public Dictionary<string, float> regard;
}

// A title can sell once to each member of its launch cohort. Its own success cannot refill that cohort.
public sealed class FanReleaseAudience {
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public float[] drawShifts;
	[JsonIgnore] internal CellExposure.ReleaseReplay replay;
	[JsonIgnore] internal float[] uniformShifts;
	public int launchWeek;
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
	public double soundContinuity;
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
	public bool staggeredPriority;
	public Dictionary<string, FanReleaseRegion> regions = new();
}

public sealed class FanReleaseRegion {
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public double[] commitment;
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
	public double committedShare;
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
	public double circleShare;
	[JsonIgnore] public double rushPending;
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
	public double rushPurchased;
	// The act's earned regional affinity frozen before this release can change it.
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public float[] affinity;
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public double[] buyerMix;
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public double[][] relationshipMix;
	[JsonIgnore] internal double[] recruitmentWeights;
	[JsonIgnore] internal bool profileReported;
	public Dictionary<string, double> initial = new();
	public Dictionary<string, double> purchased = new();
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
	public float knowsShare;
	// --player-fanbase: fans served out of the trunk since the last weekly settlement.
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
	public double trunkFans;
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public double? likeHeads;
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public double? knowsOnlyHeads;
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
	public double likePurchased, fanTaste;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public double? expectedContinuity;
	/// <summary>--name-recognition-floor: the knows and likes rungs' response floor captured at launch, as a share of
	/// the connected response.</summary>
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
	public double nameFloor;
	/// <summary>--cell-currency: the region's currency among people who know the act's name, captured at launch.</summary>
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
	public double cellCurrency;
	[JsonIgnore] public double likeRaw;
	[JsonIgnore] public double listenerLikeRaw;
	[JsonIgnore] public double coldLikeShare, floorStrangerShare, floorLikeShare;
	[JsonIgnore] public double coldLikeRaw, floorStrangerRaw, floorColdLikeRaw;
	[JsonIgnore] public Dictionary<string, double> priorityPending = new();
	[JsonIgnore] public double priorityRaw;
	[JsonIgnore] public int priorityCleared;
	[JsonIgnore] public Dictionary<string, double> pending = new();
	[JsonIgnore] public double anonymousRaw, fanRaw, clearedFans;
}
