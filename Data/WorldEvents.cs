using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>How large a world event is and how it interacts with calendar skips.</summary>
public enum WorldEventSize {
	/// <summary>A line in the morning paper or counter talk. Never stops a skip.</summary>
	Headline,
	/// <summary>One short scene, at most one decision. Defers by 1 day rather than stacking or getting buried.</summary>
	Visit,
	/// <summary>Weeks or months in which some verbs work differently, with a clear end.</summary>
	Situation,
	/// <summary>A day that takes over the desk. Suppresses/defers lower-priority stops until the next day.</summary>
	SetPiece
}

/// <summary>Whether an event fires from the calendar or from something the sim actually did.</summary>
public enum WorldEventKind {
	Dated,
	Triggered
}

/// <summary>Where the event arrives in the player's office.</summary>
public enum WorldEventChannel {
	Paper,
	Phone,
	Door,
	Mail,
	Desk
}

/// <summary>Sim triggers that can fire world events with real entity IDs.</summary>
public enum WorldEventTriggerKind {
	None,
	RecordHitNumberOne,
	RecordEnteredChart,
	DistributionAbsorb,
	CoverReleased,
	MediaBooked
}

/// <summary>Priority order for the morning skip-stop arbiter.</summary>
public enum SkipStopPriority {
	Operational = 0,
	DawnPrompt = 1,
	Visit = 2,
	SetPiece = 3,
	Critical = 4
}

/// <summary>One choice offered when somebody is standing at the desk waiting for an answer.</summary>
public sealed record WorldEventChoice(string Id, string Label);

/// <summary>One row in the authored world-events table. Conditions read real player/world state;
/// the table itself is pure static data and never mutates the simulation.</summary>
public sealed record WorldEventDef(
	string Id,
	string Title,
	WorldEventKind Kind,
	WorldEventSize Size,
	WorldEventChannel Channel,
	string Sender,
	string Phase,
	string Summary,
	GameDate? Date = null,
	GameDate? EndDate = null,
	WorldEventTriggerKind Trigger = WorldEventTriggerKind.None,
	bool RequiresPlayerChoice = false,
	bool SourceChecked = false,
	bool Implemented = false,
	string SlipVerbs = null);

/// <summary>Why a topical, memorial, or protest release drew backlash. None = no outcry.</summary>
[Flags]
public enum OutcryCause {
	None = 0,
	RushedDays = 1,
	PoorRecording = 2,
	WrongAct = 4,
	LoudSleeve = 8,
	BraggedProfit = 16
}

/// <summary>Evaluated group-level backlash for a single release or remark.</summary>
public sealed class OutcryReport {
	public string EventId { get; set; }
	public string Subject { get; set; }
	public GameDate Date { get; set; }
	public OutcryCause Causes { get; set; }
	public float NetPenalty { get; set; }
	public Dictionary<string, float> RegionScores { get; set; } = new(StringComparer.Ordinal);
	public List<string> FuriousRegions { get; set; } = new();
	public List<string> ForgivingRegions { get; set; } = new();
	public string Summary { get; set; }

	public OutcryReport Copy() => new() {
		EventId = EventId,
		Subject = Subject,
		Date = Date,
		Causes = Causes,
		NetPenalty = NetPenalty,
		RegionScores = new Dictionary<string, float>(RegionScores ?? new(), StringComparer.Ordinal),
		FuriousRegions = new List<string>(FuriousRegions ?? new()),
		ForgivingRegions = new List<string>(ForgivingRegions ?? new()),
		Summary = Summary
	};
}

/// <summary>Static catalog of dated and triggered world events for the 1960s.</summary>
public static class WorldEvents {
	public const string PayolaHearings1960Id = "payola_hearings_1960";
	public const string PayolaJockVisit1960Id = "payola_jock_visit_1960";
	public const string PayolaLaw1960Id = "payola_law_1960";
	public const string Election1960Id = "election_1960";
	public const string Election1960SettleId = "election_1960_settle";
	public const string CubanCrisis1962Id = "cuban_missile_crisis_1962";
	public const string CubanCrisisEnds1962Id = "cuban_crisis_ends_1962";
	public const string MarchOnWashington1963Id = "march_on_washington_1963";
	public const string BirminghamBombing1963Id = "birmingham_bombing_1963";
	public const string JfkAssassination1963Id = "jfk_assassination_1963";
	public const string JfkMemorialPitch1963Id = "jfk_memorial_pitch_1963";
	public const string JfkMourningWeek1963Id = "jfk_mourning_week_1963";
	public const string RnbChartVanishes1963Id = "rnb_chart_vanishes_1963";
	public const string RnbChartReturns1965Id = "rnb_chart_returns_1965";
	public const string FmRuleAdopted1964Id = "fm_rule_adopted_1964";
	public const string CivilRightsAct1964Id = "civil_rights_act_1964";
	public const string BossRadio1965Id = "boss_radio_1965";
	public const string ExciseRepeal1965Id = "excise_repeal_1965";
	public const string Watts1965Id = "watts_1965";
	public const string MarriageExemption1965Id = "marriage_exemption_1965";
	public const string DraftNoticeId = "draft_notice_visit";
	public const string ServiceDeathVisitId = "service_death_visit";
	public const string FmRuleActive1967Id = "fm_rule_active_1967";
	public const string Monterey1967Id = "monterey_1967";
	public const string Newark1967Id = "newark_1967";
	public const string Detroit1967Id = "detroit_1967";
	public const string RollingStone1967Id = "rolling_stone_1967";
	public const string KingAssassination1968Id = "king_assassination_1968";
	public const string RfkAssassination1968Id = "rfk_assassination_1968";
	public const string ChicagoDnc1968Id = "chicago_dnc_1968";
	public const string Apollo11_1969Id = "apollo_11_1969";
	public const string Woodstock1969Id = "woodstock_1969";
	public const string DraftLottery1969Id = "draft_lottery_1969";
	public const string Altamont1969Id = "altamont_1969";
	public const string BritishFirstNo1Id = "british_first_no1";
	public const string FirstMajorBuyoutId = "first_major_buyout";
	public const string BuyoutWaveId = "buyout_wave";

	// E3: 20-card personal-event deck
	public const string DeckBSideMistakeId = "deck_bside_by_mistake";
	public const string DeckMotherPhonesId = "deck_mother_phones";
	public const string DeckSameDressId = "deck_same_dress";
	public const string DeckHighSchoolPaperId = "deck_high_school_paper";
	public const string DeckMislabelled300Id = "deck_mislabelled_300";
	public const string DeckImposterBandId = "deck_imposter_band";
	public const string DeckDjDaughterWeddingId = "deck_dj_daughter_wedding";
	public const string DeckExActNewSingleId = "deck_exact_new_single";
	public const string DeckNyeLostItemId = "deck_nye_lost_item";
	public const string DeckCoffeeOnLedgerId = "deck_coffee_on_ledger";
	public const string DeckPayphoneDimesId = "deck_payphone_dimes";
	public const string DeckDemoShoeboxId = "deck_demo_in_shoebox";
	public const string DeckSleeveTypoId = "deck_sleeve_typo";
	public const string DeckBarberRadioId = "deck_barber_radio";
	public const string DeckJukeboxRepairId = "deck_jukebox_repair";
	public const string DeckLandlordNoiseId = "deck_landlord_noise";
	public const string DeckWrongRoyaltyStubId = "deck_wrong_royalty_stub";
	public const string DeckFanLetterBusId = "deck_fan_letter_bus";
	public const string DeckBorrowedVanId = "deck_borrowed_van";
	public const string DeckLateNightEngineerId = "deck_late_night_engineer";

	// Topical pop-culture headlines opening a 14-day rush acetate window
	public const string TopicalMaris61Id = "maris_61_1961";
	public const string TopicalGlennOrbitId = "glenn_orbit_1962";
	public const string TopicalTelstarId = "telstar_1962";
	public const string TopicalMarilynId = "marilyn_1962";
	public const string TopicalSurgeonGeneralId = "surgeon_general_1964";
	public const string TopicalClayListonId = "clay_liston_1964";
	public const string TopicalWorldsFairId = "worlds_fair_1964";
	public const string TopicalBatmanId = "batman_1966";
	public const string TopicalSuperBowlId = "super_bowl_1967";

	public static readonly HashSet<string> TopicalEventIds = new(StringComparer.Ordinal) {
		TopicalMaris61Id, TopicalGlennOrbitId, TopicalTelstarId, TopicalMarilynId,
		TopicalSurgeonGeneralId, TopicalClayListonId, TopicalWorldsFairId, TopicalBatmanId, TopicalSuperBowlId
	};

	public const float TopicalRushAcetateCost = 40f;
	public const int TopicalWindowDays = 14;

	public static readonly GameDate PayolaLawDate = new(1960, 9, 13);
	public static readonly GameDate Election1960Date = new(1960, 11, 8);
	public static readonly GameDate Inauguration1961Date = new(1961, 1, 20);
	public static readonly GameDate JfkAssassinationDate = new(1963, 11, 22);
	public static readonly GameDate JfkMemorialPitchDate = new(1963, 11, 23);
	public static readonly GameDate JfkMourningNoticeDate = new(1963, 11, 24);
	public static readonly GameDate RnbChartVanishesDate = new(1963, 11, 30);
	public static readonly GameDate RnbChartReturnsDate = new(1965, 1, 30);
	public static readonly GameDate CivilRightsActDate = HardRoadRules.CivilRightsActDate;
	public static readonly GameDate ExciseRepealDate = PlayerDesk.ExciseRepealDate;
	public static readonly GameDate Watts1965Date = new(1965, 8, 11);
	public static readonly GameDate MarriageExemptionDate = new(1965, 8, 26);
	public static readonly GameDate FmRuleActiveDate = new(1967, 1, 1);
	public static readonly GameDate Monterey1967Date = new(1967, 6, 16);
	public static readonly GameDate Newark1967Date = new(1967, 7, 12);
	public static readonly GameDate Detroit1967Date = new(1967, 7, 23);
	public static readonly GameDate RollingStone1967Date = new(1967, 11, 9);
	public static readonly GameDate KingAssassinationDate = new(1968, 4, 4);
	public static readonly GameDate RfkAssassinationDate = new(1968, 6, 5);
	public static readonly GameDate ChicagoDncDate = new(1968, 8, 28);
	public static readonly GameDate Apollo11Date = new(1969, 7, 20);
	public static readonly GameDate Woodstock1969Date = new(1969, 8, 15);
	public static readonly GameDate DraftLotteryDate = new(1969, 12, 1);
	public static readonly GameDate Altamont1969Date = new(1969, 12, 6);
	public const float Election1960BetAmount = 20f;
	public const float PayolaTidyLedgerCost = 35f;
	public const float MemorialRushAcetateCost = 45f;
	public const float MemorialCarefulCost = 75f;
	public const float MarriageRingLoanCost = 25f;
	public const float DraftDoctorCost = 150f;
	public const float DeckMotherGoodwillCost = 10f;
	public const float DeckSecondDressCost = 15f;
	public const float DeckRelabelCost = 20f;
	public const int DeckCooldownDays = 7;
	public const int DeckFirstWeekGuardDays = 7;
	public const int DeckSetPieceGuardDays = 3;

	public static readonly IReadOnlyList<WorldEventDef> All = new[] {
		// ── E1: 1960 ───────────────────────────────────────────────────────────────────────────
		new WorldEventDef(
			PayolaHearings1960Id,
			"Washington opens the payola hearings",
			WorldEventKind.Dated, WorldEventSize.Situation, WorldEventChannel.Paper,
			Sender: "The trades",
			Phase: "E1",
			Summary: "The House subcommittee opened on the record business this morning. Stations are watching their mail, and jocks are asking who kept copies of what.",
			Date: new GameDate(1960, 2, 8),
			EndDate: PayolaLawDate,
			RequiresPlayerChoice: false,
			SourceChecked: false,
			Implemented: true,
			SlipVerbs: "Check your station calls, weigh any envelope before sending it, or keep your books clean through the spring."),

		new WorldEventDef(
			PayolaJockVisit1960Id,
			"A jock drops by in person",
			WorldEventKind.Dated, WorldEventSize.Visit, WorldEventChannel.Door,
			Sender: "A local jock",
			Phase: "E1",
			Summary: "{jock} from {station} came up the stairs instead of calling. He kept his hat on and asked straight out what your books say about him.",
			Date: new GameDate(1960, 3, 14),
			RequiresPlayerChoice: true,
			SourceChecked: false,
			Implemented: true),

		new WorldEventDef(
			PayolaLaw1960Id,
			"Undisclosed payola becomes a federal misdemeanour",
			WorldEventKind.Dated, WorldEventSize.Situation, WorldEventChannel.Paper,
			Sender: "The trades",
			Phase: "E1",
			Summary: "The Communications Act amendments took effect today (Public Law 86-752). Cash under the desk carries real criminal teeth now; the trade is already talking about independent promoters.",
			Date: PayolaLawDate,
			RequiresPlayerChoice: false,
			SourceChecked: true,
			Implemented: true,
			SlipVerbs: "Review open promotion arrangements and station relationships."),

		new WorldEventDef(
			Election1960Id,
			"Election night: somebody wants a bet",
			WorldEventKind.Dated, WorldEventSize.Visit, WorldEventChannel.Door,
			Sender: "Your holder",
			Phase: "E1",
			Summary: "{holder} caught you on the way out with a folded newspaper and a twenty. He has a framed portrait leaning against the credenza and asks which man you're backing.",
			Date: Election1960Date,
			RequiresPlayerChoice: true,
			SourceChecked: true,
			Implemented: true),

		// ── Pop-culture topical headlines (open a 14-day rush acetate window; never stop a skip) ─
		new WorldEventDef(
			TopicalMaris61Id, "Maris hits 61",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The morning paper", "E3",
			"Roger Maris hit his sixty-first at Yankee Stadium. Half the publishers in town think there's a novelty side in it.",
			Date: new GameDate(1961, 10, 1), Implemented: true),

		new WorldEventDef(
			TopicalGlennOrbitId, "Glenn orbits the earth",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The morning paper", "E3",
			"John Glenn went round the earth three times. Everybody wants a song about the sky.",
			Date: new GameDate(1962, 2, 20), Implemented: true),

		new WorldEventDef(
			TopicalTelstarId, "Telstar goes up",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The morning paper", "E3",
			"A live picture crossed the Atlantic off a ball of wire in space. Somebody's already tuning a reverb tank.",
			Date: new GameDate(1962, 7, 10), Implemented: true),

		new WorldEventDef(
			TopicalMarilynId, "Marilyn Monroe dead at 36",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The morning paper", "E3",
			"The afternoon papers carry nothing else. A writer phones to say he has a ballad halfway down.",
			Date: new GameDate(1962, 8, 5), Implemented: true),

		new WorldEventDef(
			TopicalSurgeonGeneralId, "Surgeon General warns on smoking",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The morning paper", "E3",
			"Read out aloud in an office full of smoke. Nobody puts theirs out.",
			Date: new GameDate(1964, 1, 11), Implemented: true),

		new WorldEventDef(
			TopicalClayListonId, "Clay beats Liston",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The morning paper", "E3",
			"Miami Beach, seventh round. Half the country stayed up arguing about it.",
			Date: new GameDate(1964, 2, 25), Implemented: true),

		new WorldEventDef(
			TopicalWorldsFairId, "The World's Fair opens in Queens",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The morning paper", "E3",
			"The Unisphere, the Belgian waffles, and ten novelty singles chasing the same postcard.",
			Date: new GameDate(1964, 4, 22), Implemented: true),

		new WorldEventDef(
			TopicalBatmanId, "Batman hits television",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The morning paper", "E3",
			"Every kid in town watched it twice. Every publisher wants a fuzztone theme by Monday.",
			Date: new GameDate(1966, 1, 12), Implemented: true),

		new WorldEventDef(
			TopicalSuperBowlId, "The first Super Bowl",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The morning paper", "E3",
			"Green Bay over Kansas City in Los Angeles. Plenty of empty seats and plenty of airtime.",
			Date: new GameDate(1967, 1, 15), Implemented: true),

		new WorldEventDef(
			CubanCrisis1962Id, "Nobody plans past Friday",
			WorldEventKind.Dated, WorldEventSize.Situation, WorldEventChannel.Paper,
			"The morning paper", "E6",
			"Ships in the Caribbean, quiet phones in every office. Orders pause while everyone listens to the news.",
			Date: new GameDate(1962, 10, 22), EndDate: new GameDate(1962, 10, 28), Implemented: true,
			SlipVerbs: "Keep routine office work tight until the ships turn around."),

		new WorldEventDef(
			CubanCrisisEnds1962Id, "The week lifts",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The morning paper", "E6",
			"The phones started ringing again before noon. Everybody is booking dances for Friday.",
			Date: new GameDate(1962, 10, 28), Implemented: true),

		new WorldEventDef(
			MarchOnWashington1963Id, "The March on Washington",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The morning paper", "E6",
			"A quarter of a million people gathered on the Mall. Half the songwriters in town stayed quiet by the television.",
			Date: new GameDate(1963, 8, 28), Implemented: true),

		new WorldEventDef(
			BirminghamBombing1963Id, "Birmingham, Sunday morning",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The morning paper", "E6",
			"Four girls killed at Sixteenth Street Baptist Church. The afternoon calls are short and quiet.",
			Date: new GameDate(1963, 9, 15), Implemented: true),

		new WorldEventDef(
			JfkAssassination1963Id, "22 November 1963",
			WorldEventKind.Dated, WorldEventSize.SetPiece, WorldEventChannel.Desk,
			"The desk radio", "E2",
			"The radio breaks off in the middle of a record.",
			Date: JfkAssassinationDate, RequiresPlayerChoice: true, SourceChecked: true, Implemented: true,
			SlipVerbs: "Call the stations, check anything shipping next week, or leave the slip on the desk."),

		new WorldEventDef(
			JfkMemorialPitch1963Id, "The memorial record",
			WorldEventKind.Dated, WorldEventSize.Visit, WorldEventChannel.Desk,
			"The Suit", "E2",
			"The Suit lays a blank sleeve on the blotter: \"We got something here.\" Across the room, the Ear won't look at either of you.",
			Date: JfkMemorialPitchDate, RequiresPlayerChoice: true, SourceChecked: true, Implemented: true),

		new WorldEventDef(
			JfkMourningWeek1963Id, "Solemn radio until Monday",
			WorldEventKind.Dated, WorldEventSize.Visit, WorldEventChannel.Paper,
			"The trades", "E2",
			"Top 40 stations are switching to solemn music ahead of Monday's funeral. A record shipped into this week disappears into the silence.",
			Date: JfkMourningNoticeDate, RequiresPlayerChoice: true, SourceChecked: true, Implemented: true),

		new WorldEventDef(
			RnbChartVanishes1963Id, "The R&B chart is gone",
			WorldEventKind.Dated, WorldEventSize.Situation, WorldEventChannel.Paper,
			"Billboard", "E5",
			"This week's issue has no R&B page. Nobody explains why. You can no longer point at a single trade number when you pitch distributors, bookers, or the holder.",
			Date: RnbChartVanishesDate, EndDate: RnbChartReturnsDate, SourceChecked: true, Implemented: true,
			SlipVerbs: "Check your reorders, talk to Black-owned shops and R&B jocks, and trust the Street until the page comes back."),

		new WorldEventDef(
			RnbChartReturns1965Id, "The R&B chart is back",
			WorldEventKind.Dated, WorldEventSize.Situation, WorldEventChannel.Paper,
			"Billboard", "E5",
			"The R&B singles page returned to the trade paper this morning, again without explanation.",
			Date: RnbChartReturnsDate, SourceChecked: true, Implemented: true,
			SlipVerbs: "Open the R&B tab on the trade sheet to read this week's list."),

		new WorldEventDef(
			FmRuleAdopted1964Id, "FCC adopts FM non-duplication rule",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The trades", "E6",
			"The FCC ruled against simulcasting on FM. Nobody expects it to take hold anytime soon.",
			Date: new GameDate(1964, 7, 1), SourceChecked: true, Implemented: true),

		new WorldEventDef(
			CivilRightsAct1964Id, "The Civil Rights Act is signed",
			WorldEventKind.Dated, WorldEventSize.Situation, WorldEventChannel.Paper,
			"The morning paper", "E6",
			"Some doors open at once; others only on paper. The drummer still phones ahead.",
			Date: CivilRightsActDate, RequiresPlayerChoice: true, SourceChecked: true, Implemented: true,
			SlipVerbs: "Check the road facts for each stop before booking a tour."),

		new WorldEventDef(
			BossRadio1965Id, "Tighter playlists out of Los Angeles",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The trades", "E6",
			"Boss Radio hit Los Angeles with shorter playlists and less room for a jock's own taste. Program directors east of the Rockies are taking notes.",
			Date: new GameDate(1965, 5, 12), Implemented: true),

		new WorldEventDef(
			ExciseRepeal1965Id, "Record excise tax repealed",
			WorldEventKind.Dated, WorldEventSize.Visit, WorldEventChannel.Paper,
			"The trades", "E6",
			"Public Law 89-44 repealed the ten-percent federal excise tax on records. A rare gift — singles drop from $0.98 to $0.94 at the counter unless the label holds the margin.",
			Date: ExciseRepealDate, RequiresPlayerChoice: true, SourceChecked: true, Implemented: true),

		new WorldEventDef(
			Watts1965Id, "Six days in Watts",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The morning paper", "E6",
			"Shops closed across South Central Los Angeles. Deliveries and club dates in the basin are backed up.",
			Date: Watts1965Date, Implemented: true),

		new WorldEventDef(
			MarriageExemption1965Id, "Marriage exemption ends at midnight",
			WorldEventKind.Dated, WorldEventSize.Visit, WorldEventChannel.Door,
			"Your bass player", "E4",
			"{member} of {act} shows up at five o'clock with a girl and no ring. The White House just signed the order ending the exemption for childless married men at midnight.",
			Date: MarriageExemptionDate, RequiresPlayerChoice: true, SourceChecked: true, Implemented: true),

		new WorldEventDef(
			DraftNoticeId, "Draft notice on the blotter",
			WorldEventKind.Triggered, WorldEventSize.Visit, WorldEventChannel.Mail,
			"Selective Service", "E4",
			"{member} of {act} received his induction notice. You have a short window before he leaves.",
			RequiresPlayerChoice: true, SourceChecked: true, Implemented: true),

		new WorldEventDef(
			ServiceDeathVisitId, "Word from overseas",
			WorldEventKind.Triggered, WorldEventSize.Visit, WorldEventChannel.Phone,
			"The band", "E4",
			"{caller} called from home. {member} of {act} isn't coming back from the service.",
			RequiresPlayerChoice: true, SourceChecked: true, Implemented: true),

		new WorldEventDef(
			FmRuleActive1967Id, "Four empty hours on FM",
			WorldEventKind.Dated, WorldEventSize.Visit, WorldEventChannel.Phone,
			"A late-night jock", "E6",
			"After three years of delays, FM non-duplication is finally biting. A late-night jock with four empty hours asks what else is on your LP.",
			Date: FmRuleActiveDate, RequiresPlayerChoice: true, SourceChecked: true, Implemented: true),

		new WorldEventDef(
			Monterey1967Id, "Monterey asks for an act",
			WorldEventKind.Dated, WorldEventSize.Visit, WorldEventChannel.Phone,
			"A West Coast promoter", "E6",
			"Three days at the fairgrounds in Monterey. No real fee to speak of, just every booking agent from New York and Los Angeles standing in the grass.",
			Date: Monterey1967Date, RequiresPlayerChoice: true, Implemented: true),

		new WorldEventDef(
			Newark1967Id, "Newark burns",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The morning paper", "E6",
			"Downtown Newark shut down for the week. Freight and mail out of north Jersey are stuck.",
			Date: Newark1967Date, Implemented: true),

		new WorldEventDef(
			Detroit1967Id, "Detroit, July 1967",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The morning paper", "E6",
			"Curfew across Detroit. Twelfth Street is gone and every local room went dark.",
			Date: Detroit1967Date, Implemented: true),

		new WorldEventDef(
			RollingStone1967Id, "A kid from Rolling Stone calls",
			WorldEventKind.Dated, WorldEventSize.Visit, WorldEventChannel.Phone,
			"Rolling Stone", "E6",
			"He wants an interview and has never heard of your single. For the first time, somebody asks about the album.",
			Date: RollingStone1967Date, RequiresPlayerChoice: true, Implemented: true),

		new WorldEventDef(
			KingAssassination1968Id, "4 April 1968",
			WorldEventKind.Dated, WorldEventSize.SetPiece, WorldEventChannel.Phone,
			"The desk phone", "E6",
			"The phone starts ringing and does not stop.",
			Date: KingAssassinationDate, RequiresPlayerChoice: true, Implemented: true,
			SlipVerbs: "Check open bookings, shops, and Black radio stations tonight."),

		new WorldEventDef(
			RfkAssassination1968Id, "5 June 1968",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The morning paper", "E6",
			"Los Angeles, after midnight. A repeat of a silence you recognise.",
			Date: RfkAssassinationDate, Implemented: true),

		new WorldEventDef(
			ChicagoDnc1968Id, "Chicago, August 1968",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The trades", "E6",
			"Stations are getting nervous about political records after the convention week in Chicago.",
			Date: ChicagoDncDate, Implemented: true),

		new WorldEventDef(
			Apollo11_1969Id, "Apollo 11",
			WorldEventKind.Dated, WorldEventSize.SetPiece, WorldEventChannel.Desk,
			"The television", "E6",
			"A Sunday night. Nobody wants anything from you. Choose where you watch it.",
			Date: Apollo11Date, RequiresPlayerChoice: true, Implemented: true),

		new WorldEventDef(
			Woodstock1969Id, "Upstate in August",
			WorldEventKind.Dated, WorldEventSize.Visit, WorldEventChannel.Phone,
			"A festival promoter", "E6",
			"A farm upstate expects more kids than the roads can hold. It pays in mud, helicopters, and maybe a crowd that remembers.",
			Date: Woodstock1969Date, RequiresPlayerChoice: true, Implemented: true),

		new WorldEventDef(
			Altamont1969Id, "Altamont",
			WorldEventKind.Dated, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The morning paper", "E6",
			"A free concert in California ended badly. The trades call it the hangover.",
			Date: Altamont1969Date, Implemented: true),

		new WorldEventDef(
			DraftLottery1969Id, "The draft lottery",
			WorldEventKind.Dated, WorldEventSize.Visit, WorldEventChannel.Desk,
			"The band", "E4",
			"The whole band crowded round one television for the capsules.",
			Date: DraftLotteryDate, RequiresPlayerChoice: true, SourceChecked: true, Implemented: true),

		// ── Triggered templates (E0 trigger bus captures real IDs and titles) ─────────────────
		new WorldEventDef(
			BritishFirstNo1Id, "A British act tops the American chart",
			WorldEventKind.Triggered, WorldEventSize.Visit, WorldEventChannel.Phone,
			"The Ear", "Invasion",
			"\"{title}\" by {act} topped the American chart. They're from where?",
			Trigger: WorldEventTriggerKind.RecordHitNumberOne),

		new WorldEventDef(
			FirstMajorBuyoutId, "{major} takes {label}",
			WorldEventKind.Triggered, WorldEventSize.Headline, WorldEventChannel.Paper,
			"The trades", "Buyouts",
			"{major} absorbed {label}. Somebody in New York is writing bigger cheques.",
			Trigger: WorldEventTriggerKind.DistributionAbsorb, Implemented: true),

		new WorldEventDef(
			BuyoutWaveId, "The majors are buying independents",
			WorldEventKind.Triggered, WorldEventSize.Situation, WorldEventChannel.Paper,
			"The trades", "Buyouts",
			"Another independent went under a major's wing ({major} took {label}). Your distributor's rep has gone vague about next year.",
			Trigger: WorldEventTriggerKind.DistributionAbsorb, Implemented: true)
	};

	private static readonly Dictionary<string, WorldEventDef> ById =
		All.ToDictionary(e => e.Id, StringComparer.Ordinal);

	public static WorldEventDef Find(string id) => id != null && ById.TryGetValue(id, out var def) ? def : null;

	public static IEnumerable<WorldEventDef> DatedOn(GameDate date) =>
		All.Where(e => e.Kind == WorldEventKind.Dated && e.Date == date);

	public static IEnumerable<WorldEventDef> EndingOn(GameDate date) =>
		All.Where(e => e.Kind == WorldEventKind.Dated && e.EndDate == date);

	public static string Fill(string template, IReadOnlyDictionary<string, string> tokens) {
		if (string.IsNullOrEmpty(template) || tokens == null || tokens.Count == 0) return template;
		string result = template;
		foreach (var kv in tokens) result = result.Replace("{" + kv.Key + "}", kv.Value ?? string.Empty, StringComparison.Ordinal);
		return result;
	}

	/// <summary>The portrait hanging in the holder's office (E1 plants E2's 1963 scene).
	/// Floria starts with Nixon on election night 1960 and hangs Kennedy by Inauguration Day.</summary>
	public static string HolderPortrait(PlayerDesk.LienHolder holder, bool afterInauguration) => holder switch {
		PlayerDesk.LienHolder.Floria => afterInauguration ? "John F. Kennedy" : "Richard Nixon",
		PlayerDesk.LienHolder.Sawyer => "John F. Kennedy",
		PlayerDesk.LienHolder.Kubiak => "Dwight D. Eisenhower",
		PlayerDesk.LienHolder.Winters => "Abraham Lincoln",
		PlayerDesk.LienHolder.Germain => "Jack Germain (8x10 glossy)",
		_ => "John F. Kennedy"
	};
}
