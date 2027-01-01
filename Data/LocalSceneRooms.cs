using System;
using System.Collections.Generic;

public enum SceneRoomKind { Club, ListeningRoom, Coffeehouse, CommunityHall, Roadhouse, TradeEvent, TeenHop }
public enum SceneBillStatus { Scheduled, Performed, Cancelled }

public sealed record SceneRoomProfile(string Id, string PlaceId, string Name, SceneRoomKind Kind,
    PlayerDesk.ScoutingVenue Category, string Community, string LateCommunity, string Source,
    IReadOnlyList<GenreFamily> Families, IReadOnlyList<DayOfWeek> Nights, int OpenHour, int CloseHour,
    int Capacity, float Admission, string ContactId, string ContactName) {
    public bool Fictional => true;
    public int FromYear => 1960;
    public int ThroughYear => 1969;
    public bool IsPerformance => Kind != SceneRoomKind.TradeEvent;
    /// <summary>The booker's name with the role and room, for provenance lines that must say who could know.</summary>
    public string ContactTitle => $"{ContactName}, booker at {Name}";
    public string Programming(int year) => SceneRoomProgrammes.Enabled && IsPerformance ? SceneRoomProgrammes.Describe(this, year) : year < 1965 ? Community : LateCommunity;
}

public sealed class SceneSetSong {
    public string SongId { get; set; }
    public string Title { get; set; }
    public Genre Genre { get; set; }
    public bool Original { get; set; }
    public SongContentContext ContentContext { get; set; }
}
public sealed class SceneAppearance {
    public ScenePerformanceSnapshot Performance { get; set; }
    public string ArtistId { get; set; }
    public List<string> PersonIds { get; set; } = new();
    public string Role { get; set; }
    public int StartHour { get; set; }
    public int EndHour { get; set; }
    public bool Residency { get; set; }
    public SceneBillStatus Status { get; set; }
    public string CancellationReason { get; set; }
    public float Fee { get; set; }
    public List<SceneSetSong> Set { get; set; } = new();
    /// <summary>House-band players backing the act (not members of it). Null on older saves.</summary>
    public List<string> BackingPersonIds { get; set; }
    /// <summary>On the road from another town (TouringOnStageDirective.md §3): its road fee is its pay. Null for a local act.</summary>
    public bool? Visitor { get; set; }
    /// <summary>A visiting name closing the night, with locals opening. Null otherwise.</summary>
    public bool? Headliner { get; set; }
}
public sealed class SceneBill {
    public string Id { get; set; }
    public string RoomId { get; set; }
    public int Day { get; set; }
    public int Year { get; set; }
    public int StartHour { get; set; }
    public int EndHour { get; set; }
    /// <summary>The room's capacity when the bill was made (0 on bills saved before live calibration).</summary>
    public int Capacity { get; set; }
    public int ExpectedAudience { get; set; }
    public int Attendance { get; set; }
    public float GrossReceipts { get; set; }
    public SceneBillStatus Status { get; set; }
    public string Response { get; set; }
    public List<SceneAppearance> Appearances { get; set; } = new();
}
public sealed class SceneEngagement {
    public string RoomId { get; set; }
    public string ArtistId { get; set; }
    public int StartDay { get; set; }
    public int ThroughDay { get; set; }
}
public sealed class SceneWorkAccount {
    public string ArtistId { get; set; }
    public string PersonId { get; set; }
    public int Year { get; set; }
    public float StageHours { get; set; }
    public float FeeShare { get; set; }
    public float AttributedHours { get; set; }
    public float BackgroundHours { get; set; }
    public float UnbudgetedHours { get; set; }
    public float AttributedRoadHours { get; set; }
    public float BackgroundRoadHours { get; set; }
    /// <summary>House-band work backing ArtistId, which is not this person's own act.</summary>
    public bool Backing { get; set; }
}
public sealed class SceneRoomStanding {
    public string RoomId { get; set; }
    public string ArtistId { get; set; }
    public int Shows { get; set; }
    public int LastDay { get; set; }
    /// <summary>Appearances before the calendar began (the world-start pre-roll). History the room remembers;
    /// never counted toward a live bill's expected audience. Zero on legacy saves.</summary>
    public int PriorShows { get; set; }
    /// <summary>The room's record of who came in for this act (Phase 5): sets attributed, people who came for them, and the
    /// share of the room that stayed, summed. Zero on older saves.</summary>
    public int DrawSets { get; set; }
    public int DrawTotal { get; set; }
    public float StayedTotal { get; set; }
}
public sealed class SceneRoomSaveData {
    public long ConversationOrdinal { get; set; }
    public List<SceneConversation> Conversations { get; set; } = new();
    public int SchemaVersion { get; set; } = 1;
    public int ContentVersion { get; set; } = 1;
    public int LastScheduledWeek { get; set; } = -1;
    public int LastResolvedDay { get; set; } = -1;
    public int LastResolvedHour { get; set; } = -1;
    /// <summary>Weeks of room history pre-rolled at world start; zero on legacy saves and with the prewarm off.</summary>
    public int PriorWeeks { get; set; }
    // Current and following calendar week only. Lifetime counters are sparse ID-based summaries.
    public List<SceneBill> Bills { get; set; } = new();
    public List<SceneEngagement> Engagements { get; set; } = new();
    public List<SceneWorkAccount> Work { get; set; } = new();
    public List<SceneRoomStanding> Standing { get; set; } = new();
    public long CompletedPerformances { get; set; }
    /// <summary>House-band regulars: shows each player has backed in each room.</summary>
    public List<SceneHouseBandStanding> HouseStanding { get; set; } = new();
    /// <summary>Early-game §6.3: nights a booker gave the player's act. Empty in every AI-only world.</summary>
    public List<SceneBooking> Bookings { get; set; } = new();
    /// <summary>Early-game §6.3: what each booker last said to the player about an act, so a no stands until something changes.</summary>
    public List<SceneBookerPitch> BookerPitches { get; set; } = new();
    /// <summary>TouringOnStageDirective.md: sets each room wanted and no local act could play, by week (the last four). Null with the switch off.</summary>
    public List<SceneOpenWork> OpenWork { get; set; }
    /// <summary>TouringOnStageDirective.md: where each touring act is, this block. Null with the switch off and on older saves.</summary>
    public List<RoadTour> Tours { get; set; }
    /// <summary>The last room week whose tours have been routed.</summary>
    public int? LastRoutedWeek { get; set; }
}

/// <summary>Sets a room drew a music for in one week, with no local act able to play them.</summary>
public sealed class SceneOpenWork {
    public int Week { get; set; }
    public string RoomId { get; set; }
    public int Music { get; set; }
    public int Sets { get; set; }
}
/// <summary>One act's four weeks away: named stops, and a count of nights played in places the game doesn't show.</summary>
public sealed class RoadTour {
    public string ArtistId { get; set; }
    public string HomeId { get; set; }
    public int FirstWeek { get; set; }
    public bool Package { get; set; }
    public List<RoadStop> Stops { get; set; } = new();
    /// <summary>Nights out of sight, per week of the block.</summary>
    public int[] Elsewhere { get; set; } = new int[4];
    public int HomeMiles { get; set; }
    public int HomeDriveDays { get; set; }
    /// <summary>An overseas act's flight to New York, one way. Null for everyone who lives here.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? CrossingMiles { get; set; }
    /// <summary>Set when the act signs with the player on the road: the last night of the stand it is finishing. Null otherwise.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? LastDay { get; set; }
}
public sealed class RoadStop {
    public string PlaceId { get; set; }
    /// <summary>Null for a theatre, auditorium or ballroom the game names only by its town.</summary>
    public string RoomId { get; set; }
    public List<int> Days { get; set; } = new();
    /// <summary>A name the room can pay: it closes and a local opens. Null for an act filling work no local can do, and for halls.</summary>
    public bool? Headline { get; set; }
    public int Miles { get; set; }
    /// <summary>Unpaid days on the road before the first night.</summary>
    public int DriveDays { get; set; }
    /// <summary>Flew out for the stand and back to where the tour left off. Null for everyone who drove.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? Flown { get; set; }
}
/// <summary>A night a room's booker agreed to give an act the player pitched. Placed on the bill when that week is
/// scheduled, under every ordinary rule; it can still fail to play, and says why.</summary>
public sealed class SceneBooking {
    public string RoomId { get; set; }
    public string ArtistId { get; set; }
    public string LabelId { get; set; }
    public int Day { get; set; }
    /// <summary>Scheduled until the week is billed; then Performed or Cancelled from the act's own appearance.</summary>
    public SceneBillStatus Status { get; set; }
    public bool Billed { get; set; }
    public string Note { get; set; }
    /// <summary>Early-game F5: one night of a residency the label booked, rather than a single night pitched.</summary>
    public bool Residency { get; set; }
    /// <summary>Early-game F5: the label's booking commission on the played set, taken once out of the act's fee before
    /// the band splits it. Zero until the set is played and paid.</summary>
    public float Commission { get; set; }
    public bool CommissionCollected { get; set; }
}
public sealed class SceneBookerPitch {
    public string RoomId { get; set; }
    public string ArtistId { get; set; }
    public string LabelId { get; set; }
    public int Day { get; set; }
    public bool Accepted { get; set; }
    /// <summary>The act's shows in the room when it was pitched: a no stands until this grows (or a term passes).</summary>
    public int ShowsAtPitch { get; set; }
}
public sealed class SceneHouseBandStanding {
    public string RoomId { get; set; }
    public string PersonId { get; set; }
    public int Shows { get; set; }
    public int LastDay { get; set; }
}
