using System;
using Godot;

// Kept as plain C# class since it's generated at runtime
[Serializable]
public class Musician {
	public string personId;
	// Phase 1 observation metadata. Existing economic identity fields remain authoritative.
	public GeographicIdentity geography;
	public string firstName;
	public string lastName;
	public string FullName => $"{firstName} {lastName}";
	/// <summary>The family background the name was drawn for (a key of Data/Naming/people.mix.json), which the portrait
	/// agrees with. Null for people from saves made before it existed; read it through People.BackgroundOf.</summary>
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public string background;
	public bool isMale;
	public int birthYear;
	/// <summary>Rolled band ethnicity ("black", "british", "italian", or null when unspecified / legacy save). Never drawn
	/// separately from name generation.</summary>
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public string ethnicity;

	public MusicianRole primaryRole;
	/// <summary>What else this person plays or sings (None for nothing). Assigned by MemberRoleService; read it through
	/// MemberRoleService.Secondary, which assigns it for people loaded from saves made before it existed.</summary>
	public MusicianRole secondaryRole;
	public int secondaryRoleVersion;
	public bool isLeadVocalist;
	public bool isPrimaryWriter;
	public bool isBandLeader;

	public float technicalSkill;
	public float creativity;
	public float musicalVersatility;
	public float stagePresence;
	public float studioEfficiency;

	public float ego;
	public float ambition;
	public float reliability;
	public float loyalty;
	public float temperament;

	public bool isFoundingMember;
	public int joinedYear;
	public bool isActive = true;
	public string reasonLeft;

	// Person-level recognition (SimTools/CelebrityRecognitionDirective.md §8.2, "E-lite"). A fraction
	// of each act-recognition gain reads down to the active members, weighted by visibility, so the
	// front person accrues a name and a sideman does not. These are write-only accumulators: honest
	// biography that stays inert until presentation (§9). Untouched unless recognition is observing.
	// Deliberately NOT adding actAssociation/irreplaceability -- those are dead until lineup churn
	// exists ([[lineup-churn-never-fires]]) and would be pure declared-and-never-read fields.
	public float personalRecognition;   // mass familiarity with THIS person
	public float liveReputation;        // the performer's name: leads / high stagePresence
	public float creativeReputation;    // the maker's name: writers / high creativity
	// --fame-claims (BandFameRedesignDirective.md §3.5): fans who followed this person out of an act, held until their
	// next act. Null without the switch.
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public PortableFame portableFame;

	// ---- Band-member simulation (SimTools/BandMemberSimulationDirective.md) ---------------------------
	// Every field below names its reader in the directive's §4.2 table. All default to zero/null, so an old
	// save and a run with the feature off carry nothing meaningful here.

	// Phase 1b -- split axes, keyed and ANCHORED on technicalSkill, which stays the stored, authoritative
	// value. Nothing existing reads these until a later phase switches a reader (5b: PolarActProfileDeriver;
	// 5: RecalculateStats through growth). axesVersion 0 means "not generated yet".
	public int axesVersion;
	public float instrumentalSkill;
	public float vocalPower;
	public float vocalControl;
	public float diction;
	public float ceilingInstrumental;   // growth origin -> ceiling; scouting reads tells, never this
	public float ceilingVocal;
	public float developmentRate;       // how fast work turns into skill
	public float formationInstrumental; // the growth origin, set once
	public float formationVocalPower;
	public float formationVocalControl;
	public float formationDiction;
	public float formationTechnical;    // technicalSkill at formation: growth moves the live value from here
	public float sightReading;          // read by the session-hire price and outcome (Band Room)

	// Phase 2 -- life state, written at the year boundary by BandLifeService.
	public float roadYears;             // accumulated road load; decline, Burnout, romance and road hazards
	public float substanceLoad;         // 0..1; reliability drift, Reliability strain, bust and death hazards
	public int substanceHeavyYears;     // years spent above the death-hazard threshold
	public MusicianPartner partner;     // sparse
	public bool hasChildren;            // draft-exempt; road reluctance
	public MemberLifeState lifeState;
	public int lifeStateUntilYear;      // Drafted, Jailed, Injured: the year they come home
	public int lifeStateUntilWeek;      // --weekly-life-exits: the chart week they come home (0 = the year-end pass decides)
	public int deathYear;
	public DeathChannel deathChannel;

	// Membership facts for the CURRENT act (reset on joining a new one; see BandLifeService.JoinAct).
	public DepartureStage departureStage;
	public int stageEnteredYear;
	/// <summary>--continuous-band-life: the chart week the current stage began (stages escalate after 52 weeks held).</summary>
	public int stageEnteredWeek;
	public int brewingYears;
	public StrainCause stageCause;
	public string stageAgainstPersonId; // the other side of the worst edge, when there is one
	// Observe-only counterfactual (Phase 2): the year this person WOULD have left. Measured as gone from then
	// on so a would-be departure is counted once, while the economy's lineup is left exactly as it was.
	public int observedGoneYear;

	// Phase 5 -- growth and personality drift (closed form; see MemberGrowthService).
	public float effectiveHours;
	public bool traitsBaselined;
	public float generatedEgo, generatedLoyalty, generatedTemperament, generatedReliability;
	public float formationCreativity;   // the creativity growth declines from; 0 until first seen
	public int growthOriginYear;        // the year growth first saw this person: decline is measured from the age then

	// Phase 4e -- wealth (MemberWealthService, §4.15). Written at the year boundary; read only by the wealth readers.
	public float wealth;
	public bool wealthBaselined;
	public double writerUnitsAtYearStart; // share-weighted charted units already paid into wealth
	// Early-game: the writer's half of radio performance royalties on songs the player's label publishes, paid to the person on
	// the performing-rights statement. Zero in AI-only worlds. MemberWealthService adds the year's increase to writer income.
	public double writerPerformanceEarnings, writerPerformanceAtYearStart;
	public float lastYearIncome, lastYearWriterIncome;
	/// <summary>Gross live pay last year (rooms plus the unrealized working year); a quarter of it reaches wealth.</summary>
	public float lastYearLiveIncome;

	// Phase 4f -- road fatigue (§4.16): a recovering level. Written every band-life year; read by the exhaustion
	// hazard only with --enable-road-fatigue (roadYears stays the lifetime exposure for travel and romance).
	public float fatigue;
	public bool fatigueBaselined;

	// Phase 7 -- identity on people (MemberIdentityService, §4.12). identityVersion 0 means "not generated yet".
	public int identityVersion;
	public float identityToughness, identitySophistication, identitySincerity, identityMaturity;
	public float[] identityGenerated;   // drift is bounded around these

	// Repertoire influence (RepertoireInfluenceService): the songs this person knows from records and club sets,
	// most recent last, at most RepertoireInfluenceService.CarryLimit. Null until they play something.
	public System.Collections.Generic.List<CarriedSong> carriedSongs;

	// ---- Live touring Phase 1 (SimTools/LiveTouringDirective.md §3). All zero/null with the switches off. -----------
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public int craftVersion;                  // 0: stage and studio ceilings not drawn yet
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float formationStage;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float formationStudio;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float ceilingStage;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float ceilingStudio;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float stageHours;                  // effective hours in front of people
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float studioHours;                 // effective hours on a studio floor
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public int liveYear;                      // the year liveCovered belongs to
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float liveCovered;                 // share of that year already credited as it happened
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float handRust;
	/// <summary>--ai-touring: this member's road pay since the last January pass, after lodging, food, gas and crew.
	/// <see cref="MemberWealthService"/> books it with the year's other live pay and clears it.</summary>
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float roadPayThisYear;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float stageRust;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public int handIdleDays;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public int stageIdleDays;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float dayPlayHours;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float dayStageHours;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public int workWeek;                      // scene week weekStageHours counts
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float weekStageHours;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public float[] hoursByKind;           // by WorkKind: what actually taught them

	// Live touring Phase 2 (--rehearsal-room, --writer-growth).
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float tiredness;                   // 0..1, the player's acts, daily
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float dawnTiredness;               // what learning reads through the day
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float voiceWear;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public bool voiceWarned;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float formationReading;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float ceilingReading;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float readingHours;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float ceilingWriting;              // 0 until writer growth first sees them
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float formationWriting;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float writerLessons;               // what finishing and hearing songs has taught
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float writerGain;                  // the part of creativity that is growth, centred

	// Parameterless ctor for save/load deserialization (System.Text.Json). The population always builds
	// members through the ctor below; this exists only so a saved member can be rehydrated field-by-field.
	public Musician() { isActive = true; }

	public Musician(string id, string first, string last, bool male, int birthYear) {
		this.personId = id;
		this.firstName = first;
		this.lastName = last;
		this.isMale = male;
		this.birthYear = birthYear;
		this.isActive = true;
	}

	/// <summary>Age in <paramref name="year"/>: today's age when that is the current year, otherwise the age reached by its end.
	/// People turn a year older on their own birthday, not all together on the first of January.</summary>
	public int GetAge(int year) => year - birthYear - (BirthdayAhead(year, personId, ref birthday, ref birthdaySeed) ? 1 : 0);

	/// <summary>The birth year that makes somebody <paramref name="age"/> today, whenever their birthday falls.</summary>
	public static int BirthYearFor(string personId, int age, int year) {
		int day = 0; ulong seed = 0;
		return year - age - (BirthdayAhead(year, personId, ref day, ref seed) ? 1 : 0);
	}

	// month * 100 + day, worked out once from the person's id. Private, so it is not saved.
	private int birthday;
	private ulong birthdaySeed;
	private static bool BirthdayAhead(int year, string personId, ref int day, ref ulong seed) {
		GameDate? today = TimeManager.Instance?.CurrentDate;
		if (today is not { } now || now.year != year) return false;
		if (day == 0 || seed != BandLife.WorldSeed) {
			var (month, dayOfMonth) = PlayerDesk.BirthdayOf(personId);
			(day, seed) = (month * 100 + dayOfMonth, BandLife.WorldSeed);
		}
		return day > now.month * 100 + now.day;
	}

	public float GetOverallTalent() => (technicalSkill * 0.4f) + (creativity * 0.3f) + (stagePresence * 0.3f);

	public float GetDramaRisk() => (ego * 0.3f) + (ambition * 0.25f) + ((1f - loyalty) * 0.25f) + ((1f - temperament) * 0.2f);

	// Solo intent (BandMemberSimulationDirective §12-13). Success, not tenure alone, sets the urge to leave: each year
	// in a group that has had top-40 hits adds to it (Ruffin, Medley, Durham left after years of hits). The old form
	// added every year to the ties instead and passed ~2-4% of the leads who already had the fame and the spotlight.
	// Sized offline on bms2-obs-1001: of the 91 groups with 5+ top-40 hits, 17.6% then hold a member who clears
	// intent, the fame bar and the spotlight at once, against the reference set's 17.6% of 91 top-40 groups.
	public const float SoloSuccessPullPerYear = 0.05f;
	public const int SoloSuccessPullMaxYears = 6;
	public const float SoloSuccessHitsForFullPull = 2f;
	public const float SoloTiesBase = 0.15f;

	/// <param name="independence">Phase 4e: the urge a member's own money adds (0 unless the wealth readers are on).</param>
	public bool WouldConsiderSoloCareer(int yearsInGroup, int groupHits, float independence = 0f) {
		if (!isLeadVocalist && stagePresence < 0.7f) return false;
		float soloUrge = ambition * 0.4f + ego * 0.3f + stagePresence * 0.2f + independence;
		float success = Math.Min(1f, Math.Max(0, groupHits) / SoloSuccessHitsForFullPull);
		float successPull = SoloSuccessPullPerYear * Math.Min(yearsInGroup + 1, SoloSuccessPullMaxYears) * success;
		float groupTies = loyalty * 0.5f;
		return (soloUrge + successPull) > (groupTies + SoloTiesBase);
	}
}
