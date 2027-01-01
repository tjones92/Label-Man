using System.Collections.Generic;
using System.Linq;
using Godot;

// ============================================================================================
// ROLODEX CALL SCENES
//
// A call is not a branching tree and it is not a button that returns yes/no. It is a fixed
// sequence of BEATS, each of which selects an authored fragment whose tags match the real
// situation. The situation is captured ONCE, up front, in a RolodexCallContext built from live
// simulation values -- station format admittance, regional genre acceptance and momentum, the
// record's own hook/production/originality, the artist's public recognition, the DJ's taste,
// greed and suspicion, the rapport already banked. Every line the contact speaks is selected by
// a condition over that context, so the game can always explain why he said what he said.
//
// The one rule: a line must reveal a real sim fact, express a real motive, or execute a real sim
// action. Nothing here invents a fact the simulation cannot back. Where the player is offered a
// counter-argument that is NOT true, it is labelled a bluff and can be called.
// ============================================================================================

/// <summary>The modular beats a call is assembled from, in order.</summary>
public enum RolodexSceneBeat {
	Opening,
	PassiveRead,
	SituationRead,
	PlayerPitch,
	Pushback,
	ActiveCheckPrompt,
	Success,
	Failure,
	RelationshipAftermath,
	Exit,
}

/// <summary>Which of the four voices a line or option belongs to. Drives colour and gating.</summary>
public enum ExecutiveVoice { None, Ear, Street, Suit, Fixer }

/// <summary>How well a passive read landed. The player gets interpreted intelligence, never the
/// raw stat -- a strong read is a confident sentence, not "greed 0.71".</summary>
public enum InsightStrength { None, Hint, ClearRead, DeepRead }

/// <summary>When this DJ is actually on the air. Derived deterministically from archetype + id, so
/// it is stable for a given jock across a campaign and across a save/load. This is what makes the
/// clock matter: a midnight jock is not at the station at half past nine in the morning.</summary>
public enum Daypart { Morning, Midday, Afternoon, Evening, Overnight }

/// <summary>What the contact objects to. Always sourced from a real condition on the context.</summary>
public enum Objection {
	None,
	// Directive §3.3: no RecordServicing row exists for (record, his station) -- ranked first in
	// PickObjection's severity ordering, because it is the most basic thing that can be wrong with a
	// pitch. Nothing gets played that nobody has been sent (invariant 2): Resolve() forces every
	// approach to fail while this objection stands, whatever counter is played.
	NotServiced,
	FormatShutOut,      // the station's format does not admit this genre at all
	ProductionRough,    // the record genuinely sounds cheap
	NoLocalAudience,    // regional genre acceptance is low here
	UnknownArtist,      // nobody has heard of the act
	NoSalesSupport,     // the record is not selling; radio follows sales at this station
	ManagerHeat,        // low autonomy / high suspicion -- he cannot take the risk
	WhatsInItForMe,     // greedy jock, cold relationship
	YouBurnedMeBefore,  // a prior pitch settled badly
	PlaylistFull,       // the slots are spoken for this week
}

/// <summary>The verbs. Each one is a real mechanical intention, not a flavour choice.</summary>
public enum RolodexApproach {
	PersonalPitch,
	CommercialPitch,   // ad-buy
	AskForFavor,
	OfferPayola,
	RivalPressure,
	AskForIntroduction,
	// Dealer-margin-and-flip directive §3.4: pitch the FLIP side, not the plug side, to a jock who
	// already has the disc. A distinct approach (not a PersonalPitch payload) because it needs its
	// own base chance (off the B-side's own quality) and its own effect (a flip-specific advocacy
	// row -- see PlayerDesk.ResolveWorkTheFlip -- never the record's real chart candidacy).
	WorkTheFlip,
	// "I want you to hear this first." Only offered when the record on the table is an acetate: nothing is
	// out, nothing is serviced, so he gives his honest ear and nothing is bought or promised either way.
	PlayTheAcetate,
	HangUp,
	// Early-game directive V2 §6.1: courtesy calls before there is anything to pitch (PlayerDesk.CourtesyCalls).
	// Appended after HangUp so existing ordinals never move.
	IntroduceLabel,
	AskWhatsMoving,
	ArrangeListen,
	// Who gave you this number?: real dealer-tie introduction from a DJ to reporting shop(s), reusing LearnWhoReports + CallShopForStock.
	AskWhoStocksIt,
	// Who gave you this number?: real open-set referral in the station's city via LocalSceneRoomService.OpenSets + BookerOffers (no free spin or trust repair).
	AskAboutDance,
}

/// <summary>Where the scene currently sits. The UI renders one stage at a time.</summary>
public enum CallStage {
	Dialing,        // not yet placed
	NotConnected,   // you did not get through; why is in the transcript
	Open,           // he is on the line; pick an approach
	Pushback,       // he pushed back; press it, answer it, or drop it
	Resolved,       // the roll has happened and the effect is applied
	Ended,
}

/// <summary>Typed outcome of a resolved call ask so replies and history never rely on a bare bool.</summary>
public enum CallOutcomeKind {
	None,
	NotServiced,
	BluffCaught,
	DirectSpinAdded,
	DirectSpinAlreadyOn,
	MeetingAdvocacy,
	PitchPassed,
	FlipAdvocacy,
	FlipPassed,
	AdBuyBooked,
	AdBuySoldOut,
	AdBuyNoCash,
	PayolaPlaced,
	PayolaRefused,
	PayolaNoCash,
	PayolaUnavailable,
	RivalUrgency,
	RivalPassed,
	FavorGranted,
	IntroductionGranted,
	IntroductionExhausted,
	AcetateFormatShutOut,
	AcetateStrong,
	AcetateFair,
	AcetateWeak,
	CourtesyDone,
}

/// <summary>Outcome gate on authored fragments so a meeting-only win never promises a spin tonight.</summary>
public enum FragmentOutcome {
	Any,
	DirectSpinAdded,
	DirectSpinAlreadyOn,
	MeetingOnly,
	FlipAdvocacy,
	PitchPassed,
	FlipPassed,
}

/// <summary>Immutable account of what actually happened when an ask resolved.</summary>
public sealed record CallOutcome(
	CallOutcomeKind Kind,
	RolodexApproach Approach,
	Objection Objection = Objection.None,
	bool FallbackObjection = false,
	CallCounter Counter = CallCounter.None,
	bool WasBluff = false,
	bool BluffCaught = false,
	string RecordId = null,
	bool IsFlip = false,
	bool AddedToRotation = false,
	bool AlreadySpinning = false,
	int AdvocacyWeeks = 0,
	float CashSpent = 0f,
	long? UnitsCited = null,
	string Reason = null);

/// <summary>Two distinguishable speaking habits per DJ archetype, keyed deterministically on djId
/// and persisted on <see cref="RolodexEntry.deliveryId"/> so Boss Radio conversions preserve voice.</summary>
public static class RolodexDelivery {
	public static string AssignFor(Deejay dj) {
		if (dj == null) return "ledger";
		int pick = Phrase.Unit("delivery|" + (dj.djId ?? "")) < 0.5 ? 0 : 1;
		return dj.archetype switch {
			DJArchetype.Personality => pick == 0 ? "performs" : "coaxes",
			DJArchetype.Tastemaker  => pick == 0 ? "withholds" : "curious",
			DJArchetype.CompanyMan  => pick == 0 ? "rehearses" : "ledger",
			DJArchetype.Hustler     => pick == 0 ? "transactional" : "angle",
			DJArchetype.Regional    => pick == 0 ? "localist" : "insider",
			_ => "ledger",
		};
	}
}

/// <summary>One line of the call as the player sees it.</summary>
public sealed class CallLine {
	public RolodexSceneBeat beat;
	public ExecutiveVoice voice;      // None = the contact or the narrator; otherwise an instinct read
	public string speaker;            // "" for narration / instinct reads
	public string text;
	public bool isPlayer;
	internal string LineId { get; init; }
	internal string Family { get; init; }
	internal ManagerKind ManagerPortrait { get; init; }
}

// --------------------------------------------------------------------------------------------
// CONTEXT
// --------------------------------------------------------------------------------------------

/// <summary>
/// Every real fact a call is allowed to reference, gathered once when the line connects. Fragments
/// and conditions read ONLY this object -- they never reach into the simulation themselves -- so a
/// selected line is auditable: the condition that chose it is a named predicate over these fields.
/// </summary>
public sealed class RolodexCallContext {
	public RolodexEntry entry;
	public Deejay dj;
	public RadioStation station;
	public MarketRegion region;
	public RecordRuntimeData record;
	public Record baseRecord;
	/// <summary>The record under discussion is a master with an acetate, not a release: hook, production and
	/// genre are real, but there are no sales, no servicing and no runtime record (<see cref="record"/> is null).</summary>
	public bool isAcetate;
	public SimulatedArtist artist;
	public AILabel playerLabel;
	public ExecutiveInstinctProfile instincts;
	public int year, week, hour;

	// Record facts.
	public float recordHook, recordProduction, recordOriginality, recordQuality;
	public float salesSupport;          // units this week against the record's own best week
	public long unitsTotal, unitsThisWeek;

	// Market facts.
	public float regionalGenreAcceptance;   // 0-1, this region, this genre, right now
	public float regionalGenreMomentum;     // signed: the direction the region is moving
	public float regionalAwareness;
	public float formatAdmittance;          // the meeting's own FormatMatch for this genre at this station
	public float artistRecognition;
	public float actFame;                  // 0-1 above the point where a jock says he has never heard of them
	public float townSales;                // 0-1, what the shops and tables in his own town have sold of this record from the player's trunk
	public float surveyProof;              // 0-1, what a printed town place within 250 miles is worth to him (--town-doors)
	public string surveyTown;
	public int surveyRank;
	public float labelName;                // 0-1, what the label's own record says (PlayerDesk.LabelName01)

	// Contact facts.
	public float djTaste, djGreed, djInfluence, djEgo, djSuspicion, djGenreAffinity;
	public float stationAutonomy;
	public bool managerPressureHigh;
	public Daypart shift;
	/// <summary>Standing in his lobby (WAIT FOR HIM) rather than on the phone: picks the lines that fit the room.</summary>
	public bool inPerson;

	// Servicing facts (directive §3.2): has this station actually been sent a copy of the record
	// under discussion? Objection.NotServiced and Resolve() both read this -- see PlayerDesk.IsServiced.
	public bool isServiced;
	public float servicingConviction;

	// Flip facts (dealer-margin-and-flip directive §3.4): whether "work the flip" is even a live
	// option at this station right now (single, has an unresolved B-side, hasn't already broken, and
	// -- since he'd need the actual disc in hand to turn it over -- isServiced above), the B-side's
	// own quality terms (WorkTheFlip argues a DIFFERENT side than recordHook/recordProduction), and
	// any flip-specific advocacy this station is already carrying.
	public bool flipWorkable;
	public float bSideHook, bSideProduction, bSideOriginality, bSideQuality, bSideFormatAdmittance;
	public float flipAdvocacyAlready;

	// Trade press facts (directive §6.1): whether a live review pick exists for the record under
	// discussion, its plain-English name for CiteTradePress's line, and the CounterWeight it's worth --
	// see PlayerDesk.ActiveTradeOutcome.
	public bool hasTradePick;
	public string tradePickLabel;
	public float tradePickWeight;
	// Directive §6.2: a live trade ad's bonus to a Commercial Pitch's odds -- see
	// PlayerDesk.TradeAdConnectBonus (label-wide, same value the cold connect roll reads).
	public float tradeAdCommercialBonus;

	// Second-market facts (directive §10): a real out-of-region spin (another reporter station, a
	// different region than this call's own) or breakout listing to cite -- "it's number four on the
	// WAMO survey." When false, SuitSurvey is still offered (an explicit bluff a reachy jock can call).
	public bool hasOutOfRegionProof;
	public string outOfRegionProofLabel;
	public float outOfRegionProofWeight;

	// Relationship facts.
	public float rapport;
	public RapportTier tier;
	public bool theyOweYou, youOweThem, payolaBurned, professionallyBurned;
	public float advocacyAlready;       // live advocacy this station already carries for this record

	// Label facts.
	public float labelCash;

	public bool HasRecord => baseRecord != null;
}

// --------------------------------------------------------------------------------------------
// CONDITIONS -- the factual layer every fragment is selected through
// --------------------------------------------------------------------------------------------

public static class RolodexConditions {
	public static bool Meets(string condition, RolodexCallContext c) => condition switch {
		null or "" => true,
		"HasRecord"            => c.HasRecord,
		"FormatShutOut"        => c.HasRecord && c.formatAdmittance < 0.08f,
		"FormatMarginal"       => c.HasRecord && c.formatAdmittance >= 0.08f && c.formatAdmittance < 0.30f,
		"FormatFits"           => c.HasRecord && c.formatAdmittance >= 0.30f,
		"ProductionLow"        => c.HasRecord && c.recordProduction < 0.38f,
		"HookStrong"           => c.HasRecord && c.recordHook > 0.62f,
		"OriginalityHigh"      => c.HasRecord && c.recordOriginality > 0.70f,
		"QualityHigh"          => c.HasRecord && c.recordQuality > 0.62f,
		"QualityLow"           => c.HasRecord && c.recordQuality < 0.38f,
		"GenreAcceptanceLow"   => c.regionalGenreAcceptance < 0.38f,
		"GenreAcceptanceHigh"  => c.regionalGenreAcceptance > 0.60f,
		"GenreMomentumRising"  => c.regionalGenreMomentum > 0.08f,
		"GenreMomentumFalling" => c.regionalGenreMomentum < -0.05f,
		"UnknownArtist"        => c.artistRecognition < 0.12f,
		"KnownArtist"          => c.artistRecognition > 0.45f,
		"SalesWeak"            => c.HasRecord && c.salesSupport < 0.35f,
		"SalesStrong"          => c.HasRecord && c.salesSupport > 0.70f && c.unitsTotal > 200,
		"NoSalesYet"           => c.HasRecord && c.unitsTotal < 50,
		"ColdRelationship"     => c.rapport <= 0.02f,
		"WarmRelationship"     => c.rapport > 0.25f,
		"LoyalRelationship"    => c.rapport >= 0.60f,
		"TheyOweYou"           => c.theyOweYou,
		"YouOweThem"           => c.youOweThem,
		"HighManagerPressure"  => c.managerPressureHigh,
		"HighAutonomy"         => c.stationAutonomy > 0.60f,
		"Greedy"               => c.djGreed > 0.55f,
		"NotGreedy"            => c.djGreed < 0.25f,
		"Suspicious"           => c.djSuspicion > 0.50f,
		"HasTaste"             => c.djTaste > 0.60f,
		"NoTaste"              => c.djTaste < 0.35f,
		"BigEgo"               => c.djEgo > 0.60f,
		"LikesThisGenre"       => c.djGenreAffinity > 1.15f,
		"DislikesThisGenre"    => c.djGenreAffinity < 0.85f,
		"AlreadyCarrying"      => c.advocacyAlready > 0.01f,
		"NightShift"           => c.shift is Daypart.Evening or Daypart.Overnight,
		"BrokeLabel"           => c.labelCash < 300f,
		_ => false,
	};

	public static bool MeetsAll(IEnumerable<string> conditions, RolodexCallContext c) =>
		conditions == null || conditions.All(k => Meets(k, c));
}

// --------------------------------------------------------------------------------------------
// FRAGMENTS
// --------------------------------------------------------------------------------------------

/// <summary>One authored line, plus the tags that decide when it can be spoken.</summary>
public enum FragmentMedium { Any, Phone, InPerson }

public sealed class NarrativeFragment {
	public string id;
	public string family;
	public RolodexSceneBeat beat;
	public DJArchetype[] archetypes;          // null = any
	public string delivery;                   // null = any speaking habit
	public RapportTier[] tiers;               // null = any
	public Objection objection = Objection.None;
	public FragmentOutcome outcome = FragmentOutcome.Any;
	public bool fallbackOnly;                 // only eligible when PickObjection hit its catch-all fallback
	public bool excludeOnFallback;            // never claim invented evidence on a catch-all fallback
	public string[] conditions;               // ALL must hold
	/// <summary>Phone-only or lobby-only wording ("down the line", "hand over the mouthpiece"). A hard filter that
	/// does not count toward specificity, so tagging a line never crowds the untagged ones out.</summary>
	public FragmentMedium medium = FragmentMedium.Any;
	public int weight = 1;
	public string text;
}

/// <summary>
/// The authored fragment library. Small on purpose: personality comes from the INTERSECTION of
/// archetype, speaking habit, relationship tier, outcome, and live market condition. Selection is
/// deterministic and zero-RNG so previews, redraws, and prose edits never drift simulation state.
/// </summary>
public static class RolodexFragments {
	public readonly record struct Selection(string Id, string Family, string Text, string Reason, bool Exhausted = false);

	private static readonly List<NarrativeFragment> All = new();

	static RolodexFragments() {
		BuildOpenings();
		BuildPushbacks();
		BuildOutcomes();
	}

	private static void BuildOpenings() {
		// Personality
		Add(RolodexSceneBeat.Opening, "Yeah? Make it quick. The coffee is dead and the phones are alive.",
			id: "open.pers.coffee", family: "busy_booth",
			archetypes: new[] { DJArchetype.Personality }, delivery: "performs", tiers: new[] { RapportTier.Stranger, RapportTier.Cold });
		Add(RolodexSceneBeat.Opening, "You are calling during the weather. That means you have either got a hit or a problem.",
			id: "open.pers.weather", family: "weather_call",
			archetypes: new[] { DJArchetype.Personality }, delivery: "performs");
		Add(RolodexSceneBeat.Opening, "Hold on, let me turn the monitor down so I can hear you lie to me properly.",
			id: "open.pers.monitor", family: "monitor_down",
			archetypes: new[] { DJArchetype.Personality }, delivery: "performs");
		Add(RolodexSceneBeat.Opening, "Go ahead, give me the thirty-second version I'd say into a live mike.",
			id: "open.pers.mike", family: "pitch_rehearsal",
			archetypes: new[] { DJArchetype.Personality }, delivery: "coaxes");
		Add(RolodexSceneBeat.Opening, "Okay, sell it to me in one sentence before the jingle ends.",
			id: "open.pers.jingle", family: "jingle_clock",
			archetypes: new[] { DJArchetype.Personality }, delivery: "coaxes");
		Add(RolodexSceneBeat.Opening, "Speak up, I have got a cart machine eating a commercial back here.",
			id: "open.pers.cart", family: "busy_booth",
			archetypes: new[] { DJArchetype.Personality, DJArchetype.Regional });
		Add(RolodexSceneBeat.Opening, "This is the request line, technically. But go ahead.",
			id: "open.pers.reqline", family: "request_line",
			archetypes: new[] { DJArchetype.Personality }, conditions: new[] { "NightShift" });

		// Tastemaker
		Add(RolodexSceneBeat.Opening, "I have got about four minutes before I am back on. Use them well.",
			id: "open.taste.four_min", family: "short_window",
			archetypes: new[] { DJArchetype.Tastemaker }, tiers: new[] { RapportTier.Stranger, RapportTier.Cold });
		Add(RolodexSceneBeat.Opening, "If this is another novelty record about a dance nobody does, I am hanging up.",
			id: "open.taste.novelty", family: "novelty_dance",
			archetypes: new[] { DJArchetype.Tastemaker }, delivery: "withholds", tiers: new[] { RapportTier.Stranger, RapportTier.Cold });
		Add(RolodexSceneBeat.Opening, "Don't read me the promo sheet. Tell me what you hear on it.",
			id: "open.taste.no_sheet", family: "promo_sheet",
			archetypes: new[] { DJArchetype.Tastemaker }, delivery: "withholds");
		Add(RolodexSceneBeat.Opening, "Tell me what you brought before you tell me who likes it.",
			id: "open.taste.heard_first", family: "heard_first",
			archetypes: new[] { DJArchetype.Tastemaker }, delivery: "curious", tiers: new[] { RapportTier.Stranger, RapportTier.Cold });
		Add(RolodexSceneBeat.Opening, "All right, surprise me. Everybody else sends the same record twice.",
			id: "open.taste.surprise", family: "heard_first",
			archetypes: new[] { DJArchetype.Tastemaker }, delivery: "curious");
		Add(RolodexSceneBeat.Opening, "You've got my ear for three minutes. Don't spend them explaining your label.",
			id: "open.taste.three_min", family: "short_window",
			archetypes: new[] { DJArchetype.Tastemaker });
		Add(RolodexSceneBeat.Opening, "Go on then. I am listening, which is more than most people in this building do.",
			id: "open.taste.listening", family: "building_aside",
			archetypes: new[] { DJArchetype.Tastemaker }, tiers: new[] { RapportTier.Friendly, RapportTier.Warm, RapportTier.Loyal });

		// Hustler
		Add(RolodexSceneBeat.Opening, "Well well. What is it worth to you today?",
			id: "open.hust.worth", family: "name_price",
			archetypes: new[] { DJArchetype.Hustler }, delivery: "transactional");
		Add(RolodexSceneBeat.Opening, "You caught me between spots. Talk fast, and talk in numbers.",
			id: "open.hust.spots", family: "name_price",
			archetypes: new[] { DJArchetype.Hustler }, delivery: "transactional");
		Add(RolodexSceneBeat.Opening, "A label man. At this hour. Somebody is desperate and it is not me.",
			id: "open.hust.desperate", family: "leverage_tease",
			archetypes: new[] { DJArchetype.Hustler }, delivery: "angle", tiers: new[] { RapportTier.Stranger, RapportTier.Cold });
		Add(RolodexSceneBeat.Opening, "All right, lay out your end of the table and let me see what's on it.",
			id: "open.hust.table", family: "leverage_tease",
			archetypes: new[] { DJArchetype.Hustler }, delivery: "angle");
		Add(RolodexSceneBeat.Opening, "Make me an afternoon better than the one I'm having.",
			id: "open.hust.afternoon", family: "make_deal",
			archetypes: new[] { DJArchetype.Hustler });

		// Company Man
		Add(RolodexSceneBeat.Opening, "You will want the program director, but go ahead.",
			id: "open.comp.pd", family: "upstairs",
			archetypes: new[] { DJArchetype.CompanyMan }, delivery: "rehearses", tiers: new[] { RapportTier.Stranger, RapportTier.Cold });
		Add(RolodexSceneBeat.Opening, "I play the sheet. I do not write it. Whatever you are about to ask, keep that in mind.",
			id: "open.comp.sheet", family: "the_sheet",
			archetypes: new[] { DJArchetype.CompanyMan }, delivery: "ledger");
		Add(RolodexSceneBeat.Opening, "Make it something I can put in front of the boss without losing an afternoon.",
			id: "open.comp.boss", family: "upstairs",
			archetypes: new[] { DJArchetype.CompanyMan }, delivery: "rehearses");
		Add(RolodexSceneBeat.Opening, "I have a minute between logs. Keep it plain.",
			id: "open.comp.logs", family: "the_sheet",
			archetypes: new[] { DJArchetype.CompanyMan }, delivery: "ledger");
		Add(RolodexSceneBeat.Opening, "Tell me straight — is this something I can actually file on the sheet?",
			id: "open.comp.file", family: "file_it",
			archetypes: new[] { DJArchetype.CompanyMan });

		// Regional
		Add(RolodexSceneBeat.Opening, "Long way from wherever you are calling from. What do you want with us?",
			id: "open.reg.long_way", family: "local_map",
			archetypes: new[] { DJArchetype.Regional }, delivery: "localist", tiers: new[] { RapportTier.Stranger, RapportTier.Cold });
		Add(RolodexSceneBeat.Opening, "I know this market better than any chart does. Bear that in mind.",
			id: "open.reg.market", family: "local_map",
			archetypes: new[] { DJArchetype.Regional }, delivery: "localist");
		Add(RolodexSceneBeat.Opening, "Tell me who's asking for it around here before we waste a minute.",
			id: "open.reg.whos_asking", family: "local_phones",
			archetypes: new[] { DJArchetype.Regional }, delivery: "insider");
		Add(RolodexSceneBeat.Opening, "Every label calls this town once. Let's see if you know the street.",
			id: "open.reg.street", family: "local_phones",
			archetypes: new[] { DJArchetype.Regional }, delivery: "insider");

		// In-person lobby openings (both media)
		Add(RolodexSceneBeat.Opening, "You waited all afternoon out there. All right, let's see what you brought.",
			id: "open.person.waited", family: "lobby_wait", medium: FragmentMedium.InPerson);
		Add(RolodexSceneBeat.Opening, "Step out of the hallway before the receptionist puts you back on the bench.",
			id: "open.person.hallway", family: "lobby_hall", medium: FragmentMedium.InPerson);
		Add(RolodexSceneBeat.Opening, "Pull up the stool. You get the length of this record.",
			id: "open.person.stool", family: "lobby_stool", medium: FragmentMedium.InPerson);

		// Warm, friendly, and loyal openings cut across archetype -- the relationship is the story now.
		Add(RolodexSceneBeat.Opening, "There he is. I was wondering when you would surface.",
			id: "open.tier.warm", family: "warm_greeting",
			tiers: new[] { RapportTier.Warm, RapportTier.Loyal });
		Add(RolodexSceneBeat.Opening, "Whatever it is, the answer is probably yes. Ask anyway, I like the ritual.",
			id: "open.tier.loyal", family: "loyal_ritual",
			tiers: new[] { RapportTier.Loyal });
		Add(RolodexSceneBeat.Opening, "You again. All right. I have got a minute for you.",
			id: "open.tier.friendly", family: "friendly_greeting",
			tiers: new[] { RapportTier.Friendly, RapportTier.Acquaintance });
		Add(RolodexSceneBeat.Opening, "Go ahead, I've got the coffee hot and the clock slow.",
			id: "open.tier.friendly_coffee", family: "friendly_coffee",
			tiers: new[] { RapportTier.Friendly, RapportTier.Acquaintance });
		Add(RolodexSceneBeat.Opening, "You're calling back on a good day. Try me.",
			id: "open.tier.warm_goodday", family: "warm_goodday",
			tiers: new[] { RapportTier.Warm, RapportTier.Loyal });
		Add(RolodexSceneBeat.Opening, "Still carrying that side you brought me. Don't push your luck.",
			id: "open.cond.carrying", family: "already_carrying",
			conditions: new[] { "AlreadyCarrying" });

		// General untagged fallback openings (ensure wide variety across cold runs)
		Add(RolodexSceneBeat.Opening, "All right, you've got me. What's on the table?",
			id: "open.gen.table", family: "gen_table");
		Add(RolodexSceneBeat.Opening, "Go ahead. Make it count.",
			id: "open.gen.count", family: "gen_count");
		Add(RolodexSceneBeat.Opening, "Talk to me. What did you bring?",
			id: "open.gen.bring", family: "gen_bring");
		Add(RolodexSceneBeat.Opening, "Same old day here. Give me something different.",
			id: "open.gen.diff", family: "gen_diff");
	}

	private static void BuildPushbacks() {
		Add(RolodexSceneBeat.Pushback, "I can't put on a record I haven't got, friend. Send me one.",
			id: "push.noserv.1", family: "noserv_send", objection: Objection.NotServiced);
		Add(RolodexSceneBeat.Pushback, "You want me to play something I've never even heard? Get it to me first.",
			id: "push.noserv.2", family: "noserv_unheard", objection: Objection.NotServiced);
		Add(RolodexSceneBeat.Pushback, "Nothing to cue up if there's nothing in the rack.",
			id: "push.noserv.3", family: "noserv_rack", objection: Objection.NotServiced);
		Add(RolodexSceneBeat.Pushback, "Drop a pressing in the mail and we'll have something to talk about.",
			id: "push.noserv.4", family: "noserv_mail", objection: Objection.NotServiced);
		Add(RolodexSceneBeat.Pushback, "There's no copy on this desk with your label's name on it. Fix that and call me back.",
			id: "push.noserv.comp", family: "noserv_desk", objection: Objection.NotServiced, archetypes: new[] { DJArchetype.CompanyMan });

		Add(RolodexSceneBeat.Pushback, "It is not on my sheet and it never will be. Wrong station, friend. Wrong everything.",
			id: "push.format.1", objection: Objection.FormatShutOut);
		Add(RolodexSceneBeat.Pushback, "You have heard this station, right? Actually heard it? Because that record belongs somewhere else.",
			id: "push.format.2", objection: Objection.FormatShutOut);
		Add(RolodexSceneBeat.Pushback, "I would have to change the format to play it. They do not let me change the format.",
			id: "push.format.comp", objection: Objection.FormatShutOut, archetypes: new[] { DJArchetype.CompanyMan });

		Add(RolodexSceneBeat.Pushback, "This sounds like it was cut in a refrigerator. I have got listeners, not hostages.",
			id: "push.prod.1", family: "fridge_cut", objection: Objection.ProductionRough);
		Add(RolodexSceneBeat.Pushback, "The needle is fighting it. Whatever room you cut this in, do not go back.",
			id: "push.prod.2", family: "needle_fight", objection: Objection.ProductionRough);
		Add(RolodexSceneBeat.Pushback, "It is rough. I do not mind rough. The transmitter minds rough.",
			id: "push.prod.3", family: "transmitter_rough", objection: Objection.ProductionRough, archetypes: new[] { DJArchetype.Tastemaker, DJArchetype.Personality });

		Add(RolodexSceneBeat.Pushback, "Nobody is asking for this sound here. Not in this city. Not this year.",
			id: "push.local.1", objection: Objection.NoLocalAudience);
		Add(RolodexSceneBeat.Pushback, "That isn't what people around here are bringing back to the counter.",
			id: "push.local.2", objection: Objection.NoLocalAudience);
		Add(RolodexSceneBeat.Pushback, "I know this town. I have known it twenty years. It is not ready for that.",
			id: "push.local.reg", objection: Objection.NoLocalAudience, archetypes: new[] { DJArchetype.Regional });

		// Real unknown-artist pushback (only when artist is genuinely unknown / low units)
		Add(RolodexSceneBeat.Pushback, "Who is this act? And do not tell me they are going to be big. Everybody is going to be big.",
			id: "push.unk.1", objection: Objection.UnknownArtist, excludeOnFallback: true);
		Add(RolodexSceneBeat.Pushback, "Never heard the name. Neither has anybody who calls this station.",
			id: "push.unk.2", objection: Objection.UnknownArtist, excludeOnFallback: true);
		Add(RolodexSceneBeat.Pushback, "New acts are a coin flip and I have flipped enough coins this month.",
			id: "push.unk.ch", objection: Objection.UnknownArtist, excludeOnFallback: true, archetypes: new[] { DJArchetype.CompanyMan, DJArchetype.Hustler });
		// Safe fallback when a recognized act still lands on UnknownArtist catch-all
		Add(RolodexSceneBeat.Pushback, "What's the case for this one right now?",
			id: "push.fallback.case_1", objection: Objection.UnknownArtist, fallbackOnly: true);
		Add(RolodexSceneBeat.Pushback, "Give me the one reason it goes on ahead of what I've already got.",
			id: "push.fallback.case_2", objection: Objection.UnknownArtist, fallbackOnly: true);

		Add(RolodexSceneBeat.Pushback, "Where are the numbers? Show me a store in this city that has moved a copy.",
			id: "push.sales.1", family: "sales_store", objection: Objection.NoSalesSupport);
		Add(RolodexSceneBeat.Pushback, "Radio follows the racks here. Get it in the racks and then call me.",
			id: "push.sales.2", family: "sales_racks", objection: Objection.NoSalesSupport);
		Add(RolodexSceneBeat.Pushback, "It isn't moving fast enough to carry its own spot. That is the part that matters to my boss.",
			id: "push.sales.weak", family: "sales_spot", objection: Objection.NoSalesSupport, conditions: new[] { "SalesWeak" });
		Add(RolodexSceneBeat.Pushback, "I don't see orders behind it yet. Tell me why I shouldn't wait a week.",
			id: "push.sales.3", family: "sales_wait", objection: Objection.NoSalesSupport);
		Add(RolodexSceneBeat.Pushback, "Come back with a figure I can repeat out loud.",
			id: "push.sales.4", family: "sales_figure", objection: Objection.NoSalesSupport);

		Add(RolodexSceneBeat.Pushback, "You want me to play it, call the station manager. You want me to keep my job, send me something I can defend.",
			id: "push.heat.1", objection: Objection.ManagerHeat);
		Add(RolodexSceneBeat.Pushback, "I'd have to justify adding it upstairs, and right now I don't have what they'd ask for.",
			id: "push.heat.2", objection: Objection.ManagerHeat);
		Add(RolodexSceneBeat.Pushback, "Things are hot around here right now. Somebody has been asking questions about the log.",
			id: "push.heat.susp", objection: Objection.ManagerHeat, conditions: new[] { "Suspicious" });

		Add(RolodexSceneBeat.Pushback, "And what does this do for me, exactly? Spell it out, I am slow today.",
			id: "push.wiifm.1", objection: Objection.WhatsInItForMe);
		Add(RolodexSceneBeat.Pushback, "Everybody has got a record. Not everybody has got a reason for me to care.",
			id: "push.wiifm.2", objection: Objection.WhatsInItForMe);

		Add(RolodexSceneBeat.Pushback, "Last time I took your word I spent a month explaining myself. Why is this different?",
			id: "push.burn.1", objection: Objection.YouBurnedMeBefore);
		Add(RolodexSceneBeat.Pushback, "You have been wrong to me before, in this exact tone of voice.",
			id: "push.burn.2", objection: Objection.YouBurnedMeBefore);

		// Safe PlaylistFull lines (never fabricate "thirty-five records")
		Add(RolodexSceneBeat.Pushback, "What do I take off for it?",
			id: "push.full.1", objection: Objection.PlaylistFull);
		Add(RolodexSceneBeat.Pushback, "The list is tight this week. Tell me what earns it a slot.",
			id: "push.full.2", objection: Objection.PlaylistFull);
		Add(RolodexSceneBeat.Pushback, "Give me a reason to make room.",
			id: "push.fallback.full_1", objection: Objection.PlaylistFull, fallbackOnly: true);
	}

	private static void BuildOutcomes() {
		// Direct spin ADDED (only when PlayerSpinNow actually added it!)
		Add(RolodexSceneBeat.Success, "All right. I'll put it on and watch the phones.",
			id: "succ.spin.1", family: "spin_phones", outcome: FragmentOutcome.DirectSpinAdded);
		Add(RolodexSceneBeat.Success, "You get a spin. Let's see who calls.",
			id: "succ.spin.2", family: "spin_calls", outcome: FragmentOutcome.DirectSpinAdded);
		Add(RolodexSceneBeat.Success, "Leave it on my stack. I'll drop the needle on it.",
			id: "succ.spin.3", family: "spin_stack", outcome: FragmentOutcome.DirectSpinAdded, medium: FragmentMedium.InPerson);
		Add(RolodexSceneBeat.Success, "All right, you talked me into giving it air.",
			id: "succ.spin.4", family: "spin_air", outcome: FragmentOutcome.DirectSpinAdded);
		Add(RolodexSceneBeat.Success, "All right. Tonight. One spin. If the phones stay dead this conversation never happened.",
			id: "succ.spin.night", family: "spin_night", outcome: FragmentOutcome.DirectSpinAdded, conditions: new[] { "NightShift" });
		Add(RolodexSceneBeat.Success, "Good. Something to play that is not the same four records. I'll cue it up.",
			id: "succ.spin.taste", family: "spin_fresh", outcome: FragmentOutcome.DirectSpinAdded, archetypes: new[] { DJArchetype.Tastemaker }, conditions: new[] { "OriginalityHigh" });
		Add(RolodexSceneBeat.Success, "For you? Yeah, all right. I'll give it a spin. Do not make me regret the habit.",
			id: "succ.spin.warm", family: "spin_habit", outcome: FragmentOutcome.DirectSpinAdded, tiers: new[] { RapportTier.Warm, RapportTier.Loyal });

		// Direct spin ALREADY ON (never claim it was just added!)
		Add(RolodexSceneBeat.Success, "It's already on the air here. I'll keep it there a while longer.",
			id: "succ.already.1", outcome: FragmentOutcome.DirectSpinAlreadyOn);
		Add(RolodexSceneBeat.Success, "We're already spinning it. You've got my word I won't pull it yet.",
			id: "succ.already.2", outcome: FragmentOutcome.DirectSpinAlreadyOn);

		// Meeting-only win (low autonomy: NEVER claim a spin or "tonight"!)
		Add(RolodexSceneBeat.Success, "Fine. I will carry it into the meeting. I am not promising the meeting agrees with me.",
			id: "succ.meet.1", outcome: FragmentOutcome.MeetingOnly);
		Add(RolodexSceneBeat.Success, "I can put it on the table Thursday and make the case. That's as far as my chair goes.",
			id: "succ.meet.comp", outcome: FragmentOutcome.MeetingOnly, archetypes: new[] { DJArchetype.CompanyMan });
		Add(RolodexSceneBeat.Success, "I can't put it straight on, not here. I'll argue for it at the sheet.",
			id: "succ.meet.2", outcome: FragmentOutcome.MeetingOnly);
		Add(RolodexSceneBeat.Success, "For you I'll go to bat for it in the room. No guarantees what comes back out.",
			id: "succ.meet.warm", outcome: FragmentOutcome.MeetingOnly, tiers: new[] { RapportTier.Warm, RapportTier.Loyal });

		// Flip pitch win (never claim plug-side rotation!)
		Add(RolodexSceneBeat.Success, "Fair enough. I'll turn the disc over and give the B-side a real listen.",
			id: "succ.flip.1", outcome: FragmentOutcome.FlipAdvocacy);
		Add(RolodexSceneBeat.Success, "All right, I'll hear the other side before I write the single off.",
			id: "succ.flip.2", outcome: FragmentOutcome.FlipAdvocacy);

		// Pitch failures
		Add(RolodexSceneBeat.Failure, "No. Nice try, though. Genuinely.",
			id: "fail.pitch.1", outcome: FragmentOutcome.PitchPassed);
		Add(RolodexSceneBeat.Failure, "I am going to pass, and I am going to be polite about it, which is more than you will get across town.",
			id: "fail.pitch.2", outcome: FragmentOutcome.PitchPassed);
		Add(RolodexSceneBeat.Failure, "Not this one. Bring me the next one.",
			id: "fail.pitch.3", outcome: FragmentOutcome.PitchPassed);
		Add(RolodexSceneBeat.Failure, "I have got a meeting. Which is a lie, but it is the polite kind.",
			id: "fail.pitch.comp", outcome: FragmentOutcome.PitchPassed, archetypes: new[] { DJArchetype.CompanyMan });
		Add(RolodexSceneBeat.Failure, "Come back with money or come back with a better record. Either works.",
			id: "fail.pitch.hust", outcome: FragmentOutcome.PitchPassed, archetypes: new[] { DJArchetype.Hustler });

		// Flip pitch failures
		Add(RolodexSceneBeat.Failure, "I'll stick with the side you sent it for. No on the flip.",
			id: "fail.flip.1", outcome: FragmentOutcome.FlipPassed);
		Add(RolodexSceneBeat.Failure, "I'm not turning it over. Not on this one.",
			id: "fail.flip.2", outcome: FragmentOutcome.FlipPassed);

		// Beats between asks -- the player may still keep him on the line, so these must not assert the
		// call has ended. The actual hang-up is the player's own button, not an authored line.
		Add(RolodexSceneBeat.RelationshipAftermath, "He waits, half-listening, to see whether you're done.",
			id: "after.any.1", family: "wait_done");
		Add(RolodexSceneBeat.RelationshipAftermath, "There's a pause while he lets that settle.",
			id: "after.any.2", family: "pause_settle");
		Add(RolodexSceneBeat.RelationshipAftermath, "He scribbles something on the edge of the log and waits for you.",
			id: "after.any.3", family: "log_note");
		Add(RolodexSceneBeat.RelationshipAftermath, "A beat of silence before he asks what's next.",
			id: "after.any.4", family: "silence_next");
		Add(RolodexSceneBeat.RelationshipAftermath, "He leaves the line open long enough for one more sentence.",
			id: "after.phone.0", family: "line_open", medium: FragmentMedium.Phone);
		Add(RolodexSceneBeat.RelationshipAftermath, "A beat of studio noise down the line while he decides how much of his afternoon you get.",
			id: "after.phone.1", family: "studio_noise", medium: FragmentMedium.Phone);
		Add(RolodexSceneBeat.RelationshipAftermath, "He says something to somebody in the studio, hand half over the mouthpiece, then comes back to you.",
			id: "after.phone.2", family: "mouthpiece", medium: FragmentMedium.Phone);
		Add(RolodexSceneBeat.RelationshipAftermath, "You hear a paper slide across his desk before he speaks again.",
			id: "after.phone.3", family: "desk_paper", medium: FragmentMedium.Phone);
		Add(RolodexSceneBeat.RelationshipAftermath, "The receiver clicks once against his shoulder while he checks the sheet.",
			id: "after.phone.4", family: "shoulder_click", medium: FragmentMedium.Phone);
		Add(RolodexSceneBeat.RelationshipAftermath, "The on-air light over the studio door goes off and on again while he decides how much of his afternoon you get.",
			id: "after.person.1", family: "onair_light", medium: FragmentMedium.InPerson);
		Add(RolodexSceneBeat.RelationshipAftermath, "He leans into the studio door, says something to the engineer, then turns back to you.",
			id: "after.person.2", family: "studio_door", medium: FragmentMedium.InPerson);
		Add(RolodexSceneBeat.RelationshipAftermath, "He sets the jacket down beside the turntable and looks back up at you.",
			id: "after.person.3", family: "turntable_jacket", medium: FragmentMedium.InPerson);
		Add(RolodexSceneBeat.RelationshipAftermath, "He checks the studio clock over the glass before giving you another second.",
			id: "after.person.4", family: "studio_clock", medium: FragmentMedium.InPerson);

		Add(RolodexSceneBeat.Exit, "\"Call me Thursday,\" he says. \"Not Wednesday. Thursday.\"",
			id: "exit.thursday", family: "call_thursday");
		Add(RolodexSceneBeat.Exit, "\"And listen -- if it moves, I want to hear it from you first, not from the trades.\"",
			id: "exit.first_heard", family: "hear_from_you");
		Add(RolodexSceneBeat.Exit, "\"Keep me posted on the next one,\" he says.",
			id: "exit.next_one", family: "keep_posted");
		Add(RolodexSceneBeat.Exit, "\"Don't wait a month to tell me how it's doing,\" he says.",
			id: "exit.dont_wait", family: "dont_wait");
		Add(RolodexSceneBeat.Exit, "\"All right, back to the show. You know the number.\"",
			id: "exit.back_show", family: "back_show", medium: FragmentMedium.Phone);
		Add(RolodexSceneBeat.Exit, "\"I'll keep an ear on the phones,\" he says.",
			id: "exit.ear_phones", family: "ear_phones");
		Add(RolodexSceneBeat.Exit, "\"Tell the front desk I kept you,\" he says, already turning back to the booth.",
			id: "exit.front_desk", family: "front_desk", medium: FragmentMedium.InPerson);
		Add(RolodexSceneBeat.Exit, "\"See you next time you're driving through,\" he says.",
			id: "exit.driving_through", family: "driving_through", medium: FragmentMedium.InPerson);
		Add(RolodexSceneBeat.Exit, "\"Ring me when you've got another figure.\"",
			id: "exit.another_figure", family: "another_figure");
		Add(RolodexSceneBeat.Exit, "\"All right, I've got to catch the next break.\"",
			id: "exit.next_break", family: "next_break");
	}

	private static void Add(RolodexSceneBeat beat, string text,
			string id = null, string family = null,
			DJArchetype[] archetypes = null, string delivery = null, RapportTier[] tiers = null,
			Objection objection = Objection.None, FragmentOutcome outcome = FragmentOutcome.Any,
			bool fallbackOnly = false, bool excludeOnFallback = false,
			string[] conditions = null, int weight = 1,
			FragmentMedium medium = FragmentMedium.Any) =>
		All.Add(new NarrativeFragment {
			id = id ?? $"{beat}.{All.Count}",
			family = family ?? id ?? $"{beat}.{All.Count}",
			beat = beat, text = text, archetypes = archetypes, delivery = delivery, tiers = tiers,
			objection = objection, outcome = outcome, fallbackOnly = fallbackOnly,
			excludeOnFallback = excludeOnFallback, conditions = conditions, weight = weight, medium = medium,
		});

	/// <summary>Deterministic, zero-RNG fragment selector with call-local, speaker, and desk cooldowns.</summary>
	public static Selection? Select(
			RolodexSceneBeat beat,
			RolodexCallContext c,
			string sceneKey,
			Objection objection = Objection.None,
			FragmentOutcome outcome = FragmentOutcome.Any,
			bool fallbackObjection = false,
			string deliveryId = null,
			ICollection<string> callExposed = null,
			ICollection<string> speakerRecent = null,
			IReadOnlyList<string> deskRecent = null) {
		var eligible = All.Where(f =>
			f.beat == beat
			&& f.objection == objection
			&& f.outcome == outcome
			&& (!f.fallbackOnly || fallbackObjection)
			&& (!f.excludeOnFallback || !fallbackObjection)
			&& (f.medium == FragmentMedium.Any || (f.medium == FragmentMedium.InPerson) == c.inPerson)
			&& (f.archetypes == null || (c.dj != null && f.archetypes.Contains(c.dj.archetype)))
			&& (f.tiers == null || f.tiers.Contains(c.tier))
			&& (callExposed == null || !callExposed.Contains(f.id))
			&& RolodexConditions.MeetsAll(f.conditions, c)).ToList();
		if (eligible.Count == 0 && outcome != FragmentOutcome.Any)
			return null;
		if (eligible.Count == 0) return null;

		var recentFamilies = deskRecent == null ? new HashSet<string>()
			: deskRecent.Where(s => s.StartsWith("fam:", System.StringComparison.Ordinal)).TakeLast(12).ToHashSet(System.StringComparer.Ordinal);
		var deskIds = deskRecent == null ? new HashSet<string>()
			: deskRecent.Where(s => !s.StartsWith("fam:", System.StringComparison.Ordinal)).ToHashSet(System.StringComparer.Ordinal);
		bool SpeakerCool(NarrativeFragment f) => speakerRecent == null || !speakerRecent.Contains(f.id);
		bool DeskFresh(NarrativeFragment f) => !deskIds.Contains(f.id) && !recentFamilies.Contains("fam:" + f.family);
		bool DeskIdFresh(NarrativeFragment f) => !deskIds.Contains(f.id);

		int CooldownTier(NarrativeFragment f) =>
			SpeakerCool(f) && DeskFresh(f) ? 0
			: SpeakerCool(f) && DeskIdFresh(f) ? 1
			: SpeakerCool(f) ? 2
			: 3;

		int bestTier = eligible.Min(CooldownTier);
		var pool = eligible.Where(f => CooldownTier(f) == bestTier).ToList();

		int Rank(NarrativeFragment f) =>
			(deliveryId != null && f.delivery == deliveryId ? 3 : 0)
			+ (f.outcome != FragmentOutcome.Any ? 2 : 0)
			+ (f.tiers != null ? 2 : 0)
			+ (f.conditions is { Length: > 0 } ? 1 : 0)
			+ (f.archetypes != null ? 1 : 0);

		int bestRank = pool.Max(Rank);
		var top = pool.Where(f => Rank(f) == bestRank).ToList();
		var chosen = top
			.OrderByDescending(f => Phrase.Unit($"{sceneKey}|{f.id}"))
			.ThenBy(f => f.id, System.StringComparer.Ordinal)
			.First();
		return new Selection(chosen.id, chosen.family, chosen.text, $"tier={bestTier},rank={bestRank}", Exhausted: bestTier == 3);
	}

	/// <summary>Legacy convenience wrapper over <see cref="Select"/> (zero global RNG draws).</summary>
	public static string Pick(RolodexSceneBeat beat, RolodexCallContext c, Objection objection = Objection.None) =>
		Select(beat, c, $"{c?.entry?.djId}|{c?.week}|{beat}|{objection}", objection)?.Text;
}
