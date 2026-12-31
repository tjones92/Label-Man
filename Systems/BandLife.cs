using System;
using System.Collections.Generic;
using System.Globalization;

/// <summary>Who the lineup-churn implementation is allowed to act on. There is ONE implementation; this
/// is its scope switch (SimTools/BandMemberSimulationDirective.md §6).</summary>
public enum LineupChurnScope {
	/// <summary>No lineup ever changes. Observation (if on) still measures what would have happened.</summary>
	Off,
	/// <summary>Phase 3 development checkpoint: only the player's own acts lose and gain members.</summary>
	Roster,
	/// <summary>Phase 4: every act in the world. Changes AI outcomes; ships only behind a two-seed decade A/B.</summary>
	World,
}

/// <summary>
/// Feature boundary for the band-member simulation (SimTools/BandMemberSimulationDirective.md). Copies the
/// <see cref="ArtistEvolution"/> / <see cref="ArtistRecognition"/> pattern: every phase has its own switch,
/// observation is separable from writing, and a run with everything off does no new work and draws nothing.
/// <para>
/// Phases and their switches:
/// <list type="bullet">
/// <item>Phase 1 <c>--enable-cowriting</c>: writing teams on artist originals. Credits only -- song traits
/// are untouched, so the economy is byte-identical.</item>
/// <item>Phase 1b <c>--enable-member-axes</c>: split skill axes, ceilings, sight-reading. Keyed and anchored
/// on the stored technicalSkill; nothing existing reads them.</item>
/// <item>Phase 2 <c>--observe-band-life</c>: strain, morale, life events and would-be departures across the
/// world, written only to new state and to SimLogs.</item>
/// <item>Phase 3/4 <c>--enable-lineup-churn=roster|world</c>: the one churn implementation and its scope.</item>
/// <item>Phase 4c <c>--enable-team-writing</c>, Phase 5 <c>--enable-musician-growth</c>, Phase 5b
/// <c>--polar-member-axes</c>, Phase 7 <c>--enable-member-identity</c>, §16 <c>--enable-life-exits</c>: world
/// changes, each behind its own decade A/B.</item>
/// </list>
/// </para>
/// </summary>
public static class BandLife {
	private static bool configured;
	private static bool cowriting;
	private static bool memberAxes;
	private static bool observe;
	private static LineupChurnScope churnScope = LineupChurnScope.Off;
	private static bool teamWriting;
	private static bool musicianGrowth;
	private static bool musicianWork;
	private static bool aiLiveGrowth;
	private static bool rehearsalRoom;
	private static bool writerGrowth;
	private static bool realTours;
	private static bool liveFans;
	private static bool supportSlots;
	private static bool workTheTour;
	private static bool hardRoad;
	private static bool showsInTown;
	private static bool lateSixties;
	private static bool aiTouring;
	private static bool aiLineUpTightness;
	private static bool growthShadow;
	private static bool polarMemberAxes;
	private static bool memberIdentity;
	private static bool wealthObserve;
	private static bool wealthReaders;
	private static bool roadFatigue;
	private static bool lifeExits;
	private static bool serviceDeaths;
	private static bool continuousStrain;
	private static bool weeklyLifeExits;
	private static bool serviceDeaths;
	private static bool actDecides;
	private static bool spotlightTenureExempt;
	private static float soloGateHeadliner;
	private static bool openingLeavingClause;
	private static int forceSoloWeek = -1;
	private static float soloGateShare = DefaultSoloGateShare;
	private static float sustainedHitSolvent;
	private static int royaltyLagWeeks;
	private static ulong? interactiveSeed;

	/// <summary>Phase 1: artist originals are credited to writing teams rather than to the first writer in list order.</summary>
	public static bool CowritingEnabled => cowriting;
	/// <summary>Phase 1b: every member carries split skill axes, ceilings and a sight-reading score.</summary>
	public static bool MemberAxesEnabled => memberAxes;
	/// <summary>The annual band-life pass runs over the whole world, writing only new state and telemetry.</summary>
	public static bool ObservingWorld => observe || churnScope == LineupChurnScope.World;
	/// <summary>The annual pass runs at all (for the world, or at least for the player's roster).</summary>
	public static bool AnnualPassActive => ObservingWorld || churnScope != LineupChurnScope.Off;
	public static LineupChurnScope ChurnScope => churnScope;
	/// <summary>Lineups on the player's roster actually change.</summary>
	public static bool RosterChurn => churnScope != LineupChurnScope.Off;
	/// <summary>Lineups everywhere actually change (Phase 4).</summary>
	public static bool WorldChurn => churnScope == LineupChurnScope.World;
	/// <summary>Phase 4c: team craft, professional writing teams and AI cut-ins move song traits.</summary>
	public static bool TeamWritingEnabled => teamWriting;
	/// <summary>Phase 5: grown skill writes the live fields. Implies the shadow computation.</summary>
	public static bool GrowthEnabled => musicianGrowth;
	/// <summary>--musician-work (LiveTouringDirective.md Phase 1; needs growth): the player's acts learn from their work on
	/// the day they do it, rust when they stop, and grow tight by playing together.</summary>
	public static bool MusicianWork => musicianWork && musicianGrowth;
	/// <summary>--ai-live-growth (needs growth and --continuous-band-life): AI acts gain a week's share of their year each
	/// week instead of all of it in January, and grow stagecraft and studio craft. Changes AI outcomes.</summary>
	public static bool AiLiveGrowth => aiLiveGrowth && musicianGrowth && ContinuousStrain;
	/// <summary>--ai-line-up-tightness: AI acts' live performance reads tenure together instead of skill similarity.</summary>
	public static bool AiLineUpTightness => aiLineUpTightness;
	/// <summary>--rehearsal-room (Phase 2; needs musician work): daily tiredness, voice wear, rehearsal weeks, teachers,
	/// session work and time off for the player's acts.</summary>
	public static bool RehearsalRoom => rehearsalRoom && MusicianWork;
	/// <summary>--writer-growth (Phase 2; needs growth): writers improve by writing. Changes every act with a writer.</summary>
	public static bool WriterGrowth => writerGrowth && musicianGrowth;
	/// <summary>--real-tours (Phase 3; needs musician work): road offers, dated tours, settlement and letters for the player's
	/// acts, in place of the four-week road button.</summary>
	public static bool RealTours => realTours && MusicianWork;
	/// <summary>--live-fans (needs real tours): the player's acts win followers from who is in the room, followers turn out
	/// with friends, and steady work softens the cost of having no record out.</summary>
	public static bool LiveFans => liveFans && RealTours && MediaFollowing.Active;
	/// <summary>--support-slots (needs real tours): offers to open for a headliner and play to their crowd.</summary>
	public static bool SupportSlots => supportSlots && RealTours;
	/// <summary>--work-the-tour (Phase 4; needs real tours): what the label can do about a date, what each town did, a
	/// booked studio date against a tour, and recording on the road.</summary>
	public static bool WorkTheTour => workTheTour && RealTours;
	/// <summary>--hard-road (Phase 5; needs real tours): circuits, segregation, bad promoters, safety and refusal for the
	/// player's acts.</summary>
	public static bool HardRoad => hardRoad && RealTours;
	/// <summary>--shows-in-town (Phase 6; needs real tours): AI touring acts pass through the player's town as
	/// TouringGuest, with local opening slots, competition/afterglow, backstage talk, tampering, sit-ins and road contacts.</summary>
	public static bool ShowsInTown => showsInTown && RealTours;
	/// <summary>--late-sixties (Phase 7; needs real tours): era change (packages thinning, regional promoters, ballrooms,
	/// larger crews, album touring), town strongholds, and the label's own machine (management, booking, prep, revue).</summary>
	public static bool LateSixties => lateSixties && RealTours;
	/// <summary>--ai-touring (Phase 8; needs --continuous-band-life): cheap weekly touring outcome estimate for AI acts
	/// (net road income, bounded record awareness lift, gentle rust when idle, late-sixties crew costs). Ships off until
	/// a paired decade test passes.</summary>
	public static bool AiTouring => aiTouring && ContinuousStrain;
	/// <summary>Phase 5 shadow pass: grown skill is computed beside the live fields and reported, never written.</summary>
	public static bool GrowthShadow => growthShadow || musicianGrowth;
	/// <summary>Phase 5b: PolarActProfileDeriver reads the split member axes.</summary>
	public static bool PolarMemberAxes => polarMemberAxes && memberAxes;
	/// <summary>Phase 7: identity lives on people.</summary>
	public static bool MemberIdentityEnabled => memberIdentity;
	/// <summary>Phase 4e: the wealth stock is kept (observe, or with its readers).</summary>
	public static bool MemberWealthActive => (wealthObserve || wealthReaders) && AnnualPassActive;
	/// <summary>Phase 4e: the wealth readers (independence, money grievance, lasting fame, substance exposure) are live.</summary>
	public static bool MemberWealthReaders => wealthReaders && AnnualPassActive;
	/// <summary>Phase 4f: the exhaustion hazard reads the recovering fatigue level instead of lifetime road years.</summary>
	public static bool RoadFatigue => roadFatigue;
	/// <summary>§16: busts, walkouts, breakdowns, injuries, day jobs, family, school, church and session work are exits;
	/// Jazz's substance era is flat across the decade.</summary>
	public static bool LifeExits => lifeExits;
	/// <summary>--enable-service-deaths (WorldEventsDirective §4): drafted men face historical service-death hazards across
	/// their two-year term (DeathChannel.Service), checked before ReturnAway in both annual and weekly modes.</summary>
	public static bool ServiceDeaths => serviceDeaths;
	/// <summary>--continuous-band-life: strain accrues and departure stages resolve every week, so a member leaves the week their
	/// strain crosses the threshold rather than at the year-end pass. Romance and rivalry stay annual; life exits do too
	/// unless --weekly-life-exits. With the player's desk running, the player's own acts take this pass daily instead.</summary>
	public static bool ContinuousStrain => continuousStrain && AnnualPassActive;
	/// <summary>--band-life-royalty-lag[=W] (needs --continuous-band-life): the credit-and-money grievance reads the units the
	/// members have been accounted for -- the trailing year ending W weeks ago (default 26, a semiannual statement paid late) --
	/// not this week's sales. 0 when off.</summary>
	public static int RoyaltyLagWeeks => ContinuousStrain ? royaltyLagWeeks : 0;
	/// <summary>--weekly-life-exits (needs --continuous-band-life): deaths, the draft, busts, exhaustion and the §16 life exits
	/// roll every week at the weekly equivalent of their annual hazard, and the jailed, injured and drafted come home the week
	/// their term is up. Substance, marriage, children, romance, rivalry and morale stay annual.</summary>
	public static bool WeeklyLifeExits => weeklyLifeExits && ContinuousStrain;
	/// <summary>--enable-service-deaths: drafted members face historical per-term Vietnam service mortality rates
	/// before returning from service (both annual and weekly return modes). Default off so AI runs stay byte-identical.</summary>
	public static bool ServiceDeaths => serviceDeaths;
	/// <summary>--act-decides (needs --continuous-band-life): the act itself can decide to split or call it a day (Band Breakup
	/// Expansion §1.2), weekly, from morale, how many members are unhappy, flops and being unsigned.</summary>
	public static bool ActDecides => actDecides && ContinuousStrain;
	/// <summary>--sustained-hit-solvent[=X] (default .25): each prior year with a Top 40 hit adds X to the success that absorbs
	/// a group's strain (the act's hitTenure, capped at 3 and halved by a year without a hit). The hit year itself is
	/// untouched; leaving a group that keeps hitting costs more each year. 0 when off.</summary>
	public static float SustainedHitSolvent => AnnualPassActive ? sustainedHitSolvent : 0f;
	/// <summary>--spotlight-tenure-exempt (needs --sustained-hit-solvent; Band Breakup Expansion §1.1): a Spotlight edge with a
	/// solo-viable lead singer keeps only the year's success, not the hit-tenure solvent, so famous leads still leave to go solo.</summary>
	public static bool SpotlightTenureExempt => spotlightTenureExempt && SustainedHitSolvent > 0f;
	/// <summary>The solo gate's spotlight share as shipped: the member holds half the act's member recognition.</summary>
	public const float DefaultSoloGateShare = 0.50f;
	/// <summary>--solo-gate-headliner[=X] (default .10; Band Breakup Expansion §1.1): a member whose own recognition reaches X
	/// passes the solo gate's fame test without the spotlight share -- they could headline whoever else in the band is known
	/// (Lennon, McCartney, Jagger). .10 is the median end-of-run recognition of a solo act with a Top 40 hit (bbx156-ctl-1001,
	/// 0.107); 14 of 89 hit-group leads and 1 of 287 other hit-group members reach it. Willingness still decides. 0 when off.</summary>
	public static float SoloGateHeadliner => soloGateHeadliner;
	/// <summary>--opening-leaving-clause (Band Breakup Expansion §1.1): the 1960 opening roster carries the period's standard
	/// leaving-member clause like every later AI contract. RosterManager.InitialSignArtist never set it, so a hit group signed
	/// before launch could not keep a lead who went solo (Dion stayed on Laurie, Ben E. King on Atco).</summary>
	public static bool OpeningLeavingClause => openingLeavingClause;
	/// <summary>--force-solo-week=N (probe): at chart week N the best-known member of any AI group goes solo. -1 off.</summary>
	public static int ForceSoloWeek => forceSoloWeek;
	/// <summary>--solo-gate-share=X (default .50): the spotlight share the solo gate asks of a member below the headliner bar.</summary>
	public static float SoloGateShare => soloGateShare;

	/// <summary>
	/// The world seed every keyed band-life draw includes (directive §2.18). Ids come from counters, so a
	/// seedless key would give person <c>mus_000123</c> the same draw in every world and correlate the two
	/// A/B seeds on exactly these mechanics. Audit runs pass <c>--seed</c>; an interactive game has no
	/// requested seed, so it gets one of its own -- taken from the wall clock, never from the global
	/// <c>GD</c> stream -- and carries it in the save so a reload continues the same lives.
	/// </summary>
	public static ulong WorldSeed => SimulationSeedBootstrap.RequestedSeed ?? (interactiveSeed ??= DeriveInteractiveSeed());

	private static ulong DeriveInteractiveSeed() {
		unchecked {
			ulong h = (ulong)DateTime.UtcNow.Ticks ^ 0x62616e646c696665UL; // "bandlife"
			h ^= h >> 31; h *= 0xBF58476D1CE4E5B9UL; h ^= h >> 29;
			return h;
		}
	}

	/// <summary>Save/load: a restored world keeps the seed its people were drawn under.</summary>
	public static void RestoreWorldSeed(ulong? seed) {
		if (SimulationSeedBootstrap.RequestedSeed.HasValue) return;
		if (seed.HasValue) interactiveSeed = seed.Value;
	}

	private static bool seedPrefixCached;
	private static ulong cachedSeed;
	private static ulong cachedSeedPrefix;

	private static ulong SeedPrefixHash() {
		ulong seed = WorldSeed;
		if (seedPrefixCached && cachedSeed == seed) return cachedSeedPrefix;
		cachedSeed = seed;
		cachedSeedPrefix = RepertoireTaxonomy.AppendHash(RepertoireTaxonomy.BeginHash(), seed.ToString(CultureInfo.InvariantCulture) + "|band-life|");
		seedPrefixCached = true;
		return cachedSeedPrefix;
	}

	/// <summary>A uniform [0,1) draw keyed on the world seed and a caller key. Touches no RNG stream.</summary>
	public static float Unit(string key) =>
		RepertoireTaxonomy.FinishUnit(RepertoireTaxonomy.AppendHash(SeedPrefixHash(), key));
	/// <summary>The hash state of a <see cref="Unit"/> key prefix: <c>UnitAfter(UnitPrefix(a), b) == Unit(a + b)</c>.</summary>
	public static ulong UnitPrefix(string keyPrefix) => RepertoireTaxonomy.AppendHash(SeedPrefixHash(), keyPrefix);
	public static float UnitAfter(ulong prefix, string keySuffix) => RepertoireTaxonomy.FinishUnit(RepertoireTaxonomy.AppendHash(prefix, keySuffix));
	public static bool ChanceAfter(ulong prefix, string keySuffix, float probability) => probability > 0f && UnitAfter(prefix, keySuffix) < probability;
	public static bool ChanceFineAfter(ulong prefix, string keySuffix, double probability) {
		const double Split = 1.0 / 4096;
		if (probability <= 0) return false;
		if (probability >= Split) return UnitAfter(prefix, keySuffix) < probability;
		return UnitAfter(prefix, keySuffix) < Split && UnitAfter(RepertoireTaxonomy.AppendHash(prefix, keySuffix), "#fine") < probability / Split;
	}

	/// <summary>An approximately standard-normal keyed draw (Irwin-Hall over four keyed uniforms).</summary>
	public static float Normal(string key) {
		float sum = Unit(key + "#0") + Unit(key + "#1") + Unit(key + "#2") + Unit(key + "#3");
		return (sum - 2f) * 1.7320508f; // var of 4 U(0,1) = 1/3 -> sd = 0.577; scale to unit sd
	}

	/// <summary>Keyed Bernoulli trial.</summary>
	public static bool Chance(string key, float probability) => probability > 0f && Unit(key) < probability;

	/// <summary>Keyed Bernoulli trial for very small probabilities. <see cref="Unit"/> moves in steps of 2^-24, so below
	/// 2^-12 the trial takes two draws: the first lands in the bottom 2^-12, the second decides within it.</summary>
	public static bool ChanceFine(string key, double probability) {
		const double Split = 1.0 / 4096;
		if (probability <= 0) return false;
		if (probability >= Split) return Unit(key) < probability;
		return Unit(key) < Split && Unit(key + "#fine") < probability / Split;
	}

	/// <summary>The world phases' shipped defaults (scene exports). Each has an --enable-X and a --disable-X flag.</summary>
	public struct WorldPhaseDefaults {
		public bool Wealth, RoadFatigue, TeamWriting, Growth, PolarMemberAxes, Identity, LifeExits;
	}

	public static void Configure(bool cowritingDefault, bool memberAxesDefault, LineupChurnScope churnDefault,
		IEnumerable<string> arguments, WorldPhaseDefaults phases = default) {
		if (configured) return;
		bool enableCowriting = false, disableCowriting = false, enableAxes = false, disableAxes = false;
		bool disableChurn = false, disableWealth = false, disableFatigue = false, disableLifeExits = false, disableServiceDeaths = false;
		bool disableTeam = false, disableGrowth = false, disablePolarAxes = false, disableIdentity = false;
		bool explicitAxesReader = false, explicitTeam = false;
		LineupChurnScope? requestedScope = null;
		foreach (string argument in arguments ?? Array.Empty<string>()) {
			if (argument.StartsWith("--band-life-royalty-lag=", StringComparison.Ordinal)) {
				if (!int.TryParse(argument.Substring("--band-life-royalty-lag=".Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out royaltyLagWeeks) ||
					royaltyLagWeeks < 0 || royaltyLagWeeks > 104)
					throw new ArgumentException("--band-life-royalty-lag= takes whole weeks, 0-104.");
				continue;
			}
			if (argument.StartsWith("--solo-gate-headliner=", StringComparison.Ordinal)) {
				if (!float.TryParse(argument.Substring("--solo-gate-headliner=".Length), NumberStyles.Float, CultureInfo.InvariantCulture, out soloGateHeadliner) ||
					soloGateHeadliner < 0f || soloGateHeadliner > 1f)
					throw new ArgumentException("--solo-gate-headliner= takes a recognition, 0-1.");
				continue;
			}
			if (argument.StartsWith("--solo-gate-share=", StringComparison.Ordinal)) {
				if (!float.TryParse(argument.Substring("--solo-gate-share=".Length), NumberStyles.Float, CultureInfo.InvariantCulture, out soloGateShare) ||
					soloGateShare <= 0f || soloGateShare > 1f)
					throw new ArgumentException("--solo-gate-share= takes a share, above 0 and at most 1.");
				continue;
			}
			if (argument.StartsWith("--force-solo-week=", StringComparison.Ordinal)) {
				if (!int.TryParse(argument.Substring("--force-solo-week=".Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out forceSoloWeek) ||
					forceSoloWeek < 1)
					throw new ArgumentException("--force-solo-week= takes a chart week, 1 or more.");
				continue;
			}
			if (argument.StartsWith("--sustained-hit-solvent=", StringComparison.Ordinal)) {
				if (!float.TryParse(argument.Substring("--sustained-hit-solvent=".Length), NumberStyles.Float, CultureInfo.InvariantCulture, out sustainedHitSolvent) ||
					sustainedHitSolvent < 0f || sustainedHitSolvent > 2f)
					throw new ArgumentException("--sustained-hit-solvent= takes a number, 0-2.");
				continue;
			}
			switch (argument) {
				case "--enable-cowriting": enableCowriting = true; break;
				case "--disable-cowriting": disableCowriting = true; break;
				case "--enable-member-axes": enableAxes = true; break;
				case "--disable-member-axes": disableAxes = true; break;
				case "--observe-band-life": observe = true; break;
				case "--disable-lineup-churn": disableChurn = true; break;
				case "--enable-lineup-churn": requestedScope = LineupChurnScope.World; break;
				case "--enable-lineup-churn=roster": requestedScope = LineupChurnScope.Roster; break;
				case "--enable-lineup-churn=world": requestedScope = LineupChurnScope.World; break;
				case "--musician-work": musicianWork = true; break;
				case "--ai-live-growth": aiLiveGrowth = true; break;
				case "--rehearsal-room": rehearsalRoom = true; break;
				case "--writer-growth": writerGrowth = true; break;
				case "--real-tours": realTours = true; break;
				case "--live-fans": liveFans = true; break;
				case "--support-slots": supportSlots = true; break;
				case "--work-the-tour": workTheTour = true; break;
				case "--hard-road": hardRoad = true; break;
				case "--shows-in-town": showsInTown = true; break;
				case "--late-sixties": lateSixties = true; break;
				case "--ai-touring": aiTouring = true; break;
				case "--ai-line-up-tightness": aiLineUpTightness = true; break;
				case "--enable-team-writing": teamWriting = true; explicitTeam = true; break;
				case "--enable-musician-growth": musicianGrowth = true; explicitAxesReader = true; break;
				case "--shadow-musician-growth": growthShadow = true; explicitAxesReader = true; break;
				case "--polar-member-axes": polarMemberAxes = true; explicitAxesReader = true; break;
				case "--enable-member-identity": memberIdentity = true; break;
				case "--observe-member-wealth": wealthObserve = true; break;
				case "--enable-member-wealth": wealthReaders = true; break;
				case "--disable-member-wealth": disableWealth = true; break;
				case "--enable-road-fatigue": roadFatigue = true; break;
				case "--disable-road-fatigue": disableFatigue = true; break;
				case "--enable-life-exits": lifeExits = true; break;
				case "--disable-life-exits": disableLifeExits = true; break;
				case "--enable-service-deaths": serviceDeaths = true; break;
				case "--disable-service-deaths": disableServiceDeaths = true; break;
				case "--continuous-band-life": continuousStrain = true; break;
				case "--weekly-life-exits": weeklyLifeExits = true; break;
				case "--enable-service-deaths": serviceDeaths = true; break;
				case "--act-decides": actDecides = true; break;
				case "--spotlight-tenure-exempt": spotlightTenureExempt = true; break;
				case "--solo-gate-headliner": soloGateHeadliner = 0.10f; break;
				case "--opening-leaving-clause": openingLeavingClause = true; break;
				case "--sustained-hit-solvent": sustainedHitSolvent = 0.25f; break;
				case "--band-life-royalty-lag": royaltyLagWeeks = 26; break;
				case "--disable-team-writing": disableTeam = true; break;
				case "--disable-musician-growth": disableGrowth = true; break;
				case "--disable-polar-member-axes": disablePolarAxes = true; break;
				case "--disable-member-identity": disableIdentity = true; break;
			}
		}
		// Shipped defaults fill in whatever the command line didn't ask for or turn off.
		if (!disableWealth && phases.Wealth) wealthReaders = true;
		if (!disableFatigue && phases.RoadFatigue) roadFatigue = true;
		if (!disableLifeExits && phases.LifeExits) lifeExits = true;
		if (!disableTeam && phases.TeamWriting) teamWriting = true;
		if (!disableGrowth && phases.Growth) musicianGrowth = true;
		if (!disablePolarAxes && phases.PolarMemberAxes) polarMemberAxes = true;
		if (!disableIdentity && phases.Identity) memberIdentity = true;
		if (disableTeam) teamWriting = false;
		if (disableGrowth) { musicianGrowth = false; growthShadow = false; }
		if (disablePolarAxes) polarMemberAxes = false;
		if (disableIdentity) memberIdentity = false;
		if (enableCowriting && disableCowriting)
			throw new ArgumentException("--enable-cowriting and --disable-cowriting cannot be used together.");
		if (enableAxes && disableAxes)
			throw new ArgumentException("--enable-member-axes and --disable-member-axes cannot be used together.");
		if (requestedScope.HasValue && disableChurn)
			throw new ArgumentException("--enable-lineup-churn and --disable-lineup-churn cannot be used together.");
		cowriting = enableCowriting || (!disableCowriting && cowritingDefault);
		memberAxes = enableAxes || (!disableAxes && memberAxesDefault);
		churnScope = disableChurn ? LineupChurnScope.Off : requestedScope ?? churnDefault;
		// The annual pass hangs off the population lifecycle's year rollover; without the lifecycle there is
		// no year boundary to run on, and the legacy replay must stay untouched by construction.
		if ((observe || churnScope != LineupChurnScope.Off) && !ArtistPopulationLifecycle.Enabled) {
			if (requestedScope.HasValue || observe)
				throw new ArgumentException("Band-life observation and lineup churn require the artist population lifecycle.");
			churnScope = LineupChurnScope.Off;
		}
		// Growth, team craft and identity read the split axes and the writing teams they build on. A shipped default
		// that lost its prerequisite to a --disable flag quietly stands down; an explicit request still throws.
		if (!memberAxes && !explicitAxesReader) { musicianGrowth = false; growthShadow = false; polarMemberAxes = false; }
		if (!cowriting && !explicitTeam) teamWriting = false;
		if ((musicianGrowth || growthShadow || polarMemberAxes) && !memberAxes)
			throw new ArgumentException("Musician growth and --polar-member-axes require member axes (--enable-member-axes).");
		if (disableWealth) { wealthObserve = false; wealthReaders = false; }
		if (disableFatigue) roadFatigue = false;
		if (disableLifeExits) lifeExits = false;
		if (disableServiceDeaths) serviceDeaths = false;
		if (royaltyLagWeeks > 0 && !continuousStrain)
			throw new ArgumentException("--band-life-royalty-lag needs --continuous-band-life.");
		if (weeklyLifeExits && !continuousStrain)
			throw new ArgumentException("--weekly-life-exits needs --continuous-band-life.");
		if (actDecides && !continuousStrain)
			throw new ArgumentException("--act-decides needs --continuous-band-life.");
		if (teamWriting && !cowriting)
			throw new ArgumentException("--enable-team-writing requires --enable-cowriting.");
		configured = true;
	}

	internal readonly struct Switches {
		public readonly bool Cowriting, MemberAxes, Observe, TeamWriting, Growth, GrowthShadow, PolarAxes, Identity;
		public readonly bool WealthObserve, WealthReaders, RoadFatigue, LifeExits, ServiceDeaths, ContinuousStrain;
		public readonly bool Work, AiGrowth, AiTightness, Room, Writers, Tours, LiveFans, Support, Working, Hard, InTown, Late, AiTour;
		public readonly LineupChurnScope Scope;
		public Switches(bool cowriting, bool memberAxes, bool observe, LineupChurnScope scope, bool teamWriting,
			bool growth, bool growthShadow, bool polarAxes, bool identity, bool wealthObserve = false, bool wealthReaders = false,
			bool roadFatigue = false, bool lifeExits = false, bool continuousStrain = false,
			bool work = false, bool aiGrowth = false, bool aiTightness = false,
			bool room = false, bool writers = false, bool tours = false, bool fans = false, bool support = false, bool working = false, bool hard = false, bool inTown = false, bool late = false, bool aiTour = false, bool serviceDeaths = false) {
			Support = support; Working = working; Hard = hard; InTown = inTown; Late = late; AiTour = aiTour;
			Room = room; Writers = writers; Tours = tours; LiveFans = fans;
			Work = work; AiGrowth = aiGrowth; AiTightness = aiTightness;
			Cowriting = cowriting; MemberAxes = memberAxes; Observe = observe; Scope = scope; TeamWriting = teamWriting;
			Growth = growth; GrowthShadow = growthShadow; PolarAxes = polarAxes; Identity = identity;
			WealthObserve = wealthObserve; WealthReaders = wealthReaders; RoadFatigue = roadFatigue; LifeExits = lifeExits;
			ServiceDeaths = serviceDeaths;
			ContinuousStrain = continuousStrain;
		}
	}

	internal static Switches CaptureSwitches() => new(cowriting, memberAxes, observe, churnScope, teamWriting,
		musicianGrowth, growthShadow, polarMemberAxes, memberIdentity, wealthObserve, wealthReaders, roadFatigue, lifeExits,
		continuousStrain, musicianWork, aiLiveGrowth, aiLineUpTightness, rehearsalRoom, writerGrowth, realTours, liveFans, supportSlots, workTheTour, hardRoad, showsInTown, lateSixties, aiTouring, serviceDeaths);

	/// <summary>Checks only: set the solo gate's two bars, returning the previous pair.</summary>
	internal static (float headliner, float share) SetSoloGateForProbe(float headliner, float share) {
		var before = (soloGateHeadliner, soloGateShare);
		soloGateHeadliner = headliner; soloGateShare = share;
		return before;
	}

	/// <summary>Checks only: set --opening-leaving-clause, returning the previous value.</summary>
	internal static bool SetOpeningLeavingClauseForProbe(bool on) { bool before = openingLeavingClause; openingLeavingClause = on; return before; }

	/// <summary>Checks only: set --enable-service-deaths, returning the previous value.</summary>
	internal static bool SetServiceDeathsForProbe(bool on) { bool before = serviceDeaths; serviceDeaths = on; return before; }

	internal static void RestoreSwitches(Switches s) {
		configured = true;
		cowriting = s.Cowriting; memberAxes = s.MemberAxes; observe = s.Observe; churnScope = s.Scope;
		teamWriting = s.TeamWriting; musicianGrowth = s.Growth; growthShadow = s.GrowthShadow;
		polarMemberAxes = s.PolarAxes; memberIdentity = s.Identity;
		wealthObserve = s.WealthObserve; wealthReaders = s.WealthReaders; roadFatigue = s.RoadFatigue; lifeExits = s.LifeExits;
		serviceDeaths = s.ServiceDeaths;
		continuousStrain = s.ContinuousStrain;
		musicianWork = s.Work; aiLiveGrowth = s.AiGrowth; aiLineUpTightness = s.AiTightness;
		rehearsalRoom = s.Room; writerGrowth = s.Writers; realTours = s.Tours; liveFans = s.LiveFans; supportSlots = s.Support; workTheTour = s.Working; hardRoad = s.Hard; showsInTown = s.InTown; lateSixties = s.Late; aiTouring = s.AiTour;
	}

	/// <summary>Checks only. Also pins the strain clock (annual unless <paramref name="continuousOn"/>): the default profile
	/// carries --continuous-band-life, which moves stage evaluation from the year-end pass to the weekly one, so a probe that
	/// drives OnYearBoundary must not inherit the clock from the flags it was launched with.</summary>
	internal static void ConfigureForProbe(bool cowritingOn = false, bool axesOn = false, bool observeOn = false,
		LineupChurnScope scope = LineupChurnScope.Off, bool continuousOn = false) {
		configured = true;
		cowriting = cowritingOn; memberAxes = axesOn; observe = observeOn; churnScope = scope;
		teamWriting = false; musicianGrowth = false; growthShadow = false; polarMemberAxes = false; memberIdentity = false;
		lifeExits = false; serviceDeaths = false; continuousStrain = continuousOn;
		musicianWork = false; aiLiveGrowth = false; aiLineUpTightness = false;
		rehearsalRoom = false; writerGrowth = false; realTours = false; liveFans = false; supportSlots = false; workTheTour = false; hardRoad = false; showsInTown = false; lateSixties = false; aiTouring = false;
	}
}
