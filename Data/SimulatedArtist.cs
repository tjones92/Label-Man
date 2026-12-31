using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

[Serializable]
public class SimulatedArtist {
	public string artistId;
	public string stageName;
	public ActRepertoireState repertoireState;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public ActHitHistory hitHistory;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public ActProjectBrief pendingDirectProject;

	// Planning view only. Members, fanbase and career history are shared.
	internal ActCreativePlan projectSound;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public ArtistSonicPersona persona;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public ActCareerHistory arc;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public ActReception reception;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public CreativeHistory collaborators;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public Dictionary<string,ActRelease> publicIssues;

	internal SimulatedArtist ProjectView(ActProjectBrief brief) => ProjectView(brief.genre, brief.creative);
	internal SimulatedArtist ProjectView(Genre genre, ActCreativePlan plan = null) {
		if (primaryGenre == genre && plan == null) return this;
		var view = (SimulatedArtist)MemberwiseClone();
		view.projectSound = plan;
		if (primaryGenre != genre) view.secondaryGenre = primaryGenre;
		view.primaryGenre = genre;
		return view;
	}
	// Explicit performance-role authoring; absent in older saves preserves the solo-vocal fallback.
	public bool instrumentalPerformance;
	public ArtistType type;
	public List<Musician> members = new List<Musician>();
	// Non-serialized runtime caches (100% derived; never persisted in saves).
	[System.Text.Json.Serialization.JsonIgnore] private string prospectActivationKeyId;
	[System.Text.Json.Serialization.JsonIgnore] private ulong prospectActivationKey;
	internal ulong GetProspectActivationKeyCached() {
		if (!string.Equals(prospectActivationKeyId, artistId, StringComparison.Ordinal)) {
			prospectActivationKeyId = artistId;
			prospectActivationKey = ArtistManager.GetProspectActivationKey(artistId);
		}
		return prospectActivationKey;
	}
	[System.Text.Json.Serialization.JsonIgnore] internal ulong patienceCacheSeed;
	[System.Text.Json.Serialization.JsonIgnore] internal int patienceCacheYear = int.MinValue;
	[System.Text.Json.Serialization.JsonIgnore] internal int patienceCacheSpell = -1;
	[System.Text.Json.Serialization.JsonIgnore] internal bool patienceCachePersonal;
	[System.Text.Json.Serialization.JsonIgnore] internal ulong patienceCacheMemberKey;
	[System.Text.Json.Serialization.JsonIgnore] internal float patienceCacheResolve;
	[System.Text.Json.Serialization.JsonIgnore] internal int patienceCacheSearchWeeks = -1;
	[System.Text.Json.Serialization.JsonIgnore] internal int patienceCacheRestWeeks = -1;
	[System.Text.Json.Serialization.JsonIgnore] internal ulong patienceLuckSeed;
	[System.Text.Json.Serialization.JsonIgnore] internal string patienceLuckArtistId;
	[System.Text.Json.Serialization.JsonIgnore] internal int patienceLuckSpell = -1;
	[System.Text.Json.Serialization.JsonIgnore] internal float patienceSearchLuck;
	[System.Text.Json.Serialization.JsonIgnore] internal float patienceRestLuck;
	[System.Text.Json.Serialization.JsonIgnore] internal bool patienceSearchLuckValid;
	[System.Text.Json.Serialization.JsonIgnore] internal bool patienceRestLuckValid;
	[System.Text.Json.Serialization.JsonIgnore] internal List<Musician> cachedActiveLineupSource;
	[System.Text.Json.Serialization.JsonIgnore] internal int cachedActiveLineupListCount = -1;
	[System.Text.Json.Serialization.JsonIgnore] internal string[] cachedActiveLineupRawIds;
	[System.Text.Json.Serialization.JsonIgnore] internal ulong cachedActiveLineupHash;

	public Genre primaryGenre;
	public Genre secondaryGenre;
	public string homeRegion;
	// Phase 1 observation metadata. Existing economic identity fields remain authoritative.
	public GeographicIdentity geography;
	public List<SceneParticipation> sceneParticipations;
	// Recruitment asks every label x act per day whether a dated guest row reaches the label's scene. Only these rows
	// can answer yes, and they are append-only with fixed fields (ObserveArtist edits Resident rows alone), so the
	// filtered view stays valid until the list is replaced or grows. Private: saves never see it.
	private List<SceneParticipation> guestRowsSource;
	private int guestRowsCount = -1;
	private List<SceneParticipation> guestRows;
	internal List<SceneParticipation> RecruitmentGuestRows() {
		if (!ReferenceEquals(guestRowsSource, sceneParticipations) || guestRowsCount != (sceneParticipations?.Count ?? -1)) {
			guestRowsSource = sceneParticipations;
			guestRowsCount = sceneParticipations?.Count ?? -1;
			guestRows = null;
			if (sceneParticipations != null)
				foreach (var p in sceneParticipations)
					if (p.relationship is not (SceneRelationship.Resident or SceneRelationship.Alumnus) && p.endWeek.HasValue &&
						!string.IsNullOrWhiteSpace(p.provenance)) (guestRows ??= new()).Add(p);
		}
		return guestRows;
	}
	public List<SceneRecruitmentRecord> sceneRecruitmentHistory;
	public List<SceneMarketDecision> sceneMarketHistory; // Optional, bounded, completed decisions only; never an AI reader.
	public int formedYear;
	public ArtistCohort cohort = ArtistCohort.InitialLegacy;
	// Participation in the enabled first-contract labor market is intentionally
	// distinct from lifecycle, career, and ownership state.
	public ProspectMarketStatus prospectMarketStatus = ProspectMarketStatus.NotProspect;
	public ProspectMarketStatus prospectMarketStatusBeforeContract = ProspectMarketStatus.NotProspect;
	public int prospectSeekingWeeks;
	public int prospectLatentWeeks;
	public int prospectMarketSpellCount;
	public Genre formationPrimaryGenre;
	public Genre formationSecondaryGenre;

	public float vocalPower;
	public float musicianship;
	public float songwritingAbility;
	public float livePerformance;
	public float studioPerformance;
	public float groupCohesion;

	public CareerState careerState = CareerState.Unsigned;
	public string labelId;
	public bool isPlayerOwned;
	public int signedYear;
	public bool isActive = true;
	public string disbandReason;
	public ArtistLifecycleStatus lifecycleStatus = ArtistLifecycleStatus.Active;
	public ArtistDropReason lastDropReason = ArtistDropReason.Voluntary;
	public int lastPerformanceDropWeek = -1;
	public int performanceDropCount;
	public bool usesRepeatPerformanceRecovery;
	public int weeksContinuouslyUnowned;

	// These counters intentionally coexist with lifetime career counters.  They
	// are reset only by a free-agent signing, never by a same-label renewal.
	public int contractSequence;
	public int contractStartWeek = -1;
	public int contractTop40Hits;
	public int contractConsecutiveFlops;
	public int contractCompletedChartRuns;
	// Evidence a label can actually see short of a national hit. A first-contract act
	// reaches the Top 40 on 1.87% of its releases, so a probation window keyed only on
	// Top 40 is a bar 96% of signings cannot clear; charting anywhere on the Hot 100
	// (8.3%) and breaking out in a regional market (11.9%) are the observable results
	// that historically kept an act employed and carried a new sound to national notice.
	public int contractChartedRecords;
	public int contractRegionalBreakouts;
	/// <summary>--renewal-earned-option: the label's realized net on retired records released under this deal.</summary>
	public float contractRealizedNet;
	/// <summary>--renewal-earned-option: the week the current deal (or its last renewal) began, for banking retired records.</summary>
	public int contractNetStartWeek;
	public CareerState careerStateBeforeDrop = CareerState.Unsigned;
	public CareerState contractEntryCareerState = CareerState.Unsigned;
	public bool contractUsesExperiencedComebackPolicy;
	// Captured before a performance departure mutates careerState to Dropped, so
	// event telemetry retains the predicate that actually authorized the exit.
	public ArtistPerformanceEvaluationMode lastPerformanceEvaluationMode = ArtistPerformanceEvaluationMode.NormalCareer;
	public int lastRequiredPerformanceCompletedRuns;
	public int lastRequiredPerformanceConsecutiveFlops;
	public bool lastContractProbationPending;
	// A probation window is a minimum runway, not a coin flip. At the measured
	// first-contract Top 40 rate a two-release window terminated 96% of first
	// contracts and ended 90% of all careers, which is why no runtime-formed artist
	// reached Star in a decade. Four releases with no commercial evidence of any kind
	// is a genuinely failed act; the window restarts whenever evidence appears
	// (see CompleteChartRun), so one regional hit buys another four sides rather than
	// permanent immunity. The comeback window stays one release longer than the
	// first-contract window, preserving the authored ordering.
	public const int FirstContractFlopThreshold = 4;
	public const int ExperiencedComebackFlopThreshold = 5;
	// Two regional breakouts are the "a few regional hits brought the sound to
	// national attention" route onto the ladder, parallel to a single national Top 40.
	public const int RegionalBreakoutPromotionThreshold = 2;

	public float momentum;
	public float reputation;
	// --senior-cooling probe (§17u): chart week of the act's last Top 40 entry, and of its last cooling step.
	// Written only while the switch is on; SeniorCooling.Unset otherwise.
	public int seniorCoolingLastTop40Week = SeniorCooling.Unset;
	public int seniorCoolingLastStepWeek = SeniorCooling.Unset;
	public int seniorCoolingSteps;
	// --hit-act-cadence / --hit-act-retention probe (§17y): chart week of the act's last Top 40 entry.
	// Written only while a switch is on; HitActCadence.Unset otherwise.
	public int hitCadenceLastTop40Week = HitActCadence.Unset;
	// --hit-act-hype probe: chart weeks of the act's last Top 40 and Top 10. Written only while the switch is on.
	public int hypeLastTop40Week = HitActHype.Unset;
	public int hypeLastTop10Week = HitActHype.Unset;
	public float criticalAcclaim;

	// Celebrity-recognition stock (SimTools/CelebrityRecognitionDirective.md). Both [0,1],
	// both start at ~0 -- a high-stagePresence newcomer has star POTENTIAL, not public
	// awareness. publicRecognition is the mass-familiarity launch input; culturalStanding is
	// the slow legacy that landmarks and influence conversions feed. momentum stays as the
	// third, short-lived "hot right now" term; there is deliberately no currentVisibility.
	// Untouched unless ArtistRecognition is observing or enabled.
	public float publicRecognition;
	public float culturalStanding;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public ArtistFanbaseData fanbase;
	// Telemetry snapshot taken at each release, so the A/B can read recognition against the
	// outcome it preceded (causation, not correlation) rather than its post-outcome value.
	public float recognitionAtLastRelease;
	// Idempotent weekly-decay guard: the calendar decay pass runs at most once per artist per week.
	public int recognitionLastUpdatedWeek = -1;

	public int totalReleases;
	public int charted;
	public int top40Hits;
	public int top10Hits;
	public int numberOnes;
	public int weeksAtNumberOne;
	public int regionalBreakouts;
	public int consecutiveHits;
	public int consecutiveFlops;
	/// <summary>Peak of the act's last completed chart run (0: none or never charted). Written always, read only by
	/// --plug-hit-act-top10 (<see cref="PromotionCapacity.HitAct"/>).</summary>
	public int lastRunPeak;
	public int totalUnitsSold;

	// The act's public career before the simulation started (SimTools/OpeningCareersDesign.md). Display and
	// derivation only: these sides have no demand, stock or chart presence. The counters above were summed
	// from it and the recognition stocks replayed from it, so the file and the numbers tell one story.
	public List<PublicReleaseEntry> publicHistory = new List<PublicReleaseEntry>();
	public OpeningCareerArchetype openingArchetype;
	/// <summary>--major-catalog-veterans-retained: the chart week the opening term ends; 0 when not a retained veteran.</summary>
	public int catalogVeteranTermWeek;

	public int weeksSinceLastRelease = 999;
	public List<string> releaseHistory = new List<string>();
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public Dictionary<string, GatekeeperSellThrough> gatekeeperSales;
	/// <summary>--name-recognition-floor: each region's decaying memory of the act's radio rotation.</summary>
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public Dictionary<string, HeardAirplay> heardAirplay;
	/// <summary>--cell-exposure: share who know the act's name, per region, demographic cell and engagement tier.</summary>
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public Dictionary<string, CellKnows> cellKnows;
	/// <summary>--cell-exposure: the recognition the act carried when exposure first saw it (the opening stock the Knows
	/// rung keeps in place of the retired milestone deposits), and that week.</summary>
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public bool cellOpeningSet;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float cellOpeningRecognition;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public int cellOpeningWeek;
	public List<string> releasedSingleIds = new List<string>();

	public float royaltyRate;
	public float unrecoupedAdvance;
	/// <summary>The label whose account the two fields above are (<see cref="RoyaltyAccounts"/>).</summary>
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public string royaltyAccountLabelId;
	/// <summary>Accounts left open with labels the act used to record for, by label id.</summary>
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public Dictionary<string, FormerRoyaltyAccount> formerRoyaltyAccounts;
	public float totalRoyaltyEarnings;
	/// <summary>Early-game: songwriter money the act's publisher (the player's label) paid it: the writer's half of the 2c
	/// mechanical and of radio performance royalties. Kept apart from <see cref="totalRoyaltyEarnings"/> (the performer's
	/// royalty) because MemberWealthService derives each person's writer income itself. Display only.</summary>
	public float writerRoyaltyEarnings;
	public int contractExpiresYear;
	public int contractLength;
	// Year granularity was tolerable at four-to-seven-year terms and is not at one-to-two:
	// a term signed in November otherwise ran two months. The week is authoritative when
	// it is set; contractExpiresYear survives for display and for legacy paths.
	public int contractExpiresWeek = -1;
	// A 1960s first deal was commonly written in sides, not in years — the Beatles' was
	// six songs across three singles in year one. Whichever obligation matures first ends
	// the term, so a prolific act works its deal out early and a slow one runs the clock.
	public int contractReleases;
	public int contractSinglesObligation;
	/// <summary>The leaving-member clause (band-member simulation §4.7): period contracts commonly gave the label
	/// an option on any member who left. Written at every signing; read only when a member actually leaves.</summary>
	public bool contractLeavingMemberOption;

	// The gatekeeper (Scouting Mechanic Phase 3). Stamped at generation; defaults keep every
	// pre-stamp artist a neutral None with a label-favorable contract, so the scaffolding is inert
	// until the generation-time roll lands.
	public ManagerArchetype manager = ManagerArchetype.None;
	public string managerName;                 // flavor: "managed by Sol Kramer" - null if unmanaged
	public bool labelOwnsPublishing = true;    // the goldmine axis; default label-favorable
	public bool artistCreativeControl;         // the player's studio gate honours it: the act can't be overruled on material
	// How far under its ask the player signed this act (0 = at or above, 1 = nothing). Read at renewal, when
	// the act remembers the lowball and asks for it back. Player signings only; the AI never writes it.
	public float signedUnderAskFraction;

	public List<string> careerEvents = new List<string>();

	// Career-arc state. Null unless artist evolution is observing or enabled, so the
	// default path allocates nothing extra across a 22.5k-artist registry.
	public ArtistEvolutionProfile evolution;

	// ---- Band-member simulation (SimTools/BandMemberSimulationDirective.md) ---------------------------
	// Sparse: every list stays null until something happens to this act, so a quiet band costs nothing.
	/// <summary>Frozen records of past stints. The people themselves moved on (to the pool or another act).</summary>
	public List<AlumniRecord> alumni;
	/// <summary>Edges between members with something going on. Allocated on first strain.</summary>
	public List<MemberRelation> relations;
	/// <summary>Writers who have written together, and whether they have a credit pact.</summary>
	public List<WritingPartnership> writingPartnerships;
	/// <summary>Deviation from resting cohesion, in [-.3, +.2]. Moves on events (directive §4.5).</summary>
	public float morale;
	public int lastMemberChangeYear = -1;
	public int honeymoonUntilYear = -1;
	// --continuous-band-life: week-based honeymoon and cooldown, and the act's cumulative evidence every 4 weeks (trailing-year window).
	public int honeymoonUntilWeek = -1;
	public int lastMemberChangeWeek = -1000;
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public List<BandLifeEvidence> bandLifeEvidence;
	// Year-start snapshots of the lifetime counters, so the annual pass reads THIS year's evidence.
	public int bandLifeYear = -1;
	// --sustained-hit-solvent: prior years with a Top 40 hit, +1 a hit year (cap 3), halved a year without one.
	public float hitTenure;
	public int chartedAtYearStart;
	public int top40AtYearStart;
	public int breakoutsAtYearStart;
	public int releasesAtYearStart;
	public int unitsAtYearStart;
	// Phase 4e: the royalty already split into members' wealth.
	public float royaltyAtYearStart;
	public bool wealthBaselined;
	/// <summary>Observe-only counterfactual: the year this act WOULD have dissolved. 0 = still together.</summary>
	public int observedEndYear;

	/// <summary>--musician-work: time each pair of members has played together (the player's acts).</summary>
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public List<LineUpPair> playedTogether;

	public void RecalculateStats() {
		int memberCount = members.Count;
		if (memberCount == 0) return;
		int activeCount = 0;
		bool hasLead = false;
		float maxLeadVocal = float.NegativeInfinity;
		float maxAnySkill = float.NegativeInfinity;
		double skillSum = 0d;
		int writerCount = 0;
		double writerCreativitySum = 0d;
		float maxCreativity = float.NegativeInfinity;
		double presenceSum = 0d;
		double studioSum = 0d;
		double egoSum = 0d;
		double loyaltySum = 0d;
		double temperamentSum = 0d;
		bool groupWriterRealism = GroupWriterRealism.Enabled;

		for (int i = 0; i < memberCount; i++) {
			Musician m = members[i];
			if (!m.isActive) continue;
			activeCount++;
			float skill = m.technicalSkill;
			if (skill > maxAnySkill) maxAnySkill = skill;
			skillSum += skill;
			if (m.isLeadVocalist) {
				float leadScore = skill * 0.6f + m.stagePresence * 0.4f;
				if (!hasLead || leadScore > maxLeadVocal) { maxLeadVocal = leadScore; hasLead = true; }
			}
			if (!groupWriterRealism) {
				float creat = m.creativity;
				if (creat > maxCreativity) maxCreativity = creat;
				if (m.isPrimaryWriter) { writerCreativitySum += creat; writerCount++; }
			}
			presenceSum += m.stagePresence;
			studioSum += skill * 0.4f + m.studioEfficiency * 0.4f + m.reliability * 0.2f;
			egoSum += m.ego;
			loyaltySum += m.loyalty;
			temperamentSum += m.temperament;
		}
		if (activeCount == 0) { isActive = false; return; }

		vocalPower = hasLead ? maxLeadVocal : maxAnySkill * 0.7f;
		musicianship = (float)(skillSum / activeCount);

		if (groupWriterRealism) {
			// --group-writer-realism: the flagged writers who are here, else the lead singer who is here, at .8.
			var activeMembers = members.Where(m => m.isActive).ToList();
			var present = GroupWriterRealism.WritingMembers(activeMembers);
			var presentWriters = present.Where(m => m.isPrimaryWriter).ToList();
			Musician lead = present.FirstOrDefault(m => m.isLeadVocalist);
			songwritingAbility = presentWriters.Count > 0 ? presentWriters.Average(m => m.creativity)
				: lead != null ? lead.creativity * 0.8f : present.Max(m => m.creativity) * 0.8f;
		} else {
			songwritingAbility = writerCount > 0 ? (float)(writerCreativitySum / writerCount) : maxCreativity * 0.8f;
		}

		float avgPresence = (float)(presenceSum / activeCount);
		float bandTightness;
		// LiveTouringDirective §3.4: tightness is this line-up's time together, not how alike its skills are.
		if (BandLife.MusicianWork && isPlayerOwned && playedTogether != null)
			bandTightness = MusicianWorkService.Term(MusicianWorkService.Tightness(this));
		else if (BandLife.AiLineUpTightness && !isPlayerOwned)
			bandTightness = MusicianWorkService.Term(MusicianWorkService.EstimatedTightness(this, TimeManager.Instance?.CurrentDate.year ?? 1960));
		else {
			double skillDiffSum = 0d;
			for (int i = 0; i < memberCount; i++) {
				Musician m = members[i];
				if (!m.isActive) continue;
				skillDiffSum += Mathf.Abs(m.technicalSkill - musicianship);
			}
			bandTightness = 1f - (float)(skillDiffSum / activeCount);
		}
		livePerformance = avgPresence * 0.6f + bandTightness * 0.4f;

		studioPerformance = (float)(studioSum / activeCount);

		float avgEgo = (float)(egoSum / activeCount);
		float avgLoyalty = (float)(loyaltySum / activeCount);
		float avgTemperament = (float)(temperamentSum / activeCount);
		groupCohesion = (1f - avgEgo) * 0.35f + avgLoyalty * 0.35f + avgTemperament * 0.3f;
	}

	public float CalculateBaseQuality() {
		float talent = (vocalPower * 0.3f) + (musicianship * 0.25f) + (songwritingAbility * 0.35f) + (studioPerformance * 0.1f);
		float cohesionBonus = groupCohesion * 0.15f;
		return Mathf.Clamp(talent + cohesionBonus, 0f, 1f);
	}

	public float CalculateRecordQuality() {
		float baseQuality = CalculateBaseQuality();
		float varianceRange = (1f - groupCohesion) * 0.2f;
		// Band-member simulation §2.9 (world scope only): a room that can't stand each other is erratic in the
		// studio -- mostly worse, occasionally better. The SAME two draws are taken (the stream stays aligned);
		// only the symmetric range widens, so the mean record is unchanged by construction.
		if (BandLife.WorldChurn) varianceRange *= 1f + RoomTension();
		float variance = (float)GameRandom.RandRange(-varianceRange, varianceRange);
		float luck = (float)GameRandom.RandRange(-0.08f, 0.08f);
		return Mathf.Clamp(baseQuality + variance + luck, 0f, 1f);
	}

	/// <summary>How badly the room is getting on, 0..1: low morale and the worst live grudge between members.</summary>
	public float RoomTension() {
		float worst = 0f;
		if (relations != null)
			foreach (MemberRelation e in relations) if (!e.secret && e.strain > worst) worst = e.strain;
		return Mathf.Clamp(Mathf.Max(0f, -morale) * 1.5f + worst * 0.6f, 0f, 1f);
	}

	public void UpdateAfterChartRun(int peakPosition, int weeksOnChart, int unitsSold, bool creditCurrentContract = true,
		int regionalBreakoutMarkets = 0, bool penalizeNeverCharted = false, string completingRecordId = null) {
		if (peakPosition > 0 && peakPosition <= 100) RegisterChartEntry();
		if (peakPosition > 0 && peakPosition <= 40) RegisterTop40Hit(creditCurrentContract);
		if (peakPosition > 0 && peakPosition <= 10) RegisterTop10Hit();
		if (peakPosition == 1) RegisterNumberOne();
		CompleteChartRun(peakPosition, weeksOnChart, unitsSold, creditCurrentContract, regionalBreakoutMarkets,
			penalizeNeverCharted, completingRecordId);
	}

	public void RegisterChartEntry() {
		charted++;
		UpdateCareerState();
	}

	public void RegisterTop40Hit(bool creditCurrentContract = true) {
		top40Hits++;
		consecutiveHits++;
		consecutiveFlops = 0;
		momentum = Mathf.Clamp(momentum + 0.02f, 0f, 1f);
		reputation = Mathf.Clamp(reputation + 0.01f, 0f, 1f);
		SeniorCooling.OnTop40(this);
		HitActCadence.OnTop40(this);
		HitActHype.OnTop40(this);
		if (ArtistPopulationLifecycle.Enabled && IsContractEvaluationPending() && creditCurrentContract) {
			contractTop40Hits++;
			contractConsecutiveFlops = 0;
		}
		UpdateCareerState();
	}

	public void RegisterTop10Hit() {
		top10Hits++;
		momentum = Mathf.Clamp(momentum + 0.10f, 0f, 1f);
		reputation = Mathf.Clamp(reputation + 0.02f, 0f, 1f);
		HitActHype.OnTop10(this);
		UpdateCareerState();
	}

	public void RegisterNumberOne() {
		numberOnes++;
		momentum = Mathf.Clamp(momentum + 0.18f, 0f, 1f);
		UpdateCareerState();
	}

	/// <param name="penalizeNeverCharted">--album-scale-career-milestones (audit B2): a never-charted single takes the
	/// schedule's worst bucket. False when off, so peak 0 costs nothing as before.</param>
	public void CompleteChartRun(int peakPosition, int weeksOnChart, int unitsSold, bool creditCurrentContract = true,
		int regionalBreakoutMarkets = 0, bool penalizeNeverCharted = false, string completingRecordId = null) {
		totalUnitsSold += unitsSold;
		bool charted = peakPosition > 0 && peakPosition <= 100;
		lastRunPeak = charted ? peakPosition : 0;
		bool brokeOutRegionally = regionalBreakoutMarkets > 0;
		if (brokeOutRegionally) regionalBreakouts++;
		// The lifetime streak keeps its authored peak-60 definition because the normal
		// career path in AILabel.ShouldDropArtist is calibrated against it. The contract
		// streak asks the narrower question probation actually turns on: did this record
		// show the label anything at all?
		if (peakPosition == 0 || peakPosition > 60) {
			consecutiveFlops++;
			consecutiveHits = 0;
		}
		if (ArtistPopulationLifecycle.Enabled && IsContractEvaluationPending() && creditCurrentContract) {
			if (charted) contractChartedRecords++;
			if (brokeOutRegionally) contractRegionalBreakouts++;
			if (charted || brokeOutRegionally) contractConsecutiveFlops = 0;
			else contractConsecutiveFlops++;
			contractCompletedChartRuns++;
		}
		if (peakPosition > 40) {
			float penalty = peakPosition <= 60 ? -0.05f : peakPosition <= 100 ? -0.10f : -0.15f;
			momentum = Mathf.Clamp(momentum + penalty, 0f, 1f);
		} else if (peakPosition == 0 && penalizeNeverCharted) {
			momentum = Mathf.Clamp(momentum + AlbumScaleCareerMilestones.NeverChartedPenaltySize, 0f, 1f);
		}
		reputation = Mathf.Clamp(reputation - 0.005f, 0f, 1f);
		UpdateCareerState(completingRecordId);
	}

	private void UpdateCareerState(string completingRecordId = null) {
		CareerState priorState = careerState;
		CareerState nextState;
		if (ArtistPopulationLifecycle.Enabled && ShouldDepartForCurrentContractPerformance()) {
			nextState = CareerState.Dropped;
		} else nextState = careerState switch {
			CareerState.Unsigned => careerState,
			CareerState.NewSigning when HasBreakthroughEvidence() => CareerState.Rising,
			CareerState.NewSigning when !ArtistPopulationLifecycle.Enabled && consecutiveFlops >= 2 => CareerState.Dropped,
			CareerState.Rising when top10Hits >= 2 || top40Hits >= 3 => CareerState.Established,
			CareerState.Rising when consecutiveFlops >= 2 => CareerState.Declining,
			CareerState.Established when consecutiveHits >= 3 && numberOnes >= 1 => CareerState.Star,
			CareerState.Established when consecutiveFlops >= 3 => CareerState.Declining,
			CareerState.Star when numberOnes >= 4 && consecutiveHits >= 4 => CareerState.Superstar,
			CareerState.Star when consecutiveFlops >= 2 => CareerState.Established,
			CareerState.Superstar when consecutiveFlops >= 3 => CareerState.Star,
			CareerState.Declining when top40Hits > 0 && consecutiveHits >= 1 => CareerState.Established,
			CareerState.Declining when consecutiveFlops >= 3 => CareerState.Dropped,
			_ => careerState
		};
		// Pending contracts may leave only through their own current-contract
		// evidence. Normal careers retain the established state-transition rules.
		if (ArtistPopulationLifecycle.Enabled && IsContractPerformanceProbationPending() &&
			nextState == CareerState.Dropped && !ShouldDepartForCurrentContractPerformance()) nextState = priorState;
		// --hit-act-retention (§17y): the ladder does not drop an act within a year of its last Top 40. Off: never read.
		if (HitActCadence.RetentionEnabled && nextState == CareerState.Dropped && priorState != CareerState.Dropped &&
			HitActCadence.ProtectsFromDrop(this)) nextState = priorState;
		// --major-catalog-veterans-retained: not dropped inside the opening term. Off: false.
		if (nextState == CareerState.Dropped && priorState != CareerState.Dropped && MajorVolumeSwitches.RetainsVeteran(this)) nextState = priorState;
		// --drop-guard-inflight: do not drop while another single by the same act is unresolved. Off: false.
		if (InFlightDropGuard.Enabled && nextState == CareerState.Dropped && priorState != CareerState.Dropped &&
			InFlightDropGuard.HasUnresolvedSingle(this, completingRecordId)) nextState = priorState;
		if (nextState == CareerState.Dropped && priorState != CareerState.Dropped) {
			if (ArtistPopulationLifecycle.Enabled) {
				lastPerformanceEvaluationMode = GetPerformanceEvaluationMode();
				lastRequiredPerformanceCompletedRuns = RequiredPerformanceCompletedRuns;
				lastRequiredPerformanceConsecutiveFlops = RequiredPerformanceConsecutiveFlops;
				lastContractProbationPending = IsContractPerformanceProbationPending();
			}
			careerStateBeforeDrop = priorState;
		}
		careerState = nextState;
	}

	/// <summary>
	/// The first rung of the ladder. Every rung above it is a national chart outcome,
	/// and the chart applies absolute unit bars to a distribution whose level is
	/// genre-scaled, so a rung keyed only on Top 40 is unreachable for any genre whose
	/// records launch small — an emergent genre signs nothing but new acts and can
	/// therefore never grow one. A regional breakout is ordered the same way across
	/// genres (r = 0.70 against Top 40 rate) without being an absolute national bar:
	/// it separates Soul from Sunshine Pop by 2.4x where Top 40 separates them by 12.6x.
	/// </summary>
	public bool HasBreakthroughEvidence() => ArtistPopulationLifecycle.Enabled
		? contractTop40Hits >= 1 || contractRegionalBreakouts >= RegionalBreakoutPromotionThreshold
		: top40Hits >= 1;

	public bool IsExperiencedComebackContract() => contractUsesExperiencedComebackPolicy;
	public bool IsExperiencedComebackEvaluationPending() => IsExperiencedComebackContract() &&
		contractTop40Hits == 0 && careerState != CareerState.Dropped;
	public ArtistPerformanceEvaluationMode GetPerformanceEvaluationMode() {
		if (IsExperiencedComebackEvaluationPending()) return ArtistPerformanceEvaluationMode.ExperiencedComebackProbation;
		if (careerState == CareerState.NewSigning && !IsExperiencedComebackContract()) return ArtistPerformanceEvaluationMode.FirstContractProbation;
		return ArtistPerformanceEvaluationMode.NormalCareer;
	}
	public bool IsContractPerformanceProbationPending() =>
		GetPerformanceEvaluationMode() != ArtistPerformanceEvaluationMode.NormalCareer;
	private bool IsContractEvaluationPending() => IsContractPerformanceProbationPending();
	public int RequiredPerformanceCompletedRuns => GetPerformanceEvaluationMode() switch {
		ArtistPerformanceEvaluationMode.FirstContractProbation => FirstContractFlopThreshold,
		ArtistPerformanceEvaluationMode.ExperiencedComebackProbation => ExperiencedComebackFlopThreshold,
		_ => 0
	};
	public int RequiredPerformanceConsecutiveFlops => RequiredPerformanceCompletedRuns;
	/// <summary>
	/// An act that has paid its advance and production costs back is earning for the
	/// label, and a label does not drop a paying act for chart position. This is a
	/// standing exemption rather than window evidence because recoupment is a balance,
	/// not an event.
	/// <para>
	/// Both clauses are load-bearing. unrecoupedAdvance is reset to the new advance at
	/// every signing and charged again for each production, so it is a per-contract
	/// balance; totalRoyaltyEarnings only moves once that balance is clear, so requiring
	/// it prevents an unset or not-yet-charged balance from reading as profitability.
	/// </para>
	/// </summary>
	public bool HasRecoupedCurrentContract() => unrecoupedAdvance <= 0f && totalRoyaltyEarnings > 0f;
	public bool ShouldDepartForCurrentContractPerformance() => ArtistPopulationLifecycle.Enabled &&
		IsContractPerformanceProbationPending() && contractTop40Hits == 0 &&
		!HasRecoupedCurrentContract() &&
		contractCompletedChartRuns >= RequiredPerformanceCompletedRuns &&
		contractConsecutiveFlops >= RequiredPerformanceConsecutiveFlops;

	public float GetNewReleaseAwarenessBonus(bool includeFamiliarity = true, bool includeCooling = true) {
		// momentum ("hot now") and reputation ("quality track record") are orthogonal to durable
		// recognition and stay in both regimes. Phase B swaps the discrete careerState awareness
		// arm for the continuous recognition stock -- a REPLACEMENT, not a stack (directive §0/§3).
		// --senior-cooling (§17u) cools the durable fame reads, reputation and recognition, once the act has gone a
		// year without a Top 40. The identity when off.
		float cool = includeCooling ? SeniorCooling.LaunchFactor(this) : 1f;
		float baseTerm = (momentum * 0.5f) + (includeCooling && SeniorCooling.Enabled ? reputation * cool : reputation) * 0.3f;
		if (!includeFamiliarity) return baseTerm;
		if (ArtistRecognition.Enabled)
			return baseTerm + ArtistRecognitionService.LaunchRecognition(this) * ArtistRecognitionService.MaxAwarenessLift;
		return baseTerm + (careerState switch {
			CareerState.Superstar => 0.25f, CareerState.Star => 0.15f, CareerState.Established => 0.08f,
			CareerState.Rising => 0.04f, _ => 0f
		});
	}

	public float GetCareerPriority() {
		return careerState switch {
			CareerState.Superstar => 1.0f, CareerState.Star => 0.85f, CareerState.Established => 0.7f,
			CareerState.Rising => 0.6f, CareerState.NewSigning => 0.4f, CareerState.Declining => 0.25f, _ => 0.1f
		};
	}

	public void AddMember(Musician musician, int year, bool isFounder = false) {
		musician.isFoundingMember = isFounder;
		musician.joinedYear = year;
		musician.isActive = true;
		members.Add(musician);
		RecalculateStats();
	}

	public void RemoveMember(Musician musician, string reason, int year) {
		musician.isActive = false;
		musician.reasonLeft = reason;
		careerEvents.Add($"{year}: {musician.FullName} left ({reason})");
		RecalculateStats();
	}

	public List<Musician> GetActiveMembers() => members.Where(m => m.isActive).ToList();
	public Musician GetLeadSinger() => members.FirstOrDefault(m => m.isActive && m.isLeadVocalist);
	/// <summary>Legacy single-writer read: the first active writer in LIST ORDER. Kept as the cowriting-off
	/// credit path; anything that asks "who writes in this act" should use <see cref="GetWriters"/>.</summary>
	public Musician GetMainWriter() => members.FirstOrDefault(m => m.isActive && m.isPrimaryWriter);

	/// <summary>Minor writers -- members not flagged as writers -- still bring the odd song (the Harrison
	/// quota). Their weight is this fraction of what the same creativity and ambition earn a writer.</summary>
	public const float MinorWriterWeightScale = 0.15f;
	/// <summary>Below this creativity a non-writer contributes nothing at all.</summary>
	public const float MinorWriterCreativityFloor = 0.55f;

	/// <summary>
	/// Everyone in the active lineup who writes, with how much of the act's writing they'd pull toward
	/// themselves: creativity x ambition, floored so a credited writer is never weightless. Flagged writers
	/// are primary; a creative non-writer is a minor writer at <see cref="MinorWriterWeightScale"/>.
	/// Ordered by personId so a weighted keyed draw over this list never depends on lineup list order.
	/// </summary>
	public List<(Musician Member, float Weight, bool Primary)> GetWriters() {
		var writers = new List<(Musician, float, bool)>();
		foreach (Musician m in members) {
			if (m == null || !m.isActive) continue;
			float drive = Mathf.Max(0.05f, m.creativity * m.ambition);
			if (m.isPrimaryWriter) writers.Add((m, drive, true));
			else if (m.creativity >= MinorWriterCreativityFloor) writers.Add((m, drive * MinorWriterWeightScale, false));
		}
		writers.Sort((a, b) => string.CompareOrdinal(a.Item1.personId, b.Item1.personId));
		return writers;
	}
}

public enum CareerState {
	Unsigned, NewSigning, Rising, Established, Star, Superstar, Declining, Dropped, Disbanded, Retired
}

public enum ArtistLifecycleStatus { Active, Inactive, Retired, Disbanded }
public enum ArtistPerformanceEvaluationMode { FirstContractProbation, ExperiencedComebackProbation, NormalCareer }
public enum ArtistDropReason { Performance, PerformanceExhaustion, ContractExpired, LabelClosure, Financial, Voluntary, LifecycleReconciliation }
public enum ArtistCohort { InitialLegacy, EnabledInitialReserve, RuntimeFormation }
public enum ProspectMarketStatus { NotProspect, Latent, Seeking }
