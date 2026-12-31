using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The player's side of the desk: a thin, deliberately barebones vertical slice of the
/// label loop -- scout, sign, write, cut, release -- driven entirely by the player
/// spending hours out of the working day.
///
/// The player's label is a real <see cref="AILabel"/> registered with ChartManager and
/// CompetitorManager, so it charts, earns, and pays overhead on exactly the same rails as
/// every AI label. What it does NOT do is decide for itself: the AI's weekly release roll,
/// daily talent market, monthly roster review, and independent-distribution pursuit all
/// skip player-owned labels, and every one of those decisions is instead an action here.
/// </summary>
public partial class PlayerDesk : Node {
	public static PlayerDesk Instance { get; private set; }

	// Hour costs. These lean on ActionCosts so the desk stays on the same clock as the
	// rest of the game rather than inventing a second economy of time.
	public const int ScoutHours = ActionCosts.QuickMeeting;         // 2 -- catch a set with time left for a second look
	public const int FollowUpMinutes = 60;                          // a second look and a talk
	public const int DistributionDealMinutes = 180;                 // making the rounds for a pressing-and-distribution deal
	public const int PushoverSignMinutes = 45;                      // an easy act signs over one short meeting
	public const int WriteHours = ActionCosts.Songwriting;          // 4 -- a writing session
	public const int DistributionMinutes = 120;                     // travel and pitch a house
	public const int ScheduleMinutes = 20;                          // booking the release
	public const int TeachHours = ActionCosts.QuickMeeting;         // 2 -- sitting the act down to start a cover
	public const int CommissionMinutes = 45;                        // putting the brief to a writer
	public const int CommissionDeliveryDays = MaterialPreparationService.CommissionDeliveryDays;
	public const float CommissionFee = MaterialPreparationService.CommissionFee;
	public const int ArtistBuyInMinutes = 30;                       // sit the act down and hand off the cartons

	// Inbound demand (directive §4): thresholds and pacing for "they called me." All read off real
	// regional chart state (RecordRuntimeData.regionalData) and the player's own stop roster -- never a
	// parallel buzz meter (§4.1).
	private const int CallExpiryWeeks = 3;              // unanswered, they fill it from someone else or forget
	private const int SoldOutOnHandThreshold = 3;        // a known account this thin, with real demand, calls
	private const float StrangerAwarenessThreshold = 0.22f;  // regional awareness that makes a never-visited shop plausible
	private const float StrangerRadioThreshold = 0.15f;      // regional radioPlay that does the same
	private const float StrangerCallChancePerWeek = 0.35f;   // even with real signal, not every week rings
	// Stranger calls per record per week: one, more only for a record breaking in several markets at once
	// (StrangerCallAllowance in PlayerDesk.TradePress.cs). Keeps the office list legible until there's a real flood.
	// A shop or op calling and getting no answer is not that out of the ordinary -- one miss barely dents
	// it. What actually costs you is a pattern: the penalty compounds with each consecutive unanswered
	// call at the same stop, capped so a bad month is bruising, not fatal to the account.
	private const float MissedCallBasePenalty = 0.015f;
	private const float MissedCallMaxPenalty = 0.12f;
	// ServiceStop's relationship tick: the full number is the biggest in the game and is earned by an
	// actual service call (stock left, or money collected). A courtesy stop at a full shelf still counts
	// as showing your face -- it breaks a missed-call streak through TouchStop -- but it does not buy the
	// account. See CheckDailyApproach for the other half of the guard.
	// How many uncovered markets a single record has to prove itself in before the office reads it as a
	// national story rather than a regional one -- the point where walking into a P&D house is the move.
	private const int NationalBreakoutRegionCount = 3;
	private const float ServiceRelationshipGain = 0.08f;
	private const float ServiceCourtesyGain = 0.01f;

	// One-stop (directive §6): the metro counterparty, "locked as a customer until inbound demand
	// exists." Not an IndependentDistributor -- a lighter, player-only counterparty (§0/§12).
	private const float OneStopServedRelationshipFloor = 0.35f;  // "an op or dealer they already serve" -- friendly or better
	private const int OneStopCartonDefaultQty = 100;             // "the first 50-200 that move at once"
	private const int OneStopCartonMaxQty = 200;
	// Directive §2.6 (A2): a one-stop buys BELOW dealer price (0.63), then marks up to resell to
	// dealers and ops -- 0.58 was a dealer price wearing a one-stop's name (directive §5.6).
	private const float OneStopUnitPrice = 0.52f;
	public const int OneStopVisitMinutes = 45; // a sit-down, not a counter pitch
	private const int OneStopPaymentTermWeeks = 5;               // "net 30-45" (days) once trusted; COD on the first carton
	// Directive §4, R2: "exercisable within a window (~8-12 weeks)."
	private const int OneStopReturnWindowWeeks = 10;

	/// <summary>Directive §4, R2: "grant the one-stop a return privilege of returnAllowance (reuse the
	/// house band, 0.10-0.35)." A one-stop isn't a real IndependentDistributor -- no DistributionNetwork
	/// difficulty to price it off -- so this reuses the same NUMERIC band via a stable hash of the stop's
	/// own id, the same trick RolodexShifts.ShiftOf uses for a jock's day part: the same value every time
	/// you ask, across a save and load, with nothing new to persist.</summary>
	private static float OneStopReturnAllowance(string stopId) {
		int h = StableHash(stopId ?? "");
		return Mathf.Lerp(0.10f, 0.35f, (h % 1000) / 1000f);
	}

	private static int StableHash(string s) {
		unchecked {
			int h = 17;
			foreach (char c in s) h = h * 31 + c;
			return Math.Abs(h);
		}
	}

	// UI-facing mirrors of the private constants above (PlayerDeskPanel needs the numbers, not the logic).
	public static int OneStopCartonMax => OneStopCartonMaxQty;
	public static float OneStopUnitPriceForTest => OneStopUnitPrice;
	public static int OneStopCartonDefault => OneStopCartonDefaultQty;

	// People, first tier: contractors, never payroll (directive §7). No fixed weekly cost either one can
	// reach before the channel it serves has paid (invariant 5) -- the runner eats only a cut of what he
	// actually brings in, and the promo man is a one-off project fee, not a retainer.
	private const int RunnerUnlockReorderCount = 3;    // "persistent reorders in one city" -- successful Service calls, same town
	private const int RunnerUnlockCallCities = 2;      // "inbound calls in two cities the same week"
	public const int RunnerHandoffMinutes = 15; // hand him a carton at the office
	// 8-15% of his collections (directive §7); mid-band, taken directly off the net he brings in, the
	// instant it lands -- "paid when the shop pays," never a separate payroll line.
	private const float RunnerCommissionRate = 0.12f;
	private const float RunnerAcceptBase = 0.20f;   // worse than the player's own 0.35 (PitchAtStop)
	private const float RunnerAcceptSlope = 0.5f;   // worse than the player's own 0.6 slope
	private const float RunnerFamiliarityGain = 0.06f; // "rises on his accounts" -- his own curve, not stop.Relationship
	private const float RunnerRelationshipGain = 0.02f; // still your label's stock -- a small tick for the player too

	public static int RunnerUnlockReorders => RunnerUnlockReorderCount;
	public static int RunnerUnlockCities => RunnerUnlockCallCities;
	public static float RunnerCommission => RunnerCommissionRate;

	/// <summary>$25-75, or a point on the record (directive §7) -- the point option isn't built this pass;
	/// cash only. Escalating tiers buy more stations, not a bigger bribe per station.</summary>
	public enum ProjectPromoTier { Small, Medium, Large }
	public static float ProjectPromoCost(ProjectPromoTier tier) => tier switch {
		ProjectPromoTier.Small => 25f, ProjectPromoTier.Medium => 50f, ProjectPromoTier.Large => 75f, _ => 25f };
	private static int ProjectPromoStationCount(ProjectPromoTier tier) => tier switch {
		ProjectPromoTier.Small => 1, ProjectPromoTier.Medium => 2, ProjectPromoTier.Large => 3, _ => 1 };
	private static float ProjectPromoTierEffectiveness(ProjectPromoTier tier) => tier switch {
		ProjectPromoTier.Small => 0.30f, ProjectPromoTier.Medium => 0.45f, ProjectPromoTier.Large => 0.60f, _ => 0.30f };
	public const int ProjectPromoMinutes = 45; // briefing the promo man
	public const int ProjectPromoWeeks = 2;                        // "1-2 weeks" -- the long end
	// A local promo man, not connected muscle -- moderate cover, low severity-if-busted, unlike a mob-tied
	// IndiePromoter. Only the duration differs from that class's own defaults otherwise.
	private const float ProjectPromoDiscretion = 0.5f;
	private const float ProjectPromoMobConnection = 0.1f;

	// A cover is now worked up over several days, not learned on the spot: teaching costs a short setup at the
	// desk (TeachHours) and then the act rehearses on its own for this many days -- fewer the more capable the
	// act, scaled by musicianship/cohesion/studio craft in EstimateCoverLearnDays.
	public const int MinCoverLearnDays = MaterialPreparationService.MinCoverLearnDays;
	public const int MaxCoverLearnDays = MaterialPreparationService.MaxCoverLearnDays;

	// Working a town out of the trunk is, first, the drive to get there -- one-way hours off REAL road
	// miles at a period highway average. A far adjacent town can outrun a single day; that's the seam the
	// on-the-road model fills. Gas is charged round-trip.
	private const float GasPerMile = 0.02f;       // ~2c/mile: cheap gas, cheap car

	public const float FoundingCapital = 800f;
	public const int PlayerRosterCapacity = 6;

	/// <summary>Where the player went to hear acts. Each room draws a different crowd.</summary>
	public enum ScoutingVenue { ClubsAndRoadhouses, TheatresAndSupperClubs, HonkyTonks, IndustryMeets }

	/// <summary>
	/// One song in an act's live set, as the player heard it. This is what a period act
	/// actually walked in with -- a mix of a couple of their own numbers and the covers and
	/// standards everybody played -- and it is the material the label would cut, so it is the
	/// single biggest tell on the pad. Read values are the player's ear, not the truth.
	/// </summary>
	public sealed class RepertoireItem {
		public SongContentContext ContentContext;
		public string ReferenceMasterId;
		public string Title;
		/// <summary>"their own" / "cover" / "standard" -- how the song came to the act.</summary>
		public string SourceTag;
		public bool IsOriginal;
		/// <summary>Set for a cover/standard so the recording step (Phase 2) can find the song. Also set for a
		/// commissioned professional song, which is a real composition delivered by a writer to order.</summary>
		public string SongId;
		/// <summary>A professional song written to order and delivered into the set. Not the act's own writing
		/// and not a cover of a known song -- it records as professional material, but only after the player
		/// has seen it here. This is what makes commissioning "see it, then cut it" instead of blind.</summary>
		public bool IsCommission;
		public Genre Genre;
		public float ReadHook;
		public float ReadQuality;
		/// <summary>Once the act has cut this number, it's spent -- dropped from the studio's material list and
		/// shown in the set as recorded, linked to its record. <see cref="RecordedId"/> is the player record.</summary>
		public bool Recorded;
		public string RecordedId;
	}

	/// <summary>A cover the act is working up but doesn't have yet. Started by <see cref="TeachCover"/>; the act
	/// rehearses it on its own over several days (faster the more capable they are) and it lands in their
	/// repertoire on <see cref="ReadyDate"/> -- see <see cref="ProcessCoverRehearsals"/>. One per act at a time.</summary>
	public sealed class CoverRehearsal {
		public string ReferenceMasterId;
		public string ArtistId;
		public string SongId;
		public string Title;
		public string SourceTag;
		public Genre Genre;
		public float ReadHook;
		public float ReadQuality;
		public GameDate Started;
		public GameDate ReadyDate;
		// A commissioned professional song being written to order, not a cover being rehearsed. Same
		// pending-delivery machinery; it just lands as a commissioned repertoire item instead of a cover.
		public bool IsCommission;
	}

	/// <summary>One act the player looked at on a scouting trip, as the player sees them.</summary>
	public sealed class Prospect {
		public SimulatedArtist Artist;
		/// <summary>The player's read on the act, not its true quality. Better scouting narrows the gap.</summary>
		public float ReadQuality;
		/// <summary>How closely the descriptive read reflects the underlying quality. It narrows on a follow-up, never reveals the number.</summary>
		public float ReadConfidence;
		public float AskingAdvance;
		public string Note;
		public ScoutingVenue Venue;
		/// <summary>The town the act was found in -- it sets what they ask (see <see cref="CityProfile.AskScale"/>) and how
		/// hard rivals in that town circle them. Empty means the home office's town.</summary>
		public string CityId;
        public string SceneRoomId;
        public string SceneBillId;
        public string SourceConnectionId;
		/// <summary>The act's full live set. Only <see cref="HeardCount"/> of it is visible until follow-up.</summary>
		public readonly List<RepertoireItem> LiveSet = new();
		/// <summary>How many songs the player actually caught on the night, before a second look.</summary>
		public int HeardCount;
		/// <summary>A second look has been taken: the full set is legible and the read has tightened.</summary>
		public bool FollowedUp;
		/// <summary>What the second look changed, as sentences for the card, headline first. Null until a follow-up
		/// is taken; the numbers move on every follow-up but the descriptive bucket often does not, so this says so.</summary>
		public List<string> Learned;
		/// <summary>Titles the follow-up added to what the player has heard, so the set can mark them.</summary>
		public readonly HashSet<string> NewlyHeard = new();
		/// <summary>The label's opening offer, generated once when the player approaches. See <see cref="ApproachToSign"/>.</summary>
		public ContractTermSheet Baseline;
		/// <summary>Scouting the rough (§4.13): the Execution / Identity / Potential lines, built from tells only.</summary>
		public List<string> Rough;
		/// <summary>Terms the player last entered when a signing was refused for time or cash.</summary>
		public ContractTermSheet? Draft;
		public bool HasBaseline;
		/// <summary>How hard this act is to sign -- see SimTools/ContractNegotiationDirective.md Part 2.
		/// Pushover stays the single-click ContractForm; Firm/Hardball opens <see cref="Talk"/>.</summary>
		public NegotiationPosture Posture = NegotiationPosture.Pushover;
		/// <summary>The live negotiation scene, non-null only while a Firm/Hardball negotiation is open.</summary>
		public ContractTalk Talk;
		/// <summary>Set only when patience ran out at the table -- the act won't take a fresh approach until then.</summary>
		public GameDate? CooldownUntil;
		/// <summary>An easy act has already made its one counter; a second offer under the floor ends the talk.</summary>
		public bool PushoverCountered;
        public string BusinessDiscussionId;
	}

	/// <summary>A durable notebook entry for an unsigned act the label may want to approach later.</summary>
	public sealed class WatchNote {
		public SimulatedArtist Artist;
		public ScoutingVenue Venue;
		public GameDate LastSeen;
		public float ReadQuality;
		public float ReadConfidence;
		public float AskingAdvance;
		public string Note;
		public string CityId;
        public string SceneRoomId;
        public string SceneBillId;
        public string SourceConnectionId;
		public int HeardCount;
		public bool FollowedUp;
		/// <summary>Scouting the rough: the execution read when the act was first noted, and when, so a revisit three
		/// months on can read how far they've come (§4.13's improvement delta).</summary>
		public float? ExecutionAtNote;
		public GameDate? FirstNoted;
		public List<string> Rough;
		public GameDate? LastRivalInterestDate;
		/// <summary>You shook hands on them: no rival signs them until this date.</summary>
		public GameDate? HeldUntil;
		/// <summary>How many weeks of handshake you've already spent on this act. They only wait so long.</summary>
		public int Handshakes;
		/// <summary>A record man the desk heard is circling this act, and the day the deal lands if you do nothing.</summary>
		public string CirclingLabel;
		public string CirclingLabelId;
		public GameDate? CirclingResolves;
		public readonly List<RepertoireItem> LiveSet = new();
	}

	/// <summary>An unrecorded song sitting in the writers' book.</summary>
	public sealed class Song {
		public string SongId;
		public string Title;
		public string ArtistId;
		public Genre Genre;
		public float Hook, Originality, Danceability;
		public GameDate Written;
		public bool Recorded;
		public string RecordedId;   // the player record it was cut to, once recorded
		// Band Room writing session: who wrote it. Credited to exactly this team when it is cut.
		public List<string> TeamPersonIds;
		public bool WithStaffWriter;
	}

	/// <summary>What a session is cutting -- where the material comes from.</summary>
	public enum MaterialKind {
		Original,       // one of the act's own numbers (a live-set original or a written song)
		LiveCover,      // a specific cover/standard the act plays, by songId
		Commission,     // a professional/staff-writer song bought in for the act
		FreshStandard,  // reach into the catalog for a standard the act doesn't already play
		FreshHit        // reach into the catalog for a recent hit to cover
	}

	/// <summary>
	/// One thing the player can put on tape for an act. Assembled by <see cref="MaterialOptionsFor"/>
	/// from the act's own repertoire (what they walked in with) plus the material a label can bring to
	/// the act: a commissioned professional song, or a cover pulled fresh from the catalog. This is the
	/// choice that used to be "pick a song you wrote" and is now "pick what this act should record".
	/// </summary>
	public sealed class MaterialChoice {
		public string ReferenceMasterId;
		public MaterialKind Kind;
		public string Title;         // display + the record's title for Original / LiveCover
		public string SongId;        // LiveCover: the specific composition
		public Song WrittenSong;     // Original: set when it came from the songbook (marked Recorded on cut)
		public string Detail;        // e.g. "their own", "cover", "standard", "professional"
		// For a browsable catalog cover: what the song is and how strong its hook reads, so the player is
		// picking a known quantity rather than a bare title. Zero/unset for material with no catalog song.
		public Genre Genre;
		public float Hook;
		public bool HasSong;         // true when Genre/Hook came from a real catalog composition

		public string Describe() => $"{Title}  ({Detail})";
	}

	/// <summary>The room you book. Better rooms cost more per hour and cut cleaner tape.</summary>
	public enum StudioTier { Budget, Mid, Top }

	/// <summary>A retained performance and its frozen listening evidence; the player chooses what to keep.</summary>
	public sealed class SessionTake {
		[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
		public RecordedSession sessionFacts;
		public string TakeId;
		public float Vocal, Ensemble, Feel, Capture;
		public StudioDirection Direction;
		public StudioArrangement Arrangement;
		public int ArrangementRevision;
		public string BandNote;
		// v18 located reads: which part of the song this pass was weakest in, as the producer and engineer heard it.
		public int TroubleSection = -1;
		public string ProducerDetail, EngineerDetail;
		// v19: a pass that fell apart at its weak part (never keepable), who it rested on, and the session players on it.
		public bool Incomplete, FalseStart;   // a false start is an incomplete take that says nothing about anyone's part
		public string FaultPersonId;
		public List<string> SessionPersonIds;
		public int Minutes;
		// v21: shape, layout, incident, derivation and erasure (null on takes from earlier dates).
		public StudioTakeWork Work;
		public int Number;
		public float Hook;         // the performance captured on this pass, before the song is weighed in
		public float Production;
		public string EngineerNote;
		public string PerformerNote;
		public string ProducerNote;
		public float Overall => (Hook + Production) * 0.5f;
	}

	/// <summary>One song being cut this session, its takes, and which take the player keeps.</summary>
	public sealed class SessionCut {
		public StudioFinish Finish;
		public readonly List<StudioFinishWork> FinishWork = new();
		public int Rehearsals;
		public StudioSongStructure Structure;
		// Targeted rehearsal per part of the song, indexed by StudioSectionKind.
		public List<int> PartRehearsals = new(new int[Enum.GetValues<StudioSectionKind>().Length]);
		public StudioDirection Direction;
		public StudioArrangement Arrangement;
		public int ArrangementRevision;
		// v21: key, tempo, trimmed ends, balance and ideas taken up (null on dates booked before rules v2).
		public StudioCutWork Work;
		public MaterialChoice Choice;
		public readonly List<SessionTake> Takes = new();
		public int KeptTake = -1;  // -1 is explicitly unselected
	}

	/// <summary>
	/// A booked session sitting on the console: the room, the money already spent, and the takes,
	/// working toward a kept performance per song and finished masters. See <see cref="StartSession"/>.
	/// </summary>
	public sealed class PendingSession {
		public int FlowVersion;
		public StudioBrief Brief;
		public StudioRoomSnapshot Room;
		public int StartMinute, ElapsedMinutes, ActionNumber;
		public float WorkloadMinutes, SessionLift, Tension, ProducerCraft, StudioPerformance, LivePerformance;
		public List<string> ParticipantIds = new();
		public List<string> ActionLog = new();
		// v19: named session players on the date, members kept on their part after a suggestion, and whether passes
		// on this date can fall apart (zero for dates begun before breakdowns existed).
		public List<StudioSessionHire> Hires = new();
		public List<string> DeclinedCallIns = new();
		public int BreakdownVersion;
		// v21: which studio rules this date was booked under (PlayerDesk.StudioRulesCurrent). 0 = slice-9 rules, so a date
		// paid for before a rule existed never gains it. 2 = the act's own harmony singers.
		public int RulesVersion;
		// v21: layout, tape stock, open faults, lockout days, night rate (null on dates booked before rules v2).
		public StudioDateWork Work;
		public string ArtistId;
		public StudioTier Tier;
		public int Hours;
		public float Cost;
		public GameDate Date;
		public string SessionId;
		public bool ManualSelection;
		public readonly List<SessionCut> Cuts = new();
	}

	/// <summary>A finished master, paid for and sitting on the shelf until it is scheduled.</summary>
	public sealed class Master {
		public StudioMasterHistory StudioHistory;
		public Record Record;
		public string ArtistId;
		public string SongTitle;
		public float ProductionCost;
		public GameDate Cut;
		public bool Scheduled;
		public bool Released;
	}

	public sealed class PlannedRelease {
		public Master Master;      // the A-side -- the plug side that charts
		public Master BSide;       // the flip; pressed and shipped with it
		// A single is first ASSEMBLED (both sides paired, so it can be pressed and quoted a turnaround) and
		// only later DATED. Until Dated is set it sits "in prep": pressable, but it never ships.
		public bool Dated;
		public GameDate Date;
		public float MarketingBudget;
	}

	/// <summary>
	/// One week's books, snapshotted after the settlement is booked. Earned and banked
	/// are deliberately separate figures: money earned in a market served by a wholesale
	/// house is billed now and paid on that house's terms months later, so a good week on
	/// the chart and a good week at the bank are not the same week.
	/// </summary>
	public sealed class WeekBooks {
		public int Week;
		public GameDate Date;
		public long Units;
		public float Gross, ManufacturingCost, DistributionSkim, ArtistRoyalty, Earned;
		public float Deferred, Collected, Banked;
		public float TrunkHeld;   // trunk cut out on consignment this week (earned, not yet banked)
		public float RunnerCommission; // what the runner kept this week, already netted out of Earned/Banked
		public float MechanicalRoyalty; // the compulsory 2c/copy paid out this week, already netted out of Earned/Banked
		public float Outstanding, Cash;
	}

	public AILabel Label { get; private set; }
	public bool HasLabel => Label != null;
	/// <summary>The label on the desk was founded in this session, not loaded: the first-session trace follows it.</summary>
	public bool FoundedThisSession => Label != null && Label == foundedThisSession;
	private AILabel foundedThisSession;

	public IReadOnlyList<Prospect> Slate => slate;
	public IReadOnlyList<WatchNote> Notebook => notebook;
	public GameDate SlateDate { get; private set; }
	public IReadOnlyList<Song> Songs => songs;
	public IReadOnlyList<Master> Masters => masters;
	public IReadOnlyList<PlannedRelease> Planned => planned;
	public IReadOnlyList<string> Log => log;
	public string MorningDigest { get; private set; } = string.Empty;
	public int UnreadLogCount { get; private set; }
	/// <summary>Most recent week first.</summary>
	public IReadOnlyList<WeekBooks> Books => books;

	private readonly List<Prospect> slate = new();
	private readonly List<WatchNote> notebook = new();
	private readonly List<Song> songs = new();
	private readonly List<Master> masters = new();
	private readonly Dictionary<string, int> acetateCopies = new(StringComparer.Ordinal);
	private readonly List<PlannedRelease> planned = new();
	private readonly List<string> log = new();
	private readonly List<WeekBooks> books = new();
	// A signed act keeps the live set it walked in with. Phase 2's recording step reads this
	// so an act cuts the material it already plays rather than a fresh batch written on the spot.
	private readonly Dictionary<string, List<RepertoireItem>> repertoire = new();
	// Covers being worked up but not yet in a set (one in progress per act). Completed in ProcessCoverRehearsals.
	private readonly List<CoverRehearsal> rehearsals = new();
	// B-side masters that shipped on the flip of a single. They never become a worked record of their own
	// (only the A-side goes to market and charts), so they never enter ReleasedRecords -- which left their
	// repertoire line reading "cut, not out yet" forever. Tracked here so the repertoire can say the truth:
	// they came out, on the flip. Keyed by the B-side master's own record id.
	private readonly HashSet<string> shippedBSideRecordIds = new(StringComparer.Ordinal);
	private PendingSession pendingSession;
	// Pressed vinyl on hand at the office, per single (by record id). The warehouse stock you draw from
	// to stock towns. The player can only sell what has been pressed AND carried out to a town.
	private readonly Dictionary<string, PressStock> inventory = new();
	// Pressing runs ordered but not yet delivered -- a plant takes weeks (see OrderPressing).
	private readonly List<PressOrder> pressOrders = new();
	// Promo mechanic directive §3.2: who has actually been sent a copy of what. One row per
	// (recordId, stationId); see FindServicing/IsServiced/ServiceStation and Objection.NotServiced.
	private readonly List<RecordServicing> servicing = new();
	// Promo mechanic directive §6.1: one row per record ever sent to the trade review desk.
	private readonly List<TradeSubmission> tradeSubmissions = new();
	// Promo mechanic directive §5: mailings in flight -- spent immediately, landing rolled and
	// reported later (see PendingMailing.cs and ResolvePendingMailings).
	private readonly List<PendingMailing> pendingMailings = new();
	// Promo mechanic directive §6.2: live paid trade ads, one row per record currently running.
	private readonly List<TradeAd> tradeAds = new();
	// Publishing & Cover-Song directive Part II §II.2: covers of the player's own songs, discovered by
	// the weekly scan in ScanForCoversOfOwnSongs -- one row per covering record, ever.
	private readonly List<CoverNotice> coverNotices = new();
	private int lastCoverScanWeek = -1;
	// Dealer-margin-and-flip directive §3.2/3.5.4: which records have already rolled a real flip
	// outcome (split action or a reversal) -- "one flip per record," so a resolved record never rolls
	// again even though it stays otherwise eligible (still a single, still on the shelf).
	private readonly HashSet<string> flipResolvedRecordIds = new(StringComparer.Ordinal);
	// Breakouts the office has already been told about, "recordId|regionId" (plus "recordId|NATIONAL" for
	// the national note). See CheckWeeklyBreakoutNotices -- a region only makes news the first time.
	private readonly HashSet<string> breakoutNoticesShown = new(StringComparer.Ordinal);
	private int lastFlipCheckWeek = -1;
	private int lastReturnCheckWeek = -1;
	// Promo mechanic directive §7.1: which reporting dealers the player has actually WORKED OUT report
	// their counter numbers. Who reports is fixed, generated data (PlayerStop.ReportsToTrades); knowing
	// it is not. "That is the information the early game is actually about" -- so it is learned, either
	// by dealing with the man across his own counter (TouchStop) or by asking at the station whose
	// survey he phones (AskWhatsOnSurvey), and never simply printed on a stop the player has never met.
	private readonly HashSet<string> knownReportingStopIds = new(StringComparer.Ordinal);
	// Named accounts (shops and jukebox operators), keyed by StopId, generated once per session by
	// PlayerStopFactory (see EnsureStops). This is what actually sells, day by day, decaying until you
	// drive back to restock -- the per-city ConsignmentLot this used to be is now per-stop, on PlayerStop.OnHand.
	private Dictionary<string, PlayerStop> stops;
	// Open "they called me" demand (directive §4), generated by weekly market checks and by a counter running low.
	// Restock the account normally to fulfill an order.
	private readonly List<InboundCall> inboundCalls = new();
	/// <summary>How many shops and operators are asking for stock right now (the shipping ticket is stamped RUSH while any are).</summary>
	public int OpenInboundCallCount => inboundCalls.Count;

	/// <summary>One pink "while you were out" slip: who, what, and the department that holds it.</summary>
	public sealed class DeskMessage { public string From, Text, Tab; }

	/// <summary>The secretary's slips, due Rolodex callbacks, and booker offers waiting on an answer.</summary>
	public List<DeskMessage> DeskMessages() {
		var list = new List<DeskMessage>();
		foreach (var slip in SecretarySlips)
			list.Add(new DeskMessage { From = slip.From, Text = slip.Text, Tab = "THE PHONE" });
		foreach (RolodexEntry entry in Rolodex.Where(e => e.callbackDate != null && CallbackDue(e)))
			list.Add(new DeskMessage { From = entry.displayName, Text = "your call-back is due now", Tab = "ROLODEX" });
		// A booker's open set he picked up today: ring him back before tonight (PlayerDesk.Callers).
		foreach (BookerOfferSaveData offer in BookerOffers)
			list.Add(new DeskMessage { From = SceneRoomCatalog.Get(offer.RoomId)?.ContactName ?? "A booker", Text = $"a set's open {NightText(offer.Night)}. Tell him today", Tab = "ROLODEX" });
		return list;
	}
	private int lastCallGenWeek = -1;
	// Dealer-margin-and-flip directive §4, R2: live returnable carton sales -- pruned of anything past
	// its window or fully exercised by CheckWeeklyReturns.
	private readonly List<OneStopCartonSale> oneStopCartonSales = new();
	// Trunk units sold this chart-week per record, accumulated daily and swept into the weekly chart total
	// so a record that only sells out of the trunk still charts on those units.
	private readonly Dictionary<string, int> weeklyTrunkUnits = new(StringComparer.Ordinal);
	// This chart-week's trunk business, accumulated daily in BookTrunkSale and folded into the week's settlement
	// write-up at week-end (then reset) so the settlement reflects trunk sales, not only the wholesale channel.
	// trunkHeld is the cut that went out on consignment (towns you weren't standing in) and hasn't reached the
	// bank yet; the rest was spot cash. Persisted so a mid-week save doesn't drop the partial week.
	private long weeklyTrunkUnitsSold;
	private float weeklyTrunkGross, weeklyTrunkRoyalty, weeklyTrunkHeld;
	// Publishing directive Part II §II.0: this chart-week's mechanical royalty, charged in BookSale and
	// SellCartonToOneStop, folded into the settlement write-up at week-end (then reset) like every other
	// weekly accumulator here.
	private float weeklyMechanicalRoyalty;
	// Towns the player has physically worked -- opened a market to sell out of the trunk.
	private readonly HashSet<string> workedCities = new(StringComparer.Ordinal);
	// People (directive §7). The runner is null until hired; unlock ratchets on and never closes once earned.
	private PlayerRunner runner;
	private bool runnerUnlocked;
	// The first industry meet always carries one represented act, so the manager's objection loop is met by
	// design rather than by luck. One-shot per save.
	private bool firstMeetManagerShown;
	private int lastRunnerTickWeek = -1;
	// "Persistent reorders in one city" -- successful ServiceStop calls, tallied per city toward the unlock.
	private readonly Dictionary<string, int> serviceReorderCountByCity = new(StringComparer.Ordinal);
	// This chart-week's runner commission, accumulated in BookSale and folded into the settlement write-up
	// at week-end (then reset) -- without it, Earned would overstate the label's actual post-commission cut.
	private float weeklyRunnerCommission;
	// Plant credit (directive §11): null when nothing is owed. One outstanding at a time.
	private PlantCredit plantCredit;
	// Where the player physically is right now. Home office by default; driving changes it, and while
	// away the office/studio work is out of reach. See the ON THE ROAD region.
	private string currentCityId;
	// Prospects A&R generated to fill a scouting slate (fresh local talent). Any the player doesn't sign
	// are pulled back out of the population when the next slate is worked up, so scouting doesn't bloat it.
	private readonly HashSet<string> generatedProspectIds = new(StringComparer.Ordinal);
	private float lastSnapshotCash;
	private int counter;

	// LOSING. A scrappy label can run a tab -- you're allowed into the red, but only so far and only so
	// long. The bank carries you down to a credit line scaled to your overhead; blow past that, or sit
	// under water too many months running, and the creditors close you. See OnMonthChanged / GameOver.
	private const float OverdraftMonths = 3f;   // credit line = this many months of overhead in the red
	private const int MaxMonthsInTheRed = 3;    // consecutive months below zero the bank will tolerate
	private int monthsInTheRed;

	/// <summary>The label has folded -- the run is over. The desk shows a game-over card and stops taking actions.</summary>
	public bool IsGameOver { get; private set; }
	/// <summary>Why the label folded, shown on the game-over card.</summary>
	public string GameOverReason { get; private set; }
	/// <summary>How far into the red the bank will let you go before it closes you (a negative dollar figure).</summary>
	public float CreditFloor => -OverdraftMonths * Mathf.Max(1f, OfficeMonthlyOverhead);
	/// <summary>Consecutive months the label has ended under water. At <see cref="MaxMonthsInTheRed"/> the run ends.</summary>
	public int MonthsInTheRed => monthsInTheRed;
	/// <summary>Months of red left before the bank closes you (0 while solvent).</summary>
	public int MonthsOfGraceLeft => Label != null && Label.cashReserves < 0f ? Mathf.Max(0, MaxMonthsInTheRed - monthsInTheRed) : MaxMonthsInTheRed;

	// ── Rolodex ────────────────────────────────────────────────────────────────────────────────
	// Cards the player has discovered. Unknown DJs have no entry; the list only holds contacted ones.
	private readonly List<RolodexEntry> rolodex = new();
	public IReadOnlyList<RolodexEntry> Rolodex => rolodex;
	// Legacy sub-hour accumulator. The clock carries its own minute hand now (TimeManager.SpendMinutes),
	// so nothing adds to this any more; it is kept only so an older save round-trips without a schema break.
	private int phoneMinutesAccum;
	// Per-action rapport gain is always bounded -- no single call or check manufactures a hit.
	// The read is uncapped (rt.Rapport can climb past this), but the SOFT cap shrinks marginal gains
	// as it climbs, and DecayLabelRapport (StationNetwork) pulls an uncultivated relationship back down.
	private const float RapportSoftCap = 1.0f;

	/// <summary>Who the player was before opening the label. Set at founding; gates Rolodex reads and actions.</summary>
	public FoundingArchetype Archetype { get; private set; } = FoundingArchetype.TradeInsider;
	/// <summary>The four Executive Instinct scores derived from <see cref="Archetype"/>. Never null after founding.</summary>
	public ExecutiveInstinctProfile BaseInstinctProfile { get; private set; } = CopyInstincts(FoundingArchetypeData.Get(FoundingArchetype.TradeInsider).Instincts);

	// A 45 pressing plant's period bill: cheap vinyl by the unit over a minimum run, a one-off lacquer
	// setup per side, and a little for sleeves, labels and getting the boxes to your office.
	public const int PressMinimumOrder = 500;
	// Directive §2.3 (A4): was 0.22/0.03, ~40% over the period quote. Ships in the same commit as the
	// dealer margin (A1-A3, A5) -- correcting one without the other is a different game (directive §2.3).
	public const float PressVinylPerUnit = 0.12f;
	public const float PressSleeveLabelPerUnit = 0.02f;
	public const float PressLacquerSetup = 38f;
	public const float PressShipping = 20f;
	// The stampers cut for a title's FIRST run stay at the plant -- a repress of the same title doesn't
	// pay the lacquer setup again and can run far under the minimum, historically low hundreds at a time
	// as a building hit needs them. PressMinimumOrder still gates the first run of any title.
	public const int PressReorderMinimum = 100;
	// Promo mechanic directive §3.1: the promotion budget is a real slice of the run struck as free
	// goods that can never be sold. Capped on a FIRST run so a label can't exploit it as a free-goods
	// channel; a repress carries no cap -- "servicing a second market on a record that's already
	// moving" is meant to be an obvious, cheap move.
	public const float PressPromoCapFraction = 0.35f;
	// Directive §3.1's suggested first-run default -- "120 of 500". Well under the 35% cap, because the
	// default has to be a competent campaign the player can afford to give away, not the maximum dodge.
	public const float PressPromoSuggestedFraction = 0.24f;
	// Directive §7.1: "one or two per city." How many of his own town's reporter stations one identified
	// dealer phones his counter numbers in to -- see EnsureStops.
	private const int ReportingStationsPerDealer = 2;
	// Press-to-fill (directive §11): size a run off open InboundCall demand instead of a guessed
	// quantity -- a cushion above the raw backlog so the run doesn't land already sold out.
	private const float PressToFillCushion = 1.2f;
	// Plant credit (directive §11, "a mid-game gun"): some plants fronted a promising client a real run
	// on credit (Plastic Products for Stax/Sun) -- gated on the same kind of real, geographic evidence as
	// the house-line proof gate (§5), not a tutorial freebie. One outstanding at a time; the plant WILL
	// collect on schedule, win or lose -- that certainty is the point (invariant 2's cash-timing trap).
	public const int PlantCreditQuantity = 1000;
	public const int PlantCreditTermWeeks = 10;
	public const int PlantCreditDemandThreshold = 250;
	public const int PlantCreditMinutes = 30; // a real ask, not a form to fill out

	/// <summary>isRepress drops the lacquer setup -- the stampers cut for that title's first run are
	/// already sitting at the plant, so a repress only pays for vinyl, sleeves/labels, and shipping.</summary>
	public static float PressingCost(int quantity, bool isRepress = false) =>
		(isRepress ? 0f : PressLacquerSetup) + PressShipping + Mathf.Max(0, quantity) * (PressVinylPerUnit + PressSleeveLabelPerUnit);

	/// <summary>Unreserved pressed 45s at the office. Reserved copies are tracked on their orders.
	/// Promo mechanic directive §3.1: <see cref="PromoRemaining"/> is a second, disjoint pool struck off
	/// the same run -- free goods that can never be sold. Neither pool ever converts into the other.</summary>
	public sealed class PressStock {
		public int Remaining;
		public int PromoRemaining;
		public int TotalPressed;
		public float TotalSpent;
		/// <summary>Copies pressed off a faulty test pressing that nobody sent back; they surface as shops sell them.</summary>
		public int BadCopies;
		public TestPressingFault BadFault;
		public bool BadNoted;
		/// <summary>True once any run of this title was injection-molded in styrene (higher scuff/crack fragility).</summary>
		public bool HasStyrene;
	}

	/// <summary>A pressing run in the pipeline: paid for, mailed off, and working its way back from the
	/// plant. Delivered to <see cref="inventory"/> on its arrival day.</summary>
	public sealed class PressOrder {
		public string RecordId;
		public int Quantity;
		// How much of Quantity lands in PromoRemaining instead of Remaining on delivery (directive §3.1).
		public int PromoQuantity;
		public float Cost;
		public GameDate Ordered;
		public GameDate Mailed;
		public GameDate PlatingComplete;
		public GameDate QueueComplete;
		public GameDate Arrives;
		/// <summary>Days this run has slipped that nobody has told the label about (PlayerDesk.PlantDates.cs). Anything the
		/// player reads uses the Shown dates; the plant works to the real ones.</summary>
		public int SlipDays;
		public bool SlipForProof;
		public bool LateNoted;
		public GameDate ShownArrives => SlipDays > 0 ? Arrives.AddDays(-SlipDays) : Arrives;
		public GameDate ShownQueueComplete => SlipDays > 0 ? QueueComplete.AddDays(-SlipDays) : QueueComplete;
		/// <summary>The day the label was given has come and the boxes haven't.</summary>
		public bool LateOn(GameDate today) => SlipDays > 0 && today >= ShownArrives;
		public string DueLine(GameDate today) => LateOn(today)
			? $"was due {ShownArrives.ToHeadlineString()}, and nothing came" : $"due {ShownArrives.ToHeadlineString()}";
		/// <summary>The day the test pressing comes in the mail and the last day to answer it; 0 when the run has none.</summary>
		public int SampleDay, SampleBy;
		public bool SampleNoted, SampleHeard;
		public TestPressingAnswer SampleAnswer;
		public PressMedium Medium;
	}

	/// <summary>Directive §11's plant credit: the plant fronts a run with nothing charged up front, and
	/// WILL collect the pressing cost on schedule regardless of how the record's doing by then -- the
	/// certainty is the point (invariant 2's cash-timing trap, a mid-game gun). One at a time.</summary>
	public sealed class PlantCredit {
		public string RecordId;
		public float Amount;
		public int DueWeek;
	}

	/// <summary>Records left with one stop. They sell on their own, day by day, at a rate that decays the
	/// longer it's been since you restocked -- the stop's appetite tapers until you come back.
	/// ConsignmentTerms marks stock placed on <see cref="ConsignAtStop"/> terms: unlike a COD pitch, it
	/// never pays cash-in-hand even when you're standing in town -- it always waits in the stop's
	/// OpenBalance, the worse-cash trade for the lower bar to get it on the shelf.</summary>
	public sealed class ConsignmentLot {
		public int Remaining;
		public int Placed;
		public int DaysSinceRestock;
		public bool RepeatOrderQueued;
		public bool ConsignmentTerms;
		/// <summary>True when the stock currently sitting in this lot came out of the runner's carton, not
		/// the office's own inventory (directive §7) -- ProcessTrunkDay reads this to route the day's
		/// sell-through through BookRunnerSale (commission taken off the top) instead of BookTrunkSale.</summary>
		public bool RunnerSourced;
		/// <summary>Promo mechanic directive §9: a live window card / counter card at this stop for this
		/// record. 0 = none running. ProcessTrunkDay's appeal term reads it while live; never a source of
		/// units on its own, just a bounded lift on how well the record already sells here.</summary>
		public int WindowCardExpiresWeek;
		/// <summary>Fractional sell-through carried over from previous days. A day's move is a real number
		/// -- a four-copy lot of a good record is worth about a fifth of a copy a day -- and rounding that
		/// to an int every day threw the whole thing away: any lot whose daily expectation sat under 0.5
		/// sold literally nothing, forever, no matter how good the record or how long it sat. Since
		/// SuggestedPlacement starts a cold shop at 4-5 copies, that was every record shop in the game.
		/// Banking the remainder here and spending it once it reaches a whole copy makes the lot sell at
		/// its true expected rate instead of at zero, and costs nothing anywhere else: a big op lot's
		/// arithmetic is unchanged past the rounding it was already doing.</summary>
		public float SellThroughCarry;
		/// <summary>Dealer-margin-and-flip directive §4, R1: this lot has gone dead (DaysSinceRestock past
		/// CheckWeeklyReturns' relationship-gated threshold) and the stop wants it off the shelf. Blocks
		/// ValidateStopAction from placing a fresh lot here until AcceptReturn clears it -- "the shop will
		/// not take a fresh lot until it is cleared."</summary>
		public bool ReturnRequested;
	}

	/// <summary>A named account in a town -- a shop, a jukebox operator, or a metro one-stop -- with its
	/// own relationship, stock, and balance. Identity (name/city/kind) is regenerated deterministically
	/// every session by <see cref="PlayerStopFactory"/> off the world seed, so it never has to round-trip
	/// through the save file; only the mutable state below does (see StopState in PlayerSaveData).
	/// OneStop is not a walk-in counter like Shop/Op -- see PlayerStop.OneStopUnlocked and
	/// VisitOneStopWarehouse/SellCartonToOneStop below (directive §6). Venue (directive §3.1's "hop/club/
	/// church table") is not a standing account either -- no OnHand, no OpenBalance, just a single verb,
	/// WorkTheHopTable below.</summary>
	// Station: directive §4. Unlike the others, not invented by PlayerStopFactory -- it's a
	// read-only projection of a real reporter station onto the stop layer (see EnsureStops).
	public enum StopKind { Shop, Op, OneStop, Venue, Station }

	public sealed class PlayerStop {
		public string StopId;
		public string DisplayName;
		public string CityId;
		public StopKind Kind;
		/// <summary>0-1, slow to earn and slower to repair -- ELIGIBILITY (how much they'll take, how
		/// readily), not a damage stat.</summary>
		public float Relationship;
		public int LastVisitWeek;
		/// <summary>recordId -> lot. Replaces the old per-city ConsignmentLot -- the same sell-through
		/// math now runs per stop instead of per town, so a hot shop and a dead one two doors down no
		/// longer move in lockstep.</summary>
		public readonly Dictionary<string, ConsignmentLot> OnHand = new(StringComparer.Ordinal);
		internal ShopStockReport StockReport;
		/// <summary>This stop's slice of what it's holding for you, paid by a check against the monthly statement
		/// (PlayerDesk.Mail.cs) or collected in a lump when you show up in its city.</summary>
		public float OpenBalance;
		/// <summary>The part of <see cref="OpenBalance"/> closed onto this month's statement and not yet answered.</summary>
		public float StatementDue;
		/// <summary>Consecutive unanswered calls at this stop. Drives the escalating relationship penalty
		/// in <see cref="ExpireInboundCalls"/> -- one miss is nothing, a run of them is neglect. Resets on
		/// any visit (<see cref="TouchStop"/>), not just an answered call.</summary>
		public int MissedCallStreak;
		/// <summary>Last calendar day a Pitch or Consign was attempted here -- one approach per stop per
		/// day, shared across both verbs. Stops a player from spamming the same shop on the same trip
		/// hoping for a better roll; go somewhere else, or come back tomorrow.</summary>
		public GameDate LastApproachDate;
		/// <summary>Titles this stop has said no to on COD terms. A pass sticks -- it is not cleared by
		/// simply asking again -- until real evidence reopens the door: <see cref="GenerateInboundCalls"/>
		/// clears an entry the moment that title generates a call at this stop, which only happens once
		/// regional airplay/velocity make a stranger call plausible (never a re-roll on demand). Consign
		/// is unaffected -- it is the low-risk fallback a stop that passed on COD will still take.</summary>
		public readonly HashSet<string> PassedRecordIds = new(StringComparer.Ordinal);
		/// <summary>Subset of <see cref="PassedRecordIds"/> where the clerk explicitly passed for lack of airplay.</summary>
		public readonly HashSet<string> AirplayPassRecordIds = new(StringComparer.Ordinal);
		/// <summary>Bounded ring of recent Record Shop exchange line/family IDs to prevent repeat stock-call wording.</summary>
		public readonly List<string> RecentDialogueIds = new();
		public string LastStockLine;
		public int LastStockLineDay = -1;
		/// <summary>OneStop-kind stops only. A metro one-stop is "locked as a customer until inbound
		/// demand exists" (directive §3.1) -- it takes no Pitch/Consign/Service, only a warehouse visit
		/// once it's called (see VisitOneStopWarehouse), after which SellCartonToOneStop is live.</summary>
		public bool OneStopUnlocked;
		/// <summary>OneStop-kind stops only. First carton is COD ("if you're nobody") -- flips true on the
		/// first completed sale, after which SellCartonToOneStop extends net terms (directive §6).</summary>
		public bool OneStopTrusted;
		/// <summary>Station-kind stops only: the real reporter station this stop projects (directive §4).
		/// A Station stop holds no OnHand lot and no OpenBalance -- it never sells anything.</summary>
		public string StationId;

		/// <summary>Shop/OneStop only (directive §7.1): whether this account's counter feeds the national
		/// trade charts. Set once at generation (PlayerStopFactory) -- the one-stop, always, plus the one
		/// or two biggest dealers per city -- never rolled at runtime.</summary>
		public bool ReportsToTrades;
		/// <summary>Shop only (directive §7.1): the real reporter station(s) this dealer phones his own
		/// counter numbers to for the local Top 40 survey. Populated at EnsureStops from the same
		/// ReportsToTrades dealers -- a big dealer plausibly does both jobs -- never a separate roll.</summary>
		public List<string> ReportsToStationIds = new();
		/// <summary>Shop only (directive §7.3): tripped once he's caught noticing the same man buying his
		/// own record off the counter. Permanent -- blocks HypeTheCount and AskForTheReport at this stop
		/// from ever running again; it does not end ordinary business, only the trust a report or a
		/// second hype needs.</summary>
		public bool HypeBurned;

		/// <summary>How big an order this particular dealer writes, 0-1, independent of the player: some
		/// counters buy two of anything and reorder weekly, some back their ear and take a box on a
		/// record they like. Assigned once at generation (<see cref="PlayerStopFactory"/>) off the world
		/// seed, so it's a stable fact about the man behind the counter rather than a per-visit roll --
		/// two shops at the same relationship pitched the same record give genuinely different answers,
		/// and the same shop is recognisably itself every trip. Never written at runtime, so it needs no
		/// save field (stop identity is regenerated deterministically each session).</summary>
		public float BuyerNerve = 0.5f;

		/// <summary>Which side of a segregated retail market this counter sits on, 0-1: low serves the
		/// black-audience trade, high serves a white suburban one. Compared against the region's own
		/// <see cref="MarketRegion.GetSegregationFactor"/> in <see cref="RetailAccessFactor"/> so the
		/// regional number is spread across real named shops instead of taxing every counter in the
		/// region by the same fraction. Assigned at generation like <see cref="BuyerNerve"/>.</summary>
		public float AudienceLean = 0.5f;

		/// <summary>How many regulars this table, counter or jukebox route serves, 0-1 (see <see cref="TableCrowdCeiling"/>
		/// and <see cref="CounterCrowdCeiling"/>). A fixed fact about the room, assigned at generation like
		/// <see cref="BuyerNerve"/>, so it needs no save field.</summary>
		public float CrowdSize = 0.5f;
		public ShopRepertoire Repertoire;
		public bool Specialist;
		// One-based index into the record store owner portraits, assigned with the shop's other fixed traits.
		internal int ShopPortraitNumber { get; private set; }
		/// <summary>Venue, Shop and Op: per title, how much of this stop's crowd has already bought it. The
		/// same regulars don't buy the same 45 twice; new faces arrive slowly (<see cref="TableCrowdTurnoverPerWeek"/>).</summary>
		public readonly Dictionary<string, TableCrowd> TableCrowds = new(StringComparer.Ordinal);

		/// <summary>Draws this account's fixed traits from a hash of its own StopId rather than from
		/// the factory's shared name stream -- so adding them cannot shift a single shop's NAME, and an
		/// existing save (whose relationships are keyed to StopId) reloads with the same roster it had.
		/// Deterministic in (worldSeed, StopId), independent of generation order.</summary>
		public PlayerStop WithCharacter(ulong worldSeed) {
			ulong h = 0xcbf29ce484222325UL;                      // FNV-1a over the id, then splitmix64 twice
			foreach (char ch in StopId ?? "") { h ^= ch; h *= 0x100000001b3UL; }
			h ^= worldSeed;
			BuyerNerve = NextUnit(ref h);
			AudienceLean = NextUnit(ref h);
			CrowdSize = NextUnit(ref h);   // drawn after the first two, so neither of theirs moves
			if (Kind == StopKind.Shop) {
				// Billboard's 1963 retail survey found 12.7% specialized by music type. The big reporting counters are broad-stock.
				Specialist = NextUnit(ref h) < 0.14f && !ReportsToTrades;
				float focus = NextUnit(ref h);
				int repertoireCount = (int)ShopRepertoire.Classical + 1;
				Repertoire = !Specialist && focus < 0.4f ? ShopRepertoire.Popular
					: (ShopRepertoire)Mathf.Min(repertoireCount - 1, (int)(focus * repertoireCount));
				const int shopPortraitCount = 5;
				ShopPortraitNumber = Mathf.Min(shopPortraitCount, 1 + (int)(NextUnit(ref h) * shopPortraitCount));
			}
			return this;
		}

		/// <summary>One splitmix64 step, returned as a float in [0,1).</summary>
		private static float NextUnit(ref ulong state) {
			state += 0x9e3779b97f4a7c15UL;
			ulong z = state;
			z = (z ^ (z >> 30)) * 0xbf58476d1ce4e5b9UL;
			z = (z ^ (z >> 27)) * 0x94d049bb133111ebUL;
			z ^= z >> 31;
			return (z >> 11) * (1f / 9007199254740992f);        // top 53 bits -> [0,1)
		}
	}

	/// <summary>
	/// Directive §7: "no weekly nut." A commission trunk runner covers a route of the player's own named
	/// stops off a carton the player hands him -- the same sell/consign/service outcomes as the player's
	/// own verbs (see CheckWeeklyRunner), just a worse starting conversion per account (Familiarity, not
	/// stop.Relationship) that rises the more he services it. Paid only out of what he actually collects
	/// (RunnerCommissionRate, taken in BookSale) -- fire him by simply not handing him more stock.
	/// </summary>
	public sealed class PlayerRunner {
		public readonly HashSet<string> RouteStopIds = new(StringComparer.Ordinal);
		public string CartonRecordId;
		public int CartonRemaining;
		/// <summary>stopId -> his own conversion curve at that account, 0-1. Separate from stop.Relationship
		/// -- a stop already warm to the player still starts cold on HIM.</summary>
		public readonly Dictionary<string, float> Familiarity = new(StringComparer.Ordinal);
	}

	/// <summary>Directive §4.2: "the world phones the office" instead of the player having to guess where
	/// demand outran the shelf. Why the phone rang, not a synthetic score -- every reason here reads off
	/// regional chart state or a stop's own on-hand, never a parallel buzz meter (§4.1).</summary>
	public enum InboundCallReason {
		SoldOut,       // an account you already stocked ran thin while real demand is still there
		Requests,      // a shop you've never visited, but the counter's fielding requests for it
		StationAdded,  // same "stranger" call, triggered off airplay rather than raw sales velocity
		AdjacentCity,  // a stop in a town next to one you've already worked wants in too
		OneStopTest,   // the metro one-stop's first look -- directive §6, surfaced through a stop it already serves
		PreOrder       // a DJ liked the acetate and word reached a counter: hold me some when the pressing lands
	}

	/// <summary>One order from an account asking for stock. Visit or arrange local delivery for an eligible reorder.
	/// The outstanding quantity excludes cartons already dispatched, and reserved stock stays at the office.</summary>
	public sealed class InboundCall {
		public string StopId;
		public string RecordId;
		public string ReferringStopId;
		public int Week;
		public int RequestedQty;
		public InboundCallReason Reason;
		public int ExpiresWeek;
		public bool RepeatOrder;
		public int ReservedCopies;
		public int DispatchedCopies;
		/// <summary>What terms they're expecting if you show up -- true reads as "leave it on consignment",
		/// false as "COD's fine." The local delivery route is available for cash reorders.</summary>
		public bool ConsignmentTerms;
	}

	/// <summary>Dealer-margin-and-flip directive §4, R2: one carton sold to a one-stop, kept only long
	/// enough to be returnable. "SellCartonToOneStop is a firm sale... [they] still expected a return
	/// privilege on a record that died." ReturnableUnits is the ceiling -- returnAllowance × Quantity,
	/// locked in at sale time -- Returned tracks how much of it has already come back. Removed once the
	/// window closes or the whole allowance is exhausted, whichever first (see CheckWeeklyReturns and
	/// ExerciseOneStopReturn).</summary>
	public sealed class OneStopCartonSale {
		public string SaleId;
		public string StopId;
		public string RecordId;
		public string ArtistId;
		public int Quantity;
		public int Returned;
		public int ReturnableUnits;
		public int SoldWeek;
		public bool RepeatOrderQueued;
		public int ExpiresWeek;
		/// <summary>Whether this carton was paid COD or booked as a WholesaleReceivable -- decides whether
		/// a return's credit has a receivable to net against first, or comes straight out of cash.</summary>
		public bool WasCod;
		// The sale's own totals, at the price/royalty/mechanical terms that applied when it was booked --
		// a return reverses its PROPORTIONAL share of each (Returned-units / Quantity), never a live
		// recomputation, so a later royalty-rate change can't retroactively change what a return is worth.
		public float GrossTotal;
		public float RecoupedTotal;     // the slice of accrued royalty that offset the artist's advance
		public float RoyaltyPaidTotal;  // accrued royalty minus RecoupedTotal -- what totalRoyaltyEarnings actually booked
		public float MechanicalTotal;
	}

	// Pressing pipeline (real 1960 plant turnaround), each a day range rolled per order.
	private const int PressMailDaysMin = 1, PressMailDaysMax = 4;      // mailing the master tape out
	private const int PressPlatingDaysMin = 3, PressPlatingDaysMax = 5; // cutting lacquers / plating
	private const int PressQueueDaysMin = 7, PressQueueDaysMax = 14;    // waiting in the plant's queue
	private const int PressShipDaysMin = 3, PressShipDaysMax = 7;       // boxes shipped back to you

	// Nightly motel bill when you sleep somewhere other than your own bed.
	public const float HotelNightly = 9f;

	// A town's shops sell a small daily slice of what they're holding; the slice shrinks each day since a
	// restock (the novelty wears off) until you drive back with fresh stock.
	private const float TrunkDailyBaseFraction = 0.07f; // of the lot, on a fresh restock (before appeal/buzz/luck scale it down)
	private const float TrunkDecayPerDay = 0.90f;       // multiplied in each day since the restock
	// Floor under that decay, as a fraction of the record's own local pull (see ProcessTrunkDay): a
	// record with real airplay in this region never fully stops moving off a shelf it's already on.
	private const float TrunkBuzzDecayFloor = 0.85f;
	// How loudly a real, cultivated reporter spin speaks in a stop's local pull, ON TOP of the region's
	// accumulated awareness. This is the player-only lever that fixes the "a Detroit spin and a private
	// pressing sold the same" problem at full strength: reaching airplay through regionalData.awareness
	// alone dilutes it to ~13% (the AI-shared REPORTER_PANEL_WEIGHT). Reading the reporter panel directly
	// here bypasses that dilution for the player's trunk math without touching any AI-economy number.
	// Bounded lift only (never a penalty), so an organically-broken record is never dragged down by a
	// cooling airplay curve. Tunable knob -- raise for a punchier Rolodex payoff.
	private const float TrunkReporterAirplayLift = 0.5f;
	// While you're away, a town's shops wire you a thin slice of what they owe each day, so money isn't
	// fully stranded -- but the bulk waits for you to drive back and collect it in person.
	private const float TrunkWireFractionPerDay = 0.04f;

	public PressStock StockFor(string recordId) =>
		recordId != null && inventory.TryGetValue(recordId, out PressStock stock) ? stock : null;
	public int AcetatesFor(string recordId) => recordId == null ? 0 : acetateCopies.GetValueOrDefault(recordId, 0);

	public bool CutAcetate(string recordId, out string message) {
		Master master = masters.FirstOrDefault(item => item.Record?.recordId == recordId);
		if (master == null || master.Released) { message = "Choose an unreleased master."; return false; }
		if (AcetatesFor(recordId) > 0) { message = "You already have an acetate of that master."; return false; }
		if (!Require(1, out message)) return false;
		const float cost = 20f;
		if (Label.cashReserves < cost) { message = "Short on the $20 lacquer and cutting fee."; return false; }
		Spend(1);
		Label.cashReserves -= cost;
		Label.monthlyExpenses += cost;
		acetateCopies[recordId] = 1;
		Note($"Cut an acetate of \"{master.SongTitle}\" for local radio servicing ($20). One copy is ready to carry.");
		message = "Acetate cut. Take it to a local DJ while the pressing is in the pipeline.";
		Changed?.Invoke();
		return true;
	}

	public bool DeliverAcetateToStation(string recordId, string stationId, out string message) {
		if (AcetatesFor(recordId) <= 0) { message = "You need an acetate copy first."; return false; }
		RadioStation station = ChartManager.Instance?.GetRadioStation(stationId);
		if (station == null) { message = "No such radio station."; return false; }
		MarketRegion here = CurrentRegion();
		if (here == null || station.regionId != here.regionId) { message = "Take the acetate to a station in the market you're working."; return false; }
		// Hand delivery is a call across town, not across the region: a station in another town needs the drive
		// first. (Playtest 2026-11-04: WLKP Atlanta was delivered from Memphis.)
		if (!IsStationInCurrentTown(station)) { message = $"{station.callsign} is in {station.cityName} -- drive there first, then hand it over."; return false; }
		if (!RequireMinutes(DeliverAcetateMinutes, out message)) return false;
		SpendMinutes(DeliverAcetateMinutes);
		acetateCopies.Remove(recordId);
		ServiceStation(recordId, stationId, 0.9f, ServicingSource.HandDelivered);
		KeepListenAppointment(recordId, station);   // early-game §6.1: a listen he agreed to, kept
		Master master = masters.First(item => item.Record.recordId == recordId);
		bool strong = master.Record.hookStrength >= PreOrderHookBar;
		string reaction = strong
			? "He likes the refrain, asks for a copy when the pressing lands, and says he'll mention it to the shops."
			: master.Record.hookStrength >= 0.45f
				? "He wants to hear it again once there's a finished 45."
				: "He listens politely, but won't promise a spin yet.";
		Note($"Handed an acetate of \"{TitleForRecord(recordId)}\" to {station.callsign} in {here.regionName}. {reaction}");
		int preOrders = strong ? GeneratePreOrders(recordId, station, master.Record.hookStrength) : 0;
		message = $"{station.callsign}: {reaction}" + (preOrders > 0
			? $" Word gets round: {preOrders} account{(preOrders == 1 ? "" : "s")} will be ringing the office about it in the next few days. Be there to pick up." : "");
		Changed?.Invoke();
		return true;
	}
	/// <summary>True when the station's town is the town you're standing in, so you can walk in.</summary>
	public bool IsStationInCurrentTown(RadioStation station) =>
		station != null && DistanceModel.GetCityByName(station.cityName)?.cityId is { } cityId && cityId == CurrentCityId;
	public IEnumerable<string> WorkedCities => workedCities;

	// ── Promo servicing (directive §3.2) ────────────────────────────────────────────────────────
	// A copy sent months ago is in a stack somewhere, not on the turntable -- servicing decays out
	// after this many chart weeks, same order of magnitude as a pitch's record-memory settlement.
	public const int ServicingDecayWeeks = 16;

	private RecordServicing FindServicingRow(string recordId, string stationId) =>
		string.IsNullOrEmpty(recordId) || string.IsNullOrEmpty(stationId) ? null
			: servicing.FirstOrDefault(s => s.RecordId == recordId && s.StationId == stationId);

	/// <summary>Whether this station has a live (not decayed) serviced copy of this record right now --
	/// the fact Objection.NotServiced and Resolve() gate on. Directive invariant 2: nothing gets played
	/// that nobody has been sent.</summary>
	public bool IsServiced(string recordId, string stationId) {
		RecordServicing row = FindServicingRow(recordId, stationId);
		if (row == null) return false;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		return week - row.Week <= ServicingDecayWeeks;
	}

	/// <summary>The conviction of the live serviced copy, or 0 if none (decayed or never sent).</summary>
	public float ServicingConviction(string recordId, string stationId) {
		RecordServicing row = FindServicingRow(recordId, stationId);
		if (row == null) return 0f;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		return week - row.Week <= ServicingDecayWeeks ? row.Conviction : 0f;
	}

	/// <summary>Records a copy as sent. A later, stronger servicing (a hand-delivery after a cold
	/// mailing) overwrites the row rather than stacking -- one copy per station is what matters, and
	/// the best one you've sent is the one on the turntable.</summary>
	private void ServiceStation(string recordId, string stationId, float conviction, ServicingSource source) {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		RecordServicing row = FindServicingRow(recordId, stationId);
		if (row == null) { row = new RecordServicing { RecordId = recordId, StationId = stationId }; servicing.Add(row); }
		if (row.Week > 0 && conviction < row.Conviction && week - row.Week <= ServicingDecayWeeks) return; // don't downgrade a live, better copy
		row.Week = week;
		row.Conviction = conviction;
		row.Source = source;
	}

	/// <summary>The session on the console waiting for takes to be kept, or null.</summary>
	public PendingSession Session => pendingSession;

	/// <summary>The live set a signed act carries, or an empty list.</summary>
	public IReadOnlyList<RepertoireItem> RepertoireFor(string artistId) =>
		artistId != null && repertoire.TryGetValue(artistId, out List<RepertoireItem> set)
			? set : (IReadOnlyList<RepertoireItem>)Array.Empty<RepertoireItem>();

	/// <summary>Raised whenever anything the desk UI displays has changed.</summary>
	public event Action Changed;
	/// <summary>A moment worth stopping the player for (the vinyl landing), with the line to announce. The
	/// desk scene shows it as a banner; it never carries state, so a missed one costs nothing.</summary>
	public event Action<string> Announcement;

	// What happened this morning that a calendar skip should stop for. Filled by the day-start handlers, cleared
	// at the start of the next day, read by TimeManager.PlayerStopProbe while a skip runs.
	private readonly List<(string Title, EventType Type)> skipStops = new();

	/// <summary>Marks the morning as worth stopping a skip for. Office events (a ringing phone) only count
	/// while the player is at the home office -- on the road he isn't there to hear them, so they don't wake
	/// a skip that is covering his trip.</summary>
	private void FlagSkipStop(string title, EventType type, bool officeOnly = false) {
		if (officeOnly && !AtHome) return;
		if (skipStops.Any(stop => stop.Title == title)) return;
		skipStops.Add((title, type));
	}

	/// <summary>Released, sellable copies sitting in the office while nobody works an account: no shop or operator
	/// approached since <paramref name="idleDays"/> days ago and no runner on a route. 0 when someone is working them.
	/// (Playtest 2026-11-04: a 14-day skip with 725 records in the office raised no flag and sold nothing.)</summary>
	public int UnworkedOfficeCopies(out int idleDays) {
		idleDays = 0;
		if (Label == null || runner?.RouteStopIds.Count > 0) return 0;
		var released = ReleasedRecords.Where(r => r?.baseRecord != null).ToDictionary(r => r.baseRecord.recordId, r => r.baseRecord.releaseDate, StringComparer.Ordinal);
		var sitting = inventory.Where(kv => kv.Value.Remaining > 0 && released.ContainsKey(kv.Key)).ToList();
		if (sitting.Count == 0) return 0;
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		GameDate since = sitting.Select(kv => released[kv.Key]).Where(d => d.year > 0).DefaultIfEmpty(today).Aggregate((a, b) => a < b ? a : b);
		foreach (PlayerStop stop in EnsureStops().Values)
			if (stop.LastApproachDate.year > 0 && stop.LastApproachDate > since) since = stop.LastApproachDate;
		idleDays = Math.Max(0, (new DateTime(today.year, today.month, today.day) - new DateTime(since.year, since.month, since.day)).Days);
		return sitting.Sum(kv => kv.Value.Remaining);
	}

	public const int UnworkedStockStopDays = 7;

	/// <summary>A skip stops once a week while stock sits unworked, so a long skip can't quietly sell nothing.</summary>
	private void FlagUnworkedStock() {
		int copies = UnworkedOfficeCopies(out int idle);
		if (copies > 0 && idle > 0 && idle % UnworkedStockStopDays == 0)
			FlagSkipStop($"{copies:N0} records in the office and nobody has worked an account for {idle} days", EventType.Reminder);
	}

	private (string Title, EventType Type)? ProbeSkipStop() {
		if (skipStops.Count == 0) return null;
		// The vinyl and the ship date outrank a phone call when several land on the same morning.
		EventType lead = skipStops.OrderBy(stop => stop.Type == EventType.PressingPlantDelivery ? 0 : stop.Type == EventType.RecordRelease ? 1 : 2).First().Type;
		string title = string.Join("  •  ", skipStops.Select(stop => stop.Title));
		skipStops.Clear();
		return (title, lead);
	}

	/// <summary>The soonest thing the player is waiting on that the calendar does not list: a pressing landing
	/// or a dated release. Lets "skip to next event" name what it will really stop for.</summary>
	public (GameDate Date, string Title)? NextPlayerEvent(GameDate after) {
		(GameDate Date, string Title)? best = null;
		void Consider(GameDate date, string title) {
			if (date <= after) return;
			if (best == null || date < best.Value.Date) best = (date, title);
		}
		foreach (PressOrder order in pressOrders) Consider(order.ShownArrives, $"vinyl for \"{TitleForRecord(order.RecordId)}\" lands");
		foreach (PlannedRelease release in planned.Where(entry => entry.Dated))
			Consider(release.Date, $"\"{release.Master?.SongTitle}\" ships");
		return best;
	}

	public override void _EnterTree() {
		if (Instance != null && Instance != this) { QueueFree(); return; }
		Instance = this;
	}

	public override void _Ready() {
		if (TimeManager.Instance != null) {
			TimeManager.Instance.OnDayStarted += OnDayStarted;
			TimeManager.Instance.OnDayEnded += FinishOfficeDay;
			TimeManager.Instance.OnHourChanged += OnHourChanged;
			// PlayerDesk is the last autoload, so this handler runs after ChartManager's --
			// which is where the week is settled and the revenue booked. The books are read
			// after that, never during it.
			TimeManager.Instance.OnWeekEnded += OnWeekEnded;
			// Likewise last for the month: CompetitorManager has already charged the player's overhead
			// by the time this runs, so the solvency check reads the post-overhead balance.
			TimeManager.Instance.OnMonthChanged += OnMonthChanged;
			TimeManager.Instance.PlayerStopProbe = ProbeSkipStop;
			TimeManager.Instance.PlayerDeadlineStop = StopSkipForOfficeProof;
			TimeManager.Instance.PlayerPhoneStop = StopSkipForDj;
			TimeManager.Instance.LateStopProbe = StudioLateStop;
			AttachFatigueClock(TimeManager.Instance);
		}
		if (RosterManager.Instance != null) {
			RosterManager.Instance.OnDailyTalentMarketAppointment += OnRivalTalentMarketAppointment;
			// A rival's daily market choosing an act the player is pursuing courts it instead of signing on the spot, and the
			// player's visible pursuit weights the AI's slates. Both are inert without a player label (PlayerDesk.RivalCourtship).
			RosterManager.Instance.PlayerPursuitInterceptor = InterceptAiNomination;
		}
		// A watched act's deal, or one that knows you, ending at an AI label (PlayerDesk.SignedClock). Inert without a player label.
		RosterManager.ContractEndObserver = OnAiContractEnded;
		SceneRecruitmentService.ActVisibility = AiVisibilityWeight;
		// Acts that agreed to think over the player's approach go back to the population owner's weekly activation pass.
		if (ArtistManager.Instance != null) ArtistManager.Instance.DirectApproachProvider = DirectApproachIds;
		InitBandRoom();
		MechanicalRoyaltyService.WriterHalfPaid = OnWriterHalfPaid;
		MechanicalRoyaltyService.OutsiderCutInPaid = OnOutsiderCutInPaid;
	}

	public override void _ExitTree() {
		TeardownBandRoom();
		if (MechanicalRoyaltyService.WriterHalfPaid == OnWriterHalfPaid) MechanicalRoyaltyService.WriterHalfPaid = null;
		if (MechanicalRoyaltyService.OutsiderCutInPaid == OnOutsiderCutInPaid) MechanicalRoyaltyService.OutsiderCutInPaid = null;
		if (TimeManager.Instance != null) {
			TimeManager.Instance.OnDayStarted -= OnDayStarted;
			TimeManager.Instance.OnDayEnded -= FinishOfficeDay;
			TimeManager.Instance.OnHourChanged -= OnHourChanged;
			TimeManager.Instance.OnWeekEnded -= OnWeekEnded;
			TimeManager.Instance.OnMonthChanged -= OnMonthChanged;
			if (TimeManager.Instance.PlayerStopProbe == ProbeSkipStop) TimeManager.Instance.PlayerStopProbe = null;
			if (TimeManager.Instance.PlayerPhoneStop == StopSkipForDj) TimeManager.Instance.PlayerPhoneStop = null;
			if (TimeManager.Instance.PlayerDeadlineStop == StopSkipForOfficeProof) TimeManager.Instance.PlayerDeadlineStop = null;
			if (TimeManager.Instance.LateStopProbe == StudioLateStop) TimeManager.Instance.LateStopProbe = null;
			DetachFatigueClock(TimeManager.Instance);
		}
		if (RosterManager.Instance != null) RosterManager.Instance.OnDailyTalentMarketAppointment -= OnRivalTalentMarketAppointment;
		if (RosterManager.ContractEndObserver == OnAiContractEnded) RosterManager.ContractEndObserver = null;
		if (Instance == this) Instance = null;
	}

	private bool announcingCallbacks;
	private void OnHourChanged(int hour) {
		if (Label == null) return;
		announcingCallbacks = true;
		try { LetItRing(); ResolveRings(AtTheDeskNow); ExpireDecisionCalls(); AnnounceDueCallbacks(); SweepMissedAppointments(); } finally { announcingCallbacks = false; }
		Changed?.Invoke();
	}

	private void OnRivalTalentMarketAppointment(RosterManager.DailyTalentMarketAppointment appointment) {
		if (Label == null || appointment?.SelectedArtist == null || appointment.Label == null || appointment.Label.isPlayerOwned) return;
		RecordRivalSigning(appointment);
		RecordRivalLook(appointment);
        // Internal nominations are not sourced player knowledge in the expanded notebook.
        if (LocalScenes.ScoutingExperience) return;
		WatchNote entry = notebook.FirstOrDefault(note => note.Artist?.artistId == appointment.SelectedArtist.artistId);
		if (entry == null || (entry.LastRivalInterestDate.HasValue && entry.LastRivalInterestDate.Value == appointment.Date)) return;
		if (appointment.Outcome is not ("AcceptedUncontested" or "AcceptedArtistChoice" or "LostArtistChoice" or "Nominated")) return;
		entry.LastRivalInterestDate = appointment.Date;
		string label = appointment.WinnerLabelId == appointment.Label.labelId
			? appointment.Label.labelName
			: ChartManager.Instance?.GetLabelById(appointment.WinnerLabelId)?.labelName ?? appointment.Label.labelName;
		Note($"A&R heard that {label} was looking at {entry.Artist.stageName}.");
	}

	/// <summary>
	/// The monthly reckoning. CompetitorManager has already taken this month's overhead out of the bank by
	/// the time this runs (PlayerDesk is the last autoload). If that has put the label past its credit line,
	/// the run ends now; if it has merely put it under water, the bank tolerates a few months of that before
	/// pulling the plug. Climb back to black and the count resets -- a bad month is survivable, a bad quarter
	/// is not.
	/// </summary>
	private void OnMonthChanged(GameDate date) {
		if (Label == null || IsGameOver) return;
		BillOfficeAccount(date);
		CloseConvictionQuarter(date);
		// Early-game §4.3: the backer's payment comes out after the overhead and before the bank looks. It is taken from
		// cash above zero only, so it can't turn a check red.
		// The performing-rights statement lands that morning, before either (a quarter's radio plays, a quarter late).
		PerformanceStatement(date);
		SettleBacker(date);
		// Inner-life §3.2: the lien's deadline, after the backer and before the bank. Cash above zero only.
		EnforceLien(date);
		CloseInstinctFeatYear(date);
		if (IsGameOver) return;
		if (CreditorsCarryMonth()) { if (!IsGameOver) { CheckForManagerInterest(); CheckForMaturedContracts(date.year); } Changed?.Invoke(); return; }
		if ((Label.cashReserves < CreditFloor || Label.cashReserves < 0f && monthsInTheRed + 1 >= MaxMonthsInTheRed) && CreditorsInstead()) return;
		if (Label.cashReserves < CreditFloor) {
			GameOver($"You ran past your ${-CreditFloor:N0} credit line. The creditors have closed {Label.labelName} down.");
			return;
		}
		if (Label.cashReserves < 0f) {
			monthsInTheRed++;
			if (monthsInTheRed >= MaxMonthsInTheRed) {
				GameOver($"{MaxMonthsInTheRed} months in the red with the bills unpaid. {Label.labelName} folds.");
				return;
			}
			Note($"Another month in the red (${Label.cashReserves:N0}). {Plural.Of(MonthsOfGraceLeft, "month")} before the bank closes you.");
		} else if (monthsInTheRed > 0) {
			monthsInTheRed = 0;
			Note("Back in the black -- the bank's off your back for now.");
		}
		CheckForManagerInterest();
		CheckForMaturedContracts(date.year);
		Changed?.Invoke();
	}

	private void GameOver(string reason, bool bankrupt = true) {
		IsGameOver = true;
		GameOverReason = reason;
		if (Label != null && bankrupt) Label.status = LabelStatus.Bankrupt;
		Note($"THE DOORS CLOSE: {reason}");
		Changed?.Invoke();
	}

	// ========================================================================
	// FOUNDING
	// ========================================================================

	// Shim for the save-load probe (and any caller that doesn't need the archetype picker).
	public bool FoundLabel(string labelName, string cityId, out string message) =>
		FoundLabel(labelName, cityId, FoundingArchetype.TradeInsider, out message);

	public bool FoundLabel(string labelName, string cityId, FoundingArchetype archetype, out string message) =>
		FoundLabel(labelName, cityId, archetype, null, out message);

	/// <summary>Founds the label wearing the crest, colours and lettering the player picked. A null brand lets the
	/// label derive one from its name, so skipping the picker still yields a unique look.</summary>
	public bool FoundLabel(string labelName, string cityId, FoundingArchetype archetype, LabelBrand brand, out string message) =>
		FoundLabel(labelName, cityId, archetype, brand, null, out message);

	/// <summary>Founds the label and signs the New Year's Eve lien whose holder the "What do you remember?" answers narrow
	/// (inner-life §3.1a). Null answers are an honest blank: every holder equally likely.</summary>
	public bool FoundLabel(string labelName, string cityId, FoundingArchetype archetype, LabelBrand brand, PartyMemory party, out string message) {
		if (Label != null) { message = "You already run a label."; return false; }
		// The player picks the town they work out of; the market it sits in is inferred from it.
		MarketCity city = DistanceModel.GetCityById(cityId);
		if (city == null) { message = "Pick a home town first."; return false; }
		MarketRegion region = ChartManager.Instance?.GetRegionById(city.parentRegionId);
		if (region == null) { message = "That town has no market resolved."; return false; }

		FoundingArchetypeData.ArchetypeProfile profile = FoundingArchetypeData.Get(archetype);
		Archetype = archetype;
		// The run's own copy: December points raise it (§4.3), and the archetype's table is shared static data.
		BaseInstinctProfile = CopyInstincts(profile.Instincts);
		RestoreInstinctGrowth(0, null);
		instinctFeats = new() { CompleteScandalRecord = true };
		RestoreRenown(null);
		lineWeeks.Clear();
		linePasses.Clear();
		regionSalesHistory.Clear();
		RestoreFirstWeek(null);   // onboarding T3: a fresh first-week card
		ashtrayDay = ashtrayBatches = 0;

		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		var label = new AILabel {
			labelId = "player_label",
			labelName = string.IsNullOrWhiteSpace(labelName) ? "Player Records" : labelName.Trim(),
			founderName = "You",
			headquartersCity = city.name,
			archetype = LabelArchetype.RegionalHustler,
			tier = LabelTier.Small,
			foundedYear = year,
			isHistorical = false,
			isPlayerOwned = true,
			status = LabelStatus.Stable,
			homeRegion = region.regionId,
			// You have no standing distribution at all: your own markets are worked town by town out of
			// the trunk (daily, in PlayerDesk), and the weekly engine only sells where a wholesale house
			// carries you -- so distributionRegions starts empty. Everything past this is earned.
			strongRegions = new[] { region.regionId },
			distributionRegions = Array.Empty<string>(),
			cashReserves = profile.Capital,
			maxRosterSize = PlayerRosterCapacity,
			nationalReach = 0.02f,
			budgetLevel = 0.15f,
			scoutingAbility = profile.ScoutingAbility,
			productionQuality = profile.ProductionQuality,
			marketingPower = profile.MarketingPower,
			riskTolerance = profile.RiskTolerance,
			artistLoyalty = profile.ArtistLoyalty,
			payolaWillingness = profile.PayolaWillingness,
			releasesPerMonth = 0.5f,
			populationOrigin = LabelPopulationOrigin.RuntimeFounded,
			runtimeBirthWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? 0,
			runtimeBirthYear = year
		};
		label.brand = brand?.Clone() ?? LabelBrand.Derive(label.labelName);
		label.distributionStrength = 0.05f;
		label.preferredGenres = TopRegionalGenres(region, 2);
		label.secondaryGenres = Array.Empty<Genre>();
		label.roster = new List<SimulatedArtist>();
		label.SetOperatingRosterTarget(1, LabelOperatingTargetReason.RuntimeBootstrap, label.runtimeBirthWeek);
		DistanceModel.AssignHomeCity(label);

		ChartManager.Instance?.RegisterLabel(label);
		CompetitorManager.Instance?.RegisterLabel(label);
		Label = label;
		StartFatigue();
		RestoreConvictionDrawer(null);
        scoutingKnowledge = new ScoutingKnowledgeSaveData { FoundingHistoryStarted = false };
		scoutingNegotiations.Clear();
		PendingRenewal = null;
        contractCommitments.Clear();
        rivalOffers.Clear();
        rosterDepartures.Clear();
		catalogNumbers.Clear();
		pencilledErrands.Clear();
		rolodex.Clear();
		pendingSigningMoment = null;
        ResetRosterWatch();
		PolarPlayerPerception.Reset();
		currentCityId = city.cityId; // you start at your own office
		townStopId = null;
		activeSitting = null;
		GameOverTitle = null;
		FoundLien(party);
		LocalSceneRoomService.RebookOpeningForPlayer(TimeManager.Instance?.CurrentDate ?? GameDate.StartDate);

		Note($"{label.labelName} opens for business in {city.name}, {region.regionName} with ${profile.Capital:N0}.");
		Note($"A lien for ${lien.FaceSum:N0}, signed last night, falls due on {lien.Deadline.ToHeadlineString()}.");
		foundedThisSession = label;
		message = $"{label.labelName} is open.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>Saves made before scene originals had names carry the literal placeholder in a signed act's repertoire.
	/// Give each unrecorded one the act's keyed title on load; anything already cut keeps the title it was printed with.</summary>
	private void RenameScenePlaceholderOriginals() {
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		foreach (var (artistId, set) in repertoire) {
			var artist = ArtistManager.Instance?.GetArtist(artistId);
			if (artist == null) continue;
			int index = 0;
			foreach (var item in set.Where(i => i.IsOriginal && !i.Recorded && i.Title == "Unrecorded original"))
				item.Title = LocalSceneRoomService.OriginalTitle(artist, year, index++);
		}
	}

	private static Genre[] TopRegionalGenres(MarketRegion region, int count) =>
		(region.genrePreferences ?? Array.Empty<GenrePreference>())
			.OrderByDescending(preference => preference.affinity)
			.Take(count)
			.Select(preference => preference.genre)
			.DefaultIfEmpty(Genre.RockAndRoll)
			.ToArray();

	// ========================================================================
	// SCOUTING
	// ========================================================================

	/// <summary>The room a venue draws. Empty means "anyone worth a pop label's evening".</summary>
	internal static IReadOnlyCollection<GenreFamily> FamiliesFor(ScoutingVenue venue) => venue switch {
		// The clubs, dance halls and roadhouses -- where the loud, young, danceable acts play.
		ScoutingVenue.ClubsAndRoadhouses => new[] {
			GenreFamily.Rock, GenreFamily.RhythmAndSoul, GenreFamily.Blues, GenreFamily.Latin, GenreFamily.Caribbean },
		// The theatres, supper clubs and ballrooms -- traditional pop, vocal, and jazz.
		ScoutingVenue.TheatresAndSupperClubs => new[] { GenreFamily.Pop, GenreFamily.Jazz },
		// The honky-tonks and coffee houses -- country and folk.
		ScoutingVenue.HonkyTonks => new[] { GenreFamily.Country, GenreFamily.Folk },
		// Publishers, agents and the trade -- no family filter, but the connected acts are better.
		_ => Array.Empty<GenreFamily>()
	};

	/// <summary>How far a scout's ear can be off on one hearing: the spread of every live-set read.</summary>
	public static float ScoutingReadNoise(float scoutingAbility) => Mathf.Lerp(0.30f, 0.10f, Mathf.Clamp(scoutingAbility, 0f, 1f));

	public static string VenueName(ScoutingVenue venue) => venue switch {
		ScoutingVenue.ClubsAndRoadhouses => "the clubs & roadhouses",
		ScoutingVenue.TheatresAndSupperClubs => "the theatres & supper clubs",
		ScoutingVenue.HonkyTonks => "the honky-tonks",
		_ => "an industry meet"
	};

	/// <summary>When each kind of room is worth showing up to, as [open, close) hours on the 24h clock.
	/// Clubs are a night thing; the trade keeps business hours; honky-tonks run lunchtime sets on.</summary>
	public static (int Open, int Close) VenueHours(ScoutingVenue venue) => venue switch {
		ScoutingVenue.ClubsAndRoadhouses => (17, 21),     // the acts don't go on until night
		ScoutingVenue.TheatresAndSupperClubs => (14, 21), // matinee through the supper show
		ScoutingVenue.HonkyTonks => (12, 21),             // lunchtime sets right through closing
		_ => (9, 17)                                       // publishers and agents keep an office day
	};

	private static string Clock12(int hour) {
		int h = ((hour + 11) % 12) + 1;
		return $"{h} {(hour < 12 || hour >= 24 ? "AM" : "PM")}";
	}

	private bool VenueOpenNow(ScoutingVenue venue, out string message) {
		int hour = TimeManager.Instance?.CurrentHour ?? 12;
		(int open, int close) = VenueHours(venue);
		if (hour >= open && hour < close) { message = string.Empty; return true; }
		message = hour < open
			? $"{Capitalize(VenueName(venue))} don't get going until {Clock12(open)}. Come back later."
			: $"{Capitalize(VenueName(venue))} have wound down for the night.";
		return false;
	}

	private static string Capitalize(string text) =>
		string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

	private static GenreFamily FamilyOf(SimulatedArtist artist) =>
		GenreCatalog.Get(GenreCatalog.MapLegacy(artist.primaryGenre,
			TimeManager.Instance?.CurrentDate.year ?? 1960)).Family;

	/// <summary>
	/// The genres that are, in period terms, "manufactured" industry product -- youth pop assembled and
	/// worked by the trade (Brill-Building teen pop, girl groups, bubblegum, sunshine pop, doo-wop, and
	/// a lot of rock'n'roll). These are who the industry meet points you at, and they command more.
	/// </summary>
	private static HashSet<Genre> ManufacturedGenres => ContractPricing.ManufacturedGenres;

	/// <summary>
	/// What an unknown act asks to sign, by the room you found them in. The room IS the price band in
	/// 1960: a rock'n'roll quartet in a roadhouse takes dinner money and a promise, a professional act
	/// working a supper club has a going rate, and the trade's manufactured product arrives with people
	/// behind it and a number in mind. These are the BASE asks -- the act's own talent and standing
	/// scale them in <see cref="VenueAdvanceAsk"/>, and a manager scales them again on top.
	/// The bands live in <see cref="ContractPricing"/>, which prices an unproven act the same way for the AI's labels.
	/// </summary>
	private static float VenueAdvanceBase(ScoutingVenue venue) => ContractPricing.VenueBase(venue);

	/// <summary>
	/// The advance this act asks the player for. Venue sets the band; the act's talent and any standing
	/// it has scale inside it (same shape as the AI's offer curve, so the two read consistently); the
	/// manager multiplies on top, which is why a Shark on a bar band is still a tell. Rounded to a
	/// number a period contract would actually carry.
	/// </summary>
	/// <summary>What the town's acts ask relative to the national going rate. An unrecorded town is the home office's.</summary>
	private float AskScaleFor(string cityId) =>
		CityProfiles.Get(string.IsNullOrEmpty(cityId) ? Label?.homeCityId : cityId).AskScale;

	/// <summary>The range an unknown act in this room usually asks for, in the town the player is standing in:
	/// the room's base band across the half-to-double talent spread. For the A&amp;R room picker, so the price
	/// of a room is on the screen before the money is spent.</summary>
	public (float Low, float High) TypicalAsk(ScoutingVenue venue) {
		float band = VenueAdvanceBase(venue) * AskScaleFor(CurrentCityId);
		return (RoundToContractFigure(band * 0.5f), RoundToContractFigure(band * 2f));
	}

	private static float VenueAdvanceAsk(SimulatedArtist artist, ScoutingVenue venue, float marketScale = 1f) {
		float talent = 0.5f + (artist.CalculateBaseQuality() * 1.5f);          // 0.5x .. 2.0x
		float standing = 1f + (artist.reputation * 2f) + (artist.momentum * 1.5f);
		float ask = VenueAdvanceBase(venue) * talent * standing * marketScale
			* ManagerProfile.Of(artist.manager).AdvanceDemandMult;
		// Apply heat after the legacy rounding, so low-dollar asks cannot jump past the 10% ceiling.
		return RoundToContractFigure(ask) * ScenePriceFeedback.Multiplier(artist);
	}

	/// <summary>
	/// The royalty the act expects, by the room. Same logic as the advance band: what a 1960 act asked
	/// for was set by who was standing next to them, and for a small act with no representation that was
	/// one to three points -- Stevie Wonder's first Motown deal was ~2%, the Jackson 5's later ~2.7%.
	/// The supper-club professional has a going rate; the trade's product is represented and knows it.
	///
	/// This is the rate with a REASONABLE CHANCE OF ACCEPTANCE, not a floor and not a promise. The player
	/// can offer under it (see <see cref="PlayerRoyaltyFloor"/>); the further under, the likelier the
	/// pushback -- see SimTools/ContractNegotiationDirective.md Part 2 for the acceptance curve.
	/// Player-only: AI signings keep pricing off <see cref="AILabel.CalculateRoyaltyRate"/>.
	/// </summary>
	private static float VenueRoyaltyBaseline(SimulatedArtist artist, ScoutingVenue venue) {
		float band = venue switch {
			ScoutingVenue.HonkyTonks             => 0.015f,  // a point and a half and a handshake
			ScoutingVenue.ClubsAndRoadhouses     => 0.020f,  // the standard small-act deal
			ScoutingVenue.TheatresAndSupperClubs => 0.030f,  // working pros with a going rate
			ScoutingVenue.IndustryMeets          => 0.045f,  // represented, and they know the number
			_                                    => 0.020f
		};
		// An act with a career behind it has leverage regardless of the room it is playing tonight.
		band += artist.careerState switch {
			CareerState.Superstar => 0.05f, CareerState.Star => 0.03f,
			CareerState.Established => 0.015f, CareerState.Rising => 0.005f, _ => 0f
		};
		band *= ManagerProfile.Of(artist.manager).RoyaltyDemandMult;
		// Quarter-point steps: contracts were not written to four decimal places.
		return Mathf.Clamp(Mathf.Round(band * 400f) / 400f, PlayerRoyaltyFloor, 0.15f);
	}

	/// <summary>How low the player is ALLOWED to write it. Half a point is the bottom of what the era
	/// actually papered (the Beatles' 1962 EMI deal worked out under one point). Whether the act signs
	/// it is a different question from whether the form accepts it.</summary>
	public const float PlayerRoyaltyFloor = 0.005f;

	/// <summary>
	/// The deliverables the player's ask opens on: 2-3 singles a year is the period norm for a new
	/// act, tapering to none once a career is established -- the same career-state gate
	/// <see cref="AILabel.CalculateContractSinglesObligation"/> uses, so a Star isn't shown a quota a
	/// real Star wouldn't carry. Player-only re-price, same spirit as <see cref="VenueAdvanceAsk"/>
	/// and <see cref="VenueRoyaltyBaseline"/> -- the AI's own obligation formula is untouched.
	/// </summary>
	private static int PlayerDeliverablesAsk(SimulatedArtist artist, int termYears, int year) {
		if (year > AILabel.SinglesObligationFinalYear) return 0;
		if (artist.careerState is CareerState.Established or CareerState.Star or CareerState.Superstar) return 0;
		float perYear = artist.careerState == CareerState.Rising ? 3f : 2f;
		return Mathf.Clamp(Mathf.RoundToInt(perYear * Mathf.Max(1, termYears)), 1, 24);
	}

	/// <summary>Advances were written in round money: $5 steps under a hundred, $25 steps over it.</summary>
	private static float RoundToContractFigure(float amount) =>
		amount < 100f ? Mathf.Max(5f, Mathf.Round(amount / 5f) * 5f) : Mathf.Round(amount / 25f) * 25f;

	/// <summary>
	/// An evening working one kind of room in the player's own market. Returns the acts they got a look
	/// at: unsigned, local, playing the genres that room draws, read through the label's own ear rather
	/// than perfectly. An industry meet is different in kind -- it points you at the trade's manufactured
	/// youth-pop product, polished and pricier, rather than whoever is playing the local scene.
	/// </summary>
	public bool ScoutVenue(ScoutingVenue venue, out string message) {
		if (!Require(ScoutHours, out message)) return false;
		if (LocalScenes.Rooms) return ScoutScheduledCategory(venue, out message);
        if (!VenueOpenNow(venue, out message)) return false;
		// You scout the scene wherever you physically are -- no signing an act 700 miles from home who'd
		// never relocate. On the road that's the town you're in; otherwise your own market.
		MarketRegion region = CurrentRegion();
		if (region == null) { message = "No market resolved where you are."; return false; }

		if (LocalScenes.Persisting) return ScoutPersistentScene(venue, out message);

		bool trade = venue == ScoutingVenue.IndustryMeets;
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		Dictionary<Genre, float> affinity = BuildRegionAffinity(region);
		IReadOnlyCollection<GenreFamily> families = FamiliesFor(venue);

		Spend(ScoutHours);
		PurgeGeneratedProspects(); // let go of the last slate's unsigned discoveries
		slate.Clear();
		SlateDate = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		int target = (int)GameRandom.RandRange(2, trade ? 3 : 4);

		// Real local unsigned acts the room would draw -- but only genres the market has an ear for, so an
		// implausible act (Tex-Mex in the Great Lakes) never crowds the bill.
		List<SimulatedArtist> realRoom = (ArtistManager.Instance?.GetUnsignedArtists() ?? new List<SimulatedArtist>())
			.Where(a => IsLocal(a, region) && IsWorthAPopLabelsEvening(a)
				&& AdmitsGenre(venue, trade, families, a.primaryGenre, year)
				&& AffinityOf(affinity, a.primaryGenre) >= MinScoutAffinity)
			.ToList();
		float Weight(SimulatedArtist a) => WeightOf(a) * AffinityMultiplier(affinity, a.primaryGenre);
		var slateActs = trade
			? realRoom.OrderByDescending(a => a.CalculateBaseQuality() * AffinityMultiplier(affinity, a.primaryGenre)
				* (float)GameRandom.RandRange(0.85, 1.15)).Take(target).ToList()
			: SampleTheRoom(realRoom, Mathf.Min(target, realRoom.Count), Weight);

		// The scene never runs dry: once the AI has signed the standing pool (it signs nearly all of it),
		// the rest of the bill is fresh local acts coming up -- real, signable artists homed here, in
		// genres the market supports. This is what keeps A&R alive and keeps the bill genre-appropriate.
		List<Genre> plausible = PlausibleGenres(region, affinity, venue, trade, year);
		while (slateActs.Count < target && plausible.Count > 0) {
			SimulatedArtist fresh = GenerateLocalProspect(region, PickByAffinity(plausible, affinity), year);
			if (fresh == null) break;
			slateActs.Add(fresh);
		}

		if (slateActs.Count == 0) {
			Note($"A wasted evening around {VenueName(venue)} in {region.regionName} -- nobody worth hearing.");
			message = "Nobody worth hearing tonight.";
			Changed?.Invoke();
			return true;
		}

		if (trade) EnsureRepresentedActOnFirstMeet(slateActs);

		foreach (SimulatedArtist artist in slateActs) {
			float noise = EarNoise;
			var prospect = new Prospect {
				Artist = artist,
				Venue = venue,
				ReadQuality = PlayerScoutingRead(artist, 0, FatigueFogSteps),
				ReadConfidence = PlayerScoutingConfidence,
				CityId = CurrentCityId,
				AskingAdvance = VenueAdvanceAsk(artist, venue, AskScaleFor(CurrentCityId)),
				Note = DescribeProspect(artist, Label, noise)
			};
			BuildLiveSet(prospect, artist, year, noise);
			prospect.Rough = ReadRough(prospect, null);
			slate.Add(prospect);
		}
		Note($"Worked {VenueName(venue)} in {region.regionName}: {slate.Count} {(slate.Count == 1 ? "act" : "acts")} on the pad.");
		if (slate.Count > 0) TeachFirstWornRead();
		message = $"Caught {slate.Count} {(slate.Count == 1 ? "act" : "acts")}.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>
	/// The first industry meet a player ever works always has someone with a manager on the bill. The meet is
	/// "professionally represented" product by its own description, yet a thin slate can come up all unmanaged,
	/// and then a new player's first signing is the one-click Pushover form and the table (objections, the
	/// hard line, a counter) is never seen. The act is chosen by asking the least, so the lesson is
	/// affordable, and a manager is stamped on a real unsigned act only if none of the slate has one.
	/// </summary>
	private void EnsureRepresentedActOnFirstMeet(List<SimulatedArtist> slateActs) {
		if (firstMeetManagerShown) return;
		firstMeetManagerShown = true;
		if (!ManagerSystem.Enabled || slateActs.Count == 0) return;
		if (slateActs.Any(act => act.manager != ManagerArchetype.None)) return;
		SimulatedArtist pick = slateActs.OrderBy(act => VenueAdvanceAsk(act, ScoutingVenue.IndustryMeets, AskScaleFor(CurrentCityId))).First();
		float roll = GameRandom.Randf();
		pick.manager = roll < 0.5f ? ManagerArchetype.Visionary : roll < 0.8f ? ManagerArchetype.Shark : ManagerArchetype.Svengali;
		pick.managerName = GenerateManagerNameFor(pick);
	}

	// A genre the market has essentially no ear for is not on the bill at all -- this is the hard floor
	// under the softer AffinityMultiplier weighting, and it's what keeps Tex-Mex out of a Detroit club.
	private const float MinScoutAffinity = 0.08f;

	private static float AffinityOf(Dictionary<Genre, float> affinity, Genre genre) =>
		affinity != null && affinity.TryGetValue(genre, out float value) ? value : 0f;

	private static GenreFamily FamilyOfGenre(Genre genre, int year) =>
		GenreCatalog.Get(GenreCatalog.MapLegacy(genre, year)).Family;

	/// <summary>Whether a genre belongs in this room: the trade deals in manufactured youth-pop; every
	/// other room is filtered by the families it draws.</summary>
	internal static bool AdmitsGenre(ScoutingVenue venue, bool trade, IReadOnlyCollection<GenreFamily> families, Genre genre, int year) =>
		trade ? ManufacturedGenres.Contains(genre) : families.Count == 0 || families.Contains(FamilyOfGenre(genre, year));

	/// <summary>The genres a room could plausibly turn up here: in the room's remit and with a real local
	/// audience. Used to generate fresh talent that fits both the venue and the market.</summary>
	private List<Genre> PlausibleGenres(MarketRegion region, Dictionary<Genre, float> affinity, ScoutingVenue venue, bool trade, int year) {
		IReadOnlyCollection<GenreFamily> families = FamiliesFor(venue);
		var genres = new List<Genre>();
		foreach (GenrePreference preference in region?.genrePreferences ?? Array.Empty<GenrePreference>())
			if (preference.affinity >= MinScoutAffinity && AdmitsGenre(venue, trade, families, preference.genre, year))
				genres.Add(preference.genre);
		return genres;
	}

	private static Genre PickByAffinity(List<Genre> genres, Dictionary<Genre, float> affinity) {
		float total = 0f;
		foreach (Genre g in genres) total += AffinityOf(affinity, g);
		float target = total > 0f ? (float)GameRandom.RandRange(0f, total) : 0f;
		foreach (Genre g in genres) { target -= AffinityOf(affinity, g); if (target <= 0f) return g; }
		return genres[genres.Count - 1];
	}

	private static readonly ArtistType[] ScoutableTypes =
		{ ArtistType.Band, ArtistType.SoloMale, ArtistType.SoloFemale, ArtistType.VocalGroup, ArtistType.Duo };

	/// <summary>
	/// Mints a fresh, signable local act in a given genre, homed in the current market -- an up-and-coming
	/// bar band the player just "discovered". Registered as a Seeking prospect so the sign path accepts it;
	/// tracked so it's pulled back out of the population if the player never signs it.
	/// </summary>
	private SimulatedArtist GenerateLocalProspect(MarketRegion region, Genre genre, int year) {
		ArtistManager manager = ArtistManager.Instance;
		if (manager == null) return null;
		ArtistType type = ScoutableTypes[(int)GameRandom.RandRange(0, ScoutableTypes.Length - 1)];
		SimulatedArtist artist = manager.GenerateArtist(type, genre, year, region.regionName);
		if (artist == null) return null;
		artist.prospectMarketStatus = ProspectMarketStatus.Seeking; // otherwise the signing gate refuses it
		generatedProspectIds.Add(artist.artistId);
		return artist;
	}

	/// <summary>Returns every generated prospect the player didn't sign to the ether. Signed ones were
	/// dropped from the tracking set at signing, and the remove is refused for anything now on a label.</summary>
	private void PurgeGeneratedProspects() {
		var kept = new HashSet<string>(notebook.Where(entry => entry?.Artist != null).Select(entry => entry.Artist.artistId), StringComparer.Ordinal);
		foreach (string id in generatedProspectIds.Where(id => !kept.Contains(id)).ToList()) {
			ArtistManager.Instance?.RemoveUnsignedArtist(id);
			generatedProspectIds.Remove(id);
		}
	}

	public bool AddToNotebook(Prospect prospect, out string message) {
		if (prospect?.Artist == null) { message = "No act selected."; return false; }
		if (notebook.Any(entry => entry.Artist?.artistId == prospect.Artist.artistId)) { message = "They already have a card."; return false; }
		if (notebook.Count >= 6) { message = "There's no room for another card. Remove one first."; return false; }
		var entry = new WatchNote {
			Artist = prospect.Artist, Venue = prospect.Venue, CityId = prospect.CityId, SceneRoomId = prospect.SceneRoomId, SceneBillId = prospect.SceneBillId, SourceConnectionId = prospect.SourceConnectionId,
			LastSeen = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate,
			ReadQuality = prospect.ReadQuality, ReadConfidence = prospect.ReadConfidence,
			AskingAdvance = prospect.AskingAdvance, Note = prospect.Note,
			HeardCount = prospect.HeardCount, FollowedUp = prospect.FollowedUp
		};
		entry.LiveSet.AddRange(prospect.LiveSet);
		entry.ExecutionAtNote = ExecutionRead(prospect.Artist);
		entry.FirstNoted = entry.LastSeen;
		entry.Rough = prospect.Rough;
		notebook.Add(entry);
		Note($"Made a card for {prospect.Artist.stageName}.");
		message = $"{prospect.Artist.stageName} has a card in the box.";
		Changed?.Invoke();
		return true;
	}

	public bool RemoveFromNotebook(string artistId) {
		int removed = notebook.RemoveAll(entry => entry?.Artist?.artistId == artistId);
		if (removed > 0) Changed?.Invoke();
		return removed > 0;
	}

	/// <summary>Put a noted act back on the A&R pad without another scouting trip. A follow-up still costs time.</summary>
	public bool RevisitNotebookAct(string artistId, out string message) {
		if (HasScoutingEvidence(artistId)) return OpenScoutingDossier(artistId, out message);
        WatchNote entry = notebook.FirstOrDefault(item => item?.Artist?.artistId == artistId);
		if (entry?.Artist == null) { message = "That act is no longer in the box."; return false; }
		if (!string.IsNullOrEmpty(entry.Artist.labelId)) { message = $"{entry.Artist.stageName} signed with another label."; return false; }
		if (slate.Any(prospect => prospect.Artist?.artistId == artistId)) { message = "They're already on the pad."; return true; }
		if (!VenueOpenNow(entry.Venue, out message)) return false;
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		int staleDays = Mathf.Max(0, (new DateTime(today.year, today.month, today.day) -
			new DateTime(entry.LastSeen.year, entry.LastSeen.month, entry.LastSeen.day)).Days);
		float confidence = Mathf.Max(PlayerScoutingConfidence, entry.ReadConfidence - staleDays / 120f);
		float freshRead = PlayerScoutingRead(entry.Artist,
			Mathf.Max(0, (ChartManager.Instance?.GetCurrentChartWeek() ?? 0) / 4));
		float readQuality = Mathf.Lerp(entry.ReadQuality, freshRead, Mathf.Clamp(staleDays / 120f, 0f, 0.55f));
		var prospect = new Prospect {
			Artist = entry.Artist, Venue = entry.Venue, CityId = entry.CityId, SceneRoomId = entry.SceneRoomId, SceneBillId = entry.SceneBillId, SourceConnectionId = entry.SourceConnectionId, ReadQuality = readQuality,
			ReadConfidence = confidence, AskingAdvance = entry.AskingAdvance,
			Note = DescribeProspect(entry.Artist, Label, Mathf.Lerp(0.30f, 0.10f, confidence)),
			HeardCount = Mathf.Min(entry.HeardCount, entry.LiveSet.Count), FollowedUp = false
		};
		prospect.LiveSet.AddRange(entry.LiveSet);
		prospect.Rough = ReadRough(prospect, entry);
		entry.Rough = prospect.Rough;
		slate.Clear();
		slate.Add(prospect);
		SlateDate = entry.LastSeen;
		message = $"Back on the pad: {entry.Artist.stageName}. Follow-up still takes {TaskTime(FollowUpMinutes)}.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>The market the player is physically in right now (home office by default).</summary>
	private MarketRegion CurrentRegion() {
		string cityId = currentCityId ?? Label?.homeCityId;
		string regionId = DistanceModel.GetCityById(cityId)?.parentRegionId ?? Label?.homeRegion;
		return ChartManager.Instance?.GetRegionById(regionId);
	}

	/// <summary>
	/// The act's live set: a couple of their own numbers plus the covers and standards everybody
	/// played. The originals are stubs -- title and a read only -- until the act is signed and the
	/// song is actually cut; the covers point at real catalog songs so the recording step can pull
	/// the composition. Only <see cref="Prospect.HeardCount"/> of this is visible before a follow-up.
	/// </summary>
	internal void BuildLiveSet(Prospect prospect, SimulatedArtist artist, int year, float readNoise, PcgRandom auditRandom = null, Action<int, List<SongComposition>> auditPool = null, bool sceneRead = false) {
		// Census-only local draws leave the population simulation's global RNG untouched.
		double Draw(double low, double high) => auditRandom == null ? GameRandom.RandRange(low, high) : low + (high - low) * auditRandom.Randf();
		int DrawInt(int low, int high) => auditRandom == null ? (int)GameRandom.RandRange(low, high) : auditRandom.RandiRange(low, high);
		float Read(float truth) => Mathf.Clamp(truth + (float)Draw(-readNoise, readNoise), 0f, 1f);

		// How many of their own the act carries scales with their writing.
		bool flexibleOriginals=PolarSongBehavior.UsePolarFitSelection&&LiveRepertoire.AuditPhase>=4;
		int targetSize = flexibleOriginals ? DrawInt(3,5) : 0;
		int originals = flexibleOriginals ? LiveRepertoire.OriginalCount(artist,year,targetSize) : artist.songwritingAbility > 0.6f ? 2 : artist.songwritingAbility > 0.3f ? 1 : 0;
		for (int i = 0; i < originals; i++) {
			float hook = Mathf.Clamp(artist.songwritingAbility * 0.7f + (float)Draw(-0.15, 0.25), 0f, 1f);
			prospect.LiveSet.Add(new RepertoireItem {
				Title = auditRandom != null ? (sceneRead ? LocalSceneRoomService.OriginalTitle(artist, year, i) : "Census original") : NameGenerator.Instance?.GenerateSongTitle(artist.primaryGenre, year, artist.artistId) ?? $"Untitled",
				SourceTag = "their own", IsOriginal = true, Genre = artist.primaryGenre,
				ContentContext = artist.primaryGenre==Genre.Gospel?SongContentContext.Sacred:SongContentContext.Secular,
				ReadHook = Read(hook), ReadQuality = Read(hook)
			});
		}
		// --writer-song-stock: the originals they play are their writers' actual book songs. Off: no-op.
		if (auditRandom == null) AttachBookSongs(prospect.LiveSet, artist, Read);
		// An unpublished professional composition is new material, with its real song identity.
		if(flexibleOriginals && (!LiveRepertoire.AuditGenreRepair||artist.primaryGenre!=Genre.Comedy) && LiveRepertoire.SetMix(artist,year)==null && prospect.LiveSet.Count<targetSize &&
			RepertoireTaxonomy.Unit(artist.artistId+"|supplied-new")<(1-artist.songwritingAbility)*.20f) {
			var supplied=CompositionCatalogService.GetProfessionalForGenre(artist.primaryGenre)
				.Where(s=>s.originYear<=year&&s.repertoireFirstReleaseYear==0)
				.OrderByDescending(s=>LiveRepertoire.Preference(s,artist,year,TimeManager.Instance?.CurrentDate.month??1)).FirstOrDefault();
			if(supplied!=null&&LiveRepertoire.EligibleLive(supplied,artist))prospect.LiveSet.Add(new RepertoireItem {Title=supplied.title,SongId=supplied.songId,SourceTag="new supplied song",IsOriginal=true,Genre=supplied.primaryGenre,ContentContext=supplied.contentContext,ReadHook=Read(supplied.commercialHook),ReadQuality=Read(supplied.GetCraftScore())});
		}

		// Fill the rest of the set (aim for 3-5 songs total) with the covers and standards on offer.
		// Genre-exact first, then the whole family, so a small-genre act still walks in with a set --
		// the same cross-family pools the recording service draws from.
		var pool = new List<SongComposition>();
		pool.AddRange(CompositionCatalogService.GetStandardsForGenre(artist.primaryGenre));
		pool.AddRange(CompositionCatalogService.GetCoverableHitsForGenre(artist.primaryGenre));
		if (pool.Count < 4) {
			GenreFamily family = FamilyOf(artist);
			pool.AddRange(CompositionCatalogService.GetStandardsForFamily(family));
			pool.AddRange(CompositionCatalogService.GetCoverableHitsForFamily(family));
		}
		if(PolarSongBehavior.UsePolarFitSelection&&LiveRepertoire.AuditPhase>=2) pool=LiveRepertoire.Pool(artist,year,TimeManager.Instance?.CurrentDate.month??1);
		if(PolarSongBehavior.UsePolarFitSelection)pool=pool.Where(s=>LiveRepertoire.EligibleLive(s,artist)).ToList();
		int want = (flexibleOriginals ? targetSize : DrawInt(3, 5)) - prospect.LiveSet.Count;
		if (PolarSongBehavior.UsePolarFitSelection) {
			if(LiveRepertoire.AuditPhase<2&&SongMaterialSelectionService.IsRockSongbookContext(artist.primaryGenre))pool.AddRange(SongMaterialSelectionService.RockLiveCoverPool(artist.primaryGenre));
			int authoredReplacement=0;
			foreach (var song in SongMaterialSelectionService.SelectLiveCovers(pool, artist, year, want)) {
				prospect.LiveSet.Add(new RepertoireItem {
					Title = song.title, SourceTag = artist.primaryGenre==Genre.Comedy&&LiveRepertoire.OwnOriginal(song,artist)?"their own":song.EstablishedAsOf(year) ? "standard" : "cover", IsOriginal = false,
					SongId = song.songId, Genre = song.primaryGenre, ContentContext = song.contentContext,
					ReferenceMasterId = PolarSongBehavior.Reference(song, year)?.masterId ?? "demo:" + song.songId,
					ReadHook = Read(song.commercialHook), ReadQuality = Read(song.GetCraftScore())
				});
			}
			// Comedians author the rest of their programme instead of borrowing a
			// stranger's routine. Keyed placeholder reads add no global RNG draws.
			if(LiveRepertoire.AuditGenreRepair&&artist.primaryGenre==Genre.Comedy&&flexibleOriginals)while(prospect.LiveSet.Count<targetSize) {
				int slot=prospect.LiveSet.Count;float hook=Mathf.Clamp(artist.songwritingAbility*.7f+
					RepertoireTaxonomy.Unit($"{artist.artistId}|new-routine|{year}|{TimeManager.Instance?.CurrentDate.month??1}|{slot}")*.4f-.15f,0,1);
				float noise=(RepertoireTaxonomy.Unit($"{artist.artistId}|routine-read|{year}|{slot}")*2-1)*readNoise;
				prospect.LiveSet.Add(new RepertoireItem {Title="New routine",SourceTag="their own",IsOriginal=true,Genre=Genre.Comedy,
					ContentContext=SongContentContext.Secular,ReadHook=Mathf.Clamp(hook+noise,0,1),ReadQuality=Mathf.Clamp(hook+noise,0,1)});
				authoredReplacement++;
			}
			auditPool?.Invoke(want-authoredReplacement, pool);
			prospect.HeardCount = Mathf.Min(prospect.LiveSet.Count, DrawInt(1, 2));
			return;
		}
		auditPool?.Invoke(want, pool);
		var seen = new HashSet<string>();
		// The legacy pool may repeat the same composition across genre/family lists.
		// Census fallback must terminate once its distinct candidates are exhausted.
		int exhaustionCount = auditRandom == null ? pool.Count : pool.Where(s => s != null).Select(s => s.songId).Distinct().Count();
		for (int i = 0; i < want && pool.Count > 0; i++) {
			SongComposition song = pool[DrawInt(0, pool.Count - 1)];
			if (song == null || !seen.Add(song.songId)) { i--; if (seen.Count >= exhaustionCount) break; continue; }
			prospect.LiveSet.Add(new RepertoireItem {
				Title = song.title, SourceTag = song.isStandard ? "standard" : "cover",
				IsOriginal = false, SongId = song.songId, Genre = song.primaryGenre,
				ContentContext = song.contentContext,
				ReadHook = Read(song.commercialHook), ReadQuality = Read(song.GetCraftScore())
			});
		}

		// You caught one or two on the night; the rest is what they say they play.
		prospect.HeardCount = Mathf.Min(prospect.LiveSet.Count, DrawInt(1, 2));
	}

	/// <summary>
	/// A second look and a talk. Cheaper than the first night: the act is already in front of you.
	/// Reveals the whole live set, tightens the read on both the act and its material, and firms up
	/// the asking advance -- the information you buy before deciding whether to make an offer.
	/// </summary>
	public bool FollowUp(Prospect prospect, out string message) {
		if (prospect?.Artist == null) { message = "No act selected."; return false; }
        if (prospect.SourceConnectionId != null) return FollowUpSourceDemo(prospect, out message);
        if (LocalScenes.Rooms && prospect.SceneRoomId != null) return FollowUpScoutingEvidence(prospect, out message);
		if (prospect.FollowedUp) { message = "You've already had a second look."; return true; }
		// Bug report: "I can follow up with a club act at 9am -- should have to wait until the
		// clubs/roadhouses open again." The first look already gates on VenueOpenNow (line ~1080);
		// the second look never did, so a room that doesn't open until 5pm could be "revisited" over
		// breakfast. Same room, same hours.
		SceneBill followUpBill = null;
		SceneRoomProfile followUpRoom = null;
		if (LocalScenes.Rooms && !string.IsNullOrEmpty(prospect.SceneRoomId)) {
            followUpRoom = SceneRoomCatalog.Get(prospect.SceneRoomId);
            if (followUpRoom?.PlaceId != LocalScenePersistenceService.SceneIdFor(CurrentCityId)) {
                message = "You need to be in this act's booked city."; return false;
            }
            var sceneBill = LocalSceneRoomService.CurrentBill(prospect.SceneRoomId, TimeManager.Instance.CurrentDate, TimeManager.Instance.CurrentHour);
            if (sceneBill == null || !LocalSceneRoomService.Hear(sceneBill, TimeManager.Instance.CurrentHour).Any(a => a.artistId == prospect.Artist.artistId)) {
                message = "This act is not on a bill you can catch now. Check the room's calendar."; return false;
            }
            if (Label.cashReserves < SceneLiveEconomics.Admission(followUpRoom, TimeManager.Instance.CurrentDate.year)) { message = "You cannot cover admission."; return false; }
            followUpBill = sceneBill;
        } else if (!VenueOpenNow(prospect.Venue, out message)) return false;
		if (!RequireMinutes(FollowUpMinutes, out message)) return false;
		if (followUpBill != null) {
            Label.cashReserves -= SceneLiveEconomics.Admission(followUpRoom, TimeManager.Instance.CurrentDate.year);
            if (prospect.SceneBillId != followUpBill.Id) {
                prospect.LiveSet.Clear(); prospect.LiveSet.AddRange(ReadSceneRoomSet(prospect.Artist, followUpBill));
                prospect.HeardCount = 0;
            }
            prospect.SceneBillId = followUpBill.Id;
            RememberRoomEncounter(prospect.Artist.artistId, followUpRoom, followUpBill, TimeManager.Instance.CurrentDate);
        }
		SpendMinutes(FollowUpMinutes);
		// Remember what the pad said before the second look, so the card can say what the second look bought.
		float qualityBefore = prospect.ReadQuality, confidenceBefore = prospect.ReadConfidence;
		string noteBefore = prospect.Note;
		int heardBefore = prospect.HeardCount;
		List<float> hooksBefore = prospect.LiveSet.Take(heardBefore).Select(item => item.ReadHook).ToList();

		prospect.FollowedUp = true;
		prospect.HeardCount = prospect.LiveSet.Count;
		// The read tightens toward the truth now that you've spent real time on them.
		float truth = prospect.Artist.CalculateBaseQuality();
		if (FatigueFogSteps > 0) truth = PlayerScoutingRead(prospect.Artist,
			Mathf.Max(0, (ChartManager.Instance?.GetCurrentChartWeek() ?? 0) / 4), FatigueFogSteps);
		prospect.ReadQuality = Mathf.Clamp(Mathf.Lerp(prospect.ReadQuality, truth, 0.6f), 0f, 1f);
		prospect.ReadConfidence = Mathf.Clamp(prospect.ReadConfidence + 0.25f, 0f, 1f);
		prospect.Note = DescribeProspect(prospect.Artist, Label, Mathf.Lerp(0.30f, 0.10f, prospect.ReadConfidence));
		// The material tightens with the act: a second hearing of a tune is closer to the tune than the first was.
		foreach (RepertoireItem item in prospect.LiveSet) {
			SongComposition song = string.IsNullOrEmpty(item.SongId) ? null : CompositionCatalogService.GetSong(item.SongId);
			if (song != null) item.ReadHook = Mathf.Clamp(Mathf.Lerp(item.ReadHook, song.commercialHook, 0.6f), 0f, 1f);
		}
		prospect.NewlyHeard.Clear();
		foreach (RepertoireItem item in prospect.LiveSet.Skip(heardBefore)) prospect.NewlyHeard.Add(item.Title);
		prospect.Learned = DescribeFollowUp(prospect, qualityBefore, confidenceBefore, noteBefore, heardBefore, hooksBefore);
		WatchNote watched = notebook.FirstOrDefault(entry => entry.Artist?.artistId == prospect.Artist.artistId);
		prospect.Rough = ReadRough(prospect, watched);
		if (watched != null) watched.Rough = prospect.Rough;
		if (watched != null) {
			watched.SceneRoomId = prospect.SceneRoomId; watched.SceneBillId = prospect.SceneBillId;
			watched.ReadQuality = prospect.ReadQuality;
			watched.ReadConfidence = prospect.ReadConfidence;
			watched.Note = prospect.Note;
			watched.LastSeen = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
			watched.HeardCount = prospect.HeardCount;
			watched.FollowedUp = true;
			watched.LiveSet.Clear();
			watched.LiveSet.AddRange(prospect.LiveSet);
		}
		Note($"Followed up with {prospect.Artist.stageName} -- heard the full set ({prospect.LiveSet.Count} songs). {prospect.Learned[0]}");
		message = $"{prospect.Artist.stageName}: {prospect.Learned[0]}";
		Changed?.Invoke();
		return true;
	}

	/// <summary>The descriptive read of an act in one phrase. The bar under it moves on every follow-up but the phrase
	/// seldom does, so the card compares phrases before and after (<see cref="DescribeFollowUp"/>).</summary>
	public static string ReadVerdict(float readQuality) =>
		readQuality >= 0.72f ? "strong prospects"
		: readQuality >= 0.50f ? "promising, with questions"
		: readQuality >= 0.30f ? "rough but worth another look" : "a long shot";

	/// <summary>How far off a read can be, as the +/- fraction the note's wording is blurred by.</summary>
	public static float ReadFog(float confidence) => Mathf.Lerp(0.30f, 0.10f, Mathf.Clamp(confidence, 0f, 1f));

	/// <summary>How clear the picture of an act is, as a word. The ± percentage is the model's number, never the
	/// player's: a scout does not know how wrong he is, he knows how muddy it looks.</summary>
	public static string FogWord(float confidence) =>
		confidence >= 0.80f ? "nearly clear"
		: confidence >= 0.55f ? "mostly clear"
		: confidence >= 0.30f ? "hazy" : "murky";

	/// <summary>The follow-up's fog line in plain language: where the picture was, where it is, never a figure.</summary>
	public static string DescribeFogClearing(float confidenceBefore, float confidenceAfter) {
		string was = FogWord(confidenceBefore), now = FogWord(confidenceAfter);
		if (confidenceAfter - confidenceBefore < 0.02f) return $"There was little left to clear; the picture of them was already {now}.";
		return was != now
			? $"The picture sharpened: what looked {was} now looks {now}."
			: $"The picture came into better focus, though it is still {now}.";
	}

	/// <summary>What the second look bought, as sentences, headline first. Says so plainly when the answer is "the verdict
	/// stands": a follow-up that confirms a read is information too, and it should not look like nothing happened.</summary>
	private static List<string> DescribeFollowUp(Prospect prospect, float qualityBefore, float confidenceBefore,
			string noteBefore, int heardBefore, IReadOnlyList<float> hooksBefore) {
		var lines = new List<string>();

		// 1. The act itself.
		string before = ReadVerdict(qualityBefore), after = ReadVerdict(prospect.ReadQuality);
		float delta = prospect.ReadQuality - qualityBefore;
		string drift = Mathf.Abs(delta) < 0.03f ? "about what you thought"
			: delta > 0f ? "a little better than you thought" : "a little worse than you thought";
		lines.Add(before != after
			? $"Your read moved from “{before}” to “{after}”."
			: $"Your read stands at “{after}” — {drift}.");
		lines.Add(DescribeFogClearing(confidenceBefore, prospect.ReadConfidence));

		// 2. The things the note put in words: what they write and how they play a room.
		(string size, string writing, string stage) was = ProspectNoteParts(noteBefore);
		(string size, string writing, string stage) now = ProspectNoteParts(prospect.Note);
		if (was.writing != now.writing) lines.Add($"Their writing: {was.writing} → {now.writing}.");
		if (was.stage != now.stage) lines.Add($"On the stand: “{was.stage}” → “{now.stage}”.");

		// 3. The set.
		int fresh = prospect.LiveSet.Count - heardBefore;
		if (fresh <= 0) {
			lines.Add("You had already caught the whole set.");
		} else {
			RepertoireItem pick = prospect.LiveSet.Skip(heardBefore).OrderByDescending(item => item.ReadHook).First();
			lines.Add($"Heard {fresh} more {(fresh == 1 ? "song" : "songs")}; the pick of them is “{pick.Title}”, {PolarPlayerPerception.DescribeHook(pick.ReadHook, prospect.ReadConfidence)}.");
		}
		for (int i = 0; i < hooksBefore.Count && i < prospect.LiveSet.Count; i++) {
			string wasWord = PolarPlayerPerception.HookWord(hooksBefore[i]), nowWord = PolarPlayerPerception.HookWord(prospect.LiveSet[i].ReadHook);
			if (wasWord != nowWord) lines.Add($"“{prospect.LiveSet[i].Title}” sounded like {wasWord}; the second hearing says {nowWord}.");
		}
		return lines;
	}

	/// <summary>
	/// A few acts out of everyone playing the market this week, weighted toward the better ones.
	/// <para>
	/// This was <c>OrderByDescending(quality * rand(0.55, 1.45)).Take(4)</c>, which is a top-of-tail
	/// draw over a pool that does not change between trips — so the player met the same four acts
	/// every week, and which four was decided by whoever happened to sit at the region's quality
	/// maximum. Measured in Great Lakes: the pool is 804 acts led by Country 92, RockAndRoll 73 and
	/// RnB 69, but the highest top quality in the region belongs to Classical at n=34, and small
	/// genres win that slot on sampling noise (Classical mean .58 and LatinPop mean .59 against
	/// Country's .51). That is the whole of the reported "every act is easy listening or classical":
	/// not a supply problem, a selection problem.
	/// </para>
	/// <para>
	/// Weighted sampling without replacement fixes both halves. Quality still dominates — the
	/// exponent makes a 0.8 act roughly four times as likely to be heard as a 0.5 one — but the
	/// draw is over the whole room, so the slate changes week to week and reads like a scene
	/// rather than a leaderboard.
	/// </para>
	/// </summary>
	private static List<SimulatedArtist> SampleTheRoom(List<SimulatedArtist> pool, int count, Func<SimulatedArtist, float> weightOf) {
		var remaining = new List<SimulatedArtist>(pool);
		var weights = remaining.Select(weightOf).ToList();
		var heard = new List<SimulatedArtist>(count);
		while (heard.Count < count && remaining.Count > 0) {
			float total = weights.Sum();
			// Every act in the room is a floor away from zero, so a degenerate pool still draws.
			float target = total > 0f ? (float)GameRandom.RandRange(0f, total) : 0f;
			int index = remaining.Count - 1;
			for (int i = 0; i < remaining.Count; i++) {
				target -= weights[i];
				if (target > 0f) continue;
				index = i;
				break;
			}
			heard.Add(remaining[index]);
			remaining.RemoveAt(index);
			weights.RemoveAt(index);
		}
		return heard;
	}

	/// <summary>Talent tells, but the room is not sorted by it.</summary>
	private static float WeightOf(SimulatedArtist artist) {
		float quality = Mathf.Clamp(artist.CalculateBaseQuality(), 0f, 1f);
		return 0.02f + quality * quality * quality;
	}

	/// <summary>The region's taste, genre -> affinity, from its <see cref="GenrePreference"/> table.</summary>
	private static Dictionary<Genre, float> BuildRegionAffinity(MarketRegion region) {
		var map = new Dictionary<Genre, float>();
		foreach (GenrePreference preference in region?.genrePreferences ?? Array.Empty<GenrePreference>())
			map[preference.genre] = preference.affinity;
		return map;
	}

	/// <summary>
	/// How much the region's taste scales an act's chance of being on the bill. A genre the region
	/// loves rides near full weight; one it has no ear for is knocked down hard but kept just possible,
	/// so a lone Tex-Mex act in Chicago is a rarity rather than an impossibility or an infestation.
	/// </summary>
	private static float AffinityMultiplier(Dictionary<Genre, float> affinity, Genre genre) {
		float a = affinity != null && affinity.TryGetValue(genre, out float value) ? value : 0f;
		return 0.10f + Mathf.Clamp(a, 0f, 1f);
	}

	/// <summary>
	/// A pop label in 1960 does not sign a string quartet, a comedian or a children's record.
	/// <para>
	/// Same odd-entity families <see cref="AlbumLegitimacyService.IsEligibleFamily"/> already
	/// excludes from the album-as-art movement, and for the same reason: they sell records and
	/// are occasionally culturally large, but they are not the business this desk is in. Without
	/// this the classical acts are simply never signed by anybody, so they accumulate in the
	/// unsigned pool and turn up on the player's slate week after week.
	/// </para>
	/// </summary>
	private static bool IsWorthAPopLabelsEvening(SimulatedArtist artist) =>
		AlbumLegitimacyService.IsEligibleFamily(
			GenreCatalog.Get(GenreCatalog.MapLegacy(artist.primaryGenre,
				TimeManager.Instance?.CurrentDate.year ?? 1960)).Family);

	private static bool IsLocal(SimulatedArtist artist, MarketRegion region) =>
		artist != null && RegionalAudience.HomeRegionId(artist) == region.regionId;

	/// <summary>The execution read the improvement delta compares: the label's perceived quality of the act now.</summary>
	private float ExecutionRead(SimulatedArtist artist) => PlayerScoutingRead(artist, 0);

	/// <summary>Scouting the rough (§4.13): the tells from what the player heard, and from the first note if there is one.</summary>
	private List<string> ReadRough(Prospect prospect, WatchNote noted) {
		if (prospect?.Artist == null) return null;
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		int days = noted?.FirstNoted is GameDate first
			? Mathf.Max(0, (new DateTime(today.year, today.month, today.day) - new DateTime(first.year, first.month, first.day)).Days) : 0;
		var heard = prospect.LiveSet.Take(Mathf.Max(prospect.HeardCount, prospect.FollowedUp ? prospect.LiveSet.Count : 0));
		ScoutingRough.Tells tells = ScoutingRough.Read(prospect.Artist, Label, heard, ChartManager.Instance?.GetCurrentChartWeek() ?? 0,
			noted?.ExecutionAtNote, ExecutionRead(prospect.Artist), days);
		return ScoutingRough.Lines(tells, ProspectNoteParts(prospect.Note).stage);
	}

	private static string DescribeProspect(SimulatedArtist artist, AILabel label, float noise) {
		float writingRead = Mathf.Clamp(artist.songwritingAbility + StableReadOffset(label, artist, "writing") * noise, 0f, 1f);
		float stageRead = Mathf.Clamp(artist.livePerformance + StableReadOffset(label, artist, "stage") * noise, 0f, 1f);
		string writing = writingRead >= 0.68f ? "strong original material"
			: writingRead >= 0.42f ? "some original material" : "mostly covers";
		string stage = stageRead >= 0.68f ? "commands the room"
			: stageRead >= 0.42f ? "holds the room" : "still finding their footing";
		return $"{artist.members.Count(member => member.isActive)}-piece, {writing}, {stage}";
	}

	/// <summary>Splits a <see cref="DescribeProspect"/> note back into its three phrases, so two reads of one act can be compared.</summary>
	private static (string size, string writing, string stage) ProspectNoteParts(string note) {
		string[] parts = (note ?? string.Empty).Split(", ");
		return (parts.ElementAtOrDefault(0) ?? "", parts.ElementAtOrDefault(1) ?? "", parts.ElementAtOrDefault(2) ?? "");
	}

	private static float StableReadOffset(AILabel label, SimulatedArtist artist, string field) {
		const ulong offset = 14695981039346656037UL;
		const ulong prime = 1099511628211UL;
		ulong hash = offset;
		foreach (char value in $"{label?.labelId}|{artist?.artistId}|{field}|ProspectReadV1") { hash ^= value; hash *= prime; }
		return ((hash >> 40) * (1f / 16777216f)) * 2f - 1f;
	}

	// ========================================================================
	// SIGNING
	// ========================================================================

	/// <summary>
	/// Opens negotiations with an act you've taken a second look at. Generates the label's opening
	/// offer once -- the manager's demands, if the act has one, land here -- and stashes it on the
	/// prospect for the contract menu to pre-fill. Costs no hours: the talking is the contract, and
	/// that is where <see cref="OfferContract"/> charges. Returns false (with a reason) if there is
	/// no point opening the menu at all.
	/// </summary>
	public bool ApproachToSign(Prospect prospect, out string message) {
        // An act heard but off the market is asked whether it would hear an offer (PlayerDesk.DirectApproach).
        // A yes said just now (they'd sign tonight) comes back as the message, and terms open in the same conversation.
        if (TryDirectApproach(prospect?.Artist, out message)) return false;
        string yes = message;
        if (LocalScenes.Persisting && !CanCommitSceneSigning(prospect, out message)) return false;
		if (prospect?.Artist == null) { message = "No act selected."; return false; }
		if (!prospect.FollowedUp && !HasScoutingEvidence(prospect.Artist.artistId)) { message = "Hear an act before making an offer."; return false; }
		if (!Label.HasRosterSpace) { message = "Roster is full."; return false; }
		if (!string.IsNullOrEmpty(prospect.Artist.labelId)) { message = "Somebody signed them first."; return false; }
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		if (prospect.CooldownUntil.HasValue && today < prospect.CooldownUntil.Value) {
			message = $"{prospect.Artist.stageName}'s side isn't ready to talk again yet -- try after {prospect.CooldownUntil.Value.ToShortString()}.";
			return false;
		}

		if (HasScoutingEvidence(prospect.Artist.artistId) && scoutingNegotiations.TryGetValue(prospect.Artist.artistId, out var prior) && prior != prospect) {
            prospect.Baseline = prior.Baseline; prospect.HasBaseline = prior.HasBaseline; prospect.Draft = prior.Draft;
            prospect.Posture = prior.Posture; prospect.CooldownUntil = prior.CooldownUntil; prospect.PushoverCountered = prior.PushoverCountered;
            prospect.BusinessDiscussionId = prior.BusinessDiscussionId;
            prospect.Talk = prior.Talk; if (prospect.Talk != null) prospect.Talk.prospect = prospect;
            if (prospect.CooldownUntil.HasValue && today < prospect.CooldownUntil.Value) {
                message = "They declined another meeting for now. Return after " + prospect.CooldownUntil.Value.ToShortString() + "."; return false;
            }
        }
        if (prospect.HasBaseline && (prospect.Talk == null || prospect.Talk.stage != ContractTalkStage.Done)) {
            DiscloseRivalOffer(prospect.Artist.artistId);
            RememberScoutingNegotiation(prospect); MarkFirstWeekTerms(prospect.Artist.artistId); message = $"Back at the table with {prospect.Artist.stageName}."; Changed?.Invoke(); return true;
        }
        int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		if (ArtistManager.Instance?.IsEligibleForPopulationSigning(prospect.Artist, week) == false && !AgreedToSign(prospect.Artist)) {
			message = "They're not taking offers right now.";
			return false;
		}

		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		ContractTermSheet t = Label.GenerateTermSheet(prospect.Artist, year);
		// The term sheet's own advance is the AI's tier-priced offer; for the player the ROOM sets the
		// band, so the ask the player already saw on the pad is the number that opens the table. Keeping
		// them the same figure is what makes the ask an anchor you can negotiate against.
		prospect.AskingAdvance = VenueAdvanceAsk(prospect.Artist, prospect.Venue, AskScaleFor(prospect.CityId));
		float royalty = VenueRoyaltyBaseline(prospect.Artist, prospect.Venue);
		int singles = PlayerDeliverablesAsk(prospect.Artist, t.TermYears, year);
		var baseline = new ContractTermSheet(prospect.AskingAdvance, royalty, t.TermYears,
			singles, t.LabelOwnsPublishing, t.ArtistCreativeControl,
			t.NegotiationDifficulty, t.Manager, ManagerIdentity.NameOf(prospect.Artist) ?? t.ManagerName,
			AILabel.BuildDemandSummary(t.Manager, prospect.AskingAdvance, royalty,
				t.LabelOwnsPublishing, t.ArtistCreativeControl));
		prospect.Baseline = RepertoireTerms(prospect.Artist, SinglesFirstTerms(prospect.Artist, baseline));
		prospect.AskingAdvance = prospect.Baseline.Advance;
		prospect.HasBaseline = true;

		// NegotiationDifficulty used to be stored and never read (see ContractTermSheet's own doc
		// comment). This is where it finally gets consumed: most acts stay Pushover -- today's
		// single-click form -- and a managed or high-drama act opens the negotiation scene instead.
		// Temperament alone used to decide this. Now an act with a real alternative, or a full week of work, sits
		// down and talks terms with a label that can't match it (PlayerDesk.ContractOutlook).
		// The act's side tells you what other paper it holds before it says anything else.
		DiscloseRivalOffer(prospect.Artist.artistId);
		ContractOutlook outlook = ReadContractOutlook(prospect.Artist, renewal: false);
		prospect.Posture = PostureFor(prospect.Artist, outlook);
		// A comfortable act that agreed to hear you out still has its reason to stay put: it talks terms (step 4, regard).
		if (prospect.Posture == NegotiationPosture.Pushover && Agreement(prospect.Artist)?.Hearing == true) prospect.Posture = NegotiationPosture.Firm;
		prospect.Talk = prospect.Posture == NegotiationPosture.Pushover ? null : OpenNegotiation(prospect, outlook);
        StartScoutingBusinessDiscussion(prospect);
		CreditPopDealReview(prospect.Artist);
        RememberScoutingNegotiation(prospect);

		// The ask itself is said across the table (PlayerDesk.TheTable), not in a toast.
		message = $"You sit down with {TableSpeaker(prospect.Artist, prospect.Baseline, out _)} to talk terms.";
		if (!string.IsNullOrEmpty(yes)) message = yes + " " + message;
		Changed?.Invoke();
		MarkFirstWeekTerms(prospect.Artist.artistId);
		return true;
	}

	/// <summary>
	/// Puts a concrete contract on the table. The player set the terms; this is where the two-hour
	/// negotiation is spent and the act is actually signed. Non-money fields (singles obligation,
	/// negotiation difficulty, the manager) are carried from the opening offer so a hand-set advance
	/// does not erase the rest of the deal.
	/// </summary>
	public bool OfferContract(Prospect prospect, float advance, float royaltyRate, int termYears, int singlesObligation,
		bool labelOwnsPublishing, bool artistCreativeControl, out string message) {
        if (FatigueSigningBlock is { } tired) { message = tired; return false; }
        if (!FiniteOffer(advance, royaltyRate, out message) || !CurrentNewOffer(prospect, out message)) return false;
        if (LocalScenes.Persisting && !CanCommitSceneSigning(prospect, out message)) return false;
		if (prospect?.Artist == null) { message = "No act selected."; return false; }
		if (Label == null) { message = "You don't have a label yet."; return false; }
		if (!prospect.HasBaseline) { message = "Approach them first."; return false; }
        if (prospect.CooldownUntil.HasValue && (TimeManager.Instance?.CurrentDate ?? GameDate.StartDate) < prospect.CooldownUntil.Value) {
            message = "They are not ready to discuss another offer yet."; return false;
        }
		// An easy act that now holds another label's offer wants to talk terms (PlayerDesk.RivalOffers).
		if (prospect.Posture == NegotiationPosture.Pushover && PendingOffer(prospect.Artist.artistId) is { } rivalPaper) {
			prospect.Posture = NegotiationPosture.Firm;
			prospect.PushoverCountered = false;
			OpenNegotiation(prospect, ReadContractOutlook(prospect.Artist, renewal: false));
			DiscloseRivalOffer(prospect.Artist.artistId);
			RememberScoutingNegotiation(prospect);
			message = $"{prospect.Artist.stageName} {ActGrammar.Verb(prospect.Artist, "has", "have")} {rivalPaper.RivalLabelName}'s offer in hand now. They want to talk terms.";
			Changed?.Invoke();
			return false;
		}
		// Firm/Hardball acts don't take an accept-or-walk offer -- they go through TableOffer's
		// negotiation loop instead. See SimTools/ContractNegotiationDirective.md Part 2.
		if (prospect.Posture != NegotiationPosture.Pushover) {
			message = "They want to talk terms, not just sign -- work it through the negotiation.";
			return false;
		}
		if (!Label.HasRosterSpace) { message = "Roster is full."; return false; }
		if (!string.IsNullOrEmpty(prospect.Artist.labelId)) { message = "Somebody signed them first."; return false; }

		advance = Mathf.Max(0f, advance);
		ContractTermSheet b = prospect.Baseline;
		var sheet = new ContractTermSheet(
			advance, Mathf.Clamp(royaltyRate, PlayerRoyaltyFloor, 0.15f), Mathf.Clamp(termYears, 1, 7),
			Mathf.Clamp(singlesObligation, 0, 30), labelOwnsPublishing, artistCreativeControl,
			b.NegotiationDifficulty, b.Manager, b.ManagerName, b.DemandSummary);
		prospect.Draft = sheet;
		// An easy act signs near its ask, but not at any price: below a generous floor it makes one mild
		// counter, and if the next offer is still under the floor it walks. No scene -- one round each.
		if (!ClearsPushoverFloor(b, sheet, out PushoverShortfall shortfall, ReadContractOutlook(prospect.Artist, renewal: false).Credit - FinePrintCost(prospect.Artist.artistId))) {
			if (!RequireMinutes(NegotiationRoundMinutes, out message)) return false;
			SpendMinutes(NegotiationRoundMinutes);
            if (!CurrentNewOffer(prospect, out message)) { Changed?.Invoke(); return false; }
			string name = prospect.Artist.stageName;
			if (prospect.PushoverCountered || shortfall.FarBelow) {
				prospect.PushoverCountered = false;
				prospect.Draft = null;
				GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
				prospect.CooldownUntil = today.AddDays(ForcedWalkCooldownDays);
                prospect.HasBaseline = false;
				Note($"{name} walked from the table. Give it time before you go back.");
				CloseFirstWeekTable(prospect.Artist.artistId);
				message = $"{name}'s side laughs and picks up their gear -- not at those numbers. Try again after {prospect.CooldownUntil.Value.ToShortString()}.";
			} else {
				prospect.PushoverCountered = true;
				prospect.Draft = PushoverCounter(prospect, sheet, shortfall);
				message = PushoverCounterLine(name, prospect.Draft.Value, shortfall);
				Note(message);
			}
            RememberScoutingBusinessStatement(prospect, prospect.PushoverCountered ? "counter" : "withdrawal",
                prospect.PushoverCountered ? ScoutingBusinessStatementKind.Counter : ScoutingBusinessStatementKind.Declined,
                message, prospect.PushoverCountered ? prospect.Draft : null);
			Changed?.Invoke();
			return false;
		}
		prospect.PushoverCountered = false;
		if (!RequireMinutes(PushoverSignMinutes, out message)) return false;
		if (!Label.CanAffordToSign(advance)) {
			float reserve = Label.SigningReserve();
			float after = Label.cashReserves - advance;
			message = $"A ${advance:N0} advance would leave ${after:N0}; signing requires more than ${reserve:N0} after the advance (two months of overhead). Lower the advance or wait for more cash.";
			return false;
		}

		SpendMinutes(PushoverSignMinutes);
		string artistId = prospect.Artist.artistId;
		if (!FinalizeSigning(prospect, sheet, out message)) return false;
		// Acceptance thresholds stay internal; signed terms are the evidence.
		prospect.Draft = null;
		Changed?.Invoke();
		return true;
	}

	// ========================================================================
	// SONGWRITING
	// ========================================================================

	/// <summary>A writing session with one act. Their own writing ability sets the ceiling.</summary>
	public bool WriteSongs(SimulatedArtist artist, out string message) {
		if (artist == null) { message = "No act selected."; return false; }
		if (!RequireHome(out message)) return false;
		if (!Require(WriteHours, out message)) return false;

		Spend(WriteHours);
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		// --writer-song-stock: the hours advance the writer's clock; a song arrives when it is finished, not per press.
		if (WriterSongStock.Enabled) return WriteBookSong(artist, today, out message);
		float creativity = artist.members.Count > 0 ? artist.members.Max(member => member.creativity) : 0.4f;

		int written = GameRandom.Randf() < 0.35f ? 2 : 1;
		var titles = new List<string>();
		for (int index = 0; index < written; index++) {
			var song = new Song {
				SongId = $"song_{++counter}",
				ArtistId = artist.artistId,
				Genre = artist.primaryGenre,
				Written = today,
				Hook = Mathf.Clamp(artist.songwritingAbility * 0.7f + (float)GameRandom.RandRange(-0.18, 0.28), 0f, 1f),
				Originality = Mathf.Clamp(creativity * 0.7f + (float)GameRandom.RandRange(0f, 0.3f), 0f, 1f),
				Danceability = (float)GameRandom.RandRange(0.3, 0.95)
			};
			song.Title = NameGenerator.Instance?.GenerateSongTitle(song.Genre, year, artist.artistId)
				?? $"Untitled {counter}";
			songs.Add(song);
			titles.Add(song.Title);
		}

		Note($"{artist.stageName} wrote {string.Join(" / ", titles)}.");
		message = $"Wrote {Plural.Of(written, "song")}.";
		Changed?.Invoke();
		return true;
	}

	// ========================================================================
	// THE SESSION
	// ========================================================================

	/// <summary>
	/// The material an act could cut: their own numbers and the covers/standards they already play
	/// (their repertoire), plus anything still unrecorded the player wrote for them, plus the two things
	/// a label brings to the act -- a commissioned professional song and a fresh cover from the catalog.
	/// A period act mostly records what it already has; commissioning and fresh covers are there for the
	/// act that needs a song.
	/// </summary>
	public IReadOnlyList<MaterialChoice> MaterialOptionsFor(SimulatedArtist artist) {
		var options = new List<MaterialChoice>();
		if (artist == null) return options;

		// A number the act has already cut is spent -- it drops out of the material list so it can't be re-recorded.
		foreach (RepertoireItem item in RepertoireFor(artist.artistId)) {
			if (item.Recorded) continue;
			// --writer-song-stock: a book original keeps its ID to the studio; one spent elsewhere is no longer theirs to cut.
			if (WriterSongStock.Enabled && item.IsOriginal && WriterSongStock.IsBookSong(item.SongId)) {
				if (WriterSongStock.Spendable(item.SongId)) options.Add(new MaterialChoice { Kind = MaterialKind.Original, Title = item.Title, SongId = item.SongId, Detail = OwnBy(item.SongId, artist) });
				continue;
			}
			options.Add(
				item.IsOriginal && item.SongId != null && CompositionCatalogService.GetSong(item.SongId)?.originKind == SongOriginKind.ProfessionalOffice
					? new MaterialChoice { Kind = MaterialKind.Commission, Title = item.Title, SongId = item.SongId, Detail = "supplied new song" }
				: item.IsOriginal
					? new MaterialChoice { Kind = MaterialKind.Original, Title = item.Title, Detail = "their own" }
					: item.IsCommission
						? new MaterialChoice { Kind = MaterialKind.Commission, Title = item.Title, SongId = item.SongId, Detail = "commissioned" }
						: new MaterialChoice { Kind = MaterialKind.LiveCover, Title = item.Title, SongId = item.SongId, ReferenceMasterId = item.ReferenceMasterId, Detail = item.SourceTag });
		}
		foreach (Song song in songs.Where(s => !s.Recorded && s.ArtistId == artist.artistId))
			if (!WriterSongStock.Enabled || !WriterSongStock.IsBookSong(song.SongId) || WriterSongStock.Spendable(song.SongId))
				options.Add(new MaterialChoice { Kind = MaterialKind.Original, Title = song.Title, WrittenSong = song, Detail = OwnBy(song.SongId, artist) });
		options.AddRange(UnlistedBookChoices(artist));

		// Neither commissioning nor covering is a blind "cut something" any more: the player commissions a
		// specific professional song (CommissionSong) or teaches a specific catalog cover (TeachCover), and
		// both arrive in the act's repertoire above, by name and with a read, before a note is cut here.
		return options;
	}

	/// <summary>
	/// The catalog covers a specific act could take on, by real title: the standards and recent hits in
	/// their genre and family, best hooks first, minus what they already play. This is the browse list
	/// the player picks from before teaching a cover -- so the song's name is on the table up front, not
	/// revealed only after the master is cut.
	/// </summary>
	public IReadOnlyList<MaterialChoice> CoverCatalogFor(SimulatedArtist artist, int max = 24) {
		var result = new List<MaterialChoice>();
		if (artist == null) return result;
		var already = new HashSet<string>(RepertoireFor(artist.artistId)
			.Where(item => !item.IsOriginal && item.SongId != null).Select(item => item.SongId));
		// Also hide covers already in rehearsal for this act, so the same song can't be queued twice.
		foreach (CoverRehearsal r in RehearsalsFor(artist.artistId)) if (r.SongId != null) already.Add(r.SongId);

		GenreFamily family = FamilyOf(artist);
		var pool = new List<SongComposition>();
		pool.AddRange(CompositionCatalogService.GetCoverableHitsForGenre(artist.primaryGenre));
		pool.AddRange(CompositionCatalogService.GetStandardsForGenre(artist.primaryGenre));
		pool.AddRange(CompositionCatalogService.GetCoverableHitsForFamily(family));
		pool.AddRange(CompositionCatalogService.GetStandardsForFamily(family));

		// Order by hook AND fit, not hook alone. A song squarely in the act's own genre outranks a
		// family-adjacent one with a marginally catchier hook, so a soul act is offered soul sides first
		// and only reaches into the wider Rhythm-and-Soul songbook when nothing closer is worth cutting.
		var available = pool.Where(s => s != null && !already.Contains(s.songId)).GroupBy(s => s.songId).Select(group => group.First());
		// Player browsing has no aggregate fit ordering. Group known genres, then stable title/ID.
		var ordered = PolarSongBehavior.UsePolarFitSelection
			? available.OrderBy(s => s.primaryGenre == artist.primaryGenre ? 0 : 1).ThenBy(s => s.primaryGenre).ThenBy(s => s.title, StringComparer.Ordinal).ThenBy(s => s.songId, StringComparer.Ordinal)
			: available.OrderByDescending(s => s.commercialHook * CoverFit(artist, family, s));
		foreach (SongComposition song in ordered.Take(max))
			result.Add(new MaterialChoice {
				Kind = MaterialKind.LiveCover, Title = song.title, SongId = song.songId,
				ReferenceMasterId = PolarSongBehavior.UsePolarFitSelection ? (PolarSongBehavior.Reference(song, TimeManager.Instance?.CurrentDate.year ?? 1960)?.masterId ?? "demo:" + song.songId) : null,
				Detail = song.EstablishedAsOf(TimeManager.Instance?.CurrentDate.year??1960) ? "standard" : "cover",
				Genre = song.primaryGenre, Hook = song.commercialHook, HasSong = true
			});
		return result;
	}

	/// <summary>How well a catalog song fits the act cutting it: a full weight for a song in the act's own
	/// genre, less for one merely in the same family, least for anything further out. This is what turns
	/// "highest hook wins" into "highest hook that actually suits them".</summary>
	private static float CoverFit(SimulatedArtist artist, GenreFamily family, SongComposition song) {
		if (song.primaryGenre == artist.primaryGenre) return 1f;
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		GenreFamily songFamily = GenreCatalog.Get(GenreCatalog.MapLegacy(song.primaryGenre, year)).Family;
		return songFamily == family ? 0.72f : 0.45f;
	}

	/// <summary>How many days this act would take to work a new cover into their set: fewer the more capable
	/// they are (musicianship / group cohesion / studio craft), between <see cref="MinCoverLearnDays"/> and
	/// <see cref="MaxCoverLearnDays"/>.</summary>
	public int EstimateCoverLearnDays(SimulatedArtist artist) => MaterialPreparationService.CoverLearnDays(artist);

	/// <summary>Whether this act already has a cover in rehearsal (only one at a time). Commissions are a
	/// separate track, so a commission in flight does not close the cover catalog and vice versa.</summary>
	public bool IsRehearsing(string artistId) => rehearsals.Any(r => r.ArtistId == artistId && !r.IsCommission);

	/// <summary>Whether this act already has a commission out with a writer (only one at a time).</summary>
	public bool IsCommissioning(string artistId) => rehearsals.Any(r => r.ArtistId == artistId && r.IsCommission) ||
		ProfessionalWritingMarket.State?.Orders.Any(o => o.ArtistId == artistId && o.Status == WritingOrderStatus.Pending) == true;

	/// <summary>Covers and commissions this act is currently working up / awaiting (not yet in the set).</summary>
	public IEnumerable<CoverRehearsal> RehearsalsFor(string artistId) =>
		rehearsals.Where(r => r.ArtistId == artistId);

	/// <summary>
	/// Puts a brief to a professional writer for this act. A short setup at the desk plus a writer's fee kicks
	/// it off; the song is written to order and delivered into the act's set after a week -- see
	/// <see cref="ProcessCoverRehearsals"/> -- with its real title and a read on it, so the player sees exactly
	/// what they are cutting before the studio. One commission out at a time per act.
	/// </summary>
	public bool CommissionSong(SimulatedArtist artist, out string message) {
		if (ProfessionalWritingMarket.Enabled) return CommissionProfessionalSong(artist, null, out message);
		message = "";
		if (artist == null || artist.labelId != Label?.labelId) { message = "That act isn't on your roster."; return false; }
		if (!RequireHome(out message)) return false;
		if (IsCommissioning(artist.artistId)) { message = $"A writer is already working on something for {artist.stageName}."; return false; }

		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		SongComposition song = PickCommissionSong(artist, year);
		if (song == null) { message = $"No writer would take a {GenreNameFormatter.Format(artist.primaryGenre)} commission right now."; return false; }
		float fee = CommissionConvictionQuote;
		if (Label.cashReserves < fee) { message = $"You're ${fee - Label.cashReserves:N0} short of the ${fee:N0} writer's fee."; return false; }
		if (!RequireMinutes(CommissionMinutes, out message)) return false;

		SpendMinutes(CommissionMinutes);
		Label.cashReserves -= fee;
		Label.monthlyExpenses += fee;
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		rehearsals.Add(new CoverRehearsal {
			ArtistId = artist.artistId, SongId = song.songId, Title = song.title,
			SourceTag = "commissioned", Genre = song.primaryGenre,
			ReadHook = song.commercialHook, ReadQuality = song.GetCraftScore(),
			Started = today, ReadyDate = today.AddDays(CommissionDeliveryDays), IsCommission = true
		});
		CreditConvictionCommission(song, $"commissioning “{song.title}”");
		Note($"Commissioned \"{song.title}\" for {artist.stageName} (${fee:N0}, ~{CommissionDeliveryDays} days).");
		message = $"A writer will have \"{song.title}\" for {artist.stageName} in about {CommissionDeliveryDays} days.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>The professional song a commission would deliver for a genre: a weighted pick over the better
	/// craft in the pool. Player-turn-local (GD.Rand), never called from the AI weekly tick, so it does not
	/// touch the economy's deterministic RNG schedule -- same discipline as the rest of the desk.</summary>
	private static SongComposition PickCommissionSong(SimulatedArtist artist, int year) {
		Genre genre = artist.primaryGenre;
		var pool = CompositionCatalogService.GetProfessionalForGenre(genre);
		if (pool == null || pool.Count == 0) return null;
		if (PolarSongBehavior.UsePolarFitSelection) return PolarSongBehavior.SuitableSongs(pool, artist, year).FirstOrDefault();
		var top = pool.OrderByDescending(s => s.GetCraftScore() + s.GetFamiliarityForYear(year) * 0.2f)
			.Take(Mathf.Min(8, pool.Count)).ToList();
		return top[(int)(GameRandom.Randf() * top.Count) % top.Count];
	}

	/// <summary>
	/// Starts an act working a specific catalog cover into their set. A short setup at the desk kicks it off;
	/// the act then rehearses it on their own for several days (faster the more capable they are) and it lands
	/// in their repertoire on its own -- see <see cref="ProcessCoverRehearsals"/> -- even while you're on the road.
	/// One cover in rehearsal per act at a time.
	/// </summary>
	public bool TeachCover(SimulatedArtist artist, string songId, out string message) {
		if (artist == null || artist.labelId != Label?.labelId) { message = "That act isn't on your roster."; return false; }
		if (!RequireHome(out message)) return false;
		SongComposition song = CompositionCatalogService.GetSong(songId);
		if (song == null) { message = "No such song in the catalog."; return false; }
		if (OutsideSongBlock(song) is { } shut) { message = shut; return false; }
		if (!repertoire.TryGetValue(artist.artistId, out List<RepertoireItem> set)) {
			set = new List<RepertoireItem>();
			repertoire[artist.artistId] = set;
		}
		if (set.Any(item => item.SongId == songId)) { message = $"{artist.stageName} already plays \"{song.title}\"."; return false; }
		if (rehearsals.Any(r => r.ArtistId == artist.artistId && r.SongId == songId)) {
			message = $"{artist.stageName} is already working \"{song.title}\" up."; return false;
		}
		if (IsRehearsing(artist.artistId)) {
			message = $"{artist.stageName} is already rehearsing a cover -- let them finish it first."; return false;
		}
		if (!Require(TeachHours, out message)) return false;

		Spend(TeachHours);
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		int days = EstimateCoverLearnDays(artist);
		rehearsals.Add(new CoverRehearsal {
			ArtistId = artist.artistId, SongId = song.songId, Title = song.title,
			SourceTag = song.EstablishedAsOf(today.year) ? "standard" : "cover", Genre = song.primaryGenre,
			ReferenceMasterId = PolarSongBehavior.UsePolarFitSelection ? (PolarSongBehavior.Reference(song, today.year)?.masterId ?? "demo:" + song.songId) : null,
			ReadHook = song.commercialHook, ReadQuality = song.GetCraftScore(),
			Started = today, ReadyDate = today.AddDays(days)
		});
		Note($"{artist.stageName} started working \"{song.title}\" up (~{days} days).");
		message = $"{artist.stageName} will have \"{song.title}\" in about {days} day{(days == 1 ? "" : "s")}.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>Lands any cover whose rehearsal has come due into the act's set. Runs daily, so a cover finishes
	/// on its own even while the player is away.</summary>
	private void ProcessCoverRehearsals(GameDate date) {
		ProcessProfessionalWritingDeliveries(date);
		foreach (CoverRehearsal r in rehearsals.Where(entry => entry.ReadyDate <= date).ToList()) {
			rehearsals.Remove(r);
			// If the act already picked it up somehow, don't double-add.
			if (!repertoire.TryGetValue(r.ArtistId, out List<RepertoireItem> set)) {
				set = new List<RepertoireItem>();
				repertoire[r.ArtistId] = set;
			}
			if (set.Any(item => item.SongId == r.SongId)) continue;
			set.Add(new RepertoireItem {
				Title = r.Title, SourceTag = r.SourceTag, IsOriginal = false, SongId = r.SongId,
				ContentContext = CompositionCatalogService.GetSong(r.SongId)?.contentContext ?? SongContentContext.Unknown,
				ReferenceMasterId = r.ReferenceMasterId,
				IsCommission = r.IsCommission,
				Genre = r.Genre, ReadHook = r.ReadHook, ReadQuality = r.ReadQuality
			});
			SimulatedArtist artist = ArtistManager.Instance?.GetArtist(r.ArtistId);
			Note(r.IsCommission
				? $"The writer delivered \"{r.Title}\" for {artist?.stageName ?? "the act"} — ready to record."
				: $"{artist?.stageName ?? "The act"} has \"{r.Title}\" in the set now.");
			// A cover or a commission the player has been waiting on is worth stopping a skip for.
			FlagSkipStop(r.IsCommission
				? $"\"{r.Title}\" is in from the writer"
				: $"{artist?.stageName ?? "The act"} has \"{r.Title}\" ready", EventType.Reminder);
		}
	}

	// Session length in hours: a short date to a full day. More hours over fewer songs = more takes.
	public const int MinSessionHours = 3;
	public const int MaxSessionHours = 8;

	/// <summary>The per-hour ranges the period rooms charged. The realized rate lands within by how
	/// good the local studios are -- a strong studio town's rooms cost (and cut) at the top of the band.</summary>
	public static (float Low, float High) StudioRateRange(StudioTier tier) => tier switch {
		StudioTier.Budget => (10f, 20f),
		StudioTier.Mid => (20f, 40f),
		StudioTier.Top => (50f, 65f),
		_ => (20f, 40f)
	};

	public static string StudioTierName(StudioTier tier) => tier switch {
		StudioTier.Budget => "Budget room", StudioTier.Top => "Top room", _ => "Mid room"
	};

	/// <summary>0 (weak local studios) .. 1 (a signature-sound town), from the region's music industry.</summary>
	private float StudioQualityT() => StudioQualityIn(Label?.homeCityId, Label?.homeRegion);

	/// <summary>A town's studio quality (<see cref="CityProfile.Studio"/>; the region's rooms for an unauthored town).
	/// Static so the founding screen can quote a town before it is chosen.</summary>
	public static float StudioQualityIn(string cityId, string regionId) {
		MarketRegion region = ChartManager.Instance?.GetRegionById(regionId);
		float mod = region != null ? ChartSimulator.GetStudioQualityModifier(region) : 0.7f;
		return CityProfiles.StudioQuality(cityId, Mathf.Clamp((mod - 0.5f) / 0.65f, 0f, 1f));
	}

	public static float StudioHourlyRateIn(string cityId, string regionId, StudioTier tier) {
		(float low, float high) = StudioRateRange(tier);
		return Mathf.Round(Mathf.Lerp(low, high, StudioQualityIn(cityId, regionId)));
	}

	public float StudioHourlyRate(StudioTier tier) {
		float baseRate = StudioHourlyRateIn(Label?.homeCityId, Label?.homeRegion, tier);
		if (!MarketSeasonality.Enabled || TimeManager.Instance is not { } time) return baseRate;
		return Mathf.Round(baseRate * MarketSeasonality.GetRecordingCostMultiplier(time.CurrentDate.year, time.CurrentDate.month, liveTick: true));
	}

	public float SessionCost(StudioTier tier, int hours) =>
		StudioHourlyRate(tier) * Mathf.Clamp(hours, MinSessionHours, MaxSessionHours);

	/// <summary>
	/// Books studio time and cuts takes -- nothing is a master yet. You pick the songs (an A and a B
	/// side, or a whole session of sides), the room, and the hours; the session lays down several takes
	/// of each song, more when you give it more time over fewer songs. The money is spent now; you then
	/// keep the best take of each and print them with <see cref="PrintSession"/>.
	/// </summary>
	public string PreviewMasterId(int offset = 0) => $"player_{counter + offset + 1}";
	public PolarSessionContext PreviewSessionContext(StudioTier tier, SimulatedArtist artist) => new() {
		producerCraft = PlayerProducerCraft,
		studioCraft = Mathf.Clamp((tier == StudioTier.Budget ? .30f : tier == StudioTier.Top ? .62f : .46f) +
			.22f * artist.studioPerformance + .12f * StudioQualityT(), 0, 1)
	};

	/// <summary>Creative control has teeth: an act that holds it turns down more of what you put in front of it
	/// (a higher bar to clear), and its no cannot be overridden in the studio. Player booking only -- the AI's
	/// own material gate calls <see cref="PolarSongBehavior.Refuses"/> at scale 1.</summary>
	public const float CreativeControlRefusalScale = 1.30f;

	/// <summary>Direct act feedback. Only the refusal decision crosses the truth boundary; its wording
	/// is the act's communicated response, rather than a hidden deficit or numerical fit display.</summary>
	public IReadOnlyList<string> MaterialRefusals(SimulatedArtist artist, IReadOnlyList<MaterialChoice> choices, StudioTier? tier = null) {
		var responses = new List<string>();
		if (!PolarSongBehavior.UsePolarFitSelection || artist == null) return responses;
		bool empty = RepertoireFor(artist.artistId).Count == 0 && !SongsFor(artist.artistId).Any();
		for (int i = 0; i < choices.Count; i++) {
			var choice = choices[i];
			if (choice == null || CompositionCatalogService.GetSong(choice.SongId) == null) continue;
			var proposal = PolarPlayerPerception.Proposal(choice, artist, PreviewMasterId(i), tier.HasValue ? PreviewSessionContext(tier.Value, artist) : null);
			if (PolarSongBehavior.Refuses(proposal.fit, artist, empty, artist.artistCreativeControl ? CreativeControlRefusalScale : 1f))
				responses.Add($"{artist.stageName} on “{choice.Title}”: “This doesn't feel like us. We'd rather work on our own material.”");
		}
		return responses;
	}

	public bool StartSession(SimulatedArtist artist, IReadOnlyList<MaterialChoice> choices, StudioTier tier, int hours, out string message, bool overrideRefusal = false,
		StudioBrief brief = StudioBrief.CaptureLiveAct, string roomId = null, string engineerId = null, bool backingSingers = false, StudioBookingOptions options = null) {
		if (pendingSession != null) { message = "There's already a session on the console -- print or scrap it first."; return false; }
		// Up in another town with this act on a studio trip, the rooms there are the studio.
		bool onRoad_ = RoadStudioTown(artist?.artistId) != null;
		if (StudioTripHere(artist?.artistId) == null && !onRoad_ && !RequireHome(out message)) return false;
		if (artist == null || artist.labelId != Label?.labelId) { message = "That act isn't on your roster."; return false; }
		if (ProducerDateConflict(artist.artistId, roomId) is { } held) { message = held; return false; }
		if (!onRoad_ && RoadBlock(artist.artistId, SceneDay) is { } onRoad) { message = onRoad; return false; }
		List<MaterialChoice> cutting = (choices ?? Array.Empty<MaterialChoice>()).Where(c => c != null).ToList();
		if (cutting.Count == 0) { message = "Pick at least one song to cut."; return false; }
		var refusals = MaterialRefusals(artist, cutting, tier);
		if (refusals.Count > 0 && artist.artistCreativeControl) {
			message = string.Join("\n", refusals) + $"\n{artist.stageName} holds creative control -- it's their call, and you can't insist.";
			return false;
		}
		if (!overrideRefusal && refusals.Count > 0) { message = string.Join("\n", refusals); return false; }
		hours = Mathf.Clamp(hours, MinSessionHours, MaxSessionHours);
		if (StudioExperience.Enabled) {
			bool booked = StartStudioDate(artist, cutting, roomId ?? StudioRoomCatalog.LocalId(onRoad_ ? CurrentCityId : Label.homeCityId, tier), engineerId, hours, brief, out message, backingSingers, options);
			if (booked && onRoad_) TireForRoadSession(artist);
			return booked;
		}
        var studioClock = TimeManager.Instance;
        int studioNow = studioClock.CurrentHour * 60 + studioClock.CurrentMinute;
        if (LocalSceneRoomService.HasStudioAppointment(Label.labelId, LocalSceneRoomService.Day(studioClock.CurrentDate), studioNow, studioNow + hours * 60)) {
            message = "The studio is reserved for an unsigned demo during this session. Cancel or attend that appointment first."; return false;
        }
		if (!Require(hours, out message)) return false;

		float cost = SessionCost(tier, hours);
		// A scrappy label spends what it has -- cash on hand is the only gate. Next month's overhead
		// is next month's problem.
		if (Label.cashReserves < cost) {
			message = $"You're ${cost - Label.cashReserves:N0} short of a ${cost:N0} session.";
			return false;
		}

		Spend(hours);
		Label.cashReserves -= cost;
		Label.monthlyExpenses += cost;
		artist.unrecoupedAdvance += cost;
        KeepSessionPromises(artist);

		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		float t = StudioQualityT();
		// Takes are what the hours buy: time spread across songs. Fewer songs, more takes each.
		int takes = Mathf.Clamp(Mathf.RoundToInt((float)hours / cutting.Count), 1, 4);

		var session = new PendingSession { ArtistId = artist.artistId, Tier = tier, Hours = hours, Cost = cost, Date = today,
			ManualSelection = true, SessionId = $"{Label.labelId}:{artist.artistId}:{today}:{studioNow}:{counter}" };
		// The Band Room in the studio: a hired session player lifts the execution (and humiliates the member he
		// replaced); a room that can't stand each other plays erratically -- the same number of draws, a wider
		// spread around the same mean (directive §2.9).
		float sessionLift = ConsumeSessionPlayer(artist);
		float tension = artist.RoomTension();
		foreach (MaterialChoice choice in cutting) {
			var cut = new SessionCut { Choice = choice };
			for (int i = 1; i <= takes; i++) cut.Takes.Add(RollTake(i, artist, choice, tier, t, sessionLift, tension));
			StudioTakeEvidence.Observe(session, cut, session.Cuts.Count, PlayerProducerCraft, artist.studioPerformance);
			session.Cuts.Add(cut);
		}
		pendingSession = session;
		MarkAtTownStop(TownStudio);
		if (tier == StudioTier.Budget) CreditLeanConvictionWork(3, "booking a budget studio");

		Note($"Booked {StudioTierName(tier)} for {hours}h with {artist.stageName}: {Plural.Of(cutting.Count, "song")}, {Plural.Of(takes, "take")} each, ${cost:N0}.");
		message = $"{Plural.Of(takes, "take")} of {Plural.Of(cutting.Count, "song")} in the can -- keep the ones you want.";
		Changed?.Invoke();
		return true;
	}

	private static SessionTake RollTake(int number, SimulatedArtist artist, MaterialChoice choice, StudioTier tier, float studioT,
		float sessionLift = 0f, float tension = 0f, (float Hook, float Production)? keyed = null) {
		// The room sets a production ceiling; the act's ear sets the hook; each take rolls around them.
		float tierProd = tier switch { StudioTier.Budget => 0.30f, StudioTier.Top => 0.62f, _ => 0.46f };
		float basePerformance = choice.WrittenSong != null ? choice.WrittenSong.Hook
			: Mathf.Clamp(artist.studioPerformance * 0.5f + artist.livePerformance * 0.2f + 0.15f, 0f, 1f);
		// Tension widens each draw about its own centre, so the mean take is unchanged and the count of draws
		// is the same: the room is erratic, not worse on average.
		// A delegated date brings its own keyed draws; the owner's date uses the world stream.
		float hookNoise = keyed?.Hook ?? (float)GameRandom.RandRange(-0.10, 0.14);
		float prodNoise = keyed?.Production ?? (float)GameRandom.RandRange(-0.08, 0.10);
		if (tension > 0f) {
			hookNoise = 0.02f + (hookNoise - 0.02f) * (1f + tension);
			prodNoise = 0.01f + (prodNoise - 0.01f) * (1f + tension);
		}
		return new SessionTake {
			Number = number,
			Hook = Mathf.Clamp(basePerformance * 0.75f + studioT * 0.10f + hookNoise + sessionLift * 0.3f, 0f, 1f),
			Production = Mathf.Clamp(tierProd + artist.studioPerformance * 0.22f + studioT * 0.12f + prodNoise + sessionLift, 0f, 1f)
		};
	}


	/// <summary>Chooses which take of a song to keep before printing.</summary>
	public void KeepTake(int cutIndex, int takeIndex) {
		if (pendingSession == null) return;
		if (cutIndex < 0 || cutIndex >= pendingSession.Cuts.Count) return;
		SessionCut cut = pendingSession.Cuts[cutIndex];
		if (takeIndex < 0 || takeIndex >= cut.Takes.Count || cut.Takes[takeIndex].Incomplete || cut.Takes[takeIndex].Work?.Erased == true) return;
		if (cut.KeptTake != takeIndex) cut.Finish = StudioFinish.House;
		cut.KeptTake = takeIndex;
		Changed?.Invoke();
	}

	/// <summary>Explicit delegation using the same attributed evidence the player can read.</summary>
	public void DelegateTakeSelection() {
		if (pendingSession == null) return;
		foreach (var cut in pendingSession.Cuts) {
			if (cut.KeptTake >= 0 || cut.Takes.Count == 0) continue;
			cut.KeptTake = StudioTakeEvidence.Choose(cut.Takes);   // -1 when every pass fell apart
		}
		Changed?.Invoke();
	}

	/// <summary>
	/// Prints the kept take of each song in the session to a finished master. Material is resolved and
	/// stamped here (the same path the AI uses), so each master carries a real song identity. The tape
	/// was paid for at booking; this just commits the takes. Clears the console.
	/// </summary>
	public bool PrintSession(out string message) {
		if (pendingSession == null) { message = "No session to print."; return false; }
		if (pendingSession.Cuts.Count == 0 || pendingSession.Cuts.Any(c => c.KeptTake < 0 || c.KeptTake >= c.Takes.Count || c.Takes[c.KeptTake].Incomplete)) {
			message = "Keep a take for every song, or ask the producer to choose, before printing."; return false;
		}
		if (pendingSession.Cuts.Any(c => c.Finish != StudioFinish.House && SelectedStudioFinish(c) == null)) {
			message = "That finish has no retained version of the kept source. Choose the included house finish or process the kept take."; return false;
		}
		SimulatedArtist artist = ArtistManager.Instance?.GetArtist(pendingSession.ArtistId);
		if (artist == null) { pendingSession = null; message = "The act is gone; session scrapped."; Changed?.Invoke(); return false; }
		var contract = DrawUpSessionContract(pendingSession);
		if (pendingSession.FlowVersion > 0 && !SpendStudioWork(pendingSession, FinishMinutes(pendingSession), "Final playback and mastering", out message)) return false;

		int year = pendingSession.Date.year;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		float perMasterCost = pendingSession.Cost / Mathf.Max(1, pendingSession.Cuts.Count);
		int printed = 0, mastersBefore = masters.Count;
		foreach (SessionCut cut in pendingSession.Cuts) {
			SessionTake take = cut.Takes[Mathf.Clamp(cut.KeptTake, 0, cut.Takes.Count - 1)];
			if (PrintMaster(artist, cut.Choice, take, perMasterCost, pendingSession.Date, year, week, SelectedStudioFinish(cut), StudioStructureOf(cut, take))) printed++;
		}
		Note($"Printed {Plural.Of(printed, "master")} from the date {(string.IsNullOrEmpty(pendingSession.Room?.Name) ? "" : $"at {pendingSession.Room.Name} ")}with {artist.stageName}.");
		var cutIds = masters.Skip(mastersBefore).Select(m => m.Record?.recordId).Where(id => id != null).ToList();
		RememberStudioVisit(pendingSession, true, cutIds);
		StudioDateRemarks(pendingSession);
		PutContractOnPiano(contract, cutIds);
		pendingSession = null;
		message = $"{Plural.Of(printed, "master")} on the shelf." + AwayFromHomeNote();
		Changed?.Invoke();
		return true;
	}

	/// <summary>Scraps the session on the console without printing. The money is already spent.</summary>
	public void ScrapSession() {
		if (pendingSession == null) return;
		Note("Walked out of the session with nothing." + AwayFromHomeNote());
		RememberStudioVisit(pendingSession, false);
		StudioDateRemarks(pendingSession);
		PutContractOnPiano(DrawUpSessionContract(pendingSession), null);
		pendingSession = null;
		Changed?.Invoke();
	}

	/// <summary>Builds one finished master from a kept take and its material.</summary>
	private bool PrintMaster(SimulatedArtist artist, MaterialChoice choice, SessionTake take, float cost, GameDate date, int year, int week, StudioFinishWork finish = null, StudioSongStructure structure = null) {
		var record = new Record {
			recordId = $"player_{++counter}",
			labelId = Label.labelId,
			title = choice.Title,
			artistId = artist.artistId,
			artistName = artist.stageName,
			format = ReleaseFormat.Single,
			isPlayerOwned = true,
			primaryGenre = artist.primaryGenre,
			secondaryGenre = artist.secondaryGenre,
			controversy = (float)GameRandom.RandRange(0f, 0.2f),
			hookStrength = take.Hook,
			productionQuality = take.Production,
			originality = choice.WrittenSong != null ? choice.WrittenSong.Originality
				: Mathf.Clamp((artist.members.Count > 0 ? artist.members[0].creativity : 0.4f) * 0.6f + 0.2f, 0f, 1f),
			danceability = choice.WrittenSong != null ? choice.WrittenSong.Danceability : (float)GameRandom.RandRange(0.3, 0.95)
		};

		// Stamp the song identity and blend the take toward the material (same path as the AI). A Band Room
		// writing-session song carries its own team onto the credit (CowritingService reads it via the override).
		pendingTeamForCut = choice.WrittenSong?.TeamPersonIds;
		SelectedSongMaterial material;
		try { material = ResolveMaterial(choice, artist, record, year, week); }
		finally { pendingTeamForCut = null; }
		if (WriterSongStock.Enabled && material == null && WriterSongStock.IsBookSong(choice.WrittenSong?.SongId ?? choice.SongId)) {
			Note($"Could not print \"{choice.Title}\": that song has already been recorded."); return false;
		}
		if (ProfessionalWritingMarket.Enabled && material == null && choice.Kind is MaterialKind.Commission or MaterialKind.LiveCover) {
			Note($"Could not print \"{choice.Title}\": recording access is no longer available."); return false;
		}
		if (material?.Song != null) {
			if (choice.Kind == MaterialKind.Original) SettlePromisedCredit(artist, material.Song);
			PolarSongBehavior.Prepare(material, artist, record, record.primaryGenre, year, Label,
				new PolarSessionContext { producerCraft = PlayerProducerCraft, studioCraft = take.Production });
			record.title = material.Song.title;
			SongMaterialApplicationService.Apply(record, material, Label, artist);
		}
		// The arrangement belongs to this recorded performance, after the shared material blend.
		// It changes the pulse, never the composition or its writing credits.
		ApplyArrangementToRecord(record, take);
		ApplyStudioFinish(record, finish);
		// The recorded length is a fact of this performance, stored on its master rather than the composition.
		record.durationSeconds = structure?.DurationSeconds ?? 0;
		if (take.Work is { Layout: StudioLayout.Together, Derivation: StudioDerivation.None } ||
			(take.Work == null && pendingSession?.Work?.Layout == StudioLayout.Together))
			record.monoTakeEnsemble = take.Ensemble;
		if (structure != null && PolarSongMetadataService.Get(record.masterId)?.taxonomy is { } recorded) recorded.durationSeconds = structure.DurationSeconds;
		// --writer-song-stock: the printed master spends its book song now. Off: no-op.
		WriterSongStock.CommitRecord(record);
		if (choice.WrittenSong != null) { choice.WrittenSong.Recorded = true; choice.WrittenSong.RecordedId = record.recordId; }
		MarkRepertoireRecorded(artist.artistId, choice, record.recordId);
		if (ActHistory.Enabled && pendingSession != null)
			record.sessionFacts = RecordedSession.FromTake(pendingSession, take);

		masters.Add(new Master {
			Record = record, ArtistId = artist.artistId, SongTitle = record.title,
			ProductionCost = cost, Cut = date,
			StudioHistory = pendingSession?.FlowVersion > 0 ? StudioMasterHistory.From(pendingSession, take, finish, structure) : null
		});
		return true;
	}

	/// <summary>Marks the act's repertoire number this master came from as recorded, so it drops out of the
	/// studio's material list and shows in the set as cut (linked to its record). A live cover matches by songId;
	/// a live-set original by title. A commissioned/fresh song has no repertoire entry and is a no-op.</summary>
	private void MarkRepertoireRecorded(string artistId, MaterialChoice choice, string recordId) {
		if (!repertoire.TryGetValue(artistId, out List<RepertoireItem> set)) return;
		RepertoireItem match = choice.Kind is MaterialKind.LiveCover or MaterialKind.Commission && choice.SongId != null
			? set.FirstOrDefault(item => !item.Recorded && (!item.IsOriginal || choice.Kind == MaterialKind.Commission) && item.SongId == choice.SongId)
			: choice.WrittenSong == null && choice.Kind == MaterialKind.Original && WriterSongStock.Enabled && choice.SongId != null
				? set.FirstOrDefault(item => !item.Recorded && item.IsOriginal && item.SongId == choice.SongId)
			: choice.WrittenSong == null && choice.Kind == MaterialKind.Original
				? set.FirstOrDefault(item => !item.Recorded && item.IsOriginal && item.Title == choice.Title)
				: null;
		if (match == null) return;
		match.Recorded = true;
		match.RecordedId = recordId;
	}

	/// <summary>Turns a player's material choice into a concrete <see cref="SelectedSongMaterial"/>.</summary>
	private SelectedSongMaterial ResolveMaterial(MaterialChoice choice, SimulatedArtist artist, Record record, int year, int week) {
		switch (choice.Kind) {
			case MaterialKind.LiveCover:
				SongComposition song = CompositionCatalogService.GetSong(choice.SongId);
				return song != null
					? SongMaterialSelectionService.BuildCoverForSong(artist, record, song, record.primaryGenre, year, choice.ReferenceMasterId)
					: null;
			case MaterialKind.Commission:
				// A delivered commission is a specific song the player has already seen. Record that exact
				// composition as professional material, rather than re-sampling a fresh one at the studio.
				SongComposition commissioned = choice.SongId != null ? CompositionCatalogService.GetSong(choice.SongId) : null;
				return commissioned != null
					? SongMaterialSelectionService.BuildProfessionalForSong(Label.tier, artist, record, commissioned, record.primaryGenre, year)
					: SongMaterialSelectionService.ChooseMaterial(Label, artist, record, record.primaryGenre, year, week,
						SongMaterialSource.ExternalProfessional);
			case MaterialKind.FreshStandard:
				return SongMaterialSelectionService.ChooseMaterial(Label, artist, record, record.primaryGenre, year, week,
					SongMaterialSource.CoverStandard);
			case MaterialKind.FreshHit:
				return SongMaterialSelectionService.ChooseMaterial(Label, artist, record, record.primaryGenre, year, week,
					SongMaterialSource.CoverRecentHit);
			case MaterialKind.Original when WriterSongStock.Enabled && WriterSongStock.IsBookSong(choice.WrittenSong?.SongId ?? choice.SongId):
				return ResolveBookOriginal(choice.WrittenSong?.SongId ?? choice.SongId, artist, record, year);
			default: // Original -- one of the act's own numbers (live-set original or a written song).
				return SongMaterialSelectionService.ChooseMaterial(Label, artist, record, record.primaryGenre, year, week,
					SongMaterialSource.ArtistWritten);
		}
	}

	// ========================================================================
	// DISTRIBUTION
	// ========================================================================

	/// <summary>
	/// Orders a pressing run of one single from a plant. The player pays the plant up front -- vinyl by
	/// the unit over a 500 minimum, a lacquer setup, and a little for sleeves and freight -- and takes
	/// delivery of the boxes. Nothing of that single sells until there is stock here to move. Because the
	/// vinyl is paid for now, no manufacturing cost is taken again when the records sell.
	/// </summary>
	/// <summary>
	/// Orders a pressing run of one single from a plant, from the office. The player pays up front, but
	/// the boxes DON'T teleport in: a 1960 plant takes weeks -- mail the master tape out, cut and plate
	/// lacquers, wait in the plant's queue (longer in the holiday build-up), and ship the boxes back. The
	/// run lands in the office inventory on its arrival day (see <see cref="DeliverArrivedPressings"/>).
	/// </summary>
	/// <summary>The stampers for a title exist once it's been pressed at all -- a repress doesn't need a
	/// fresh lacquer cut, and can run far under the first-run minimum.</summary>
	public bool HasBeenPressed(string recordId) =>
		recordId != null && inventory.TryGetValue(recordId, out PressStock stock) && stock.TotalPressed > 0;

	/// <summary>The floor the plant will run for this title right now: the full first-run minimum until
	/// it's been pressed once, the much smaller repress floor after.</summary>
	public int MinimumPressRun(string recordId) => HasBeenPressed(recordId) ? PressReorderMinimum : PressMinimumOrder;

	/// <summary>Promo mechanic directive §3.1: the plant will strike part of the run as promo stock --
	/// free goods, drawn only by servicing verbs, that can never be sold. Capped at
	/// <see cref="PressPromoCapFraction"/> of the run on a FIRST pressing; a repress carries no cap, since
	/// pressing an all-promo repress to service a second market is meant to be an obvious, cheap move.</summary>
	public int MaxPromoCount(string recordId, int quantity) =>
		HasBeenPressed(recordId) ? quantity : Mathf.FloorToInt(quantity * PressPromoCapFraction);

	/// <summary>What the plant ticket should open on. Directive §3.1 names 120 of 500 for a first run --
	/// the promo pool is the foundation every other verb on this branch draws from, so a first pressing
	/// that defaults to zero silently locks the player out of station stops, the mailing, the review desk
	/// and window cards. A REPRESS opens at zero instead: by then the player knows what promo stock is
	/// for, and striking a repress all-promo is a deliberate second-market move, not a default.</summary>
	public int SuggestedPromoCount(string recordId, int quantity) =>
		HasBeenPressed(recordId) ? 0
			: Mathf.Min(MaxPromoCount(recordId, quantity), Mathf.RoundToInt(quantity * PressPromoSuggestedFraction));

	public bool OrderPressing(string recordId, int quantity, int promoCount, out string message, bool confirmAdditionalRun = false,
		bool convictionCounter = false, bool singlesCounter = false, PressMedium medium = PressMedium.Vinyl) {
		if (Label == null) { message = "You don't have a label yet."; return false; }
		if (!RequireHome(out message)) return false;
		if (string.IsNullOrEmpty(recordId)) { message = "No single selected."; return false; }
		if (IsMasterOut(recordId)) { message = $"\"{TitleForRecord(recordId)}\" isn't yours to press right now -- {OutReason(recordId)}."; return false; }
		if (PlantVaultFrozen(recordId)) { message = $"The pressing plant is holding the metal fathers, mothers, and stampers for \"{TitleForRecord(recordId)}\" in its vault over an unpaid bill."; return false; }
		PressOrder alreadyInPlant = PressingOrderFor(recordId);
		if (alreadyInPlant != null && !confirmAdditionalRun) {
			message = $"A run of \"{TitleForRecord(recordId)}\" is already on order ({alreadyInPlant.DueLine(PlantToday)}). Confirm another run before ordering it.";
			return false;
		}
		bool repress = HasBeenPressed(recordId);
		int minimum = MinimumPressRun(recordId);
		if (quantity < minimum) {
			message = repress ? $"Even a repress won't run under {minimum}." : $"The plant won't run under {minimum} on a first pressing.";
			return false;
		}
		promoCount = Mathf.Clamp(promoCount, 0, quantity);
		int promoCap = MaxPromoCount(recordId, quantity);
		// A repress carries no cap (MaxPromoCount returns the full quantity), so only a first run can
		// ever trip this -- promoCount is already clamped to <= quantity above.
		if (promoCount > promoCap) {
			message = $"A first run can't strike more than {promoCap:N0} of {quantity:N0} as promo ({PressPromoCapFraction:P0}) -- that's not promotion, that's a free-goods dodge.";
			return false;
		}

		float stamperFee = repress ? StamperWearFee(recordId, quantity) : 0f;
		float cost = PlayerPressingQuoteWithMedium(quantity, repress, medium, recordId) + stamperFee;
		if (Label.cashReserves < cost) {
			message = $"You're ${cost - Label.cashReserves:N0} short of a ${cost:N0} run.";
			return false;
		}
		if (convictionCounter && !CanUseConvictionCounter(recordId, quantity) ||
			singlesCounter && (convictionCounter || SinglesPlantArgument(recordId) == null)) {
			message = "That argument is not available for this run."; return false;
		}
		if ((convictionCounter || singlesCounter) && (InStudio || TimeManager.Instance == null || !TimeManager.Instance.CanAffordMinutes(CounterMinutes))) {
			message = "There isn't time for the plant conversation today."; return false;
		}
		bool counterAccepted = false;
		if (convictionCounter) {
			SpendMinutes(CounterMinutes);
			float chance = CurrentConvictionVerdict == ConvictionVerdict.Vindicated ? .65f : .35f;
			counterAccepted = StableUnit($"{BandLife.WorldSeed}|conviction-plant|{Label.labelId}|{recordId}|{ConvictionDate}") < chance;
		}
		bool repeatsAccepted = false;
		if (singlesCounter) {
			SpendMinutes(CounterMinutes);
			repeatsAccepted = FindConviction(SinglesPayRentId).Verdict == ConvictionVerdict.Vindicated ||
				StableUnit($"{BandLife.WorldSeed}|singles-plant|{Label.labelId}|{recordId}|{ConvictionDate}") < .35f;
			if (repeatsAccepted) cost *= .95f;
		}

		Label.cashReserves -= cost;
		Label.monthlyExpenses += cost;
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		bool leanConviction = ThisTimeHeld && !repress && alreadyInPlant == null && quantity == PressMinimumOrder;
		PressOrder order = CreatePressOrder(recordId, quantity, promoCount, cost, today, leanConviction, counterAccepted, medium);
		if (leanConviction && !ThisTimeCard.LeanPreparedRecordIds.Contains(recordId))
			ThisTimeCard.LeanPreparedRecordIds.Add(recordId);
		int lead = today.CompareTo(order.Arrives) <= 0 ? new DateTime(order.Arrives.year, order.Arrives.month, order.Arrives.day).Subtract(new DateTime(today.year, today.month, today.day)).Days : 0;
		GameDate arrives = order.Arrives;
		if (!repress && alreadyInPlant == null) ScheduleTestPressing(order);
		pressOrders.Add(order);
		BookConvictionPlantBill(recordId, cost, 4);
		StageHolderMove(order, today);       // inner-life §6.1: the holder circles the first single
		if (!repress && alreadyInPlant == null && quantity == PressMinimumOrder)
			CreditLeanConvictionWork(4, "ordering a minimum first pressing");
		HoldPreOrdersForArrival(recordId);   // early-game §6.2: the plant's lead time doesn't void the orders

		string title = TitleForRecord(recordId);
		string promoNote = promoCount > 0 ? $" ({promoCount:N0} struck as promo)" : "";
		string mediumNote = medium == PressMedium.Styrene ? ", styrene" : "";
		string stamperNote = stamperFee > 0f ? $", incl. ${stamperFee:N0} fresh stamper" : "";
		string seasonNote = SeasonalPlantNote(today) is { } sn ? $" ({sn})" : "";
		Note($"{(repress ? "Repressed" : "Ordered")} {quantity:N0} of \"{title}\"{promoNote}{mediumNote} for ${cost:N0}{stamperNote} -- the plant quotes {lead} days{seasonNote}, in by {arrives.ToHeadlineString()}.");
		string counterReply = convictionCounter ? counterAccepted
			? " The foreman agrees to move it one day up the queue."
			: " The foreman won't promise a quicker place in the queue." : "";
		if (singlesCounter) counterReply = repeatsAccepted ? $" The foreman cuts the bill to ${cost:N0}." : " The foreman sticks to his quoted price.";
		if (convictionCounter) Note($"Plant counter for \"{title}\": {counterReply.Trim()}");
		string crowding = StorageWarning();
		if (crowding != null) Note(crowding);
		message = $"Run ordered -- about {lead} days at the plant{seasonNote}.{(order.SampleDay > 0 ? " They'll mail a test pressing first." : "")}{counterReply}" + (crowding == null ? "" : " " + crowding);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Directive §11's "press-to-fill": the total the office is on the hook for right now, read
	/// off open InboundCalls for this title -- what shops and ops are actually asking for, not a guess.</summary>
	public int OpenCallDemand(string recordId) =>
		string.IsNullOrEmpty(recordId) ? 0 : inboundCalls.Where(c => c.RecordId == recordId).Sum(c => c.RequestedQty);

	/// <summary>The suggested press-to-fill quantity: open demand plus a cushion so the run doesn't land
	/// already sold out, floored at whatever minimum this title can run right now.</summary>
	public int PressToFillQuantity(string recordId) =>
		Mathf.Max(MinimumPressRun(recordId), Mathf.CeilToInt(OpenCallDemand(recordId) * PressToFillCushion));

	/// <summary>One click: press a run sized to what's actually being asked for, instead of eyeballing a
	/// quantity. Same plant, same cost, same turnaround as OrderPressing -- only the quantity is chosen
	/// for the player, off real backlog rather than a guess.</summary>
	public bool PressToFill(string recordId, out string message) {
		if (OpenCallDemand(recordId) <= 0) { message = "No open calls on that one to fill."; return false; }
		return OrderPressing(recordId, PressToFillQuantity(recordId), 0, out message);
	}

	/// <summary>Whether the plant would front a credit run on this title right now: real, geographic
	/// evidence it's moving (the same open-call backlog press-to-fill reads), and nothing already owed.</summary>
	public bool PlantCreditEligible(string recordId) =>
		plantCredit == null && !CreditorsActive && OpenCallDemand(recordId) >= PlantCreditDemandThreshold;

	/// <summary>What's currently owed on a plant credit run, or null if none is outstanding.</summary>
	public (string RecordId, float Amount, int WeeksAway)? PlantCreditOwed {
		get {
			if (plantCredit == null) return null;
			int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
			return (plantCredit.RecordId, plantCredit.Amount, Mathf.Max(0, plantCredit.DueWeek - week));
		}
	}

	/// <summary>
	/// Directive §11: "some places... helped startups... by pressing ~1k on credit." Nothing is charged
	/// now -- the plant fronts <see cref="PlantCreditQuantity"/> and WILL collect the full pressing cost
	/// on <see cref="PlantCreditTermWeeks"/>, win or lose on the record by then (<see cref="SettlePlantCreditIfDue"/>).
	/// Only on real backlog evidence (<see cref="PlantCreditEligible"/>), and only one at a time.
	/// </summary>
	public bool RequestPlantCredit(string recordId, out string message) {
		if (Label == null) { message = "You don't have a label yet."; return false; }
		if (!RequireHome(out message)) return false;
		if (plantCredit != null) { message = "You still owe the plant for the last credit run."; return false; }
		if (CreditorsActive || Legal.Matters.Any(m => Live(m) && m.Kind == MatterKind.UnpaidBill)) { message = "The plant wants its money first from you now."; return false; }
		if (PressingOrderFor(recordId) != null) { message = "A run is already on the way for that single."; return false; }
		if (OpenCallDemand(recordId) < PlantCreditDemandThreshold) { message = "The plant isn't hearing enough on that one to front you a run."; return false; }
		if (!BusinessOpen(PlantCreditMinutes, out message) || !RequireMinutes(PlantCreditMinutes, out message)) return false;

		SpendMinutes(PlantCreditMinutes);
		bool repress = HasBeenPressed(recordId);
		float cost = PlayerPressingQuote(PlantCreditQuantity, repress);
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		PressOrder creditOrder = CreatePressOrder(recordId, PlantCreditQuantity, 0, cost, today);
		if (!repress) ScheduleTestPressing(creditOrder);
		pressOrders.Add(creditOrder);
		BookConvictionPlantBill(recordId, cost, 4);
		StageHolderMove(creditOrder, today);
		HoldPreOrdersForArrival(recordId);
		int dueWeek = (ChartManager.Instance?.GetCurrentChartWeek() ?? 0) + PlantCreditTermWeeks;
		plantCredit = new PlantCredit { RecordId = recordId, Amount = cost, DueWeek = dueWeek };

		string title = TitleForRecord(recordId);
		Note($"The plant fronted {PlantCreditQuantity:N0} of \"{title}\" on credit -- ${cost:N0} due in {PlantCreditTermWeeks} weeks, no questions asked till then.");
		message = $"Plant's fronting {PlantCreditQuantity:N0}, no cash down -- ${cost:N0} comes due in {PlantCreditTermWeeks} weeks.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>Collects on a due plant credit -- certain, not a dice roll, whatever shape the record's in
	/// by then (invariant 2's cash-timing trap). Runs every settled week.</summary>
	private void SettlePlantCreditIfDue() {
		if (plantCredit == null) return;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		if (week < plantCredit.DueWeek) return;
		float amount = plantCredit.Amount;
		if (PlantBillUnpaid(amount)) { plantCredit = null; return; }
		Label.cashReserves -= amount;
		Label.monthlyExpenses += amount;
		Note($"The plant collected on its credit run -- ${amount:N0} due, paid whether \"{TitleForRecord(plantCredit.RecordId)}\" is still moving or not.");
		plantCredit = null;
	}

	public static string SeasonalPlantNote(GameDate date) {
		if (!MarketSeasonality.Enabled) return null;
		float load = MarketSeasonality.GetPlantBacklogMultiplier(date.year, date.month, liveTick: true);
		return load >= 1.15f ? "holiday rush at the plant"
			: load >= 1.08f ? "plant queue building up"
			: load <= 0.85f ? "quiet winter plant"
			: null;
	}

	private PressOrder CreatePressOrder(string recordId, int quantity, int promoQuantity, float cost, GameDate today, bool leanConviction = false, bool counterAccepted = false, PressMedium medium = PressMedium.Vinyl) {
		int mail = (int)GameRandom.RandRange(PressMailDaysMin, PressMailDaysMax);
		int plating = (int)GameRandom.RandRange(PressPlatingDaysMin, PressPlatingDaysMax);
		int queue = (int)GameRandom.RandRange(PressQueueDaysMin, PressQueueDaysMax);
		int ship = (int)GameRandom.RandRange(PressShipDaysMin, PressShipDaysMax) + MarketSeasonality.GetShippingDelayDays(today.year, today.month, liveTick: true);
		// Plants back up ahead of Christmas (Oct-Nov build-up, Dec reorders) and clear out in Jan-Feb.
		float backlog = MarketSeasonality.Enabled
			? Mathf.Clamp(MarketSeasonality.GetPlantBacklogMultiplier(today.year, today.month, liveTick: true), 0.7f, 1.8f)
			: 1f;
		GameDate mailed = today.AddDays(mail);
		GameDate plated = mailed.AddDays(plating);
		int queueDays = Mathf.RoundToInt(queue * backlog);
		int finalQueue = leanConviction ? LeanPressQueueDays(queueDays, CurrentConvictionVerdict) : queueDays;
		if (counterAccepted) finalQueue = Math.Max(1, finalQueue - 1);
		if (HasBeenPressed(recordId)) finalQueue = Math.Max(1, finalQueue - RegionalStamperDaysSaved(recordId));
		GameDate queued = plated.AddDays(finalQueue);
		return new PressOrder {
			RecordId = recordId, Quantity = quantity, PromoQuantity = promoQuantity, Cost = cost,
			Ordered = today, Mailed = mailed, PlatingComplete = plated, QueueComplete = queued,
			Arrives = queued.AddDays(ship), Medium = medium
		};
	}

	public PressOrder PressingOrderFor(string recordId) => pressOrders.FirstOrDefault(order => order.RecordId == recordId);

	/// <summary>Delivers any pressing runs that have arrived into the office inventory. Called each day.</summary>
	private void DeliverArrivedPressings(GameDate date) {
		foreach (PressOrder order in pressOrders.Where(o => o.Arrives <= date).ToList()) {
			pressOrders.Remove(order);
			if (!inventory.TryGetValue(order.RecordId, out PressStock stock)) { stock = new PressStock(); inventory[order.RecordId] = stock; }
			int promo = Mathf.Clamp(order.PromoQuantity, 0, order.Quantity);
			stock.Remaining += order.Quantity - promo;
			stock.PromoRemaining += promo;
			stock.TotalPressed += order.Quantity;
			OwePressing(order.RecordId, order.Quantity);
			stock.TotalSpent += order.Cost;
			MarkBadCopies(order, stock);
			SettleKubiakClaim(order, stock);
			FillHouseOpenings(order.RecordId);
			string promoNote = promo > 0 ? $" ({promo:N0} promo)" : "";
			string title = TitleForRecord(order.RecordId);
			// What the vinyl is waiting on, so the arrival ends with the next move rather than a bare fact.
			PlannedRelease waiting = planned.FirstOrDefault(entry => entry.Master?.Record?.recordId == order.RecordId);
			string next = waiting == null ? "" : waiting.Dated ? waiting.Date <= date ? " It ships today." : $" It ships {waiting.Date.ToHeadlineString()}." : " Set its release date.";
			if (order.Quantity > promo && FirstDeliveredSingleId() == order.RecordId)
				next += " Open the record stack for local orders and selling stops.";
			Note($"The pressing plant delivered {order.Quantity:N0} of \"{title}\"{promoNote} -- the vinyl is in the office.{next}");
			Announcement?.Invoke($"THE VINYL IS IN  —  {order.Quantity:N0} of \"{title}\" at the office.{next}");
			FlagSkipStop($"The vinyl for \"{title}\" is in", EventType.PressingPlantDelivery);
		}
	}

	/// <summary>True once the label has placed a pressing order, taken plant credit, received boxes, or shipped/returned vinyl.</summary>
	public bool HasDealtWithPlant =>
		pressOrders.Count > 0 || plantCredit != null || inventory.Count > 0 || Office.Shipments.Count > 0 || Office.Returns.Count > 0;

	/// <summary>Publishers the player has actually dealt with: licensed/asked songs, rehearsed/held cover songs,
	/// planned or released records carrying an outside publisher, or Clyde Winters' house once named.</summary>
	internal HashSet<string> KnownPublisherIds() {
		var ids = new HashSet<string>(StringComparer.Ordinal);
		void AddSong(string songId) {
			if (string.IsNullOrEmpty(songId)) return;
			var rights = CompositionCatalogService.GetSong(songId)?.rights;
			if (rights != null && rights.controlType == PublishingControlType.ExternalPublisher && !string.IsNullOrEmpty(rights.publisherId))
				ids.Add(rights.publisherId);
		}
		void AddRecord(Record r) {
			if (r == null) return;
			if (!string.IsNullOrEmpty(r.publisherId)) ids.Add(r.publisherId);
			AddSong(r.songId);
			AddSong(r.bSideSongId);
		}
		if (secretary?.Account?.Legal?.Licences is { } licences) {
			foreach (var licence in licences) {
				AddSong(licence.SongId);
				if (!string.IsNullOrEmpty(licence.Publisher)) {
					var match = CompositionCatalogService.Publishers.FirstOrDefault(p => p.publisherName == licence.Publisher);
					if (match != null) ids.Add(match.publisherId);
				}
			}
		}
		foreach (var rehearsal in rehearsals) AddSong(rehearsal.SongId);
		foreach (var set in repertoire.Values)
			foreach (var item in set) AddSong(item.SongId);
		foreach (var release in planned) {
			AddRecord(release.Master?.Record);
			AddRecord(release.BSide?.Record);
		}
		foreach (var record in ReleasedRecords) AddRecord(record?.baseRecord);
		if (lien?.Holder == LienHolder.Winters && HolderShownHand && WintersPublisher() is { } wintersPub)
			ids.Add(wintersPub.publisherId);
		return ids;
	}

	/// <summary>Pressing runs still at the plant, soonest first, on the dates the label has been given. A date that has
	/// already gone by is a run whose boxes didn't come.</summary>
	public IEnumerable<(string Title, int Quantity, GameDate Arrives)> PendingPressings() =>
		pressOrders.OrderBy(o => o.ShownArrives).Select(o => (TitleForRecord(o.RecordId), o.Quantity, o.ShownArrives));
	public IEnumerable<(string RecordId, string Title, int Quantity, GameDate Arrives)> PendingPressingDetails() =>
		pressOrders.OrderBy(o => o.ShownArrives).Select(o => (o.RecordId, TitleForRecord(o.RecordId), o.Quantity, o.ShownArrives));

	// ========================================================================
	// NAMED STOPS -- shops and jukebox operators. The grain WorkThisTown used to sell in one whole-city
	// lot; a city is now a small, legible roster of named accounts, each with its own relationship,
	// stock and balance. Identity is generated once per session (EnsureStops); only the mutable state
	// below is ever saved (see StopState in PlayerSaveData).
	// ========================================================================

	/// <summary>Generates (or returns the cached) named-stop roster for every city, deterministic on the
	/// world seed so identity never has to round-trip through the save file. A few hundred stops
	/// nationally -- cheap enough to build once per session, not worth generating lazily per city.</summary>
	private Dictionary<string, PlayerStop> EnsureStops() {
		if (stops != null) return stops;
		var regionsById = (ChartManager.Instance?.GetAllRegions() ?? Enumerable.Empty<MarketRegion>())
			.Where(r => r != null).ToDictionary(r => r.regionId, r => r, StringComparer.Ordinal);
		ulong seed = SimulationSeedBootstrap.RequestedSeed ?? 0UL;
		stops = PlayerStopFactory.Generate(DistanceModel.GetCities(), regionsById, seed)
			.ToDictionary(s => s.StopId, StringComparer.Ordinal);

		// Directive §4: station stops are PROJECTED from the real reporter stations the sim already
		// runs, never invented -- no random draw, nothing that could diverge from ChartManager's own
		// panel. Identity (callsign/city) always regenerates fresh from there; only mutable state
		// (relationship, visit history) is ever saved, same as every other stop kind.
		foreach (RadioStation station in ChartManager.Instance?.AllReporterStations ?? Enumerable.Empty<RadioStation>()) {
			MarketCity city = DistanceModel.GetCityByName(station.cityName);
			if (city == null || string.IsNullOrEmpty(station.stationId)) continue;
			string stopId = "station_" + station.stationId;
			stops[stopId] = new PlayerStop {
				StopId = stopId, DisplayName = station.callsign, CityId = city.cityId,
				Kind = StopKind.Station, StationId = station.stationId,
			};
		}

		// Directive §7.1: the same identified big dealer(s) who report to the trades also phone their
		// counter numbers in to a real reporter station -- not a separate roll, just the read-only
		// station roster ChartManager already runs, same as the Station stops above.
		//
		// "Keep it small and legible -- one or two per city; the whole point is that they are
		// identifiable." A dealer reports to his OWN TOWN's stations: that is what a counter report was,
		// a man phoning the local Top 40 survey with what moved this week. Handing him the whole region's
		// panel (six to eight stations off a 77-station national panel) made one AskForTheReport a
		// region-wide advocacy grant and one hype detection a region-wide burn -- far past the bounded,
		// local nudge §7.2 asks for. A city with no reporter of its own falls back to the single nearest
		// in the region by road, which is the one whose survey a dealer there would plausibly phone.
		foreach (PlayerStop shop in stops.Values.Where(s => s.Kind == StopKind.Shop && s.ReportsToTrades)) {
			string regionId = DistanceModel.GetCityById(shop.CityId)?.parentRegionId;
			if (string.IsNullOrEmpty(regionId)) continue;
			List<RadioStation> inRegion = (ChartManager.Instance?.ReporterStationsInRegion(regionId) ?? Array.Empty<RadioStation>())
				.Where(s => s != null && !string.IsNullOrEmpty(s.stationId)).ToList();
			List<string> inTown = inRegion
				.Where(s => string.Equals(DistanceModel.GetCityByName(s.cityName)?.cityId, shop.CityId, StringComparison.Ordinal))
				.Take(ReportingStationsPerDealer)
				.Select(s => s.stationId).ToList();
			shop.ReportsToStationIds = inTown.Count > 0 ? inTown : inRegion
				.OrderBy(s => DistanceModel.GetRoadMilesBetween(shop.CityId, DistanceModel.GetCityByName(s.cityName)?.cityId))
				.Take(1)
				.Select(s => s.stationId)
				.ToList();
		}
		return stops;
	}

	private PlayerStop GetStop(string stopId) =>
		!string.IsNullOrEmpty(stopId) && EnsureStops().TryGetValue(stopId, out PlayerStop stop) ? stop : null;

	internal string CityName(string cityId) => DistanceModel.GetCityById(cityId)?.name ?? cityId;

	/// <summary>The region a named stop's city sits in -- the read directive §10 needs to gate retail
	/// access off <see cref="MarketRegion.GetSegregationFactor"/> without inventing a parallel region
	/// lookup (EnsureStops already resolves one at generation time, but only as a local scratch dict).</summary>
	private MarketRegion RegionForStop(PlayerStop stop) {
		string regionId = DistanceModel.GetCityById(stop?.CityId)?.parentRegionId;
		return string.IsNullOrEmpty(regionId) ? null : ChartManager.Instance?.GetRegionById(regionId);
	}

	/// <summary>The genre of a record still in the player's hands, mirroring <see cref="TitleForRecord"/>'s
	/// masters-then-released lookup order.</summary>
	private Genre GenreForRecord(string recordId) {
		Master master = masters.FirstOrDefault(m => m.Record?.recordId == recordId);
		if (master?.Record != null) return master.Record.primaryGenre;
		RecordRuntimeData released = ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId);
		return released?.baseRecord?.primaryGenre ?? Genre.RockAndRoll;
	}

	/// <summary>Directive §10: "gate which stops and stations see the player off GetEraIntegration(year) --
	/// a visible access change, not a hidden buff." 1.0 outside the race-record-era genres; for
	/// RnB/Soul/Gospel/DooWop it's exactly <see cref="MarketRegion.GetSegregationFactor"/> -- the same
	/// white-market-reach term a record's own market size already reads (Data/MarketRegion.cs) -- so a
	/// Deep South county's retail opens to the player on the identical civil-rights-era curve it opens to
	/// everyone else's black-audience records on, never a separately hand-tuned number.</summary>
	private float RetailAccessFactor(PlayerStop stop, string recordId) {
		Genre genre = GenreForRecord(recordId);
		if (!MarketRegion.IsBlackAudienceGenre(genre)) return 1f;
		float regional = RegionForStop(stop)?.GetSegregationFactor(genre) ?? 1f;
		if (stop == null) return regional;
		// GetSegregationFactor is an AVERAGE over a region's counters, not a uniform tax on each one.
		// Applied flat it made every shop in the Great Lakes exactly 48% of a shop for a doo-wop record --
		// which is how a 99th-percentile single ended up taking the same two copies at eleven different
		// accounts. The real 1960 shape is a SPLIT: the shops serving that audience stocked the record
		// deep, and the ones that didn't wouldn't carry it at any price. Compare each stop's own fixed
		// AudienceLean against the regional number so the region's mean access is preserved while the
		// individual counters spread all the way out -- and finding the open ones is the player's job.
		float openness = Mathf.Clamp((regional - stop.AudienceLean) / AccessSoftness + 0.5f, 0f, 1f);
		return Mathf.Lerp(AccessClosedFloor, 1f, openness);
	}

	/// <summary>How much this counter is spread by <see cref="RetailAccessFactor"/>: the width of the
	/// band around the region's own segregation factor over which stops go from shut to wide open.
	/// Smaller is a harder split (a shop either carries the trade or it doesn't).</summary>
	private const float AccessSoftness = 0.5f;
	private const float AccessClosedFloor = 0.10f;

	/// <summary>Probe-only reads of the two terms behind a counter order (SaveLoadRoundTripRunner's
	/// --inspect-slot). Pure; nothing in the game calls them.</summary>
	public float DebugRetailAccess(PlayerStop stop, string recordId) => RetailAccessFactor(stop, recordId);
	public float DebugAcceptChance(PlayerStop stop, string recordId) => CounterAcceptChance(stop, recordId, RetailAccessFactor(stop, recordId));

	private float CounterAcceptChance(PlayerStop stop, string recordId, float access) => Mathf.Clamp(
		(PitchBaseChance + stop.Relationship * PitchRelationshipWeight + PitchEarPull(stop, recordId))
			* access * ShopCustomerFit(stop, recordId), 0.03f, 0.97f);

	/// <summary>The named accounts in a town, kind then name so the day-sheet reads the same every visit.</summary>
	public IEnumerable<PlayerStop> StopsInCity(string cityId) =>
		string.IsNullOrEmpty(cityId) ? Enumerable.Empty<PlayerStop>()
			: EnsureStops().Values.Where(s => s.CityId == cityId)
				.OrderBy(s => s.Kind).ThenBy(s => s.DisplayName, StringComparer.Ordinal);

	/// <summary>The shop, jukebox and one-stop accounts the player has actually dealt with -- worked, stocked or warmed up.
	/// What the Rolodex's SHOPS &amp; OPS tab lists; a read of existing state, nothing is created.</summary>
	public IEnumerable<PlayerStop> KnownAccounts() =>
		EnsureStops().Values.Where(s => (s.Kind == StopKind.Shop || s.Kind == StopKind.Op || s.Kind == StopKind.OneStop)
			&& (s.Kind == StopKind.Shop ? s.StockReport != null || KnowsRecordShop(s)
				: s.Relationship > 0f || s.LastVisitWeek > 0 || s.OnHand.Count > 0));

	/// <summary>How many of a single a stop will comfortably hold: a cold call is a handful, a cultivated
	/// account takes a real box, and an op's route always moves more than a shop's counter -- "one op
	/// order should match a week of shop-by-shop nickels" (directive §3.3). Only the default the picker
	/// starts on; the player sets the actual number. An op's route shrinks with the decade (directive
	/// §10, PlayerStopFactory.JukeboxEraWeight) -- the same route that moved 20-40 in 1962 is a fraction
	/// of that by 1968, no matter how good the relationship.</summary>
	public int SuggestedPlacement(PlayerStop stop) => SuggestedPlacement(stop, null);

	/// <summary>The same order, sized against a specific single. See <see cref="SuggestedPlacement"/> --
	/// this is the real one; the record-blind overload is only for display before a title is picked.</summary>
	public int SuggestedPlacement(PlayerStop stop, string recordId) {
		if (stop == null) return 5;
		// Bug report: "EVERY single shop takes 2 records only, and every hop takes the same amount."
		// Three separate things made that literally true rather than merely likely:
		//   1. the order read ONLY stop.Relationship, so every cold account in the game returned the
		//      identical number -- the record under discussion was not an input at all;
		//   2. the segregation term multiplied that number a second time (it already gates the yes/no),
		//      so a doo-wop single in the Great Lakes came out at round(4 x 0.48) = 2 at every counter;
		//   3. +-20% jitter on a target of 2 is invisible, because it all rounds back to 2.
		// The order is now: what this dealer generally writes (BuyerNerve, fixed per shop), times what he
		// makes of THIS record across the counter (the same appeal term the shelf actually sells on), on
		// top of what the relationship has earned. A great record at a bold dealer is a box; a dud at a
		// timid one is a courtesy two, and they are different numbers for the first time.
		float jitter = Mathf.Lerp(0.85f, 1.15f, GameRandom.Randf());
		float nerve = Mathf.Lerp(NerveMin, NerveMax, stop.BuyerNerve);
		float ear = EarForRecord(stop, recordId);
		if (stop.Kind == StopKind.Op) {
			int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
			float route = Mathf.Lerp(20f, 40f, stop.Relationship) * PlayerStopFactory.JukeboxEraWeight(year) * RouteReach(stop);
			return Mathf.Max(1, Mathf.RoundToInt(route * nerve * ear * jitter));
		}
		// A hop, club or church table never scales past what fits on it -- "tiny volume" (directive §3.3),
		// well under even a cold shop's handful.
		if (stop.Kind == StopKind.Venue)
			return Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(3f, 12f, stop.Relationship) * nerve * ear * jitter), 1, VenueTakeCeiling);
		float counterSize = stop.Kind == StopKind.Shop ? Mathf.Lerp(0.75f, 1.25f, stop.CrowdSize) : 1f;
		return Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(4f, 30f, stop.Relationship) * nerve * ear * jitter * counterSize), 1, ShopTakeCeiling);
	}

	// How far a dealer's own temperament moves his order off the roster average (PlayerStop.BuyerNerve).
	private const float NerveMin = 0.65f, NerveMax = 1.55f;
	// A counter order is still a counter order -- a dealer who loves a record buys a box, not a pallet.
	private const int ShopTakeCeiling = 60;
	private const int VenueTakeCeiling = 30;
	// The appeal band a record's order is scaled across. A median 1960 single sits near 0.44 and a
	// genuinely hot one with regional airplay behind it near 0.75, so this brackets the real spread.
	private const float EarFloorAppeal = 0.30f, EarCeilingAppeal = 0.80f;
	private const float EarMin = 0.55f, EarMax = 2.50f;

	/// <summary>What this stop makes of this particular single -- the multiplier that turns "how much
	/// does this account take" into "how much does this account take of THIS." Reads the same
	/// <see cref="TrunkAppeal"/> the shelf itself sells on, so a dealer's order and the record's actual
	/// sell-through can never disagree about whether it's any good. Neutral (1.0) with no record named.</summary>
	private float EarForRecord(PlayerStop stop, string recordId) {
		float? appeal = RecordAppeal(recordId, stop.CityId);
		if (appeal == null) return 1f;
		return Mathf.Lerp(EarMin, EarMax, Mathf.InverseLerp(EarFloorAppeal, EarCeilingAppeal, appeal.Value));
	}

	/// <summary>Early-game §6.2/F3: the one record-appeal read behind pitches, order sizing and sell-through. A released
	/// single reads <see cref="TrunkAppeal"/> (hook, pressing and local buzz); an unreleased master heard off an acetate
	/// reads the same hook and production terms with no buzz, because nobody in town has heard it yet. Null when the
	/// title is neither, so callers keep their neutral fallback.</summary>
	private float? RecordAppeal(string recordId, string cityId) {
		if (string.IsNullOrEmpty(recordId)) return null;
		RecordRuntimeData rec = ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId);
		if (rec?.baseRecord != null) return TrunkAppeal(rec, cityId, 0f);
		Record unreleased = masters.FirstOrDefault(m => m.Record?.recordId == recordId)?.Record;
		if (unreleased == null) return null;
		return Mathf.Clamp(unreleased.hookStrength * 0.45f + unreleased.productionQuality * 0.25f + LocalAppealLift(unreleased, cityId), 0.04f, 1f);
	}

	/// <summary>How well a record moves across a counter in this town: its hook and its pressing, plus how
	/// many people around here have actually heard it, plus the act's following and the town's taste (F3,
	/// <see cref="LocalAppealLift(string, Genre, string)"/>). The single appeal model -- <see cref="ProcessTrunkDay"/>
	/// sells the shelf on it and <see cref="EarForRecord"/> sizes the order on it, so a dealer never takes
	/// a box of something that then refuses to sell, or two copies of something the town is asking for.</summary>
	private float TrunkAppeal(RecordRuntimeData rec, string cityId, float windowCard) =>
		Mathf.Clamp(rec.baseRecord.hookStrength * 0.45f + rec.baseRecord.productionQuality * 0.25f
			+ RegionalBuzz(rec, cityId) * 0.30f + windowCard + LocalAppealLift(rec.baseRecord, cityId) - FollowingCountedInBuzz(rec, cityId), 0.04f, 1f);

	// What a cold, unknown rep gets on the strength of showing up alone, what the relationship adds on
	// top, and what the record itself is worth in the conversation. The record is the biggest single term
	// -- which is the point: this is the game rewarding you for having cut a good one.
	private const float PitchBaseChance = 0.20f;
	private const float PitchRelationshipWeight = 0.50f;
	private const float PitchEarMin = -0.04f, PitchEarMax = 0.58f;

	/// <summary>How much the record itself argues the dealer into taking it, on the same appeal band
	/// <see cref="EarForRecord"/> sizes the order across. Slightly negative at the bottom: a genuinely
	/// bad record is worse than no record, because he has to look at it on his own shelf.</summary>
	private float PitchEarPull(PlayerStop stop, string recordId) {
		float? appeal = RecordAppeal(recordId, stop.CityId);
		if (appeal == null) return 0f;
		return Mathf.Lerp(PitchEarMin, PitchEarMax, Mathf.InverseLerp(EarFloorAppeal, EarCeilingAppeal, appeal.Value));
	}

	/// <summary>The shortest and longest a piece of counter business runs, in minutes. A clerk hears a side and answers in a
	/// few minutes; an operator has a route's worth of boxes to talk about; a hall table is an evening's selling. Getting
	/// there is billed separately by the trip.</summary>
	internal static (int Min, int Max) StopVisitRange(StopKind kind, bool restock = false) => kind switch {
		StopKind.Op => (30, 60),
		StopKind.Venue => (60, 120),
		_ => restock ? (15, 20) : (15, 30),
	};
	public static string StopVisitEstimate(StopKind kind) {
		var (min, max) = StopVisitRange(kind);
		return max <= 60 ? $"{min}–{max}m" : $"{min / 60}–{max / 60}h";
	}

	/// <summary>What one piece of counter business costs, rolled fresh each visit: mostly the usual, sometimes a quick
	/// in-and-out, sometimes the owner wants to talk.</summary>
	private static int StopVisitMinutes(StopKind kind, bool restock = false) {
		var (min, max) = StopVisitRange(kind, restock);
		float roll = GameRandom.Randf();
		if (roll < 0.15f) return min;
		if (roll > 0.80f) return max;
		return kind switch { StopKind.Op => 45, StopKind.Venue => 60, _ => restock ? 15 : 20 };
	}

	private bool ValidateStopAction(string stopId, string recordId, out PlayerStop stop, out PressStock stockOnHand, out string message) {
		stop = null; stockOnHand = null; message = null;
		if (Label == null) { message = "You don't have a label yet."; return false; }
		stop = GetStop(stopId);
		if (stop == null) { message = "No such account."; return false; }
		if (stop.Kind == StopKind.OneStop) { message = $"{stop.DisplayName} is a one-stop counter -- sell them a carton instead."; return false; }
		if (stop.Kind == StopKind.Venue) { message = $"{stop.DisplayName} doesn't keep a shelf -- work the table instead."; return false; }
		if (stop.Kind == StopKind.Station) { message = $"{stop.DisplayName} doesn't buy records -- service it instead."; return false; }
		if (stop.CityId != CurrentCityId) { message = "You have to be in town to work that account."; return false; }
		if (string.IsNullOrEmpty(recordId)) { message = "Pick a single to leave here."; return false; }
		if (HasShipmentCommitment(stopId, recordId)) { message = "This reorder is being filled from the office."; return false; }
		if (IsMasterOut(recordId)) { message = $"\"{TitleForRecord(recordId)}\" isn't yours to sell right now -- {OutReason(recordId)}."; return false; }
		stockOnHand = StockFor(recordId);
		if (stockOnHand == null || stockOnHand.Remaining <= 0) { message = "None of that pressed on hand -- order a run and let it come in first."; return false; }
		if (KubiakRouteRefusal(stop) is { } kubiak) { message = kubiak; return false; }
		if (CarryLeft <= 0) { message = CarryEmptyMessage(); return false; }
		// Directive §4, R1: "the shop will not take a fresh lot until it is cleared." Blocks PitchAtStop,
		// ConsignAtStop and ServiceStop alike -- all three restock through this same gate.
		if (stop.OnHand.TryGetValue(recordId, out ConsignmentLot deadLot) && deadLot.ReturnRequested) {
			message = $"{stop.DisplayName} won't take a fresh lot of \"{TitleForRecord(recordId)}\" until you clear the {deadLot.Remaining:N0} sitting dead on the shelf.";
			return false;
		}
		return true;
	}

	private ConsignmentLot LotFor(PlayerStop stop, string recordId) {
		if (!stop.OnHand.TryGetValue(recordId, out ConsignmentLot lot)) { lot = new ConsignmentLot(); stop.OnHand[recordId] = lot; }
		return lot;
	}

	private void TouchStop(PlayerStop stop, float relationshipGain, bool runnerVisit = false) {
		if (!runnerVisit) LearnShopStock(stop);
		stop.Relationship = Mathf.Clamp(stop.Relationship + relationshipGain * OperatorConvictionRapport(stop), 0f, 1f);
		stop.LastVisitWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? stop.LastVisitWeek;
		stop.MissedCallStreak = 0; // you just showed up -- whatever streak of no-shows was building breaks here
		MentionMissedRing(stop);
		// Directive §7.1: "a shop conversation reveals who reports." You worked this counter in person --
		// the ledger by the register and the fact he takes a call from the station on Tuesdays are not
		// things a man hides from the label rep standing in front of him.
		LearnWhoReports(stop);
	}

	/// <summary>Marks a reporting stop as KNOWN to report. Silent and idempotent -- the discovery is only
	/// ever a display change, never a gate on the verbs themselves (those already gate on stock,
	/// sell-through and relationship, all of which take more visits than this does).</summary>
	private void LearnWhoReports(PlayerStop stop) {
		if (stop == null || !stop.ReportsToTrades && stop.ReportsToStationIds.Count == 0) return;
		knownReportingStopIds.Add(stop.StopId);
	}

	/// <summary>Whether the player has worked out that this stop keeps a report -- see
	/// <see cref="LearnWhoReports"/>. The UI hides the "reports" flag until this is true.</summary>
	public bool KnowsWhoReports(string stopId) =>
		!string.IsNullOrEmpty(stopId) && knownReportingStopIds.Contains(stopId);

	/// <summary>One approach (Pitch, Consign or Service) per stop per day -- a player standing at the
	/// counter does not get to work the same account twice hoping for a better roll. Service was left
	/// ungated on the reasoning that topping off twice in a day is a no-op, which was true of the STOCK
	/// and false of the relationship: ServiceStop hands out the largest tick in the game (+0.08) and
	/// required no top-up to earn it, so an empty re-service was a flat hour-for-relationship trade,
	/// repeatable until the account maxed out. It shares the daily gate now.</summary>
	private bool CheckDailyApproach(PlayerStop stop, out string message) {
		message = null;
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		if (stop.LastApproachDate == today) {
			message = $"Already talked to {stop.DisplayName} today -- one approach a day per account.";
			return false;
		}
		return true;
	}

	/// <summary>Whether this account's once-per-day counter visit has already been used.</summary>
	public bool HasWorkedStopToday(string stopId) {
		PlayerStop stop = GetStop(stopId);
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		return stop != null && stop.LastApproachDate == today;
	}

	/// <summary>
	/// COD: ask the stop to take copies outright. A cold account can say no, or take only a handful --
	/// refusal is common and correct, the honest cost of a first visit (directive §3.3). Placed stock
	/// sells on the normal daily trickle; present-in-town units pay cash on the spot the same as before,
	/// the terms just live on the account now, not the whole city.
	/// </summary>
	public bool PitchAtStop(string stopId, string recordId, out string message, bool demonstrateFlip = false) {
		if (!ValidateStopAction(stopId, recordId, out PlayerStop stop, out PressStock stockOnHand, out message)) return false;
		if (!CheckDailyApproach(stop, out message)) return false;
		if (stop.PassedRecordIds.Contains(recordId)) {
			message = $"{stop.DisplayName} already passed on \"{TitleForRecord(recordId)}\" -- nothing's changed there since. Try consignment, or wait for it to catch on somewhere." + CounterPassLeadLine(stop, recordId);
			return false;
		}
		int minutes = StopVisitMinutes(stop.Kind);
		if (!RequireErrand(stop.StopId, minutes, out message)) return false;
		SpendErrand(stop.StopId, minutes);
		stop.LastApproachDate = ConvictionDate;
		CreditOperatorVisit(stop, recordId);
		CreditAllowanceStop(stop, recordId);
		if (stop.Kind == StopKind.Shop) CreditTrunkWork(DistanceModel.GetCityById(stop.CityId)?.parentRegionId, $"working {stop.DisplayName}");
		// You're here, so first settle up whatever this town's stops have been holding since your last pass.
		CollectAtCity(stop.CityId);

		bool untried = !stop.OnHand.ContainsKey(recordId);
		float access = RetailAccessFactor(stop, recordId);
		// The yes/no used to read only the relationship and the region -- a dealer was exactly as likely
		// to pass on the best-hooked record in the country as on a demo nobody had played anywhere, which
		// is what made a great single feel like it "can't sell." He listens to it now: a record with a
		// real hook, a clean pressing and some local airplay behind it gets in the door on its own merit,
		// and a weak one gets shown out no matter how warm the relationship is.
		float acceptChance = CounterAcceptChance(stop, recordId, access);
		var demonstrated = TradeRecord(recordId);
		if (demonstrateFlip && demonstrated != null && !string.IsNullOrEmpty(demonstrated.bSideTitle)) {
			float baseFit = ShopCustomerFit(stop, demonstrated.primaryGenre);
			float flipFit = ShopCustomerFit(stop, demonstrated.bSidePrimaryGenre);
			acceptChance = Mathf.Clamp(acceptChance / baseFit * flipFit +
				(demonstrated.bSideHookStrength - demonstrated.hookStrength) * 0.1f, 0.03f, 0.97f);
		}
		// A pre-order is a shop that already asked for it: no cold-counter roll, and at least what it asked for.
		int preOrder = PreOrderQty(stop, recordId);
		if (untried && preOrder == 0 && GameRandom.Randf() > acceptChance) {
			TouchStop(stop, 0.02f); // a passed call still counts as an introduction
			stop.PassedRecordIds.Add(recordId); // sticks until GenerateInboundCalls clears it on real evidence
			string passCode = CounterPassCode(stop, recordId, access);
			if (passCode == "airplay") stop.AirplayPassRecordIds.Add(recordId);
			// A market that isn't open to the sound at all yet (directive §10) reads differently than an
			// ordinary cold-shop no -- both clear the same way (a real call in reopens the pass), but the
			// player shouldn't mistake one for the other.
			string passReason = stop.Kind == StopKind.Shop
				? SpeakAtShopCounter(stop, "counter_pitch_no", recordId, passCode: passCode) ?? CounterPassReason(stop, recordId, access)
				: CounterPassReason(stop, recordId, access);
			RememberReply(stop, passReason);
			Note($"{stop.DisplayName} in {CityName(stop.CityId)} passed on \"{TitleForRecord(recordId)}\" -- \"{passReason}\"");
			message = $"{stop.DisplayName} passed on \"{TitleForRecord(recordId)}\" ({TaskTime(minutes)}). \"{passReason}\"" + CounterPassLeadLine(stop, recordId);
			Changed?.Invoke();
			return true;
		}

		// The stop decides its own take (§3.3's cold-shop-vs-standing-account math), not a number the
		// player dials in -- SuggestedPlacement already IS "how much they'll take," and it now reads the
		// record. The access term is deliberately NOT applied again here: it already decided the yes/no
		// above, and a shop that says yes is by construction one that serves this audience -- taxing its
		// order a second time was what pinned every doo-wop lot in the Great Lakes at two copies.
		int cap = Mathf.Max(Mathf.Max(1, SuggestedPlacement(stop, recordId)), preOrder);
		int place = Mathf.Min(Mathf.Min(cap, stockOnHand.Remaining), CarryLeft);
		stop.AirplayPassRecordIds.Remove(recordId);
		stockOnHand.Remaining -= place;
		NoteCarried(place);
		ConsignmentLot lot = LotFor(stop, recordId);
		lot.Remaining += place;
		lot.Placed = lot.Remaining;
		lot.DaysSinceRestock = 0;
		RestockedBeforeRepeatRing(stop, recordId, lot);
		lot.ConsignmentTerms = false;
		lot.RunnerSourced = false; // the player's own hand, the player's own stock
		TouchStop(stop, 0.05f);
		workedCities.Add(stop.CityId);

		string callNote = TryFulfillCall(stop, recordId);
		string pitchLine = stop.Kind == StopKind.Shop ? SpeakAtShopCounter(stop, "counter_pitch_yes", recordId, placedNow: place) : null;
		Note($"{stop.DisplayName} took {place:N0} of \"{TitleForRecord(recordId)}\" COD." + (pitchLine != null ? $" — “{pitchLine}”" : ""));
		message = $"{stop.DisplayName} took {place:N0} of \"{TitleForRecord(recordId)}\" ({TaskTime(minutes)}).{callNote}" + (pitchLine != null ? $" “{pitchLine}”" : "");
		Changed?.Invoke();
		return true;
	}

	/// <summary>
	/// Leave stock on consignment: worse cash -- every dollar waits in the stop's OpenBalance, even in a
	/// town you're standing in, never handed over on the spot -- but the low-risk ask a cold account will
	/// always take a few of. Available even on a title this stop has passed on COD -- that refusal is
	/// specifically a "not paying up front for that" no, not a "not carrying it at all" no.
	/// </summary>
	public bool ConsignAtStop(string stopId, string recordId, out string message) {
		if (!ValidateStopAction(stopId, recordId, out PlayerStop stop, out PressStock stockOnHand, out message)) return false;
		if (!CheckDailyApproach(stop, out message)) return false;
		int minutes = StopVisitMinutes(stop.Kind);
		if (!RequireErrand(stop.StopId, minutes, out message)) return false;
		SpendErrand(stop.StopId, minutes);
		stop.LastApproachDate = ConvictionDate;
		CreditOperatorVisit(stop, recordId);
		CreditAllowanceStop(stop, recordId);
		if (stop.Kind == StopKind.Shop) CreditTrunkWork(DistanceModel.GetCityById(stop.CityId)?.parentRegionId, $"working {stop.DisplayName}");
		CollectAtCity(stop.CityId);

		// Same as PitchAtStop -- the account's own capacity sets the amount, not a player-chosen quantity.
		// Consignment carries no risk for him, so there's no yes/no roll to have already priced the
		// segregation term in: it still scales the order here (directive §10), unlike the COD path.
		float access = RetailAccessFactor(stop, recordId);
		int cap = Mathf.Max(Mathf.Max(1, Mathf.RoundToInt(SuggestedPlacement(stop, recordId) * access)), PreOrderQty(stop, recordId));
		int place = Mathf.Min(Mathf.Min(cap, stockOnHand.Remaining), CarryLeft);
		stop.AirplayPassRecordIds.Remove(recordId);
		stockOnHand.Remaining -= place;
		NoteCarried(place);
		ConsignmentLot lot = LotFor(stop, recordId);
		lot.Remaining += place;
		lot.Placed = lot.Remaining;
		lot.DaysSinceRestock = 0;
		RestockedBeforeRepeatRing(stop, recordId, lot);
		lot.ConsignmentTerms = true;
		lot.RunnerSourced = false; // the player's own hand, the player's own stock
		TouchStop(stop, 0.04f);
		workedCities.Add(stop.CityId);

		string callNote = TryFulfillCall(stop, recordId);
		bool afterPass = stop.PassedRecordIds.Contains(recordId);
		string consignLine = stop.Kind == StopKind.Shop ? SpeakAtShopCounter(stop, "counter_consign", recordId, placedNow: place, afterCodPass: afterPass) : null;
		Note($"Left {place:N0} of \"{TitleForRecord(recordId)}\" with {stop.DisplayName} on consignment." + (consignLine != null ? $" — “{consignLine}”" : ""));
		message = $"{place:N0} of \"{TitleForRecord(recordId)}\" out on consignment with {stop.DisplayName} ({TaskTime(minutes)}).{callNote}" + (consignLine != null ? $" “{consignLine}”" : "");
		Changed?.Invoke();
		return true;
	}

	/// <summary>
	/// Service a standing account: restock what's sold through, collect what it owes, and take the
	/// biggest relationship tick in the game. Only makes sense once a stop already has history with the
	/// single -- pitch or consign it there first.
	/// </summary>
	public bool ServiceStop(string stopId, string recordId, out string message, bool convictionCounter = false, int? maxTopUp = null) {
		if (!ValidateStopAction(stopId, recordId, out PlayerStop stop, out PressStock stockOnHand, out message)) return false;
		if (!stop.OnHand.ContainsKey(recordId)) { message = $"{stop.DisplayName} has no history with that single yet -- pitch or consign it first."; return false; }
		if (convictionCounter && OperatorConvictionArgument(stop, recordId) == null) { message = "The Street has no argument for this account."; return false; }
		if (!CheckDailyApproach(stop, out message)) return false;
		int minutes = StopVisitMinutes(stop.Kind, restock: true);
		if (!RequireErrand(stop.StopId, minutes, out message)) return false;
		SpendErrand(stop.StopId, minutes);
		stop.LastApproachDate = ConvictionDate;
		CreditOperatorVisit(stop, recordId);
		CreditAllowanceStop(stop, recordId);
		if (stop.Kind == StopKind.Shop) CreditTrunkWork(DistanceModel.GetCityById(stop.CityId)?.parentRegionId, $"working {stop.DisplayName}");

		float owed = stop.OpenBalance;
		CollectAtCity(stop.CityId); // this stop's balance, plus any other stop in town holding money for you

		ConsignmentLot lot = LotFor(stop, recordId);
		int target = Mathf.Max(1, SuggestedPlacement(stop, recordId));
		string counterReply = "";
		if (convictionCounter) target = ApplyOperatorConvictionCounter(stop, recordId, target, out counterReply);
		else if (stop.Kind == StopKind.Op && FindConviction(WurlitzerId) == null && ConvictionScarLine(WurlitzerId) is string scar)
			counterReply = " The Street: " + scar;
		int topUp = Mathf.Clamp(target - lot.Remaining, 0, Mathf.Min(stockOnHand.Remaining, CarryLeft));
		if (maxTopUp.HasValue) topUp = Mathf.Clamp(maxTopUp.Value, 0, topUp);
		stockOnHand.Remaining -= topUp;
		NoteCarried(topUp);
		lot.Remaining += topUp;
		lot.Placed = Mathf.Max(lot.Placed, lot.Remaining);
		lot.DaysSinceRestock = 0;
		RestockedBeforeRepeatRing(stop, recordId, lot);
		lot.RunnerSourced = false; // the player's own hand, the player's own stock
		// The full service tick is what a real service call is worth: you left stock, or you took money
		// off his books. Walking in on a full shelf with nothing owed is a friendly hello, not the
		// biggest relationship event in the game -- it used to pay the same 0.08 either way.
		bool realBusiness = topUp > 0 || owed > 0.5f;
		TouchStop(stop, realBusiness ? ServiceRelationshipGain : ServiceCourtesyGain);
		string callNote = TryFulfillCall(stop, recordId);
		// Only an actual top-up is a reorder. Counting a courtesy stop at a full shelf let the runner
		// unlock be farmed by re-servicing one account, the same free ratchet the tick above closes.
		if (topUp > 0) NoteReorder(stop.CityId); // directive §7: "persistent reorders in one city" toward the runner unlock

		string serviceLine = stop.Kind == StopKind.Shop ? SpeakAtShopCounter(stop, "counter_service", recordId, topUpNow: topUp, collectedNow: owed) : null;
		message = (topUp > 0
			? $"Serviced {stop.DisplayName} -- topped up {topUp:N0}{(owed > 0.5f ? $", collected ${owed:N0}" : "")} ({TaskTime(minutes)})."
			: owed > 0.5f ? $"Serviced {stop.DisplayName} -- collected ${owed:N0}{(maxTopUp == 0 ? ", no copies added" : "")} ({TaskTime(minutes)})." : $"Serviced {stop.DisplayName} -- already stocked, nothing owed ({TaskTime(minutes)}).") + callNote + counterReply
			+ (serviceLine != null ? $" “{serviceLine}”" : "");
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>
	/// Directive §3.3: "Work the hop table -- Venue. Retail cash (~list), tiny volume, story." A walk-up
	/// sale at a hop, club or church hall: cash in hand at list price the instant it happens, no
	/// consignment ledger and no standing account to come back and service -- the table just doesn't hold
	/// enough to scale past a handful. Reuses BookTrunkSale's own accounting (list price, royalty,
	/// recoupment, chart units) rather than inventing a second pricing path for the same kind of sale.
	/// Deliberately NOT scaled by RetailAccessFactor (directive §10): a church basement or a soul revue was
	/// never waiting on white retail's integration curve to open its own door -- it's the always-open
	/// community channel that gate exists in contrast to, not another market it gates.
	/// </summary>
	public bool WorkTheHopTable(string stopId, string recordId, out string message) {
		message = null;
		if (Label == null) { message = "You don't have a label yet."; return false; }
		PlayerStop stop = GetStop(stopId);
		if (stop == null || stop.Kind != StopKind.Venue) { message = "No such table."; return false; }
		if (stop.CityId != CurrentCityId) { message = "You have to be in town for that."; return false; }
		// Early-game F1: with the room calendar on, a table is a seat at a real night with the booker's say-so
		// (WorkRoomTable). A walk-up table with no show behind it is retired; the hall stays for record hops.
		if (RoomTablesActive(stop.CityId)) {
			message = $"Nobody's at {stop.DisplayName} without a show on. Sell at a room's table on a bill night -- ask the booker, or get your act on his stage.";
			return false;
		}
		if (!CheckDailyApproach(stop, out message)) return false;
		if (string.IsNullOrEmpty(recordId)) { message = "Pick a single to sell."; return false; }
		if (IsMasterOut(recordId)) { message = $"\"{TitleForRecord(recordId)}\" isn't yours to sell right now -- {OutReason(recordId)}."; return false; }
		PressStock stockOnHand = StockFor(recordId);
		if (stockOnHand == null || stockOnHand.Remaining <= 0) { message = "None of that pressed on hand -- order a run and let it come in first."; return false; }
		RecordRuntimeData rec = ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId);
		if (rec == null) { message = "Can't sell that one here."; return false; }
		int minutes = StopVisitMinutes(stop.Kind);
		if (!RequireErrand(stop.StopId, minutes, out message)) return false;
		SpendErrand(stop.StopId, minutes);
		stop.LastApproachDate = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;

		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		int qty = Mathf.Min(Mathf.Min(TableTake(stop, recordId, SuggestedPlacement(stop, recordId), today), stockOnHand.Remaining), CarryLeft);
		NoteCarried(qty);
		workedCities.Add(stop.CityId);
		if (qty <= 0) {
			TouchStop(stop, 0.02f);
			message = $"Nobody new at {stop.DisplayName} -- the regulars who wanted \"{TitleForRecord(recordId)}\" already have it ({TaskTime(minutes)}). " +
				"New faces come slowly; airplay brings them faster.";
			Note(message);
			Changed?.Invoke();
			return true;
		}
		stockOnHand.Remaining -= qty;
		NoteTableSale(stop, recordId, qty, today);
		BookTrunkSale(rec, qty, stop, cashNow: true);
		TouchStop(stop, 0.06f); // no shelf to keep here, but the table remembers a familiar face

		Note($"Sold {qty:N0} of \"{TitleForRecord(recordId)}\" off the table at {stop.DisplayName}.");
		message = $"Sold {qty:N0} of \"{TitleForRecord(recordId)}\" at the table, cash in hand ({TaskTime(minutes)}).";
		Changed?.Invoke();
		return true;
	}

	/// <summary>
	/// Directive §6: a one-stop is "locked as a customer until inbound demand exists" -- this is that
	/// unlock. Only makes sense once GenerateInboundCalls has actually rung this counter
	/// (InboundCallReason.OneStopTest); the visit itself is a formality once called ("capacity is almost
	/// never the no" -- §5.2's logic, reused here), not a second roll on top of the call's own.
	/// </summary>
	public bool VisitOneStopWarehouse(string stopId, out string message) {
		message = null;
		if (Label == null) { message = "You don't have a label yet."; return false; }
		PlayerStop stop = GetStop(stopId);
		if (stop == null || stop.Kind != StopKind.OneStop) { message = "No such one-stop."; return false; }
		if (stop.CityId != CurrentCityId) { message = "You have to be in town for that."; return false; }
		if (stop.OneStopUnlocked) { message = $"Already doing business with {stop.DisplayName}."; return false; }
		InboundCall call = inboundCalls.FirstOrDefault(c => c.StopId == stop.StopId && c.Reason == InboundCallReason.OneStopTest);
		if (call == null) { message = $"{stop.DisplayName} doesn't know you yet -- wait for them to call."; return false; }
		if (!BusinessOpen(OneStopVisitMinutes, out message) || !RequireMinutes(OneStopVisitMinutes, out message)) return false;
		SpendMinutes(OneStopVisitMinutes);

		stop.OneStopUnlocked = true;
		string recordId = call.RecordId;
		TryFulfillCall(stop, recordId);
		inboundCalls.RemoveAll(c => c.StopId == stopId && c.Reason == InboundCallReason.OneStopTest);
		pendingRings.RemoveAll(r => r.Kind == RingKind.Account && r.StopId == stopId && r.Reason == InboundCallReason.OneStopTest);
		string referral = OneStopReferral(call.ReferringStopId);
		message = $"{RolodexDirectory.DealerName(stop)} opened a wholesale account at {stop.DisplayName} ({TaskTime(OneStopVisitMinutes)})."
			+ (referral == null ? "" : $" {referral} made the introduction.");
		Note($"{message} They will take a carton of \"{TitleForRecord(recordId)}\".");
		Changed?.Invoke();
		return true;
	}

	/// <summary>
	/// Directive §6: "you sell a carton; they scatter it to shops/ops you never meet." A flat wholesale
	/// sale of physical inventory, not a standing line into the regional store engine (that machinery is
	/// AI-side and out of scope -- §0). COD on the first carton ("if you're nobody"); once trusted, net
	/// terms via the same WholesaleReceivable ledger the house line already uses, so settlement pays it
	/// out automatically on schedule with no new plumbing.
	/// </summary>
	public bool SellCartonToOneStop(string stopId, string recordId, int quantity, out string message) {
		message = null;
		if (Label == null) { message = "You don't have a label yet."; return false; }
		PlayerStop stop = GetStop(stopId);
		if (stop == null || stop.Kind != StopKind.OneStop) { message = "No such one-stop."; return false; }
		if (!stop.OneStopUnlocked) { message = $"{stop.DisplayName} isn't taking calls yet."; return false; }
		if (stop.CityId != CurrentCityId) { message = "You have to be in town for that."; return false; }
		if (IsMasterOut(recordId)) { message = $"\"{TitleForRecord(recordId)}\" isn't yours to sell right now -- {OutReason(recordId)}."; return false; }
		PressStock stockOnHand = StockFor(recordId);
		if (stockOnHand == null || stockOnHand.Remaining <= 0) { message = "None of that pressed on hand -- order a run and let it come in first."; return false; }
		RecordRuntimeData rec = ReleasedRecords.FirstOrDefault(r => r.baseRecord.recordId == recordId);
		if (rec == null) { message = "Can't place that one."; return false; }
		if (CarryLeft <= 0) { message = CarryEmptyMessage(); return false; }
		if (!RequireErrand(stop.StopId, OneStopVisitMinutes, out message)) return false;
		int wants = OneStopWants(stop, recordId);
		SpendErrand(stop.StopId, OneStopVisitMinutes);
		if (wants <= 0) {
			message = OneStopHolds(stop, recordId) >= 1f
				? $"{stop.DisplayName} still has \"{TitleForRecord(recordId)}\" in the racks. Come back when it's moved."
				: $"{stop.DisplayName} passed on \"{TitleForRecord(recordId)}\". None of the accounts have asked for it.";
			Note(message);
			Changed?.Invoke();
			return false;
		}
		int offered = Mathf.Clamp(quantity, 1, Mathf.Min(Mathf.Min(OneStopCartonMaxQty, stockOnHand.Remaining), CarryLeft));
		int qty = Math.Min(offered, wants);
		NoteCarried(qty);
		NoteOneStopStock(stop, recordId, qty);

		// Same royalty/recoupment bookkeeping as a trunk sale (BookTrunkSale) -- only the unit price and
		// the cash-timing rule differ (wholesale, and COD-vs-receivable rather than present-vs-away).
		stockOnHand.Remaining -= qty;
		float gross = qty * OneStopUnitPrice;
		SimulatedArtist artist = ArtistManager.Instance?.GetArtist(rec.baseRecord.artistId);
		float accrued = qty * RoyaltyPerUnit(artist, Label.labelId);
		float recouped = artist != null ? Mathf.Min(RoyaltyAccounts.Unrecouped(artist, Label.labelId), accrued) : 0f;
		float royalty = accrued - recouped;
		if (artist != null) {
			RoyaltyAccounts.Adjust(artist, Label.labelId, -recouped);
			artist.totalRoyaltyEarnings += royalty;
		}
		float net = gross - royalty;
		OweProducerPoints(rec.baseRecord, gross);
		// Publishing directive Part II §II.0: the same two-sided disc a carton of trunk stock is, so both
		// compositions owe the mechanical here too (see BookSale for the full reasoning).
		float sideA = 0f, sideB = 0f;
		if (rec.baseRecord.format == ReleaseFormat.Single) {
			sideA = MechanicalRoyaltyService.ChargeSide(
				rec.baseRecord.publishingControl, rec.baseRecord.publishingControllerLabelId,
				rec.baseRecord.publishingControllerArtistId, artist, Label, qty,
				id => CompetitorManager.Instance?.GetLabel(id), id => ArtistManager.Instance?.GetArtist(id),
				MechanicalRoyaltyService.LabelCutInShare(rec.baseRecord, Label), MechanicalRoyaltyService.OutsiderCutInShare(rec.baseRecord), PlayerDesk.MechanicalShare(rec.baseRecord, false));
			if (!string.IsNullOrEmpty(rec.baseRecord.bSideSongId)) {
				sideB = MechanicalRoyaltyService.ChargeSide(
					rec.baseRecord.bSidePublishingControl, rec.baseRecord.bSidePublishingControllerLabelId,
					rec.baseRecord.bSidePublishingControllerArtistId, artist, Label, qty,
					id => CompetitorManager.Instance?.GetLabel(id), id => ArtistManager.Instance?.GetArtist(id), share: PlayerDesk.MechanicalShare(rec.baseRecord, true));
			}
			net -= sideA + sideB;
			weeklyMechanicalRoyalty += sideA + sideB;
		}
		rec.lifetimeLabelNet += net;
		float paper = net + OweSale(rec.baseRecord, artist?.artistId, royalty, sideA, sideB);
		// Scattered to shops/ops the player never meets, but it charts the same -- reuse the trunk's own
		// chart-injection accumulator (TakeWeeklyTrunkUnits) rather than the AI-side regional store engine
		// (out of scope, §0). Gross/royalty/units book as earned this week either way; only the cash timing
		// differs below, mirrored on weeklyTrunkHeld's existing "earned but not yet banked" role.
		weeklyTrunkUnits.TryGetValue(recordId, out int runningUnits);
		weeklyTrunkUnits[recordId] = runningUnits + qty;
		CountRegionalTrunkSale(recordId, stop, qty);
		weeklyTrunkUnitsSold += qty;
		weeklyTrunkGross += gross;
		weeklyTrunkRoyalty += royalty;

		bool cod = !OneStopOnTerms(stop);
		if (cod) {
			Label.cashReserves += paper;
			Label.monthlyRevenue += paper;
		} else {
			int dueWeek = (ChartManager.Instance?.GetCurrentChartWeek() ?? 0) + OneStopPaymentTermWeeks;
			Label.wholesaleReceivables.Add(new WholesaleReceivable(dueWeek, $"onestop_{stop.StopId}", paper));
			Label.outstandingWholesaleReceivables += paper;
			weeklyTrunkHeld += paper; // not yet banked -- the one-stop mails its check at dueWeek
		}
		stop.OneStopTrusted = true;
		oneStopKnownRecordIds.Add(recordId); // §9's master-deal gate: "a one-stop knows the title"

		// Directive §4, R2: "still expected a return privilege on a record that died." The allowance is
		// locked in at sale time (same period behaviour the WholesaleReceivable line above already keeps
		// -- terms agreed at sale, not renegotiated later).
		int returnableUnits = Mathf.FloorToInt(qty * OneStopReturnAllowance(stop.StopId));
		if (returnableUnits > 0) {
			int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
			oneStopCartonSales.Add(new OneStopCartonSale {
				SaleId = Guid.NewGuid().ToString("N"), StopId = stop.StopId, RecordId = recordId,
				ArtistId = artist?.artistId, Quantity = qty, ReturnableUnits = returnableUnits,
				SoldWeek = week, ExpiresWeek = week + OneStopReturnWindowWeeks, WasCod = cod,
				GrossTotal = gross, RecoupedTotal = recouped, RoyaltyPaidTotal = royalty, MechanicalTotal = sideA + sideB,
			});
		}

		string callNote = TryFulfillCall(stop, recordId);
		pendingRings.RemoveAll(r => r.RepeatOrder && IsAccountRing(r, stopId, recordId));
		string termsNote = cod ? "COD" : $"net terms, due in {OneStopPaymentTermWeeks} weeks";
		Note($"Sold {qty:N0} of \"{TitleForRecord(recordId)}\" to {stop.DisplayName} ({termsNote}).");
		message = $"{stop.DisplayName} took {qty:N0} on {termsNote} ({TaskTime(OneStopVisitMinutes)}).{(qty < offered ? " That's all they can use for now." : "")}{callNote}";
		Changed?.Invoke();
		return true;
	}

	/// <summary>Pressed singles sitting in the office, ready to carry out to a town. (recordId, title, on hand).</summary>
	public IEnumerable<(string RecordId, string Title, int OnHand)> PressedSinglesOnHand() {
		foreach (var kv in inventory)
			if (kv.Value.Remaining > 0) yield return (kv.Key, TitleForRecord(kv.Key), kv.Value.Remaining);
	}

	/// <summary>This act's own pressed singles sitting in the office -- what they could buy in for
	/// cash (see <see cref="ArtistBuyIn"/>). Only records enough on hand to actually make a buy-in
	/// (§3.3's 50-100 floor) are worth showing.</summary>
	public IEnumerable<(string RecordId, string Title, int OnHand)> BuyInEligibleFor(SimulatedArtist artist) {
		if (artist == null) yield break;
		foreach (var kv in inventory) {
			if (kv.Value.Remaining < ArtistBuyInMin) continue;
			RecordRuntimeData rec = ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == kv.Key);
			if (rec == null || rec.baseRecord.artistId != artist.artistId) continue;
			yield return (kv.Key, TitleForRecord(kv.Key), kv.Value.Remaining);
		}
	}

	/// <summary>Every act on the roster with a buy-in-eligible single on hand -- the DISTRIBUTION-window
	/// version of <see cref="BuyInEligibleFor"/>, spanning the whole roster instead of one act's dossier.</summary>
	public IEnumerable<(SimulatedArtist Artist, string RecordId, string Title, int OnHand)> BuyInEligible() {
		foreach (SimulatedArtist artist in Roster)
			foreach ((string recordId, string title, int onHand) in BuyInEligibleFor(artist))
				yield return (artist, recordId, title, onHand);
	}

	/// <summary>
	/// An act buys a run of its own single outright at a wholesale-grade discount, cash to the label
	/// right now (directive §3.3: "a one-stop with legs"). No stop, no consignment, no chart credit --
	/// there's nowhere to attribute the sale to, since the act moves these on its own -- and no royalty
	/// on units it bought itself; the discount is the trade the act gets instead.
	/// </summary>
	public bool ArtistBuyIn(SimulatedArtist artist, string recordId, int quantity, out string message) {
		message = null;
		if (Label == null) { message = "You don't have a label yet."; return false; }
		if (!RequireHome(out message)) return false;
		if (artist == null || !Roster.Contains(artist)) { message = "Not one of your acts."; return false; }
		RecordRuntimeData rec = string.IsNullOrEmpty(recordId) ? null
			: ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId);
		if (rec == null || rec.baseRecord.artistId != artist.artistId) { message = $"That single isn't {artist.stageName}'s."; return false; }
		if (IsMasterOut(recordId)) { message = $"\"{TitleForRecord(recordId)}\" isn't yours to sell right now -- {OutReason(recordId)}."; return false; }
		PressStock stock = StockFor(recordId);
		if (stock == null || stock.Remaining < ArtistBuyInMin) {
			message = $"Not enough of \"{TitleForRecord(recordId)}\" on hand -- {artist.stageName} won't bother for under {ArtistBuyInMin}.";
			return false;
		}
		if (!RequireMinutes(ArtistBuyInMinutes, out message)) return false;

		int take = Mathf.Clamp(quantity, ArtistBuyInMin, Mathf.Min(ArtistBuyInMax, stock.Remaining));
		SpendMinutes(ArtistBuyInMinutes);
		stock.Remaining -= take;
		float net = take * ArtistBuyInPrice;
		OweProducerPoints(rec.baseRecord, net);
		// Directive §5.1: these are copies sold, same as any other channel -- the publisher is owed its
		// 2c-per-side mechanical on them exactly as it is on a trunk or carton sale (see BookSale).
		float sideA = 0f, sideB = 0f;
		if (rec.baseRecord.format == ReleaseFormat.Single) {
			sideA = MechanicalRoyaltyService.ChargeSide(
				rec.baseRecord.publishingControl, rec.baseRecord.publishingControllerLabelId,
				rec.baseRecord.publishingControllerArtistId, artist, Label, take,
				id => CompetitorManager.Instance?.GetLabel(id), id => ArtistManager.Instance?.GetArtist(id),
				MechanicalRoyaltyService.LabelCutInShare(rec.baseRecord, Label), MechanicalRoyaltyService.OutsiderCutInShare(rec.baseRecord), PlayerDesk.MechanicalShare(rec.baseRecord, false));
			if (!string.IsNullOrEmpty(rec.baseRecord.bSideSongId)) {
				sideB = MechanicalRoyaltyService.ChargeSide(
					rec.baseRecord.bSidePublishingControl, rec.baseRecord.bSidePublishingControllerLabelId,
					rec.baseRecord.bSidePublishingControllerArtistId, artist, Label, take,
					id => CompetitorManager.Instance?.GetLabel(id), id => ArtistManager.Instance?.GetArtist(id), share: PlayerDesk.MechanicalShare(rec.baseRecord, true));
			}
			net -= sideA + sideB;
			weeklyMechanicalRoyalty += sideA + sideB;
		}
		net += OweSale(rec.baseRecord, artist?.artistId, 0f, sideA, sideB);
		Label.cashReserves += net;
		Label.monthlyRevenue += net;

		Note($"{artist.stageName} bought {take:N0} of \"{TitleForRecord(recordId)}\" outright, cash -- ${net:N0}.");
		message = $"{artist.stageName} takes {take:N0} of \"{TitleForRecord(recordId)}\" for ${net:N0} cash.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>Stock on hand at each named stop, for the DISTRIBUTION readout.</summary>
	public IEnumerable<(string CityName, string StopName, string Title, int Remaining)> StopStock(bool reported = false) {
		foreach (PlayerStop stop in EnsureStops().Values)
			foreach (var (recordId, remaining) in reported
				? ReportedCounterStock(stop).Select(pair => (pair.Key, pair.Value.Remaining))
				: stop.OnHand.Select(pair => (pair.Key, pair.Value.Remaining)))
				if (remaining > 0) yield return (CityName(stop.CityId), stop.DisplayName, TitleForRecord(recordId), remaining);
	}

	/// <summary>One record's sell-through for its catalog card: copies on shop shelves, copies sold (settled weeks plus
	/// this week's trunk units), and roughly what the shops holding it owe. A stop's balance is not kept per record, so
	/// it is shared out by each record's placed copies there.</summary>
	public (int OnShelves, int Sold, float Owed) RecordSellThrough(string recordId) {
		int shelves = 0; float owed = 0f;
		foreach (PlayerStop stop in EnsureStops().Values) {
			var stock = ReportedCounterStock(stop);
			var lot = stock.FirstOrDefault(pair => pair.Key == recordId).Value;
			shelves += Math.Max(0, lot.Remaining);
			float balance = ReportedCounterBalance(stop);
			if (balance > 0f && lot.Placed > 0)
				owed += balance * lot.Placed / stock.Sum(pair => Math.Max(0, pair.Value.Placed));
		}
		RecordRuntimeData rec = ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId);
		return (shelves, (rec?.totalUnitsSold ?? 0) + PendingTrunkUnits(recordId), owed);
	}

	// ========================================================================
	// INBOUND DEMAND -- "they called me" (directive §4). Today, trunk is 100% player-push; this is the
	// seam that lets a title with real local demand pull the player back to a shelf instead of dying at
	// "a little bit on the radio, then nothing." Every signal below reads RecordRuntimeData.regionalData
	// (the same state the AI's regional-breakout math already uses) or the player's own stop roster --
	// never a parallel buzz meter (§4.1).
	// ========================================================================

	/// <summary>Pending calls for the OFFICE readout, soonest-to-expire first.</summary>
	public IEnumerable<(InboundCall Call, string StopName, string CityName, string Title, int ExpiresInWeeks)> PendingCalls() {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		foreach (InboundCall call in inboundCalls.OrderBy(c => c.ExpiresWeek)) {
			PlayerStop stop = GetStop(call.StopId);
			if (stop == null) continue;
			yield return (call, stop.DisplayName, CityName(stop.CityId), TitleForRecord(call.RecordId), Mathf.Max(0, call.ExpiresWeek - week));
		}
	}

	/// <summary>Whether the given stop has an open call for that single -- lets the DISTRIBUTION stop
	/// rows flag "they called" so the player doesn't have to cross-reference the office list by hand.</summary>
	public bool HasOpenCall(string stopId, string recordId) =>
		inboundCalls.Any(c => c.StopId == stopId && c.RecordId == recordId);

	/// <summary>What a stop has said it will hold back for a pressing still at the plant ("holds 12 of
	/// \"Title\" for the pressing"), or null. The row shows the quantity so the pre-order is a number the player
	/// can plan the run around, not just a phone icon.</summary>
	public string PreOrderNote(string stopId) {
		List<InboundCall> held = inboundCalls.Where(c => c.StopId == stopId && c.Reason == InboundCallReason.PreOrder).ToList();
		if (held.Count == 0) return null;
		return string.Join(", ", held.Select(c => $"holds {c.RequestedQty:N0} of \"{TitleForRecord(c.RecordId)}\" for the pressing"));
	}

	/// <summary>Runs at most once per chart week (from OnDayStarted): expires anything overdue, then
	/// rolls for a fresh batch. A week boundary, not a daily one -- InboundCalls are lower-frequency,
	/// office-readout events, not another daily-tick system layered on top of the trunk.</summary>
	private void CheckWeeklyInboundCalls() {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		if (week == lastCallGenWeek) return;
		lastCallGenWeek = week;
		NoteRegionSales();
		ExpireInboundCalls(week);
		PruneMissedRings();
		// Not a call: this is the player reading his own regional numbers and the trades, not something he has to be
		// sitting by the phone to catch (PlayerDesk.Phone).
		CheckWeeklyBreakoutNotices();
		GenerateInboundCalls(week);
		CheckOneStopReorders(week);
		MaybeUnlockRunnerFromCalls(week);
	}

	/// <summary>
	/// Tells the player when a record has proven itself somewhere he isn't covered. This is the whole
	/// missing half of the distribution loop: a wholesale house takes a line on regional-breakout evidence
	/// (CompetitorManager.RegionalBreakoutDealThreshold), a P&amp;D house reads the same evidence, and
	/// ChartManager.RestockHotRecords refuses to restock a player record in any region the label doesn't
	/// cover -- so proof in an uncovered region is the difference between a record that sells nationally
	/// and one whose entire demand becomes backorder. None of that was visible from the desk. A record
	/// could clear the bar in all seven markets and the only trace was a colour on the DISTRIBUTION tab
	/// the player had no reason to go look at.
	///
	/// This does NOT make houses come to the player: a P&amp;D deal takes masters, and
	/// CompetitorManager.TryGenerateDistributionOffer excludes player labels on purpose ("player front
	/// door only" -- the player walks in, nobody walks in on them). What was missing was the player
	/// KNOWING the door was open. The verbs are unchanged; they just stop being invisible.
	/// </summary>
	private void CheckWeeklyBreakoutNotices() {
		if (Label == null || CompetitorManager.Instance == null) return;
		var cm = CompetitorManager.Instance;
		float bar = cm.RegionalBreakoutDealThreshold;
		// The paper only promises what the doors will say: "a house would take the line" is the wholesale gate's own
		// proof (HasProvenBreakoutIn, what TAKE THE MEETING reads), and "a P&D house would hear this out" is the pitch's
		// own readiness check. Below those bars the record is news, not an open door, and the line says what the
		// door is waiting for. (Playtest 2026-11-04: the paper fired on the running .20 peak while both doors refused.)
		bool dealReady = cm.PlayerDealReadiness(Label, out _);

		foreach (RecordRuntimeData rec in ReleasedRecords) {
			if (rec?.baseRecord == null || rec.regionalData == null) continue;
			string recordId = rec.baseRecord.recordId;
			string title = TitleForRecord(recordId);
			var heardOnly = new List<string>();
			int heardUncovered = 0;

			foreach (var pair in rec.regionalData) {
				string regionId = pair.Key;
				if ((pair.Value?.peakBreakoutScore ?? 0f) < bar) continue;
				if (Label.HasDistributionInRegion(regionId)) continue; // already selling there through a line or a deal
				heardUncovered++;
				string regionName = ChartManager.Instance?.GetRegionById(regionId)?.regionName ?? regionId;
				if (!cm.HasProvenBreakoutIn(Label, regionId)) {
					if (breakoutNoticesShown.Add($"{recordId}|{regionId}|heard")) heardOnly.Add(regionName);
					continue;
				}
				if (!breakoutNoticesShown.Add($"{recordId}|{regionId}")) continue;
				// Point at a door that's actually open. A market with no house with room is still news --
				// it's what a P&D pitch is built on -- but it isn't a trip worth taking this week.
				bool houseHasRoom = cm.GetIndependentDistributorsInRegion(regionId)
					.Any(house => house.HasCapacity && !house.CarriesLabel(Label.labelId));
				Note(houseHasRoom
					? $"{regionName} has been buying \"{title}\" week after week -- a house would take the line there now. "
						+ $"(DISTRIBUTION, wholesale houses: {TaskTime(DistributionMinutes)} at the warehouse, once you're in a town there.)"
					: $"{regionName} has been buying \"{title}\" week after week, but no house there has room for another line right now.");
			}

			if (heardOnly.Count > 0)
				Note($"\"{title}\" is getting heard in {JoinRegions(heardOnly)} -- not proof yet. A wholesale house there wants "
					+ (WholesaleSpreadGate.Enabled ? $"about {WholesaleSpreadGate.SustainedTractionWeeks} straight weeks of it selling" : "it to break out")
					+ " before it'll take your line; until then a house goes on the record and your name.");

			// The national read. Demand in this many uncovered markets at once is the record outgrowing the trunk:
			// those markets turn it into backorder because nothing restocks a player record where the label has no
			// coverage. Whether a P&D house would sit down is the pitch's own check, not this count.
			if (Label.activeDeal != null) continue;
			bool hitNow = !RegionalHitDealGate.Enabled
				|| rec.regionalData.Values.Any(d => RegionalHitDealGate.IsRecent(d, rec.weeksSinceRelease));
			if (dealReady && hitNow && breakoutNoticesShown.Add($"{recordId}|PND")) {
				Note($"\"{title}\" is a regional hit right now -- a P&D house would hear this one out. "
					+ $"(DISTRIBUTION, P&D deal: {TaskTime(DistributionDealMinutes)} to make the rounds.)");
			} else if (!dealReady && heardUncovered >= NationalBreakoutRegionCount && breakoutNoticesShown.Add($"{recordId}|NATIONAL")) {
				Note($"\"{title}\" is being asked for in {heardUncovered} markets you don't cover -- that demand is sitting as "
					+ "backorder, not sales. A P&D house won't sit down on rumours, though: it wants one market where the record "
					+ "is a hit right now.");
			}
		}
	}

	private static string JoinRegions(IReadOnlyList<string> names) => names.Count switch {
		0 => "",
		1 => names[0],
		2 => $"{names[0]} and {names[1]}",
		_ => string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1],
	};

	/// <summary>Directive §7's other unlock path: "inbound calls in two cities the same week." Reads what
	/// GenerateInboundCalls just added rather than tracking a parallel counter.</summary>
	private void MaybeUnlockRunnerFromCalls(int week) {
		if (runnerUnlocked) return;
		int distinctCities = inboundCalls.Where(c => c.Week == week)
			.Select(c => GetStop(c.StopId)?.CityId).Where(id => id != null).Distinct(StringComparer.Ordinal).Count();
		if (distinctCities >= RunnerUnlockCallCities) UnlockRunner("Calls came in from two towns the same week");
	}

	/// <summary>Directive §4.2: "they fill it from someone else, or forget." An account you already know
	/// pays a relationship cost for going unanswered; a stranger shop just evaporates -- there was no
	/// relationship there to spend. A single miss is ordinary -- shops and ops call around, they don't
	/// expect you to jump every time -- so the first one barely registers. Missing the same account
	/// again and again is neglect, and the penalty escalates with the streak (MissedCallBasePenalty ×
	/// MissedCallStreak, capped at MissedCallMaxPenalty).</summary>
	private void ExpireInboundCalls(int week) {
		foreach (InboundCall call in inboundCalls.Where(c => c.ExpiresWeek <= week).ToList()) {
			ReleaseOfficeReservation(call);
			inboundCalls.Remove(call);
			PlayerStop stop = GetStop(call.StopId);
			if (stop == null) continue;
			if (stop.LastVisitWeek > 0) {
				ApplyNeglectToAccount(stop);
				Note($"{stop.DisplayName} in {CityName(stop.CityId)} gave up waiting on \"{TitleForRecord(call.RecordId)}\" -- filled it elsewhere.");
			}
		}
	}

	private static void ApplyNeglectToAccount(PlayerStop stop) {
		stop.MissedCallStreak++;
		float penalty = Mathf.Min(MissedCallBasePenalty * stop.MissedCallStreak, MissedCallMaxPenalty);
		stop.Relationship = Mathf.Max(0f, stop.Relationship - penalty);
	}

	/// <summary>Regions the office can plausibly hear from this week: home, next door to home, and next
	/// door to anywhere the player has already worked a stop. Mirrors the reach a driving label actually
	/// has (CanReach) -- a call from clear across the map with no road between here and there would read
	/// as noise, not a hook back into the map.</summary>
	private HashSet<string> CallEligibleRegions() {
		var regions = new HashSet<string>(StringComparer.Ordinal);
		if (Label == null) return regions;
		void AddWithNeighbors(string regionId) {
			if (string.IsNullOrEmpty(regionId) || !regions.Add(regionId)) return;
			foreach (string adjacent in DistanceModel.GetAdjacentRegions(regionId)) regions.Add(adjacent);
		}
		AddWithNeighbors(Label.homeRegion);
		foreach (PlayerStop stop in EnsureStops().Values)
			if (stop.LastVisitWeek > 0) AddWithNeighbors(DistanceModel.GetCityById(stop.CityId)?.parentRegionId);
		return regions;
	}

	/// <summary>
	/// Rolls this week's batch of "they called me." Two sources, matching the first two rungs of
	/// directive §4.2's priority order (the later rungs -- one-stop test carton, house courting -- hang
	/// off §5/§6, not yet built):
	///   1. SoldOut -- an account you already stocked ran thin while the region still shows real demand.
	///   2. Requests/StationAdded -- a shop you've never visited, only where regional awareness or
	///      airplay is real enough to make "a stranger called" plausible (the request loop).
	/// Nothing here reaches the office yet: each call is put on the line for an hour in the coming days (QueueRing), and
	/// only one he's there to answer becomes open demand. §4.3's missed-call pressure, with no answering service at all.
	/// </summary>
	private void GenerateInboundCalls(int week) {
		if (Label == null) return;

		HashSet<string> eligibleRegions = CallEligibleRegions();
		Dictionary<string, PlayerStop> allStops = EnsureStops();

		foreach (RecordRuntimeData rec in ReleasedRecords) {
			if (rec?.baseRecord == null) continue;
			string recordId = rec.baseRecord.recordId;
			int strangerCallsThisRecord = 0, strangerAllowance = StrangerCallAllowance(recordId);

			foreach (var pair in rec.regionalData) {
				string regionId = pair.Key;
				RegionalRecordData rd = pair.Value;
				if (rd == null || !eligibleRegions.Contains(regionId)) continue;

				List<PlayerStop> stopsHere = allStops.Values.Where(s =>
					string.Equals(DistanceModel.GetCityById(s.CityId)?.parentRegionId, regionId, StringComparison.Ordinal)).ToList();
				if (stopsHere.Count == 0) continue;

				bool demandReal = rd.awareness > 0.15f || rd.radioPlay > 0.10f || rd.unitsBackordered > 0;

				// 1. SoldOut -- known accounts, thin on hand, demand still there.
				foreach (PlayerStop stop in stopsHere) {
					if (stop.OnHand.TryGetValue(recordId, out ConsignmentLot lot)) QueueKnownReorder(stop, rec, lot, week);
				}

				// 2. The stranger shop -- never carried THIS title, real regional signal, the request loop.
				// "Never carried" rather than "never visited" so a stop that passed on this one COD (§3.3
				// addendum: a pass sticks) is exactly as reachable here as a true never-visited shop once
				// the record earns real evidence -- this call is the "potential success" that reopens it.
				if (strangerCallsThisRecord < strangerAllowance) {
					bool strangerSignal = rd.awareness >= StrangerAwarenessThreshold || rd.radioPlay >= StrangerRadioThreshold;
					if (strangerSignal) {
						// Venue excluded alongside OneStop: it keeps no OnHand history to be "untried" against,
						// so it would otherwise qualify on every pass and ring a call its own verb (WorkTheHopTable)
						// has no ledger to fulfill against -- the table is a walk-up, not a standing account.
						List<PlayerStop> strangers = stopsHere.Where(s =>
							s.Kind != StopKind.OneStop && s.Kind != StopKind.Venue && s.Kind != StopKind.Station
							&& IsUntriedAt(s, recordId) && !CallOnTheWay(s.StopId, recordId)).ToList();
						// Promo mechanic directive §6.1/§6.3: a live trade pick or breakout listing is the
						// loudest inbound generator in the game -- it multiplies this roll, never units directly.
						if (strangers.Count > 0 && GameRandom.Randf() < Mathf.Min(1f, StrangerCallChancePerWeek * TradeInboundCallMultiplier(recordId))) {
							PlayerStop pick = strangers[GameRandom.RandRange(0, strangers.Count - 1)];
							InboundCallReason reason = rd.radioPlay >= StrangerRadioThreshold ? InboundCallReason.StationAdded : InboundCallReason.Requests;
							QueueAccountRing(pick, recordId, SuggestedPlacement(pick, recordId), reason, week, consignment: true);
							strangerCallsThisRecord++;
						}
					}
				}

				// 3. OneStopTest (directive §6): "the natural unlock is an op or dealer they already serve
				// asking for the record." A one-stop grew up serving jukebox ops, so the trigger is a
				// known account in the one-stop's OWN CITY already carrying the title with a real
				// relationship, on top of the same regional demand signal the stranger call needs.
				if (demandReal) {
					foreach (PlayerStop oneStop in stopsHere.Where(s => s.Kind == StopKind.OneStop && !s.OneStopUnlocked)) {
						if (CallOnTheWay(oneStop.StopId, recordId)) continue;
						var referringStop = stopsHere.Where(s => s.CityId == oneStop.CityId && s.Kind != StopKind.OneStop
							&& s.Relationship >= OneStopServedRelationshipFloor
							&& s.OnHand.TryGetValue(recordId, out ConsignmentLot ownLot) && ownLot.Placed > 0)
							.OrderByDescending(s => s.Relationship).ThenBy(s => s.StopId, StringComparer.Ordinal).FirstOrDefault();
						if (referringStop == null || GameRandom.Randf() >= Mathf.Min(1f, StrangerCallChancePerWeek * TradeInboundCallMultiplier(recordId))) continue;
						QueueAccountRing(oneStop, recordId, OneStopCartonDefaultQty, InboundCallReason.OneStopTest, week,
							consignment: false, referringStopId: referringStop.StopId);
					}
				}
			}
		}
	}

	/// <summary>Never carried this title -- covers both a true never-visited stop and one that passed on
	/// it COD (a pass sticks on <see cref="PlayerStop.PassedRecordIds"/> until a call like this clears it,
	/// per the §3.3 addendum), since neither has ever actually had it on the shelf.</summary>
	private static bool IsUntriedAt(PlayerStop stop, string recordId) =>
		!stop.OnHand.TryGetValue(recordId, out ConsignmentLot lot) || lot.Placed <= 0;

	private void AddCall(PlayerStop stop, string recordId, int qty, InboundCallReason reason, int week, bool consignment,
			int expiresWeek = 0, string referringStopId = null, bool repeatOrder = false) {
		stop.PassedRecordIds.Remove(recordId); // a call in is the "potential success" that reopens a pass
		inboundCalls.Add(new InboundCall {
			StopId = stop.StopId, RecordId = recordId, ReferringStopId = referringStopId, Week = week, RequestedQty = Mathf.Max(1, qty),
			Reason = reason, ExpiresWeek = expiresWeek > 0 ? expiresWeek : week + CallExpiryWeeks, ConsignmentTerms = consignment,
			RepeatOrder = repeatOrder
		});
		string reasonText = reason switch {
			InboundCallReason.SoldOut => "sold out and wants more",
			InboundCallReason.StationAdded => "it's on the air there and the counter's fielding requests",
			InboundCallReason.Requests => "getting asked for it at the counter",
			InboundCallReason.OneStopTest => "heard about it from an account they serve and want a look",
			InboundCallReason.PreOrder => "heard it's good and wants some held for when the pressing lands",
			_ => "wants in on it"
		};
		Note($"{stop.DisplayName} in {CityName(stop.CityId)} called -- {reasonText} on \"{TitleForRecord(recordId)}\".");
		FlagSkipStop($"{stop.DisplayName} called the office", EventType.IncomingCall, officeOnly: true);
	}

	/// <summary>The copies a stop asked to have held off an acetate, or 0 when it has no pre-order open.</summary>
	private int PreOrderQty(PlayerStop stop, string recordId) =>
		inboundCalls.FirstOrDefault(c => c.StopId == stop.StopId && c.RecordId == recordId && c.Reason == InboundCallReason.PreOrder)?.RequestedQty ?? 0;

	// What a counter plausibly pre-orders off one good radio ear: a dozen at most. The DJ himself never buys -- stations
	// were serviced free -- so the demand is the record shops and operators who hear him play it or hear him talk.
	private const int PreOrderShopMin = 6, PreOrderShopMax = 12;
	private const int PreOrderOpMin = 10, PreOrderOpMax = 20;
	private const float PreOrderHookBar = 0.72f;
	private const float PreOrderOperatorHookBar = 0.85f;

	/// <summary>A DJ who loved the acetate talks: up to two record stores in his market ask to be held a few
	/// copies, and on an outstanding hook one jukebox operator does too. They lapse two weeks after the
	/// vinyl is due, so the first revenue signal arrives while the plant is still working. Deterministic -- no
	/// RNG -- so it can't move the stream the trunk and the AI economy read.</summary>
	private int GeneratePreOrders(string recordId, RadioStation station, float hook) {
		string regionId = station.regionId;
		string stationCityId = DistanceModel.GetCityByName(station.cityName)?.cityId;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		int expires = PreOrderExpiryWeek(recordId, week);
		float strength = Mathf.Clamp((hook - PreOrderHookBar) / (1f - PreOrderHookBar), 0f, 1f);

		List<PlayerStop> inMarket = EnsureStops().Values.Where(s =>
			string.Equals(DistanceModel.GetCityById(s.CityId)?.parentRegionId, regionId, StringComparison.Ordinal)
			&& IsUntriedAt(s, recordId) && !CallOnTheWay(s.StopId, recordId))
			// His own town hears him first; the rest of the market is the tie-break.
			.OrderBy(s => string.Equals(s.CityId, stationCityId, StringComparison.Ordinal) ? 0 : 1)
			.ThenBy(s => StableNegotiationUnit(Label?.labelId ?? "", s.StopId + "|" + recordId, 7)).ToList();

		int made = 0;
		foreach (PlayerStop shop in inMarket.Where(s => s.Kind == StopKind.Shop).Take(2)) {
			QueueAccountRing(shop, recordId, PreOrderShopMin + Mathf.RoundToInt(strength * (PreOrderShopMax - PreOrderShopMin)),
				InboundCallReason.PreOrder, week, consignment: false, expiresWeek: expires);
			made++;
		}
		if (hook >= PreOrderOperatorHookBar) {
			PlayerStop op = inMarket.FirstOrDefault(s => s.Kind == StopKind.Op);
			if (op != null) {
				QueueAccountRing(op, recordId, PreOrderOpMin + Mathf.RoundToInt(strength * (PreOrderOpMax - PreOrderOpMin)),
					InboundCallReason.PreOrder, week, consignment: false, expiresWeek: expires);
				made++;
			}
		}
		return made;
	}

	/// <summary>Answering a call is the highest-trust relationship tick in the game (directive §4.2) --
	/// called from PitchAtStop/ConsignAtStop/ServiceStop whenever the stop being worked has an open call
	/// for that single, on top of that verb's own relationship gain.</summary>
	private string TryFulfillCall(PlayerStop stop, string recordId, bool runnerVisit = false) {
		InboundCall call = inboundCalls.FirstOrDefault(c => c.StopId == stop.StopId && c.RecordId == recordId);
		if (call == null || call.ReservedCopies > 0 || call.DispatchedCopies > 0) return null;
		inboundCalls.Remove(call);
		TouchStop(stop, 0.06f, runnerVisit);
		return " You got there before they gave up waiting.";
	}

	// ========================================================================
	// PEOPLE -- contractors first, payroll later (directive §7). A commission trunk runner covers a
	// route of the player's own named stops off his own carton, at a worse starting conversion that
	// improves the more he services an account, paid only out of what he actually collects (no weekly
	// nut). A project promo man is a short, city-scoped, record-specific radio push that sells no units
	// -- it reuses the existing PayolaLedger/IndiePromoter machinery (already player-facing, and already
	// carrying the scandal/detection risk model §7 asks for) rather than inventing a second one.
	// ========================================================================

	public bool RunnerUnlocked => runnerUnlocked;
	public bool HasRunner => runner != null;
	/// <summary>The hired runner's live state, or null -- exposed directly for the same reason PlayerStop
	/// is (see StopsInCity): SaveLoadRoundTripRunner hand-mutates it to prove CaptureState/RestoreState
	/// round-trip his carton/route/familiarity, the same way it already does for stop state.</summary>
	public PlayerRunner Runner => runner;
	public IReadOnlyCollection<string> RunnerRouteStopIds => runner?.RouteStopIds ?? (IReadOnlyCollection<string>)Array.Empty<string>();
	public string RunnerCartonRecordId => runner?.CartonRecordId;
	public int RunnerCartonRemaining => runner?.CartonRemaining ?? 0;
	public bool IsOnRunnerRoute(string stopId) => runner != null && runner.RouteStopIds.Contains(stopId);

	/// <summary>Test-only seam (mirrors TimeManager.DebugAdvanceWeek): satisfies the §7 unlock directly
	/// rather than making a probe grind out real reorders or a two-city call week. Optionally marks a city
	/// worked too, since AssignRunnerStop requires it and the probe never runs the trunk-selling verbs
	/// that would set it organically.</summary>
	public void DebugUnlockRunner(string alsoMarkCityWorked = null) {
		runnerUnlocked = true;
		if (!string.IsNullOrEmpty(alsoMarkCityWorked)) workedCities.Add(alsoMarkCityWorked);
	}

	/// <summary>Test-only seam: hand-constructs an outstanding plant credit, bypassing the real
	/// open-call-backlog eligibility gate (RequestPlantCredit) -- lets a probe prove PlantCredit
	/// round-trips through CaptureState/RestoreState without grinding out a real backlog first.</summary>
	public void DebugSetPlantCredit(PlantCredit credit) => plantCredit = credit;

	/// <summary>Test-only seams for directive §9: mark a title's one-stop exposure directly rather than
	/// releasing a real record and running it through SellCartonToOneStop, and stage an unsigned offer
	/// on the desk without grinding out real regional-breakout evidence first -- same spirit as
	/// DebugSetPlantCredit above.</summary>
	public void DebugMarkOneStopKnown(string recordId) => oneStopKnownRecordIds.Add(recordId);
	public void DebugSetMasterSold(string recordId) => soldMasterRecordIds.Add(recordId);
	public void DebugSetMasterLeased(string recordId, int expiryWeek) => leasedMasterExpiryWeek[recordId] = expiryWeek;
	public void DebugSetPendingDistributionOffer(DistributionDeal offer) => PutDistributionOfferOnDesk(offer);

	/// <summary>Test-only seams for the promo mechanic directive's persisted state (§3.1 promo stock,
	/// §3.2 servicing, §6.1 submissions, §6.2 ads, §7.1 who-reports knowledge). Same spirit as
	/// DebugSetPlantCredit: staging these directly beats pressing a real run, driving a real route and
	/// waiting out a real review-desk resolution just to prove they survive save/load. §14's
	/// verification 2 is specifically that RebuildRadioForLoad doesn't wipe them.</summary>
	public void DebugSetPressStock(string recordId, int remaining, int promoRemaining, int totalPressed, float totalSpent) =>
		inventory[recordId] = new PressStock {
			Remaining = remaining, PromoRemaining = promoRemaining, TotalPressed = totalPressed, TotalSpent = totalSpent
		};
	public void DebugServiceStation(string recordId, string stationId, float conviction, ServicingSource source) =>
		ServiceStation(recordId, stationId, conviction, source);
	public void DebugAddTradeSubmission(TradeSubmission submission) => tradeSubmissions.Add(submission);
	public void DebugAddTradeAd(TradeAd ad) => tradeAds.Add(ad);
	public void DebugLearnWhoReports(string stopId) {
		PlayerStop stop = GetStop(stopId);
		if (stop != null) knownReportingStopIds.Add(stop.StopId);
	}

	/// <summary>A reorder at a standing account, toward "persistent reorders in one city" (directive §7).
	/// Called from ServiceStop -- the restock verb IS a reorder.</summary>
	private void NoteReorder(string cityId) {
		if (runnerUnlocked || string.IsNullOrEmpty(cityId)) return;
		serviceReorderCountByCity.TryGetValue(cityId, out int count);
		count++;
		serviceReorderCountByCity[cityId] = count;
		if (count >= RunnerUnlockReorderCount) UnlockRunner($"{CityName(cityId)} keeps calling you back to restock");
	}

	private void UnlockRunner(string reason) {
		if (runnerUnlocked) return;
		runnerUnlocked = true;
		Note($"You could use a hand covering your accounts -- {reason}. A commission runner is worth a look.");
		Changed?.Invoke();
	}

	public bool HireRunner(out string message) {
		message = null;
		if (Label == null) { message = "You don't have a label yet."; return false; }
		if (!runnerUnlocked) { message = "Nobody's looking to run your route yet -- keep servicing accounts, or let demand ring in from two towns the same week."; return false; }
		if (runner != null) { message = "You've already got a runner."; return false; }
		runner = new PlayerRunner();
		Note("Took on a commission runner -- no salary, just a cut of what he brings back.");
		message = "Runner hired -- give him a route and a carton to work it.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>Adds or drops one stop from the runner's route. Restricted to towns the player has
	/// personally opened (workedCities) -- he covers ground you've already broken into, never a way to
	/// open a fresh market without setting foot in it.</summary>
	public bool AssignRunnerStop(string stopId, bool onRoute, out string message) {
		message = null;
		if (runner == null) { message = "No runner to send."; return false; }
		PlayerStop stop = GetStop(stopId);
		if (stop == null || stop.Kind == StopKind.OneStop || stop.Kind == StopKind.Venue || stop.Kind == StopKind.Station) { message = "Not an account he can work."; return false; }
		if (onRoute) {
			if (!workedCities.Contains(stop.CityId)) { message = $"You haven't opened {CityName(stop.CityId)} yourself yet -- work it first."; return false; }
			runner.RouteStopIds.Add(stopId);
			message = $"{stop.DisplayName} added to his route.";
		} else {
			runner.RouteStopIds.Remove(stopId);
			message = $"{stop.DisplayName} taken off his route.";
		}
		Changed?.Invoke();
		return true;
	}

	/// <summary>The account kinds a runner can carry stock to: record shops and jukebox operators. One-stops,
	/// venues and radio stations are the player's own conversations.</summary>
	public static bool RunnerCanWork(StopKind kind) => kind == StopKind.Shop || kind == StopKind.Op;

	/// <summary>Every account the runner is allowed to cover: shops and operators in towns the player has
	/// personally opened, in the same kind-then-name order the day-sheet uses.</summary>
	public IEnumerable<PlayerStop> RunnerEligibleStops() =>
		workedCities.OrderBy(cityId => CityName(cityId), StringComparer.Ordinal)
			.SelectMany(StopsInCity).Where(stop => RunnerCanWork(stop.Kind));

	/// <summary>How well he knows one account, 0-1 (his own curve, not the player's relationship).</summary>
	public float RunnerFamiliarityAt(string stopId) =>
		runner != null && runner.Familiarity.TryGetValue(stopId, out float familiarity) ? familiarity : 0f;

	/// <summary>Adds or drops a whole list of accounts in one action -- a town's worth, or every account he
	/// may cover. Same rules as <see cref="AssignRunnerStop"/> per stop (shops and operators only, in towns
	/// the player has opened), but it books one summary note and one refresh instead of one per account.</summary>
	public bool SetRunnerRoute(IEnumerable<string> stopIds, bool onRoute, out string message) {
		message = null;
		if (runner == null) { message = "No runner to send."; return false; }
		int changed = 0, already = 0, blocked = 0;
		var towns = new HashSet<string>(StringComparer.Ordinal);
		foreach (string stopId in stopIds.ToList()) {
			PlayerStop stop = GetStop(stopId);
			if (stop == null || !RunnerCanWork(stop.Kind) || (onRoute && !workedCities.Contains(stop.CityId))) { blocked++; continue; }
			if (runner.RouteStopIds.Contains(stopId) == onRoute) { already++; continue; }
			if (onRoute) runner.RouteStopIds.Add(stopId); else runner.RouteStopIds.Remove(stopId);
			towns.Add(stop.CityId);
			changed++;
		}
		if (changed == 0) {
			message = blocked > 0 ? "He can only cover shops and jukebox operators in towns you've opened yourself."
				: onRoute ? "Every one of those accounts is already on his route." : "None of those accounts were on his route.";
			return blocked == 0;
		}
		string where = towns.Count == 1 ? CityName(towns.First()) : $"{towns.Count} towns";
		message = onRoute
			? $"{changed:N0} {(changed == 1 ? "account" : "accounts")} in {where} added to his route."
			: $"{changed:N0} {(changed == 1 ? "account" : "accounts")} in {where} taken off his route.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Hands the runner a carton out of office inventory. He carries one single's worth at a
	/// time -- let him sell through before switching titles.</summary>
	public bool HandCartonToRunner(string recordId, int quantity, out string message) {
		message = null;
		if (Label == null) { message = "You don't have a label yet."; return false; }
		if (runner == null) { message = "No runner to hand stock to."; return false; }
		if (runner.CartonRemaining > 0 && runner.CartonRecordId != recordId) {
			message = $"He's still carrying \"{TitleForRecord(runner.CartonRecordId)}\" -- let him sell through first.";
			return false;
		}
		if (!RequireHome(out message)) return false;
		PressStock stock = StockFor(recordId);
		if (stock == null || stock.Remaining <= 0) { message = "Nothing pressed on hand to give him."; return false; }
		if (!RequireMinutes(RunnerHandoffMinutes, out message)) return false;

		int take = Mathf.Clamp(quantity, 1, stock.Remaining);
		SpendMinutes(RunnerHandoffMinutes);
		stock.Remaining -= take;
		runner.CartonRecordId = recordId;
		runner.CartonRemaining += take;
		Note($"Handed the runner {take:N0} of \"{TitleForRecord(recordId)}\" to work his route.");
		message = $"He's carrying {runner.CartonRemaining:N0} of \"{TitleForRecord(recordId)}\" now.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>Takes back whatever the runner hasn't placed, so he can carry something else.</summary>
	public bool TakeCartonFromRunner(out string message) {
		message = null;
		if (runner is not { CartonRemaining: > 0 }) { message = "He isn't carrying anything."; return false; }
		if (!RequireHome(out message)) return false;
		if (!RequireMinutes(RunnerHandoffMinutes, out message)) return false;
		SpendMinutes(RunnerHandoffMinutes);
		int copies = runner.CartonRemaining;
		string recordId = runner.CartonRecordId;
		runner.CartonRemaining = 0;
		runner.CartonRecordId = null;
		if (copies <= 0) { message = "He has nothing left to give back."; Changed?.Invoke(); return true; }
		ReturnToOfficeStock(recordId, copies);
		message = $"Took back {copies:N0} of \"{TitleForRecord(recordId)}\" from the runner.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Runs at most once per chart week (from OnDayStarted): the runner works every stop on his
	/// route off his own carton -- the same sell/consign/service shape the player's own verbs use
	/// (SuggestedPlacement, TryFulfillCall), just his own worse-starting acceptance curve (Familiarity,
	/// never stop.Relationship) that improves the more he services an account. Costs no player hours --
	/// that is the whole point of him. If his carton runs dry, nothing happens until he's handed more --
	/// "fire him by not handing him stock" (directive §7), no separate dismissal action needed.</summary>
	private void CheckWeeklyRunner() {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		if (week == lastRunnerTickWeek) return;
		lastRunnerTickWeek = week;
		if (runner == null || runner.CartonRemaining <= 0 || string.IsNullOrEmpty(runner.CartonRecordId)) return;

		string recordId = runner.CartonRecordId;
		// A master sold before the buyer started taking the runner's carton too.
		if (MasterGone(recordId)) { runner.CartonRemaining = 0; runner.CartonRecordId = null; return; }
		if (RecordStopped(recordId)) return;
		Dictionary<string, PlayerStop> allStops = EnsureStops();
		foreach (string stopId in runner.RouteStopIds.ToList()) {
			if (runner.CartonRemaining <= 0) break;
			if (!allStops.TryGetValue(stopId, out PlayerStop stop)) continue;
			if (HasShipmentCommitment(stopId, recordId)) continue;

			runner.Familiarity.TryGetValue(stopId, out float familiarity);
			bool untried = IsUntriedAt(stop, recordId);
			if (untried) {
				float acceptChance = Mathf.Clamp((RunnerAcceptBase + familiarity * RunnerAcceptSlope) * ShopCustomerFit(stop, recordId), 0.08f, 0.9f);
				if (GameRandom.Randf() > acceptChance) {
					stop.PassedRecordIds.Add(recordId);
					if (stop.Kind != StopKind.Shop)
						Note($"Your runner struck out with {stop.DisplayName} in {CityName(stop.CityId)} on \"{TitleForRecord(recordId)}\".");
					continue;
				}
			}

			int target = Mathf.Max(1, SuggestedPlacement(stop, recordId));
			ConsignmentLot lot = LotFor(stop, recordId);
			// A cold account only takes what a worse-conversion cold call earns; a familiar one gets the
			// same real target the player's own Service verb would top it up to.
			int cap = untried ? Mathf.Max(1, Mathf.RoundToInt(target * Mathf.Lerp(0.3f, 1f, familiarity))) : target;
			int place = Mathf.Clamp(cap - lot.Remaining, 0, runner.CartonRemaining);
			if (place <= 0) { TryFulfillCall(stop, recordId, runnerVisit: true); continue; }

			runner.CartonRemaining -= place;
			lot.Remaining += place;
			lot.Placed = Mathf.Max(lot.Placed, lot.Remaining);
			if (untried) lot.DaysSinceRestock = 0;
			RestockedBeforeRepeatRing(stop, recordId, lot);
			lot.RunnerSourced = true;
			TouchStop(stop, RunnerRelationshipGain, runnerVisit: true);
			runner.Familiarity[stopId] = Mathf.Clamp(familiarity + RunnerFamiliarityGain, 0f, 1f);
			string callNote = TryFulfillCall(stop, recordId, runnerVisit: true);
			if (stop.Kind != StopKind.Shop)
				Note($"Your runner left {place:N0} of \"{TitleForRecord(recordId)}\" with {stop.DisplayName} in {CityName(stop.CityId)}.{callNote}");
		}
		Changed?.Invoke();
	}

	/// <summary>
	/// Directive §7: "$25-75 ... to work one city / a few stations for 1-2 weeks. Creates spins and
	/// rumors ... sells no units." Reuses the PayolaLedger's IndiePromoter path (already player-facing,
	/// already dormant -- nothing else ever registers a promoter) rather than a second risk model: an
	/// ephemeral promoter scoped to this one project, a handful of this region's reporter stations, a
	/// short duration, and the ledger's own scandal/detection math supplies the "risky" half for free.
	/// Restricted to towns the player has already opened -- proof is geographic (directive §1.3) even for
	/// a phone-arranged spend.
	/// </summary>
	public bool HireProjectPromo(string recordId, string cityId, ProjectPromoTier tier, out string message) {
		message = null;
		if (Label == null) { message = "You don't have a label yet."; return false; }
		if (string.IsNullOrEmpty(recordId)) { message = "Pick a record to work."; return false; }
		if (!workedCities.Contains(cityId)) { message = "You haven't opened that town yourself yet -- work it first."; return false; }
		MarketCity city = DistanceModel.GetCityById(cityId);
		MarketRegion region = city != null ? ChartManager.Instance?.GetRegionById(city.parentRegionId) : null;
		if (region == null) { message = "No market data for that town."; return false; }
		RecordRuntimeData rec = ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId);
		if (rec == null) { message = "That single isn't out yet."; return false; }
		if (PromoWeekTaken(recordId, cityId)) { message = "A promo man is already working that record there."; return false; }

		float cost = ProjectPromoCost(tier);
		if (Label.cashReserves < cost) { message = $"You're ${cost - Label.cashReserves:N0} short of the ${cost:N0} promo fee."; return false; }

		var reporters = (ChartManager.Instance?.ReporterStationsInRegion(region.regionId) ?? Array.Empty<RadioStation>())
			.Where(s => s != null).ToList();
		if (reporters.Count == 0) { message = $"No reporter stations in {region.regionName} to work."; return false; }
		if (!RequireMinutes(ProjectPromoMinutes, out message)) return false;

		int stationCount = Mathf.Min(ProjectPromoStationCount(tier), reporters.Count);
		string[] picks = reporters.OrderBy(_ => GameRandom.Randf()).Take(stationCount).Select(s => s.stationId).ToArray();

		SpendMinutes(ProjectPromoMinutes);
		Label.cashReserves -= cost;
		Label.monthlyExpenses += cost;

		// "Temperature from media.payolaSusceptibility" (directive §7) -- a more open market gets more
		// lift for the same fee; the era/station scandal-detection math (PayolaLedger.AdjudicateDetection)
		// already supplies the risk side untouched.
		float susceptibility = Mathf.Clamp(region.media?.payolaSusceptibility ?? 0.3f, 0f, 1f);
		float effectiveness = Mathf.Clamp(ProjectPromoTierEffectiveness(tier) * (0.6f + susceptibility * 0.8f), 0.1f, 0.9f);

		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		GameDate date = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		ChartManager.Instance?.PlaceProjectPromo(recordId, Label.labelId, picks, effectiveness,
			ProjectPromoDiscretion, ProjectPromoMobConnection, week, date.year, date.month, ProjectPromoWeeks, cost);
		Field.ProjectWeeks.Add(new(recordId, cityId, SceneDay + ProjectPromoWeeks * 7 - 1));
		BookConvictionSingleCost(recordId, cost);

		Note($"Put a promo man on \"{TitleForRecord(recordId)}\" in {region.regionName} for ${cost:N0} -- {Plural.Of(stationCount, "station")}, about {ProjectPromoWeeks} weeks.");
		message = $"Promo man working {region.regionName} for about {ProjectPromoWeeks} weeks (${cost:N0}).";
		Changed?.Invoke();
		return true;
	}

	// ========================================================================
	// ON THE ROAD -- where you physically are, and getting there
	// ========================================================================

	public string CurrentCityId => currentCityId ?? Label?.homeCityId;
	public MarketCity CurrentCity => DistanceModel.GetCityById(CurrentCityId);
	public bool AtHome => Label != null && (string.IsNullOrEmpty(currentCityId) || currentCityId == Label.homeCityId);

	/// <summary>You can drive between towns in the same region or ones next to it; farther is a wholesale job.</summary>
	private static bool CanReach(MarketCity from, MarketCity to) =>
		from != null && to != null && (to.parentRegionId == from.parentRegionId
			|| DistanceModel.GetAdjacentRegions(from.parentRegionId).Contains(to.parentRegionId));

	/// <summary>One-way drive cost between two towns: hours off real road miles, gas one way.</summary>
	public (int Hours, float Gas) DriveQuote(string fromCityId, string toCityId) {
		float miles = RoadMiles(fromCityId, toCityId);
		return (Mathf.Max(1, Mathf.RoundToInt(miles / DriveMph)), Mathf.Round(miles * GasPerMile));
	}

	/// <summary>Towns you could drive to from where you are now (your region + the ones next to it).</summary>
	public IEnumerable<MarketCity> ReachableCities() {
		MarketCity here = CurrentCity;
		if (here == null) yield break;
		foreach (MarketCity city in DistanceModel.GetCities())
			if (city.cityId != here.cityId && CanReach(here, city))
				yield return city;
	}

	/// <summary>Drives to a town. Costs the one-way time and gas; you're now physically there, so the
	/// office and studio are out of reach until you drive back. Must fit in the daylight you have left.</summary>
	public bool DriveTo(string cityId, out string message) => Travel(cityId, out message);

	/// <summary>Drives back to the home office from wherever you are.</summary>
	public bool DriveHome(out string message) {
		if (Label == null) { message = "You don't have a label yet."; return false; }
		if (AtHome) { message = "You're already at the office."; return false; }
		return Travel(Label.homeCityId, out message);
	}

	private bool Travel(string toCityId, out string message) {
		if (Label == null) { message = "You don't have a label yet."; return false; }
		MarketCity here = CurrentCity, dest = DistanceModel.GetCityById(toCityId);
		if (dest == null) { message = "No such town."; return false; }
		if (dest.cityId == CurrentCityId) { message = $"You're already in {dest.name}."; return false; }
		bool goingHome = dest.cityId == Label.homeCityId;
		if (InStudio && dest.cityId != pendingSession.Room?.CityId) { message = "Finish or abandon the studio date before driving anywhere else."; return false; }
		if (!goingHome && !CanReach(here, dest)) {
			message = $"{dest.name} is too far to drive to from {here?.name}. Go by way of a town in between.";
			return false;
		}
		TransportMode mode = ActiveMode;
		if (mode == TransportMode.Car) {
			AdvanceOfficeWork(OfficeNow);
			if (OwnersCarRefusal() is { } lent) { message = lent; return false; }
		}
		string refusal = TravelRefusal(CurrentCityId, dest.cityId, mode);
		if (refusal != null) { message = refusal; return false; }
		(int hours, float gas) = TravelQuote(CurrentCityId, dest.cityId, mode);
		TimeManager clock = TimeManager.Instance;
		if (mode == TransportMode.Bus && clock?.CanBoardBus != true) {
			message = $"The last bus leaves at {clock?.RegularWorkdayEndTime}. Catch it before then tomorrow.";
			return false;
		}
		int tomorrow = DriveTomorrowHours(hours);
		if (mode != TransportMode.Bus && tomorrow == 0 && clock?.CanAffordHours(hours, allowOvertime: true) != true) {
			message = hours > MaxTwoDayDriveHours ? $"{dest.name} is {hours}h away, more than two days at the wheel. Drive to a town on the way first."
				: $"Not enough daylight to make {dest.name} today ({hours}h) -- rest and start fresh.";
			return false;
		}
		// The drive home always goes, gas on the label's tab like the motel (cash may go negative; the
		// monthly solvency check still applies) -- otherwise a broke founder is stranded paying motel
		// nights into debt until the credit line closes the label. Outbound trips stay cash-gated.
		float need = gas + (tomorrow > 0 ? HotelNightly : 0f);
		if (!goingHome && Label.cashReserves < need) { message = $"You're ${need - Label.cashReserves:N0} short of the ${need:N0} {TravelCostWord(mode)}{(tomorrow > 0 ? " and a motel on the way" : "")}."; return false; }

		LeaveStudioTripFor(dest.cityId);
		if (mode == TransportMode.Bus) {
			onOvernightBus = true;
			try { clock.RideBus(hours); } finally { onOvernightBus = false; }
		} else Spend(hours - tomorrow);
		ChargeBusFatigue(mode, hours);
		if (gas > 0f) { Label.cashReserves -= gas; Label.monthlyExpenses += gas; }
		// A new trip out of town starts with empty hands; walking back through the office door ends it.
		if (lien != null && (goingHome || here?.cityId == Label.homeCityId)) lien.TripCopies = 0;
		if (tomorrow > 0) {
			// The night on the way is a night away from home whichever way he's driving; he isn't in either town.
			if (!goingHome) currentCityId = dest.cityId;
			roadNightTo = dest.name;
			try { clock.EndDay(); } finally { roadNightTo = null; }
			if (Label == null || IsGameOver) { message = "The trip ended on the road."; return true; }
			clock.RideBus(tomorrow);
		}
		currentCityId = dest.cityId;
		MarkAtTownStop(TownOffice);
		CollectAtCity(dest.cityId); // show up and the shops settle what they've been holding
		Note($"{TravelVerb(mode)} {dest.name} ({hours}h{(tomorrow > 0 ? " over two days" : "")}, ${gas:N0} {TravelCostWord(mode)}).");
		message = goingHome ? "Back at the office." : $"You're in {dest.name}.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>Office/studio work needs the office. On the road you can only scout, work the town, and drive.</summary>
	private bool RequireHome(out string message) {
		if (AtHome) { message = string.Empty; return true; }
		message = "You're on the road -- drive back to the office for that.";
		return false;
	}

	internal string TitleForRecord(string recordId) {
		Master master = masters.FirstOrDefault(m => m.Record?.recordId == recordId);
		if (master != null) return master.SongTitle;
		RecordRuntimeData released = ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId);
		return released?.baseRecord?.title ?? masterDeals.LastOrDefault(d => d.RecordId == recordId)?.Title ?? recordId;
	}

	/// <summary>
	/// Singles the player can order a pressing run for. A run is a physical 45 -- one disc, both sides
	/// together -- so this lists whole singles, never a lone side: scheduled releases (keyed to their
	/// A-side, both sides named) and records already in the market. Pressing a raw shelf master would
	/// mean pressing an A-side and a B-side as if they were two records, which is what they are not.
	/// </summary>
	public IEnumerable<(string RecordId, string Title, bool InMarket)> PressableSingles() {
		foreach (PlannedRelease release in planned)
			yield return (release.Master.Record.recordId,
				release.BSide != null ? $"{release.Master.SongTitle} b/w {release.BSide.SongTitle}" : release.Master.SongTitle,
				false);
		foreach (RecordRuntimeData record in ReleasedRecords)
			yield return (record.baseRecord.recordId, record.baseRecord.title, true);
	}

	public IReadOnlyList<MarketRegion> GetPlaceableMarkets() {
		if (Label == null || CompetitorManager.Instance == null || ChartManager.Instance == null)
			return Array.Empty<MarketRegion>();
		return ChartManager.Instance.GetAllRegions()
			.Where(region => !Label.HasDistributionInRegion(region.regionId) &&
				CompetitorManager.Instance.GetIndependentDistributorsInRegion(region.regionId)
					.Any(house => house.HasCapacity && !house.CarriesLabel(Label.labelId)))
			.ToList();
	}

	/// <summary>Whether the player has proven a real regional breakout in this market yet (directive
	/// §5.1) -- the same bar the AI's own independent-distribution path uses. A pitch below this comes
	/// back cold and can be turned down outright; at or above it, the house is courting you.</summary>
	public bool IsProvenInRegion(string regionId) =>
		Label != null && (CompetitorManager.Instance?.HasProvenBreakoutIn(Label, regionId) ?? false);

	/// <summary>Why no house in this market can be seen from here, or null: the pitch is made at the warehouse.</summary>
	public string LineVisitBlocked(string regionId) {
		if (CurrentCity?.parentRegionId == regionId) return null;
		string region = ChartManager.Instance?.GetRegionById(regionId)?.regionName ?? regionId;
		string town = DistanceModel.GetHubCityForRegion(regionId)?.name;
		return $"The houses in {region} do business in person. Go to {(town == null ? "a town there" : $"{town} or another town there")} first.";
	}

	/// <summary>
	/// Places the label's line with a wholesale house in one market. This is what makes a
	/// record physically available outside the player's home town. Gated on regional proof
	/// (directive §5.1): without it, this is a real pitch that can be turned down cold, or land on
	/// worse terms -- not an automatic yes.
	/// </summary>
	public bool PlaceLine(string regionId, out string message, bool convictionCounter = false, string recordId = null) {
		if (LineVisitBlocked(regionId) is { } away) { message = away; return false; }
		if (!convictionCounter && LinePitchBlock(regionId, recordId) is { } closed) { message = closed; return false; }
		if (!BusinessOpen(DistributionMinutes, out message) || !RequireMinutes(DistributionMinutes, out message)) return false;
		if (convictionCounter && TrunkLineArgument(regionId) == null) {
			message = "That case is unavailable in this market.";
			return false;
		}

		bool proven = false, anyHouse = false;
		// Promo mechanic directive §6.1: a live trade pick nudges an unproven house past "I don't hear it."
		float regionalBonus = RegionalLineBonus(regionId);
		float argumentBonus = convictionCounter
			? FindConviction(TrunkToTurntableId).Verdict == ConvictionVerdict.Vindicated ? .15f : .05f : 0f;
		// A cold house goes on the label's standing and the single (PlayerDesk.LinePitch); a proven market skips all of it.
		(IndependentDistributor House, LineCase Pitch, bool Takes)? visit = FlatLinePitch || IsProvenInRegion(regionId) ? null
			: ColdVisit(regionId, recordId, argumentBonus);
		if (visit == null && !FlatLinePitch && !IsProvenInRegion(regionId) && GetPlaceableMarkets().Any(r => r.regionId == regionId)) {
			message = LinePitchBlock(regionId, recordId) ?? "No house there will hear it today.";
			return false;
		}
		IndependentDistributor house = CompetitorManager.Instance?.PlacePlayerLine(Label, regionId, TradeHouseAcceptBonus() + regionalBonus + argumentBonus,
			out proven, out anyHouse, visit is { } v ? (v.House.distributorId, v.Takes) : null);
		string regionName = ChartManager.Instance?.GetRegionById(regionId)?.regionName ?? regionId;
		if (!anyHouse) { message = $"No house in {regionName} has room for another line right now."; return false; }

		SpendMinutes(DistributionMinutes); // the trip itself costs the hours once there's someone there to pitch
		if (convictionCounter) Note($"The Street brings the home sales to the wholesale pitch in {regionName}.");
		CreditTrunkWork(regionId, $"pitching the wholesale line in {regionName}");

		if (house == null && visit is { } heard) {
			RecordLinePass(heard.House, heard.Pitch);
			int left = HousesListening(regionId, heard.Pitch.RecordId);
			message = $"{heard.House.distributorName} passed on \"{heard.Pitch.Title}\": {LinePassWords(heard.Pitch)} " +
				(left > 0 ? $"{Plural.Of(left, "other house")} in {regionName} would still hear it." : $"That's every house in {regionName}.");
			Note($"{regionName}: {heard.House.distributorName} passed on \"{heard.Pitch.Title}\".");
			Changed?.Invoke();
			return true;
		}
		if (house == null) {
			message = $"No deal in {regionName} this trip -- \"I don't hear it yet.\" Come back once you've broken out there.";
			Note($"{regionName}: the warehouse passed -- no regional proof to show them.");
			Changed?.Invoke();
			return true;
		}

		float reporting = RegionalReportingHonesty(regionId, house.reportingHonesty);
		Note($"{house.distributorName} {(proven ? "comes courting" : "takes a flyer on")} you in {regionName} " +
			$"({house.paymentTermWeeks}-week terms, {reporting:P0} reporting).");
		message = proven
			? $"{house.distributorName} is carrying you in {regionName} -- they'd already heard about you."
			: $"{house.distributorName} takes the line in {regionName}, cold -- back of the pile until you prove it there.";
		lineWeeks[regionId] = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		if (regionalBonus > 0f) message += $" The Street gets them up to {reporting:P0} reporting.";
		Changed?.Invoke();
		return true;
	}

	// ========================================================================
	// RELEASE
	// ========================================================================

	/// <summary>
	/// Pairs two shelf masters into a single -- an A-side (the plug side that chases the chart) and a
	/// different B-side (the flip that ships on the same disc). This is the FIRST half of putting a record
	/// out: once assembled, the single can be sent to the pressing plant and quoted a real turnaround, and
	/// only then, knowing when the vinyl lands, does the player set a release date (<see cref="SetReleaseDate"/>).
	/// Costs no hours -- it is just deciding the coupling; the pressing and the scheduling are where the
	/// work and money go.
	/// </summary>
	public bool AssembleSingle(Master aSide, Master bSide, out string message) {
		if (aSide == null || aSide.Scheduled || aSide.Released) { message = "Pick an A-side."; return false; }
		if (bSide == null || bSide.Scheduled || bSide.Released) { message = "Pick a B-side."; return false; }
		if (ReferenceEquals(aSide, bSide)) { message = "The two sides have to be different cuts."; return false; }
		if (Label == null) { message = "You don't have a label yet."; return false; }

		aSide.Scheduled = true;
		bSide.Scheduled = true;
		planned.Add(new PlannedRelease { Master = aSide, BSide = bSide, Dated = false, MarketingBudget = 0f });
		CreditConvictionWork(SinglesPayRentId, 3, $"planning a 45 around “{aSide.SongTitle}”");

		Note($"Cut a single: \"{aSide.SongTitle}\" b/w \"{bSide.SongTitle}\" -- ready for the plant.");
		message = $"\"{aSide.SongTitle}\" b/w \"{bSide.SongTitle}\" is ready to press.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>
	/// Sets the release date on an assembled single -- the SECOND half of putting a record out, done once
	/// the pressing plant has quoted a turnaround so the date can be set for after the vinyl arrives. The
	/// A-side chases the chart; the B-side rides along.
	/// </summary>
	public bool SetReleaseDate(PlannedRelease single, int daysOut, float marketingBudget, out string message) {
		if (single == null || !planned.Contains(single)) { message = "Pick a single to date."; return false; }
		if (single.Dated) { message = "That single already has a release date."; return false; }
		if (!RequireHome(out message)) return false;
		if (!RequireMinutes(ScheduleMinutes, out message)) return false;
		int earliestDays = EarliestReleaseDays(single);
		if (PressingOrderFor(single.Master.Record.recordId)?.LateOn(PlantToday) == true) {
			message = "The boxes haven't come. Find out from the plant when they will before you set a date."; return false;
		}
		if (earliestDays < 1) { message = "Order a pressing first so the single can ship after the vinyl arrives."; return false; }
		marketingBudget = Mathf.Max(0f, marketingBudget);
		float quote = LaunchCampaignQuote(marketingBudget);
		if (quote > 0f && quote > Label.cashReserves) {
			message = $"You're ${quote - Label.cashReserves:N0} short of the ${quote:N0} campaign. Set it to $0 to date the single now.";
			return false;
		}

		SpendMinutes(ScheduleMinutes);
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		int safeDaysOut = Mathf.Max(earliestDays, daysOut);
		GameDate date = today.AddDays(safeDaysOut);
		single.Dated = true;
		single.Date = date;
		single.MarketingBudget = marketingBudget;

		Note($"\"{single.Master.SongTitle}\" b/w \"{single.BSide?.SongTitle}\" scheduled for {date.ToHeadlineString()} " +
			(quote > marketingBudget ? $"with a campaign quoted at ${quote:N0}." : marketingBudget > 0 ? $"with a ${marketingBudget:N0} campaign." : "with no campaign."));
		message = $"Shipping {date.ToHeadlineString()}.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>Minimum days from today before a dated release can ship: after its pressing arrives.</summary>
	public int EarliestReleaseDays(PlannedRelease single) {
		if (single?.Master?.Record == null) return -1;
		PressOrder pressing = PressingOrderFor(single.Master.Record.recordId);
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		if (pressing != null)
			return pressing.LateOn(today) ? -1 : Mathf.Max(1, TimeManager.Instance?.DaysBetween(today, pressing.ShownArrives) ?? 1);
		PressStock stock = StockFor(single.Master.Record.recordId);
		return stock?.TotalPressed > 0 && stock.Remaining + stock.PromoRemaining > 0 ? 1 : -1;
	}

	/// <summary>The date the form opens on: the day after the vinyl lands (so the first morning of stock is
	/// in the office before the record ships), or tomorrow if the stock is already on the shelf. The
	/// plant's own quote moves with its queue, so this is derived, never a fixed number of days.</summary>
	public int SuggestedReleaseDays(PlannedRelease single) {
		int earliest = EarliestReleaseDays(single);
		if (earliest < 1) return earliest;
		return PressingOrderFor(single.Master.Record.recordId) != null ? earliest + 1 : earliest;
	}

	/// <summary>Singles that have been assembled but not yet given a release date -- ready to press and date.</summary>
	public IEnumerable<PlannedRelease> UndatedSingles() => planned.Where(single => !single.Dated);

	/// <summary>Daily chance, in a town with Crowding 1.0, that a rival record man gets to an act you have
	/// been looking at before you do. A trade town (<see cref="CityProfile.Crowding"/> ~2.4) loses roughly
	/// one in five acts a week; a quiet one (~0.3) hardly ever.</summary>
	private const float RivalCrowdingDailyBase = 0.012f;

	/// <summary>
	/// The crowded-rooms cost of a big market: every unsigned act on the pad or in the notebook runs the
	/// risk that somebody else in the same scene signs them first, in proportion to how many record men
	/// work that town. The roll is a stable hash, not a random draw, so it never touches the global RNG
	/// stream; the signing itself goes through <see cref="RosterManager.TrySignAsRivalToPlayer"/>.
	/// </summary>
	private void ProcessRivalCrowding(GameDate date) {
		if (RosterManager.Instance == null) return;
		ExpireHandshakes(date);
		// Offers whose day has come are answered before anybody new comes calling (PlayerDesk.RivalOffers), then courtships
		// move on a step (PlayerDesk.RivalCourtship).
		ResolveRivalOffers(date);
		if (LocalScenes.RivalOffers) AdvanceRivalCourtships(date);
		AdvanceDirectApproaches(date);
		ulong seed = BandLife.WorldSeed;
		var seen = new HashSet<string>(StringComparer.Ordinal);
		var watched = new List<(SimulatedArtist Artist, string CityId, GameDate Seen, WatchNote Note, bool Talking)>();
		// The notebook goes first: an act that is both on the pad and in the notebook is the notebook's (it carries the
		// circling warning and the handshake), and the roll is keyed on the act, so the order changes nothing else.
		foreach (WatchNote entry in notebook) {
			if (entry?.Artist != null) watched.Add((entry.Artist, entry.CityId, entry.LastSeen, entry, false));
		}
		foreach (Prospect prospect in slate) {
			if (prospect?.Artist != null) watched.Add((prospect.Artist, prospect.CityId, SlateDate, null, prospect.HasBaseline));
		}
		// With rival offers, an act you are talking terms with is watched even off the pad: it is the act a rival's paper
		// matters most for, and it would tell you.
		if (LocalScenes.RivalOffers)
			foreach (Prospect kept in scoutingNegotiations.Values.Where(p => p?.Artist != null && p.HasBaseline).OrderBy(p => p.Artist.artistId, StringComparer.Ordinal))
				watched.Add((kept.Artist, kept.CityId, GameDate.StartDate, null, true));
		foreach ((SimulatedArtist artist, string cityId, GameDate seenOn, WatchNote entry, bool talking) in watched) {
			if (!string.IsNullOrEmpty(artist.labelId) || !seen.Add(artist.artistId)) continue;
			// A rival who has been circling an act closes the deal on the day they said -- unless you shook hands.
			// (An older save's warning, or rival offers switched off; new interest is an offer with a decision day.)
			if (entry?.CirclingResolves != null) {
				if (date < entry.CirclingResolves.Value) continue;
				string circler = entry.CirclingLabel, circlerId = entry.CirclingLabelId;
				entry.CirclingLabel = null; entry.CirclingLabelId = null; entry.CirclingResolves = null;
				AILabel taker = RosterManager.Instance.TrySignAsRivalToPlayer(artist, date, circlerId);
				if (taker != null) Note($"{taker.labelName} signed {artist.stageName} before you could get to them.");
				else if (entry.HeldUntil.HasValue) Note($"{circler ?? "A rival"} came calling for {artist.stageName}, but you'd already shaken hands.");
				continue;
			}
			// One pursuit at a time: a courtship under way, or an offer waiting on its day.
			if (LocalScenes.RivalOffers && (PendingOffer(artist.artistId) != null || ActiveCourtship(artist.artistId) != null)) continue;
			if (entry?.HeldUntil != null) continue; // a handshake is a handshake
			if (seenOn >= date) continue; // you only just heard them; give the room a night first
			float crowding = CityProfiles.Get(string.IsNullOrEmpty(cityId) ? Label.homeCityId : cityId).Crowding;
			float roll = StableUnit($"{seed}|{artist.artistId}|{date.year}-{date.month}-{date.day}|CityCrowding");
			// What the player's own pursuit has let other people see draws other labels to look (Phase 5).
			float visible = LocalScenes.RivalOffers ? PursuitVisibility(artist.artistId, LocalSceneRoomService.Day(date)) : 0f;
			if (roll >= RivalCrowdingDailyBase * crowding * (1f + VisibilityInquiryGain * visible)) continue;
			if (LocalScenes.RivalOffers) {
				// A rival comes to hear them, may sit down with them, and may put paper in front of them -- every act the
				// player is looking at, the untouched ones on the pad included. Nobody signs on sight.
				AILabel bidder = RosterManager.Instance.FindRivalToPlayer(artist, date);
				if (bidder == null) continue;
				if (entry != null) entry.LastRivalInterestDate = date;
				StartCourtship(artist, bidder, date, RivalCourtshipOrigin.Crowding);
				continue;
			}
			if (entry != null) {
				// An act in the notebook gets a warning and a few days' grace: time is the one thing a cash-poor
				// label has, so the player can spend it (see HoldWithHandshake) instead of an advance.
				AILabel circling = RosterManager.Instance.FindRivalToPlayer(artist, date);
				if (circling == null) continue;
				entry.CirclingLabel = circling.labelName;
				entry.CirclingLabelId = circling.labelId;
				entry.CirclingResolves = date.AddDays(CirclingWarningDays);
				entry.LastRivalInterestDate = date;
				Note($"A&R heard that {circling.labelName} is circling {artist.stageName}. A handshake would hold them -- it takes {TaskTime(HandshakeMinutes)}, not cash.");
				continue;
			}
			AILabel rival = RosterManager.Instance.TrySignAsRivalToPlayer(artist, date);
			if (rival != null) Note($"{rival.labelName} signed {artist.stageName} before you could get to them.");
		}
		ProcessRenewalPoaching(date);
	}

	// ------------------------------------------------------------------------------------------------
	// THE HANDSHAKE -- spend time, not cash, to keep a notebook act off a rival's desk for a week.
	// ------------------------------------------------------------------------------------------------

	public const int HandshakeMinutes = 30;
	public const int HandshakeDays = 7;
	/// <summary>An act waits two weeks at most; after that it is sign them or lose them.</summary>
	public const int MaxHandshakesPerAct = 2;
	public const int MaxHeldActs = 2;
	/// <summary>Days between a rival starting to circle and the deal landing.</summary>
	public const int CirclingWarningDays = 3;

	public int HeldActCount => notebook.Count(entry => entry?.HeldUntil != null);

	/// <summary>Whether the player can shake on this act right now, and if not, why (shown on the button).</summary>
	public bool CanHoldWithHandshake(WatchNote entry, out string reason) {
		reason = "";
		if (entry?.Artist == null) { reason = "No act selected."; return false; }
		if (!string.IsNullOrEmpty(entry.Artist.labelId)) { reason = "They're signed already."; return false; }
		if (entry.HeldUntil.HasValue) { reason = $"You shook on it -- they'll wait until {entry.HeldUntil.Value.ToHeadlineString()}."; return false; }
		if (PendingOffer(entry.Artist.artistId) is { } offer) {
			reason = $"{offer.RivalLabelName} has an offer in front of them until {LocalSceneRoomService.Date(offer.DecisionDay).ToHeadlineString()}. " +
				"A handshake won't hold them past it -- put paper in front of them.";
			return false;
		}
		if (entry.Handshakes >= MaxHandshakesPerAct) { reason = $"{entry.Artist.stageName} has waited long enough. Sign them or let them go."; return false; }
		if (HeldActCount >= MaxHeldActs) { reason = $"You can only have {MaxHeldActs} acts on a handshake at once."; return false; }
		return RequireMinutes(HandshakeMinutes, out reason);
	}

	/// <summary>
	/// "Give me a week." Costs <see cref="HandshakeMinutes"/> and no money; the act stays unsigned but no rival
	/// record man can sign them for <see cref="HandshakeDays"/> days. A circling rival is turned back at the door.
	/// </summary>
	public bool HoldWithHandshake(string artistId, out string message) {
		WatchNote entry = notebook.FirstOrDefault(note => note?.Artist?.artistId == artistId);
		if (!CanHoldWithHandshake(entry, out message)) return false;
		SpendMinutes(HandshakeMinutes);
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		entry.HeldUntil = today.AddDays(HandshakeDays);
		entry.Handshakes++;
		RosterManager.Instance?.SetPlayerHold(artistId, entry.HeldUntil.Value);
		bool wasCircled = entry.CirclingResolves.HasValue;
		Note($"Shook hands with {entry.Artist.stageName}: they'll wait until {entry.HeldUntil.Value.ToHeadlineString()}.");
		message = wasCircled
			? $"{entry.Artist.stageName} will turn {entry.CirclingLabel ?? "the other label"} away. They'll wait until {entry.HeldUntil.Value.ToHeadlineString()}."
			: $"{entry.Artist.stageName} will wait until {entry.HeldUntil.Value.ToHeadlineString()}.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>Lets lapsed handshakes go (the act is on the market again) and drops notebook entries that have
	/// since signed with the player.</summary>
	private void ExpireHandshakes(GameDate date) {
		foreach (WatchNote entry in notebook.ToList()) {
			if (entry?.Artist == null) continue;
			if (!string.IsNullOrEmpty(entry.Artist.labelId) && entry.Artist.labelId == Label?.labelId) {
				RosterManager.Instance?.ClearPlayerHold(entry.Artist.artistId);
				notebook.Remove(entry);
				continue;
			}
			if (entry.HeldUntil.HasValue && date > entry.HeldUntil.Value) {
				entry.HeldUntil = null;
				RosterManager.Instance?.ClearPlayerHold(entry.Artist.artistId);
				Note($"Your handshake with {entry.Artist.stageName} has run out; they're back on the market.");
			}
		}
	}

	/// <summary>A stable value in [0, 1) from a key -- FNV-1a, so the same (seed, act, day) always rolls the same.
	/// Only for keys with at least three characters after the part that changes; otherwise use <see cref="MixedUnit"/>.</summary>
	private static float StableUnit(string key) {
		ulong hash = 14695981039346656037UL;
		foreach (char value in key) { hash ^= value; hash *= 1099511628211UL; }
		return (hash >> 40) * (1f / 16777216f);
	}

	/// <summary><see cref="StableUnit"/> with a full mix on the end, for keys whose changing part is at or near the end (a
	/// day, a season, an index, an artist or station id). Unmixed, those give nearly the same value every time.</summary>
	private static float MixedUnit(string key) {
		ulong hash = 14695981039346656037UL;
		foreach (char value in key) { hash ^= value; hash *= 1099511628211UL; }
		hash ^= hash >> 33; hash *= 0xff51afd7ed558ccdUL;
		hash ^= hash >> 33; hash *= 0xc4ceb9fe1a85ec53UL;
		hash ^= hash >> 33;
		return (hash >> 40) * (1f / 16777216f);
	}

	private void OnDayStarted(GameDate date) {
		townStopId = null;
		// You are not still holding a man on the line at nine the next morning.
		ActiveCall = null;
		skipStops.Clear();
		if (Label == null) return;
		// What was left of yesterday after his last move passed wherever he was: at home, by the phone. A phone left
		// ringing when the day ended rang out.
		AdvanceConvictionMulling(date);
		LetItRing();
		ResolveRings(AtHome, 0);
		SecretaryAtDawn();
		ResolveRings(AtHome);
		ExpireDecisionCalls();
		CallersAtDawn();
		ChargeHotelIfAway();
		ProcessStudioTripDawn(date);
		ProcessStudioLockoutDawn(date);
		SettlePastDemos();
		CollectBookingCommissions();
		ProcessHolderOption(date);
		ProcessRivalCrowding(date);
		AdvanceSignedWatches(date);
		BandLifeAtDawn(date);
		MusicianWorkAtDawn(date);
		TrackRosterDepartures(date);
		ProcessCallbacksAtDawn(date);
        ProcessContractCommitments(date);
		ProcessHolderMoveDawn(date);
		DeliverArrivedPressings(date);
		PlantMailAtDawn(date);
		ProcessIndustryJobs();
		ProcessCoverRehearsals(date);
		ProcessWritingSessions(date);
		foreach (PlannedRelease release in planned.Where(entry => entry.Dated && entry.Date <= date).ToList()) {
			if (HeldForCopies(release, date)) continue;
			planned.Remove(release);
			FireRelease(release, date);
		}
		SettleHolderMoveAfterRelease(date);
		ProcessMasterDealsDawn(date);
		ProcessSongPlacementsDawn();
		ProcessTrunkDay();
		DistributionPapersAtDawn(date);
		UnionAtDawn(date);
		LegalAtDawn();
		MailAtDawn(date);
		ReceiveOfficeShipments();
		ReceiveOfficeReturns();
		FlagUnworkedStock();
		CheckWeeklyInboundCalls();
		CheckWeeklyRunner();
		CheckWeeklyFlip();
		CheckWeeklyReturns();
		ExpireStaleAppointments();
		ResolveTradeSubmissions();
		ResolvePendingMailings();
		ScanForCoversOfOwnSongs();
		CheckBreakoutHeadlines();
		QueueDecisionCallsAtDawn();
		// Producers answer pitches, aired dates are reported, reporters' deadlines pass (media directive Phase 2).
		MediaAtmosphereService.PlayerDay(this, date);
		GatherTradeNews();
		AnnounceMourning(date);
		// Last, so the paper also carries what the morning itself turned up (a pressing arriving, a record
		// going out, a market breaking) instead of holding it back a day.
		if (date > GameDate.StartDate) RefreshMorningDigest(date.AddDays(-1), date);
		QueueDawnAutosave();
		Changed?.Invoke();
	}

	private void FinishOfficeDay(GameDate date) {
		if (Label == null || IsGameOver || (OfficeEmployee == null && !Office.Storefront && !Office.MoveDay.HasValue && Office.ServiceOrder == null)) return;
		LetItRing();
		ResolveRings(AtOfficeDesk, MinutesPerDay - 1);
	}

	/// <summary>What this morning's paper printed from the dawn's own notes, and what yesterday's paper did.</summary>
	private HashSet<string> dawnNews = new(), staleDawnNews = new();
	private GameDate dawnNewsDate;

	/// <summary>The paper for the morning of <paramref name="today"/>: everything the office logged yesterday
	/// plus what the start of today turned up, ranked so the story that matters most leads.</summary>
	private void RefreshMorningDigest(GameDate date, GameDate today) {
		// Yesterday's paper already carried what yesterday's dawn turned up: it isn't news twice.
		if (dawnNewsDate != today) {
			staleDawnNews = dawnNewsDate == date ? dawnNews : new();
			dawnNewsDate = today;
		}
		string prefix = date.ToShortString() + "  ";
		string todayPrefix = today.ToShortString() + "  ";
		// The log is newest-first; within a rank the paper keeps that order.
		IEnumerable<string> yesterday = log.Where(entry => entry.StartsWith(prefix, StringComparison.Ordinal))
			.Select(entry => entry.Substring(prefix.Length)).Where(entry => !staleDawnNews.Contains(entry));
		IEnumerable<string> thisMorning = log.Where(entry => entry.StartsWith(todayPrefix, StringComparison.Ordinal))
			.Select(entry => entry.Substring(todayPrefix.Length)).ToList();
		string[] dayEvents = CompactDuplicateEvents(yesterday.Concat(thisMorning));
		string[] consequential = dayEvents.Where(IsConsequentialMorningEvent).ToArray();
		string[] events = (consequential.Length > 0
				? consequential.Concat(dayEvents.Where(entry => !IsConsequentialMorningEvent(entry)).Take(6))
				: dayEvents.Take(6))
			.Select((entry, index) => (entry, index))
			.OrderBy(item => MorningStoryRank(item.entry)).ThenBy(item => item.index)
			.Select(item => item.entry).ToArray();
		dawnNews = thisMorning.Where(events.Contains).ToHashSet(StringComparer.Ordinal);
		MorningDigest = events.Length == 0 ? $"{date.ToHeadlineString()}: a quiet day at the office." :
			$"{date.ToHeadlineString()}: " + string.Join("  •  ", events);
	}

	/// <summary>0 = front-page news (a record out, a market breaking, a pressing in, the bank), 1 = other
	/// consequential business, 2 = everything else. The Morning Paper leads with the best rank-0 story.</summary>
	public static int MorningStoryRank(string entry) {
		string[] lead = {
			"THE DOORS CLOSE", "FIRST SIGNING:", "BREAKOUT", "RELEASED:", "CHART DEBUT", "pressing plant delivered", "plant collected",
			"in the red", "back in the black"
		};
		if (lead.Any(signal => entry.Contains(signal, StringComparison.OrdinalIgnoreCase))) return 0;
		return IsConsequentialMorningEvent(entry) ? 1 : 2;
	}

	/// <summary>Front-page news on the paper's lead line: the first story if it is rank 0.</summary>
	public static bool IsFrontPageStory(string entry) => MorningStoryRank(entry) == 0;

	/// <summary>A player record clearing the regional-breakout bar in a market the label already sells into.
	/// (The uncovered-market case is CheckWeeklyBreakoutNotices, which says what door to try.) This is the
	/// headline: the record is working somewhere, and what to do about it is a thing to protect, not to chase.</summary>
	private void CheckBreakoutHeadlines() {
		if (Label == null) return;
		foreach (RecordRuntimeData rec in ReleasedRecords) {
			if (rec?.baseRecord == null || rec.regionalData == null) continue;
			string recordId = rec.baseRecord.recordId;
			foreach (var pair in rec.regionalData) {
				if (pair.Value == null || pair.Value.breakoutStage < RegionalBreakoutStage.RegionalBreakout) continue;
				if (!breakoutNoticesShown.Add($"{recordId}|{pair.Key}|BREAKOUT")) continue;
				string regionName = ChartManager.Instance?.GetRegionById(pair.Key)?.regionName ?? pair.Key;
				string title = TitleForRecord(recordId);
				bool covered = Label.HasDistributionInRegion(pair.Key);
				int onHand = StockFor(recordId)?.Remaining ?? 0;
				Note(covered
					? $"BREAKOUT: \"{title}\" is breaking out in {regionName}, and your line there is carrying it. Keep stock moving -- a dry shelf now wastes it."
					: $"BREAKOUT: \"{title}\" is breaking out in {regionName}, where you have no line. Check THE TRADES in DISTRIBUTION -- that demand is waiting on a shelf."
						+ (onHand > 0 ? string.Empty : " You're also out of sellable stock."));
			}
		}
	}

	private static string[] CompactDuplicateEvents(IEnumerable<string> entries) {
		List<string> ordered = entries.ToList();
		Dictionary<string, int> counts = ordered.GroupBy(entry => entry, StringComparer.Ordinal)
			.ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
		var emitted = new HashSet<string>(StringComparer.Ordinal);
		return ordered.Where(emitted.Add)
			.Select(entry => counts[entry] > 1 ? $"{entry} (×{counts[entry]})" : entry)
			.ToArray();
	}

	private static bool IsConsequentialMorningEvent(string entry) {
		string[] signals = {
			"THE DOORS CLOSE", "THE FLIP", "RELEASED:", "CHART DEBUT", "CHART RESULT", "CHART MOVE", "RADIO DROP",
			"pressing plant delivered", "plant collected", "Nothing came", "test pressing", "In the mail:", "NOT SUFFICIENT FUNDS", "A letter from",
			"gave up waiting", "passed on", "took ", "bought ", "broke", "breaking", "comes courting",
			"warehouse", "credit", "returned", "THE TRADE SHEETS", "THE ONE-STOP", "collections",
			"in the red", "back in the black", "will take a carton", "signed with", "offer"
		};
		return signals.Any(signal => entry.Contains(signal, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>A night away from your own bed is a motel bill.</summary>
	private bool onOvernightBus;
	private void ChargeHotelIfAway() {
		if (AtHome || onOvernightBus) return;
		Label.cashReserves -= HotelNightly;
		Label.monthlyExpenses += HotelNightly;
		Note($"Motel {(roadNightTo != null ? $"on the road to {roadNightTo}" : $"in {CurrentCity?.name ?? "town"}")} -- ${HotelNightly:N0}.");
	}

	/// <summary>A stop's real local pull, not just the record's national number. rec.awareness is driven
	/// by radioHeat -- a national "should be getting airplay" proxy off quality/label push/momentum/chart
	/// position, with no read of what a specific station is actually spinning -- so on its own it cannot
	/// tell a record that's genuinely on WJLB in Detroit from a private pressing nobody's played anywhere.
	/// The real signal already exists in RecordRuntimeData.regionalData[regionId].awareness, which the
	/// reporter panel's per-station playlists (Rolodex rapport/advocacy) and the tail both feed -- read it
	/// here at the same 40/60 national/regional blend the AI-shared demand pass already trusts (see
	/// ChartSimulator's effectiveAwareness), rather than inventing a separate buzz meter (directive §4.1).
	/// On top of that, add a direct, undiluted read of the reporter panel's actual airplay for this region
	/// (ChartManager.ReporterAirplay). regionalData.awareness only ever hears a cultivated spin at ~13%
	/// (the AI-shared REPORTER_PANEL_WEIGHT dilutes it); reading the panel here lets the player's own trunk
	/// pull respond to real, cultivated station placement at full strength -- a pure read that leaves every
	/// AI-economy number (radioHeat/radioPlay/tail/REPORTER_PANEL_WEIGHT) untouched. Bounded lift, never a
	/// penalty, so an organically-broken record with a cooling airplay curve is never dragged down.
	/// Falls back to the national number alone if this record has no regional row for the stop's region.</summary>
	private float RegionalBuzz(RecordRuntimeData rec, string cityId) {
		float national = Mathf.Clamp(rec.awareness, 0f, 1f);
		string regionId = DistanceModel.GetCityById(cityId)?.parentRegionId;
		if (string.IsNullOrEmpty(regionId) || rec.regionalData == null
			|| !rec.regionalData.TryGetValue(regionId, out RegionalRecordData rd)) return national;
		float reporterLift = ChartManager.Instance?.ReporterAirplay(rec.baseRecord.recordId, regionId) * TrunkReporterAirplayLift ?? 0f;
		float regional = Mathf.Min(1f, rd.awareness + reporterLift);
		return Mathf.Clamp(national * 0.4f + regional * 0.6f, 0f, 1f);
	}

	/// <summary>
	/// A day's trunk sell-through. Every town you've stocked sells a slice of what its shops are holding,
	/// smaller the longer it's been since you restocked -- so a market runs down and needs another run. The
	/// town you're standing in pays cash on the spot; a town you've left holds your cut for you to collect on
	/// your next visit, or mails a check against the monthly statement. The vinyl was paid for at the plant, so there's no skim.
	/// </summary>
	private void ProcessTrunkDay() {
		foreach (PlayerStop stop in EnsureStops().Values.ToList()) {
			if (stop.OnHand.Count == 0) continue;
			bool present = stop.CityId == CurrentCityId; // standing in the town -> COD stock pays cash; away -> it's owed
			foreach (var (recordId, lot) in stop.OnHand.Select(kv => (kv.Key, kv.Value)).ToList()) {
				if (lot.Remaining <= 0) { lot.DaysSinceRestock++; continue; }
				RecordRuntimeData rec = ReleasedRecords.FirstOrDefault(r => r.baseRecord.recordId == recordId);
				// A lot whose record can't be resolved still AGES. It used to `continue` before the
				// increment, which froze the lot forever: no sales and no decay clock, so stock stranded
				// at a stop could never sell through and never be written off either. Player records are
				// no longer culled, so this should now only be reachable for a lot whose record a
				// pre-fix save lost outright and the load-time repair could not rebuild.
				if (rec == null) { lot.DaysSinceRestock++; continue; }
				// A day's move is a slice of the fresh lot, decaying since the last restock, scaled by how much
				// the record actually pulls -- its hook, its sound, and how many have heard of it (an unknown act
				// with a $10 campaign has near-zero awareness and trickles out), then rolled with day-to-day,
				// stop-to-stop luck so two accounts never sell in lockstep.
				CountConvictionChannel(stop, lot.Remaining, 0);
				float buzz = RegionalBuzz(rec, stop.CityId);
				// Promo mechanic directive §9: a live window/counter card is a bounded lift on this same
				// appeal term -- never a source of units on its own, just a reason this stop in particular
				// outsells an unserviced one this week.
				float windowCard = lot.WindowCardExpiresWeek > 0
					&& (ChartManager.Instance?.GetCurrentChartWeek() ?? 0) <= lot.WindowCardExpiresWeek
					? WindowCardSellThroughBoost : 0f;
				float appeal = TrunkAppeal(rec, stop.CityId, windowCard);
				if (stop.Kind == StopKind.Shop) appeal = Mathf.Clamp(appeal * ShopCustomerFit(stop, rec.baseRecord.primaryGenre), 0.04f, 1f);
				// The decay models a shop's opening-week appetite tapering off, and on its own it is
				// terminal: base/(1-decay) x appeal is the entire lifetime sell-through of a lot, which
				// came to 0.85 copies for a two-copy lot -- a lot that mathematically could never clear,
				// no matter how good the record or how long it sat. That taper is right for a record
				// nobody has heard of; it is wrong for one the town is hearing on the radio, which keeps
				// walking out the door until the shelf is empty. Floor the decay on the record's own
				// local pull so real airplay converts into a standing trickle instead of decaying to zero.
				float decay = Mathf.Max(buzz * TrunkBuzzDecayFloor,
					Mathf.Pow(TrunkDecayPerDay, lot.DaysSinceRestock));
				float luck = (float)GameRandom.RandRange(0.55, 1.45);
				// The day's move is fractional and it is KEPT (see ConsignmentLot.SellThroughCarry). Rounding
				// it each day silently discarded every sub-half-copy expectation, which is what a shop-sized
				// lot always is -- a 4-copy lot of a #1 record moved 0.24 a day and therefore never sold one
				// copy in its life. Bank the remainder and spend it when it adds up to a whole copy.
				float expected = lot.Placed * TrunkDailyBaseFraction * appeal * decay * luck * LegitimateRetailShare(recordId, stop.CityId);
				// The counter's customers who want this title and don't have it yet (PlayerDesk.TableCrowd.cs): a restock
				// refills the shelf, not the town's interest in the record.
				GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
				expected *= CounterBuyersLeft(stop, recordId, appeal, today, out float buyersLeft);
				// --player-fanbase: the act's returning buyers come in for it, past the counter's ordinary interest.
				float fans = TrunkFanCopies(stop, rec, out FanReleaseRegion fanCohort);
				if (!float.IsFinite(lot.SellThroughCarry)) lot.SellThroughCarry = 0f;
				float pool = expected + fans + lot.SellThroughCarry;
				if (!float.IsFinite(pool)) { lot.SellThroughCarry = 0f; lot.DaysSinceRestock++; continue; }
				int wanted = Mathf.FloorToInt(pool);
				lot.SellThroughCarry = pool - wanted;   // only ever the fraction, so a dead lot can't hoard demand
				int units = Mathf.Min(Mathf.Min(lot.Remaining, wanted), Mathf.FloorToInt(buyersLeft + fans));
				lot.DaysSinceRestock++;
				if (units <= 0) continue;
				lot.Remaining -= units;
				SwapBadCopies(stop, recordId, lot, units, today);
				QueueKnownReorder(stop, rec, lot, ChartManager.Instance.GetCurrentChartWeek());
				float fanUnits = fans > 0f ? units * fans / (expected + fans) : 0f;
				if (fanUnits > 0f) ArtistFanbase.TrunkBought(fanCohort, fanUnits);
				NoteTableSale(stop, recordId, Mathf.RoundToInt(units - fanUnits), today);
				// Runner-sourced stock is HIS collection, not the player standing in town -- cash timing
				// turns on terms alone (he's out there collecting regardless of where the player is), and
				// BookRunnerSale takes his commission off the top before the label ever sees it (directive §7).
				if (lot.RunnerSourced) BookRunnerSale(rec, units, stop, !lot.ConsignmentTerms);
				// Consignment terms never pay cash-in-hand, even standing in the stop's own town -- COD terms do.
				else BookTrunkSale(rec, units, stop, present && !lot.ConsignmentTerms);
			}
		}
	}

	/// <summary>
	/// Books a day's trunk sell-through at one stop. The records leave the shelves and count toward the
	/// chart (accumulated into the weekly total) whichever stop they sold at -- department-store and
	/// record-shop sales are chart sales. The MONEY, though, only reaches the bank when the terms and your
	/// whereabouts say so: cashNow is COD stock in the town you're standing in; otherwise the stop holds
	/// your cut until you drive back or its monthly check comes. The artist's royalty is
	/// credited on the sale either way.
	/// </summary>
	private void BookTrunkSale(RecordRuntimeData rec, int units, PlayerStop stop, bool cashNow) =>
		BookSale(rec, units, stop, cashNow, labelShare: 1f);

	/// <summary>Same sale, minus the runner's cut (directive §7: "8-15% of his collections ... paid when
	/// the shop pays") -- his commission comes off the net the instant it lands, whichever channel it
	/// lands through (cash-now or the stop's OpenBalance), so it's never a separate payroll step.</summary>
	private void BookRunnerSale(RecordRuntimeData rec, int units, PlayerStop stop, bool cashNow) =>
		BookSale(rec, units, stop, cashNow, labelShare: 1f - RunnerCommissionRate);

	private void BookSale(RecordRuntimeData rec, int units, PlayerStop stop, bool cashNow, float labelShare, float? unitPrice = null) {
		CountRegionalTrunkSale(rec.baseRecord.recordId, stop, units);
		CountConvictionChannel(stop, 0, units);
		float gross = units * (unitPrice ?? ChannelPrice(stop.Kind));
		SimulatedArtist artist = ArtistManager.Instance?.GetArtist(rec.baseRecord.artistId);
		float accrued = units * RoyaltyPerUnit(artist, Label.labelId);
		// The advance comes back out of the royalty account before the act sees anything -- the trunk
		// path never recouped at all, so every dollar of advance was paid twice out of the player's
		// pocket. Mirrors the weekly settlement (CompetitorManager.CalculateLabelRevenue).
		float recouped = artist != null ? Mathf.Min(RoyaltyAccounts.Unrecouped(artist, Label.labelId), accrued) : 0f;
		float royalty = accrued - recouped;
		if (artist != null) {
			RoyaltyAccounts.Adjust(artist, Label.labelId, -recouped);
			artist.totalRoyaltyEarnings += royalty;
		}
		// The act's royalty is real either way; the RUNNER's cut (if any) comes out of what's left, before
		// the label ever sees it -- labelShare is 1f for a straight trunk sale, 1-commission for a runner one.
		OweProducerPoints(rec.baseRecord, gross * labelShare);
		float fullNet = gross - royalty;
		float net = fullNet * labelShare;
		float commission = fullNet - net;
		// Publishing directive Part II §II.0: the mechanical is the LABEL's liability, not the runner's --
		// it comes off net after his cut is already carved out, never off fullNet. Singles only in this
		// pass (a two-sided 45 is the directive's whole worked example; album per-track mechanicals are a
		// separate, deferred piece). Free when the label controls the song itself (ChargeSide returns 0).
		float sideA = 0f, sideB = 0f;
		if (rec.baseRecord.format == ReleaseFormat.Single) {
			sideA = MechanicalRoyaltyService.ChargeSide(
				rec.baseRecord.publishingControl, rec.baseRecord.publishingControllerLabelId,
				rec.baseRecord.publishingControllerArtistId, artist, Label, units,
				id => CompetitorManager.Instance?.GetLabel(id), id => ArtistManager.Instance?.GetArtist(id),
				MechanicalRoyaltyService.LabelCutInShare(rec.baseRecord, Label), MechanicalRoyaltyService.OutsiderCutInShare(rec.baseRecord), PlayerDesk.MechanicalShare(rec.baseRecord, false));
			if (!string.IsNullOrEmpty(rec.baseRecord.bSideSongId)) {
				sideB = MechanicalRoyaltyService.ChargeSide(
					rec.baseRecord.bSidePublishingControl, rec.baseRecord.bSidePublishingControllerLabelId,
					rec.baseRecord.bSidePublishingControllerArtistId, artist, Label, units,
					id => CompetitorManager.Instance?.GetLabel(id), id => ArtistManager.Instance?.GetArtist(id), share: PlayerDesk.MechanicalShare(rec.baseRecord, true));
			}
			net -= sideA + sideB;
			weeklyMechanicalRoyalty += sideA + sideB;
		}
		// Units are NOT added to totalUnitsSold here -- the weekly settlement adds them exactly once through
		// the chart injection (FinalizeWeeklySales += TakeWeeklyTrunkUnits). Counting them here as well double-
		// counted every trunk sale. The MONEY is booked here (the settlement only monetizes wholesale units).
		rec.lifetimeLabelNet += net;
		float taken = net + OweSale(rec.baseRecord, artist?.artistId, royalty, sideA, sideB);
		// These units chart: swept into the weekly chart total at settlement (see TakeWeeklyTrunkUnits).
		weeklyTrunkUnits.TryGetValue(rec.baseRecord.recordId, out int running);
		weeklyTrunkUnits[rec.baseRecord.recordId] = running + units;
		// Accumulate this week's trunk business for the settlement write-up (folded in + reset at week-end).
		weeklyTrunkUnitsSold += units;
		weeklyTrunkGross += gross;
		weeklyTrunkRoyalty += royalty;
		weeklyRunnerCommission += commission;
		if (cashNow) {
			Label.cashReserves += taken;
			Label.monthlyRevenue += taken;
		} else {
			stop.OpenBalance += taken;
			weeklyTrunkHeld += taken;   // out on consignment this week; not yet at the bank
		}
		// (The royalty and recoupment were already booked above, against `accrued`. A second credit here
		// double-paid the act on every trunk sale and recouped the advance twice -- removed.)
	}

	/// <summary>What monthly checks replaced: a thin daily wire from every stop outside the town you're standing in. Kept
	/// only for the opening-cash bot's comparison arm (<see cref="ChecksByMail"/>).</summary>
	private void WireOwedTrickle() {
		foreach (PlayerStop stop in EnsureStops().Values) {
			if (stop.CityId == CurrentCityId) continue;
			if (stop.OpenBalance <= 0f) continue;
			float wire = Mathf.Min(stop.OpenBalance, Mathf.Max(1f, stop.OpenBalance * TrunkWireFractionPerDay));
			stop.OpenBalance -= wire;
			Label.cashReserves += wire;
			Label.monthlyRevenue += wire;
			if (stop.OpenBalance <= 0.5f) stop.OpenBalance = 0f;
		}
	}

	/// <summary>Pockets whatever a town's stops have been holding for you. Called when you show up --
	/// driving in, or working an account there. Nothing to do for a town that owes you nothing.</summary>
	private void CollectAtCity(string cityId) {
		if (string.IsNullOrEmpty(cityId)) return;
		float total = 0f;
		foreach (PlayerStop stop in EnsureStops().Values.Where(s => s.CityId == cityId)) {
			if (stop.OpenBalance <= 0f) continue;
			total += stop.OpenBalance;
			stop.OpenBalance = 0f;
			if (stop.StockReport != null) stop.StockReport.Balance = 0f;
		}
		if (total <= 0f) return;
		Label.cashReserves += total;
		Label.monthlyRevenue += total;
		Note($"Collected ${total:N0} the shops in {CityName(cityId)} were holding.");
	}

	/// <summary>Pulls this record's accumulated trunk units for the week and resets the tally. Read once at
	/// weekly settlement so the units fold into the chart total exactly once.</summary>
	public int TakeWeeklyTrunkUnits(string recordId) {
		if (Label == null || recordId == null || !weeklyTrunkUnits.TryGetValue(recordId, out int units)) return 0;
		weeklyTrunkUnits.Remove(recordId);
		return units;
	}

	/// <summary>This week's trunk units for a record that have sold but not yet folded into totalUnitsSold
	/// (that fold happens once, at weekly settlement). The MONEY for them is already in lifetimeLabelNet,
	/// so the readout adds these back in -- otherwise a record worked hard out of the trunk mid-week reads
	/// as impossibly high dollars-per-unit until the week settles.</summary>
	public int PendingTrunkUnits(string recordId) =>
		recordId != null && weeklyTrunkUnits.TryGetValue(recordId, out int units) ? units : 0;

	/// <summary>What each named stop is currently holding for you, for the DISTRIBUTION readout.</summary>
	public IEnumerable<(string CityName, string StopName, float Amount)> OpenBalancesByStop(bool reported = false) {
		foreach (PlayerStop stop in EnsureStops().Values) {
			float balance = reported ? ReportedCounterBalance(stop) : stop.OpenBalance;
			if (balance > 0.5f) yield return (CityName(stop.CityId), stop.DisplayName, balance);
		}
	}

	// Dealer-margin-and-flip directive §2.1: the period's 45 ladder. ListPrice is what the kid pays;
	// every other line is what somebody in the trade pays the label. Only a table sale with no dealer
	// in the room (StopKind.Venue) ever books at ListPrice -- every other channel keeps its own cut.
	// ListPrice stays const 0.98f for AI baseline invariance (EconomyAuditC, LabelPressingEconomics);
	// player-facing sales/royalties use CurrentSingleListPrice ($0.94 after the mid-1965 excise repeal).
	public const float ListPrice = 0.98f;     // suggested list on a 45, 1959–mid-1965 (directive §1.1)
	public const float PostRepealListPrice = 0.94f; // Billboard post-excise-repeal 45 list price (mid-1965+)
	public static readonly GameDate ExciseRepealDate = new(1965, 6, 22);
	public static float SingleListPrice(GameDate date) => date >= ExciseRepealDate ? PostRepealListPrice : ListPrice;
	public static float CurrentSingleListPrice => SingleListPrice(TimeManager.Instance?.CurrentDate ?? GameDate.StartDate);
	public const float DealerPrice = 0.63f;   // a shop buying direct from the label
	public const float OperatorPrice = 0.58f; // a jukebox op, through the one-stop trade
	// Directive §7: the act pays a hair above what a distributor nets from a dealer-price unit
	// (~0.41-0.50 after the margin skim) and well under what a dealer itself pays (0.63).
	public const float ArtistBuyInPrice = 0.50f;
	public const int ArtistBuyInMin = 50;
	public const int ArtistBuyInMax = 100;
	// Directive §2.4: period contracts paid a percentage of suggested list, conventionally on 90% of
	// records sold (the "breakage" clause) -- independent of which channel actually moved the unit.
	public const float RoyaltyBaseFraction = 0.90f;

	/// <summary>Directive §2.1's channel table: what the label books per unit, keyed on the StopKind
	/// the sale went through. Only WorkTheHopTable / the record hop (Venue) ever see ListPrice --
	/// BookSale's other callers (PitchAtStop/ConsignAtStop/ServiceStop via ProcessTrunkDay) run through
	/// a Shop or an Op, never a Venue (see ValidateStopAction).</summary>
	public static float ChannelPrice(StopKind kind) => kind switch {
		StopKind.Shop => DealerPrice,
		StopKind.Op => OperatorPrice,
		StopKind.OneStop => OneStopUnitPrice,
		_ => CurrentSingleListPrice,
	};

	/// <summary>Directive §2.4: a flat per-unit royalty off suggested list, independent of channel --
	/// the act is paid the same whether the disc moved through the trunk, a carton, or a distributor.</summary>
	public static float RoyaltyPerUnit(SimulatedArtist artist, string labelId = null) =>
		RoyaltyAccounts.Rate(artist, labelId ?? artist?.labelId) * CurrentSingleListPrice * RoyaltyBaseFraction;

	private void FireRelease(PlannedRelease release, GameDate date) {
		SimulatedArtist artist = ArtistManager.Instance?.GetArtist(release.Master.ArtistId);
		if (artist == null) { Note($"\"{release.Master.SongTitle}\" never shipped -- the act is gone."); return; }

		float campaignMultiplier = LaunchCampaignMultiplier(release.MarketingBudget);
		float campaignBill = Mathf.Min(release.MarketingBudget * campaignMultiplier, Mathf.Max(0f, Label.cashReserves));
		float budget = campaignBill / campaignMultiplier;
		Label.cashReserves -= campaignBill;
		Label.monthlyExpenses += campaignBill;

		// The A-side goes to market and chases the chart; the B-side ships on the flip but is not
		// worked as its own record. Both come off the shelf.
		bool released = CompetitorManager.Instance?.ReleasePlayerRecord(
			Label, artist, release.Master.Record, budget, release.Master.ProductionCost, date) ?? false;
		if (!released) { Note($"\"{release.Master.SongTitle}\" failed to ship."); return; }
		NoteUnconsented(release.Master.Record, release.BSide?.Record?.recordId);
		int currentWeek = ChartManager.Instance.GetCurrentChartWeek();
		TrackConvictionSingle(release.Master.Record, date, currentWeek);
		TrackSceneConvictionRelease(release.Master, date, currentWeek);
		TrackConvictionBusinessRelease(release, date, currentWeek, campaignBill);

		release.Master.Released = true;
		masters.Remove(release.Master);
		if (release.BSide != null) {
			release.BSide.Released = true;
			masters.Remove(release.BSide);
			// It shipped on the flip -- record that so its repertoire line reads "out (B-side)" and not
			// "cut, not out yet". The B-side is never a market record of its own, so this is its only trace.
			if (release.BSide.Record?.recordId != null) shippedBSideRecordIds.Add(release.BSide.Record.recordId);
			// Publishing directive Part II §II.0: "a 45 has two sides, so it has two compositions." The
			// B-side's Record is about to be dropped for good, so its song-control facts are snapshotted
			// onto the A-side (the one Record that survives) before that happens -- MechanicalRoyaltyService
			// reads these for the life of the pressing instead of needing a second live Record.
			if (release.BSide.Record != null) {
				if (ActHistory.Enabled)
					ActHistory.AttachFlip(artist,release.Master.Record.recordId,
						ArtistManager.Instance?.GetArtist(release.BSide.ArtistId),release.BSide.Record);
				release.Master.Record.bSideMasterId = release.BSide.Record.masterId;
				release.Master.Record.bSideSongId = release.BSide.Record.songId;
				release.Master.Record.bSideSongSource = release.BSide.Record.songSource;
				release.Master.Record.bSidePublishingControl = release.BSide.Record.publishingControl;
				release.Master.Record.bSidePublishingControllerLabelId = release.BSide.Record.publishingControllerLabelId;
				release.Master.Record.bSidePublishingControllerArtistId = release.BSide.Record.publishingControllerArtistId;
				// Dealer-margin-and-flip directive §3.1: the rest of what the flip needs to be a complete
				// second identity, not just a mechanical-royalty source. bSideIsPlugSide starts false --
				// the disc ships as pressed, A-side plugged.
				release.Master.Record.bSideTitle = release.BSide.Record.title;
				release.Master.Record.bSideDurationSeconds = release.BSide.Record.durationSeconds;
			release.Master.Record.bSideMonoTakeEnsemble = release.BSide.Record.monoTakeEnsemble;
				release.Master.Record.bSidePrimaryGenre = release.BSide.Record.primaryGenre;
				release.Master.Record.bSideHookStrength = release.BSide.Record.hookStrength;
				release.Master.Record.bSideProductionQuality = release.BSide.Record.productionQuality;
				release.Master.Record.bSideDanceability = release.BSide.Record.danceability;
				release.Master.Record.bSideOriginality = release.BSide.Record.originality;
				release.Master.Record.bSideIsPlugSide = false;
			}
		}
		string flip = release.BSide != null ? $" b/w \"{release.BSide.SongTitle}\"" : "";
		Note($"RELEASED: \"{release.Master.SongTitle}\"{flip} by {artist.stageName} ({date.ToHeadlineString()}).");
		FlagSkipStop($"Release day: \"{release.Master.SongTitle}\" is out", EventType.RecordRelease);
		// The first record out is when the phone starts to matter (PlayerDesk.Phone). Said once, by the man who knows numbers.
		if (ReleasedRecords.Count() == 1)
			Note("The Fixer: \"From here on the phone's worth money. Shops ring when they sell out, jocks ring when they like it, " +
				"and nobody picks up while you're out. Pick your days on the road.\"");
	}

	// ========================================================================
	// THE FLIP (dealer-margin-and-flip directive §3)
	// ========================================================================

	// Weighted terms of flipPressure (directive §3.2). Sum to 1.0 so flipPressure reads as a 0-1
	// pressure before FlipWeeklyChanceCap turns it into an actual weekly probability. First-pass
	// constants -- the directive explicitly leaves the curve to be tuned against a real run's flip
	// rate (target "5-12% of released singles over a full run," directive §3.2).
	private const float FlipHookWeight = 0.35f;        // w1: the flip is simply the better side
	private const float FlipStallWeight = 0.45f;       // w2: the load-bearing term -- has it stalled?
	private const float FlipReachWeight = 0.10f;       // w3: somebody has to physically have the disc
	private const float FlipGenreFitWeight = 0.10f;    // w4: does the flip suit the panel better?
	private const int FlipStallRampStartWeeks = 2;      // stallTerm is 0 before this
	private const int FlipStallRampEndWeeks = 5;        // and maxed by this (directive §1.2/§3.2)
	private const float FlipWeeklyChanceCap = 0.05f;    // flipPressure=1.0 is still only a 1-in-20 week
	private const float FlipSplitActionShare = 0.35f;   // of a real flip EVENT, how often it's split action vs. a full reversal
	private const float FlipSplitActionPremium = 0.06f; // split action's bounded lift atop max(plug, flip) (directive §3.3.2)

	/// <summary>Directive §3.4: the synthetic key a won "work the flip" Rolodex pitch writes advocacy
	/// under (see PlayerDesk.RolodexVerbs.ResolveWorkTheFlip). Never the record's own recordId, so a
	/// won flip pitch can never inflate the plug side's real chart candidacy (invariant 3.5.1) --
	/// CheckWeeklyFlip below is the only reader, via StationAdvocacyService.ActiveAdvocacy exactly as
	/// any other advocacy is read.</summary>
	private static string FlipAdvocacyKey(string recordId) => recordId + "|flip";

	/// <summary>Once a record's one flip (invariant 4) has actually happened, any outstanding
	/// "work the flip" advocacy for it is moot -- forget it rather than let it sit in
	/// StationAdvocacyService until it ages out on its own.</summary>
	private static void ForgetFlipAdvocacy(string recordId, IEnumerable<RadioStation> stations) {
		StationAdvocacyService advocacy = ChartManager.Instance?.Advocacy;
		if (advocacy == null) return;
		string key = FlipAdvocacyKey(recordId);
		foreach (RadioStation s in stations) {
			StationAdvocacy a = advocacy.Find(key, s.stationId);
			if (a != null) advocacy.Forget(a);
		}
	}

	/// <summary>
	/// Directive §3.2: one roll per player single per week, while it's alive (retirement already drops
	/// a record out of ReleasedRecords), hasn't already resolved a flip (invariant 4), and hasn't
	/// already broken (peakPosition inside the main chart body) -- the flip decides which side works,
	/// it doesn't reverse an established hit. Gated hard on servicing: "nothing gets played that nobody
	/// has been sent" is the same invariant the promo directive already enforces via IsServiced.
	/// </summary>
	private void CheckWeeklyFlip() {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		if (week == lastFlipCheckWeek) return;
		lastFlipCheckWeek = week;

		List<RadioStation> reporterStations = (ChartManager.Instance?.AllReporterStations ?? Enumerable.Empty<RadioStation>()).ToList();
		if (reporterStations.Count == 0) return;

		foreach (RecordRuntimeData rec in ReleasedRecords.ToList()) {
			Record r = rec.baseRecord;
			string recordId = r?.recordId;
			if (recordId == null) continue;
			if (r.format != ReleaseFormat.Single || string.IsNullOrEmpty(r.bSideSongId)) continue;
			if (flipResolvedRecordIds.Contains(recordId)) continue;
			if (rec.peakPosition > 0 && rec.peakPosition <= 40) continue; // already broke -- not flip material

			List<RadioStation> serviced = reporterStations.Where(s => IsServiced(recordId, s.stationId)).ToList();
			if (serviced.Count == 0) continue; // no servicing, no flip

			int firstServicedWeek = servicing.Where(s => s.RecordId == recordId).Select(s => s.Week).DefaultIfEmpty(week).Min();
			// Climbing = debuted this week or moved up since last week. "A record already climbing was
			// left alone" (directive §1.2) -- stallTerm stays at zero for it regardless of how long it's
			// been serviced.
			bool climbing = rec.currentPosition > 0 && (rec.lastWeekPosition == 0 || rec.currentPosition < rec.lastWeekPosition);
			float stallTerm = climbing ? 0f
				: Mathf.Clamp(Mathf.InverseLerp(FlipStallRampStartWeeks, FlipStallRampEndWeeks, week - firstServicedWeek), 0f, 1f);
			float hookDelta = Mathf.Max(0f, r.bSideHookStrength - r.hookStrength);
			float reachTerm = Mathf.Clamp(serviced.Count / (float)reporterStations.Count, 0f, 1f);
			float genreFitDelta = serviced.Average(s =>
				StationNetwork.FormatFitForGenre(r.bSidePrimaryGenre, s.format) - StationNetwork.FormatFitForGenre(r.primaryGenre, s.format));
			// Directive §3.4: "work the flip" is player agency ON TOP of the weather above, not another
			// slice of the weighted mix -- additive, the same way a won Rolodex pitch is always an ADD-ON
			// to a station's candidacy rather than a re-weighted term in it (StationNetwork.Candidacy).
			// Bounded by Grant's own inputs (PitchAdvocacyBase + influence + a counter bonus, well under
			// 0.3), so it moves the odds, it doesn't guarantee them.
			float workedFlipBoost = 0f;
			foreach (RadioStation s in serviced) {
				float boost = ChartManager.Instance?.Advocacy.ActiveAdvocacy(FlipAdvocacyKey(recordId), s.stationId) ?? 0f;
				if (boost > workedFlipBoost) workedFlipBoost = boost;
			}

			float flipPressure = FlipHookWeight * hookDelta + FlipStallWeight * stallTerm
				+ FlipReachWeight * reachTerm + FlipGenreFitWeight * genreFitDelta + workedFlipBoost;
			if (GameRandom.Randf() >= Mathf.Clamp(flipPressure, 0f, 1f) * FlipWeeklyChanceCap) continue; // nothing -- the overwhelming default

			if (GameRandom.Randf() < FlipSplitActionShare) ApplySplitAction(r); else ReverseSides(r);
			flipResolvedRecordIds.Add(recordId);
			ForgetFlipAdvocacy(recordId, reporterStations);
			Changed?.Invoke();
		}
	}

	/// <summary>Directive §3.3.2: "both sides get play in different markets." A bounded, one-time lift
	/// on the record's own appeal terms -- max(plug, flip) plus a small capped premium -- rather than a
	/// second source of units; every consumer already reads these fields off the live Record (directive
	/// §3.1), so raising them here is the whole implementation.</summary>
	private void ApplySplitAction(Record r) {
		r.hookStrength = Mathf.Clamp(Mathf.Max(r.hookStrength, r.bSideHookStrength) + FlipSplitActionPremium, 0f, 1f);
		r.productionQuality = Mathf.Clamp(Mathf.Max(r.productionQuality, r.bSideProductionQuality) + FlipSplitActionPremium, 0f, 1f);
		Note($"Split action: \"{r.title}\" is getting played both ways -- \"{r.bSideTitle}\" is picking up spins of its own.");
	}

	/// <summary>Directive §3.3.3: "the sides reverse." A field swap between the plug side and its
	/// bSide* snapshot -- title, genre, and every musical-performance field a chart, a shop shelf or a
	/// Rolodex log line reads. bSideIsPlugSide flips so the record's own history remembers it happened.
	/// Consciously does NOT touch songId/publishing control: both compositions are charged their
	/// mechanical on every sale regardless of which one is nominally "the flip" (see BookSale).</summary>
	private void ReverseSides(Record r) {
		string oldTitle = r.title;
		(r.title, r.bSideTitle) = (r.bSideTitle, r.title);
		(r.durationSeconds, r.bSideDurationSeconds) = (r.bSideDurationSeconds, r.durationSeconds);
		(r.monoTakeEnsemble, r.bSideMonoTakeEnsemble) = (r.bSideMonoTakeEnsemble, r.monoTakeEnsemble);
		(r.primaryGenre, r.bSidePrimaryGenre) = (r.bSidePrimaryGenre, r.primaryGenre);
		(r.hookStrength, r.bSideHookStrength) = (r.bSideHookStrength, r.hookStrength);
		(r.productionQuality, r.bSideProductionQuality) = (r.bSideProductionQuality, r.productionQuality);
		(r.danceability, r.bSideDanceability) = (r.bSideDanceability, r.danceability);
		(r.originality, r.bSideOriginality) = (r.bSideOriginality, r.originality);
		r.bSideIsPlugSide = !r.bSideIsPlugSide;
		if (ActHistory.Enabled && r.bSideIsPlugSide)
			ActHistory.Reverse(ArtistManager.Instance?.GetArtist(r.artistId),r.recordId,TimeManager.Instance.CurrentDate);
		Note($"THE FLIP: \"{oldTitle}\" gets turned over -- the trade sheets are calling it \"{r.title}\" now.");
	}

	/// <summary>Directive §3.4 (desk verb availability): true when "reverse the sides" is a real
	/// option on this single right now -- the same floor CheckWeeklyFlip enforces for the weather
	/// version, minus the roll. Exposed so the UI can gate the button instead of duplicating the
	/// checks ReverseTheSidesManually re-validates (and gives real messages for) anyway.</summary>
	public bool CanReverseTheSides(string recordId) {
		RecordRuntimeData rec = ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId);
		Record r = rec?.baseRecord;
		if (r == null || r.format != ReleaseFormat.Single || string.IsNullOrEmpty(r.bSideSongId)) return false;
		if (flipResolvedRecordIds.Contains(recordId)) return false;
		if (rec.peakPosition > 0 && rec.peakPosition <= 40) return false;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		return servicing.Any(s => s.RecordId == recordId && week - s.Week <= ServicingDecayWeeks);
	}

	/// <summary>
	/// Directive §3.4: the label's own decision to reverse the sides, instead of waiting on
	/// CheckWeeklyFlip's weekly roll -- "the correct move once the trade sheets have already told you."
	/// Costs a re-press at repress rate (directive §3.3.3: "PressingCost(qty, isRepress: true) already
	/// does this") struck entirely as promo -- reused wholesale via OrderPressing, since HasBeenPressed
	/// is already true for anything in ReleasedRecords, so the cap-free all-promo repress path is just
	/// sitting there -- and a re-service: every station already holding the disc gets its servicing
	/// clock reset, the same signal a fresh mailing sends, so the switch actually registers with them
	/// instead of sitting unannounced on a desk. One flip per record (invariant 4): this consumes it
	/// exactly like the weather-driven version does.
	/// </summary>
	public bool ReverseTheSidesManually(string recordId, out string message) {
		message = "";
		if (Label == null) { message = "You don't have a label yet."; return false; }
		if (!RequireHome(out message)) return false;
		RecordRuntimeData rec = ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId);
		Record r = rec?.baseRecord;
		if (r == null) { message = "No such single in the market."; return false; }
		if (r.format != ReleaseFormat.Single || string.IsNullOrEmpty(r.bSideSongId)) {
			message = "There's no flip side to reverse."; return false;
		}
		if (flipResolvedRecordIds.Contains(recordId)) { message = "It's already had its flip -- one to a customer."; return false; }
		if (rec.peakPosition > 0 && rec.peakPosition <= 40) { message = "It already broke. Reversing a hit is how you throw one away."; return false; }

		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		List<string> servicedStationIds = servicing
			.Where(s => s.RecordId == recordId && week - s.Week <= ServicingDecayWeeks)
			.Select(s => s.StationId).ToList();
		if (servicedStationIds.Count == 0) { message = "Nobody's even got a copy of it yet -- service it before you reverse it."; return false; }

		int qty = MinimumPressRun(recordId);
		if (!OrderPressing(recordId, qty, qty, out string orderMessage)) { message = orderMessage; return false; }

		string oldTitle = r.title;
		ReverseSides(r);
		flipResolvedRecordIds.Add(recordId);
		ForgetFlipAdvocacy(recordId, ChartManager.Instance?.AllReporterStations ?? Enumerable.Empty<RadioStation>());

		foreach (string stationId in servicedStationIds) {
			RecordServicing row = FindServicingRow(recordId, stationId);
			ServiceStation(recordId, stationId, row?.Conviction ?? MailingServicedConviction, ServicingSource.Mailed);
		}

		message = $"{orderMessage} \"{oldTitle}\" is off the plug side -- \"{r.title}\" is what ships from here.";
		Changed?.Invoke();
		return true;
	}

	// ========================================================================
	// RETURNS -- Part C (dealer-margin-and-flip directive §4): R1, dead consignment comes back;
	// R2, one-stop carton returns.
	// ========================================================================

	private const int ReturnDeadDaysMin = 42;  // 6 weeks -- a cold account's patience runs out
	private const int ReturnDeadDaysMax = 56;  // 8 weeks -- a warm account's patience runs longer
	// A one-time dip the moment the shop actually has to ask -- "refusing costs relationship." The
	// ongoing cost is mechanical, not a repeating stat drain: ValidateStopAction below won't let a
	// dead lot's stop take a fresh one until AcceptReturn clears it.
	private const float ReturnRequestRelationshipPenalty = 0.05f;
	// "Less a small scuff/sleeve loss (~5%) written off as damaged goods" (directive §4, R1).
	public const float ReturnScuffLossFraction = 0.05f;

	/// <summary>
	/// Directive §4, R1: "a ConsignmentLot that has not sold in weeks sits in stop.OnHand forever and
	/// nothing ever asks for it back." Weekly. The same TrunkDecayPerDay curve ProcessTrunkDay already
	/// applies means a lot this old is selling next to nothing anyway, so DaysSinceRestock (already
	/// tracked, already reset on every restock) IS "hasn't sold in weeks" -- no separate clock needed.
	/// Gated on relationship: a good account is patient (the long end of the 6-8 week band), a cold
	/// one is not.
	/// </summary>
	private void CheckWeeklyReturns() {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		if (week == lastReturnCheckWeek) return;
		lastReturnCheckWeek = week;

		foreach (PlayerStop stop in EnsureStops().Values) {
			if (stop.OnHand.Count == 0) continue;
			int deadDays = Mathf.RoundToInt(Mathf.Lerp(ReturnDeadDaysMin, ReturnDeadDaysMax, Mathf.Clamp(stop.Relationship, 0f, 1f)));
			foreach (ConsignmentLot lot in stop.OnHand.Values) {
				if (lot.Remaining <= 0 || lot.ReturnRequested || lot.DaysSinceRestock < deadDays) continue;
				lot.ReturnRequested = true;
				stop.Relationship = Mathf.Max(0f, stop.Relationship - ReturnRequestRelationshipPenalty);
			}
		}

		// R2: a carton whose window has closed is no longer returnable -- drop it rather than let the
		// list grow without bound. Whatever fraction of the allowance was never exercised is simply gone,
		// exactly as an unexercised real-world return privilege would be.
		oneStopCartonSales.RemoveAll(sale => week > sale.ExpiresWeek || sale.Returned >= sale.ReturnableUnits);
	}

	/// <summary>Everything currently sitting dead across the player's accounts, for the office readout.</summary>
	public IEnumerable<(string StopId, string StopName, string CityName, string RecordId, string Title, int Remaining)> PendingReturns() {
		foreach (PlayerStop stop in EnsureStops().Values)
			foreach (var (recordId, lot) in ReportedCounterStock(stop))
				if (lot.ReturnRequested && lot.Remaining > 0)
					yield return (stop.StopId, stop.DisplayName, CityName(stop.CityId), recordId, TitleForRecord(recordId), lot.Remaining);
	}

	/// <summary>
	/// Directive §4, R1: take the dead stock back. No money moves -- ProcessTrunkDay only ever books a
	/// SALE (whichever terms the lot was placed on), never the placement itself, so there is nothing to
	/// reverse. Clears the lot and lifts the restock block ValidateStopAction enforces while
	/// ReturnRequested is set. From the office the shop ships it freight collect and it is stock again
	/// when it arrives, less the scuff/sleeve loss; PickUpCounterReturn brings it back in person.
	/// </summary>
	public bool AcceptReturn(string stopId, string recordId, out string message) => TakeReturn(stopId, recordId, false, out message);

	private bool TakeReturn(string stopId, string recordId, bool inPerson, out string message) {
		message = "";
		PlayerStop stop = GetStop(stopId);
		if (stop == null) { message = "No such account."; return false; }
		if (!stop.OnHand.TryGetValue(recordId, out ConsignmentLot lot) || !lot.ReturnRequested || lot.Remaining <= 0) {
			message = "Nothing's waiting to come back from there.";
			return false;
		}

		int deadUnits = lot.Remaining;
		if (!inPerson && ReturnFreightBlocked(stopId, deadUnits) is { } blocked) { message = blocked; return false; }
		int scuffed = ScuffedCopies(deadUnits, stopId, recordId);
		int returned = deadUnits - scuffed;
		OfficeReturn parcel = null;
		if (inPerson) ReturnToOfficeStock(recordId, returned);
		else parcel = SendForReturn(stopId, recordId, deadUnits, returned);

		string title = TitleForRecord(recordId);
		lot.Remaining = 0;
		lot.Placed = 0;
		lot.DaysSinceRestock = 0;
		lot.SellThroughCarry = 0f;
		lot.ReturnRequested = false;
		LearnShopStock(stop);

		string lost = scuffed == 0 ? "" : $", {scuffed:N0} scuffed past selling";
		if (parcel != null) {
			message = returned == 0 ? $"None of \"{title}\" was fit to sell. The freight was ${parcel.Charge:F2}."
				: $"{stop.DisplayName} is sending back {returned:N0} of \"{title}\"{lost}. Freight ${parcel.Charge:F2}, due {LocalSceneRoomService.Date(parcel.ArrivalDay).ToHeadlineString()}.";
			Note(message);
			AddOfficePaper("Return receipt", message + " No money changes hands for the records.");
			Changed?.Invoke();
			return true;
		}
		Note($"Picked up {deadUnits:N0} of \"{title}\" from {stop.DisplayName} -- {returned:N0} fit to sell{lost}.");
		AddOfficePaper("Return receipt", $"{stop.DisplayName}: {deadUnits:N0} of “{title}” off the shelf, {returned:N0} back in stock{lost}. No money changes hands.");
		message = $"Picked up {returned:N0} of \"{title}\"{lost}.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>Every carton still inside its return window, for the office readout.</summary>
	public IEnumerable<(string SaleId, string StopName, string CityName, string Title, int Returnable, int ExpiresInWeeks)> PendingOneStopReturns() {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		foreach (OneStopCartonSale sale in oneStopCartonSales) {
			int left = sale.ReturnableUnits - sale.Returned;
			if (left <= 0) continue;
			PlayerStop stop = GetStop(sale.StopId);
			if (stop == null) continue;
			yield return (sale.SaleId, stop.DisplayName, CityName(stop.CityId), TitleForRecord(sale.RecordId), left, Mathf.Max(0, sale.ExpiresWeek - week));
		}
	}

	/// <summary>
	/// Directive §4, R2: exercise some or all of a carton's return privilege. Units come back into
	/// inventory less the scuff loss; every money and royalty effect reverses its PROPORTIONAL share of
	/// what the original sale booked (Returned-units / Quantity), never a live recomputation, so a later
	/// royalty-rate change can't retroactively change what a return is worth. The credit lands against
	/// the outstanding WholesaleReceivable this carton was billed on first -- period behaviour, "it sent
	/// the records back and cleared the debt" -- and only the remainder (or all of it, for a COD carton
	/// that never had a receivable) comes out of cash directly.
	///
	/// Chart credit does not rewrite history (directive §4, R2 asymmetry): the units already swept into
	/// a settled week's survey stand, so this dings the CURRENT week's weeklyTrunkUnits tally instead,
	/// floored at zero, rather than reaching back into a week that's already closed. Without this, a
	/// carton sale plus an immediate return would be a free chart hype.
	/// </summary>
	public bool ExerciseOneStopReturn(string saleId, int unitsToReturn, out string message) {
		message = "";
		OneStopCartonSale sale = oneStopCartonSales.FirstOrDefault(s => s.SaleId == saleId);
		if (sale == null) { message = "No such carton on the books."; return false; }
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		int remainingAllowance = sale.ReturnableUnits - sale.Returned;
		if (week > sale.ExpiresWeek || remainingAllowance <= 0) {
			oneStopCartonSales.Remove(sale);
			message = "That return window's closed.";
			return false;
		}
		int units = Mathf.Clamp(unitsToReturn, 1, remainingAllowance);
		if (ReturnFreightBlocked(sale.StopId, units) is { } blocked) { message = blocked; return false; }
		float fraction = units / (float)sale.Quantity;
		NoteOneStopStock(GetStop(sale.StopId), sale.RecordId, -units);

		int scuffed = ScuffedCopies(units, sale.StopId, sale.RecordId);
		int backToStock = units - scuffed;
		OfficeReturn parcel = SendForReturn(sale.StopId, sale.RecordId, units, backToStock);
		string due = LocalSceneRoomService.Date(parcel.ArrivalDay).ToHeadlineString();

		float grossRev = sale.GrossTotal * fraction;
		float royaltyPaidRev = sale.RoyaltyPaidTotal * fraction;
		float recoupedRev = sale.RecoupedTotal * fraction;
		float mechanicalRev = sale.MechanicalTotal * fraction;
		float netRev = grossRev - royaltyPaidRev - mechanicalRev;

		SimulatedArtist artist = sale.ArtistId != null ? ArtistManager.Instance?.GetArtist(sale.ArtistId) : null;
		if (artist != null) {
			RoyaltyAccounts.Adjust(artist, Label.labelId, recoupedRev);
			artist.totalRoyaltyEarnings = Mathf.Max(0f, artist.totalRoyaltyEarnings - royaltyPaidRev);
		}

		// The shop is owed what it paid; the royalties on those copies come off whatever is still unpaid.
		float struck = ForgiveRoyalty(sale.ArtistId, royaltyPaidRev);
		float mechanicalStruck = ForgiveRoyalty("", mechanicalRev);
		struck += mechanicalStruck + ForgiveRoyalty(sale.ArtistId, mechanicalRev - mechanicalStruck);
		Label.monthlyExpenses -= struck;
		float credit = netRev + struck;

		float remainingCredit = credit;
		if (!sale.WasCod) {
			string distributorId = $"onestop_{sale.StopId}";
			int matchIndex = Label.wholesaleReceivables.FindIndex(r => r.DistributorId == distributorId);
			if (matchIndex >= 0) {
				WholesaleReceivable receivable = Label.wholesaleReceivables[matchIndex];
				float against = Mathf.Min(remainingCredit, receivable.Amount);
				receivable.Amount -= against;
				Label.outstandingWholesaleReceivables = Mathf.Max(0f, Label.outstandingWholesaleReceivables - against);
				remainingCredit -= against;
				if (receivable.Amount <= 0.01f) Label.wholesaleReceivables.RemoveAt(matchIndex);
				else Label.wholesaleReceivables[matchIndex] = receivable;
			}
		}
		Label.cashReserves -= remainingCredit;

		RecordRuntimeData rec = ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == sale.RecordId);
		if (rec != null) rec.lifetimeLabelNet -= netRev;
		OweProducerPoints(RecordOrMaster(sale.RecordId), -grossRev);

		weeklyTrunkUnits.TryGetValue(sale.RecordId, out int runningUnits);
		weeklyTrunkUnits[sale.RecordId] = Mathf.Max(0, runningUnits - units);

		sale.Returned += units;
		string title = TitleForRecord(sale.RecordId);
		PlayerStop stop = GetStop(sale.StopId);
		CountRegionalTrunkSale(sale.RecordId, stop, -units);
		string cashNote = remainingCredit > 0.5f ? $", ${remainingCredit:N0} out of cash" : " -- absorbed against what they still owed";
		AddOfficePaper("Returned goods memo", $"{stop?.DisplayName ?? "The one-stop"}: carton {sale.SaleId}, {units:N0} of “{title}”. " +
			$"Credit ${credit:F2}: ${credit - remainingCredit:F2} against their open invoice, ${remainingCredit:F2} paid out. " +
			$"{backToStock:N0} on the way back, due {due}, {scuffed:N0} scuffed. Freight ${parcel.Charge:F2}. {sale.ReturnableUnits - sale.Returned:N0} still returnable.");
		Note($"{stop?.DisplayName ?? "The one-stop"} returned {units:N0} of \"{title}\" -- {backToStock:N0} due {due}, {scuffed:N0} scuffed{cashNote}. Freight ${parcel.Charge:F2}.");
		message = $"{units:N0} of \"{title}\" returned -- {backToStock:N0} due {due}. Freight ${parcel.Charge:F2}.";
		if (sale.Returned >= sale.ReturnableUnits) oneStopCartonSales.Remove(sale);
		Changed?.Invoke();
		return true;
	}

	// ========================================================================
	// SHARED
	// ========================================================================

	internal const int AshtrayCapacity = 7;
	private int ashtrayDay, ashtrayBatches;
	internal int AshtrayBatches => ashtrayDay == SceneDay ? ashtrayBatches : 0;

	/// <summary>
	/// Kills time at the desk without doing work -- the day still burns. This is how you wait for the
	/// clubs to open (they don't get going until the evening) instead of being forced into an industry
	/// meet just to move the clock. Hours are clamped to what's left in the day, overtime included.
	/// </summary>
	/// <param name="stopForCallers">The desk's own WAIT buttons: stop when the phone rings or somebody knocks (PlayerDesk.Callers),
	/// so he can pick up. Scripts and bots wait the whole time and answer as they go.</param>
	public bool PassTime(int hours, out string message, bool stopForCallers = false) {
		if (InStudio) { message = "The paid studio date is still running. Take a break in the room, finish, or abandon the date first."; return false; }
		if (Label == null) { message = "You don't have a label yet."; return false; }
		TimeManager time = TimeManager.Instance;
		if (time == null) { message = "No clock."; return false; }
		int spend = WaitMinutes(hours) / 60;
		if (spend <= 0) { message = "The day's already gone -- turn in for the night."; return false; }
		int start = NowMinute;
		if (stopForCallers && WaitUntilCaller(spend * 60, out message)) {
			CreditConvictionWait(NowMinute - start);
			FillAshtrayAfterWait(start);
			TeachFirstLongWait(NowMinute - start);
			Changed?.Invoke(); return true;
		}
		using (AtTheDesk()) time.SpendHours(spend, allowOvertime: true);
		CreditConvictionWait(NowMinute - start);
		if (stopForCallers) {
			FillAshtrayAfterWait(start);
			TeachFirstLongWait(NowMinute - start);
		}
		message = $"You let {spend} hour{(spend == 1 ? "" : "s")} go by.";
		Changed?.Invoke();
		return true;
	}

	private void FillAshtrayAfterWait(int start) {
		if (!AtHome || NowMinute <= start) return;
		ashtrayBatches = Math.Min(AshtrayCapacity, AshtrayBatches + 1);
		ashtrayDay = SceneDay;
	}

	internal int WaitMinutes(int hours) => Math.Clamp(hours, 0, TimeManager.Instance?.HoursRemainingWithOvertime ?? 0) * 60;

	/// <summary>Hours between now and a target hour of the day (0 if it's already past).</summary>
	public int HoursUntil(int targetHour) =>
		Mathf.Max(0, targetHour - (TimeManager.Instance?.CurrentHour ?? targetHour));

	/// <summary>Spend sub-hour time. The clock now carries a minute hand, so a 25-minute call moves the
	/// visible time by 25 minutes instead of vanishing into an accumulator the player could not see.
	/// Returns false (without moving the clock) if the action does not fit in what is left of the day.</summary>
	private bool SpendMinutes(int minutes) => TimeManager.Instance?.SpendMinutes(minutes) ?? false;

	private bool Require(int hours, out string message) => RequireMinutes(hours * 60, out message);

	/// <summary>"15m", "2h", "1h 30m": how a task's length is written on buttons and in results.</summary>
	public static string TaskTime(int minutes) => minutes < 60 ? $"{minutes}m"
		: minutes % 60 == 0 ? $"{minutes / 60}h" : $"{minutes / 60}h {minutes % 60}m";

	private bool RequireMinutes(int minutes, out string message) {
		if (InStudio) { message = "Finish or abandon the active studio date before starting another desk job."; return false; }
		if (Label == null) { message = "You don't have a label yet."; return false; }
		if (IsGameOver) { message = "The label has folded -- load a save to keep playing."; return false; }
		if (TimeManager.Instance == null) { message = "No clock."; return false; }
		if (!TimeManager.Instance.CanAffordMinutes(minutes)) {
			message = $"This takes {TaskTime(minutes)} and won't fit before the {TimeManager.Instance.HardStopTime} hard stop. It will be available tomorrow.";
			return false;
		}
		message = string.Empty;
		return true;
	}

	private void Spend(int hours) => TimeManager.Instance?.SpendHours(hours, allowOvertime: true);

	private void Note(string entry) {
		GameDate date = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		entry = entry?.Replace(" -- ", " — ");
		log.Insert(0, $"{date.ToShortString()}  {entry}");
		if (log.Count > 60) log.RemoveAt(log.Count - 1);
		// The LEDGER badge is for news, not for echoes of what the player just clicked (playtest 2026-11-04: it reached 60,
		// nearly all "Waited until the announced start" and the like, and the player stopped reading it).
		if (TimeManager.Instance?.TurningTheDay == true || announcingCallbacks)
			UnreadLogCount = Mathf.Min(UnreadLogCount + 1, log.Count);
		GD.Print($"[Desk] {entry}");
	}

	public void MarkLogRead() => UnreadLogCount = 0;

	// ========================================================================
	// THE BOOKS
	// ========================================================================

	private void OnWeekEnded(GameDate date) {
		if (Label == null) return;
		UpdateRenown();
		LogWeeklyPlayerOutcomes();
		// The week's radio plays of the label's songs, logged for the performing-rights statement.
		LogPerformanceWeek();
		// Rooms become known for the label's records cut there: note how they charted this week.
		UpdateStudioHits(date);
		UpdateStudioMarketHits(date);
		// Rolodex settlement lands before the books are drawn up so any payola penalty shows in this
		// week's Cash figure: expire spent advocacy, apply busts, settle the pitches you staked your
		// word on against what the records actually sold.
		ProcessRolodexWeek();
		// The Band Room: expire stale visits, raise fact-backed requests, run the road bookings.
		ProcessBandRoomWeek(date);
		// The plant collects on a due credit run before the settlement snapshot -- certain, not a dice
		// roll, so it shows in this week's Cash the same as any other bill (directive §11).
		SettlePlantCreditIfDue();
		// The wholesale channel (what cleared through stores this week), then the trunk folded on top so the
		// write-up covers the whole week's business, not only wholesale. Trunk carries no manufacturing (pressed
		// and paid up front) and no distributor skim; its full net counts as earned, and the consignment slice
		// (weeklyTrunkHeld) is earned-but-not-yet-banked, so it sits alongside wholesale credit deferral.
		long wholesaleUnits = ReleasedRecords.Sum(record => (long)record.regionalData.Values.Sum(data => Mathf.Max(0, data.unitsSoldThisWeek)));
		// The runner's cut and the mechanical royalty are already OUT of every dollar credited to cash or
		// held at a stop (BookSale) -- subtract both here too, or Earned/Banked would overstate what the
		// label actually kept this week.
		float trunkNet = weeklyTrunkGross - weeklyTrunkRoyalty - weeklyRunnerCommission - weeklyMechanicalRoyalty;
		BookConvictionPublishingWeek(date, trunkNet);
		AccruePlayerExciseWeek(ChartManager.Instance?.GetCurrentChartWeek() ?? 0, Label.weeklyGrossRevenue + weeklyTrunkGross, date);
		float cash = Label.cashReserves;
		books.Insert(0, new WeekBooks {
			Week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0,
			Date = date,
			Units = wholesaleUnits + weeklyTrunkUnitsSold,
			Gross = Label.weeklyGrossRevenue + weeklyTrunkGross,
			ManufacturingCost = Label.weeklyCogs,
			DistributionSkim = Label.weeklyDistributionSkim,
			ArtistRoyalty = Label.weeklyArtistRoyalty + weeklyTrunkRoyalty,
			Earned = Label.weeklyNetRevenue + trunkNet,
			Deferred = Label.weeklyWholesaleDeferred + Office.DistributorHeldThisWeek,
			Collected = Label.weeklyWholesaleCollected + Office.ChecksCleared,
			TrunkHeld = weeklyTrunkHeld,
			RunnerCommission = weeklyRunnerCommission,
			MechanicalRoyalty = weeklyMechanicalRoyalty,
			// What the records earned this week, less what went out on credit and what the towns are still
			// holding on consignment, plus what old invoices finally paid. This is the figure that moved the
			// bank balance: wholesale net-of-deferral plus the trunk's spot-cash slice (net minus held).
			Banked = (Label.weeklyNetRevenue - Label.weeklyWholesaleDeferred - Office.DistributorHeldThisWeek + Label.weeklyWholesaleCollected + Office.ChecksCleared)
				+ (trunkNet - weeklyTrunkHeld) + Catalog.KeptThisWeek, // royalties earned by others but still in the drawer
			Outstanding = Label.outstandingWholesaleReceivables + DistributorAccountDue,
			Cash = cash
		});
		if (books.Count > 120) books.RemoveAt(books.Count - 1);
		weeklyTrunkUnitsSold = 0;
		weeklyTrunkGross = 0f;
		weeklyTrunkRoyalty = 0f;
		weeklyTrunkHeld = 0f;
		weeklyRunnerCommission = 0f;
		weeklyMechanicalRoyalty = 0f;
		Catalog.KeptThisWeek = 0f;
		Office.ChecksCleared = 0f;
		Office.DistributorHeldThisWeek = 0f;
		lastSnapshotCash = cash;
		Changed?.Invoke();
	}

	/// <summary>Write major player-record changes into the office log after the chart settles, so the
	/// Morning Paper can carry them even when the player skips over Friday.</summary>
	private void LogWeeklyPlayerOutcomes() {
		foreach (RecordRuntimeData record in ReleasedRecords) {
			if (record?.baseRecord == null) continue;
			string title = TitleForRecord(record.baseRecord.recordId);
			if (record.currentPosition > 0 && record.lastWeekPosition <= 0)
				Note($"CHART DEBUT: \"{title}\" enters the Hot 100 at #{record.currentPosition}.");
			else if (record.currentPosition == 1 && record.lastWeekPosition != 1)
				Note($"CHART RESULT: \"{title}\" reaches #1 on the Hot 100.");
			else if (record.currentPosition > 0 && record.lastWeekPosition > 0
				&& Math.Abs(record.currentPosition - record.lastWeekPosition) >= 10)
				Note($"CHART MOVE: \"{title}\" moved from #{record.lastWeekPosition} to #{record.currentPosition}.");

			if (record.regionalData == null) continue;
			foreach (var pair in record.regionalData) {
				RegionalRecordData region = pair.Value;
				if (region?.stationsDropped != true || region.stationDropAge != record.weeksSinceRelease) continue;
				string regionName = ChartManager.Instance?.GetRegionById(pair.Key)?.regionName ?? pair.Key;
				Note($"RADIO DROP: stations in {regionName} moved \"{title}\" out of current rotation.");
			}
		}
	}

	/// <summary>The receivables book: what each house owes and when its terms run out.</summary>
	public IEnumerable<(string HouseName, string RegionName, float Amount, int WeeksAway)> OutstandingInvoices() {
		if (Label == null) yield break;
		int currentWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		IReadOnlyList<IndependentDistributor> houses =
			CompetitorManager.Instance?.GetIndependentDistributors() ?? Array.Empty<IndependentDistributor>();
		foreach (WholesaleReceivable receivable in Label.wholesaleReceivables.OrderBy(entry => entry.DueWeek)) {
			IndependentDistributor house = houses.FirstOrDefault(candidate => candidate.distributorId == receivable.DistributorId);
			yield return (
				house?.distributorName ?? "a house",
				ChartManager.Instance?.GetRegionById(house?.regionId)?.regionName ?? "?",
				receivable.Amount,
				Mathf.Max(0, receivable.DueWeek - currentWeek));
		}
	}

	/// <summary>Directive §8's "factor the paper": a house's better reliability (it actually pays what it
	/// owes) is worth more to whoever's buying the risk off you, so the discount reads off that same
	/// field rather than a flat number -- 70-85¢ on the dollar, same range the directive names.</summary>
	private static float FactorRate(IndependentDistributor house) =>
		Mathf.Clamp(Mathf.Lerp(0.70f, 0.85f, house?.reliability ?? 0.5f), 0.70f, 0.85f);

	/// <summary>The rate a given row of <see cref="OutstandingInvoices"/> would factor at, for the UI to
	/// show before the player commits.</summary>
	public float FactorRatePreview(int outstandingIndex) {
		var ordered = OrderedReceivables();
		if (outstandingIndex < 0 || outstandingIndex >= ordered.Count) return 0f;
		return FactorRate(HouseFor(ordered[outstandingIndex].Receivable.DistributorId));
	}

	private List<(WholesaleReceivable Receivable, int Index)> OrderedReceivables() =>
		(Label?.wholesaleReceivables ?? new List<WholesaleReceivable>())
			.Select((r, i) => (Receivable: r, Index: i)).OrderBy(t => t.Receivable.DueWeek).ToList();

	private IndependentDistributor HouseFor(string distributorId) =>
		(CompetitorManager.Instance?.GetIndependentDistributors() ?? Array.Empty<IndependentDistributor>())
			.FirstOrDefault(h => h.distributorId == distributorId);

	/// <summary>
	/// Directive §8: "sell the receivable at 70-85¢ now" -- one of the four buttons the first-hit squeeze
	/// needs (starve the hit and die famous need no new mechanic; master-lease/P&amp;D is §9). Indexes into
	/// the same order <see cref="OutstandingInvoices"/> shows, so the UI can factor the row it's looking
	/// at. The discount books as a real write-off, same ledger a house's own short-pay uses -- the
	/// certainty and the immediacy are what you're buying.
	/// </summary>
	public bool FactorReceivable(int outstandingIndex, out string message) {
		message = null;
		if (Label == null) { message = "You don't have a label yet."; return false; }
		var ordered = OrderedReceivables();
		if (outstandingIndex < 0 || outstandingIndex >= ordered.Count) { message = "No such invoice to factor."; return false; }
		(WholesaleReceivable receivable, int originalIndex) = ordered[outstandingIndex];

		IndependentDistributor house = HouseFor(receivable.DistributorId);
		float rate = FactorRate(house);
		float cashNow = receivable.Amount * rate;
		string houseName = house?.distributorName ?? "the house";

		Label.wholesaleReceivables.RemoveAt(originalIndex);
		Label.outstandingWholesaleReceivables = Mathf.Max(0f, Label.outstandingWholesaleReceivables - receivable.Amount);
		Label.cashReserves += cashNow;
		Label.monthlyRevenue += cashNow;
		Label.lifetimeWholesaleWriteOffs += receivable.Amount - cashNow;

		Note($"Factored ${receivable.Amount:N0} owed by {houseName} for ${cashNow:N0} cash now ({rate:P0} on the dollar) -- someone else collects it, not you.");
		AddOfficePaper("Factoring slip", $"{houseName}'s ${receivable.Amount:F2} invoice sold for ${cashNow:F2}. It is off your books: nothing further to collect.");
		message = $"Sold that invoice for ${cashNow:N0} now, at {rate:P0} on the dollar.";
		Changed?.Invoke();
		return true;
	}

	// ========================================================================
	// LATE EXITS -- directive §9. Two front doors, both reusing machinery that already exists rather
	// than inventing a parallel deal brain: master lease/sale is a one-off transaction on a single
	// proven title (§9's "honorable success for an $800 company"); the P&D pitch below reuses the AI's
	// own DistributionDeal type and CompetitorManager plumbing (GenerateDealTerms, SelectDistributor,
	// the regional-evidence bar), with CompetitorManager's automatic courting/poaching loops now gated
	// off the player's label entirely (see the isPlayerOwned guards there) so nothing gets signed
	// without the player choosing to. "Own distribution arm" is out of scope for this pass -- it has no
	// existing AI-side type to build on and is a separate, later piece of work.
	// ========================================================================

	// Legacy master lease/sale (before early-game Phase 5): titles a save says were sold or leased through the old
	// cash-only buttons, which had no buyer behind them. Kept so those saves still read the title as out; nothing new
	// writes them -- every master deal now goes through PlayerDesk.MasterDeals with a real buyer.
	private readonly HashSet<string> soldMasterRecordIds = new(StringComparer.Ordinal);
	private readonly Dictionary<string, int> leasedMasterExpiryWeek = new(StringComparer.Ordinal);
	// "Once a one-stop knows the title" (§9) -- SellCartonToOneStop doesn't otherwise leave a mark on
	// the specific record sold (only on office PressStock and the stop's trust), so this is the one new
	// bit of bookkeeping the gate needs. Sticky once true -- a one-stop that has moved a title once
	// doesn't un-know it.
	private readonly HashSet<string> oneStopKnownRecordIds = new(StringComparer.Ordinal);

	/// <summary>Weeks a legacy (pre-Phase 5) lease ran; only old saves and the save probe use it.</summary>
	public const int MasterLeaseTermWeeks = 26;

	/// <summary>True while a title is out on a master deal (awaiting the buyer's release, leased, or sold), or on a
	/// legacy lease or sale from an older save -- the player's own sale verbs (PitchAtStop/ConsignAtStop/ServiceStop via
	/// ValidateStopAction, SellCartonToOneStop, ArtistBuyIn, OrderPressing) all refuse it.</summary>
	/// <summary>Not yours to work today: the master is out, a court has stopped the record, or you pulled it.</summary>
	public bool IsMasterOut(string recordId) => MasterGone(recordId) || RecordStopped(recordId);

	/// <summary>Sold, leased out or held under a master deal.</summary>
	public bool MasterGone(string recordId) {
		if (string.IsNullOrEmpty(recordId)) return false;
		if (MasterDealHolds(recordId) || soldMasterRecordIds.Contains(recordId)) return true;
		return leasedMasterExpiryWeek.TryGetValue(recordId, out int expiry)
			&& (ChartManager.Instance?.GetCurrentChartWeek() ?? 0) < expiry;
	}

	/// <summary>Whether this title has ever moved through a metro one-stop counter ("a one-stop already knows this one").</summary>
	public bool IsOneStopKnown(string recordId) => !string.IsNullOrEmpty(recordId) && oneStopKnownRecordIds.Contains(recordId);

	// P&D distribution deal: a pitch generates a real offer that sits on the desk until the player
	// decides. Only one live at a time -- walk away or sign before pursuing another.
	private DistributionDeal pendingDistributionOffer;
	public DistributionDeal PendingDistributionOffer => pendingDistributionOffer;
	public string PendingDistributionOfferDistributorName =>
		pendingDistributionOffer == null ? null : CompetitorManager.Instance?.GetLabel(pendingDistributionOffer.distributorId)?.labelName;

	/// <summary>
	/// Directive §9: the player's front door into a P&amp;D distribution deal -- CompetitorManager does
	/// all the real work (the same evidence bar, distributor pool, and term generator the AI's own
	/// courting loop used before it was gated off the player). A real pitch costs the sit-down whether
	/// or not anyone bites; failing the pre-checks (already under contract, outgrown the tier, no proof
	/// yet) costs nothing, since those are things the player can already tell from their own desk.
	/// </summary>
	public bool PursueDistributionDeal(out string message) {
		message = null;
		if (Label == null) { message = "You don't have a label yet."; return false; }
		if (pendingDistributionOffer != null) { message = "You've already got an offer on the table -- decide on that one first."; return false; }
		if (!RequireMinutes(DistributionDealMinutes, out message)) return false;

		bool consulted = false;
		DistributionDeal offer = CompetitorManager.Instance != null
			? CompetitorManager.Instance.PursueDistributionDeal(Label, out consulted, out message)
			: null;
		if (!consulted) { message ??= "No distribution office to pitch."; return false; } // pre-checks failed -- no hours spent

		SpendMinutes(DistributionDealMinutes);
		if (offer == null) {
			Note($"Made the rounds for a distribution deal -- {message}");
			Changed?.Invoke();
			return true;
		}

		PutDistributionOfferOnDesk(offer);
		string distributorName = CompetitorManager.Instance?.GetLabel(offer.distributorId)?.labelName ?? "A distributor";
		Note($"{distributorName} made an offer -- {message}");
		Changed?.Invoke();
		return true;
	}

	/// <summary>Signs the offer sitting on the desk. The advance comes by check; the monthly account and the
	/// renewal paper are in PlayerDesk.DistributionPapers.</summary>
	public bool AcceptDistributionOffer(out string message) {
		message = null;
		if (pendingDistributionOffer == null) { message = "No offer on the table."; return false; }
		DistributionDeal offer = pendingDistributionOffer;
		if (CompetitorManager.Instance?.SignDistributionDeal(Label, offer) != true) {
			message = "This offer can no longer be funded. You can decline it and seek a new offer.";
			return false;
		}
		string distributorName = CompetitorManager.Instance?.GetLabel(offer.distributorId)?.labelName ?? "the distributor";
		pendingDistributionOffer = null;
		string advance = CheckWord(Office.Checks.LastOrDefault(c => c.StopId == offer.distributorId && c.WrittenDay == SceneDay && c.NotIncome > 0f && !c.Credited));
		Note($"Signed with {distributorName} -- {offer.termWeeks}-week P&D deal.{advance}");
		message = $"Signed with {distributorName}.{advance}";
		Changed?.Invoke();
		return true;
	}

	/// <summary>Walks away from the offer on the desk. Costs nothing beyond the sit-down already spent
	/// pursuing it -- staying independent is always on the table.</summary>
	public bool DeclineDistributionOffer(out string message) {
		message = null;
		if (pendingDistributionOffer == null) { message = "No offer to walk away from."; return false; }
		Note("Passed on the distribution deal -- staying independent for now.");
		pendingDistributionOffer = null;
		message = "Passed.";
		Changed?.Invoke();
		return true;
	}

	// ========================================================================
	// SAVE / LOAD  (the player layer -- the AI world is restored separately by WorldStateService, world-first)
	// ========================================================================

	/// <summary>
	/// Snapshots the player's whole side of the desk into a plain, serializable object: the label, its
	/// cash and profile, the roster (by id), the songbook and repertoire, the books and the log, PLUS the
	/// full working state -- shelf masters, the release pipeline, pressed inventory, runs still at the
	/// plant, trunk consignment and what towns owe, where you are, and the loss clock -- and the player's
	/// released catalogue with its chart/regional state. The surrounding AI world is restored separately by
	/// <see cref="WorldStateService"/> (which runs first on load), so the roster and catalogue re-link
	/// against the saved world. See <see cref="SaveGameService"/>.
	/// </summary>
	public PlayerSaveData CaptureState() {
		if (Label == null) return null;
		PolarSongMetadataService.MigrateRecords(masters.Select(m => m.Record).Concat(
			(ChartManager.Instance?.GetAllRecords() ?? new List<RecordRuntimeData>()).Where(r => r.baseRecord.isPlayerOwned).Select(r => r.baseRecord)));
		var data = new PlayerSaveData {
            PencilledErrands = CapturePencilledErrands(),
            RenewalDiscussion = CaptureRenewalDiscussion(),
            ContractCommitments = CaptureContractCommitments(),
            RivalOffers = CaptureRivalOffers(),
            RivalCourtships = CaptureRivalCourtships(),
            SignedWatches = CaptureSignedWatches(),
            RoomTables = CaptureRoomTables(),
            Backer = CaptureBacker(),
            Lien = CaptureLien(),
            Fatigue = CaptureFatigue(),
            ConvictionDrawer = CaptureConvictionDrawer(),
            Demos = CaptureDemos(),
            MasterDeals = CaptureMasterDeals(),
            SongPlacements = CaptureSongPlacements(),
            Publishing = CapturePublishing(),
            RosterDepartures = CaptureRosterDepartures(),
            StudioVisits = CaptureStudioVisits(),
            StudioTrip = studioTrip?.Copy(),
            StudioHouseCrews = CaptureStudioHouseCrews(), StudioMarketHits = CaptureStudioMarketHits(),
			Label = LabelSaveData.From(Label),
            ScoutingKnowledge = CaptureScoutingKnowledge(),
            GeneratedProspectIds = generatedProspectIds.Count == 0 ? null : generatedProspectIds.OrderBy(id => id, StringComparer.Ordinal).ToList(),
            SceneInformation = CaptureSceneInformation(),
            SceneDiscoveries = sceneDiscoveries.Count == 0 ? null : sceneDiscoveries.Values.OrderBy(d => d.ArtistId, StringComparer.Ordinal).Select(LocalSceneRoomService.Copy).ToList(),
			RosterArtists = (Label.roster ?? new List<SimulatedArtist>()).ToList(),
			Songs = songs.Select(SongSaveData.From).ToList(),
			Repertoire = repertoire.ToDictionary(kv => kv.Key,
				kv => kv.Value.Select(RepertoireSaveData.From).ToList()),
			Rehearsals = rehearsals.Select(CoverRehearsalSaveData.From).ToList(),
			Session = PendingSessionSaveData.From(pendingSession),
			PolarObservations = PolarSongBehavior.UsePolarFitSelection ? PolarPlayerPerception.Capture() : null,
			ShippedBSideRecordIds = shippedBSideRecordIds.ToList(),
			FlipResolvedRecordIds = flipResolvedRecordIds.ToList(),
			BreakoutNoticesShown = breakoutNoticesShown.ToList(),
			LastFlipCheckWeek = lastFlipCheckWeek,
			LastReturnCheckWeek = lastReturnCheckWeek,
			OneStopCartonSales = oneStopCartonSales.Select(OneStopCartonSaleSaveData.From).ToList(),
			Log = new List<string>(log),
			MorningDigest = MorningDigest,
			UnreadLogCount = UnreadLogCount,
			Notebook = notebook.Select(entry => new ProspectNotebookSaveData {
				Artist = entry.Artist, Venue = (int)entry.Venue, CityId = entry.CityId, SceneRoomId = entry.SceneRoomId, SceneBillId = entry.SceneBillId, SourceConnectionId = entry.SourceConnectionId,
				Year = entry.LastSeen.year, Month = entry.LastSeen.month, Day = entry.LastSeen.day,
				ReadQuality = entry.ReadQuality, ReadConfidence = entry.ReadConfidence,
				AskingAdvance = entry.AskingAdvance, Note = entry.Note,
				HeardCount = entry.HeardCount, FollowedUp = entry.FollowedUp,
				LastRivalYear = entry.LastRivalInterestDate?.year ?? 0,
				LastRivalMonth = entry.LastRivalInterestDate?.month ?? 0,
				LastRivalDay = entry.LastRivalInterestDate?.day ?? 0,
				HeldYear = entry.HeldUntil?.year ?? 0, HeldMonth = entry.HeldUntil?.month ?? 0, HeldDay = entry.HeldUntil?.day ?? 0,
				Handshakes = entry.Handshakes, CirclingLabel = entry.CirclingLabel, CirclingLabelId = entry.CirclingLabelId,
				CircleYear = entry.CirclingResolves?.year ?? 0, CircleMonth = entry.CirclingResolves?.month ?? 0, CircleDay = entry.CirclingResolves?.day ?? 0,
				LiveSet = entry.LiveSet.Select(RepertoireSaveData.From).ToList(),
				ExecutionAtNote = entry.ExecutionAtNote, Rough = entry.Rough,
				FirstNotedYear = entry.FirstNoted?.year ?? 0, FirstNotedMonth = entry.FirstNoted?.month ?? 0, FirstNotedDay = entry.FirstNoted?.day ?? 0
			}).ToList(),
			AcetateCopies = new Dictionary<string, int>(acetateCopies),
			CatalogNumbers = new Dictionary<string, int>(catalogNumbers),
			Books = books.Select(WeekBookSaveData.From).ToList(),

			// The desk's working state: the shelf, the release pipeline, the pressing plant, the trunk.
			Masters = masters.Select(MasterSaveData.From).ToList(),
			Planned = planned.Select(PlannedReleaseSaveData.From).ToList(),
			Inventory = inventory.Select(kv => new PressStockSaveData {
				RecordId = kv.Key, Remaining = kv.Value.Remaining, PromoRemaining = kv.Value.PromoRemaining,
				TotalPressed = kv.Value.TotalPressed, TotalSpent = kv.Value.TotalSpent,
				BadCopies = kv.Value.BadCopies, BadFault = kv.Value.BadFault, BadNoted = kv.Value.BadNoted
			}).ToList(),
			PressOrders = pressOrders.Select(o => new PressOrderSaveData {
				RecordId = o.RecordId, Quantity = o.Quantity, PromoQuantity = o.PromoQuantity, Cost = o.Cost,
				OrderedYear = o.Ordered.year, OrderedMonth = o.Ordered.month, OrderedDay = o.Ordered.day,
				MailedYear = o.Mailed.year, MailedMonth = o.Mailed.month, MailedDay = o.Mailed.day,
				PlatingYear = o.PlatingComplete.year, PlatingMonth = o.PlatingComplete.month, PlatingDay = o.PlatingComplete.day,
				QueueYear = o.QueueComplete.year, QueueMonth = o.QueueComplete.month, QueueDay = o.QueueComplete.day,
				ArrivesYear = o.Arrives.year, ArrivesMonth = o.Arrives.month, ArrivesDay = o.Arrives.day,
				SlipDays = o.SlipDays, SlipForProof = o.SlipForProof, LateNoted = o.LateNoted,
				SampleDay = o.SampleDay, SampleBy = o.SampleBy, SampleNoted = o.SampleNoted, SampleHeard = o.SampleHeard, SampleAnswer = o.SampleAnswer
			}).ToList(),
			// Promo mechanic directive §3.2: who's been sent a copy of what. Player-only; no AI path
			// reads or writes this.
			Servicing = servicing.Select(RecordServicingSaveData.From).ToList(),
			// Promo mechanic directive §6.1: who's been sent to the trade review desk and what came back.
			TradeSubmissions = tradeSubmissions.Select(TradeSubmissionSaveData.From).ToList(),
			LinePasses = linePasses.ToList(),
			LineWeeks = new Dictionary<string, int>(lineWeeks),
			RegionSalesHistory = regionSalesHistory.Count == 0 ? null : regionSalesHistory.ToDictionary(p => p.Key, p => p.Value.ToList()),
			// Promo mechanic directive §5: mailings spent but not yet resolved.
			PendingMailings = pendingMailings.Select(PendingMailingSaveData.From).ToList(),
			// Promo mechanic directive §6.2: live paid trade ads.
			TradeAds = tradeAds.Select(TradeAdSaveData.From).ToList(),
			// Publishing & Cover-Song directive Part II §II.2: covers of the player's own songs, noticed.
			CoverNotices = coverNotices.Select(CoverNoticeSaveData.From).ToList(),
			LastCoverScanWeek = lastCoverScanWeek,
			// Promo mechanic directive §7.1: which reporting dealers the player has worked out report.
			KnownReportingStopIds = knownReportingStopIds.ToList(),
			// Stop identity (name/city/kind) regenerates deterministically from the world seed every
			// session (EnsureStops) -- only the mutable state each account has earned gets saved, and
			// only for stops that actually have any (untouched stops need no row at all).
			StopState = EnsureStops().Values
				.Where(stop => stop.Relationship > 0f || stop.OpenBalance > 0f || stop.LastVisitWeek > 0
					|| stop.OnHand.Count > 0 || stop.StockReport != null || stop.PassedRecordIds.Count > 0
					|| stop.AirplayPassRecordIds.Count > 0 || stop.RecentDialogueIds.Count > 0 || stop.LastStockLine != null
					|| stop.OneStopUnlocked || stop.HypeBurned || stop.TableCrowds.Count > 0)
				.Select(stop => new PlayerStopSaveData {
					StopId = stop.StopId, Relationship = stop.Relationship, LastVisitWeek = stop.LastVisitWeek,
					StockReport = stop.StockReport == null ? null : new ShopStockReport {
						Records = new Dictionary<string, ShopStockCount>(stop.StockReport.Records, StringComparer.Ordinal),
						Balance = stop.StockReport.Balance, ObservedDay = stop.StockReport.ObservedDay
					},
					OpenBalance = stop.OpenBalance, StatementDue = stop.StatementDue, MissedCallStreak = stop.MissedCallStreak,
					LastApproachYear = stop.LastApproachDate.year, LastApproachMonth = stop.LastApproachDate.month,
					LastApproachDay = stop.LastApproachDate.day,
					PassedRecordIds = stop.PassedRecordIds.ToList(),
					AirplayPassRecordIds = stop.AirplayPassRecordIds.ToList(),
					RecentDialogueIds = stop.RecentDialogueIds.ToList(),
					LastStockLine = stop.LastStockLine,
					LastStockLineDay = stop.LastStockLineDay,
					OneStopUnlocked = stop.OneStopUnlocked, OneStopTrusted = stop.OneStopTrusted,
					HypeBurned = stop.HypeBurned,
					TableCrowds = stop.TableCrowds.Select(kv => new TableCrowdSaveData {
						RecordId = kv.Key, Bought = kv.Value.Bought,
						Year = kv.Value.LastSale.year, Month = kv.Value.LastSale.month, Day = kv.Value.LastSale.day,
					}).ToList(),
					OnHand = stop.OnHand.Select(kv => new ConsignmentLotSaveData {
						RecordId = kv.Key, Remaining = kv.Value.Remaining,
						Placed = kv.Value.Placed, DaysSinceRestock = kv.Value.DaysSinceRestock,
						RepeatOrderQueued = kv.Value.RepeatOrderQueued,
						ConsignmentTerms = kv.Value.ConsignmentTerms, RunnerSourced = kv.Value.RunnerSourced,
						WindowCardExpiresWeek = kv.Value.WindowCardExpiresWeek,
						ReturnRequested = kv.Value.ReturnRequested,
						SellThroughCarry = kv.Value.SellThroughCarry,
					}).ToList()
				}).ToList(),
			// Open "they called me" demand (directive §4), plus the week cursor that keeps a reload from
			// re-rolling the same week's batch (CheckWeeklyInboundCalls).
			InboundCalls = inboundCalls.Select(call => new InboundCallSaveData {
				StopId = call.StopId, RecordId = call.RecordId, Week = call.Week,
				RequestedQty = call.RequestedQty, Reason = (int)call.Reason,
				ExpiresWeek = call.ExpiresWeek, ConsignmentTerms = call.ConsignmentTerms, ReferringStopId = call.ReferringStopId,
				RepeatOrder = call.RepeatOrder, ReservedCopies = call.ReservedCopies, DispatchedCopies = call.DispatchedCopies
			}).ToList(),
			LastCallGenWeek = lastCallGenWeek,
			PendingRings = SavePendingRings(),
			MissedRings = missedRings.ToList(),
			BookerOffers = bookerOffers.ToList(),
			DecisionCalls = decisionCalls.Select(call => call with { }).ToList(),
			IndustryJobs = industryJobs.Select(job => job with { }).ToList(),
			DoorNotes = doorNotes.ToList(),
			CallKeys = callKeys.ToList(),
			RingsAnswered = RingsAnswered,
			RingsMissed = RingsMissed,
			Secretary = CaptureSecretary(),
			WeeklyTrunkUnits = new Dictionary<string, int>(weeklyTrunkUnits),
			WeeklyTrunkUnitsSold = weeklyTrunkUnitsSold,
			WeeklyTrunkGross = weeklyTrunkGross,
			WeeklyTrunkRoyalty = weeklyTrunkRoyalty,
			WeeklyTrunkHeld = weeklyTrunkHeld,
			WorkedCities = workedCities.ToList(),
			CurrentCityId = currentCityId,
			TownStopId = townStopId,
			Counter = counter,
			MonthsInTheRed = monthsInTheRed,

			// People (directive §7): the runner's own state, plus the unlock ledger so a reload can't
			// re-earn (or lose) an unlock already granted.
			RunnerUnlocked = runnerUnlocked,
			FirstMeetManagerShown = firstMeetManagerShown,
			ServiceReorderCountByCity = new Dictionary<string, int>(serviceReorderCountByCity),
			LastRunnerTickWeek = lastRunnerTickWeek,
			WeeklyRunnerCommission = weeklyRunnerCommission,
			WeeklyMechanicalRoyalty = weeklyMechanicalRoyalty,
			Runner = runner == null ? null : new PlayerRunnerSaveData {
				RouteStopIds = runner.RouteStopIds.ToList(),
				CartonRecordId = runner.CartonRecordId,
				CartonRemaining = runner.CartonRemaining,
				Familiarity = new Dictionary<string, float>(runner.Familiarity)
			},

			// Plant credit (directive §11): null when nothing is owed.
			PlantCredit = plantCredit == null ? null : new PlantCreditSaveData {
				RecordId = plantCredit.RecordId, Amount = plantCredit.Amount, DueWeek = plantCredit.DueWeek
			},

			// Late exits (directive §9): master lease/sale, and whatever P&D offer is sitting unsigned
			// on the desk. The signed deal itself travels on Label.ActiveDeal, captured above.
			SoldMasterRecordIds = soldMasterRecordIds.ToList(),
			LeasedMasterExpiryWeek = new Dictionary<string, int>(leasedMasterExpiryWeek),
			OneStopKnownRecordIds = oneStopKnownRecordIds.ToList(),
			PendingDistributionOffer = DistributionDealSaveData.From(pendingDistributionOffer),

			// The player's released catalogue, with its chart/regional state (increment 2).
			ReleasedRecords = ReleasedRecords.Select(RuntimeRecordSaveData.From).ToList(),

			// Player character (Phase 1 Rolodex branch).
			ArchetypeOrdinal   = (int)Archetype,
			ExecutiveInstincts = CopyInstincts(BaseInstinctProfile),
			InstinctFeats = CaptureInstinctFeats(),
			InstinctPoints = InstinctPoints,
			InstinctLedger = CaptureInstinctLedger(),
			RenownCredits = CaptureRenown(),
			FirstWeek = CaptureFirstWeek(),
			AshtrayDay = ashtrayDay,
			AshtrayBatches = AshtrayBatches,

			// Rolodex contacts + accumulated sub-hour phone time (Phase 2).
			PhoneMinutesAccum = phoneMinutesAccum,
			Rolodex = rolodex.Select(RolodexEntrySaveData.From).ToList(),
			Advocacy = (ChartManager.Instance?.Advocacy.Active ?? (IReadOnlyList<StationAdvocacy>)Array.Empty<StationAdvocacy>())
				.Select(StationAdvocacySaveData.From).ToList(),
			StationState = CaptureStationState(),
			Payola = ChartManager.Instance?.CapturePayola(),
			BandRoom = CaptureBandRoom(),
		};
		return data;
	}

	/// <summary>
	/// Rebuilds the player layer from a snapshot. Runs after the AI world is rehydrated
	/// (<see cref="WorldStateService"/>), so roster acts re-link against the restored world. If a player
	/// label is already live (a same-session load), its fields are updated in place so the registrations
	/// with ChartManager/CompetitorManager are not duplicated; otherwise a fresh label is built and
	/// registered. A roster act that the restored world does not contain (e.g. a runtime-signed prospect)
	/// is re-injected from the save's own copy, so the roster always comes back whole.
	/// </summary>
	public bool RestoreState(PlayerSaveData data, out string message) {
		if (data?.Label == null) { message = "Nothing to load."; return false; }
        if (!ValidateRenewalDiscussion(data.RenewalDiscussion, data.Label.labelId, out message)) return false;
        if (!ValidateContractCommitments(data.ContractCommitments, data.Label.labelId, out message)) return false;
        if (!ValidateRivalOffers(data.RivalOffers, data.Label.labelId, out message)) return false;
        if (!ValidateRivalCourtships(data.RivalCourtships, data.Label.labelId, out message)) return false;
        if (!ValidateSignedWatches(data.SignedWatches, out message)) return false;
        if (!ValidateRosterDepartures(data.RosterDepartures, data.Label.labelId, out message)) return false;
        if (!ValidateStudioVisits(data.StudioVisits, out message)) return false;
        if (!ValidateStudioTrip(data.StudioTrip, out message)) return false;
        if (!ValidateStudioRooms(data.StudioHouseCrews, data.StudioMarketHits, out message)) return false;
        if (!ValidateSavedOutlooks(data, out message)) return false;

		// A load lifts any game-over: you're picking the label back up from a solvent point in its history.
		IsGameOver = false;
		GameOverReason = null;
		monthsInTheRed = 0;

		// Restore player character. ExecutiveInstincts being null means a pre-feature save; in that case
		// default to TradeInsider rather than trusting the ArchetypeOrdinal default of 0.
		if (data.ExecutiveInstincts == null) {
			Archetype = FoundingArchetype.TradeInsider;
			BaseInstinctProfile = CopyInstincts(FoundingArchetypeData.Get(FoundingArchetype.TradeInsider).Instincts);
		} else {
			Archetype = data.ArchetypeOrdinal >= 0 && data.ArchetypeOrdinal < System.Enum.GetValues(typeof(FoundingArchetype)).Length
				? (FoundingArchetype)data.ArchetypeOrdinal
				: FoundingArchetype.TradeInsider;
			BaseInstinctProfile = CopyInstincts(data.ExecutiveInstincts);
		}
		// December points and the change ledger (§4.3). Absent in older saves: none earned.
		RestoreInstinctGrowth(data.InstinctPoints, data.InstinctLedger);
		instinctFeats = data.InstinctFeats ?? new();
		RestoreRenown(data.RenownCredits);
		// Onboarding T3: the first-week card. Absent in older saves: a fresh card that ticks itself off from the run.
		RestoreFirstWeek(data.FirstWeek);
		RestorePencilledErrands(data.PencilledErrands);
		ashtrayDay = data.AshtrayDay;
		ashtrayBatches = Math.Clamp(data.AshtrayBatches, 0, AshtrayCapacity);
		RestoreFatigue(data.Fatigue);
		RestoreConvictionDrawer(data.ConvictionDrawer);

		// Restore rolodex and phone accumulator (Phase 2). Null/missing = pre-feature save → empty rolodex.
		phoneMinutesAccum = data.PhoneMinutesAccum;
		rolodex.Clear();
		rolodex.AddRange((data.Rolodex ?? new List<RolodexEntrySaveData>()).Select(s => s.ToEntry()));
		// Advocacy is rebuilt onto the freshly-constructed service (the radio panel is rebuilt on load,
		// so the service is empty at this point). Missing on a pre-feature save = nothing outstanding.
		ChartManager.Instance?.Advocacy.Restore(
			(data.Advocacy ?? new List<StationAdvocacySaveData>()).Select(a => a.ToAdvocacy()));
		RestoreStationState(data.StationState);
		ChartManager.Instance?.RestorePayola(data.Payola);
		RestoreBandRoom(data.BandRoom);
		ActiveCall = null;   // you are not on the phone in a loaded game
        // Scouting negotiations restore by canonical act ID near the end of this method.
        // Renewal discussions re-link by canonical ID after the roster has restored.
		PendingRenewal = null;
		maturedNotified.Clear();

		AILabel label = Label != null && Label.labelId == data.Label.labelId ? Label : new AILabel();
		bool fresh = label != Label;
		data.Label.ApplyTo(label);
		label.isPlayerOwned = true;
		DistanceModel.AssignHomeCity(label);

		// Rebuild the roster. Prefer the act already live in this world (a same-session load); otherwise put
		// our saved copy of the act back into the population (a relaunch, or a runtime-signed act this fresh
		// world never generated). Either way the act is re-homed on the player label.
		label.roster ??= new List<SimulatedArtist>();
		label.roster.Clear();
		var savedArtists = (data.RosterArtists ?? new List<SimulatedArtist>())
			.Where(artist => artist != null && !string.IsNullOrEmpty(artist.artistId))
			.GroupBy(artist => artist.artistId).ToDictionary(group => group.Key, group => group.First());
		int missing = 0;
		foreach (string artistId in data.Label.RosterArtistIds) {
			SimulatedArtist artist = ArtistManager.Instance?.GetArtist(artistId);
			if (artist == null && savedArtists.TryGetValue(artistId, out SimulatedArtist saved)) {
				artist = saved;
				ArtistManager.Instance?.RestoreArtist(artist);
			}
			if (artist == null) { missing++; continue; }
			artist.labelId = label.labelId;
			artist.royaltyAccountLabelId ??= label.labelId;
			artist.isPlayerOwned = true;
			label.roster.Add(artist);
		}

		if (fresh) Label = label;
		// Always (re)register: the full-world rehydrate rebuilds the AI label list without the player's own
		// label (the player layer owns it), so it must be put back into ChartManager/CompetitorManager on every
		// load, not only when a fresh label object was built. RegisterLabel is idempotent.
		ChartManager.Instance?.RegisterLabel(label);
		CompetitorManager.Instance?.RegisterLabel(label);

		songs.Clear();
		songs.AddRange((data.Songs ?? new List<SongSaveData>()).Select(s => s.ToSong()));
		repertoire.Clear();
		foreach (var kv in data.Repertoire ?? new Dictionary<string, List<RepertoireSaveData>>())
			repertoire[kv.Key] = (kv.Value ?? new List<RepertoireSaveData>()).Select(r => r.ToItem()).ToList();
		rehearsals.Clear();
		rehearsals.AddRange((data.Rehearsals ?? new List<CoverRehearsalSaveData>()).Select(r => r.ToRehearsal()));
		shippedBSideRecordIds.Clear();
		if (data.ShippedBSideRecordIds != null) shippedBSideRecordIds.UnionWith(data.ShippedBSideRecordIds);
		flipResolvedRecordIds.Clear();
		if (data.FlipResolvedRecordIds != null) flipResolvedRecordIds.UnionWith(data.FlipResolvedRecordIds);
		breakoutNoticesShown.Clear();
		if (data.BreakoutNoticesShown != null) breakoutNoticesShown.UnionWith(data.BreakoutNoticesShown);
		lastFlipCheckWeek = data.LastFlipCheckWeek;
		lastReturnCheckWeek = data.LastReturnCheckWeek;
		oneStopCartonSales.Clear();
		oneStopCartonSales.AddRange((data.OneStopCartonSales ?? new List<OneStopCartonSaleSaveData>()).Select(s => s.ToSale()));
		log.Clear();
		log.AddRange(data.Log ?? new List<string>());
		MorningDigest = data.MorningDigest ?? string.Empty;
		UnreadLogCount = Mathf.Clamp(data.UnreadLogCount, 0, log.Count);
		books.Clear();
		books.AddRange((data.Books ?? new List<WeekBookSaveData>()).Select(b => b.ToWeekBooks()));

		// Paid-for takes are durable working state. Older saves have no session and clear the console.
		pendingSession = data.Session?.ToSession(songs);
		slate.Clear();
		notebook.Clear();
		RosterManager.Instance?.ClearAllPlayerHolds();
		generatedProspectIds.Clear();
        generatedProspectIds.UnionWith(data.GeneratedProspectIds ?? new List<string>());
        RestoreSceneInformation(data.SceneInformation);
        sceneDiscoveries.Clear();
        foreach (var discovery in data.SceneDiscoveries ?? new List<SceneDiscovery>())
            if (!string.IsNullOrEmpty(discovery?.ArtistId)) sceneDiscoveries[discovery.ArtistId] = LocalSceneRoomService.Copy(discovery);
		foreach (ProspectNotebookSaveData saved in data.Notebook ?? new List<ProspectNotebookSaveData>()) {
			if (saved?.Artist == null || string.IsNullOrEmpty(saved.Artist.artistId)) continue;
			SimulatedArtist artist = ArtistManager.Instance?.GetArtist(saved.Artist.artistId);
			if (artist == null) { artist = saved.Artist; ArtistManager.Instance?.RestoreArtist(artist); }
			if (artist == null) continue;
			if (artist.careerState is CareerState.Unsigned or CareerState.Dropped) generatedProspectIds.Add(artist.artistId);
			var entry = new WatchNote {
				Artist = artist,
				Venue = Enum.IsDefined(typeof(ScoutingVenue), saved.Venue) ? (ScoutingVenue)saved.Venue : ScoutingVenue.ClubsAndRoadhouses,
				CityId = saved.CityId, SceneRoomId = saved.SceneRoomId, SceneBillId = saved.SceneBillId, SourceConnectionId = saved.SourceConnectionId,
				LastSeen = new GameDate(saved.Year, saved.Month, saved.Day),
				ReadQuality = saved.ReadQuality, ReadConfidence = saved.ReadConfidence,
				AskingAdvance = saved.AskingAdvance, Note = saved.Note,
				HeardCount = saved.HeardCount, FollowedUp = saved.FollowedUp,
				LastRivalInterestDate = saved.LastRivalYear > 0 ? new GameDate(saved.LastRivalYear, saved.LastRivalMonth, saved.LastRivalDay) : null,
				HeldUntil = saved.HeldYear > 0 ? new GameDate(saved.HeldYear, saved.HeldMonth, saved.HeldDay) : null,
				Handshakes = saved.Handshakes, CirclingLabel = saved.CirclingLabel, CirclingLabelId = saved.CirclingLabelId,
				CirclingResolves = saved.CircleYear > 0 ? new GameDate(saved.CircleYear, saved.CircleMonth, saved.CircleDay) : null,
				ExecutionAtNote = saved.ExecutionAtNote, Rough = saved.Rough,
				FirstNoted = saved.FirstNotedYear > 0 ? new GameDate(saved.FirstNotedYear, saved.FirstNotedMonth, saved.FirstNotedDay) : null
			};
			if (entry.HeldUntil.HasValue) RosterManager.Instance?.SetPlayerHold(artist.artistId, entry.HeldUntil.Value);
			entry.LiveSet.AddRange((saved.LiveSet ?? new List<RepertoireSaveData>()).Select(item => item.ToItem()));
			notebook.Add(entry);
		}
		acetateCopies.Clear();
		foreach (var (recordId, copies) in data.AcetateCopies ?? new Dictionary<string, int>())
			if (!string.IsNullOrEmpty(recordId) && copies > 0) acetateCopies[recordId] = copies;
		LoadCatalogNumbers(data.CatalogNumbers);

		// Masters first, keyed by record id, so planned releases can re-link their A/B sides to the very
		// same Master objects (a scheduled master lives in both lists).
		masters.Clear();
		var mastersByRecordId = new Dictionary<string, Master>(StringComparer.Ordinal);
		foreach (MasterSaveData saved in data.Masters ?? new List<MasterSaveData>()) {
			Master master = saved.ToMaster();
			masters.Add(master);
			if (master.Record?.recordId != null) mastersByRecordId[master.Record.recordId] = master;
		}
		planned.Clear();
		houseDraws.Clear();
		foreach (PlannedReleaseSaveData saved in data.Planned ?? new List<PlannedReleaseSaveData>()) {
			Master aSide = saved.ASideRecordId != null && mastersByRecordId.TryGetValue(saved.ASideRecordId, out Master a) ? a : null;
			if (aSide == null) continue; // a plug side with no master is meaningless -- drop it
			Master bSide = saved.BSideRecordId != null && mastersByRecordId.TryGetValue(saved.BSideRecordId, out Master b) ? b : null;
			planned.Add(new PlannedRelease {
				Master = aSide, BSide = bSide, Dated = saved.Dated,
				Date = new GameDate(saved.Year, saved.Month, saved.Day), MarketingBudget = saved.MarketingBudget
			});
		}

		inventory.Clear();
		foreach (PressStockSaveData saved in data.Inventory ?? new List<PressStockSaveData>())
			inventory[saved.RecordId] = new PressStock {
				Remaining = saved.Remaining, PromoRemaining = saved.PromoRemaining,
				TotalPressed = saved.TotalPressed, TotalSpent = saved.TotalSpent,
				BadCopies = saved.BadCopies, BadFault = saved.BadFault, BadNoted = saved.BadNoted
			};
		pressOrders.Clear();
		foreach (PressOrderSaveData saved in data.PressOrders ?? new List<PressOrderSaveData>()) {
			GameDate ordered = new(saved.OrderedYear, saved.OrderedMonth, saved.OrderedDay);
			GameDate arrives = new(saved.ArrivesYear, saved.ArrivesMonth, saved.ArrivesDay);
			pressOrders.Add(new PressOrder {
				RecordId = saved.RecordId, Quantity = saved.Quantity, PromoQuantity = saved.PromoQuantity, Cost = saved.Cost,
				Ordered = ordered,
				Mailed = saved.MailedYear > 0 ? new GameDate(saved.MailedYear, saved.MailedMonth, saved.MailedDay) : ordered,
				PlatingComplete = saved.PlatingYear > 0 ? new GameDate(saved.PlatingYear, saved.PlatingMonth, saved.PlatingDay) : ordered,
				QueueComplete = saved.QueueYear > 0 ? new GameDate(saved.QueueYear, saved.QueueMonth, saved.QueueDay) : arrives,
				Arrives = arrives,
				SlipDays = saved.SlipDays, SlipForProof = saved.SlipForProof, LateNoted = saved.LateNoted,
				SampleDay = saved.SampleDay, SampleBy = saved.SampleBy, SampleNoted = saved.SampleNoted, SampleHeard = saved.SampleHeard,
				SampleAnswer = saved.SampleAnswer
			});
		}
		servicing.Clear();
		servicing.AddRange((data.Servicing ?? new List<RecordServicingSaveData>()).Select(s => s.ToServicing()));
		linePasses.Clear();
		linePasses.AddRange(data.LinePasses ?? new List<LinePass>());
		lineWeeks.Clear();
		foreach (var pair in data.LineWeeks ?? new Dictionary<string, int>()) lineWeeks[pair.Key] = pair.Value;
		regionSalesHistory.Clear();
		foreach (var pair in data.RegionSalesHistory ?? new Dictionary<string, List<int>>()) regionSalesHistory[pair.Key] = pair.Value.ToList();
		tradeSubmissions.Clear();
		tradeSubmissions.AddRange((data.TradeSubmissions ?? new List<TradeSubmissionSaveData>()).Select(s => s.ToSubmission()));
		pendingMailings.Clear();
		pendingMailings.AddRange((data.PendingMailings ?? new List<PendingMailingSaveData>()).Select(m => m.ToPendingMailing()));
		tradeAds.Clear();
		tradeAds.AddRange((data.TradeAds ?? new List<TradeAdSaveData>()).Select(a => a.ToAd()));
		coverNotices.Clear();
		coverNotices.AddRange((data.CoverNotices ?? new List<CoverNoticeSaveData>()).Select(n => n.ToNotice()));
		lastCoverScanWeek = data.LastCoverScanWeek;
		// Stop identity regenerates fresh (deterministic on the world seed); only overlay the mutable
		// state a save carries. `stops = null` forces EnsureStops to rebuild rather than reuse whatever
		// roster (if any) belonged to a previously-loaded label in this same process.
		stops = null;
		townLayouts.Clear();
		Dictionary<string, PlayerStop> liveStops = EnsureStops();
		bool hasStopState = data.StopState != null && data.StopState.Count > 0;
		if (hasStopState) {
			foreach (PlayerStopSaveData saved in data.StopState) {
				// A stop the current roster no longer generates (a changed seed) has nowhere to land --
				// drop it rather than resurrect a ghost account with no city, no name, nothing.
				if (!liveStops.TryGetValue(saved.StopId, out PlayerStop stop)) continue;
				stop.Relationship = saved.Relationship;
				stop.LastVisitWeek = saved.LastVisitWeek;
				stop.StockReport = saved.StockReport == null ? null : new ShopStockReport {
					Records = new Dictionary<string, ShopStockCount>(saved.StockReport.Records, StringComparer.Ordinal),
					Balance = saved.StockReport.Balance, ObservedDay = saved.StockReport.ObservedDay
				};
				stop.OpenBalance = saved.OpenBalance;
				stop.StatementDue = saved.StatementDue;
				stop.MissedCallStreak = saved.MissedCallStreak;
				stop.LastApproachDate = saved.LastApproachYear > 0
					? new GameDate(saved.LastApproachYear, saved.LastApproachMonth, saved.LastApproachDay)
					: default;
				stop.PassedRecordIds.Clear();
				foreach (string recordId in saved.PassedRecordIds ?? new List<string>()) stop.PassedRecordIds.Add(recordId);
				stop.AirplayPassRecordIds.Clear();
				foreach (string recordId in saved.AirplayPassRecordIds ?? new List<string>()) stop.AirplayPassRecordIds.Add(recordId);
				stop.RecentDialogueIds.Clear();
				foreach (string lineId in saved.RecentDialogueIds ?? new List<string>()) stop.RecentDialogueIds.Add(lineId);
				stop.LastStockLine = saved.LastStockLine;
				stop.LastStockLineDay = saved.LastStockLineDay;
				stop.OneStopUnlocked = saved.OneStopUnlocked;
				stop.OneStopTrusted = saved.OneStopTrusted;
				stop.HypeBurned = saved.HypeBurned;
				stop.TableCrowds.Clear();
				foreach (TableCrowdSaveData crowd in saved.TableCrowds ?? new List<TableCrowdSaveData>())
					if (crowd?.RecordId != null && crowd.Year > 0)
						stop.TableCrowds[crowd.RecordId] = new TableCrowd { Bought = crowd.Bought, LastSale = new GameDate(crowd.Year, crowd.Month, crowd.Day) };
				stop.OnHand.Clear();
				foreach (ConsignmentLotSaveData lot in saved.OnHand ?? new List<ConsignmentLotSaveData>())
					stop.OnHand[lot.RecordId] = new ConsignmentLot {
						Remaining = lot.Remaining, Placed = lot.Placed,
						DaysSinceRestock = lot.DaysSinceRestock, ConsignmentTerms = lot.ConsignmentTerms,
						RepeatOrderQueued = lot.RepeatOrderQueued,
						RunnerSourced = lot.RunnerSourced, WindowCardExpiresWeek = lot.WindowCardExpiresWeek,
						ReturnRequested = lot.ReturnRequested,
						SellThroughCarry = float.IsFinite(lot.SellThroughCarry) ? lot.SellThroughCarry : 0f,
					};
			}
		} else if (data.Consignment != null && data.Consignment.Count > 0) {
			// A pre-stop-layer save: fold each city's old whole-city ConsignmentLot into that city's
			// first generated Shop stop (deterministic, so this is reproducible) rather than dropping
			// the stock on the floor -- same spirit as the dead-stock-cull repair below.
			var owedByCity = data.ConsignmentOwed ?? new Dictionary<string, float>();
			foreach (var cityGroup in data.Consignment.GroupBy(c => c.CityId, StringComparer.Ordinal)) {
				PlayerStop landing = liveStops.Values.FirstOrDefault(s => s.CityId == cityGroup.Key && s.Kind == StopKind.Shop)
					?? liveStops.Values.FirstOrDefault(s => s.CityId == cityGroup.Key);
				if (landing == null) continue; // the current roster generates nothing for this city
				foreach (ConsignmentLotSaveData lot in cityGroup)
					landing.OnHand[lot.RecordId] = new ConsignmentLot {
						Remaining = lot.Remaining, Placed = lot.Placed, DaysSinceRestock = lot.DaysSinceRestock
					};
				if (owedByCity.TryGetValue(cityGroup.Key, out float owed) && owed > 0f) landing.OpenBalance += owed;
				landing.Relationship = Mathf.Max(landing.Relationship, 0.3f); // it already had stock out -- not a cold call
			}
		}
		// Promo mechanic directive §7.1: which reporting dealers the player has worked out report. A save
		// written before this existed carries no list, so back-fill it from visit history rather than
		// making a veteran player re-discover accounts he's been servicing for a year -- a stop he has
		// stood in has, by definition, already had the shop conversation TouchStop grants this on.
		knownReportingStopIds.Clear();
		if (data.KnownReportingStopIds != null && data.KnownReportingStopIds.Count > 0) {
			foreach (string stopId in data.KnownReportingStopIds)
				if (liveStops.ContainsKey(stopId)) knownReportingStopIds.Add(stopId);
		} else {
			foreach (PlayerStop stop in liveStops.Values)
				if (stop.LastVisitWeek > 0) LearnWhoReports(stop);
		}

		inboundCalls.Clear();
		foreach (InboundCallSaveData saved in data.InboundCalls ?? new List<InboundCallSaveData>()) {
			var order = new InboundCall {
				StopId = saved.StopId, RecordId = saved.RecordId, Week = saved.Week,
				RequestedQty = saved.RequestedQty, Reason = (InboundCallReason)saved.Reason,
				ExpiresWeek = saved.ExpiresWeek, ConsignmentTerms = saved.ConsignmentTerms, ReferringStopId = saved.ReferringStopId,
				RepeatOrder = saved.RepeatOrder, ReservedCopies = saved.ReservedCopies, DispatchedCopies = saved.DispatchedCopies
			};
			if (liveStops.ContainsKey(saved.StopId)) inboundCalls.Add(order);
			else ReleaseOfficeReservation(order);
		}
		lastCallGenWeek = data.LastCallGenWeek;
		RestorePendingRings(data);
		weeklyTrunkUnits.Clear();
		foreach (var kv in data.WeeklyTrunkUnits ?? new Dictionary<string, int>()) weeklyTrunkUnits[kv.Key] = kv.Value;
		weeklyTrunkUnitsSold = data.WeeklyTrunkUnitsSold;
		weeklyTrunkGross = data.WeeklyTrunkGross;
		weeklyTrunkRoyalty = data.WeeklyTrunkRoyalty;
		weeklyTrunkHeld = data.WeeklyTrunkHeld;
		workedCities.Clear();
		foreach (string city in data.WorkedCities ?? new List<string>()) workedCities.Add(city);
		currentCityId = data.CurrentCityId;
		townStopId = data.TownStopId != null && CurrentCityId != null &&
			TownLayout(CurrentCityId).Positions.ContainsKey(data.TownStopId) ? data.TownStopId : null;
		monthsInTheRed = data.MonthsInTheRed;

		// People (directive §7).
		runnerUnlocked = data.RunnerUnlocked;
		firstMeetManagerShown = data.FirstMeetManagerShown;
		lastRunnerTickWeek = data.LastRunnerTickWeek;
		weeklyRunnerCommission = data.WeeklyRunnerCommission;
		weeklyMechanicalRoyalty = data.WeeklyMechanicalRoyalty;
		serviceReorderCountByCity.Clear();
		foreach (var kv in data.ServiceReorderCountByCity ?? new Dictionary<string, int>()) serviceReorderCountByCity[kv.Key] = kv.Value;
		if (data.Runner == null) runner = null;
		else {
			runner = new PlayerRunner { CartonRecordId = data.Runner.CartonRecordId, CartonRemaining = data.Runner.CartonRemaining };
			foreach (string stopId in data.Runner.RouteStopIds ?? new List<string>())
				if (liveStops.ContainsKey(stopId)) runner.RouteStopIds.Add(stopId); // same ghost-account guard as StopState above
			foreach (var kv in data.Runner.Familiarity ?? new Dictionary<string, float>())
				if (liveStops.ContainsKey(kv.Key)) runner.Familiarity[kv.Key] = kv.Value;
		}
		plantCredit = data.PlantCredit == null ? null : new PlantCredit {
			RecordId = data.PlantCredit.RecordId, Amount = data.PlantCredit.Amount, DueWeek = data.PlantCredit.DueWeek
		};
		counter = Mathf.Max(data.Counter, songs.Count);
		PolarPlayerPerception.Restore(data.PolarObservations);

		// Late exits (directive §9).
		soldMasterRecordIds.Clear();
		foreach (string recordId in data.SoldMasterRecordIds ?? new List<string>()) soldMasterRecordIds.Add(recordId);
		leasedMasterExpiryWeek.Clear();
		foreach (var kv in data.LeasedMasterExpiryWeek ?? new Dictionary<string, int>()) leasedMasterExpiryWeek[kv.Key] = kv.Value;
		oneStopKnownRecordIds.Clear();
		foreach (string recordId in data.OneStopKnownRecordIds ?? new List<string>()) oneStopKnownRecordIds.Add(recordId);
		pendingDistributionOffer = data.PendingDistributionOffer?.ToDeal();

		// Increment 2: put the player's released catalogue back into the world with its chart run intact,
		// after putting back anything an old save lost to the dead-stock cull (see RepairCulledRecords).
		List<RecordRuntimeData> catalogue = (data.ReleasedRecords ?? new List<RuntimeRecordSaveData>())
			.Select(record => record.ToRuntime()).ToList();
		int recovered = RepairCulledRecords(catalogue);
		ChartManager.Instance?.RestorePlayerRecords(catalogue);
		PolarSongMetadataService.MigrateRecords(masters.Select(m => m.Record).Concat(catalogue.Select(r => r.baseRecord)));

		message = missing == 0
			? $"Loaded {label.labelName}."
			: $"Loaded {label.labelName} -- {Plural.Of(missing, "roster act")} could not be re-linked.";
		if (recovered > 0) message += $" Recovered {Plural.Of(recovered, "record")} an older save had dropped.";
		RestoreScoutingKnowledge(data.ScoutingKnowledge);
		RestoreMissingSignedRepertoire();
		RenameScenePlaceholderOriginals();
        RestoreRenewalDiscussion(data.RenewalDiscussion);
        RestoreContractCommitments(data.ContractCommitments);
        RestoreRivalOffers(data.RivalOffers);
        RestoreRivalCourtships(data.RivalCourtships);
        RestoreSignedWatches(data.SignedWatches);
        RestoreRoomTables(data.RoomTables);
        RestoreBacker(data.Backer);
        RestoreLien(data.Lien);
        RestoreDemos(data.Demos);
        RestoreMasterDeals(data.MasterDeals);
        RestoreSongPlacements(data.SongPlacements);
        RestorePublishing(data.Publishing);
        RestoreRosterDepartures(data.RosterDepartures);
        RestoreStudioVisits(data.StudioVisits);
        studioTrip = data.StudioTrip?.Copy();
        RestoreStudioRooms(data.StudioHouseCrews, data.StudioMarketHits);
        LocalSceneIdentityService.CompleteDirectPlayerRestore();
        if (LocalScenes.Persisting) AdoptLegacyDiscoveries();
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// ========================================================================
	// LOAD-TIME REPAIR -- records an older save lost to the dead-stock cull
	// ========================================================================

	/// <summary>
	/// Rebuilds player records a pre-fix save lost to the cull. Until <c>ChartManager.CullDeadRecords</c>
	/// learned to exempt player-owned records, a single that went five weeks under the sales floor without
	/// charting was deleted from the catalogue -- and because the discography is a live projection of that
	/// catalogue, the record vanished from the desk, saved as nothing, and left the press inventory, the
	/// town consignment lots and the rolodex airplay watches pointing at an id that resolved to nothing
	/// (which is why a town would offer "player_2" for sale). The retired-track archive kept a snapshot of
	/// every retired single, so the master can be reconstructed from it.
	///
	/// What comes back is the record's IDENTITY -- title, song, genre, the take's hook and production --
	/// not the chart run that was thrown away with it. Units are recovered from what the town lots
	/// actually moved; buzz starts cold, because a fabricated awareness figure is worth less than an
	/// honest zero. Returns how many were rebuilt. A healthy save finds nothing to do here.
	/// </summary>
	private int RepairCulledRecords(List<RecordRuntimeData> catalogue) {
		ChartManager charts = ChartManager.Instance;
		if (charts == null || Label == null) return 0;

		var known = new HashSet<string>(StringComparer.Ordinal);
		foreach (RecordRuntimeData record in catalogue)
			if (record?.baseRecord?.recordId != null) known.Add(record.baseRecord.recordId);
		foreach (Master master in masters)
			if (master.Record?.recordId != null) known.Add(master.Record.recordId);

		// Every record id the desk still holds a reference to. One that no longer resolves is a record
		// the player is holding stock, a plant order or a cut repertoire number against.
		var referenced = new HashSet<string>(StringComparer.Ordinal);
		foreach (string recordId in inventory.Keys) referenced.Add(recordId);
		foreach (PlayerStop stop in EnsureStops().Values)
			foreach (string recordId in stop.OnHand.Keys) referenced.Add(recordId);
		foreach (PressOrder order in pressOrders)
			if (order.RecordId != null) referenced.Add(order.RecordId);
		foreach (string recordId in weeklyTrunkUnits.Keys) referenced.Add(recordId);
		foreach (var kv in repertoire)
			foreach (RepertoireItem item in kv.Value)
				if (item.Recorded && item.RecordedId != null) referenced.Add(item.RecordedId);
		foreach (Song song in songs)
			if (song.Recorded && song.RecordedId != null) referenced.Add(song.RecordedId);

		int recovered = 0;
		foreach (string recordId in referenced) {
			if (known.Contains(recordId)) continue;
			if (!charts.TryGetRetiredTrackSnapshot(recordId, out AlbumTrack track) || track == null) continue;
			RecordRuntimeData rebuilt = RebuildRecordFromSnapshot(recordId, track);
			if (rebuilt == null) continue;
			catalogue.Add(rebuilt);
			known.Add(recordId);
			recovered++;
			GD.Print($"[PlayerDesk] Repaired culled record {recordId} ({track.title}) from the retired-track archive.");
		}
		return recovered;
	}

	/// <summary>Reconstructs one culled record from its retired-track snapshot. The snapshot carries the
	/// master's identity and the song's biography, but not who cut it or what it sold: the act comes from
	/// whichever repertoire number or written song points at this record id (falling back to a one-act
	/// roster), and the units from what the town lots actually moved. Returns null if no act can be
	/// established -- a record with nobody's name on it is worse than a missing one.</summary>
	private RecordRuntimeData RebuildRecordFromSnapshot(string recordId, AlbumTrack track) {
		SimulatedArtist artist = ArtistForRecordId(recordId);
		if (artist == null) return null;

		var record = new Record {
			recordId = recordId,
			masterId = track.masterId,
			labelId = Label.labelId,
			title = track.title,
			artistId = artist.artistId,
			artistName = artist.stageName,
			format = ReleaseFormat.Single,
			isPlayerOwned = true,
			primaryGenre = track.genre,
			secondaryGenre = artist.secondaryGenre,
			hookStrength = track.hookStrength,
			productionQuality = track.productionQuality,
			danceability = track.danceability,
			releaseDate = track.releaseDate,
			songId = track.songId,
			songSource = track.songSource,
			isCover = track.isCover,
			originalRecordId = track.originalRecordId,
			originalArtistId = track.originalArtistId,
			publisherId = track.publisherId,
			songwriterNames = track.songwriterNames ?? Array.Empty<string>(),
			compositionQuality = track.compositionQuality,
			compositionHook = track.compositionHook,
			lyricQuality = track.lyricQuality,
			songFamiliarityAtRelease = track.songFamiliarityAtRelease,
			standardDurability = track.standardDurability,
			arrangementOriginality = track.arrangementOriginality
		};

		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		return new RecordRuntimeData(record) {
			peakPosition = track.peakPosition,
			weeksSinceRelease = today.WeeksDifference(track.releaseDate),
			totalUnitsSold = UnitsMovedFromLots(recordId),
			// The run is over and its reads already ran on the way out, when the cull retired it. Say so,
			// or the restored record would take its career and cultural reads a second time.
			artistChartRunCompleted = true,
			culturalRunCompleted = true
		};
	}

	/// <summary>The act a culled record belonged to, read back off whatever still points at its id.</summary>
	private SimulatedArtist ArtistForRecordId(string recordId) {
		foreach (var kv in repertoire)
			if (kv.Value.Any(item => item.Recorded && item.RecordedId == recordId))
				return Roster.FirstOrDefault(a => a.artistId == kv.Key);
		string writerArtistId = songs.FirstOrDefault(song => song.Recorded && song.RecordedId == recordId)?.ArtistId;
		if (writerArtistId != null) {
			SimulatedArtist writer = Roster.FirstOrDefault(a => a.artistId == writerArtistId);
			if (writer != null) return writer;
		}
		// A one-act label leaves no ambiguity about whose record it was.
		List<SimulatedArtist> roster = Roster.ToList();
		return roster.Count == 1 ? roster[0] : null;
	}

	/// <summary>Copies a record's stops have actually sold -- the only honest lifetime-units figure
	/// left once the runtime record is gone.</summary>
	private int UnitsMovedFromLots(string recordId) {
		int moved = 0;
		foreach (PlayerStop stop in EnsureStops().Values)
			if (stop.OnHand.TryGetValue(recordId, out ConsignmentLot lot))
				moved += Mathf.Max(0, lot.Placed - lot.Remaining);
		return moved;
	}

	public IEnumerable<SimulatedArtist> Roster => Label?.roster ?? new List<SimulatedArtist>();
	public IEnumerable<Song> UnrecordedSongs => songs.Where(song => !song.Recorded);
	/// <summary>All the act's written songs, recorded or not (the repertoire view shows recorded ones as cut).</summary>
	public IEnumerable<Song> SongsFor(string artistId) => songs.Where(song => song.ArtistId == artistId);
	/// <summary>True once the record has actually shipped (it's in the world), vs merely cut and sitting on the shelf.
	/// Counts a B-side that shipped on a single's flip, which is out even though it never became a market record.</summary>
	public bool IsRecordReleased(string recordId) =>
		recordId != null && (ReleasedRecords.Any(r => r.baseRecord?.recordId == recordId)
			|| shippedBSideRecordIds.Contains(recordId));

	/// <summary>True if this cut shipped only as the B-side of a single -- out, but on the flip, never worked
	/// as its own record. Lets the repertoire distinguish an A-side chasing the chart from its flip.</summary>
	public bool IsRecordReleasedAsBSide(string recordId) =>
		recordId != null && shippedBSideRecordIds.Contains(recordId)
			&& !ReleasedRecords.Any(r => r.baseRecord?.recordId == recordId);
	public IEnumerable<RecordRuntimeData> ReleasedRecords =>
		Label == null ? Enumerable.Empty<RecordRuntimeData>()
			: (ChartManager.Instance?.GetAllRecords() ?? new List<RecordRuntimeData>())
				.Where(record => record.baseRecord?.labelId == Label.labelId);
}
