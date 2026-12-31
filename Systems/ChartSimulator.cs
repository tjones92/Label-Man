// Scripts/Systems/ChartSimulator.cs
using System.Collections.Generic;
using System.Linq;
using Godot;

public static class ChartSimulator {
	
	// =======================================================================
	// CONFIGURATION - Tuned for 1960 Reality
	// =======================================================================
	
	private const float BASE_POTENTIAL_AUDIENCE = 12000000f;
	private const float BASE_AWARENESS_GROWTH = 0.012f; 
	private const float RADIO_AWARENESS_MULT = 0.18f;
	private const float WORD_OF_MOUTH_MULT = 0.14f;     
	private const float ARTIST_HEAT_AWARENESS_BONUS = 0.18f;
	private const float AWARENESS_DECAY_RATE = 0.95f;
	
	private const float RADIO_QUALITY_WEIGHT = 0.7f;
	private const float RADIO_MOMENTUM_WEIGHT = 0.25f;
	internal const float RADIO_LABEL_WEIGHT = 0.4f;
	internal static System.Action<RecordRuntimeData, float, float> RadioTargetProbe;
	// AIRPLAY WAS MIS-PHASED AGAINST SALES AT BOTH ENDS OF A RECORD'S LIFE, and it was the release
	// ramp that did it: the ramp put a six-week build on sales and left airplay on its old, faster
	// onset. Measured on d7-survey-decade-522-1001, airplay's share of a top-ten record's chart points
	// is U-shaped -- 77.3% in week one, bottoming at 37.1% at the week-nine sales peak, then climbing
	// back to 54.3% by week twenty:
	//
	//   week            1     4     8     12    17    20
	//   sales % peak  8.7%  33.5% 87.7% 70.9% 25.5%  8.2%
	//   airplay % pts 77.3% 47.8% 37.1% 45.2% 52.4% 54.3%
	//
	// Both ends are defects. In week one a record sells 8.7% of what it eventually will while already
	// carrying full campaign rotation, which is a large part of why debuts land near #73 instead of
	// #90. By week seventeen sales are a quarter of peak while airplay is over half the points, so
	// published points are roughly double what sales justify -- which is what holds records near the
	// top after they have commercially died, and the fat 3+ week number-one tail.
	//
	// The build is applied to the REGIONAL rotation rather than to radioHeat, deliberately. radioHeat
	// multiplies conversion directly in CalculateRegionalSales, so recomposing it moves the demand
	// model rather than the chart (section 11.7). Keeping the fix on the regional pass leaves units
	// alone -- radio's measured sales channel is only 1.07x across its observed range anyway.
	// Measured like-for-like at 52 weeks, the build moves airplay's TIMING and not its weight: its
	// share of a top-ten record's points falls 71.6% -> 56.2% in week one and 25.8% -> 15.2% at week
	// six, then converges back to baseline by week ten (26.2% -> 25.3%). radioHeat is untouched
	// (week eight 0.733 -> 0.759), which is the point -- the demand side must not move.
	//
	// The floor was tried at 0.50 as well. It barely reaches week one (56.2% either way, because the
	// launch seed is swamped by the lerp toward target before the chart is computed) and it costs the
	// named target: mean debut 81.3 -> 80.2 and debuts above #60 11.1% -> 13.3%. It does restore a
	// little mid-life level (week six 12.5% -> 15.2%), so if that level matters later the structural
	// fix is a faster regional lerp rather than a higher floor -- data.radioPlay = Lerp(radioPlay *
	// 0.92, target, 0.15) settles at only 0.688 of target and closes a gap by 0.782 a week, so it
	// takes about six weeks to catch up from any early suppression.
	private const int RADIO_BUILD_FULL_WEEK = 6;
	private const float RADIO_BUILD_FLOOR = 0.28f;
	// Rotation decays from the record's OWN sales peak, not from a fixed week-eight clock.
	//
	// A decline-keyed replacement for this term was built and REJECTED on decade evidence -- see
	// handoff section 12.4r before rebuilding it. `Lerp(0.15, 1, unitsThisWeek / peakWeeklyUnits)`
	// looked right (neutral through the climb, biting only past the peak) but was far GENTLER than
	// what it replaced: at week twenty it returned 0.366 where 0.88^12 gives 0.216. Airplay's share
	// of a top-ten record's points at week twenty went 52.9% -> 64.0%, sales at week twenty went 8.4%
	// -> 25.4% of peak, chart life 7.49 -> 8.31 and charting records 6,350 -> 5,719. It is also
	// self-reinforcing: more airplay -> higher rank -> more exposure -> more sales -> a higher support
	// ratio -> less burnout. A linear lerp from a floor CANNOT be both neutral during the climb and
	// severe in the tail: reaching 0.216 at 0.254 support requires a negative floor.
	//
	// What was wrong with the clock was its PHASE, not its existence. The release ramp moved the
	// sales peak to week nine, so `weeksSinceRelease > 8` began fatiguing a hit the week before it
	// peaked, while a marginal record that peaked at week four kept undamped rotation for five weeks
	// after it was commercially finished. Keying it to weeksSincePeakUnits fixes both ends at once
	// and costs nothing during the climb, where the term is now exactly 1.
	//
	// It is deliberately NOT deleted in favour of the station drop alone. Measured on
	// d7-buildonly-52-1001, a top-ten record's median radioHeat runs 0.738 at its week-nine peak and
	// 0.282 by week twenty; targetHeat with the fatigue term removed floors near 0.9 for those weeks,
	// because qualityFactor is an ageless constant (quality^1.8 * 0.7 is 0.51 of the target for a
	// quality-0.837 record). Rotation therefore rises 0.73 -> ~0.90 across weeks ten to fourteen,
	// which AIRPLAY_CONVEXITY turns into roughly 3.4x the airplay points exactly where the U-shaped
	// share is already too high. The station drop is linear in surviving panel reach and cannot
	// counter a 3.4x multiplicative rise; superseding the clock means re-keying it and letting the
	// drop end rotation outright, not running two decays or none.
	private const float RADIO_FATIGUE_DECAY = 0.88f;
	// THE STATION DROP. Stations dropped a record as a decision, not as an exponential: the playlist
	// held thirty or forty current slots, new records needed them, and a record that stopped moving
	// in the local sales reports was cut. That is why this is a weekly hazard evaluated per record
	// per region rather than another curve -- it ends rotation abruptly, at a different week in every
	// market, and the spread between those weeks is the tail variance the model is missing (the
	// coefficient of variation of peak-to-40%-of-peak sat flat at 0.24 through the whole ramp arc).
	//
	// The decision is read off the record's own peak, which is what a programme director had: a
	// one-stop's weekly reorder against last week's. unitsThisWeek/peakWeeklyUnits is 1 all the way
	// up the climb by construction, so the hazard cannot fire on a record that is still growing.
	private const int STATION_DROP_GRACE_WEEKS = 2;
	// Cut pressure opens once a record has slipped a fifth off its peak and is at its maximum once it
	// is down to a quarter. Read against the record's OWN peak, so a regional record on a small label
	// faces the same decision curve as a national smash and the mechanic is scale-free.
	//
	// The signal is national and the roll is per market, which is the deliberate split: a programme
	// director read his own market's one-stop reorders, but he also read the trades, and the model has
	// only seven regions, so a per-region support ratio would be a noisy read of a small number and
	// could latch a market out on one bad week. Replayed against the real trajectories of
	// d7-buildonly-52-1001, these values cut half the panel about six weeks after a top-ten record's
	// sales peak -- around the point it is falling through the twenties -- and 95% of it by week
	// twenty. A record still setting weekly highs faces a hazard of exactly zero at every setting.
	private const float STATION_DROP_SUPPORT_CEILING = 0.80f;
	private const float STATION_DROP_SUPPORT_FLOOR = 0.25f;
	private const float STATION_DROP_MAX_WEEKLY_CHANCE = 0.40f;
	// Burn: a record that has been in heavy rotation for months gets cut even while it sells, because
	// the audience is tired of it and the slot is worth more to something new. Deliberately a weak
	// backstop rather than a driver -- early-60s playlists turned over on sales, and callout-measured
	// burn is a later idea -- but it guarantees every record eventually leaves rotation, which a
	// support-only hazard does not.
	private const int STATION_DROP_BURN_ONSET_WEEKS = 8;
	private const int STATION_DROP_BURN_FULL_WEEKS = 8;
	// A record has to be on the air to be taken off it. Below this the region never latches, so a
	// record that breaks regionally months after release is still droppable when it eventually fades.
	private const float STATION_DROP_MIN_ROTATION = 0.01f;
	// What is left the week the drop lands. A playlist cut is abrupt, so this replaces the regional
	// lerp rather than feeding it; AIRPLAY_CONVEXITY of 5 makes 0.30 worth 0.24% of the region's
	// former airplay points, which is off the air in every sense the chart can see, while leaving a
	// residue that decays rather than a discontinuity at exactly zero.
	private const float STATION_DROP_RESIDUAL = 0.30f;
	// Being top 10 grants radio heat, and once airplay carries chart points that is positive
	// feedback: heat grants points, points hold the position, the position grants heat. The bonus
	// therefore has to be paid for in sales, so that when the sales which justified the rotation die
	// the rotation dies with them and the record falls. The floor sits between the top-10 tenth
	// percentile (20,918 units) and the 11-40 median (13,419): a record keeps its full bonus while it
	// is still selling like a genuine Top 40 record and tapers out over the three or four weeks after
	// its sales peak.
	private const float RADIO_POSITION_BONUS_SALES_FLOOR = 15000f;
	// Radio was half the story of a 60s hit -- sales spiked and decayed while stations kept a record
	// in rotation, and that rotation is what held a single at number one for weeks instead of one.
	// The airplay term existed but was inert: region.population is authored in millions and every
	// other absolute consumer multiplies it out (MarketRegion 104/124/131/169/225,
	// SingleOpportunityLedger 25, ChartManager 992), so summing it raw against unitsThisWeek left
	// airplay at 0.18% of a number-one record's points and made this a pure weekly-sales chart.
	// Measured consequence: 380 number ones a decade against a historical 203, 77% of them holding a
	// single week against 27%, and six 3+ week number ones against 84.
	//
	// Correcting the units alone overshoots by ~1000x, so the coefficient is re-derived instead:
	// this scales one million radio-reached listeners into the units-equivalent chart contribution
	// they are worth. Measured at 1960 (era weight 0.60), airplay is ~36% of a number one's points
	// against 0.18% before.
	private const float AIRPLAY_POINTS_PER_MILLION_REACHED = 2720f;
	// radioPlay is a saturating 0-1 rotation level, so it barely orders the chart: measured across a
	// 52-week run, radioHeat separates a number one from the bottom of the chart by only 1.48x where
	// sales separate them by 8.12x. Added linearly at a weight that makes airplay 31% of a number
	// one's points, it becomes 74% of a 41-100 record's -- a near-constant, and a near-constant
	// compresses every lead it is added to, since (S1+C)/(S2+C) is always nearer 1 than S1/S2. Adding
	// it linearly did exactly that: Top-40 life improved 9 -> 12 weeks but distinct number ones went
	// 38 -> 47 in the same 52 weeks, the opposite of the goal.
	//
	// So rotation is raised to a power before it is paid out, which is closer to the truth anyway --
	// a record in heavy rotation on the major stations gets six to ten times the spins of a
	// light-rotation record, not 1.5x. The reference play keeps the coefficient interpretable: a
	// record at reference earns what it would have earned linearly, weaker records earn
	// disproportionately less, a genuine smash disproportionately more.
	//
	// The exponent is 5 rather than 3 because it applies to the record's own rotation only, with
	// genre access divided out and paid back linearly (see CalculateChartPoints). Cubing the whole
	// product instead bought a much better chart -- 29 number ones a year against 39, 45% of them
	// one-week against 74% -- but it did so by cubing genre acceptance as well, and that is not a
	// plateau mechanism, it is a genre amplifier: over a decade run it drove Soul to a +26.4 chart
	// divergence and RnB to -4.7 as the era ramp compounded each genre's acceptance trend.
	//
	// Honest limit of this calibration: the record-level signal is still too flat to carry a plateau
	// on its own, because radioHeat is ~0.6 of generic quality-and-push shared by every charting
	// record plus a position bonus worth only 0.25. Raising the exponent spreads that thin signal but
	// amplifies its noise with it -- k=5 yields more 3+ week number ones than baseline (11% vs 8%)
	// AND more one-week ones (79% vs 74%), leaving total turnover flat at 38 against 39. What this
	// setting does bank is longevity: Top-40 median life 9 -> 11 weeks (in band), longest number-one
	// run 3 -> 5, entries 17.4/wk (in band), with the least genre distortion of any airplay variant
	// (top-three concentration 58.2% against a 52.7% baseline and 66.6% for the cubed product).
	// Reducing number-one turnover needs UpdateRadioHeat recomposed so heat is mostly earned rather
	// than mostly generic; that touches awareness and therefore demand, so it is its own change.
	private const float AIRPLAY_CONVEXITY = 5.0f;
	private const float AIRPLAY_REFERENCE_PLAY = 0.30f;
	// TRIED AND REJECTED -- do not repeat. The comment above says the exponent applies to the
	// record's own rotation "with genre access divided out and paid back linearly", and it is
	// tempting to read UpdateRadioHeat's `* genreAcceptance` as a second, undivided access term
	// riding inside the fifth power: national acceptance spans .16 (Rock and Roll) to 1.00
	// (Psychedelic Rock) at 1967, so Soul at .87 against Sunshine Pop at .50 becomes 16.7x of
	// airplay points. Dividing that level out of ownRotation and paying it back linearly, exactly as
	// access is treated, INVERTS THE CHART. Measured over a decade (d7-airpayback-decade-522-1001):
	// year-end slot error 649 -> 1344, market-share error 197.9 -> 286.5, and the 1968 chart became
	// Rock and Roll 43 / Rocksteady 13 / Doo-Wop 11 / Ska 10 with Soul scoring zero against a
	// hand-counted 28.
	//
	// The algebra says why: the net level term becomes level^(1-CONVEXITY) = level^-4, which is
	// 1452x for Rock and Roll against 1.75x for Soul. But the real error is conceptual. Rotation and
	// AIRPLAY_REFERENCE_PLAY are ABSOLUTE spin levels, so "own rotation" is only meaningful measured
	// against an absolute reference. A record in a genre nobody programmes is genuinely in light
	// rotation -- that is a physical fact about spins, not a distortion to be normalized away, and
	// the chart counts spins. Access survives the same division only because it spans 1.83x rather
	// than 6.2x, so its distortion stays small.
	//
	// The genre amplifier this file warns about is therefore load-bearing, not a bug: it is what
	// keeps high-acceptance genres on top. The section 6.1 top-40 ceiling is real -- Sunshine Pop
	// holds its target market share and reaches the top 40 zero times in 1967, and half its 5.7x
	// mean-units gap against Soul accumulates after release (week-1 radioHeat .360 vs .385, week-12
	// .181 vs .398) -- but the cause is not here.
	// Top 40 radio consolidated across the decade and its chart influence grew with it, so a flat
	// weight is the wrong shape: 1960 is closer to a sales chart than 1968 is.
	private const int AIRPLAY_ERA_START_YEAR = 1960;
	private const int AIRPLAY_ERA_FULL_YEAR = 1968;
	private const float AIRPLAY_ERA_WEIGHT_EARLY = 0.60f;
	private const float AIRPLAY_ERA_WEIGHT_LATE = 1.00f;
	
	// THE CHART IS A SURVEY, NOT A CENSUS. Before 1973 Billboard polled roughly 110 outlets by hand --
	// 63 radio stations, 25 one-stops and 22 retailers -- and graded each return "very good" (20),
	// "good" (15) or "fair" (5), for a theoretical maximum of 1,645 sales points and 2,040 airplay
	// points. Every chart this model has ever produced ranked on an exact continuous read of the whole
	// live population instead, and that is a mechanism missing rather than a constant mistuned.
	//
	// It matters because sampling error is NOT demand noise: it reorders the chart without moving a
	// single unit, which is exactly what three separate misses need. Measured on
	// d7-hesb-decade-522-1001: mean weeks at number one 3.80 against a historical 2.57, only 5,150
	// distinct records charting against ~6,964, and a mean chart life of 9.23 weeks against 7.48. The
	// three are not independent -- records x mean life is pinned at 52,100 slot-weeks by the hundred
	// slots themselves -- and survey noise moves all of them together, because records near the cutoff
	// begin to flicker in and out instead of sitting stably.
	//
	// The diagnosis it replaces: the first guess was that rank exposure was sustaining leaders at the
	// top, and the fix proposed was a sales gate. Both were wrong. Chart life by peak band shows the
	// number-one band overshooting LEAST (17.67 -> 20.46, 1.16x) and the 41-70 band overshooting most
	// (4.21 -> 8.55, 2.03x), so the excess sits at the bottom of the chart, not the top. A sales gate
	// keyed on "selling like a record of that rank" is also circular: sales are what set the rank, so
	// by construction every record clears it.
	//
	// A record's sampling error scales with how many of the panel's outlets carry it at all, so the
	// error is small for a smash and large for a record scraping the hundred -- the same J-curve
	// Hesbacher describes, arriving from the measurement side.
	private const int SURVEY_PANEL_SIZE = 110;
	private const float SURVEY_FULL_REPORT_UNITS = 30000f;
	private const float SURVEY_MIN_PANEL_SHARE = 0.06f;
	private const float SURVEY_NOISE_SCALE = 1.0f;
	// Capped well below what 1/sqrt(n) alone would give the smallest reporting records. At 0.45 a
	// record carried by a handful of outlets could be published at twice its true score, which vaulted
	// marginal records onto the chart far too high: debuts above #60 went 14.7% -> 20.4% against a
	// historical 2.6%. The panel was rough about small records, not delusional about them.
	private const float SURVEY_MAX_SIGMA = 0.30f;

	private const float BASE_PURCHASE_RATE = 0.07f;
	private const float QUALITY_EXPONENT = 4.0f;
	// Neither of these is the sales curve's problem, and both have been measured saying so.
	// Across the sales peak of the 99 top-10 records of d7-airplay5-52-1001, the geometric-mean
	// week-over-week ratio was 0.9821 for saturation and 0.9924 for age decay, against an observed
	// 0.6970. Median saturation AT the sales peak is 0.0030 -- a hit has reached three tenths of one
	// percent of its potential audience, so there is no exhaustion to model. Do not tune these to
	// flatten the curve; the launch term below was carrying the entire fall.
	private const float SATURATION_POWER = 0.45f;
	private const float DEMAND_AGE_DECAY_RATE = 0.91f;
	// A 1960s single was not born at its peak. It shipped to a fraction of the market, earned
	// rotation week by week, and reached full availability over roughly six weeks. That is why the
	// average Hot 100 debut position was #86.8, why 75.7% of debuts landed in the bottom twenty, and
	// why no record debuted inside the top ten until "Hey Jude" in 1968 -- which entered at #10,
	// reached #3, then held #1 for nine weeks from its third week on the chart.
	//
	// What stood here was the exact inverse: a launch multiplier of 2.0 + push*2.5 (3.25x at a
	// typical push) in week one, decaying to 1.0 by week four. Measured, that one term supplied a
	// 0.6995 week-over-week ratio across the sales peak against an observed 0.6970 -- the whole 30%
	// fall. Its consequences were a sales peak and a chart peak both at week 2, 87.6% of charting
	// records debuting at their peak position, a #1 record whose median debut position was #1, and a
	// debut distribution that was uniform across all ten deciles against a history concentrated
	// 44.2% in 91-100.
	//
	// The plateau this arc has been trying to build was already underneath it. With the launch term
	// divided out, latent demand for a number one runs 47/100/89/77/72/66/63/62 over its first eight
	// weeks. Multiplying that by a ramp rather than a spike turns it into a five-week shelf at
	// 88-100% of peak, which is what holds a record at number one for more than a single week.
	//
	// The floor is where a record starts, not where a weak record stays: push widens the opening
	// shipment but cannot skip the ramp, because national distribution and radio rotation took weeks
	// to build for anyone. At a typical push of 0.5 the floor is 0.28, which puts week-one sales at
	// 20% of an eventual number one's peak and 29% of a top-ten record's -- inside the historical
	// 20-35% and 25-40% bands.
	// A single ramp length applied to every record was the first version of this, and it failed in a
	// way worth recording: it moved every record onto the SAME schedule, so the whole chart climbed
	// in lockstep, nobody crossed anybody, and the leader simply outlasted its challengers. Top-ten
	// entrants halved (103 -> 59 across 52 weeks) while top-ten dwell doubled, and mean weeks at
	// number one went to 3.5 against a historical 2.57 -- and that was measured at 1960, the year
	// with the weakest airplay era weight, so the decade would have been worse. The number-one
	// margin over the runner-up was 1.074, i.e. the leader was not winning by much; it was winning
	// unopposed.
	//
	// Ramp length therefore varies by campaign. A national push shipped to every market at once and
	// bought rotation immediately; a small label's record crept outward region by region on local
	// airplay and jukebox play, which is the slow regional-to-national breakout this model already
	// simulates elsewhere. Records now peak at different weeks, cross each other, and displace each
	// other.
	// KNOWN OPEN ISSUE, with three hypotheses already falsified against it. This ramp overshoots
	// number-one tenure: 3.71 mean weeks at 1960 against a historical 2.57, and 50% of number ones
	// holding 3+ weeks against 41%. That is measured at 1960, the weakest airplay-era-weight year,
	// so the decade will read worse.
	//
	// It is NOT that challengers are scarce -- that was the first guess and the telemetry refutes it.
	// Records within 10% of the leader's points went 1 -> 2 and within 25% went 3 -> 5, so the
	// contender pool GREW. It is not the ramp length: 5 weeks against 6 moved nothing and the peak
	// stayed at week 8 either way, because the top-ten feedback loop rather than the ramp is what
	// sets the peak. It is not AIRPLAY_CONVEXITY: 5 -> 3 left tenure at 3.47.
	//
	// The cause is volatility, not level. The median week-over-week change in the number-one to
	// number-two points gap fell from 0.2497 to 0.0496 while the gap itself only moved 1.149 ->
	// 1.074. Under the old spiky curves the lead was smaller than its own weekly noise, so the
	// ordering flipped almost every week -- 77% one-week number ones, far too MUCH churn. Smooth
	// plateaus cut that noise five- to sixfold and ordering became persistent. The historical
	// distribution is bimodal (27% at one week AND 41% at three or more), which needs a genuine
	// appeal separation at the top plus enough weekly noise to displace marginal number ones.
	// Whatever supplies that noise belongs in the airplay pass, where station adds and drops were
	// genuinely lumpy, and not in demand.
	//
	// Per-record ramp dispersion by campaign was tried as a fix and rejected: it de-synchronised the
	// pack but barely moved tenure (3.71 -> 3.25) while taking top-ten debuts from 2 to 6 across 52
	// weeks, roughly sixty a decade against the one the Hot 100 saw before 1970.
	private const float RELEASE_RAMP_FLOOR_BASE = 0.20f;
	private const float RELEASE_RAMP_FLOOR_PUSH = 0.16f;
	private const int RELEASE_RAMP_FULL_WEEK = 6;
	// The ramp is LINEAR. A convex ramp has now been tried and rejected TWICE, on opposite sides of
	// the Hesbacher change, and the second test is the informative one. The first rejection (flat
	// chart) moved mean debut 74.9 -> 74.0; the retest on the steep chart, where the same points
	// shortfall should have cost far more positions, moved it 77.2 -> 76.7 and cost chart life
	// (6.94 -> 6.01). Debut position is not a function of this ramp. Do not try it a third time.
	//
	// What debut IS a function of: the week-over-week growth rate at the moment of entry, against the
	// density of published points around the cutoff. A record clears #100 and then passes every rank
	// whose points its next week exceeds. Measured on d7-survey-decade-522-1001 the published curve
	// runs #75 at 10.4% of a number one and #100 at 8.2%, a ratio of 1.27, where Hesbacher wants
	// 295/178 = 1.66. A record growing 30-40% in its entry week therefore vaults from #100 to about
	// #73 -- which is exactly the 41-70 band's observed median debut of #73.
	//
	// So the debut distribution is downstream of how steep the BOTTOM of the published curve is, and
	// the lever for that is CHART_EXPOSURE_EXPONENT, which is currently entangled with Soul's chart
	// divergence (section 12.4i). Sequence the Soul authoring fix first.
	// Reshaping the curve without rescaling it costs 28.9% of Single units at first order, measured
	// by reweighting every record-week of d7-airplay5-52-1001 by the new ramp over the old launch
	// term. Decade Single units are an accepted result, so the ramp is renormalised to hold them.
	// This is deliberately its own constant rather than a change to BASE_PURCHASE_RATE: it is a
	// consequence of the shape change, and the first-order estimate ignores the awareness, momentum
	// and chart-position feedbacks that will amplify the cut. RE-DERIVE IT from the realised units
	// of the run that follows this change rather than trusting 1.41.
	private const float RELEASE_RAMP_UNIT_RENORMALIZATION = 1.41f;
	private const float LegacyMajorDemandScale = 0.60f;
	private const float LegacyMidTierDemandScale = 0.85f;
	
	private const float TOP_5_VISIBILITY_MULT = 4.5f;
	private const float TOP_10_VISIBILITY_MULT = 3.0f;
	private const float TOP_20_VISIBILITY_MULT = 2.0f;
	private const float TOP_40_VISIBILITY_MULT = 1.4f;
	private const float TOP_100_VISIBILITY_MULT = 1.0f;
	
	private const float WEEKLY_SALES_PER_RECORD_STORE = 250f;
	private const float WEEKLY_SALES_PER_DEPT_STORE = 500f;

	// Rack jobbers ran the record departments of department stores, discount chains and
	// supermarkets (handoff section 33.1 stage 2). They stocked narrow, high-turn inventory
	// -- the proven hits -- so the rack is an amplifier of a record that is already selling,
	// never a way to break an unproven one. Their share of retail grew across the decade at
	// the expense of the mom-and-pop record store.
	//
	// The authored departmentStoreCount is a 1960 baseline and stays intact: gating it on
	// proof instead cut every unproven record's shelf by ~79% and every 1960 record's by 60%,
	// which crowded the chart onto incumbents and dropped cumulative breadth below the
	// reference run. What a proven record earns is extra rack space on top of the authored
	// baseline, and the decade's shift toward rack retail scales that bonus rather than the
	// baseline (section 12: do not rewrite an accepted calibration to add a mechanism).
	private const float RACK_ERA_FLOOR = 0.30f;
	private const int RACK_ERA_START_YEAR = 1960;
	private const int RACK_ERA_FULL_YEAR = 1969;
	private const float RACK_MAX_SHELF_BONUS = 0.80f;
	/// <summary>
	/// A jobber restocking its own racks with a record that turns over is a real but partial
	/// substitute for the label being able to ship to that market itself. Lifting an uncovered
	/// record all the way to parity overstated it physically and, because the lift only reaches
	/// records that are already proven, amplified the biggest sellers on a hundred-slot chart
	/// and cost cumulative breadth.
	/// </summary>
	internal const float RackServiceShareOfDistributed = 0.50f;
	private const float RACK_REGIONAL_PROOF_FLOOR = 0.30f;
	private const float RACK_REGIONAL_PROOF_FULL = 0.55f;
	
	private const float HIT_MOMENTUM_BONUS = 0.3f;
	
	private const float BASE_INERTIA = 0.80f;       
	private const float INERTIA_QUALITY_OVERRIDE = 0.15f;
	private const float MIN_SALES_FOR_FULL_INERTIA = 8000f;
	
	private const float MOMENTUM_SMOOTHING = 0.22f;     
	private const float MOMENTUM_QUALITY_FLOOR = -0.12f;
	private const float MOMENTUM_CLAMP = 0.35f;
	
	// =======================================================================
	// MAIN UPDATE
	// =======================================================================
	
	public static void UpdateRecord(RecordRuntimeData record, AILabel label, float genreAcceptance, float artistHeat, float? radioArtistHeat = null) {
		record.artistHeat = artistHeat;
		float quality = record.GetQuality();
		
		UpdateLabelPush(record, label);
		UpdateRadioHeat(record, label, quality, genreAcceptance, radioArtistHeat ?? artistHeat);
		UpdateAwareness(record, quality);
		UpdateWordOfMouth(record, quality);
	}
	
	public static void FinalizeWeeklySales(RecordRuntimeData record, int totalSales) => FinalizeWeeklySales(record, totalSales, 0f);

	/// <param name="followerUnits">This week's units bought by the act's followers (0 where no book is live).</param>
	public static void FinalizeWeeklySales(RecordRuntimeData record, int totalSales, float followerUnits) {
		// The weekly engine sells a player record where a wholesale house carries it (out of the copies
		// the player shipped it). The player's OWN markets are worked out of the trunk and settle daily in PlayerDesk;
		// those units are chart sales too (records sold through shops and department stores), so they are
		// folded into this week's total here -- the single choke point. Null for AI records and any headless
		// run with no player, so this is inert for the AI economy.
		totalSales += PlayerDesk.Instance?.TakeWeeklyTrunkUnits(record.baseRecord.recordId) ?? 0;
		record.unitsPreviousWeek = record.unitsThisWeek;
		record.unitsThisWeek = totalSales;
		record.totalUnitsSold += totalSales;
		if (OrganicSalesClock.Enabled) {
			// --organic-sales-clock: the peak clock follows the units the followers did not buy. peakWeeklyUnits stays
			// the total (it is a sales record, read for display and reports).
			int organic = OrganicSalesClock.Organic(totalSales, followerUnits);
			record.organicUnitsPreviousWeek = record.organicUnitsThisWeek;
			record.organicUnitsThisWeek = organic;
			if (totalSales > record.peakWeeklyUnits) record.peakWeeklyUnits = totalSales;
			if (organic > record.peakOrganicUnits) {
				record.peakOrganicUnits = organic;
				record.weeksSincePeakUnits = 0;
			} else record.weeksSincePeakUnits++;
		} else if (totalSales > record.peakWeeklyUnits) {
			record.peakWeeklyUnits = totalSales;
			record.weeksSincePeakUnits = 0;
		} else record.weeksSincePeakUnits++;
		UpdateMomentum(record);
	}
	
	// =======================================================================
	// REGIONAL SALES CALCULATION
	// =======================================================================
	
	public static int CalculateRegionalSales(
		RecordRuntimeData record, 
		MarketRegion region, 
		RegionalRecordData regionalData,
		float quality,
		float genreAcceptance,
		int year,
		int month,
		bool liveTick,
		int internalChartPosition,
		AILabel label,
		float singleOpportunityNormalization = 1f) =>
		CalculateRegionalSalesCore(record, region, regionalData, quality, genreAcceptance, year, month, liveTick,
			internalChartPosition, label, singleOpportunityNormalization, hasHoisted: false,
			hoistedDemandCurve: 0f, hoistedGenreMarketReach: 0f, hoistedLiveLabelDemandScale: 1f,
			hoistedSpecialistNormalizer: 1f, hoistedSeasonality: 1f);

	internal static int CalculateRegionalSalesHoisted(
		RecordRuntimeData record,
		MarketRegion region,
		RegionalRecordData regionalData,
		float quality,
		float genreAcceptance,
		int year,
		int month,
		bool liveTick,
		int internalChartPosition,
		AILabel label,
		float singleOpportunityNormalization,
		float demandCurve,
		float genreMarketReach,
		float liveLabelDemandScale,
		float specialistNormalizer,
		float seasonality) =>
		CalculateRegionalSalesCore(record, region, regionalData, quality, genreAcceptance, year, month, liveTick,
			internalChartPosition, label, singleOpportunityNormalization, hasHoisted: true,
			hoistedDemandCurve: demandCurve, hoistedGenreMarketReach: genreMarketReach,
			hoistedLiveLabelDemandScale: liveLabelDemandScale, hoistedSpecialistNormalizer: specialistNormalizer,
			hoistedSeasonality: seasonality);

	internal static float GetPrecomputedGenreMarketReach(Genre genre, int year) => GetGenreMarketReach(genre, year);

	private static int CalculateRegionalSalesCore(
		RecordRuntimeData record, 
		MarketRegion region, 
		RegionalRecordData regionalData,
		float quality,
		float genreAcceptance,
		int year,
		int month,
		bool liveTick,
		int internalChartPosition,
		AILabel label,
		float singleOpportunityNormalization,
		bool hasHoisted,
		float hoistedDemandCurve,
		float hoistedGenreMarketReach,
		float hoistedLiveLabelDemandScale,
		float hoistedSpecialistNormalizer,
		float hoistedSeasonality)
	{
		// === 1. POTENTIAL BUYERS ===
		float populationMillions = region.EconomicPopulation;
		float buyingPercentage = region.GetBuyingPopulationPercentage();
		float potentialBuyers = populationMillions * 1000000f * buyingPercentage;
		
		// === 2. AWARENESS FILTER ===
		bool stagedLiveDemand = GenreMarketV2.Enabled && ChartManager.Instance?.IsGenreMarketV2Live == true;
		// §9u: a region exposed late relives the record's rise (0 = off, or exposed at launch). With awareness relive on,
		// the national blend, the chart floors and the chart visibility read the record's awareness and position at the
		// region's local age too, so the region does not know a record its stations and racks have only just taken.
		int reliveAge = stagedLiveDemand ? RegionalFitExposure.ReliveAge(record, regionalData) : 0;
		bool reliveAwareness = reliveAge > 0 && RegionalFitExposure.ReliveAwareness;
		float nationalAwareness = reliveAwareness ? RegionalFitExposure.AwarenessAt(record, reliveAge) : record.awareness;
		int floorPosition = reliveAwareness ? RegionalFitExposure.PositionAt(record, reliveAge) : record.currentPosition;
		int visibilityPosition = reliveAwareness ? RegionalFitExposure.PositionAt(record, reliveAge) : internalChartPosition;
		int exposurePosition = reliveAge > 0 ? RegionalFitExposure.PositionAt(record, reliveAge) : internalChartPosition;
		int shelfPosition = record.currentPosition;
		// LocalRetailExposure: the rank-keyed retail terms read the region's own sales list, so a late region climbs it
		// rather than reliving the national log. The national positions are kept for the mass counterfactual below.
		bool localRetail = stagedLiveDemand && LocalRetailExposure.Enabled;
		int nationalFloorPosition = floorPosition, nationalVisibilityPosition = visibilityPosition,
			nationalExposurePosition = exposurePosition;
		if (localRetail) {
			floorPosition = LocalRetailExposure.Position(floorPosition, regionalData);
			visibilityPosition = LocalRetailExposure.Position(visibilityPosition, regionalData);
			exposurePosition = LocalRetailExposure.ExposurePosition(exposurePosition, regionalData);
			shelfPosition = LocalRetailExposure.TradePosition(shelfPosition, regionalData);
		}
		float effectiveAwareness = (nationalAwareness * 0.4f) + (regionalData.awareness * 0.6f);
		if (stagedLiveDemand && RegionalAudience.ProbeNoBlend) effectiveAwareness = regionalData.awareness;
		// Regional sync 5b: national awareness reaches a region through its own channels, so a region the record
		// has not arrived in sees what its own breakout and neighbours gave it plus only a hearsay share of the
		// national stock -- and no chart floor, since the floors stand in for that same stock. Sparse retail access
		// can fulfil this demand from the finite launch allocation; otherwise it remains unserved. Backorders
		// are demand evidence only, never an automatic grant of regional arrival.
		bool awaitingArrival = stagedLiveDemand && regionalData.awaitingArrival;
		if (awaitingArrival)
			effectiveAwareness = regionalData.awareness * 0.6f + nationalAwareness * 0.4f * RegionalAudience.HearsayShare;
		else if (stagedLiveDemand && RegionalAudience.RegionalCampaignFocus && (!record.baseRecord.isPlayerOwned || PlayerDesk.LocalReachApplies(record)))
			effectiveAwareness += regionalData.campaignAwarenessThisWeek;

		// §9d city reach: the national blend and the chart floors reach only the share of the region that has the
		// record, above a hearsay floor. Exactly 1 (and skipped) when off or fully reached.
		float cityReach = stagedLiveDemand && !awaitingArrival && CityReach.Enabled ? CityReach.Fraction(record, region.regionId) : 1f;
		if (cityReach < 1f)
			effectiveAwareness = regionalData.awareness * 0.6f + nationalAwareness * 0.4f * CityReach.BlendShare(cityReach);

		bool noAwarenessFloors = awaitingArrival || (stagedLiveDemand && RegionalAudience.ProbeNoFloors);
		float floorlessAwareness = effectiveAwareness;
		if (stagedLiveDemand && FanAttachment.Applies(record.baseRecord))
			floorlessAwareness = FanAttachment.Noticing(record, region.regionId, floorlessAwareness);
		effectiveAwareness = ApplyAwarenessFloor(floorlessAwareness, floorPosition, noAwarenessFloors, cityReach);
		regionalData.salesRecordAwarenessThisWeek = record.awareness;
		regionalData.salesRegionalAwarenessThisWeek = regionalData.awareness;
		regionalData.salesEffectiveAwarenessThisWeek = effectiveAwareness;
		regionalData.salesRadioHeatThisWeek = record.radioHeat;
		regionalData.salesRegionalRadioPlayThisWeek = regionalData.radioPlay;
		
		float baselineAwareness = Mathf.Clamp(effectiveAwareness, 0f, 1f);
		
		// === 3. MARKET EXHAUSTION ===
		float potentialAudience = hasHoisted
			? GetRegionalPotentialAudience(region, quality, hoistedGenreMarketReach)
			: GetRegionalPotentialAudience(record, region, quality, year);

		float regionalSold = LocalPromotion.UnitsTotal(regionalData, LocalPromotion.FeedbackGroup.Audience);
		float penetration = regionalSold / Mathf.Max(1f, potentialAudience);
		
		float exhaustionFactor = 1f / (1f + Mathf.Pow(penetration * 3f, SATURATION_POWER));
		exhaustionFactor = Mathf.Max(exhaustionFactor, 0.08f);
		
		// === 4. DEMAND CURVE ===
		// QualityResponseProbe: identity (quality^QUALITY_EXPONENT) unless --purchase-quality-exponent is named.
		float demandCurve = hasHoisted ? hoistedDemandCurve : QualityResponseProbe.DemandCurve(quality);
		float conversionRate = BASE_PURCHASE_RATE * demandCurve * exhaustionFactor;
		if (PolarSongBehavior.UsePolarFitSelection) conversionRate *= PolarSongBehavior.MomentMultiplier(record.baseRecord);
		// The high-volume label families dominate every measured sales window.
		// Keep indie-family conversion intact instead of applying another blanket
		// purchase-rate reduction that erases their narrow charting margin.
		if (stagedLiveDemand) {
			conversionRate *= hasHoisted ? hoistedLiveLabelDemandScale : GetLiveLabelDemandScale(label, record.baseRecord?.recordId);
			if (SingleDemandScale.Enabled) conversionRate *= SingleDemandScale.Scale;
		}
		else if (label?.tier == LabelTier.Major) conversionRate *= LegacyMajorDemandScale;
		else if (label?.tier == LabelTier.MidTier) conversionRate *= LegacyMidTierDemandScale;
		
		// === 5. CHART VISIBILITY BONUS ===
		float chartVisibility = GetDiscoveryVisibility(visibilityPosition, regionalData, out float regionalDiscovery);
		regionalData.breakoutVisibilityMultiplier = chartVisibility;
		float chartSignal = Mathf.Max(.01f, chartVisibility);
		if (!stagedLiveDemand) conversionRate *= chartVisibility;
		// The J-curve. chartVisibility above is a five-step ladder that enters the staged model only
		// through the geometric-mean discovery term, where a 4.5x spread is cube-rooted to 1.65x and
		// cannot express Hesbacher at all. This carries the rank curve directly instead: it is
		// purchase exposure -- rack space, jukebox slots, the listening booth -- rather than
		// discovery, so it belongs on conversion and not inside the awareness odds.
		// §9u: in a late region, rack and jukebox exposure read the position the record held at the region's local age,
		// and the release ramp runs on that age.
		float purchaseExposure = GetChartExposureWeight(exposurePosition);
		if (stagedLiveDemand) purchaseExposure = LocalRadioConsumptionProbe.Shelf(record, regionalData, purchaseExposure);
		conversionRate *= purchaseExposure;
		if (stagedLiveDemand && !record.baseRecord.isPlayerOwned)
			conversionRate *= UnchartedSingleExposure.Multiplier(internalChartPosition, regionalDiscovery, record.weeksSinceRelease,
				record.weeksSincePeakUnits);
		float likeCommitment = 0f, fanResponse = 0f, fanCommitment = 0f;
		double? connectedLikeShare = null;
		(double? CapHeads, bool ApplyRamp) connectedFans = default;
		float broadFit = 1f, listenerFit = 1f;
		FanAttachment.CohortRates cohortRates = default;
		bool separateCohortRates = FanAttachment.PeakWeek || FameGatekeepers.CleanRequests;
		if (stagedLiveDemand) {
			broadFit = FanAttachment.BroadResponse(record, region, label, out likeCommitment, out fanResponse,
				out fanCommitment, out connectedLikeShare, out connectedFans, out listenerFit, out cohortRates);
			if (broadFit != 0f || !separateCohortRates) conversionRate *= broadFit;
		}
		// --single-appeal-drift: a persistent, bounded, keyed per-record fortune. Exactly 1 (and no draw) when off.
		if (stagedLiveDemand && SingleAppealDrift.Enabled) conversionRate *= SingleAppealDrift.Multiplier(record);
		// === 6. RELEASE RAMP ===
		float releaseRamp = GetReleaseRampWeight(reliveAge > 0 ? reliveAge : record.weeksSinceRelease, record.currentLabelPush);
		conversionRate *= releaseRamp * RELEASE_RAMP_UNIT_RENORMALIZATION;
		
		// === 7. MOMENTUM BONUS ===
		float momentumBonus = 1f + Mathf.Clamp(record.momentum, -0.2f, 0.5f);
		if (!stagedLiveDemand) conversionRate *= momentumBonus;

		// Records eventually leave the active demand cycle even when chart
		// visibility keeps their effective awareness artificially high.
		// Regional audience 3b: in live demand the clock is this region's own -- weeks since the record
		// came into play here -- so a market that finds a record late is not handed one already aged
		// elsewhere. A region the record has not reached yet is not aged at all.
		int demandAge = stagedLiveDemand && RegionalAudience.LocalLifecycleClock
			? regionalData.LocalAge(record.weeksSinceRelease)
			: record.weeksSinceRelease;
		if (demandAge > 8) {
			int weeksOverThreshold = demandAge - 8;
			// TrajectoryShapeProbe: --demand-age-decay=R replaces the rate; the authored value when off.
			conversionRate *= GetDemandAgeDecayFactor(weeksOverThreshold);
		}
		float tailMultiplier = 1f, nationalTailMultiplier = 1f;
		if (ChartTailProbe.Enabled) {
			tailMultiplier = ChartTailProbe.Multiplier(record.peakPosition,
				stagedLiveDemand ? LocalRetailExposure.WeeksSincePeak(record, regionalData) : record.weeksSincePeakUnits);
			nationalTailMultiplier = localRetail ? ChartTailProbe.Multiplier(record.peakPosition, record.weeksSincePeakUnits) : tailMultiplier;
			conversionRate *= tailMultiplier;
		}

		// === 8. OTHER MODIFIERS ===
		bool useGenreMarketV2DemandTransfer = stagedLiveDemand;
		if (useGenreMarketV2DemandTransfer) {
			conversionRate *= GenreAcceptanceService.GetEnabledSingleDemandMultiplier(genreAcceptance);
			if (singleOpportunityNormalization != 1f) conversionRate *= singleOpportunityNormalization;
			// §9b: who lives in the region, applied after the transfer so it is not compressed.
			if (RegionalGenreTaste.Enabled) conversionRate *= RegionalGenreTaste.Demand(record.baseRecord.primaryGenre,
				record.baseRecord.secondaryGenre, region.regionId, year);
		} else conversionRate *= 0.6f + genreAcceptance * 0.5f;
		float cachedLiveFormatFactor = 1f;
		if (useGenreMarketV2DemandTransfer) {
			cachedLiveFormatFactor = GenreAcceptanceService.GetLiveFormatMultiplier(record.baseRecord.primaryGenre,
				record.baseRecord.secondaryGenre, ReleaseFormat.Single, year,
				region.GetMarketAlbumOpportunityWeight(year), true);
			conversionRate *= cachedLiveFormatFactor;
			conversionRate *= hasHoisted
				? hoistedSpecialistNormalizer
				: GenreAcceptanceService.GetLiveSpecialistSingleOpportunityNormalizer(
					record.baseRecord.primaryGenre, record.baseRecord.secondaryGenre, year, live: true);
		} else {
			conversionRate *= GenreAcceptanceService.GetLiveFormatMultiplier(record.baseRecord.primaryGenre,
				record.baseRecord.secondaryGenre, ReleaseFormat.Single, year,
				region.GetAlbumOpportunityWeight(record.baseRecord.primaryGenre, year, false), false);
		}
		if (!stagedLiveDemand) conversionRate *= 0.75f + record.radioHeat * 0.5f;
		conversionRate *= 0.75f + Mathf.Max(0, regionalData.sentiment) * 0.25f;
		conversionRate *= record.GetAwardMultiplier();
		conversionRate *= 1f - (region.distribution.difficulty * 0.3f);
		conversionRate *= hasHoisted ? hoistedSeasonality : MarketSeasonality.GetSingleSalesMultiplier(year, month, liveTick);
		
		// The enabled staged model requires a bounded baseline. The disabled branch
		// retains its historical un-clamped awareness value and rounding contract.
		float awareBuyers = potentialBuyers * (stagedLiveDemand ? baselineAwareness : effectiveAwareness);
		if (stagedLiveDemand) {
			float momentumSignal = Mathf.Max(.01f, momentumBonus);
			float radioSignal = LocalRadioConsumptionProbe.RadioSignal(record, region.regionId, Mathf.Max(.01f, .75f + record.radioHeat * .5f));
			float formatFactor = cachedLiveFormatFactor;
			float otherConversion = conversionRate / Mathf.Max(.000001f, BASE_PURCHASE_RATE * demandCurve);
			float localRetailScale = localRetail ? LocalRetailExposure.Scale(region.regionId) : 1f;
			SingleDemandStages stages = CalculateSingleDemandStages(potentialBuyers, baselineAwareness, chartSignal,
				momentumSignal, radioSignal, demandCurve, genreAcceptance, formatFactor,
				localRetail ? otherConversion * localRetailScale : otherConversion);
			if (localRetail) {
				// The same record-region week keyed to the national chart, as the switched-off model would read it. Its
				// regional total sets next week's scale, so the local list moves which singles hold the region's demand,
				// not how much there is: the singles/LP split of the purse is by intent before LPs have their own channel.
				float nationalVisibility = GetDiscoveryVisibility(nationalVisibilityPosition, regionalData, out _);
				float nationalBaseline = Mathf.Clamp(ApplyAwarenessFloor(floorlessAwareness, nationalFloorPosition,
					noAwarenessFloors, cityReach), 0f, 1f);
				float exposureRatio = GetChartExposureWeight(nationalExposurePosition) / Mathf.Max(.000001f, purchaseExposure);
				float tailRatio = tailMultiplier > 0f ? nationalTailMultiplier / tailMultiplier : 1f;
				SingleDemandStages national = CalculateSingleDemandStages(potentialBuyers, nationalBaseline,
					Mathf.Max(.01f, nationalVisibility), momentumSignal, radioSignal, demandCurve, genreAcceptance, formatFactor,
					otherConversion * exposureRatio * tailRatio);
				LocalRetailExposure.Observe(region.regionId, national.AwareBuyers * national.IntrinsicConversionRate,
					stages.AwareBuyers * stages.IntrinsicConversionRate / Mathf.Max(.000001f, localRetailScale));
			}
			awareBuyers = stages.AwareBuyers;
			conversionRate = stages.IntrinsicConversionRate;
			regionalData.demandPotentialAudience = stages.PotentialAudience;
			regionalData.demandBaselineAwareness = stages.BaselineAwareness;
			regionalData.demandEarnedDiscoveryExposure = stages.EarnedDiscoveryExposure;
			regionalData.demandAwareBuyers = stages.AwareBuyers;
			regionalData.demandContactAwareShare = stages.PotentialAudience > 0 ? stages.AwareBuyers / stages.PotentialAudience : 0;
			regionalData.demandListenerPanel = 0;
			regionalData.demandIntrinsicQualityFactor = stages.IntrinsicQualityFactor;
			regionalData.demandAcceptanceFactor = stages.AcceptanceFactor;
			regionalData.demandFormatFactor = stages.FormatFactor;
			regionalData.demandPurchaseExposure = purchaseExposure;
			regionalData.demandExhaustion = exhaustionFactor;
			regionalData.demandIntrinsicConversionRate = stages.IntrinsicConversionRate;
			regionalData.demandChartSignal = chartSignal;
			regionalData.demandMomentumSignal = Mathf.Max(.01f, momentumBonus);
			regionalData.demandRadioSignal = Mathf.Max(.01f, .75f + record.radioHeat * .5f);
		}
		float rawSales = awareBuyers * conversionRate;
		if (stagedLiveDemand) rawSales = LocalRadioConsumptionProbe.Demand(record, regionalData, region.regionId, rawSales);
		float listenerFitRatio = FameGatekeepers.ContactRequestResponse && broadFit > 0f ? listenerFit / broadFit : 0f;
		float listenerBroadIntent = listenerFitRatio > 0f ? rawSales * listenerFitRatio : 0f;
		double fitNeutralRaw = separateCohortRates ? (broadFit > 0f ? (double)rawSales / broadFit : rawSales) : 0;
		if (FameGatekeepers.CleanRequests) listenerBroadIntent = (float)(fitNeutralRaw * listenerFit);
		if (separateCohortRates && broadFit == 0f) rawSales = 0f;
		bool saturateAttachment = stagedLiveDemand && SongPurchaseSaturation.CoverAttachment && FanAttachment.Applies(record.baseRecord)
			&& record.baseRecord.isCover;
		float songSaturation = 1f;
		if (stagedLiveDemand && SongPurchaseSaturation.Enabled)
			songSaturation = SongPurchaseSaturation.DemandMultiplier(record.baseRecord, region.regionId, potentialAudience);
		if (!saturateAttachment && songSaturation != 1f) {
			rawSales *= songSaturation;
			fitNeutralRaw *= songSaturation;
		}
		if (stagedLiveDemand && ArtistFanbase.Enabled)
			rawSales = ArtistFanbase.Demand(record, region, quality, baselineAwareness, rawSales, label, fanResponse,
				likeCommitment, regionalData.demandContactAwareShare, fanCommitment, releaseRamp, connectedLikeShare, connectedFans, cohortRates, fitNeutralRaw);
		FanReleaseRegion cohort = null;
		if (ArtistFanbase.Enabled && (saturateAttachment || FameGatekeepers.RequestsEnabled || FanAttachment.RegionalOrganicClock))
			record.fanAudience?.regions.TryGetValue(region.regionId, out cohort);
		if (saturateAttachment && songSaturation != 1f)
			rawSales = cohort != null && record.fanAudience.soundContinuity > 0
				? FanAttachment.Saturate(cohort, songSaturation) : rawSales * songSaturation;
		if (FameGatekeepers.RequestsEnabled) {
			// Contact response uses listener fit for the broad cohort. The exact arm also
			// counts ordinary Fans at population weight. Priority purchases stay out.
			listenerBroadIntent *= songSaturation;
			float listenerFanIntent = 0f;
			if (FameGatekeepers.CleanRequests && cohort != null && FanAttachment.RungResponseApplies(record.baseRecord)) {
				if (!cohort.likeHeads.HasValue && broadFit > 0f)
					listenerBroadIntent = (float)cohort.anonymousRaw * listenerFitRatio;
				listenerFanIntent = (float)(cohort.fanRaw * cohortRates.RequestFanCommitment);
			} else if (FameGatekeepers.ContactExactFans && cohort != null && FanAttachment.Applies(record.baseRecord)) {
				// Use the disjoint broad cohort even for older snapshots whose fan share
				// was removed in ArtistFanbase.Demand rather than in BroadResponse.
				listenerBroadIntent = (float)cohort.anonymousRaw * listenerFitRatio;
				listenerFanIntent = (float)cohort.fanRaw;
			}
			float listenerIntent = FameGatekeepers.ContactRequestResponse
				? listenerBroadIntent
				: (float)(rawSales - (cohort?.priorityRaw ?? 0d));
			if (FameGatekeepers.ContactRequestResponse && !FameGatekeepers.ContactFullKnows)
				listenerIntent += (float)((FameGatekeepers.CleanRequests ? cohort?.listenerLikeRaw : cohort?.likeRaw) ?? 0d);
			regionalData.demandListenerTakerRate = stagedLiveDemand
				? FameGatekeepers.ListenerTakerRate(listenerIntent, regionalData.demandPotentialAudience,
					regionalData.demandContactAwareShare, listenerFanIntent) : 0f;
			if (CellExposure.Replay) regionalData.replayEnthusiasm = null;
			if ((CellExposure.Enthusiasm || CellExposure.Replay) && stagedLiveDemand && cohort?.buyerMix != null) {
				float enthusiasm = SingleCommercialFit.EnthusiasmRate(record, region.regionId, quality, cohort);
				if (CellExposure.Replay) regionalData.replayEnthusiasm = enthusiasm;
				if (CellExposure.Enthusiasm) regionalData.demandListenerTakerRate = enthusiasm;
			}
		}
		double buyerLimit = double.PositiveInfinity;
		if (FanAttachment.AnonymousOwnerOverlap > 0 && stagedLiveDemand && cohort != null
			&& FanAttachment.RungResponseApplies(record.baseRecord) && record.fanAudience.soundContinuity > 0) {
			double other = cohort.likeRaw + cohort.fanRaw + cohort.priorityRaw;
			buyerLimit = other + FanAttachment.BoundAnonymous(cohort, regionalData.demandAwareBuyers,
				regionalData.unitsSoldTotal, FanAttachment.AnonymousOwnerOverlap);
			rawSales = (float)(other + cohort.anonymousRaw);
		}
		if (stagedLiveDemand) rawSales = BoundedAudienceProbe.Demand(record, regionalData, region, label, rawSales);
		// --singles-phenomenon: buyers from outside the act's genre. Still clipped by stock and shelf below. Exactly 1 when off.
		if (stagedLiveDemand && SinglesPhenomenon.Enabled) rawSales *= SinglesPhenomenon.AudienceMultiplier(record.baseRecord.artistId);
		if (label.isPlayerOwned && PlayerDesk.Instance is { } desk)
			rawSales *= desk.LegitimateMarketShare(record.baseRecord.recordId, region.regionId);
		// Backorders represent recent unmet intent, not a permanent bank of future
		// purchases. Most stale intent expires before this week's demand is added.
		regionalData.unitsBackordered = Mathf.RoundToInt(regionalData.unitsBackordered * 0.35f);
		regionalData.rawDemandThisWeek = rawSales;
		if (FanAttachment.RegionalOrganicClock)
			regionalData.organicRawDemandThisWeek = FanAttachment.RungResponseApplies(record.baseRecord)
				&& record.weeksSinceRelease is >= 1 and <= 26 && record.fanAudience?.soundContinuity > 0
				&& cohort?.likeHeads.HasValue == true ? (float)cohort.anonymousRaw : null;
		bool captureBreakoutDiagnostic = !record.baseRecord.isPlayerOwned &&
			record.weeksSinceRelease >= 1 &&
			record.weeksSinceRelease <= 14;
		// Listener requests read this week's demand by its age stamp (FameGatekeepers.ListenerRequests).
		if (record.baseRecord.isPlayerOwned && FanAttachment.PlayerActs) regionalData.breakoutDiagnosticAge = record.weeksSinceRelease;
		if (captureBreakoutDiagnostic) {
			regionalData.breakoutDiagnosticAge = record.weeksSinceRelease;
			regionalData.breakoutWeekStartStock = regionalData.unitsInStores;
			regionalData.breakoutRawSales = rawSales;
			regionalData.breakoutAwareBuyers = awareBuyers;
			regionalData.breakoutConversionRate = conversionRate;
		}
		
		// === 9. SUPPLY CONSTRAINTS ===
		float storeCapacity = region.distribution.recordStoreCount * WEEKLY_SALES_PER_RECORD_STORE;
		// Department-store shelf: the authored baseline, plus rack shelf a proven record earns
		// in a market its label cannot ship to itself. Applying that bonus to every proven
		// record instead simply amplified the biggest sellers, and on a hundred-slot chart an
		// amplifier is zero-sum -- it pushed marginal independents off and took cumulative
		// breadth back to the reference run. Where the label already has a network the rack is
		// part of the authored baseline; where it has none, the jobber buying a record that
		// turns over is the only way onto that market's shelves.
		bool labelShipsHere = label.HasDistributionInRegionForRecord(region.regionId, record.baseRecord?.recordId);
		float rackShelf = labelShipsHere ? 1f : GetRackJobberShelfMultiplier(shelfPosition,
			regionalData?.peakBreakoutScore ?? 0f, TimeManager.Instance?.CurrentDate.year ?? RACK_ERA_START_YEAR);
		float deptCapacity = region.distribution.departmentStoreCount * WEEKLY_SALES_PER_DEPT_STORE * rackShelf;
		float totalCapacity = (storeCapacity + deptCapacity) * region.distribution.inventoryDepth
			* CensusPopulation.EconomicScale; // --census-population: store counts are census-sized, capacity is calibrated

		if (shelfPosition > 0 && shelfPosition <= 20) {
			totalCapacity *= 1.5f;
		}

		// A former indie-distribution penalty stood here. It tested
		// "!hasIndieDistribution && !hasOneStopDistributors", but every authored region has
		// one-stops, so the branch was unreachable in every run this model has ever done --
		// and it keyed off labelId being non-null rather than off the label being an
		// independent, so it would have charged majors identically had it fired. Access for a
		// label without its own network in a region is now carried by the coverage model and
		// by the rack channel above.

		// PostRationStockClip: --post-ration-stock-clip clips the units after the ration instead; identical when off.
		bool liveSingle = GenreMarketV2.Enabled && ChartManager.Instance?.IsGenreMarketV2Live == true;
		if (!PostRationStockClip.SkipsIntentClip(liveSingle) && regionalData.unitsInStores < rawSales) {
			regionalData.unitsBackordered += Mathf.RoundToInt(rawSales - regionalData.unitsInStores);
			rawSales = regionalData.unitsInStores;
		}
		if (captureBreakoutDiagnostic) {
			regionalData.breakoutBackordersBeforeRestock = regionalData.unitsBackordered;
		}
		
		if (!PostRationStockClip.SkipsShelfCap(liveSingle)) rawSales = Mathf.Min(rawSales, totalCapacity);
		float salesJitter = RegionalSalesRandom.Multiplier(record, region, 0.96, 1.04);
		rawSales *= salesJitter;
		if (!(GenreMarketV2.Enabled && ChartManager.Instance?.IsGenreMarketV2Live == true)) {
			// Frozen disabled/prewarm behavior, including the historical post-jitter
			// rounding semantics, is intentionally retained unchanged.
			return Mathf.Max(0, Mathf.RoundToInt(rawSales));
		}
		regionalData.storeCapacityThisWeek = Mathf.Max(0, Mathf.FloorToInt(totalCapacity));
		if (FandomExperiment.Audit && record.weeksSinceRelease <= 6 && cohort?.knowsShare > 0 && CellExposure.LaunchSink != null)
			GD.Print(System.FormattableString.Invariant($"FANDOM_SUPPLY {record.baseRecord.recordId},{region.regionId},{record.weeksSinceRelease},{salesJitter:R},{regionalData.storeCapacityThisWeek}"));
		if (FanAttachment.MatchedAudit) {
			regionalData.matchedSalesJitter = salesJitter;
			regionalData.matchedIntentLimit = Mathf.Min(
				PostRationStockClip.SkipsIntentClip(true) ? int.MaxValue : regionalData.unitsInStores,
				PostRationStockClip.SkipsShelfCap(true) ? int.MaxValue : regionalData.storeCapacityThisWeek);
		}
		// Jitter is deliberately drawn in the legacy order.  The live caller may
		// subsequently ration this serviceable intent against the common market.
		regionalData.serviceableIntentThisWeek = Mathf.Clamp(Mathf.RoundToInt(rawSales), 0,
			PostRationStockClip.SkipsShelfCap(true) ? int.MaxValue
			: PostRationStockClip.SkipsIntentClip(true) ? regionalData.storeCapacityThisWeek
				: Mathf.Min(regionalData.unitsInStores, regionalData.storeCapacityThisWeek));
		// Jitter and rounding cannot create buyers beyond the remaining pool.
		if (regionalData.serviceableIntentThisWeek > buyerLimit)
			regionalData.serviceableIntentThisWeek = (int)buyerLimit;
		return regionalData.serviceableIntentThisWeek;
	}
		
	/// <summary>Pure enabled Single demand stages; discovery is owned only here.</summary>
	internal static SingleDemandStages CalculateSingleDemandStages(float potentialAudience, float baselineAwareness,
		float chartSignal, float momentumSignal, float radioSignal, float intrinsicQualityFactor,
		float acceptanceFactor, float formatFactor, float otherConversionFactor) {
		float boundedBase = Mathf.Clamp(baselineAwareness, 0f, 1f);
		// Move the historical discovery multipliers into awareness odds exactly once.
		// Chart, momentum, and radio are correlated views of the same discovery event,
		// so use their geometric mean instead of compounding all three as independent
		// multipliers. One stays neutral, equally weak/strong signals retain their
		// level, and a second or third signal cannot multiply the audience again.
		float discoveryProduct = Mathf.Max(.000001f, chartSignal) *
			Mathf.Max(.000001f, momentumSignal) * Mathf.Max(.000001f, radioSignal);
		float discoveryMultiplier = Mathf.Pow(discoveryProduct, 1f / 3f);
		float awareFraction = boundedBase <= 0f ? 0f : boundedBase >= 1f ? 1f :
			boundedBase * discoveryMultiplier / (1f - boundedBase + boundedBase * discoveryMultiplier);
		float exposure = awareFraction > boundedBase
			? (awareFraction - boundedBase) / Mathf.Max(.000001f, 1f - boundedBase)
			: 0f;
		float conversion = BASE_PURCHASE_RATE * Mathf.Max(0f, intrinsicQualityFactor) * Mathf.Max(0f, otherConversionFactor);
		return new SingleDemandStages(Mathf.Max(0f, potentialAudience), boundedBase, exposure,
			Mathf.Max(0f, potentialAudience) * Mathf.Clamp(awareFraction, 0f, 1f), intrinsicQualityFactor,
			acceptanceFactor, formatFactor, conversion);
	}

	/// <summary>
	/// Realized Single demand follows the distribution capabilities a label has now,
	/// rather than the tier it had when it was generated. The former fixed switch
	/// continued to charge Independent labels 0.55 after they built national reach
	/// while granting Boutique labels 1.20 regardless of reach. That made promotion,
	/// self-built expansion, and completed distribution deals largely cosmetic at
	/// the chart-access seam. This continuous scale retains the calibrated national
	/// label ceiling while allowing earned reach to change outcomes.
	/// </summary>
	internal static float GetLiveLabelDemandScale(AILabel label) =>
		label == null ? 1f : LabelFootprintParity.Demand(CalculateLiveLabelDemandScale(label.distributionStrength, label.effectiveNationalReach));

	/// <summary>
	/// Demand scale for one release. A distribution deal carries the record that
	/// earned it and the label's subsequent output, so a record outside the contract
	/// sells on the label's own reach rather than the distributor's borrowed network.
	/// </summary>
	internal static float GetLiveLabelDemandScale(AILabel label, string recordId) =>
		// --label-demand-parity: moves the scale toward 1 (LabelFootprintParity). Identity when off.
		label == null ? 1f : LabelFootprintParity.Demand(CalculateLiveLabelDemandScale(
			label.DistributionStrengthForRecord(recordId), label.EffectiveNationalReachForRecord(recordId)));

	internal static float CalculateLiveLabelDemandScale(float distributionStrength, float nationalReach) =>
		Mathf.Clamp(0.45f + Mathf.Clamp(distributionStrength, 0f, 1f) * 0.55f +
			Mathf.Clamp(nationalReach, 0f, 1f) * 0.35f, 0.55f, 1.20f);

	// The share of the buying public a genre could reach at all, i.e. the denominator a record
	// exhausts as it sells. This was a hand-written pre-V2 switch on the raw enum: it enumerated
	// only legacy genre names, defaulted 31 of the 42 canonical genres to a silent .60, and two of
	// its entries (BritishInvasion, Psychedelic) were legacy values MapLegacy converts away before
	// this is ever reached, so they never fired. It also froze 1960 assumptions for all ten years --
	// British Beat, second-highest in the authored table at .80, was collecting the .60 default.
	//
	// A genre's reach IS its demand baseline, which GenreCatalog already owns, per year, calibrated
	// against the historical market-share targets. Deriving from it removes the duplicate statement
	// and makes reach move with the decade instead of standing still. The floor and span reproduce
	// the authored table's original .35-.95 range.
	//
	// EXPECT NO CHART EFFECT. This is a correctness repair, not a calibration one. Reach's only
	// consumer is exhaustionFactor, and penetration is ~.0005 at a hit's peak -- see the
	// SATURATION_POWER block above. Measured on d7-psychedge, the largest repair this term admits
	// is worth 1.4% of units and is very slightly regressive against the Soul/SunshinePop gap it
	// was once suspected of causing. Do not A/B it; the effect is two orders of magnitude under the
	// single-seed noise floor.
	private const float GENRE_REACH_FLOOR = 0.35f;
	private const float GENRE_REACH_SPAN = 0.60f;

	private static float GetGenreMarketReach(Genre genre, int year) {
		Genre canonical = GenreCatalog.MapLegacy(genre, year);
		if (!GenreCatalog.TryGet(canonical, out GenreProfile profile)) return GENRE_REACH_FLOOR + GENRE_REACH_SPAN * 0.5f;
		return Mathf.Clamp(GENRE_REACH_FLOOR + profile.GetBaseline(year) * GENRE_REACH_SPAN,
			GENRE_REACH_FLOOR, GENRE_REACH_FLOOR + GENRE_REACH_SPAN);
	}

	/// <summary>
	/// The share of its eventual market a record can reach this week. Distribution breadth and radio
	/// rotation both start near zero and build, so this rises from a push-widened floor to 1.0 and
	/// stays there. Everything after the ramp completes is owned by age decay, saturation and the
	/// awareness stock -- this term never causes a decline. A heavier campaign opens wider but runs
	/// the same six weeks, because national distribution and radio rotation took weeks to build for
	/// anyone; see the constants above for why varying the length by campaign was tried and rejected.
	/// </summary>
	internal static float GetReleaseRampWeight(int weeksSinceRelease, float labelPush) {
		if (weeksSinceRelease >= RELEASE_RAMP_FULL_WEEK) return 1f;
		float floor = RELEASE_RAMP_FLOOR_BASE + Mathf.Clamp(labelPush, 0f, 1f) * RELEASE_RAMP_FLOOR_PUSH;
		float progress = Mathf.Clamp((weeksSinceRelease - 1f) / (RELEASE_RAMP_FULL_WEEK - 1f), 0f, 1f);
		return Mathf.Lerp(floor, 1f, progress);
	}

	// Hesbacher's Billboard weighting, adapted to the 1960s Hot 100:
	//
	//     y(x) = 4139 - 4357 * x / (x + 10)
	//
	// the "appropriate proportion of designated popularity" a rank commands. It reproduces the
	// authored tier table exactly -- 3,743 at #1, 1,960 at #10, 1,027 at #25, 508 at #50, 295 at #75,
	// 178 at #100 -- and its J-curve of inequality is the shape this chart was missing. Pre-1973
	// Billboard polled ~110 outlets by hand (63 stations, 25 one-stops, 22 retailers), so rank was
	// always a survey-weighted composite rather than a units count, and this curve is what that
	// composite produced.
	//
	// Measured against it, the model's curve was far too flat below #20: 17.4% of the number one's
	// points at #90 against Hesbacher's 5.8%, and #100 at 16.2% against 4.8%. The cause was not a
	// bloated tail -- #100 sells 5,377 a week against a historical ~7,200, so the bottom of the chart
	// is about right -- but a missing top: #1 sold 28,838 against a historical ~150,000. The chart was
	// flat because the hits were absent.
	//
	// NOTE ON LEVEL vs SHAPE. Summing the authored per-rank sales across all 100 ranks at #1 = 150,000
	// needs 3.23M units a week on the chart against a total Single market of 2.85M/week, i.e. the top
	// hundred would be 113% of everything sold. The shape is therefore implemented and the level is
	// left to fall out of the calibrated total, which puts #1 nearer 60-80k. Raising the level is a
	// separate decision about total market size -- 148M Singles a year is itself roughly 22% under
	// real 1960 US volume.
	private const float HESBACHER_INTERCEPT = 4139f;
	private const float HESBACHER_SCALE = 4357f;
	private const float HESBACHER_HALF_RANK = 10f;
	// Rank already earns exposure elsewhere -- through GetChartVisibilityMultiplier, the top-10 and
	// top-40 awareness floors, the top-20 shelf-capacity bonus and the rack-jobber channel -- so
	// paying the raw 21x Hesbacher spread again would compound to roughly 113x between #1 and #100
	// against the 20.8x the tier table wants. The exponent is the fitted share of the curve this term
	// carries.
	//
	// A SINGLE EXPONENT COULD NOT FIT THE CURVE, because the error was two-sided. Measured on
	// d7-drop-decade-522-1001, the published curve ran #10 at 40.9% of #1 where Hesbacher wants 52.3%
	// -- the top ten too spread out -- and #100 at 6.9% where it wants 4.8% -- the bottom too flat.
	// #1 -> #10 was 2.44x against 1.91x while #10 -> #100 was 5.9x against 10.9x. Raising a single
	// exponent fixes the bottom and makes the top worse; lowering it does the reverse. This is the
	// tension section 12.4c named and could not resolve: "the curve must steepen from #10 downward
	// while the top ten stays crowded".
	//
	// Dividing the published curve by this term leaves what the rest of the model contributes, and
	// that residual is what settles it: to reach Hesbacher, exposure has to supply 5.49x at #1 and
	// 5.28x at #10 -- the same number. **Exposure across the top ten must be flat**, and it is a
	// physical claim rather than a fitting trick: retail and jukebox exposure SATURATES there. A store
	// stocked "the top ten" as a category and built one display for it, a jukebox carried the top ten,
	// and the marginal rack facing between #1 and #9 is nothing next to the cliff between #10 and #40.
	// Flattening it also removes a positive-feedback loop at exactly the rank where section 11.4 item 3
	// warns about one.
	//
	// So the plateau sets the top and the exponent sets the bottom, and they are now independent: the
	// published #10/#1 ratio is fixed by the residual alone at ~54%, whatever the exponent does below.
	// First-order fit at the plateau, against a Hesbacher target of 52.3 / 27.4 / 13.6 / 7.9 / 4.8:
	//
	//   k=0.44  54.4 / 27.4 / 16.5 / 11.8 / 9.2      (the bottom is untouched and still far too flat)
	//   k=0.55  54.4 / 25.5 / 14.2 /  9.6 / 7.0
	//   k=0.62  54.4 / 24.4 / 12.9 /  8.4 / 6.0      <- shipped
	//   k=0.69  54.4 / 23.3 / 11.8 /  7.4 / 5.0      (lands #100 but pulls #25 well under)
	//
	// Position feeds back on itself, so the realised spread will exceed the first-order figure --
	// section 12.4d predicted 60-80k for the #1 and measured 89,962. Re-derive from a probe rather
	// than trusting 0.62, which is why `SimTools/curve.py` exists.
	private const int CHART_EXPOSURE_PLATEAU_RANK = 10;
	private const float CHART_EXPOSURE_EXPONENT = 0.62f;

	// Recomputed only when ChartEntryFeedbackProbe changes the plateau; the authored value is the same float either way.
	private static float chartExposureMean = float.NaN;
	private static float[] chartExposureWeights;
	private static float[] EnsureChartExposureWeights() {
		if (chartExposureWeights != null && !float.IsNaN(chartExposureMean)) return chartExposureWeights;
		float mean = ComputeChartExposureMean();
		var table = new float[101];
		table[0] = RawChartExposure(100) / mean;
		for (int pos = 1; pos <= 100; pos++) table[pos] = RawChartExposure(ChartEntryFeedbackProbe.ApplyTail(pos)) / mean;
		chartExposureMean = mean;
		return chartExposureWeights = table;
	}
	internal static void ResetChartExposureMean() { chartExposureMean = float.NaN; chartExposureWeights = null; }

	private static float ComputeChartExposureMean() {
		float total = 0f;
		for (int rank = 1; rank <= 100; rank++) total += RawChartExposure(ChartEntryFeedbackProbe.ApplyTailForMean(rank));
		return total / 100f;
	}

	private static float RawChartExposure(int position) {
		// The top ten is a category rather than a ranking, so exposure saturates across it. See the
		// CHART_EXPOSURE_PLATEAU_RANK note: the residual arithmetic asks for 5.49x at #1 and 5.28x at
		// #10, which is one number, and a store that builds a Top 10 display does not rebuild it when
		// two records swap places inside it.
		float x = Mathf.Max(Mathf.Clamp(position, 1, 100), ChartEntryFeedbackProbe.ApplyPlateau(CHART_EXPOSURE_PLATEAU_RANK));
		float weight = HESBACHER_INTERCEPT - HESBACHER_SCALE * x / (x + HESBACHER_HALF_RANK);
		float floorWeight = HESBACHER_INTERCEPT - HESBACHER_SCALE * 100f / (100f + HESBACHER_HALF_RANK);
		return Mathf.Pow(weight / floorWeight, CHART_EXPOSURE_EXPONENT);
	}

	/// <summary>
	/// Exposure a chart rank buys, normalised to average 1 across the hundred slots so this reshapes
	/// the chart without moving total units. An uncharted record is treated as the bottom of the
	/// chart rather than worse than it, because the charted/uncharted gap is already owned by
	/// GetChartVisibilityMultiplier and must not be charged twice.
	/// </summary>
	internal static float GetChartExposureWeight(int position) =>
		EnsureChartExposureWeights()[position <= 0 || position > 100 ? 0 : position];

	/// <summary>The top-10 and top-40 awareness floors; a reached-share floor under city reach.</summary>
	private static float ApplyAwarenessFloor(float awareness, int position, bool noFloors, float cityReach) {
		if (noFloors) return awareness;
		if (position > 0 && position <= 10) return Mathf.Max(awareness, cityReach < 1f ? 0.7f * cityReach : 0.7f);
		if (position > 0 && position <= 40) return Mathf.Max(awareness, cityReach < 1f ? 0.4f * cityReach : 0.4f);
		return awareness;
	}

	/// <summary>The chart-visibility discovery signal, with regional discovery standing in for an uncharted record.</summary>
	private static float GetDiscoveryVisibility(int position, RegionalRecordData data, out float regionalDiscovery) {
		float visibility = GetChartVisibilityMultiplier(position);
		regionalDiscovery = 0f;
		if (position <= 0) {
			// Proven local discovery softens, but never erases, the uncharted moat.
			// Even the strongest regional signal remains below #100's 1.0 exposure.
			regionalDiscovery = Mathf.Clamp((data.breakoutScore - 0.24f) / 0.40f, 0f, 1f);
			regionalDiscovery = Mathf.Max(regionalDiscovery, data.neighboringMarketTestStrength * 0.60f);
			visibility = 0.40f + regionalDiscovery * 0.55f;
		}
		return visibility;
	}

	private static float GetChartVisibilityMultiplier(int position) {
		if (position <= 0) return 0.4f;
		float authored = position <= 5 ? TOP_5_VISIBILITY_MULT
			: position <= 10 ? TOP_10_VISIBILITY_MULT
			: position <= 20 ? TOP_20_VISIBILITY_MULT
			: position <= 40 ? TOP_40_VISIBILITY_MULT
			: TOP_100_VISIBILITY_MULT;
		return ChartEntryFeedbackProbe.ApplyVisibility(position, authored);
	}

	// Returns the furthest position an established record may fall this week.
	// Low-quality novelty records receive less protection; quality itself never adds
	// protection beyond BASE_INERTIA. Weak sales and sustained decline remove it.
	public static int GetInertiaPositionCap(RecordRuntimeData record, int previousPosition, int rawPosition) {
		if (previousPosition <= 0 || rawPosition <= previousPosition) return rawPosition;
		if (record.unitsThisWeek <= 0 || record.weeksNegative >= 3 || record.momentum <= -0.20f) return rawPosition;

		float salesGate = Mathf.Clamp(record.unitsThisWeek / MIN_SALES_FOR_FULL_INERTIA, 0f, 1f);
		float quality = record.GetQuality();
		float qualityAdjustment = (1f - quality) * INERTIA_QUALITY_OVERRIDE;
		// ChartInertiaProbe is a probe on this base only; it returns BASE_INERTIA unless --chart-inertia-base is named.
		float baseInertia = ChartInertiaProbe.Apply(BASE_INERTIA);
		float inertia = Mathf.Max(0f, baseInertia - qualityAdjustment) * salesGate;

		if (previousPosition <= 40 && record.momentum > 0f) {
			inertia = Mathf.Min(baseInertia, inertia + record.momentum * HIT_MOMENTUM_BONUS * salesGate);
		}

		int rawDrop = rawPosition - previousPosition;
		int allowedDrop = Mathf.Max(1, Mathf.CeilToInt(rawDrop * (1f - inertia)));
		return previousPosition + allowedDrop;
	}
		
	// =======================================================================
	// RADIO HEAT
	// =======================================================================
		
	private static void UpdateRadioHeat(RecordRuntimeData record, AILabel label, float quality, float genreAcceptance, float radioArtistHeat) {
		float qualityFactor = Mathf.Pow(quality, 1.8f) * RADIO_QUALITY_WEIGHT; 
		// KnownActAirplay is a probe on this read only; it returns currentLabelPush unless --known-act-airplay is named.
		float pushFactor = KnownActAirplay.ForRadio(record) * RADIO_LABEL_WEIGHT;
		float momentumFactor = Mathf.Max(0, record.momentum) * RADIO_MOMENTUM_WEIGHT;
		
		float targetHeat = (qualityFactor + pushFactor + momentumFactor) * genreAcceptance;
		targetHeat += radioArtistHeat * 0.12f;
		// The record-wide half of the target (song, campaign, momentum, the act), which a region's own
		// heat reuses with its own chart standing and fatigue (regional audience 3c).
		record.radioHeatBaseTargetThisWeek = targetHeat;

		targetHeat += GetRadioPositionBonus(record.currentPosition, record.unitsThisWeek);
		targetHeat *= GetRadioFatigue(record.weeksSincePeakUnits);
		RadioTargetProbe?.Invoke(record, targetHeat, genreAcceptance);

		float lerpRate = (targetHeat > record.radioHeat) ? 0.28f :
						(record.weeksSinceRelease > 12) ? 0.22f : 0.10f;
		
		record.radioHeat = Mathf.Lerp(record.radioHeat, targetHeat, lerpRate);
		record.radioHeat = Mathf.Clamp(record.radioHeat, 0f, 1f);
	}

	/// <summary>Earned by sales, not by the position itself -- see RADIO_POSITION_BONUS_SALES_FLOOR.</summary>
	internal static float GetRadioPositionBonus(int position, float unitsThisWeek) {
		float positionBonusGate = Mathf.Clamp(unitsThisWeek / RADIO_POSITION_BONUS_SALES_FLOOR, 0f, 1f);
		if (position > 0 && position <= 10) return ChartEntryFeedbackProbe.ApplyRadioBonus(0.25f) * positionBonusGate;
		if (position > 0 && position <= 40) return ChartEntryFeedbackProbe.ApplyRadioBonus(0.1f) * positionBonusGate;
		return 0f;
	}

	private const int PowTableLength = 128;
	private static float cachedAgeDecayRate = float.NaN;
	private static float[] cachedAgeDecayTable;
	private static float cachedFatigueRate = float.NaN;
	private static float[] cachedFatigueTable;

	private static float GetDemandAgeDecayFactor(int weeksOverThreshold) {
		float rate = TrajectoryShapeProbe.AgeDecay(DEMAND_AGE_DECAY_RATE);
		if (weeksOverThreshold >= PowTableLength) return Mathf.Pow(rate, weeksOverThreshold);
		if (cachedAgeDecayTable == null || cachedAgeDecayRate != rate) {
			var table = new float[PowTableLength];
			for (int i = 0; i < PowTableLength; i++) table[i] = Mathf.Pow(rate, i);
			cachedAgeDecayRate = rate;
			cachedAgeDecayTable = table;
		}
		return cachedAgeDecayTable[weeksOverThreshold];
	}

	internal static float GetRadioFatigue(int weeksSincePeak) {
		if (weeksSincePeak <= 0) return 1f;
		// TrajectoryShapeProbe: --radio-fatigue-decay=F replaces the rate; the authored value when off.
		float rate = TrajectoryShapeProbe.Fatigue(RADIO_FATIGUE_DECAY);
		if (weeksSincePeak >= PowTableLength) return Mathf.Pow(rate, weeksSincePeak);
		if (cachedFatigueTable == null || cachedFatigueRate != rate) {
			var table = new float[PowTableLength];
			for (int i = 0; i < PowTableLength; i++) table[i] = Mathf.Pow(rate, i);
			cachedFatigueRate = rate;
			cachedFatigueTable = table;
		}
		return cachedFatigueTable[weeksSincePeak];
	}

	/// <summary>
	/// Regional audience 3c: the heat a region's own programmers would give a record -- the record-wide target, the
	/// position bonus earned on this region's sales list (local units restated at national scale so the national
	/// sales floor still gates it), and fatigue counted from this region's best week rather than the nation's.
	/// </summary>
	internal static float GetLocalRadioHeatTarget(float baseTarget, int localRank, float localUnitsAtNationalScale,
		int weeksSinceLocalPeak) =>
		Mathf.Clamp((baseTarget + GetRadioPositionBonus(localRank, localUnitsAtNationalScale)) *
			GetRadioFatigue(weeksSinceLocalPeak), 0f, 1f);
	
	/// <summary>
	/// How much of its eventual rotation a record has earned this week. Stations added a record over
	/// several weeks rather than all at once, so this mirrors the release ramp: sales and airplay now
	/// build on the same clock instead of airplay arriving at full strength while sales are still
	/// throttled to a quarter of peak.
	/// </summary>
	internal static float GetRadioBuildWeight(int weeksSinceRelease) {
		if (weeksSinceRelease >= RADIO_BUILD_FULL_WEEK) return 1f;
		float progress = Mathf.Clamp((weeksSinceRelease - 1f) / (RADIO_BUILD_FULL_WEEK - 1f), 0f, 1f);
		return Mathf.Lerp(RADIO_BUILD_FLOOR, 1f, progress);
	}

	/// <summary>
	/// How far a record is still selling against its own best week. 1 all the way up the climb,
	/// because peakWeeklyUnits is a running maximum, so anything keyed to this is neutral until the
	/// record turns over. A record with no sales history yet reads as fully supported.
	/// </summary>
	internal static float GetSalesSupportRatio(RecordRuntimeData record) =>
		record == null ? 1f
		: OrganicSalesClock.Enabled   // --organic-sales-clock: this week's organic units against the organic best week
			? (record.peakOrganicUnits <= 0 ? 1f : Mathf.Clamp(record.organicUnitsThisWeek / (float)record.peakOrganicUnits, 0f, 1f))
		: record.peakWeeklyUnits <= 0
			? 1f
			: Mathf.Clamp(record.unitsThisWeek / (float)record.peakWeeklyUnits, 0f, 1f);

	/// <summary>
	/// This week's chance that one region's stations cut a record from current rotation. Two
	/// independent reasons to drop it, combined as competing hazards: the local sales reports have
	/// gone soft, or the record has simply been on too long. Returns 0 during the grace period so a
	/// record cannot be dropped on the one-week wobble that follows its peak.
	/// </summary>
	internal static float GetStationDropChance(float salesSupportRatio, int weeksSincePeakUnits) {
		if (weeksSincePeakUnits < STATION_DROP_GRACE_WEEKS) return 0f;
		float fade = Mathf.Clamp(
			(STATION_DROP_SUPPORT_CEILING - salesSupportRatio) /
			(STATION_DROP_SUPPORT_CEILING - STATION_DROP_SUPPORT_FLOOR), 0f, 1f);
		float burn = Mathf.Clamp(
			(weeksSincePeakUnits - STATION_DROP_BURN_ONSET_WEEKS) / (float)STATION_DROP_BURN_FULL_WEEKS,
			0f, 1f);
		return STATION_DROP_MAX_WEEKLY_CHANCE * (1f - (1f - fade) * (1f - burn));
	}

	/// <summary>
	/// Whether a region's rotation is even a candidate for the drop. A record has to be on the air to
	/// be taken off it, which also keeps the RNG stream off the thousands of live records carrying no
	/// rotation at all.
	/// </summary>
	internal static bool IsStationDropCandidate(RegionalRecordData data) =>
		data != null && !data.stationsDropped && data.radioPlay > STATION_DROP_MIN_ROTATION;

	/// <summary>
	/// Rotation left in a region the week its stations cut the record. Not a lerp: the point of the
	/// mechanic is that a playlist drop is a decision taken between two weekly meetings.
	/// </summary>
	internal static float GetDroppedRotation(float radioPlay) => radioPlay * STATION_DROP_RESIDUAL;

	private static readonly Dictionary<int, float> radioDifficultyCache = new();
	public static float GetRadioDifficulty(MarketRegion region) {
		int totalStations = region.media.totalRadioStations;
		if (radioDifficultyCache.TryGetValue(totalStations, out float cached)) return cached;
		// Godot Mathf lacks Log10, so we use natural Log divided by Log(10)
		float log10 = Mathf.Log(totalStations + 1) / Mathf.Log(10);
		float log16 = Mathf.Log(16) / Mathf.Log(10);
		
		float difficulty = log10 / log16;
		return radioDifficultyCache[totalStations] = Mathf.Clamp(difficulty, 0.3f, 2.5f);
	}
	
	// =======================================================================
	// LABEL PUSH
	// =======================================================================
	
	public static float GetCampaignImpact(AILabel label) {
		if (label == null) return 0.02f;
		// Budget sustains and broadens campaigns; marketing controls spend efficiency.
		// Distribution is deliberately absent: it fulfills demand rather than creating it.
		float spendCapacity = 0.45f + (label.budgetLevel * 0.55f);
		// --earned-campaign-impact: promotion capacity a charting label has earned on top of its founding draw. Identity when off.
		return EarnedCampaignImpact.Apply(Mathf.Clamp(label.marketingPower * spendCapacity, 0f, 1f), label);
	}

	/// <summary>
	/// How much of a market's rack shelf a record can claim. A national top-40 hit is fully
	/// racked; one charting below that is partially racked; one proven only in this region is
	/// racked by the jobber servicing it, which is how a regional hit reached mainstream
	/// retail with no major-label deal at all. An unproven record gets no rack space.
	/// </summary>
	internal static float GetRackJobberAccess(int chartPosition, float regionalBreakoutPeak) {
		float national = chartPosition >= 1 && chartPosition <= 40 ? 1f
			: chartPosition >= 1 && chartPosition <= 100 ? 0.55f
			: 0f;
		float regional = Mathf.Clamp(
			(regionalBreakoutPeak - RACK_REGIONAL_PROOF_FLOOR) / (RACK_REGIONAL_PROOF_FULL - RACK_REGIONAL_PROOF_FLOOR),
			0f, 1f) * 0.70f;
		return Mathf.Clamp(Mathf.Max(national, regional), 0f, 1f);
	}

	/// <summary>
	/// Weight of the rack channel by year. Rack jobbing and discount retail expanded through
	/// the 1960s while mom-and-pop record stores contracted, so the same department-store
	/// shelf is worth progressively more across the decade.
	/// </summary>
	internal static float GetRackJobberEraWeight(int year) => Mathf.Lerp(RACK_ERA_FLOOR, 1f,
		Mathf.Clamp(
			(year - RACK_ERA_START_YEAR) / (float)(RACK_ERA_FULL_YEAR - RACK_ERA_START_YEAR), 0f, 1f));

	/// <summary>
	/// Department-store shelf a record commands, as a multiple of the authored 1960 baseline.
	/// Never below 1: the rack channel adds shelf for a record that has proven it turns over,
	/// and cannot take shelf away from one that has not.
	/// </summary>
	internal static float GetRackJobberShelfMultiplier(int chartPosition, float regionalBreakoutPeak, int year) =>
		1f + (GetRackJobberAccess(chartPosition, regionalBreakoutPeak) *
			GetRackJobberEraWeight(year) * RACK_MAX_SHELF_BONUS);

	public static float GetRegionalLaunchFactor(AILabel label, string regionId, string recordId = null) {
		if (label == null) return 1f;
		// --label-blind-launch=foot: a live AI single launches as a covered region at the reference reach everywhere.
		if (LabelBlindLaunch.InFactor) return 0.55f + LabelBlindLaunch.ReferenceReach * 0.45f;
		bool strong = label.strongRegions?.Contains(regionId) ?? false;
		bool covered = label.HasDistributionInRegionForRecord(regionId, recordId);
		float reach = label.EffectiveNationalReachForRecord(recordId);
		if (strong) return 1.35f;
		// --covered-launch-parity: a non-Major's covered-region factor moves toward 1 (LabelFootprintParity). Identity when off.
		// --label-blind-launch-dose: an opened region reads at least the reference covered factor. Identity when off.
		if (covered) return LabelBlindLaunch.DoseFactor(regionId, LabelFootprintParity.CoveredLaunch(0.55f + (reach * 0.45f), label));
		return LabelBlindLaunch.DoseFactor(regionId, 0.12f + (reach * 0.18f));
	}

	public static int CalculateInitialRegionalStock(AILabel label, string regionId, float careerScale, float perceivedQualityMultiplier, string recordId = null) {
		if (label == null) return 0;
		// --label-blind-launch=foot: covered everywhere, never strong or home, at the reference distribution strength.
		bool blindFoot = LabelBlindLaunch.InStock;
		bool strong = !blindFoot && (label.strongRegions?.Contains(regionId) ?? false);
		bool covered = blindFoot || label.HasDistributionInRegionForRecord(regionId, recordId);
		bool isHome = !blindFoot && !string.IsNullOrEmpty(label.homeRegion) && label.homeRegion == regionId;
		// --launch-stock-spread: compresses launch depth above the knee (LaunchStockSpread). Identity when off.
		float reachForRecord = LaunchStockSpread.Apply(blindFoot ? LabelBlindLaunch.ReferenceReach : label.DistributionStrengthForRecord(recordId),
			label.isPlayerOwned || !LaunchCapScope.Applies(label));
		// --indie-distributor-access: a non-Major's uncovered-region access (IndieDistributorAccess). 0.18 when off.
		float access = covered ? 1f : IndieDistributorAccess.UncoveredAccess(label);
		float localDepth = isHome || strong
			? 0.25f + (reachForRecord * 0.75f)
			: 0.10f + (reachForRecord * 0.75f);
		float strongDepth = strong ? 1.45f : 1f;
		float noise = (float)GameRandom.RandRange(0.85, 1.15);
		// DISTANCE-4B: neutral in 4a; 4b turns regional reach into real stock friction.
		// --label-blind-launch=foot: the label's nearest distribution node is a footprint read too; 1 inside the scope.
		float reachFactor = blindFoot ? 1f : DistanceModel.GetEffectiveReach(label, DistanceModel.GetHubCityIdForRegion(regionId));
		int raw = Mathf.RoundToInt(10000f * access * localDepth * strongDepth * careerScale * perceivedQualityMultiplier * noise * reachFactor);
		int floor = isHome || strong ? 100 : 0;
		return Mathf.Max(floor, raw);
	}

	/// <summary>
	/// Redistributes already-drawn per-region stock. Callers use this after their
	/// established launch loop so disabled execution retains its exact RNG order.
	/// </summary>
	public static IReadOnlyDictionary<string, int> RedistributeInitialRegionalStockAllocation(Genre primaryGenre, int year,
		bool live, IEnumerable<MarketRegion> regions, IReadOnlyDictionary<string, int> baselineStock) {
		MarketRegion[] regionArray = regions?.Where(region => region != null).ToArray() ?? System.Array.Empty<MarketRegion>();
		int[] baseline = regionArray.Select(region => baselineStock?.GetValueOrDefault(region.regionId) ?? 0).ToArray();
		int[] allocated = AllocateSpecialistInitialStock(primaryGenre, year, live,
			regionArray.Select(region => region.regionId).ToArray(), baseline);
		var result = new Dictionary<string, int>(regionArray.Length, System.StringComparer.Ordinal);
		for (int i = 0; i < regionArray.Length; i++) result[regionArray[i].regionId] = allocated[i];
		return result;
	}

	internal static int[] AllocateSpecialistInitialStockForProbe(Genre primaryGenre, int year, bool live,
		IReadOnlyList<string> regionIds, IReadOnlyList<int> baselineStock) =>
		AllocateSpecialistInitialStock(primaryGenre, year, live, regionIds, baselineStock);

	private static int[] AllocateSpecialistInitialStock(Genre primaryGenre, int year, bool live,
		IReadOnlyList<string> regionIds, IReadOnlyList<int> baselineStock) {
		int count = System.Math.Min(regionIds?.Count ?? 0, baselineStock?.Count ?? 0);
		var unchanged = Enumerable.Range(0, count).Select(index => System.Math.Max(0, baselineStock[index])).ToArray();
		Genre canonical = GenreCatalog.MapLegacy(primaryGenre, year);
		if (!live || !GenreAcceptanceService.IsSpecialistFulfillmentGenre(canonical) || count == 0) return unchanged;

		int nationalBudget = unchanged.Sum();
		if (nationalBudget <= 0) return unchanged;
		var weighted = new float[count];
		float weightedTotal = 0f;
		for (int i = 0; i < count; i++) {
			weighted[i] = unchanged[i] * GenreAcceptanceService.GetCenteredSpecialistTextureForProbe(canonical, year, regionIds[i]);
			weightedTotal += weighted[i];
		}
		if (weightedTotal <= 0f) return unchanged;

		var allocated = new int[count];
		var remainders = new float[count];
		int assigned = 0;
		for (int i = 0; i < count; i++) {
			float exact = nationalBudget * weighted[i] / weightedTotal;
			allocated[i] = Mathf.FloorToInt(exact);
			remainders[i] = exact - allocated[i];
			assigned += allocated[i];
		}
		foreach (int index in Enumerable.Range(0, count).OrderByDescending(index => remainders[index]).ThenBy(index => index)) {
			if (assigned >= nationalBudget) break;
			allocated[index]++;
			assigned++;
		}
		return allocated;
	}

	/// <summary>The weekly campaign's release-age taper, before the top-20 and momentum floors.</summary>
	internal static float GetReleaseAgePushFactor(int weeksSinceRelease) => weeksSinceRelease switch {
		0 or 1 => 1.0f,
		2 or 3 => 0.9f,
		4 or 5 => 0.6f,
		6 or 7 => 0.3f,
		_ => 0.1f
	};

	internal static System.Func<RecordRuntimeData, float, float, float> ExpiryProbe;
	internal static void UpdateLabelPushForChecks(RecordRuntimeData record, AILabel label) => UpdateLabelPush(record, label);

	private static void UpdateLabelPush(RecordRuntimeData record, AILabel label) {
		if (label == null) {
			record.currentLabelPush = 0.02f;
			record.knownActRadioPush = -1f;
			return;
		}
		
		// RadioPushSpread is a probe on this weekly radio push only; identity unless --radio-push-spread is named.
		// --label-blind-launch=promo: a live AI single's weekly push reads the reference campaign impact. Identity when off.
		float basePush = RadioPushSpread.Apply(ActEarnedCampaignImpact.Apply(
			LabelBlindLaunch.Impact(GetCampaignImpact(label), record, label), record.baseRecord?.recordId));
		// --major-newcomer-action-push: a Major's newcomer single is worked at the reference until it shows action. Identity when off.
		basePush = MajorNewcomerActionPush.Apply(basePush, record, label);
		// --record-campaign-spend: the record's own campaign; exactly 1 for any record launched without it.
		basePush *= RecordCampaignSpend.PushFactor(record);
		if (LabelReleaseProgramme.CapacityEnabled) basePush *= CompetitorManager.Instance?.ProgrammePushFactor(record) ?? 1f;

		float weekFactor = GetReleaseAgePushFactor(record.weeksSinceRelease);

		// LabelHoldCapacity is a probe on the top-20 hold only; IsOverflow is always false unless
		// --label-hold-capacity is named. An overflow record falls through to the momentum rule.
		if (record.currentPosition > 0 && record.currentPosition <= 20 && !LabelHoldCapacity.IsOverflow(record)) {
			weekFactor = Mathf.Max(weekFactor, 0.85f);
		} else if (record.momentum > 0.15f && record.weeksSinceRelease < 14) {
			weekFactor = Mathf.Max(weekFactor, 0.7f);
		}
		
		if (ExpiryProbe != null) basePush = ExpiryProbe(record, basePush, weekFactor);
		record.currentLabelPush = basePush * weekFactor;
		record.totalLabelInvestment += record.currentLabelPush;
		// Off unless --known-act-airplay is named: a hot act's charting single is played at a label-blind push.
		if (KnownActAirplay.Enabled) record.knownActRadioPush = FameGatekeepers.Applies(record.baseRecord)
			? -1f : KnownActAirplay.RadioPush(record, weekFactor);
	}
	
	// =======================================================================
	// AWARENESS
	// =======================================================================
	
	private static void UpdateAwareness(RecordRuntimeData record, float quality) {
		if (record.weeksSinceRelease <= 1 && record.awareness < 0.02f) {
			float initialAwareness = record.artistHeat * ARTIST_HEAT_AWARENESS_BONUS;
			initialAwareness += 0.04f;
			record.awareness = Mathf.Max(record.awareness, initialAwareness);
		}
		
		float radioGrowth = record.radioHeat * RADIO_AWARENESS_MULT;
		
		// QualityResponseProbe: identity unless --wom-quality-once is named.
		float womEffectiveness = QualityResponseProbe.WomEffectiveness(quality);
		float womGrowth = record.wordOfMouth * WORD_OF_MOUTH_MULT * womEffectiveness;
		
		float chartVisibility = 0f;
		if (record.currentPosition > 0) {
			if (record.currentPosition <= 5) chartVisibility = 0.12f;
			else if (record.currentPosition <= 10) chartVisibility = 0.08f;
			else if (record.currentPosition <= 20) chartVisibility = 0.05f;
			else if (record.currentPosition <= 40) chartVisibility = 0.025f;
			else {
				float normalizedRank = (101f - record.currentPosition) / 100f;
				chartVisibility = Mathf.Pow(normalizedRank, 3f) * 0.02f;
			}
			// Off unless --proven-act-chart-add is named: a proven act's single at 41-100 earns the add's visibility.
			chartVisibility = ProvenActChartAdd.Apply(record, chartVisibility);
		}
		
		float organicGrowth = BASE_AWARENESS_GROWTH * quality;
		float growthRoom = 1f - record.awareness;
		
		float totalGrowth = (radioGrowth + womGrowth + chartVisibility + organicGrowth) * growthRoom;
		record.awareness = Mathf.Clamp(record.awareness + totalGrowth, 0f, 1f);

		record.awareness = ApplyWeeklyAwarenessAgeDecay(record.awareness, record.weeksSinceRelease);
	}

	// Awareness is mutable stock, so the post-peak rate is applied once per
	// elapsed week. Raising the rate to the record's age and then applying that
	// increasingly large factor to last week's already-decayed stock produced a
	// triangular exponent: by age 18 the stock had received .95^55 instead of
	// .95^10. That erased the slow regional-to-national breakouts this system is
	// intended to model.
	internal static float ApplyWeeklyAwarenessAgeDecay(float awareness, int weeksSinceRelease) =>
		weeksSinceRelease > 8
			? Mathf.Max(0f, awareness) * AWARENESS_DECAY_RATE
			: Mathf.Max(0f, awareness);
	
	// =======================================================================
	// WORD OF MOUTH
	// =======================================================================
	
	private static void UpdateWordOfMouth(RecordRuntimeData record, float quality) {
		float qualityWOM = Mathf.Pow(quality, 2.2f) * 0.55f;
		
		float chartWOM = 0f;
		if (record.currentPosition > 0 && record.currentPosition <= 40) {
			chartWOM = (40f - record.currentPosition) / 40f * 0.35f;
		}
		
		float momentumFactor = record.momentum * 0.45f; 
		
		float targetWOM = Mathf.Max(0f, qualityWOM + chartWOM + momentumFactor);
		record.wordOfMouth = Mathf.Lerp(record.wordOfMouth, targetWOM, 0.22f);
	}
	
	// =======================================================================
	// SATURATION
	// =======================================================================
	
	public static void UpdateSaturation(RecordRuntimeData record, MarketRegion[] regions) {
		float weightedPenetration = 0f;
		float totalPotentialAudience = 0f;
		float quality = record.GetQuality();
		// Telemetry-only path, so it resolves its own year; GetBaseline clamps outside 1960-69.
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;

		foreach (var region in regions) {
			if (!record.regionalData.TryGetValue(region.regionId, out var regionalData)) continue;

			float potentialAudience = GetRegionalPotentialAudience(record, region, quality, year);
			float penetration = LocalPromotion.UnitsTotal(regionalData, LocalPromotion.FeedbackGroup.Audience) / Mathf.Max(1f, potentialAudience);
			weightedPenetration += penetration * potentialAudience;
			totalPotentialAudience += potentialAudience;
		}

		record.saturation = totalPotentialAudience > 0f
			? weightedPenetration / totalPotentialAudience
			: 0f;
	}

	private static float GetRegionalPotentialAudience(RecordRuntimeData record, MarketRegion region, float quality, int year) =>
		GetRegionalPotentialAudience(region, quality, GetGenreMarketReach(record.baseRecord.primaryGenre, year));

	private static float GetRegionalPotentialAudience(MarketRegion region, float quality, float genreReach) {
		float qualityAppeal = 0.3f + (quality * 0.7f);
		return BASE_POTENTIAL_AUDIENCE * qualityAppeal * genreReach * (region.EconomicPopulation / 50f);
	}
	
	// =======================================================================
	// MOMENTUM
	// =======================================================================
	
	private static void UpdateMomentum(RecordRuntimeData record) {
		float salesChange = 0f;
		// --organic-sales-clock: the change in the units the followers did not buy. Off: total units.
		int thisWeek = OrganicSalesClock.Enabled ? record.organicUnitsThisWeek : record.unitsThisWeek;
		int previousWeek = OrganicSalesClock.Enabled ? record.organicUnitsPreviousWeek : record.unitsPreviousWeek;

		if (previousWeek > 100) {
			salesChange = (float)(thisWeek - previousWeek) / previousWeek;
			salesChange = Mathf.Clamp(salesChange, -MOMENTUM_CLAMP, MOMENTUM_CLAMP);
		} else if (thisWeek > 500) {
			salesChange = 0.4f;
		} else if (thisWeek > 100) {
			salesChange = 0.2f;
		}
		
		float quality = record.GetQuality();
		float momentumFloor = MOMENTUM_QUALITY_FLOOR * (1.4f - quality);
		float targetMomentum = Mathf.Max(salesChange, momentumFloor);
		
		record.momentum = Mathf.Lerp(record.momentum, targetMomentum, MOMENTUM_SMOOTHING);
		
		if (record.momentum > record.peakMomentum) {
			record.peakMomentum = record.momentum;
		}
		
		if (record.momentum > 0.02f) {
			record.weeksPositive++;
			record.weeksNegative = 0;
		} else if (record.momentum < -0.02f) {
			record.weeksNegative++;
			record.weeksPositive = 0;
		}
	}
	
	// =======================================================================
	// CHART POINTS
	// =======================================================================
	
	// Changed List<MarketRegion> to MarketRegion[] to match ChartManager
	// The year is resolved here rather than threaded through the five call sites so the audit
	// telemetry that recomputes chart points can never disagree with the ranking that used them.
	public static float CalculateChartPoints(RecordRuntimeData record, MarketRegion[] regions) =>
		CalculateChartPoints(record, regions, TimeManager.Instance?.CurrentDate.year ?? AIRPLAY_ERA_START_YEAR);

	public static float CalculateChartPoints(RecordRuntimeData record, MarketRegion[] regions, int year) {
		// Off unless --chart-regional-action / --chart-regional-rank is named: national units exactly.
		float salesPoints = RegionalChartRank.SalesPoints(record, RegionalChartAction.SalesPoints(record, regions));

		float airplayPoints = 0f;
		foreach (var region in regions) {
			if (!record.regionalData.TryGetValue(region.regionId, out RegionalRecordData data)) continue;
			airplayPoints += RegionAirplayPoints(data, region);
		}

		// The published score, not the true one: surveySampleThisWeek is the week's panel draw, cached
		// on the record so this method stays a pure function of stored state and the audit telemetry
		// reproduces the ranking byte for byte.
		return (salesPoints + (airplayPoints * GetAirplayEraWeight(year))) * record.surveySampleThisWeek;
	}

	/// <summary>One region's airplay points before the era weight; 0 for a region without media.</summary>
	internal static float RegionAirplayPoints(RegionalRecordData data, MarketRegion region) {
		if (region.media == null) return 0f;
		// Convexity is there to separate a heavily rotated record from a lightly rotated one.
		// It must not also cube the genre's radio access. Acceptance already enters rotation
		// twice -- once through radioHeat, once through the regional radio opportunity -- so
		// raising the product to a power compounded a genre disadvantage to roughly the sixth
		// power. Measured at 1960 that moved the top three genres from 52.6% to 66.6% of the
		// chart and left Soul holding 0.9% of chart weeks against 5.8% of units. Access is
		// divided back out, the record's own rotation carries the exponent, and access is then
		// paid back linearly.
		float access = data.genreRadioOpportunityThisWeek > 0f ? data.genreRadioOpportunityThisWeek : 1f;
		// Big-5 handoff lead 2 (off unless --station-regional-support-panel-linear): the exponent takes the
		// rotation with no panel blend, and the panel is paid beside it, linearly.
		bool panelLinear = StationRegionalSupport.PanelLinear;
		float convexRadio = panelLinear ? Mathf.Max(0f, data.radioPlay - data.panelExcessRadio) : data.radioPlay;
		// AirplayRotationCeiling is a probe on this payout only; identity unless --airplay-rotation-ceiling is named.
		float ownRotation = AirplayRotationCeiling.Apply(convexRadio / access);
		float rotation = AIRPLAY_REFERENCE_PLAY *
			// TrajectoryShapeProbe: --airplay-convexity=K replaces the exponent; the authored value when off.
			Mathf.Pow(ownRotation / AIRPLAY_REFERENCE_PLAY, TrajectoryShapeProbe.Convexity(AIRPLAY_CONVEXITY)) * access;
		if (panelLinear) rotation += StationRegionalSupport.PanelLinearWeight * data.panelRadioPlay;
		return rotation * region.media.radioReach * region.EconomicPopulation *
			AIRPLAY_POINTS_PER_MILLION_REACHED;
	}

	/// <summary>
	/// How many of the panel's outlets report a record at all. A national smash is stocked and played
	/// nearly everywhere the survey reaches; a record scraping the hundred turns up in a handful of
	/// returns, which is why its published position was so much rougher than a hit's.
	/// </summary>
	internal static float GetSurveyReportingOutlets(float unitsThisWeek) =>
		SURVEY_PANEL_SIZE * Mathf.Clamp(unitsThisWeek / SURVEY_FULL_REPORT_UNITS,
			SURVEY_MIN_PANEL_SHARE, 1f);

	/// <summary>
	/// Relative sampling error on this week's published score. Standard error of a mean falls as
	/// 1/sqrt(n), so the panel's coarse three-grade returns are far noisier for a record only a few
	/// outlets carry.
	/// </summary>
	internal static float GetSurveySigma(float unitsThisWeek) =>
		Mathf.Min(SURVEY_MAX_SIGMA,
			TrajectoryShapeProbe.SurveyNoise(SURVEY_NOISE_SCALE) / Mathf.Sqrt(Mathf.Max(1f, GetSurveyReportingOutlets(unitsThisWeek))));

	/// <summary>
	/// One week's survey draw for one record: a lognormal multiplier with a mean of exactly 1, so the
	/// panel is unbiased and only its precision varies. Drawn once per record per week by
	/// ChartManager and cached on the record -- never call this from CalculateChartPoints, which the
	/// audit telemetry re-invokes and which must reproduce the ranking exactly.
	/// </summary>
	public static float DrawSurveySample(float unitsThisWeek, RecordRuntimeData record = null) {
		float sigma = GetSurveySigma(unitsThisWeek);
		if (sigma <= 0f) return 1f;
		// Box-Muller off the seeded global RNG, so the draw stays reproducible under --seed.
		float u1 = Mathf.Max(1e-7f, (float)GameRandom.RandRange(0.0, 1.0));
		float u2 = (float)GameRandom.RandRange(0.0, 1.0);
		float standardNormal = Mathf.Sqrt(-2f * Mathf.Log(u1)) * Mathf.Cos(Mathf.Tau * u2);
		// SurveyPanelPersistence: --survey-panel-persistence=ρ carries the record's panel error across weeks (AR(1),
		// same marginal sigma, same draw count); the fresh draw itself when off.
		standardNormal = SurveyPanelPersistence.Persist(record, standardNormal);
		// -sigma^2/2 keeps E[exp(X)] at 1, so noise reorders the chart without inflating it.
		return Mathf.Exp(standardNormal * sigma - sigma * sigma * 0.5f);
	}

	internal static float GetAirplayEraWeight(int year) {
		if (year <= AIRPLAY_ERA_START_YEAR) return AIRPLAY_ERA_WEIGHT_EARLY;
		if (year >= AIRPLAY_ERA_FULL_YEAR) return AIRPLAY_ERA_WEIGHT_LATE;
		float progress = (float)(year - AIRPLAY_ERA_START_YEAR) / (AIRPLAY_ERA_FULL_YEAR - AIRPLAY_ERA_START_YEAR);
		return Mathf.Lerp(AIRPLAY_ERA_WEIGHT_EARLY, AIRPLAY_ERA_WEIGHT_LATE, progress);
	}
	
	// =======================================================================
	// STUDIO QUALITY
	// =======================================================================
	
	public static float GetStudioQualityModifier(MarketRegion recordingRegion) {
		if (recordingRegion?.musicIndustry == null) {
			return 0.7f;
		}
		
		var infra = recordingRegion.musicIndustry;
		
		float modifier = 0.55f + (infra.studioQuality * 0.45f);
		float studioBonus = Mathf.Min(infra.recordingStudioCount * 0.015f, 0.15f);
		float signatureBonus = infra.hasSignatureSound ? 0.08f : 0f;
		float majorBonus = infra.hasMajorLabelPresence ? 0.05f : 0f;
		
		return Mathf.Clamp(modifier + studioBonus + signatureBonus + majorBonus, 0.5f, 1.15f);
	}
}

public readonly struct SingleDemandStages {
	public readonly float PotentialAudience, BaselineAwareness, EarnedDiscoveryExposure, AwareBuyers;
	public readonly float IntrinsicQualityFactor, AcceptanceFactor, FormatFactor, IntrinsicConversionRate;
	public SingleDemandStages(float potentialAudience, float baselineAwareness, float earnedDiscoveryExposure, float awareBuyers,
		float intrinsicQualityFactor, float acceptanceFactor, float formatFactor, float intrinsicConversionRate) {
		PotentialAudience = potentialAudience; BaselineAwareness = baselineAwareness; EarnedDiscoveryExposure = earnedDiscoveryExposure;
		AwareBuyers = awareBuyers; IntrinsicQualityFactor = intrinsicQualityFactor; AcceptanceFactor = acceptanceFactor;
		FormatFactor = formatFactor; IntrinsicConversionRate = intrinsicConversionRate;
	}
}
