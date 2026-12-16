# Station track record: a proven act's new single gets a hearing

Status: built behind `--station-track-record`. Screen 1 did not support enabling it by default.
The follow-up experiments below are opt-in. The latest tests demographic shifts in purchase response and peer talk.

## The problem

Established acts (2–3 prior Top 40s) rarely place a follow-up at #11–#40, and acts with three hits often never get a
fourth. On four seeds (control vs v1 contact, 1001–4004), 15 follow-ups by third-hit acts drew above the commercial-fit
kink and still stalled at #41–#100. Two of the 15 reached the Top 40 after the measurement window closed, which leaves
13 true stalls. They were compared with 45 above-kink follow-ups that made the Top 40.

What the traces show:

- **Stations had played these acts.** In a stalled single's first two weeks, 72% of the stations considering it had
  played the same act before, for a median of 19 weeks.
- **They don't recognise the act.** A station "knows" an act through a single fixed draw per act and station against
  the public's name-recognition share, about 30% here. Only 23% of those stations recognised the act. The station's own
  playlist history is never read: `--fame-station-memory` is not in the profile, and `StationRuntime.artistLoyalty` is
  declared but never written.
- **Recognition buys almost nothing.** A recognised act bids exactly the trial floor (`AuditionScore` returns
  `exp(logBar)`). It competes for two trial slots that are full 95% of the time, and these bids come in at about 24%
  of the winning bid. Of 274 such trials for stalled singles, 11 won a seat.
- **After launch, nothing reads the act.** The ranked playlist score has no act term, and a stalled single starts at 4%
  of the ranked cutoff. Converters start at 9% and cross the cutoff around week 5 as their sales grow.
- **Demand follows the chart.** From week 1 to week 6, stalls' buying rate grows ×4.1, which is the release ramp
  alone. Converters' grows ×10.5: the ramp (×3.6) times store and jukebox exposure from chart rank (×2.9).

Radio is a follower of sales. A three-hit act's new single gets the same hearing as a stranger's.

Evidence files in SimLogs: `followup-cohort-diagnostics-4seed-*`, `followup-stall-trace-*`, `followup-stall-meetings-*`,
`followup-stall-memory-rows.csv`.

## Historical basis

In the period, a Top 40 station set its playlist at a weekly music meeting. Inputs were local record-store and
one-stop reports, request lines and trade-paper picks. A new single by an artist the station had recently played as a
hit was commonly added on release, before any local sales existed. It stayed on long enough for the station's own
survey to show whether it was selling, and was dropped if it wasn't.

The trust was the station's own: what that artist's last records had done on that station. It was not the general
public's name recognition. These are general accounts of period practice, not measured rates. Check them against
sources before calibrating the parameters below.

## Design

Three parts: a per-station credit for each act, a track-record add that uses it, and a hold period, after which the
station's own sales decide.

### 1. Station credit for each act

Each regional station runtime keeps, per act, decayed tier-weighted weeks of rotation. This reuses `StationActMemory`,
which already stores this per act and record (High = 1, Mid = .5, Light = .2 per week, with a half-life).

- **Credit for an act at a station and week:** the sum over the act's *other* records of their decayed spin-weeks.
  This is `PriorSpins`.
- **Settle the memory every week when the switch is on,** independent of `--fame-station-memory`.
- **Weighting by tier is the "how high" part.** A record that sat 6 weeks at High and 6 at Mid gives credit 9. Eight
  weeks of Light filler gives 1.6.
- **Credit belongs to the act's id.** Carrying credit across band splits and fame-claim transfers is out of scope for
  version 1 (see open questions).

### 2. Track-record add

A candidate qualifies at a regional meeting when all of these hold:

- its release age is at most `MaxAddAge` (2), or this is the first week it becomes eligible in the region after
  arrival;
- it passes every existing rejection: format, not circulating, awaiting arrival, city not reached and cooldown.
  **Format still decides;**
- it isn't already seated, and this station has never dropped it;
- the act's credit at this station is at least `MinCredit`.

A qualifying candidate is added with probability `P = 1 − 0.5^(credit / HalfCredit)`. The draw is keyed on station and
record (Philox), so it consumes no shared random numbers and each new single gets its own decision. With the defaults,
an act whose last hit sat 9 credit-weeks on the station is added with P ≈ 0.88. An act with 2 credit-weeks gets
P ≈ 0.37.

**Seat.** The add takes a Light seat with source `track-record`. Up to `TrackRecordSlots` (2) are taken from Light
before the ranked fill, the way advocacy seats are. Slots that aren't used go back to the ranked fill, so playlist size
is unchanged. When more candidates qualify than there are slots, the highest credit wins, then record id.

These seats sit outside the two trial pick slots. Name trials and listener requests are unchanged. A record seated
through the track-record route is an incumbent, so it never also bids for a name trial.

### 3. Hold, then the station's own evidence

**Hold.** A `track-record` seat is protected for `HoldWeeks` (3) from its add week. `Resolve` re-seats it at Light
before the ranked fill, as it does a continuing trial. The start week is stored in a new `StationRuntime`
dictionary next to `trialStartedWeek`, and it must ride the continuation checkpoint, which already carries
`ShadowRuntimes`.

**After the hold.** The record is an ordinary Light incumbent with tier inertia. Its ranked score reads the station's
regional sales through `StationRegionalSupport`, like any other record. If it places within the station's seats, it
stays (logged as `track-record-graduated`). If not, it's dropped as regular rotation: the 4-week cooldown starts and a
later re-add remains possible.

**Why three weeks.** Converters' ranked scores reach 47% of the cutoff by week 3 and 86% by week 4. A 3-week hold ends
about when an organic hit crosses, so a single that gets airplay but no sales response drops on schedule.

### What stays the same

- **The commercial-fit draw still decides how far a record goes.** The route provides some airplay, not a hit.
- **No multiplicative loyalty term.** A ×1.3 boost on a score at 4% of the cutoff does nothing. `artistLoyalty` stays
  unused; delete it separately if wanted.
- **`--fame-station-memory`** (station memory raising the name-recognition chance) is not combined with this route in
  the first screen.
- **The player's acts get the same treatment.** Player-facing text ("WKBW added it on release") is later work.

## Parameters (provisional)

| Name | Default | Meaning |
|---|---:|---|
| `HalfLifeWeeks` | 26 | Decay of station credit; a hit from a year ago counts about a quarter |
| `MinCredit` | 2.0 | Lowest credit that qualifies (about 4 weeks at High, or 10 at Light) |
| `HalfCredit` | 3.0 | Credit giving a 50% add probability |
| `TrackRecordSlots` | 2 | Most track-record adds per station meeting |
| `HoldWeeks` | 3 | Protected weeks before the station's sales decide |
| `MaxAddAge` | 2 | Release age limit for an add (or the first eligible week after regional arrival) |
| Add tier | Light | A Mid add for very high credit is a later option |

## Telemetry

- **Seat source `track-record`** in `gatekeeper-seats`, and `track-record-graduated` when the record holds its seat
  after the hold.
- **New candidate fields** in the station-decisions capture: `TrackCredit`, `TrackEligible`, `TrackAdded`.
- **A log line per run:** `STATION_TRACK_RECORD adds=… held=… graduated=… dropped=… medianCredit=…`.
- **`station-track-record.csv`**, one row per add: week, station, region, record, act, credit, add age, outcome at
  hold end, and ranked score against the cutoff at hold end.

## Screen plan

Short runs first.

0. **Off must be byte-identical.** Compare chart output with `followup-stall-meetings-control-requests-1001`.
1. **One seed, 105 weeks** (1001, control plus the switch). Mechanism ledger:
   - adds per week;
   - share of launches by 2–3-hit acts that get at least one add, and how many stations add them;
   - hold survival rate;
   - peak band of follow-ups with five or more adds.
2. **Four seeds against the existing control runs.** Rerun Tables A and B and the draw-adjusted fourth-hit check using
   `followup-cohort-diagnostics-4seed.py`.

**Success:**
- launches by 2–3-hit acts: #11–#40 rate up at least 2 points on four seeds;
- the Top 10 share of their Top 40s moves toward history's 30–35% (sim is now 41–51%);
- draw-adjusted fourth-hit rate no lower than control.

**Guards:**
- new acts' Top 40 and Top 10 share, which falls if they lose Light seats;
- known acts' debut rank and weeks to peak against history (debut about #85, peak at about 4 weeks);
- the second-record stall (history: 33% of entries by one-hit acts reach the Top 40, against 42% for new acts). This
  route would weaken that stall if one-hit acts clear `MinCredit`;
- Hot 100 slot-weeks and turnover.

## Risks

- **Seat displacement.** Every add takes a Light seat from someone, so new acts may lose airplay.
- **Rich get richer.** Credit feeds more credit. The half-life limits it, and a failed add contributes only 3 Light
  weeks, 0.6 credit.
- **Veterans in decline keep getting adds.** That is probably historically right, but watch the weeks-on-chart of
  late-career acts.

## Open questions

- Should credit follow an act across a band split or a fame-claim transfer?
- Should a national trade-paper pick add to a station's credit for acts it hasn't played?
- **Genre drift limits this route.** Where the follow-up's genre differs from the act's last hit, 30% of the stations
  that had played the act reject it on format, against 2.5% when the genre matches. That is a separate fix, in the
  project genre roll.

## Screen 1 results (seed 1001, 105 weeks)

Built behind `--station-track-record` (`Systems/Radio/StationTrackRecord.cs`; meeting wiring in
`StationNetwork.Playlist.cs`; seats in `PlaylistMeeting.Resolve`). Parameters as in the table above. Credit uses its
own `StationRuntime.trackMemory`, settled every regional meeting, so it does not interact with
`--fame-station-memory`. The decision state per station and record (`trackRecordWeek`: add week, declined, or
held back before arrival) is a `StationRuntime` field, so it rides `ShadowRuntimes` in the continuation checkpoint.
A held or added record that ranks into the sheet on its own takes a ranked seat. Its reserved Light seat then
returns to the ranked fill.

Runs: `followup-track-record-off-requests-1001` and `followup-track-record-on-requests-1001`, both with the
requests arm, `--fame-gatekeeper-audit`, and the four follow-up flags. Analysis is in
`SimLogs/station-track-record-screen1.py`, with outputs `station-track-record-screen1-*.csv`.

**Step 0.** With the switch off, `records.csv.gz` is byte-identical to `followup-stall-meetings-control-requests-1001`
(MD5 `fdd42fbf…`).

**Step 1: the mechanism works, and it sends the hits the wrong way.**

Log line: `STATION_TRACK_RECORD adds=9694 held=9324 graduated=965 dropped=8359 medianCredit=5.167`.

| Ledger | Value |
|---|---|
| Adds per week | 92 (109 in weeks 53–104), across 77 regional stations |
| Track-record share of Light seat-weeks, weeks 53–104 | 23% (12% of all seats) |
| Launches by 2–3-hit acts with at least one add | 154 of 166 (93%) |
| Stations adding such a launch | median 12 (mean 12.5) |
| Hold survival (seat kept through the hold) | 99.9% |
| Graduated at hold end | 10% |
| Ranked score at hold end ÷ Light cutoff | median 0.022 for dropped adds, 2.0 for graduated adds |
| Adds by prior Top 40 count (0 / 1 / 2 / 3 / 4+) | 350 / 4205 / 1361 / 564 / 416 |
| Launches with 5 or more adds | 450, of which 308 are by one-hit acts |
| Peak band of those 450 | Uncharted 165, #41–#100 218, #11–#40 30, #1–#10 37 |

Headline cohorts. Launches are in weeks 2–79, the peak is the best position within 26 weeks, and "prior" counts the
act's Top 40 entries before launch.

| Cohort | Arm | Launches | #11–#40 rate | Top 10 rate | Top 40 rate | Top 10 share of Top 40s |
|---|---|---:|---:|---:|---:|---:|
| 2–3 prior Top 40s | Control | 152 | 11.2% | 12.5% | 23.7% | 53% |
| 2–3 prior Top 40s | Track record | 166 | 6.6% | 14.5% | 21.1% | 69% |
| 1 prior Top 40 | Control | 677 | 6.1% | 4.9% | 10.9% | 45% |
| 1 prior Top 40 | Track record | 680 | 5.0% | 5.4% | 10.4% | 52% |
| New act, first single (guard) | Control | 2664 | 2.9% | 2.6% | 5.5% | 48% |
| New act, first single (guard) | Track record | 2656 | 2.8% | 2.5% | 5.3% | 47% |

How to read it:

- **The add fires as designed but buys no sales.** Almost every proven act's single is added at about 12 stations
  and kept for three weeks. At hold end the median dropped add scores 2% of the Light cutoff, which is lower than
  the stalls' 4% at launch in the diagnosis. Three weeks of Light rotation at a dozen stations does not move
  regional sales enough for the ranked score to notice. 90% of adds are dropped on schedule.
- **The headline moves the wrong way on this seed.** The #11–#40 rate for 2–3-hit launches falls from 11.2% to 6.6%
  (17 to 11 launches), and the Top 10 share of their Top 40s rises from 53% to 69%. History's target is 30–35%. One
  seed with these counts cannot separate this from noise; the paired-seed noise note puts single-seed Top 10 shares
  at ±several points. Still, there is no sign of the intended shift into #11–#40. The adds go to everyone, and the
  draw still decides which records become hits. The ones that would have stalled still stall.
- **The route is dominated by one-hit acts.** 43% of adds, and 308 of the 450 launches with five or more adds, are
  by acts with exactly one prior Top 40. The second-record stall guard holds anyway: their Top 40 rate is 10.4%
  against 10.9%. But `MinCredit = 2` is cleared by one hit's run, so it does not separate proven acts from
  one-hit acts.
- **Guards.** New acts' first-single Top 40 rate is 5.3% against 5.5%, and their Top 10 rate 2.5% against 2.6%, flat
  despite 23% of Light seat-weeks going to holds. Hot 100 slot-weeks are full in both arms. Debut rank, weeks to
  peak and turnover were not checked in this screen.

**Not run:** step 2 (four seeds). On this seed the mechanism does not deliver the intended effect. Before spending
four seeds, the design probably needs either a stronger add (Mid tier for high credit, or a hold long enough to
cover the converters' ~5-week crossing) or a credit bar that one-hit acts don't clear (for example `MinCredit` ≈ 6,
or credit counted only from records that reached High). Any of these is a parameter change on the built switch.

### Why the adds did not convert (follow-up to Screen 1)

The radio side did its job: the add reached the right records. The sales response downstream is what ignores the
act. These are the 2–3-prior launches on seed 1001, split by the record's commercial-fit draw against the kink
(z ≥ 1.036).

| | Control, below kink | Control, above kink | Track record, below kink | Track record, above kink |
|---|---:|---:|---:|---:|
| Launches | 123 | 29 | 142 | 24 |
| Top 10 / #11–#40 | 5 / 7 | 14 / 10 | 6 / 8 | 18 / 3 |
| Listener panel, age 3 (median) | .007 | .039 | .035 | .060 |
| Conversion rate, age 3 | .0015 | .030 | .0016 | .038 |
| Raw demand, age 4 | 7.3k | 93k | 7.7k | 173k |
| Cleared units, age 4 | 0.9k | 8.8k | 0.9k | 18.3k |

- **Airplay multiplies a conversion rate that the draw sets.** Contact and familiarity (`LocalRadioConsumptionProbe`)
  scale demand, and the broad public's conversion carries the national fit factor. Below the kink, conversion is
  1/10 to 1/40 of a connected record's. Five times the airplay bought 6–14% more raw demand and no more
  cleared units. Above the kink, it nearly doubled demand and made bigger Top 10s.
- **The draw ignores the act in this screen.** `--fan-attachment` (and `--single-fit-no-chart-clock`) zero
  `--single-commercial-fit-act-record-weight=2`. That flag is the profile's move of the kink by the act's Top 40
  recency (a fresh hitmaker connects about 83% of the time). `--single-commercial-fit-act-share` is not on. So a
  three-hit act's single connects at the same 15% as a stranger's. 81% of 2–3-hit follow-ups sit below the kink in
  control.
- **The act's following alone can't reach #11–#40.** Over six weeks, a stalled follow-up (#41–#100, below kink)
  clears about 13k units, 9k of them to fans. The non-fan public adds about 9k raw demand, against about 300k for a
  follow-up that reached #11–#40. A #11–#40 follow-up clears about 55k. The middle band needs the general public to
  respond partly to the act's name. The model's broad public responds only to the song draw.
- **Secondary:** station playlists are 8.5% of a region's `radioPlay`, which feeds awareness and chart airplay points
  (`--station-regional-support-panel-weight=0.085`, raised to the 5th power for points). The other 91.5% is the
  heat formula, where the act's term is 0.12 × current artist heat, and the build ramp ignores the act. So even an
  every-station add earns a known act almost no chart airplay credit at debut.

## Name-recognition floor and heard-knows (2026-12-08)

### What history asks for

Hot 100 entries 1961–64 by the act's prior Top 40s (`SimLogs/name-recognition-floor-screen.py`). Seed-1001
control is entries debuting in weeks 1–79.

| Entries | History Top 40 / #11–#40 / Top 10 | Control | History weeks on chart / to peak | Control |
|---|---|---|---|---|
| New act (no prior Top 40) | 42.1 / 23.5 / 18.6 | 39.8 / 21.9 / 17.9 | 8 / 5 | 7 / 4 |
| Prior Top 40 ≤13 weeks before | 51.9 / 35.7 / 16.2 | 25.7 / 16.0 / 9.7 | 7 / 5 | 3 / 1 |
| Prior Top 40 14–26 weeks before | 42.1 / 28.4 / 13.8 | 20.5 / 9.0 / 11.5 | 7 / 4 | 2.5 / 1 |
| Prior Top 40 27+ weeks before | 26.4 / 18.7 / 7.7 | 27.7 / 16.8 / 10.9 | 6 / 4 | 3 / 1 |

New acts and cold acts already match history. The whole gap is the **current** act, and most of it is in #11–#40.
That is the "toss the new Beatles single on" effect, and it fades within about half a year. A second gap is shape:
known acts' records run 3 weeks and peak a week after debut, against 6–7 and 4–5. They are fan-front-loaded.

### Name-recognition floor (`--name-recognition-floor[=MAX[,HEARD_HALF]]`)

- **The heard memory.** Each region keeps a decaying memory of how much of the act it has heard. It is built from
  the act's singles' regional `radioPlay`, with half-life 13 weeks (`SimulatedArtist.heardAirplay`). Currency is
  `1 − 0.5^(heard / 1.5)`.
- **The floor.** At launch a single captures, per region, `MAX × currency × (.5 + .5 × continuity)`. This is a
  share of the connected response. It is applied to the knows-only and likes rungs for draws below the connection
  threshold (`SingleCommercialFit.AudienceResponse`). Connected draws, strangers and fans are unchanged.
- **No chart dates.** By the 2026-12-03 direction, "current" is what the region heard, not weeks since a Top 40.
- **Off is byte-identical** (`followup-name-floor-off`).

Result on seed 1001: **inert**. Current acts' entries reached the Top 40 at 25.7% at MAX .5 and 25.0% at MAX 1.0,
against 25.7% in control. Even with everyone who knows the act responding as if the record had connected, nothing
moved. The pool is too small.

### Why the pool is too small: the Knows rung is written by chart milestones

`AudienceLedger` sets Knows = `publicRecognition` × reach × regional shape. `publicRecognition` is written only by
milestone deposits:
- chart entry .007, Top 40 .022, Top 10 .045, #1 .085, each with diminishing returns;
- a run-complete credit of up to .07;
- TV and landmark gains.

It then decays with a 5.3-year half-life. Measured at launch (seed 1001):

| Act's best prior record | Recognition | Share who know the name |
|---|---|---|
| #1 | .25 | .29 |
| #2–#10 | .13 | .14 |
| #11–#40 | .06 | .06 |

| Weeks since the act's last Top 40 | Knows share (median, region rows) |
|---|---|
| ≤13 | .083 |
| 14–26 | .124 |
| 27–52 | .120 |
| >52 | .089 |

After ten weeks of a #20 record on every pop station, 6% of buyers know the act's name. After a #1, 29% do. The
hottest acts are the least known, because new hitmakers have had one or two small deposits while opening veterans
carry replayed pre-1960 stock. That is backwards. It is Part 5's principle 4 ("fame is earned from encounters") not
yet built: chart milestones stand in for the people who heard the records, and they stand in at a fraction of the
size.

### Heard-knows (`--heard-knows[=L]`)

This is a first encounter writer for the Knows rung (`GenreRollAndFameHandoff.md` Part 5 E, "heard → knows the name").

- **Learning.** Each week, in each region, a share `1 − exp(−L × rotation)` of the people who don't yet know the act
  learn its name. Rotation is the regional `radioPlay` of each of the act's singles.
- **Forgetting.** The learned share fades at the recognition stock's rate (half-life 277 weeks).
- **What the ledger reads.** Knows reads the larger of this and the milestone recognition, per cell (uniform over a
  region's cells). Opening careers' replayed pre-1960 stock still counts.
- **What it reaches.** The ledger feeds only the launch capture for behaviour. So the change reaches exactly the fame
  channels: knows-only heads, the stranger familiarity shift, noticing, stations' name trials and the name floor.
  `publicRecognition` itself, which feeds TV bookers, band life and fame claims, is untouched in this screen.
- **Calibration (provisional, L = .4).** About 40–50% of a region should know the name after a #11–#40 run, and most
  of it after a #1. These are assumptions to check, not measured shares. The behavioural check is the current-act
  rows of the history table, plus the guards: new acts unchanged, cold acts unchanged, one-hit acts' second records
  below new acts', and the Top 10 share of Top 40s toward 30–35%.
- **Not in v1:** buyers learning the name from the label (units are small next to radio), TV and press as writers,
  per-cell radio listening by format, and retiring the milestone gains (Part 5 retires them in the same step; this
  screen keeps both and takes the larger).

### Heard-knows results (seed 1001, 105 weeks)

Runs:
- `followup-heard-knows-off`: off arm; `records.csv.gz` is byte-identical to control.
- `followup-heard-knows-40`: L = .4, with the floor at a heard half-credit of 1000. That logs the launch rows but
  leaves the floor at about .001, so this arm is effectively heard-knows alone.
- `followup-heard-knows-40-floor-50`: L = .4 with the .5 floor.

Share of buyers who know the name at launch (median, region rows):

| Prior Top 40s | Milestones only | Heard-knows L = .4 |
|---|---|---|
| 1 | .09 | .47 |
| 2–3 | .21 | .72 |
| 4+ | .32 | .88 |

Hot 100 entries (debut weeks 1–79):

| Entries | History | Control | Heard-knows | Heard-knows + floor .5 |
|---|---|---|---|---|
| Last Top 40 ≤13 wk: Top 40 % (#11–#40 / Top 10) | 51.9 (35.7 / 16.2) | 25.7 (16.0 / 9.7) | 26.8 (15.7 / 11.0) | 32.7 (16.3 / 16.3) |
| ≤13 wk: weeks on chart / weeks to peak | 7 / 5 | 3 / 1 | 5 / 2 | 6 / 4 |
| Last Top 40 27+ wk: Top 40 % | 26.4 | 27.7 | 27.3 | 19.3 |
| 1 prior: Top 40 % / weeks on chart / to peak | 33.6 / 6 / 4 | 25.1 / 3 / 1 | 31.7 / 5 / 3 | 29.2 / 5 / 2.5 |
| New acts: Top 40 % | 42.1 | 39.8 | 39.9 | 40.9 |

What it shows:
- **Knowing more is necessary.** With heard-knows, current acts' records run longer and peak later, much closer to
  history's shape. The broader knowing public (the stranger familiarity shift and the knows-only rung) carries them
  past the fans' front-loaded week. One-hit acts' entries reach the Top 40 at 31.7%, close to history's 33.6% and
  still below new acts', so the second-record stall is kept.
- **It is not sufficient.** Current acts' Top 40 rate reaches 32.7% with the floor, against 51.9%. The #11–#40 band is
  unchanged at 16%. Below-median draws (z < 0, about 45% of known acts' singles) still never reach the Top 40, in
  any arm.
- **One seed.** A hot-act row has n ≈ 130–150, so ±4 points. The cold-act drop with the floor (27.7 → 19.3) needs a
  second seed before it is read as displacement.
- **Calibration is rough.** L = .4 is uniform over a region's cells. The 47–88% shares are region-wide, so a 60-year-old
  MOR listener learns a Top 40 act's name as fast as a teenager. That is the next fix.

## Design for review: fame from per-cell exposure

Author direction (2026-12-08): fame comes from where a record is heard. A #1 is on every station, every jukebox and
every store display, and in every teen's conversation. It is not a points deposit. Local live acts become known the
same way without a chart. This is Part 5 B and E (`GenreRollAndFameHandoff.md`), built on the ledger's cells
(region × taste segment × birth cohort, people from `BuyerPopulationCells1960.csv`). It replaces the region-level
`--heard-knows` above. The milestone deposits retire in the same step for the Knows rung.

**The cells are demographic, not taste segments.** Exposure is computed on region × cohort × sex × race × urban,
the cells `BuyerPopulationCells1960.csv` already holds. Each such cell holds a listening preference over the taste
segments; the segment is an output of who the people are, not the cell itself. Results are then rolled up to the
ledger's region × segment × cohort view. The reason is in "Historical gaps" below: in 1960 who heard what depended on
race, sex, town or country and time of day more than on taste. Keying on segments also counts youth twice, since the
`Youth` segment and the young cohorts overlap.

**Exposure per cell per week**, for each of the act's live records:

| Channel | Source today | Cell exposure |
|---|---|---|
| Radio | Station roster per region: format, effective reach, weekly tier per record (`StationRuntime.playlist`). The segment→format membership is `StationNetwork.FormatWeightsFromSegments`; multiply it forward, don't invert it (answer 4). | Σ over the region's stations of the cell's listening share of that format × the cell's hours in each time of day (answer 1) × the station's reach share × spin weight (High 1, Mid .5, Light .2). The tail formula's rotation (91.5% of `radioPlay`) stands in for unsampled stations at its regional level, by the same weights. At night, out-of-region clear channels join (answer 6). |
| Stores and jukeboxes | `GetChartExposureWeight(position)` (rack, jukebox, listening booth); `FanCohorts.Buying(age)` | Chart exposure × the cohort's shopping and going-out rate. Jukeboxes weight the youth and urban share. |
| Peers | none | Within a region and cohort: people who heard the record in the last few weeks tell those who didn't, in proportion to the share who heard it and its current heat (rising rotation). Talk fades with the buzz, not with knowing the name, so an old hit stops spreading. Rule and rates in answer 2. |
| Live | Local scene rooms: arrivals per show by city (`LocalSceneRoomService`) | The room's heads in its region's young cohorts learn the name. A share like the act, and some of their friends hear about it. Replaces the 2e-6 national deposit. |
| Television | Media atmosphere programmes with audience reach (`MediaAtmosphereService`) | A programme's audience by cohort (Bandstand → teens, Sullivan → families) learns the name with the face; no record required. |

**Learning.** Hearing becomes knowing the name with an identifiability factor:
- higher for a back-announced Top 40 rotation, a TV face, a distinctive voice, or several records heard;
- lower for a novelty or an instrumental.

So a song heard many times by people who never learn the name is a hit for the song, not the act. That is the
second-record stall, from mechanism. Hearing and liking (the response draw for that cell) also writes the Likes rung.

**Forgetting.** The share who know the name fades with absence, by cohort (youth faster). Talk fades within weeks
(buzz half-life 2–3 weeks). Currency, the cell's recent hearing and liking of the act, has a half-life of about 13
weeks and drives the mid-chart pull that replaces the name floor (answer 3).

### Historical gaps to build in (review, 2026-12-08)

These are general accounts of period practice, not measured rates. Check each against the sources listed at the end
before calibrating. Gaps 1–3 change the model's structure and go in from the start; most of the emergent behaviour
comes from them. The channels in gap 4 can be added one at a time afterwards.

**1. Race, sex and town or country decided listening.** The demographic cells above carry these, and each one matters:
- **Race:** what was on the dial differed, and so did who appeared on local TV and played local venues.
- **Sex:** teen girls drove teen-idol fame, fan magazines and fan clubs. Boys leaned to instrumentals, guitar and car
  records.
- **Urban/rural:** rural listeners had fewer stations, more country and more jukeboxes in bars and diners.

What should come out of the mechanism rather than be tuned in: crossover (white teens hearing R&B), teen idols known
by girls and not boys, and rural country fame without a pop chart record.

**2. Time of day, and night radio crosses regions.**
- **TV had the evening by 1960.** Radio was daytime, car and transistor listening: housewives in the daytime (MOR and
  full-service), teens after school and late at night, men at drive time. A record reaches whoever listens at the
  hours it plays.
- **Clear-channel stations carried far after dark.** 50 kW stations reached across many states at night. WLAC's
  night R&B shows reached Southern white teens; WLS, WABC and WKBW carried far too. `RadioStation.clearChannel`
  exists but radio exposure here stays inside the region.
- **Many small AM stations were licensed for daytime only,** including many small-town and Black-format stations.
  Their listeners tuned to distant stations at night.

Build: a small grid of time of day × listening hours per cell, plus a night pass in which clear-channel stations
expose cells in other regions. This is how a one-city R&B record reached teens hundreds of miles away. Hours by
time of day are in answer 1, the night pass in answer 6.

**3. Heavy and light listeners within a cell, and counted plays.** `1 − exp(−L × rotation)` gives a cell one smooth
average. A heavy listener heard a High-rotation record several times a day; a light listener almost never did.
Split each cell into heavy and light listener shares and count plays heard as hours × plays per hour of the record's
tier. Name learning then saturates among heavy listeners and stays near zero for light ones. A cell's exposures are
also correlated across channels: the heavy listener is the one in the record store and at the dance show. Answer 5
settles this as three tiers with one split for every channel.

**4. Channels missing from the table.**

| Channel | What it reached | Teaches |
|---|---|---|
| Printed station surveys | The weekly Top 40 sheet, handed out in record stores and sometimes printed in local papers; read mostly by teens in the station's region | The name in print, tied to the station's own ranking |
| Local TV dance shows | Most markets had a Bandstand-style local show with acts lip-syncing; young cohorts in the region; many were segregated | Face and name, regionally, separate from network TV |
| Record hops | A DJ ran a dance and brought an act to lip-sync; very local, young cohorts | Radio and a live appearance together |
| Jukeboxes stocked by operators | Route operators bought through one-stops by venue: bars favoured adults, country and R&B; soda fountains favoured teens. Plays are chosen by the listeners, so a jukebox reinforces what its audience already likes | The song; the name weakly |
| Touring circuits by audience | Package tours (Caravan of Stars) through many cities quickly; the chitlin' circuit (Apollo, Regal, Howard) for Black audiences; the Opry, the Hayride and barn dances for country, partly heard over clear-channel radio | Face and name for the room and its friends |
| Fan magazines | *16* and the teen magazines; mostly girls, national | Name and face with no record playing |
| The household | One TV (Ed Sullivan) and often one radio per family; younger children learning names from older siblings | The one exposure that crosses cohorts |

The table above replaces the chart-rank-only jukebox weight (`GetChartExposureWeight`) for the jukebox share of
exposure, and widens Live beyond local scene rooms.

**5. Identifiability depends on more than the record.**
- **Back-announcing varied by station.** Personality DJs named acts; tight Top 40 formats talked less, more so later
  in the decade.
- **Faceless studio groups and soundalike names** are harder to learn.
- **Cover versions.** A song could be a hit for a different act than the one that cut it first. This is the clearest
  case of the song being known while the act isn't.
- **Sleeves without photos.** Some labels kept Black acts' photos off sleeves for some markets. This is a hypothesis
  to source, not a fact yet.

**6. Talk stays inside groups.** Peer talk spread within a school, not a region: dense in cities, and in the South
separated by race, since schools were segregated. Adults talked about pop records little. Talk rates depend on
cohort, urban density and race, not one rate per region and cohort. Rates are in answer 2.

**7. Change over the decade,** as yearly keyframes like `RadioEra.FormatEraShare`:
- **Transistor radios:** cheap sets let teens listen privately, so youth listening hours rise through the decade.
- **Car radios** spread too.
- **Payola, 1959–60:** after the hearings, playlist control moved from DJs to program directors. This links to
  `BaseAutonomyForFormat`.
- **Seasons:** school out in summer means more radio, beach and car listening, and less school talk.

**Sources to find before calibrating:**
- listening by age, sex and race: Pulse local ratings (split by age), Nielsen Radio Index, Radio Advertising Bureau
  fact books;
- the teen market: Eugene Gilbert's Gilbert Youth Research, Seventeen's reader surveys;
- stations: Broadcasting Yearbook for power, daytime-only licences and formats;
- jukeboxes: Billboard's coin-machine section and the Music Operators of America;
- Sponsor magazine's annual "Radio Basics" and Negro-market issues, 1959–64 (archived at WorldRadioHistory.com):
  hours by time of day, sex and age, and Black radio hours;
- *The Radio Annual and Television Year Book*, 1960–64 (Internet Archive): RAB and Nielsen monthly and car radio
  baselines;
- ARMS (All-Radio Methodology Study, 1966) and RADAR (from 1967): the first national person-level radio data that
  counted transistor and car listening;
- Alfred Politz, *Study of New York Radio* (1966): listening by quintile;
- James Coleman, *The Adolescent Society* (1961): high-school peer networks;
- FCC and NARBA skywave contours and night patterns, by station (Broadcasting Yearbook).

**Outputs to check against history:**
- the tables above (current vs cold acts, #11–#40, weeks on chart and to peak, Top 10 share of Top 40s);
- the second-record stall;
- known-act debut rank;
- local acts with no chart record known in their home region;
- name knowledge by age: teens far above adults for Top 40 acts, the reverse for MOR acts;
- R&B-to-pop crossover timing;
- a hit starting in one city and spreading, including by night radio to other regions;
- teen idols known mostly by girls;
- Black-audience hits known in Black cells before white cells;
- rural country acts known with no pop chart record.

### Answers to the open questions (outside review, 2026-12-08)

An outside review (Gemini) answered the six open questions this section had. The author adopted the answers. The
figures are as the reviewer gave them and are not yet checked against the sources named. **Review notes** mark where
this doc corrects or qualifies them.

#### 1. Listening hours by age, sex, race and time of day

**What the period record gives:**
- **Household baselines, 1960–61** (*Radio Annual and Television Year Book*, citing RAB and Nielsen): in-home radio
  ran 1 hr 44 min to 1 hr 50 min per home per day, from 1 hr 33 min in August to 1 hr 59 min in March. Car radio
  averaged 56 minutes a day (6 hr 34 min a week) in 1961.
- **Household meters understate youth.** The 1963 House subcommittee hearings on ratings found that Nielsen's
  Audimeters were wired to plug-in home sets and missed transistor and car listening, which is where teen listening
  grew. Transistor radio sales went from 5.5M in 1962 to 10M in 1963.
- **Teenagers.** A 1960 survey reported in Billboard put the average teenage girl at 2 hr 13 min of radio a day,
  plus 2 hr 12 min playing records. By 1963–64 teens averaged about 3 hours, girls slightly ahead of boys on music
  radio. In the school year, teen listening is after school (3–7 PM) and in the evening (7 PM–midnight). In summer it
  shifts: Arbitron seasonal indices put teen midday listening (10 AM–3 PM) at 177% of the annual average in
  July–September, against 67–78% in the school year.
- **Adults.** Daytime in-home radio belonged to housewives (1958 Pulse/Blair studies: home reach flat at 51–54%
  across 6 AM–noon and noon–6 PM). Men concentrated in morning and afternoon drive time and the car.
- **Black listeners listened more.** With little Black-oriented TV and strong ties to Black-appeal stations, usage
  ran well above the white average: a 1968 Pittsburgh study cited in Walsh (2001) found 5.5 hours a day per Black
  household. Sponsor reported in 1960 that Black-appeal stations averaged only 16 hours a day on the air, many of
  them daytimers, which pushed night listening to clear-channel stations like WLAC.

**Provisional 1960 table:** hours a day per person, and how those hours split by time of day.

| Group | Hours/day, 1960 | Morning 6–10a | Midday 10a–3p | Afternoon 3–7p | Evening/night 7p–12a |
|---|---:|---:|---:|---:|---:|
| Teen girls (12–19) | 2.3 (3.0 by 1964) | 15% | 10% (30% Jul–Aug) | 40% | 35% |
| Teen boys (12–19) | 1.9 (2.6 by 1964) | 15% | 10% (25% Jul–Aug) | 35% | 40% |
| Adult women (20–49) | 2.4 | 30% | 40% | 20% | 10% |
| Adult men (20–49) | 1.8 | 40% | 15% | 35% | 10% |
| Older adults (50+) | 1.5 | 35% | 35% | 20% | 10% |
| Black cells | × 1.35–1.5 | more daytime and late night, less evening lost to TV | | | |

In summer the teen shares renormalise around the larger midday share.

**Check, not input:** teens were about 11–13% of the 1960 population. With this table they should hold roughly
15–20% of all radio hours but 45–60% of Top 40 hours, because adult hours spread over MOR, full-service, country, news
and classical. That fits teens buying about 54% of pop singles.

**Mapping to cells.** Rows apply by age in the current year, so a `FanCohorts` birth band moves down the table as it
ages: in 1960 the 1941–45 band is 15–19, and by 1965 it is 20–24. Under-12s are not in the table; they hear through
the household (gap 4). Teen hours rise to the 1964 values by keyframe (gap 7).

**Review notes.** The Arbitron seasonal indices and the Pittsburgh figure are mid- to late-decade data applied to
1960. The Black multiplier comes from household hours, not per-person hours. Check both before calibrating.

#### 2. Peer contact rates

**Local spread, not cross-region spread.** A regional breakout took 3–5 weeks to reach the Hot 100 and 7–10 weeks to
peak. The reviewer's examples, dates to verify: "Louie Louie", Boston breakout 19 Oct 1963, Hot 100 2 Nov, Top 10
7 Dec; "For What It's Worth", released 10 Dec 1966, LA breakout 14 Jan 1967, #7 on 25 Mar. That spread came from
trade breakout lists (Billboard, Cash Box, Gavin), label promotion and distribution, national TV and night radio,
not from teens talking across state lines. Peer rates must not be tuned to it. In the sim that spread belongs to the
regional breakout and trade machinery and to the night pass (answer 6).

Peer talk works inside a region, cohort and race, and in practice inside high schools. Coleman's *The Adolescent
Society* (1961) describes them as dense, semi-closed status networks where pop music was currency. Talk decides two
things: how fast a local breakout saturates a city once early listeners hear it, and how far a radio-free local act's
name travels in its home region.

**Rule.** Each week, in cell c:

    new knows from talk = (1 − K_c) × (1 − exp(−β_c × B_c))
    β_c = β0 × w_cohort × w_urban × w_season

B_c is the cell's buzzing share: people recently exposed who liked the record, with a 2–3 week half-life. It is not
the cumulative Knows share, so an old hit stops spreading.

**Provisional rates** (weekly contacts per buzzing person):
- urban and suburban teens, school year: 0.5–0.8. If 15% of urban teens are buzzing, 7–11% of the teens who don't
  know the name learn it that week;
- rural teens: half the urban rate (smaller schools, sparser contact);
- summer (June–August): 0.45 × the school-year rate (no hallways, partly offset by midday radio, drive-ins and
  beaches);
- young adults (20–29): 0.15–0.25;
- adults 30 and over: 0.02–0.05;
- mixing between groups: no cross-race talk in the South (segregated schools), 5–15% mixing in the North and West.
  Talk between the sexes runs at 50–65% of the same-sex rate, so teen-idol buzz stays mostly among the girls who
  start it.

**Guard: talk alone must die out.** R0 = β_c × p(buzz | heard from a peer) × τ_buzz, where τ_buzz is the mean buzz
life in weeks (half-life ÷ ln 2, about 2.9–4.3 weeks). Keep R0 below 1 for an average act, around 0.4–0.7 for urban
teens; otherwise one 300-person club show goes statewide without radio. So p(buzz | heard from a peer) is not free:
it is R0 ÷ (β_c × τ_buzz), and at most about .3–.7 at the rates above.

**Review note: what the multiplier counts.** The reviewer's word-of-mouth multiplier of 1.7–3.3× on a room's
attendance at R0 .4–.7 is 1 ÷ (1 − R0): buzzing people per buzzing head in the room. More people learn the name than
buzz. Each buzzer tells about β_c × τ_buzz people, so about β_c × τ_buzz ÷ (1 − R0) learn the name per buzzing head,
about 4 at β .6, a 2.5-week half-life and R0 .5. The local-act check should use that figure.

#### 3. The floor and the stranger shift become one response term

Adopted: one response term per cell, with two inputs kept apart, stock knowledge and currency.

**What the screen showed.** With heard-knows and the .5 floor, current acts' Top 10 rate went from 9.7% to 16.3%
(history 16.2%), but #11–#40 stayed at 16.0–16.3% against history's 35.7%, and below-median draws still never
reached the Top 40.

**Why.** This is the mechanism already found in "Why the adds did not convert": the response has two levels,
connected or not, with nothing between, and exposure only scales the level the draw sets. The floor pulled knowing
heads toward the connected level, so the records it lifted became Top 10s. The fix gives the response a middle level.

**The two roles:**
1. **Stock knowledge (Knows and Likes, decaying over years) → attention only.** It decides whether a person notices
   the record on the radio or in the rack, and it removes the stranger penalty. This is the existing stranger
   familiarity shift, reading the cell's Knows. A cold act (last Top 40 27 or more weeks ago) keeps high Knows and
   low currency, so its Top 40 rate stays near history's 26.4%.
2. **Currency (the cell's recent hearing and liking of the act, half-life about 13 weeks) → a pull toward a
   mid-chart response, capped below the Top 10.** For the cell's knows-only and likes heads:

       r_eff(z, c) = r(z) + α × Currency_c × continuity × max(0, r_mid − r(z))

   r_mid is the conversion rate of a #11–#40 record. Set it so that a current act's below-kink follow-up clears
   about 55k units over six weeks, the #11–#40 figure in "Why the adds did not convert"; that is roughly #15–#35.
   Strangers keep r(z).

What it does:
- Below-median draws by hot acts are lifted off the conversion floor toward r_mid, into #11–#40. This is the "toss
  the new single on" effect.
- Draws already at or above r_mid get nothing from currency, so the Top 10 isn't inflated and the Top 10 share of
  Top 40s can fall toward 30–35%.
- It works per cell. A teen idol has high currency in teen-girl cells, which gives a weak follow-up a #15–#30 floor
  there, and near zero among boys and adults.

This replaces `--name-recognition-floor`. A 13-week half-life roughly matches how history's current-act effect
fades: 51.9% reach the Top 40 at ≤13 weeks since the last Top 40, 42.1% at 14–26, 26.4% at 27 or more.

#### 4. A demographic cell's taste preference: priors raked to the segment capacities

Neither option in the question works alone. Splitting the regional segment capacities by demographics can't produce
Southern rural white country against Southern Black R&B. Raw listening data won't map onto the segments, and it
would move every calibrated regional market size and control baseline.

**Build:**
1. **`Youth` is a taste, not an age.** It means contemporary pop / Top 40 taste. Cohort owns everything about age
   (buying rate, listening hours, forgetting, talk). The taste vector owns affinity: high for teens, moderate in the
   20s, near zero over 40. This ends the double count without changing the ledger's region × segment × cohort
   rollup. Keep the enum name so saves and telemetry don't change; its capacity (`.10 + youthPercentage × .35`)
   still serves as the regional column total.
2. **A prior affinity table A[d, s]** from demographics d = (cohort, sex, race, urban) to a relative weight on each
   segment s, from period format and buying skews: race weighting R&B and gospel; rural, white, Southern and Midwestern
   weighting country; older cohorts weighting MOR.
3. **Rake per region by iterative proportional fitting** (10–20 passes at startup). Start from
   M[r, d, s] = N[r, d] × A[d, s], with N the cell's persons from `BuyerPopulationCells1960.csv`. Alternately scale
   rows to N[r, d] and columns to the region's existing segment capacities C[r, s]. Population is kept exactly, the
   regional genre balance is kept exactly, and the joint demographics come out realistic. When archival listening
   totals arrive, only the column targets change.

**Review notes:**
- **Sex has no segment to act on.** The 11 segments don't split teen pop from rock or instrumentals, so A[d, s]
  can't express the girls/boys taste difference. Sex enters the response instead: see "Sex in the response" below.
- **IPF needs every segment reachable.** In each region, every segment with capacity needs some demographic row with
  A[d, s] > 0, or the fit won't converge.
- **The rollup changes ledger reach.** With the switch on, the raked cohort mix replaces `FanCohorts.Mix` in the
  ledger. With it off, `FanCohorts.Mix` stays, so off stays byte-identical.

**Formats from segments: multiply forward, don't invert.** `FormatWeightsFromSegments` is neither
P(format | segment) nor P(segment | format). It is a membership matrix: a format's weight is the sum of its member
segments' shares. `MainstreamAM` and `Youth` belong to both `Top40` and `FullService` at weight 1, and `AdultMOR` and
`CollegeFolk` to `FullService` at .5. Instead:

    P(format | segment, region, time of day) ∝ membership(format, segment) × the format's on-air reach there and then

normalised over formats for each segment, then P(format | d) = Σ_s P(s | d) × P(format | s). This stays non-negative
and sums to 1. When daytimers sign off at night (answer 6), a cell's listening moves to what is still on the air,
with no extra rule.

#### 5. Heavy, moderate and light listeners: one engagement split, weighted per channel

**What the period gives.** Alfred Politz's 1966 study of New York radio (the top 10 stations) first split audiences
into quintiles. On a given station, the heaviest fifth listened about 60 hours a week, the next 21, the third 11, and
the lightest 2. Across all radio (listeners used about 2.5–3.6 stations a week) the skew is flatter, but the top
20–25% of listeners still account for about half of all listening hours.

**Review note.** The reviewer also gave a figure of 3 spots for three hearings by the heaviest fifth against 184 for
the lightest. It is left out: at 60 hours a week out of 168, three spots can't give three hearings. Check it against
the study.

**One latent engagement tier per cell, with channel weights.** Independent splits per channel multiply the state
(2^k buckets) and lose the correlation across channels in gap 3: the teen glued to Top 40 is the one picking up the
survey sheet and going to the hop. One multiplier for every channel is also wrong, because Ed Sullivan reached heavy
and light radio listeners about equally.

**Three tiers, Heavy 20% / Moderate 50% / Light 30%, not two.** With two tiers (20/80) and the light tier near zero
(0.4 hours a day), a teen averaging 2.5 hours forces the heavy tier to 10.9 hours a day, impossible on a school day.
Three tiers stay inside waking hours and still leave the bottom 30% near zero.

Each channel m has a weight c[m, tier], normalised so that 0.2 × c[Heavy] + 0.5 × c[Moderate] + 0.3 × c[Light] = 1.
That keeps the cell's mean exact; each row below checks to 1.00.

| Channel | Heavy (20%) | Moderate (50%) | Light (30%) | Behaviour |
|---|---:|---:|---:|---|
| Music radio (counted plays) | 2.3× (about 5.8 hr/day for a teen) | 0.92× (2.3 hr) | 0.27× (0.7 hr) | Heavy saturates in weeks 1–2; light needs a big or long hit |
| Record stores, printed surveys, hops, local live, fan magazines | 3.2× | 0.65× | 0.12× | Concentrated in music enthusiasts |
| Jukeboxes, and starting peer talk | 2.0× | 1.0× | 0.33× | Heavy drives buzz; moderate and light catch the spillover |
| Local teen TV dance shows | 1.8× | 1.0× | 0.47× | Broad teen reach, mildly skewed to fans |
| Network variety TV (Sullivan) and the household | 1.05× | 1.0× | 0.97× | Breaks out of the heavy-listener bubble |

Tiers scale from the cell's own mean hours (answer 1), so a heavy listener in a Black teen cell and one in a white
adult cell differ by their rows there.

**Build concern: state size.** Knows per act, cell and tier is about 7 regions × 10 cohorts × 2 sexes × 3 races × 2
urban × 3 tiers ≈ 2,500 values per act. Keep it only for acts with a live record or any knowledge, stored sparsely.

#### 6. Night reach of clear-channel stations

**The physics.** In daytime, 50 kW groundwave reaches about 50–150 miles, so it stays inside the home region. It
goes further at low frequencies (650–890 kHz) and over conductive Midwest and Plains soil, less at 1510–1530 kHz or
over rocky Northeast ground. At night, under FCC and NARBA rules, a 50 kW Class I-A station was protected to its
0.5 mV/m 50%-of-nights skywave contour, about a 750-mile radius:
- 100–500 miles: strong, routine listening on bedroom and car radios;
- 500–850 miles: reliable most fall and winter nights and on good summer nights; used heavily in small towns once
  the local daytimers signed off;
- 850–1,200 miles and beyond: audible on clear winter nights, with smaller audiences;
- seasons: stronger and earlier in fall and winter, when a 4:30–5:30 PM sunset puts skywave into after-school and
  evening teen hours, with less summer static.

**Not circles.** Class I-A stations were mostly omnidirectional; WBZ and WWL aimed inland. Class I-B stations used
deep directional nulls at night to protect a co-channel partner across the country, and that shaped the music map.

**The stations.** As the reviewer gave them; formats, dates, patterns and reach are to verify. The last column maps
the reviewer's reach onto the sim regions in `Data/Map/UsStates.json`:
- deepsouth: AL AR FL GA LA MS NC SC TN;
- eastcoast: CT DE DC ME MD MA NH NJ NY PA RI VT VA WV;
- greatlakes: IL IN KY MI OH WI;
- greatplains: IA KS MN MO NE ND SD;
- southwest: AZ NM OK TX;
- rockies: CO ID MT NV UT WY;
- westcoast: CA OR WA.

| Station | Home (sim region) | 1960s music role | Night pattern | Night reach (reviewer) | Sim regions reached |
|---|---|---|---|---|---|
| WLS 890 | Chicago (greatlakes) | Top 40 from May 1960 | I-A omni | About 38 states: Midwest, Plains, Upper and Mid-South, Appalachia, Mountain fringe | greatlakes, greatplains, deepsouth (TN, AR); fringe eastcoast (WV, western PA) and rockies |
| WABC 770 | New York (eastcoast) | Top 40 from Dec 1960 | I-A omni (KOB contested the West) | Eastern half: New England, Mid-Atlantic, South Atlantic coast, Ohio Valley and Midwest | eastcoast, greatlakes, deepsouth (Carolinas, GA, FL) |
| WSM 650 | Nashville (deepsouth) | Country (the Opry) | I-A omni | Eastern two-thirds: South, Midwest, Plains, Mid-Atlantic | deepsouth, greatlakes, greatplains, eastcoast (VA, WV, MD); fringe southwest (OK, east TX) |
| WLAC 1510 | Nashville (deepsouth) | R&B at night | I-B, aimed S/SE/Midwest; nulls NE (WMEX Boston) and W/NW (KGA Spokane) | About 28 states: Deep South, Atlantic coast, Ohio Valley, Great Lakes and Midwest | deepsouth, greatlakes; eastcoast only in the south (VA, WV); greatplains partly (MO, IA) |
| WKBW 1520 | Buffalo (eastcoast) | Top 40 from 1958 | I-B, aimed E/NE/SE; deep null SW (KOMA) | About 17 eastern states; virtually silent west of Erie, PA | eastcoast only |
| KOMA 1520 | Oklahoma City (southwest) | Top 40 from 1958 | I-B, aimed W/NW; null NE (WKBW) | KS, NE, CO, WY, NM, AZ, west TX | southwest, greatplains (KS, NE), rockies (CO, WY) |
| KAAY 1090 | Little Rock (deepsouth) | Top 40 from Sep 1962 | I-B, aimed N/S/W; deep null E/NE (WBAL Baltimore) | Mid-South, Gulf Coast to FL, Plains, Upper Midwest (IL, WI, MN), Mountain West | deepsouth, southwest, greatplains, greatlakes (IL, WI), rockies |
| WWVA 1170 | Wheeling (eastcoast) | Country (the Jamboree) | I-B, aimed E/NE; null W (KVOO Tulsa) | 18 eastern states, Maine to North Carolina | eastcoast; fringe deepsouth (NC) |
| WBZ 1030 | Boston (eastcoast) | Pop, Top 40/MOR | I-A, aimed W/SW (inland) | New England, NY, PA, into the Ohio Valley and Great Lakes | eastcoast; fringe greatlakes |
| WWL 870 | New Orleans (deepsouth) | Full-service, country, R&B at night | I-A, aimed N/inland (reviewer; verify the pattern) | Deep South, Mid-South, east TX, north into the Midwest | deepsouth, southwest (east TX); fringe greatlakes and greatplains |
| WCKY 1530 | Cincinnati (greatlakes) | Country, R&B at night | I-B, aimed E/SE; null W (KFBK Sacramento) | Ohio Valley, Appalachia, Mid-Atlantic, Southeast | greatlakes, eastcoast, deepsouth |
| CKLW 800 | Windsor/Detroit (greatlakes) | Top 40 from 1963–64 per the reviewer; verify, since the "Big 8" format dates from 1967 | Class B 50 kW, directional (protects XEROK Juárez) | MI, OH, IN, western PA, upstate NY | greatlakes, eastcoast (western PA, upstate NY) |
| KFI 640, KNX 1070 | Los Angeles (westcoast) | MOR, full-service; few Western Top 40 clear channels | Omni | Pacific Coast, Southwest, Mountain West, western Plains | westcoast, rockies, southwest; fringe greatplains |
| KOA 850, KSL 1160 | Denver, Salt Lake City (rockies) | MOR, full-service | Omni | Mountain West, Southwest, western Plains | rockies, southwest, westcoast; fringe greatplains |
| XERF 1570 | Ciudad Acuña, Mexico (off the map) | Border blaster: R&B, rock, country; Wolfman Jack | 100–250 kW | Southwest, South, Plains, Midwest | southwest, deepsouth, greatplains, greatlakes |
| XERB 1090 | Tijuana, Mexico (off the map) | Border blaster | 50 kW, aimed north | California and the Pacific Northwest | westcoast |

**The night pass.** For each demographic cell d in region r', in the evening/night slot:
1. Local daytime-only stations weigh 0.
2. Every audible station is scored. Local full-time stations get signal weight 1.0. Out-of-region clear channels get
   g(station → r') × skywave friction. g is 1.0 within 400 miles in the main lobe, .45 at 400–750 miles, .15 at
   750–1,100 miles and 0 in a null, times 1.25 in winter and .75 in summer. Skywave friction, about .25–.35, stands
   for fading and the effort of tuning a distant station.
3. Each cell's night listening by format is normalised over the weighted pool offering that format (answer 4's
   forward rule), with a modest spillover to an adjacent format, such as R&B when no local Top 40 is on.

Under that rule, urban teens in New York or Chicago stay on their strong local stations. A rural Southern teen whose
250 W station signed off at 6 PM moves much of the evening to WLAC, WSM, WABC or WLS. Regional R&B crossover, rural
country fame and small-town Plains Top 40 reach then come from the dial itself.

**Wiring into the sim:**
- **Real stations go in an authored night table, not the panel.** The station panel is generated: callsigns are made
  up, and `clearChannel` is a random draw (40% of flagships, 8% of others, `StationNetwork.CreateStation`) that only
  tilts `regionReachShare`. The real clear channels go in an authored table: frequency, home region, format by year,
  pattern, and g for each sim region.
- **g per sim region is built from states.** Compute g per state from the distance and bearing to the transmitter
  (main lobe or null). Roll it up to sim regions by persons, weighting rural listeners first, since they are the ones
  who lose their daytimers. State persons and urban counts are in `SimTools/BuyerPopulationBuild/urban1960.json`. The
  "Sim regions reached" column above is the expected shape to check against, not the input.
- **What a skywave station plays:** its home region's rotation for its format, from the home region's panel stations
  of that format, or from the tail where there are none.
- **Daytime-only share.** The roster has no daytime licences. Add a daytime-only share of each region's local reach
  by format, higher for R&B, gospel, country and small towns, which drops out of the night pool. The reviewer's "over
  half of AM stations were daytime-only" needs checking in Broadcasting Yearbook.
- **Exposure only in version 1.** Night listening writes cells' hearing, Knows and currency. It doesn't feed the
  receiving region's chart airplay points.
- **The panel's `clearChannel` draws don't change,** so off stays byte-identical.

### Sex in the response (author direction, 2026-12-08)

Sex needs to reach the response draw, not only hours, channels and talk. Teen-girl fads have to be possible, above
all the British Invasion: a mass response by teen girls to young male groups, carried by radio, Sullivan, fan
magazines and girls' talk. A fad must come out of the mechanism. It is not a target, and Beatles-scale outcomes
should stay rare.

**Two parts, both read per demographic cell:**
1. **Taste by genre and sex.** A shift in the record's draw for the cell, δ_sex(genre), largest in the youngest
   cohorts and fading with age. Provisional direction, values to calibrate:
   - toward girls: `TeenPop`, records with the `GirlGroup` tag, `BritishBeat`, ballad-leaning `DooWop`, later
     `Bubblegum` and `SunshinePop`;
   - toward boys: `SurfRock` and other instrumentals, hot-rod records, `GarageRock`, later `HardRock`,
     `BluesRock` and `BritishBlues`;
   - about even: `RockAndRoll`, `Motown`/`Soul`, `Country`, `Folk`.
2. **Act appeal by sex, from who is in the act.** Derived from existing `Musician` fields, not a new rolled trait:
   the front members' `isMale`, age from `birthYear` and `stagePresence` (lead vocalists weighted most). Young men
   with high stage presence raise girls' response in cohorts near their own age: the teen idol and the
   Beatles-style group. Female front members give girls a smaller lift through identification (girl groups).
   Appeal also raises identifiability in the face channels (TV, fan magazines, local dance shows), so girls learn
   the name and face faster.

**Where it acts:**
- **The draw is shifted per cell, not multiplied.** z_cell = z + δ_sex(genre) + δ_appeal(act), applied in the cell's
  response. A shift can put teen-girl cells above the kink while boys' cells stay below it, so a record can be a
  girls' hit. A multiplier on a below-kink rate cannot do that.
- **Buzz follows liking.** p(buzz | heard from a peer) rises with the cell's response, so girls' talk about a
  high-appeal act runs faster than boys'. Talk between the sexes at 50–65% of the same-sex rate (answer 2) keeps it
  mostly among girls.
- **The fad.** Answer 2's guard keeps R0 below 1 for an average act. In the core cell of a high-appeal act, R0 may
  reach or pass 1: talk then saturates the teen-girl cells, bounded by (1 − K), and ends as buzz and currency decay.
  That is the fad, and how far R0 can go there sets how rare fads are. Start with a cap of about 1.2–1.5 and tune
  so that only a small share of act-and-cell pairs ever pass 1.

**Checks against history:**
- girls' share of buyers by genre: high for teen idols, girl groups and British beat; low for surf instrumentals and
  garage;
- a girls' fad saturates teen-girl cells within weeks and fades within months;
- fads are rare, and an act's girls' fad doesn't carry boys or adults unless the record also connects there;
- source to find: buyers and fan-club membership by sex (Gilbert Youth Research, Seventeen surveys, period fan-club
  figures).

### Still open

- Verify the reviewer's figures against the sources before calibrating: the hours table and Black multiplier, peer
  rates, Politz's quintiles, station formats, dates and patterns (CKLW and WWL in particular), and the daytime-only
  share.
- Whether the generated panel's `clearChannel` flags should follow the real list. The random draw would still have to
  be taken to keep the RNG stream.
- The values of δ_sex by genre and δ_appeal, and the fad cap on R0.
- Heritage: where it changes listening, such as Spanish-language radio in the southwest (`RegionalLatin`) and ethnic
  programming hours, and whether it belongs in the exposure cell.

## Per-cell exposure, slice 1: radio → Knows (built 2026-12-08)

Switch `--cell-exposure[=L]` (`Systems/CellExposure.cs`, `Systems/DemographicCells.cs`). It can't be combined with
`--heard-knows`, which it replaces.

**Built:**
- **Cells.** Region × cohort × sex × race × urban, 840 cells, from `BuyerPopulationCells1960.csv` summed over heritage.
  The table is embedded as `Systems/DemographicCells1960.Data.cs`, generated by
  `SimTools/CellExposureBuild/build_demo_cells.py`. Each cell also carries its Latin-heritage share (Mexican or
  Caribbean Latin heritage, or a Spanish surname).
- **Taste (answer 4).** An authored prior A[d, s], raked per region and year by 20 IPF passes. Rows are the cell's
  persons; columns are the region's segment capacity shares × its persons. Ledger reach is unchanged:
  `FanCohorts.Mix` still sets it, and the raked matrix only weights cells when knowledge rolls up to
  region × segment × cohort.
- **Listening.** P(f | d) = Σ_s P(s | d) × P(f | s), forward from the membership matrix (`FormatMembership`, a copy of
  `FormatWeightsFromSegments`; keep the two in step) × the region's dial share (`TailFormatReach`). Hours follow
  answer 1's table by age in the current year (teens ramp to the 1964 values), with Black cells × 1.4. Under-12s hear
  nothing until the household channel exists.
- **Rotation per format.** For each of the act's singles on the air in the region:
  rotation on f = panel weight × the reach-weighted spin weight of the region's panel stations of f, plus
  (1 − panel weight) × the tail rotation × `FormatFitForGenre`. With no panel station of f, the tail alone counts.
- **Learning.** Plays heard a week = 7 × hours × .6 plays per hour × Σ_f P(f | d) × rotation_f. In each of three tiers
  (answer 5's radio weights 2.3 / .92 / .27), a share 1 − exp(−L × plays × tier weight) of those who don't know the
  name learn it. L defaults to .05. Knowledge fades with a half-life of 156 weeks for cohorts under 20 and 277 weeks
  otherwise.
- **Knows rung.** max(opening stock × reach × shape, cell share × reach), then the existing likes and reach bounds.
  The milestone deposits are retired for this rung. The opening stock is the act's `publicRecognition` the first
  week exposure sees it (opening careers' replayed stock), decaying over 277 weeks. `publicRecognition` itself is
  untouched.
- **State and telemetry.** `SimulatedArtist.cellKnows` holds 360 floats per region the act was heard in, and rides
  saves and checkpoints. Telemetry: `CELL_EXPOSURE` log line, and `*-cell-knows-launch.csv` with each launch's
  national knows share by age group × sex × race.

**Not in slice 1:** time of day, daytimers and the night pass; peers; stores and jukeboxes; live; TV;
identifiability; currency and the mid-chart response term (answer 3); sex in the response. A known approximation: the
tail has no format, so it is spread by the genre's format fit.

### Slice 1 results (seed 1001, 105 weeks, L = .05)

Runs: `followup-cell-exposure-off-requests-1001` and `followup-cell-exposure-05-requests-1001`. Both use the requests
arm, `-GatekeeperAudit` and the four common flags of `RunRecognitionFamiliarityScreen.ps1`, the same setup as the
heard-knows runs.

**Step 0.** With the switch off, `records.csv.gz` is byte-identical to control (MD5 `fdd42fbf…`).

Log line: `CELL_EXPOSURE learnRate=0.05 playsPerHour=0.6 actRegionWeeks=531843 cellUpdates=51056928 meanPlaysHeard=0.182`.

Share of buyers who know the name at launch (median region rows), by weeks since the act's last Top 40:

| | Never | ≤13 | 14–26 | 27–52 | >52 |
|---|---:|---:|---:|---:|---:|
| Control (milestones) | .000 | .085 | .126 | .113 | .103 |
| Cell exposure | .026 | .296 | .370 | .352 | .254 |

Hot acts are now known more than cold ones, so the old inversion is gone. Region-wide shares sit below heard-knows
(about .45–.72 by prior Top 40s).

National share who know the name at launch, acts with a Top 40 in the last 13 weeks:

| Age | Women, Black | Women, white | Men, Black | Men, white |
|---|---:|---:|---:|---:|
| 12–19 | .355 | .305 | .318 | .270 |
| 20–29 | .401 | .345 | .343 | .289 |
| 30+ | .256 | .233 | .229 | .209 |

Hot 100 entries (debut weeks 1–79):

| Entries | History | Control | Heard-knows L .4 | Cell exposure |
|---|---|---|---|---|
| Last Top 40 ≤13 wk: Top 40 % (#11–#40 / Top 10) | 51.9 (35.7 / 16.2) | 25.7 (16.0 / 9.7) | 26.8 (15.7 / 11.0) | 31.5 (14.2 / 17.3) |
| ≤13 wk: weeks on chart / to peak | 7 / 5 | 3 / 1 | 5 / 2 | 5 / 2 |
| Last Top 40 27+ wk: Top 40 % (Top 10) | 26.4 (7.7) | 27.7 (10.9) | 27.3 (10.9) | 22.2 (5.1) |
| 1 prior: Top 40 % / weeks / to peak | 33.6 / 6 / 4 | 25.1 / 3 / 1 | 31.7 / 5 / 3 | 28.3 / 5 / 2 |
| New acts: Top 40 % | 42.1 | 39.8 | 39.9 | 37.7 |

How to read it:
- **The chart pattern is heard-knows plus the floor again.** Current acts run longer and reach the Top 10 more often
  (17.3% against history's 16.2%). #11–#40 doesn't move. That is expected: currency and the mid-chart term
  (answer 3), which aim at that band, aren't built. Knowing alone pushes records up only when the draw connects.
- **Age barely separates.** Teens know a hot act's name only about 1.3× as often as adults over 30, and people in
  their 20s know it more often than teens. History asks for teens far above adults for Top 40 acts. There are three
  causes:
  - MainstreamAM is the largest segment, with an age-flat prior, and its members listen to Top 40 and Full Service
    like the Youth segment's;
  - the tail is spread by genre fit onto Full Service and MOR, which adults hear;
  - teen and adult hours are about equal (2.3 against 2.4).
  The fix is time of day, which puts Top 40 in teen hours, and a Top 40 / Full Service split within MainstreamAM by
  age.
- **Race runs the wrong way for pop acts.** Black cells know every act's name best, because the 1.4 hours multiplier
  applies whatever the format. The tail's spread onto R&B stations by genre fit then lets those extra hours hear pop
  records. Check after the age fix; it may need the tail restricted to formats with a panel station playing the
  record.
- **Cold acts.** The Top 40 rate falls 27.7 → 22.2 and the Top 10 rate 10.9 → 5.1. Retiring the milestones lowered
  cold acts' knowledge relative to hot acts', as intended, but n ≈ 117 on one seed is ±4 points.
- **New acts** 37.7 against 39.8: within one-seed noise, but watch it.

## Per-cell exposure, slice 2: currency and the mid-chart pull (built 2026-12-08)

Switch `--cell-currency[=ALPHA[,MID[,HEARD_HALF]]]`, defaults 1, .3, 3. It requires `--cell-exposure` and
`--fan-attachment-rung-response`.

**Built:**
- **Hearing memory.** Each cell keeps the plays it heard of the act (`CellKnows.h`), with a 13-week half-life. A
  cell's currency is 1 − 0.5^(heard / HEARD_HALF).
- **Capture.** At launch, each region captures the currency of the people who know the name (persons × knows-weighted)
  into `FanReleaseRegion.cellCurrency`.
- **Response.** In `SingleCommercialFit.AudienceResponse`, for draws below the kink, the knows-only and likes responses
  become r + ALPHA × currency × continuity × max(0, MID × plateau − r), where plateau is the connected response.
  Strangers, fans and connected draws are unchanged.
- **Not in this slice.** Liking doesn't feed currency yet; currency is hearing only. The pull is applied per region,
  not per cell.

### Slice 2 results (seed 1001, 105 weeks, cell exposure L .05)

| Hot acts (last Top 40 ≤13 wk) | Top 40 % | #11–#40 | Top 10 | Weeks on chart / to peak |
|---|---:|---:|---:|---|
| History | 51.9 | 35.7 | 16.2 | 7 / 5 |
| Cell exposure, no currency | 31.5 | 14.2 | 17.3 | 5 / 2 |
| + currency 1, .3, 3 (median currency .22) | 26.7 | 14.1 | 12.6 | 4 / 1 |
| + currency 1, .5, 3 | 27.1 | 9.3 | 17.9 | 4.5 / 1 |
| + currency 1, 1, 1: ceiling (median currency .52) | 34.4 | 18.5 | 15.9 | 7 / 4 |

How to read it:
- **At plausible settings the term is inert.** Below-median draws (z < 0) still reach the Top 40 essentially never
  (2 of about 385 at the ceiling). The extra demand becomes #41–#100 entries.
- **The ceiling fixes the shape, not the band.** With the full connected response for everyone current, hot acts'
  records run 7 weeks and peak in week 4, history's shape. #11–#40 reaches only 18.5% against 35.7%.
- **The pool binds, not the term.** The pull reaches people who know the name × their currency: about .30 × .22
  ≈ 7% of a region at the defaults, and about 16% at the ceiling. History's hot-act effect needs most of the act's
  likely buyers to respond to the name. Knowledge is spread almost evenly over ages (slice 1), so the teens who buy
  singles are not where it concentrates. The pull is also averaged over the region, not applied in buying-weighted
  cells.
- **Next.** The age split (time of day, and Top 40 against Full Service within MainstreamAM) should concentrate
  knowledge and currency among teen buyers. After that, apply the pull per cell, weighted by buying. Re-screen the
  currency term after both; don't tune ALPHA or MID before then.

## Per-cell exposure, slice 3: age split (built 2026-12-08)

Switch `--cell-age-split` (requires `--cell-exposure`).

**Built:**
- **Dayparts.** A cell's hours split over morning, midday, afternoon and evening by answer 1's table, with the teen
  midday rise in July and August.
- **Block programming.** On Full Service and MOR stations, a record's youth share (its genre's Youth weight over
  Youth + MainstreamAM + AdultMOR) plays ×.4 in the morning and midday and ×1.6 after school and in the evening.
- **Mainstream by age.** A MainstreamAM listener picks Top 40 against Full Service (at 1) with a weight of 1 to age
  19, falling to .5 by 30 and .2 by 45, times the dial shares.

A re-run of `--cell-exposure` alone is byte-identical to the slice-1 run, so the currency and age-split code leaves
slice 1 unchanged when those switches are off.

### Slice 3 results (seed 1001, 105 weeks)

National share who know a hot act's name at launch (last Top 40 ≤13 weeks), white cells:

| | Girls 12–19 | Women 20–29 | 30+ women | Boys 12–19 | Men 20–29 | 30+ men |
|---|---:|---:|---:|---:|---:|---:|
| Slice 1 | .305 | .345 | .233 | .270 | .289 | .209 |
| Age split | .334 | .333 | .231 | .300 | .296 | .215 |

| Hot acts (last Top 40 ≤13 wk) | Top 40 % | #11–#40 | Top 10 | Weeks / to peak |
|---|---:|---:|---:|---|
| History | 51.9 | 35.7 | 16.2 | 7 / 5 |
| Slice 1 | 31.5 | 14.2 | 17.3 | 5 / 2 |
| Age split | 32.3 | 13.4 | 18.9 | 5 / 1 |
| Age split + currency 1, .3, 3 | 22.5 | 8.5 | 14.1 | 5 / 1 |

How to read it:
- **The age split works in the right direction but is weak.** Teens now draw level with people in their 20s. Adults
  over 30 stay at about two-thirds of teens. Two reasons:
  - **Saturation.** The heavy tier (20% of a cell) learns the name in every cell that listens at all, so cell shares
    compress toward .2 + whatever the moderate tier adds. Age differences show only in the moderate and light tiers.
  - **Adult music hours.** Adults' radio hours match teens' (2.4 against 2.3), and 30% of adult women's hours and
    45% of adult men's are after 3 PM, when the youth blocks play. Answer 1 counts radio hours, not music hours.
    Full-service daytime was largely talk, news and MOR, and drive time was news-heavy.
- **Currency keeps lowering hot acts' #11–#40.** Across four arms it falls from 14.2 to 14.1, 9.3, 18.5 (ceiling) and
  8.5. With n ≈ 130, a 5-point drop is about 7 entries, so the direction isn't settled. But it fell in every arm
  except the ceiling. Before more tuning, check whether the pull on the likes rung moves demand from the knows-only
  pool to the likes pool rather than adding to it.
- **The pool still binds.** Knowledge among the teen buyers who matter is about .33, so the currency pull reaches
  about a tenth of a region's teen buyers at most.

### Why currency lowered the hot-act #11–#40 rate (check, 2026-12-08)

**The code.** The pull adds to demand; it doesn't move it between groups. In `FanAttachment.Demand`, a region's demand
is anonymous (the stranger and knows response) + likes + fans + priority. The pull raises the knows response
(anonymous) and the likes commitment (likes), and nothing is subtracted elsewhere. The smooth cohort cap, peak week
and clean requests, which rescale likes against the broad response, are all off in these runs.

**The runs.** Launches by acts with a Top 40 ≤13 weeks before (weeks 2–79, peak within 26 weeks), and all units:

| Arm | Hot launches | Top 10 | #11–#40 | #41–#100 | Below-kink → #11–#40 | Below-kink → #41–#100 | Hot share of units | All units |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Cell exposure | 328 | 25 | 19 | 105 | 10 | 91 | .097 | 228.2M |
| + currency .3 | 348 | 22 | 24 | 114 | 10 | 99 | .095 | 228.0M |
| + currency .5 | 332 | 29 | 17 | 117 | 10 | 101 | .115 | 228.7M |
| + currency ceiling | 340 | 30 | 32 | 110 | 22 | 93 | .116 | 224.6M |
| Age split | 332 | 29 | 19 | 99 | 9 | 89 | .109 | 227.5M |
| Age split + currency .3 | 341 | 25 | 19 | 121 | 9 | 103 | .105 | 228.8M |

- **The falling rate is a denominator effect.** Currency moves below-kink hot singles from uncharted into #41–#100
  (+8 to +14 launches). That adds Hot 100 entries below #40, so the #11–#40 share of entries falls. The absolute
  #11–#40 count is flat at 17–24 and not lower.
- **The demand is real but small.** Hot acts' share of all units rises from .097 to .105–.116. Total units stay at
  228M in every arm (the fixed purse), so the gain comes from other records.
- **Only the ceiling crosses #40.** Below-kink hot singles reach #11–#40 10 times at the defaults and 22 at the
  ceiling. The lift is real but too small to clear the line, which is the pool limit found earlier.
- **Read entries tables with counts beside rates** when an arm changes how many records chart.

## Per-cell exposure, slice 4: music hours (built 2026-12-08)

Switch `--cell-music-hours` (requires `--cell-age-split`). A cell hears records only in the music share of its hours
on each format and daypart (`DemographicCells.MusicShare`, provisional):

| Format | Morning | Midday | Afternoon | Evening |
|---|---:|---:|---:|---:|
| Top 40 | .75 | .75 | .75 | .75 |
| Full Service | .30 | .45 | .55 | .40 |
| MOR | .55 | .65 | .65 | .65 |
| Country | .50 | .60 | .60 | .60 |
| R&B / Jazz | .70 | .70 | .70 | .70 |
| Gospel | .50 | .50 | .50 | .50 |

Two arms: L = .05, and L = .067 (.05 ÷ .75, which keeps teens' Top 40 plays at their earlier level).

### Slice 4 results (seed 1001, 105 weeks)

Share who know a hot act's name at launch (last Top 40 ≤13 weeks), white cells, and teens ÷ adults over 30:

| | Girls 12–19 | Women 20–29 | 30+ women | Boys 12–19 | 30+ men | Girls ÷ 30+ women |
|---|---:|---:|---:|---:|---:|---:|
| Age split | .334 | .333 | .231 | .300 | .215 | 1.45 |
| + music hours, L .05 | .219 | .206 | .130 | .190 | .119 | 1.68 |
| + music hours, L .067 | .271 | .256 | .165 | .238 | .153 | 1.64 |

Launches by acts with a Top 40 ≤13 weeks before, and the entries table:

| Arm | #11–#40 launches | Below-kink → #11–#40 | Hot share of units | Hot entries: Top 40 % (#11–#40 / Top 10) | Weeks / to peak |
|---|---:|---:|---:|---|---|
| History | | | | 51.9 (35.7 / 16.2) | 7 / 5 |
| Age split | 19 | 9 | .109 | 32.3 (13.4 / 18.9) | 5 / 1 |
| + music hours, L .05 | 25 | 14 | .101 | 26.1 (15.5 / 10.6) | 4 / 1 |
| + music hours, L .067 | 28 | 17 | .125 | 32.6 (17.0 / 15.6) | 5 / 3 |

How to read it:
- **The age gap widens but stays modest.** Teens know hot acts' names 1.6–1.7 times as often as adults over 30,
  against 1.45 before. People in their 20s still match teens: they keep a Top 40 pick of .5–1 and 2.4 hours a day,
  and answer 1 gives them adult dayparts but not adult tastes.
- **L .067 is the first arm to move the middle band without currency.** Below-kink hot singles reach #11–#40 17 times
  against 9, and hot acts' Top 10 rate falls to history's level (15.6 against 16.2). Knowledge is lower overall
  (.24 against .30) but sits more in the teen buyers.
- **One seed.** 28 against 19 launches is within reach of noise (about ±5). Before building on it, run a paired second
  seed: age split against music hours at L .067.

### Music hours at L .067: second seed (2002)

| Seed | Arm | Hot #11–#40 launches | Below-kink → #11–#40 | Hot entries: Top 40 % (#11–#40 / Top 10) | Weeks / to peak |
|---|---|---:|---:|---|---|
| 1001 | Age split | 19 | 9 | 32.3 (13.4 / 18.9) | 5 / 1 |
| 1001 | Music hours .067 | 28 | 17 | 32.6 (17.0 / 15.6) | 5 / 3 |
| 2002 | Age split | 24 | 18 | 28.5 (12.4 / 16.1) | 4 / 1 |
| 2002 | Music hours .067 | 35 | 22 | 39.7 (22.0 / 17.7) | 8 / 5 |

**The gain holds on both seeds.** Hot acts' #11–#40 launches rise by 9 and 11, and on 2002 the hot-act shape reaches
history's (8 weeks on chart, peak in week 5). The #11–#40 entry rate is 17.0 and 22.0, against 35.7 in history, so
half the gap is still open. Cold acts (27+ weeks) on 2002: Top 40 28.7%, Top 10 18.8% (history 7.7%), on n ≈ 101;
watch it.

## Per-cell exposure, slice 5: currency weighted by buyers (built 2026-12-08)

Switch `--cell-currency-buyers` (requires `--cell-currency`).

**Why.** The ledger's knows pool is weighted by buyers: a ledger cell's reach is the region's buying population ×
the segment's share × `FanCohorts.Mix`, and the mix carries `FanCohorts.Buying(age)`. Slice 2 averaged currency over
*persons* who know the name, so a 50-year-old counted five times as much in currency as in the demand the currency
pulls on, and the low currency of older cells diluted the teen buyers' currency.

**Built.** At launch, each demographic cell's currency is weighted by what the cell adds to the ledger's knows heads:
share who know × Σ_s raked m[d, s] × reach[s, c] ÷ raked people[s, c]. Below MID, r_eff is linear in currency, so
this weighted mean gives exactly the per-cell pull summed over the region's knows-only and likes demand. Applying the
pull cell by cell would add nothing to it. The `CELL_CURRENCY` log line now carries `buyers=`.

**Screen.** `SimTools/RunCellCurrencyBuyersScreen.ps1`: music hours at L .067 + currency 1, .3, 3, by persons and by
buyers, seeds 1001 and 2002. The control is `followup-cell-music-hours-067-requests-{1001,2002}`.

### Slice 5 results (music hours at L .067, two seeds, 105 weeks)

Median launch currency (region rows): by persons .122 / .128, by buyers .147 / .149 (seeds 1001 / 2002).

Hot acts (last Top 40 ≤13 weeks), Hot 100 entries:

| Seed | Arm | n | Top 40 % | #11–#40 | Top 10 | Weeks / to peak |
|---|---|---:|---:|---:|---:|---|
| | History | | 51.9 | 35.7 | 16.2 | 7 / 5 |
| 1001 | Music hours (control) | 141 | 32.6 | 17.0 | 15.6 | 5 / 3 |
| 1001 | + currency 1, .3, 3, persons | 128 | 25.0 | 13.3 | 11.7 | 3.5 / 1 |
| 1001 | + currency, buyers | 148 | 31.8 | 20.3 | 11.5 | 4.5 / 1 |
| 2002 | Music hours (control) | 141 | 39.7 | 22.0 | 17.7 | 8 / 5 |
| 2002 | + currency, persons | 129 | 28.7 | 14.0 | 14.7 | 4 / 1 |
| 2002 | + currency, buyers | 141 | 19.1 | 10.6 | 8.5 | 3 / 1 |

Prior 1, draws z < 0 (n ≈ 320–400 a run): #11–#40 is 0 in every arm. #41–#100 is 48 / 50 in the control, 45 / 81 by
persons and 59 / 98 by buyers.

How to read it:
- **Currency is still not adoptable, by persons or by buyers.** The hot-act Top 40 rate falls in three of the four
  arm runs, and the shape shortens to a peak in week 1. The only gain, buyers on 1001 (#11–#40 17.0 → 20.3), reverses
  on 2002 (22.0 → 10.6).
- **The mechanism is the same as in slice 2.** Below-median draws never reach #40. The pull moves them from uncharted
  into #41–#100, more so with buyer weights (+11 and +48), which adds short, low entries.
- **Buyer weights do what they should, but it isn't enough.** They raise the currency that reaches the demand by about
  a fifth, and the pull stays far below what it takes to put a below-median draw over #40. The term's ceiling is
  MID × the connected plateau, so this is the MID / plateau shape found in slice 2, not the weighting. Leave
  `--cell-currency` off. If it returns, it should be as a shift of the draw (as in "Sex in the response") rather than
  a pull toward a fixed share of the plateau.

## Per-cell exposure, slice 6: peer talk and jukeboxes (built 2026-12-08)

**`--cell-peer-talk[=R0]` (answer 2), requires `--cell-exposure`.**
- Each cell keeps a buzz share (`CellKnows.b`, half-life 2.5 weeks). Radio, jukebox and talk learners enter buzz at
  p × their tier's talk weight (2.0 / 1.0 / .33, mean 1), with p = R0 ÷ (urban-teen β × τ_buzz). R0 (default .5)
  is the urban-teen reproduction number of the guard; liking doesn't enter yet, so p is the same for every act.
- Each week, after the radio pass, a cell learns at (1 − K) × (1 − exp(−β × P)) in every tier. P is the buzzing share
  of its contacts: the same cohort and urban status, the other sex at .55, other races at 0 in the deepsouth and .1
  elsewhere.
- β: urban teens .65, rural teens .325, 20–29 .2, 30 and over .035, under 12 none; × .45 June–August.
- Acts with buzz keep talking in weeks without airplay. The buzzing set isn't saved; it is rebuilt from the cells
  after a load.
- `CELL_PEER_TALK` log line: persons who learned the name by radio and by talk, and talk's share.

**`--cell-jukebox` (answer 5's jukebox row), requires `--cell-exposure`.**
- ChartManager passes the record's regional `jukeboxPlay` (0–.55, decaying 5% a week) with the radio note.
- A cell hears jukeboxPlay ÷ .55 × J plays a week. J (provisional): 12–19 2.0, 20–29 1.5, 30 and over .3, under 12
  none; rural × .6; Black cells × 1.3. Tier weights 2.0 / 1.0 / .33.
- Jukebox plays add to currency's heard plays and feed buzz. `CELL_EXPOSURE` now logs `meanJuke`.

**Screen.** `SimTools/RunCellChannelScreen.ps1`: talk at R0 .5 and jukeboxes, each over music hours at L .067 with no
currency, seeds 1001 and 2002; the `off` arm reruns the control on seed 1001 for byte identity.

## Per-cell exposure, slice 7: night pass and TV (built 2026-12-08)

**`--cell-night` (answer 6), requires `--cell-age-split`** (`Systems/CellExposure.Night.cs`).
- **Authored station table**: WLS, WABC, WSM, WLAC, WKBW, KOMA, KAAY, WWVA, WBZ, WWL, WCKY, CKLW, KFI/KNX, KOA/KSL,
  and the border stations XERF and XERB. Each has a home region, a format by year (WLS Top 40 from May 1960, WABC
  from December 1960, KAAY from September 1962, CKLW taken as 1963), and g per sim region.
- **g.** Read off the review's "sim regions reached" column: .45 for main reach, .15 for fringe. The home region
  also gets .45, because a sim region spans states beyond groundwave and its rural listeners lose their daytimers
  too. This is a stand-in for the per-state distance and bearing roll-up the design asks for.
- **Evening daypart only.** Each format's local reach loses a daytime-only share (authored: Top 40 .25, Full Service
  .15, MOR .3, country .5, R&B .6, gospel .7; rural × 1.4, urban × .8, at most .9). The lost listening splits
  between the local full-time pool (weight 1 urban, .5 rural) and the stations reaching the region. Each station
  weighs g × .3 friction × season (1.25 November–February, .75 June–August) × the cell's listening share of its
  format + .05 spillover. The local full-time formats keep the rest, in proportion.
- **What a night station plays.** Its home region's rotation for its format (panel stations of that format, else the
  tail), × the evening music share. The border stations stand in for the southwest's and the west coast's R&B rotation.
- **Exposure only.** Chart airplay is unchanged. Not modelled: winter sunsets before 7 PM, which take daytimers off
  in the afternoon daypart, and the panel's random `clearChannel` flags, which are untouched.
- `CELL_NIGHT` log line: the persons-weighted mean share of evening listening that goes to skywave.

**`--cell-tv`, requires `--cell-exposure`** (`Systems/CellExposure.Tv.cs`).
- Each airing's fresh audience (the tally's `fresh`) is split over regions by `ReachByRegion`. Within a region it is
  split over cells by viewer group: the audience's `AverageByGroup` share over the group's persons, with groups
  child under 13, teen 13–17, young adult 18–34, adult 35 and over. Black cells × .85 for TV access.
- A share .6 of viewers who don't know the name learn it. Tier weights 1.05 / 1.0 / .97 (answer 5: TV reaches heavy
  and light radio listeners alike). Viewers count one hearing toward currency and enter buzz for peer talk.
- Children see it and learn nothing here, as for radio. Sex isn't split, because the audience estimate has no sex
  dimension.
- `CELL_TV` log line: airings, persons who saw, persons who learned.

### Slices 6–7 results (music hours at L .067, no currency, two seeds, 105 weeks)

**Step 0.** The `off` arm, rerun under the slice-6 build and again under the slice-7 build, gives `records.csv.gz`
byte-identical to the control both times (MD5 `131d53ff…`).

Log lines: talk supplies 14.4–14.5% of all name learning (R0 .5, p = .213). Mean jukebox presence is .029 of the .55
ceiling, so the jukebox channel is nearly empty. The night pass sends 6.3% of evening listening (persons-weighted) to
skywave. TV: about 8,300–8,900 airings, 11.2–11.4 billion person-sightings, and 4.8–4.9 billion names learned
(radio about 47 billion).

Hot acts (last Top 40 ≤13 weeks), Hot 100 entries; # = absolute #11–#40 entries:

| Arm | 1001: n / Top 40 % (#11–#40 / Top 10) / # | 2002: n / Top 40 % (#11–#40 / Top 10) / # | Prior 1, z < 0 → #41–#100 |
|---|---|---|---|
| History | 51.9 (35.7 / 16.2) | | |
| Control (music hours) | 141 / 32.6 (17.0 / 15.6) / 24 | 141 / 39.7 (22.0 / 17.7) / 31 | 48 / 50 |
| + peer talk .5 | 128 / 25.0 (10.9 / 14.1) / 14 | 147 / 30.6 (14.3 / 16.3) / 21 | 73 / 65 |
| + jukebox | 159 / 25.8 (11.3 / 14.5) / 18 | 133 / 21.8 (11.3 / 10.5) / 15 | 72 / 72 |
| + night pass | 135 / 25.2 (11.1 / 14.1) / 15 | 155 / 35.5 (18.7 / 16.8) / 29 | 73 / 48 |
| + TV | 128 / 28.1 (12.5 / 15.6) / 16 | 125 / 29.6 (17.6 / 12.0) / 22 | 73 / 73 |

Below-median draws by prior-1 acts still never reach #40 in any arm.

**Every channel lowers hot acts' #11–#40 against this control:** 8 of 8 arm runs, as did 3 of the 4 currency runs in
slice 5. Each channel adds knowledge, and each moves more below-median draws into #41–#100.

### Does fame weaken an act? (`--fame-monotonicity-probe`, 2026-12-08)

The pattern looked like a bug, so it was tested directly. The probe (`Systems/FameMonotonicityProbe.cs`, observe only)
takes every broad-response read with knows-only heads and recomputes it (A) with those heads answering as strangers,
the same familiarity shift applied, and (B) with no fame at all (no knows heads, recognition 0).

Seed 1001, 52 weeks, talk on: 177,220 reads. Actual demand fell below A **0 times** and below B **0 times**. Mean
actual ÷ A is 1.110 and actual ÷ B is 1.362. The code agrees: for a below-kink draw, knows − shifted stranger =
σ(s − t_k) + 1.125(k − s) ≥ 0, and the other readers of the knows share (launch awareness, station name trials, Like
demand) all rise with it.

**So a record's own demand never falls as more people know the act.** Two explanations remain:
1. **The fixed purse.** Each channel raises knowledge for every act heard, cold and new acts included. Total units
   stay fixed (slice 2: 228M in every arm), so lifting everyone's demand re-ranks records without adding sales, and
   the extra demand lands mostly on weak draws in #41–#100.
2. **The control drew high.** Any change reshuffles the world, so the control's 24 and 31 are one draw each. Slice
   4's age split, the arm before this control, gave 19 and 24 on the launch measure.

**Next.** Run the control and one channel arm (talk) on six more seeds before reading any channel's effect on the
middle band, per the eight-seed rule for Top 10 shares. Also compute hot acts' share of units per arm: under the purse
explanation it should hold or rise while their #11–#40 count falls.

### Hot acts' share of sales, and a third seed for talk (2026-12-08)

`SimLogs/hot-act-unit-share.py`: launches in weeks 2–79, each counted over its first 26 weeks. A launch is hot when
its act's last Top 40 entry came 1–13 weeks before it. "Hot share" is hot launches' units ÷ all launches' units.

| Seed | Arm | Hot launches | Hot #11–#40 | Hot Top 10 | Hot share of units | Hot units / launch | Others' units / launch |
|---|---|---:|---:|---:|---:|---:|---:|
| 1001 | Control | 334 | 28 | 26 | .163 | 84.3k | 22.3k |
| 1001 | Talk | 331 | 18 | 22 | .118 | 62.2k | 23.3k |
| 1001 | Jukebox | 362 | 24 | 27 | .142 | 67.8k | 22.8k |
| 1001 | Night | 336 | 20 | 24 | .115 | 59.3k | 23.7k |
| 1001 | TV | 344 | 17 | 26 | .135 | 66.8k | 22.8k |
| 2002 | Control | 331 | 35 | 26 | .145 | 74.5k | 21.8k |
| 2002 | Talk | 342 | 27 | 26 | .144 | 72.0k | 22.0k |
| 2002 | Jukebox | 339 | 19 | 17 | .101 | 51.5k | 23.2k |
| 2002 | Night | 348 | 34 | 28 | .168 | 83.5k | 21.8k |
| 2002 | TV | 316 | 26 | 17 | .113 | 61.3k | 22.4k |
| 3003 | Control | 353 | 29 | 27 | .154 | 76.7k | 21.7k |
| 3003 | Talk | 334 | 24 | 22 | .125 | 63.7k | 21.2k |

**The fixed purse as stated is rejected.** It predicted hot acts' share of sales would hold or rise while their
#11–#40 count fell. Instead the two move together: where the count holds (night on 2002: 34, share .168), the share
holds; where it falls, the share falls with it. Hot acts lose sales, not just chart slots.

**The lucky control is unlikely for talk.** Seed 3003's control (29) sits with the other two (28, 35), and talk
lowers both measures on all three seeds: #11–#40 by 10, 8 and 5, and share by .045, .001 and .029.

**Talk levels name knowledge toward new acts** (`SimLogs/knows-leveling.py`; share of 12–29-year-olds who know the
act at launch, persons-weighted):

| Run | Hot | Cold (last Top 40 > 13 wk) | New (no Top 40) | Hot ÷ new |
|---|---:|---:|---:|---:|
| 3003 control | .249 | .301 | .042 | 5.9 |
| 3003 talk | .290 | .354 | .056 | 5.1 |
| 1001 control | .251 | .304 | .040 | 6.3 |
| 1001 talk | .291 | .363 | .052 | 5.5 |
| 1001 TV | .278 | .338 | .041 | 6.8 |
| 1001 night | .240 | .300 | .041 | 5.9 |

Talk raises new acts' knowledge by about 30% and hot acts' by about 16%. Total units are fixed, so a channel that
helps the little-known more than the well-known moves sales away from hot acts. Talk spreads from whoever just learned
a name, and the (1 − K) factor gives less-known acts more room to grow. New acts' Top 40 rate rises on two of three
seeds (35.1 → 39.4, 36.0 → 39.3; 38.7 → 37.6 on 1001).

**Not explained.** TV and the night pass don't level this way (hot ÷ new 6.8 and 5.9), yet they also lower hot acts'
share on 1001. Each has one or two seeds, so these may be world draws. Cold acts are better known than hot acts in
every run (.30 against .25), which is worth a look: hot acts are mostly early-career acts, and cold ones include
veterans.

**Implication.** Under a fixed purse, any channel that teaches names broadly flattens the field. For talk to help
current acts it has to be selective, as the design intends: buzz should follow liking (p(buzz) rising with the
cell's response, "Sex in the response"), not every learner equally. As built, p is the same for every act.

### Buzz follows liking, two seeds (2026-12-08)

`--cell-buzz-liking[=CAP]` (requires `--cell-peer-talk`): radio, jukebox, talk and TV learners enter buzz at
p × the record's regional response, read as the commercial fit's stranger factor ÷ its scale (`SingleCommercialFit.Multiplier`,
mean one at the reference launch). The act's R0 in a region is R0 × response, capped at CAP (default 1.5, the fad cap,
so the weight tops out at 3). With several records on the air the best-liked counts; talk and TV in weeks without
airplay use the act's last response there (`CellKnows.l`). Sex in the response isn't built, so every cell in a region
gets the same weight. Runs: `followup-cell-mh067-talk5-like15-requests-{1001,3003}` (`RunCellChannelScreen.ps1 -Arms talklike`).

| Seed | Arm | Hot Top 10 | Hot #11–#40 | Hot share of units | Hot units / launch | Hot ÷ new knows | Cold knows | Hot entries' Top 40 % | New acts' Top 40 % |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1001 | Control | 26 | 28 | .163 | 84.3k | 6.3 | .304 | 32.6 | 38.7 |
| 1001 | Talk | 22 | 18 | .118 | 62.2k | 5.5 | .363 | 25.0 | 37.6 |
| 1001 | Talk + liking | 28 | 16 | .144 | 69.8k | 6.5 | .428 | 24.2 | 40.4 |
| 3003 | Control | 27 | 29 | .154 | 76.7k | 5.9 | .301 | 30.9 | 36.0 |
| 3003 | Talk | 22 | 24 | .125 | 63.7k | 5.1 | .354 | 27.6 | 39.3 |
| 3003 | Talk + liking | 27 | 21 | .141 | 68.1k | 6.3 | .419 | 27.6 | 37.7 |

- **The leveling is gone.** Hot ÷ new knowledge returns to the control's level or above (6.5 and 6.3).
- **Hot acts get back about half their lost sales** (.118 → .144 and .125 → .141, against .163 and .154), all of it
  in the Top 10, which returns to the control's count (28 and 27, against 26 and 27).
- **The middle band does not come back; it falls further.** Hot #11–#40 goes 18 → 16 and 24 → 21, against 28 and 29
  in the control, and hot entries' Top 40 rate doesn't recover (24.2 and 27.6, against 32.6 and 30.9). The stranger
  factor is kinked: below the kink it is small, above it large and here capped. Weighting buzz by it gives connected
  records more talk and below-kink records almost none, so talk now enlarges hits that were already connecting. That's
  the same convexity as track-record airplay ("Airplay multiplies an act-blind fit draw").
- **Talk volume rose.** Mean weight 1.10–1.12 over radio act-region-weeks, 17–18% at the cap; talk's share of
  learners went from .144 to .168–.172. Total knowledge rose for every class, and cold acts gained most (.43 against
  hot acts' .34). So this arm isn't volume-matched to plain talk.
- New acts' Top 40 rate: 40.4 and 37.7, mixed against both control and plain talk; noise at this n.

**Reading.** Making buzz follow liking fixes the dilution (talk no longer favours little-known acts) but doesn't give
hot acts their #11–#40 records back. Those are below-kink draws, and a kinked liking measure gives them no buzz. If
talk is meant to carry a hot act's middling record, liking has to rise smoothly through the region below the kink. The
knows response with currency pull (`AudienceResponse`'s `Knows`), or the log draw without the kink, would do that. A
volume-matched version (weight normalized to mean 1 over act-region-weeks) is needed before reading the share effect
against plain talk.

### Matching average buzz weight and smoothing the draw (2026-12-12)

The previous experiment changed both the distribution of buzz and its average weight. Two new arms in
`RunCellChannelScreen.ps1` separate those effects. Both use the same default R0 of .5 and cap of 1.5.

- `matched` adds `--cell-buzz-match` to `talklike`. Each week, take the best regional response per act with
  local notes and audible rotation or jukebox exposure. Scale these weights proportionally to mean one, holding
  capped weights fixed and distributing the balance among the others. CAP must be at least R0.
- `smooth` also sets `--cell-buzz-smooth`. For buzz only, replace the national commercial response with
  `exp(.5 × z − .125)`, using the existing national draw and retaining the regional lognormal factor.
  The .5 slope is provisional. This removes the launch and campaign shifts along with the kink.
  The sales calculation is unchanged.

Talk, TV and skywave-only weeks reuse the last stored weight, initially one. Matching weights gives each
act-region pair equal importance. Actual numbers of learners can still differ with audience size and prior knowledge.

Seed 1001, five-week smoke test, 17,291 act-region observations per arm. The original `talklike` run reproduced
all 600 chart rows from weeks 0–5 of the saved run. Mean weights were .964 originally, 1.00000001 matched and
.99999999 smooth. The capped shares were 2.0%, 2.1% and .6%, respectively. This tests the mechanism only.

### Matched and smooth buzz, 105 weeks (2026-12-12)

Ran `./SimTools/RunCellChannelScreen.ps1 -Arms matched,smooth -Seeds 1001,3003`. All four runs completed
with empty error logs. Scored these and the six saved runs with the same launch and chart-entry measures
as above (`SimLogs/buzz-match-105-summary.csv`). Hot launches follow the act's last Top 40 entry by 1–13 weeks.
Counts and unit shares cover launches in weeks 2–79 over their first 26 weeks. Units here cover chart rows only.
The last two columns use Hot 100 debuts in weeks 1–79, classified at debut.

| Seed | Arm | Hot launches | Hot #11–#40 | Hot Top 10 | Hot unit share | Hot entries reaching Top 40 | New acts' entries reaching Top 40 |
|---|---|---:|---:|---:|---:|---:|---:|
| 1001 | No talk | 334 | 28 | 26 | 16.3% | 32.6% | 38.7% |
| 1001 | Plain talk | 331 | 18 | 22 | 11.8% | 25.0% | 37.6% |
| 1001 | Liking | 356 | 16 | 28 | 14.4% | 24.2% | 40.4% |
| 1001 | Matched | 336 | 26 | 28 | 14.7% | 30.1% | 39.2% |
| 1001 | Smooth | 341 | 26 | 26 | 15.3% | 27.7% | 39.1% |
| 3003 | No talk | 353 | 29 | 27 | 15.4% | 30.9% | 36.0% |
| 3003 | Plain talk | 334 | 24 | 22 | 12.5% | 27.6% | 39.3% |
| 3003 | Liking | 353 | 21 | 27 | 14.1% | 27.6% | 37.7% |
| 3003 | Matched | 359 | 22 | 16 | 10.2% | 23.2% | 40.9% |
| 3003 | Smooth | 335 | 21 | 23 | 13.0% | 32.1% | 39.2% |

All four runs logged mean weight 1. Smoothing cut the fraction at the cap from 14.1% and 13.9% to
2.3% and 2.2%. Talk supplied 15.1% of learners on both smooth runs, versus 16.1% and 15.9% matched.
Equal average weights still allow different numbers of people to learn through talk.

Across both seeds the matched arm put 48 of 695 hot launches (6.9%) in #11–#40 and smooth put 47 of 676
(7.0%) there. Liking gave 37 of 709 (5.2%), plain talk 42 of 665 (6.3%) and no talk 57 of 687 (8.3%).
Most of the gain over liking came from seed 1001. Smooth raised hot unit share over matched on both seeds,
but both stayed below no talk. Two seeds give little evidence that smoothing itself helps the middle band.
Keep these arms experimental.

### Demographic response experiment (2026-12-12)

`--cell-demographic-response` requires cell exposure and the fan attachment rung response. The two screen arms
are `demo` (compare with `off`) and `demotalk` (compare with `matched`). Both use the same provisional shifts.

- At launch, store the shift for each of the ten birth cohorts and each sex. The female genre shift is +.2 for
  teen pop, British beat, bubblegum and sunshine pop, +.15 for romantic or ballad-tagged doo-wop, and −.2 for
  surf, garage, hard rock, blues rock and British blues. Girl-group tags give +.25 and instrumental or hot-rod
  tags give −.2. Other genres give zero. The male shift has the opposite sign. No title matching is used.
- Active performers contribute in proportion to stage presence above .4, reaching full strength at 1. Lead
  singers have weight 4, other leaders 2 and other members 1. The female audience gets up to +.45 for a male
  performer or +.18 for a female performer. This peaks when the performer is about three years older than
  the audience and fades with age distance and performer age. The combined shift applies at cohort mid-ages
  12–19 and fades to zero by 30. These are test values, with no historical calibration yet.
- The commercial response runs separately at each shifted draw for the first 26 weeks of a live AI single.
  The regional result averages conversion rates using the launch ledger's buyer reach. Race and urban status
  contribute to those weights. Each fan rung currently uses the same buyer mix. National purchase caps retain
  the original draw. Older snapshots without the launch fields fall back to the original response.
- With liking enabled, the best response among local records is retained separately for each cohort and sex.
  Matched talk holds the mean at one over act × region × cohort × sex observations, including groups that
  do not talk. The cap stays at R0 1.5. When TV is enabled, performer appeal also raises name learning for
  female viewers. Neither 105-week arm includes TV.
- `CELL_RESPONSE` reports buyer-weighted teen responses to unfamiliar acts at age one week by genre and sex.
  Crossings compare each group's draw with the unshifted threshold. They measure simulated response, not
  individual purchases. A high crossing rate alone does not establish that a fad saturated a cohort.

For missing seeds, run `./SimTools/RunCellChannelScreen.ps1 -Arms off,matched,demo,demotalk -Seeds 2002,4004`
with the desired seed list. The runner refuses to overwrite existing runs. Then run
`python SimTools/cell_response_screen.py` for seeds 1001, 2002, 3003 and 4004. The screen writes
`cell-response-summary.csv`, `cell-response-draws.csv` and `cell-response-teens.csv` in SimLogs.
Launch and debut windows follow the preceding comparison.

#### Results over 105 weeks

| Seed | Arm | Hot launches | Hot #11–#40 | Hot Top 10 | Hot unit share | Hot entries reaching Top 40 | New acts' entries reaching Top 40 |
|---|---|---:|---:|---:|---:|---:|---:|
| 1001 | No talk | 334 | 28 | 26 | 16.3% | 32.6% | 38.7% |
| 1001 | Demographic | 345 | 24 | 22 | 12.6% | 29.1% | 41.0% |
| 1001 | Matched talk | 336 | 26 | 28 | 14.7% | 30.1% | 39.2% |
| 1001 | Demographic + matched talk | 345 | 27 | 24 | 13.1% | 31.7% | 41.0% |
| 3003 | No talk | 353 | 29 | 27 | 15.4% | 30.9% | 36.0% |
| 3003 | Demographic | 359 | 28 | 25 | 13.8% | 28.8% | 38.6% |
| 3003 | Matched talk | 359 | 22 | 16 | 10.2% | 23.2% | 40.9% |
| 3003 | Demographic + matched talk | 354 | 34 | 28 | 16.1% | 34.7% | 37.8% |

Without peer talk the demographic shifts lowered the hot #11–#40 rate from 57/687 (8.3%) to 52/704 (7.4%).
With matched talk they raised it from 48/695 (6.9%) to 61/699 (8.7%). Seed 3003 contributed 12 of the
13 additional middle hits. Seed 1001 lost hot unit share and four Top 10s. Both demographic talk runs
averaged weight 1 and talk supplied 16.3% and 15.8% of learners. Keep the switch experimental pending
more paired seeds. The gain over the no-talk control is only 0.4 percentage points.

Across the four runs the mean week-one stranger response for teen pop was 1.69–1.79 times as high among
teen girls as boys. For surf rock the ratio was 1.41–1.54 in the other direction. The shifts moved 6.1–7.6%
of weighted teen-girl observations for teen pop above the connection threshold. No British Invasion period
was simulated in this window. The results do not measure fad duration or historical buyer shares.

All four runs had empty error logs. The five-week matched replay with the switch off reproduced the previous
compressed chart file byte for byte. A separate five-week TV check covered 369 airings. The commercial-fit
shape suite passed 91 checks.

#### Four-seed follow-up (2026-12-12)

All eight additional 105-week runs finished with empty error logs. The seed 2002 no-talk chart file matched
the archived music-hours control byte for byte. The two added seeds did not reproduce the first pair's gain.

| Seed | Arm | Hot launches | Hot #11–#40 | Hot Top 10 | Hot unit share |
|---|---|---:|---:|---:|---:|
| 2002 | No talk | 331 | 35 | 26 | 14.5% |
| 2002 | Demographic | 311 | 21 | 18 | 9.3% |
| 2002 | Matched talk | 331 | 23 | 20 | 10.7% |
| 2002 | Demographic + matched talk | 341 | 23 | 25 | 13.6% |
| 4004 | No talk | 336 | 20 | 26 | 13.7% |
| 4004 | Demographic | 333 | 26 | 21 | 12.2% |
| 4004 | Matched talk | 324 | 27 | 18 | 11.5% |
| 4004 | Demographic + matched talk | 326 | 26 | 22 | 11.2% |

Pooled rates use summed counts across all four seeds.

| Arm | Hot launches | Hot #11–#40 | Rate | Hot Top 10 | Hot unit share | Hot entries reaching Top 40 |
|---|---:|---:|---:|---:|---:|---:|
| No talk | 1,354 | 112 | 8.27% | 105 | 14.98% | 32.17% |
| Demographic | 1,348 | 99 | 7.34% | 86 | 11.98% | 27.61% |
| Matched talk | 1,350 | 98 | 7.26% | 82 | 11.79% | 27.36% |
| Demographic + matched talk | 1,366 | 110 | 8.05% | 99 | 13.50% | 32.35% |

The net gain of 12 middle hits over matched talk equals the gain on seed 3003 alone. The combined arm had
233 hot launches at or above the unshifted commercial threshold versus 190 with matched talk. Those records
accounted for 59 versus 41 middle hits. Below the threshold the count fell to 51 from 57. No below-median
draw reached #40 in any arm. The releases differ between simulations, so these counts cannot identify individual
records moving between bands.

As a sensitivity check, multiply each arm's #11–#40 rate within each of the four draw bands by that band's
mean launch count across arms, then sum. This gives 105.6 middle hits for demographic talk versus 103.6
for matched talk and 108.5 for no talk. The adjustment is descriptive. Keep the feature experimental.
Next, hold the launch slate, region, buyer mix and exposure fixed and replay the same records with genre
taste and performer appeal toggled separately. Check conversion and listener response just below the threshold
before changing coefficients or running a larger simulation.

#### Identical-release replay (2026-12-12)

Run from the project root with a fresh tag for each run.

```powershell
SimTools/RunCellChannelScreen.ps1 -Arms demo -Seeds 1001 -Weeks 8 -TagSuffix '-check8' -Replay
python SimTools/cell_response_replay.py SimLogs/followup-cell-mh067-demo-check8-replay-requests-1001.log
```

The live path uses both shifts. At the first week-one broad response in each region, score neither,
genre alone, performer alone and both against the same launch draw, exposure, buyer mix and familiarity.
Only the live path feeds subsequent weeks. The regional CSV reports broad purchase and listener fit
multipliers and the share of buyer weight above the connection threshold. The title-wide cap still uses
the unshifted draw. Average regions equally per release, then releases equally. Interaction is both minus
the two isolated scores plus neither. The replay measures immediate response, not realized sales or chart moves.

The no-talk pilot covered 653 launches in weeks 2–8 across seven regions. Both error logs were empty and
the compressed records file matched the same run without replay byte for byte. Among the 33 releases
starting more than zero and at most .20 standard deviations below their threshold, the means were

| Shifts | Broad conversion | Listener fit | Connected buyer weight |
|---|---:|---:|---:|
| Neither | 1.21762 | 1.90424 | 0% |
| Genre | 1.21794 | 1.90466 | 4.35% |
| Performer | 1.27132 | 1.98846 | 9.53% |
| Both | 1.26996 | 1.98453 | 11.90% |

Genre taste moved some groups across the threshold while its opposing shifts largely cancelled in
average fit. This is one short seed across all acts, with no restriction to recent hitmakers.

#### Follow-ups below the median (2026-12-12)

Run `python SimTools/cell_followup_threshold.py --arm talk5-like15-demotalk` on the four archived
105-week runs. Repeat with `off`, `demo` and `talk5-like15-matched`. This uses the same recent-hit
definition and reconstruction of the national draw as `cell_response_screen.py`. A previous record
first reached the Top 40 in the preceding 13 weeks. Launches run from week 2 through 79. Peaks
cover the first 26 weeks. Each arm has its own slate, with some records shared between runs.

| Below-median follow-ups | Launches | Hot 100 | Best rank | Week one tied or set peak units |
|---|---:|---:|---:|---:|
| No talk | 657 | 186 | 58 | 639 |
| Demographic | 673 | 195 | 54 | 646 |
| Matched talk | 696 | 205 | 52 | 666 |
| Demographic + matched talk | 661 | 181 | 53 | 639 |

Among the 767 chart entries, the highest ratio of chart points to that week's #40 was .680.
The 2,590 opening peaks out of 2,687 launches refer to units, not rank. In the combined arm
139 below-median singles launched with at least 100,000 fans, 103 charted and 133 peaked in
units in week one (ties included).

The following comparison uses the combined arm. Each row is a separate median except counts.
Broad intent includes strangers and people who know only the name. Attached intent includes
likes, ordinary fans and priority demand. Request support counts releases receiving at least
one supported result among releases with a logged request evaluation.

| Measure | −.35 ≤ z < 0 | 0 ≤ z < .36 |
|---|---:|---:|
| Releases | 183 | 215 |
| Launch fans | 53,701 | 54,001 |
| Buyer share knowing name | 31.4% | 30.0% |
| Regions exposed in week one | 7 | 7 |
| Week-one broad intent | 304 | 763 |
| Week-one units | 2,054 | 2,098 |
| Week-four broad intent | 1,269 | 4,450 |
| Week-four attached intent | 2,292 | 2,435 |
| Week-four units | 522 | 954 |
| Request support | 13/70 | 50/97 |
| Top 40 | 0 | 12 |

These are different records. They locate the divergence without measuring the causal effect of
changing any switch. In seed 3003, Shining Loneliness (gen_3968, z = −.058) followed a #1 and
peaked at #53. Demand rose from 34,154 to 44,168 between weeks one and four. Priority units fell
from 5,582 to zero and total units from 9,653 to 5,817. Only 35 of 661 below-median follow-ups
had both rising demand and falling sales over that interval. Most failures start earlier in demand.

The public threshold is +1.036. Even the most favorable demographic offset is at most +.70.
The stranger familiarity adjustment starts only above a group's zero draw, while recognized
listeners already respond on a lower threshold. A single regional buyer mix weights every
relationship to the act. A useful next replay would retain each group's share of the people
who know the act, like it or follow it, and separately test the request formula. Compare weeks
one through six through retail clearing, holding launch inputs and competing intent fixed.

#### Audience experiments (2026-12-12)

Use `SimTools/RunCellChannelScreen.ps1 -Arms demo -Seeds 1001 -Weeks 8 -TagSuffix '-aud8' -Replay`
and add these switches cumulatively. All three default off. Each changes the run name.

* `-Relationships` preserves the ledger's separate strangers, knows-only, likes-only and fans by
  segment and birth cohort, then normalizes each distribution over cohort and sex. Sex within a
  segment and cohort is estimated from exposure. Knowledge in excess of measured hearing spreads
  over the remaining population. Likes and fans inherit the known sex mix within that segment
  and cohort. These are launch snapshots. The ledger does not track the sex of actual fan recruits.
* `-GroupDraws` keeps the song and performance and replaces one third of the residual national taste
  variance with a record-specific cohort and sex draw shared across regions. At default settings
  variance shares are .2 song, .2 performance, .4 shared taste and .2 group taste. Pairwise
  correlation is .8 before deterministic taste and performer shifts. All four replay combinations
  share the group draws. The national draw still determines title-wide caps.
* `-Enthusiasm` computes a separate station response per contact from quality, regional taste,
  group response and launch attachment. It uses .0072 at quality .7 and unit response, weights
  likes by 1.5 and fans by 2, and uses the smooth request probability. These are provisional.
  The replay's listener column remains the broad fit multiplier. Use listener-requests for actual
  request evaluations. Old snapshots without buyer weights keep the purchase-based rate.

Seed 1001, eight weeks, no talk. Counts cover all post-opening launches. A crossing means
positive buyer weight above the threshold in at least one region with both deterministic shifts.

| Cumulative experiment | Releases | Below-median releases crossing | Supported station evaluations |
|---|---:|---:|---:|
| Original demographic | 653 | 0/331 | 5/45 |
| Add relationships | 655 | 0/322 | 6/44 |
| Add group draws | 659 | 9/332 | 4/49 |
| Add enthusiasm | 659 | 9/334 | 27/47 |

In the last run the mean connected buyer weight across below-median records was only 0.168%.
Releases and station trials diverge between runs. The jump in request support warrants separate
calibration of the rate and smoothing. These pilots do not establish changes in follow-up chart peaks.

**Budget sensitivity.** After the default follow-up threshold analysis, run
`python SimTools/cell_budget_probe.py`. Within each region and week, estimate ordinary attached
purchases proportionally, then redirect a fraction of broad purchases to remaining likes and
fans in proportion to unmet intent. Limit increases by starting stock and serviceable demand.
Hold priority units and total cleared singles fixed. This estimates a relationship-based reserve.
Actual age and sex of buyers are unavailable in the archive. No chart or inventory feedback is simulated.

| Broad purchases offered | Mean peak units, 661 below-median follow-ups | Units displaced across four runs |
|---|---:|---:|
| 0% | 2,298 | 0 |
| 5% | 2,490 | 5,611,005 |
| 10% | 2,657 | 10,518,611 |
| 20% | 2,935 | 19,630,685 |

#### Persistent fan composition and paired response tests (2026-12-12)

With relationships enabled, fan composition now persists by artist, region, segment and birth
cohort. Store the female fraction and derive the male complement. At first launch, existing
fans without a split inherit the known mix. New fans use each cohort's relative stranger and
knows-only purchase intent by sex, shared across the record's routed segments. Without usable
response data the recruitment prior is 50/50. These are modeled shares, not identified buyers.
Proportional losses preserve the fraction. Member departures and landings transfer cohort shares
weighted by heads. At launch the split is bounded by each sex's reach. Likes-only and knows-only
share the remaining recognized audience.

Run the paired test from the project root with a fresh tag.

```powershell
SimTools/RunCellChannelScreen.ps1 -Arms demo -Seeds 1001 -Weeks 16 -TagSuffix '-fan16' -Replay -Relationships -GroupDraws
python SimTools/cell_disagreement.py SimLogs/followup-cell-mh067-demo-fan16-relationships-groups-replay-requests-1001.log
```

The test holds station contacts, random numbers and releases fixed. It reproduces the live request
probabilities and group crossings before comparing alternatives. The shared song and performance
retain 40% of variance together. Group variance comes out of the other 60%.

| Group variance | Any crossing among 672 below median | Mean connected buyer weight below median | Mean connected weight among 219 originally above threshold | Recent-hit follow-ups crossing below median |
|---|---:|---:|---:|---:|
| 0% | 0 | 0% | 99.05% | 0/39 |
| 20% | 19 | 0.17% | 69.83% | 2/39 |
| 30% | 73 | 0.79% | 62.12% | 7/39 |
| 40% | 148 | 1.89% | 54.75% | 9/39 |
| 60% | 371 | 8.16% | 31.32% | 22/39 |

Only one of the 39 recent follow-ups connected with at least 10% of buyer weight at 30% variance.
Raising disagreement also fragments audiences for strong records. All regions have equal weight.

| Request signal | Original cutoff | Smooth response |
|---|---:|---:|
| Purchase intent | 20/115 | 44/115 |
| Enthusiasm | 19/115 | 63/115 |

With the cutoff, enthusiasm retained 10 of the original 20 supported trials and added 9.
Use `-GroupDraws -GroupVariance .3` and `-Enthusiasm -RequestCutoff` for a live candidate.
Omitting the cutoff keeps the earlier smooth experiment. One seed and fixed inputs cannot
establish the effect on subsequent station decisions or 26-week peaks.

#### Four-seed live comparison, 105 weeks (2026-12-12)

The candidate adds persistent relationship mixes, 30% group variance, enthusiasm and the
original request cutoff to the archived demographic control. Both omit peer talk.
All eight logs had completion markers, empty error logs and complete charts.

```powershell
SimTools/RunCellChannelScreen.ps1 -Arms demo -Seeds 1001,2002,3003,4004 -Weeks 105 -Relationships -GroupDraws -GroupVariance .3 -Enthusiasm -RequestCutoff
python SimTools/cell_candidate_screen.py
```

Use launches in weeks 2–79, follow each for 26 weeks and count a recent hit when a prior
single first reached the Top 40 in the preceding 13 weeks. Units cover Hot 100 weeks only.
New signings use launch career state. Radio counts cover the full simulation.

| Seed | Recent Top 40, control | Recent Top 40, candidate | Candidate below median reaching #40 or better |
|---|---:|---:|---:|
| 1001 | 46/345 | 38/317 | 2 |
| 2002 | 39/311 | 40/331 | 1 |
| 3003 | 53/359 | 61/346 | 2 |
| 4004 | 47/333 | 52/340 | 2 |

| Measure | Control | Candidate |
|---|---:|---:|
| Recent follow-ups reaching Top 40 | 185/1,348 (13.72%) | 191/1,334 (14.32%) |
| Recent peaks #11–40 | 99 (7.34%) | 87 (6.52%) |
| Recent peaks #1–10 | 86 (6.38%) | 104 (7.80%) |
| Recent follow-ups' share of chart units | 11.98% | 13.30% |
| Below-median recent Top 40 | 0/673 | 7/677 |
| New signing Top 40 | 955/23,030 (4.15%) | 963/24,167 (3.98%) |
| New signing Top 10 | 414 | 402 |
| Mean of seed medians, peak weekly units of Top 10 singles | 63,125 | 61,706 |
| Supported station trials | 1,444/6,987 | 1,406/6,761 |

The seven national draws ranged from −.342 to −.016. Peaks were #40 and #22 on 1001, #30
on 2002, #35 and #29 on 3003, #27 and #9 on 4004. All spent 2–7 weeks in the Top 40.
At or above the national threshold the #11–40 count fell from 54/205 to 30/184. Below
that threshold it rose from 45 to 57. At common pooled weights for the four draw bands,
recent Top 40 rates were 13.46% and 14.55%, and #11–40 rates were 7.23% and 6.58%.
The launch slates differ. The combined experiment cannot attribute changes to individual switches.
Keep experimental and isolate the effect of group variance on stronger follow-ups.

#### Demographic disagreement and earned affinity (2026-12-12)

All six models use persistent fan demographics, separate relationship mixes, independent
enthusiasm, the original request cutoff and no peer talk. Each has four completed 105-week
runs with empty error logs. Reuse the 30% runs above. For each other setting run the same
command with `-GroupVariance .15`, `.20` or `.25`. Repeat .25 twice, adding only
`-GenreVariance` or only `-ActAffinity`. Score with
`python SimTools/cell_fame_screen.py --profiles genre affinity`. The comparison uses the
same launch window and recent-hit definition as above. Files in SimLogs have prefix cell-fame.

| Model | Recent launches | Top 40 | #11–40 | Top 10 | Top 40 below median | Top 40 weeks | New signing Top 40 rate |
|---|---:|---:|---:|---:|---:|---:|---:|
| 15% | 1,367 | 175 (12.80%) | 87 | 88 | 2/704 | 1,399 | 3.90% |
| 20% | 1,374 | 195 (14.19%) | 91 | 104 | 2/670 | 1,637 | 3.98% |
| 25% | 1,392 | 192 (13.79%) | 97 | 95 | 7/702 | 1,535 | 4.04% |
| 30% | 1,334 | 191 (14.32%) | 87 | 104 | 7/677 | 1,586 | 3.98% |
| Genre | 1,321 | 199 (15.06%) | 91 | 108 | 4/646 | 1,726 | 3.84% |
| Affinity | 1,371 | 209 (15.24%) | 113 | 96 | 6/669 | 1,661 | 3.95% |

The 25% setting retained seven below-median hits while producing more #11–40 hits than
the other uniform settings. The 30% setting led the uniform arms on overall follow-up hit rate.
There is no clear optimum. New signing rates include uncharted releases.

**Genre experiment.** Raise group variance to 35% for Teen Pop, girl groups (including the
tag), British Beat, British Invasion and Bubblegum. Lower it to 15% for Easy Listening and
Traditional Pop. Keep 25% elsewhere. The variance comes out of shared taste, preserving
song and performance variance. Genre is a coarse proxy for musical style. Style reports group
by primary genre. The paired result for all recent follow-ups was +0.046% in mean launch
broad response. On separate live slates, youth follow-ups had 20 middle hits versus 11 at
uniform 25%, but other styles outside the two targeted sets had 58 versus 74. Keep optional.

**Act profile.** Store affinity alongside recognition in the artist's regional CellKnows data.
Each birth cohort and sex learns from local radio plays per person, weighted by format and
daypart. The signal is the group's launch shift minus the unweighted group mean for that title,
clipped to ±1. This captures relative preference even for a weak record. Eight plays move
the profile halfway to the signal. Unrefreshed affinity halves over 52 weeks. Freeze up to
±.35 standard deviations times sound continuity for the next single. This affects purchase
response, listener enthusiasm and group buzz where enabled. The learned signal excludes
previous affinity so it cannot directly reinforce itself. Chart rank gives no direct bonus.
These settings are provisional. The profile belongs to the act, and regional exposure and
birth cohorts determine where it persists. It does not transfer with a departing member.

For each profile run FAME_PAIR compares the same first-week record and regional audience
with and without the treatment, before market clearing. Across recent follow-ups affinity
raised average broad fit by 0.363% and by 0.832% for youth styles. It raised fit on 697
releases and lowered it on 466, using a 1e-7 tolerance. Full chart outcomes also incorporate
different releases and feedback. The 16 extra middle hits break down as +14, +4, +1, −3
by seed. Of the net 16, 13 came from above-threshold launches. Adjusted to common national
draw-band weights across the six settings, middle-hit rates were 7.89% with affinity and
6.92% at uniform 25%. Treat the result as exploratory pending new seeds and a run covering
British Invasion-era releases. These runs span 1960–61.

#### Where established acts lose follow-ups (2026-12-12)

Run `py SimTools/cell_fandom_screen.py` against the four 25% affinity runs above and
the recovered Hot 100. Outputs are SimLogs/cell-fandom-entries.csv and
SimLogs/cell-fandom-launches.csv. No changes to simulation behaviour.

**Chart entries.** Count earlier distinct Top 40s strictly before debut, starting with
the first chart, including opening inventory. Compare debuts in weeks 53–93 of each
series and score their first 13 weeks. History uses printed artist and title, simulation
uses IDs. These are observed histories with a common time limit, not lifetime hit counts.

| Earlier hits | Historical Top 40 | Sim Top 40 | Historical #11–40 | Sim #11–40 |
|---|---:|---:|---:|---:|
| 2 | 25/58 | 73/293 | 16/58 | 39/293 |
| 3 | 8/34 | 30/133 | 4/34 | 14/133 |
| 4+ | 66/100 | 21/73 | 46/100 | 5/73 |

At 4+ both median debuts are #79. Top 10 rates are 20% and 22%. Even excluding all
same-act same-week multiple debuts leaves 54/80 historical hits. Sim conversion by seed
is 6/22, 5/14, 4/20, 6/17. There are also far fewer opportunities at this career stage
per run (18.25 entries versus 100). Earlier conversion, release cadence, paired sides
and persistence of successful acts all warrant checking. The weak result at two priors
and small sample at three argue against coding a threshold at four. Entries from one
act are correlated and history covers only one period.

**Launch evidence.** Separately use weeks 2–79, 26 weeks of follow-up, priors counted
at release and no recency requirement. At 4+ priors 39/40 entered and 11/40 hit.
Medians across releases follow. Retention is calculated per release first.

| Measure | 29 misses | 11 hits |
|---|---:|---:|
| Recognise act | 56.7% | 55.8% |
| Aware of record at launch | 35.9% | 34.9% |
| Fans | 150,080 | 161,152 |
| Paired broad response change from affinity | +1.01% | +1.18% |
| Opening priority sales | 4,498 | 4,830 |
| Opening total sales | 5,281 | 5,545 |
| Week 4 attached intent | 8,593 | 13,859 |
| Week 4 broad intent | 11,936 | 87,251 |
| Week 4 sales | 2,380 | 13,669 |
| Week 4 sales / opening sales | 43% | 199% |

20 misses and no hits peaked in units at launch. Only one miss reached 80% of
the #40 points cutoff. All 16 negative national draws missed. Only 10 of the 40
launches were youth styles, with three hits. Early request support appeared on
4/29 misses and 1/11 hits. Only 15 records had a logged test in weeks 1–4.
These are associations. Week-four broad demand already includes feedback.

**What the fame profile remembers.** Median recognition rises from 23.5% at one
prior to 56.4% at 4+, and fans from 48k to 151k. The fan-weighted affinity shift
averaged across regions is still small (median +.016 at three and +.014 at 4+).
ArtistFanbase recruits from new purchases scaled by quality and capacity. Returning
buyers can leave after weak records but repeat buying earns no extra commitment.
FanAttachment sets 20% die-hards everywhere in this screen. At full continuity
45% of that pool divided by three gives opening priority intent of 3% of fans.
Weeks two and three depend on this record's fan commitment, then priority ends.
SingleCommercialFit.EnthusiasmRate weights fans twice and likes 1.5 times per
contact. It shares the national draw with purchase response. ChartManager allocates
priority first, then ordinary demand competes for the remaining regional budget.

**Proposed test.** Keep all six settings above fixed. First log act × region × birth
cohort × sex exposure, signed affinity, fan density, returning purchases and unfilled
fan intent by distinct single. Current fan-cells aggregates acts, so these archives
cannot establish whether the same teenage audience repeatedly buys. Estimate a
committed subset of existing fans from repeated above-average local response on
different singles and returning demand per exposed fan. Shrink sparse estimates,
decay with inactivity and dilute with new recruits. Keep preference and commitment
separate so a well-liked flop can retain a following. Avoid using chart rank as input.

Compare the current arm with (1) redistributing the same expected priority purchases
across cohorts and weeks 1–6 by earned commitment, (2) letting concentrated committed
fans generate more requests per contact at the original cutoff, and (3) both. Track
unfilled demand, displaced sales and unique buyers to detect rationing or double
counting. Compare with a recognition-only arm on the same launch snapshots. Then
run fresh seeds over longer careers, including the British Invasion. Look for more
#11–40 outcomes and sustained sales on middling draws without inflating Top 10s,
crowding out debuts or requiring all youth acts to develop intense followings.

#### Fandom and recognition experiments (2026-12-12)

Run `SimTools/RunFandomScreen.ps1` then `py SimTools/cell_fandom_arms.py`.
The launcher reuses completed batches. The scorer uses the four archived affinity controls
and four 105-week runs per treatment (1001, 2002, 3003, 4004). All 20 scored runs have
empty error logs and complete charts. The first sustain batch was invalid because retail
stopped accepting priority at week three. Use sustain-fixed. The interrupted calls batch
is excluded in favour of calls-retry. Outputs use the SimLogs/cell-fandom-arms prefix.

**Implementation.** These are opt-in sensitivity tests. At week four of each release
the regional share of launch fans who have bought the single, capped at 15% and divided
by .15, supplies evidence for each birth cohort and sex. Weight by relative taste plus
affinity, local fan concentration and heads/(heads+50). Retain 80% of prior strength and
add .45 × remaining capacity × evidence. Decay with a 52-week half-life and dilute
when the group grows. This estimates group commitment from regional purchases. It cannot
identify individual repeat buyers. Fan-weighted mean commitment among regional launches
with memory was about 14% in each learning arm.

* A (sustain) shifts .36 × committed share out of the opening .45 schedule weight,
  adding .12 × committed share to each of weeks 4–6. The schedule sums to the same
  weight before inventory, rounding, depletion and feedback.
* B (calls) increases request weight for committed fans from 2 to 10 per contact.
* C (both) combines A and B. The request cutoff stays fixed throughout.
* D (known) increases regional recognition p to p + .5p(1−p) at launch, drawing from
  strangers without directly changing likes or fans. No new commitment mechanism.

**Entries.** Same weeks 53–93 and 13-week observation as above. Last three columns
are restricted to entries with four or more previous hits.

| Arm | Top 40, 3+ | Top 40, 4+ | #11–40, 4+ | Top 10, 4+ |
|---|---:|---:|---:|---:|
| Control | 51/206 | 21/73 | 5/73 | 16/73 |
| A | 38/161 | 12/59 | 5/59 | 7/59 |
| B | 43/187 | 12/66 | 5/66 | 7/66 |
| C | 41/177 | 14/60 | 6/60 | 8/60 |
| D | 58/200 | 28/62 | 12/62 | 16/62 |
| Historical | 74/134 | 66/100 | 46/100 | 20/100 |

D improved 4+ conversion in all four seeds (5/9, 7/13, 12/27, 4/13 versus 6/22,
5/14, 4/20, 6/17). At exactly three priors D had 30/138 versus 30/133. The 4+
opportunity count remained low. New signing Top 40 rates ranged from 3.95% to 4.01%.

**Launches.** Weeks 2–79 with 26 weeks of follow-up, including uncharted singles.
For 3+ priors median week-four/opening units were 37%, 58%, 42%, 49% and 52%
in control/A/B/C/D order. A sustained demand but conversion did not improve.
D raised median 4+ recognition from 56.4% to 69.6%, with median opening units
5,324 versus 5,326. D had 22/54 hits versus 11/40. However, 30/54 draws were at
least .36 versus 16/40. Weighting the four national draw bands by control frequencies
reduces the D advantage from 40.7% versus 27.5% to 29.8% versus 27.5%. At 3+,
adjusted rates were 23.6% versus 21.1%. No negative draw hit among D's 87 launches
with 3+ priors. Broader recent follow-ups had 203/1,377 hits in D versus 209/1,371
in control. These are different release slates, with small samples and repeated acts.
Keep the control and test recognition on identical release snapshots before adopting D.

#### Following the same acts and repricing the same singles (2026-12-12)

**Recognition spreads beyond the first audience.** Run `py SimTools/cell_recognition_path.py`
on the four archived affinity controls. Use weeks 2–79, including uncharted launches.
For each act within a seed, fix its core as the age × sex group with highest recognition
at its first observed post-hit launch. This is a proxy for reach. The archive has no
individual fan identities. Weight by persons across races and, outside the core, across
the other five groups. The percentages here measure exposure memory among people 12+.
The buyer ledger includes opening recognition, likes and fans and weights people by
their buying population. The two percentages answer different questions.

| Prior Top 40s | Launches | Acts | Core | Other groups | Age 30+ | Buyer ledger |
|---|---:|---:|---:|---:|---:|---:|
| 1 | 2,683 | 1,072 | 26.9% | 17.5% | 15.2% | 23.5% |
| 2 | 585 | 262 | 43.1% | 29.8% | 26.4% | 38.2% |
| 3 | 164 | 76 | 53.8% | 37.9% | 33.4% | 47.7% |
| 4+ | 40 | 21 | 63.8% | 46.4% | 40.9% | 56.4% |

Medians across releases. Among the 19 acts observed at both one and four hits,
every act gained outside its initial core. The median paired increase from the first
observation at each stage was 35.5 percentage points outside and 32.0 points at
age 30+. The fixed age comparison avoids choosing the strongest group on a noisy
first observation. At four or more priors, the ten youth-style releases from five
acts had median 42.9% recognition among people 30+.

Compare consecutive release weeks for the same act, collapsing simultaneous singles.
When exactly one additional title reached the Top 40 between observations, median
outside gains were 9.4, 7.8 and 6.6 points from one, two and three prior hits
(252, 75 and 20 transitions). With no new hit, gains were 3.3, 1.9 and 1.1 points
(1,609, 323 and 88 transitions). Restricting gaps to 5–13 weeks gives 8.1 vs 3.1,
6.7 vs 1.9 and 6.5 vs 1.3 points. Airplay can produce both familiarity and hits.
The data show broad growth with diminishing gains. They give no external target
for how many people should recognize any one act.

**Fixed-release experiment.** From PowerShell in the project root, after building,

```powershell
$screen = @{ Arms = 'demo'; Seeds = 1001,2002,3003,4004; Weeks = 105
    Relationships = $true; GroupDraws = $true; GroupVariance = .25
    Enthusiasm = $true; RequestCutoff = $true; ActAffinity = $true }
& .\SimTools\RunCellChannelScreen.ps1 @screen -Fandom audit
py SimTools/cell_purchase_replay.py
```

Reuse completed runs. Audit learns commitment but spends none. For each region and
each of the first six weeks, price the same audience and song with the actual
demographic draws, exposure cap, affinity and hearing. Keep record awareness and
the like and fan response fixed in the broad purchase tests. Cold removes both
the knows-only advantage and familiarity spillover to strangers. Wider repeats D's
recognition increment for purchase conversion alone. Everyone gives the whole
broad audience the knows-only hearing. Mild and strong lower the knows-only
threshold by .25 or .50 times sound continuity, leaving strangers unchanged.

The replay keeps deliveries, withdrawals, the weekly regional singles purse and
the original media adjustment in units. Reapply jitter and physical limits, carry
stock changes forward and settle priority before rationing ordinary sales. Deduct
extra seekers from ordinary fans and carry actual fan purchases forward. Older
releases share the residual budget as a block. They lack individual demand rows.
Hold airplay, survey samples and chart cutoffs fixed. Only observed chart weeks
have scores. A crossing means enough extra sales to clear the original cutoff
in a scored week. It cannot establish a new peak, debut or subsequent chart run.

**Replay results.** In all four seeds the compressed chart, demand, recognition,
launch and market files matched the originals byte for byte. Reconstructing
ordinary allocation from the regional totals gave a mean absolute error of
0.165–0.171 units by seed, maximum 1.066 across seeds. Keeping the recorded
rounding residual made all baseline six-week sales totals exact.

Define an ordinary record as a national commercial draw from −.35 inclusive
to .36 exclusive, regardless of quality. Of 63 such releases with at least
three earlier Top 40s, two hit in the control. All 63 had six weeks of demand
and 48 had a chart score in that window. The other 15 remain unscored for
crossings. Median launch figures were 131,286 fans, 22.3% committed and
48.7% buyer recognition. Median six-week sales were 19,193. Each change below
is a median of paired changes, so columns need not divide into one another.

| Treatment | Broad intent change | Extra sales | Sales change | Week 4 / opening | New #40 crossings |
|---|---:|---:|---:|---:|---:|
| Control | — | — | — | 43% | 0 |
| Cold | −62.6% | −1,803 | −12.3% | 29% | 0 |
| Wider | +5.5% | +160 | +0.9% | 44% | 0 |
| Everyone familiar | +20.9% | +605 | +3.0% | 46% | 0 |
| Mild | +11.9% | +455 | +2.3% | 45% | 0 |
| Strong | +23.8% | +862 | +4.2% | 47% | 0 |
| Extra 25%, ordinary allocation | — | +583 | +3.2% | 45% | 0 |
| Extra 10%, priority | — | +2,473 | +13.2% | 48% | 0 |
| Extra 25%, priority | — | +6,071 | +32.8% | 54% | 0 |
| Strong + extra 25% priority | +23.8% | +7,117 | +38.3% | 56% | 0 |
| Rush, half strength | — | +7,697 | +41.2% | 60% | 2 |
| Rush | — | +13,836 | +82.0% | 79% | 9 |
| Slow diffusion | — | +15,188 | +84.8% | 149% | 4 |
| Faster diffusion (wave) | — | +15,149 | +86.6% | 213% | 4 |

The 10% and 25% treatments add that fraction of committed fans as seekers,
scaled by (.5 + .5 × sound continuity) and spread evenly over six weeks.
Existing recognition matters, but the next increment buys little. Strong
added median 9,268 broad requests for copies, of which 7,416 extra units
were serviceable, with just 862 additional sales. Raising ordinary intent
alone leaves most of it competing for a small remaining share of purchases.
The 25% comparison isolates how much first claim on that purse matters.

**Two models of anticipation.** Both leave opening collectors untouched.
From weeks 2–6 the interested pool equals 80% of committed launch fans times
this record's regional fan response and the same continuity weight. In weeks
2–3 divide attention across overlapping singles. This is an intentionally
strong sensitivity test. The 80% rate and diffusion parameters have no
independent historical calibration. No prior-hit count or chart rank enters
the rule. Settled extra purchases count toward depletion and are excluded
from the uptake evidence used to learn commitment.

* Rush schedules half the interested pool in week two, then a quarter, an
  eighth and so on. The half-strength replay uses a 40% pool. Unfilled
  attempts do not automatically roll forward.
* Wave uses the remaining interested pool times
  `1 − exp(−.10 × local record awareness − q × fraction of the pool already served)`.
  Only completed extra orders spread interest. The slow replay uses q = 2.
  The live candidate uses q = 3.5 to test a faster buildup through weeks
  three to five. Both stop after week six.

The 46 historical #11–40 entries with 4+ priors first made the Top 40 in
median chart week three, peaked in week 5.5 and spent four weeks in the Top
40 within the 13-week window. Just one peaked by week two. Rush gave more
fixed crossings but concentrated gains in week two. Wave's median gains
in weeks 2–6 were 1,009, 3,688, 7,486, 3,194 and −18 copies. Its four new
ordinary crossings were in two seeds, all on positive draws. The 44 later
ordinary releases in weeks 80–100 gave just one more wave crossing, versus
five for rush. Neither model crossed #40 for any of the 66 weaker draws
with 3+ priors in weeks 2–79. Neither produced a new #10 crossing there or
in the ordinary group.

There is a cost. Across the four 105-week markets, wave moved 23.34 million
copies, about 2.3% of total singles sales. Other observed rows gave up 2.82
million and the residual block gave up 20.52 million. These are gross weekly
transfers, so the same title can gain one week and lose another. Median
six-week sales on new signings fell 1.25%. Check actual new hits and chart
trajectories in the live model before drawing a balance conclusion.

**One round of recommendations.** The replay-only `relay` treatment lets each
filled wave purchase reach one other fan the next week. Divide by two for the
chance of acting on a recommendation, then apply the share outside the committed
group, response, continuity and available attention. Cap at the remaining fan
pool. These secondary buyers cannot recruit anyone. This added just one more
ordinary crossing in weeks 2–79 and two in weeks 80–100 compared with wave.
Gross transfers rose from 23.34 to 29.36 million. Keep the simpler mechanism
for the live test.

#### Live fandom tests (2026-12-12)

```powershell
& .\SimTools\RunFandomScreen.ps1 -Arms wave,circle -BatchSize 2
py SimTools/cell_fandom_arms.py --arms control wave circle
```

The launcher skips complete batches. The scorer writes `SimLogs/cell-fandom-hype-*`
including the ordinary-release and trajectory tables. Control uses the four
original affinity seeds. Each treatment lets sales affect the rest of the
simulation, including competing releases. These are different slates. Record
IDs are unsuitable for matching across live runs.

**Wave** uses the faster diffusion rule above. **Circle** replaces the flat 80%
eligibility rate with the estimated probability of encountering another regular.
Within each local birth cohort and sex, let f be committed fans, b be estimated
buyers. Use zero for f or b at most one. Otherwise take
`1 − (1 − clamp((f−1)/(b−1), 0, 1))^min(60,b−1)`. Weight by regulars and
sum across groups at launch. This tests whether local concentration can
spare new acts some competitive pressure. The 60 contacts are a scenario
assumption. The simulation does not observe friendships.

**Four-seed results.** The release comparison gives every launch in weeks
2–79 a 26-week window. The first five rows describe ordinary releases with
three or more prior hits. Week four retention is the median of the ratio
to opening units for each title. Uptake is the median fraction of launch
fans who bought by week six.

| Measure | Control | Wave | Circle |
|---|---:|---:|---:|
| Ordinary Top 40 | 2/63 | 12/59 | 12/56 |
| Ordinary #11–40 | 1/63 | 12/59 | 11/56 |
| Ordinary Top 40 for at least three weeks | 1/63 | 7/59 | 8/56 |
| Ordinary week four retention | 43% | 214% | 220% |
| Ordinary fan uptake | 9.3% | 22.3% | 21.8% |
| Weaker draws, 3+ priors, Top 40 | 0/66 | 1/71 | 0/72 |
| All draws, 3+ priors, Top 40 | 43/204 | 67/227 | 56/197 |
| All draws, 3+ priors, Top 40 at control draw weights | 21.1% | 28.1% | 29.6% |
| New signing Hot 100 | 10.20% | 9.39% | 9.89% |
| New signing Top 40 | 3.95% | 3.77% | 3.83% |
| New signing Top 10 | 1.67% | 1.56% | 1.56% |

Standardization uses the earlier four bands split at zero, .36 and the
public threshold. Circle's ordinary hits by seed were 2/18, 3/8, 5/17 and
2/13 against 1/21, 0/15, 1/10 and 0/17. Eight of the twelve circle hits
were in the Top 40 after the six-week boost expired. Three lasted only
one week. The new-signing Top 40 decline was present in all four seeds
for both treatments. Across the broader recent-hit sample, circle had
99 middle hits and 107 Top 10s on 1,341 launches versus 113 and 96 on
1,371 in control. The benefit is concentrated in established careers.

**Second-year entries with 4+ priors.** These count priors at chart debut
in weeks 53–93 and use the next 13 chart weeks including debut. As above,
timings and duration are for titles peaking at #11–40.

| Source | Top 40 | #11–40 | Top 10 | Median debut | First Top 40 week | Peak week | Weeks in Top 40 |
|---|---:|---:|---:|---:|---:|---:|---:|
| History | 66/100 | 46/100 | 20/100 | 79 | 3 | 5.5 | 4 |
| Control | 21/73 | 5/73 | 16/73 | 79 | 7 | 10 | 6 |
| Wave | 34/105 | 23/105 | 11/105 | 81 | 4 | 8 | 7 |
| Circle | 35/79 | 23/79 | 12/79 | 75 | 4 | 7 | 5 |

Both treatments produced 23 middle hits. Wave created more opportunities.
Circle came closer to historical duration and conversion and left more
room for new signings. Circle's 4+ middle counts increased in each seed,
from 2/22, 1/14, 0/20 and 2/17 to 7/19, 4/21, 5/26 and 7/13. At exactly
three priors it produced just 11/124 versus 14/133 in control. At two
priors it produced 38/306 versus 39/293. The shortfall in opportunities
remains large. History has 100 entries with 4+ priors in one period,
versus 19.75 per circle world.

#### Circle on fresh seeds (2026-12-13)

Freeze the circle settings after the four-seed comparison. Run two new
105-week controls and two circle worlds with seeds 5005 and 6006. To
reproduce from scratch use the same `$screen` settings above, set
`$screen.Seeds = 5005,6006`, then run the channel screen once without
`-Fandom` and once with `-Fandom circle`. To reuse the completed logs run
`py SimTools/cell_fandom_arms.py --arms control circle --seeds 5005 6006`.

| Fresh-seed measure | Control | Circle |
|---|---:|---:|
| Ordinary Top 40, 3+ priors, seed 5005 | 1/17 | 5/24 |
| Ordinary Top 40, 3+ priors, seed 6006 | 1/12 | 5/22 |
| Ordinary #11–40, 3+ priors | 1/29 | 8/46 |
| Ordinary in Top 40 at least three weeks, 3+ priors | 1/29 | 7/46 |
| Ordinary median six-week units, 3+ priors | 20,372 | 41,376 |
| Ordinary fan uptake, 3+ priors | 9.5% | 21.7% |
| All 3+ Top 40 at control draw weights | 17.7% | 27.8% |
| Second-year #11–40 entries, 4+ priors | 3/28 | 16/59 |
| New signing Top 40 | 468/12,007 | 445/12,007 |

Circle's 16 middle hits in the last entry comparison first reached the Top
40 in median chart week four, peaked in week five and spent four weeks in
the Top 40. Five lasted only one week. One weak launch with 3+ priors hit
in each arm. All four runs completed with clean error logs and no recorded
inventory, allocation or settlement violations.

**Decision.** Keep circle as the leading opt-in experiment. Across six seeds
it produced 22 ordinary hits on 102 launches from 70 acts, including 19
middle hits and three Top 10s. Control had four hits on 92 launches from
65 acts, split two and two. Hits came from 19 distinct acts with circle.
Circle improved ordinary conversion in every seed, though the samples are
small, acts repeat and live feedback changes the release pool. The gain
is strongest in the upper half of the ordinary band (18/60 vs 2/47).
Below zero within that band the comparison is 4/42 vs 2/45. A song still
needs a receptive audience.

Across the six second-year entry samples with 4+ priors, middle hits rose
from 8/101 to 39/138, still short of 46/100 historically. Across all launches
in weeks 2–79 the total number of Top 10s barely changed (1,010 to 1,007),
but fewer went to new signings (591 to 546). New signing Top 40 rates fell
from 1,415/35,959 (3.94%) to 1,360/35,922 (3.79%). Treat the displacement,
brief peaks and remaining shortfall in repeat-hit opportunities as open
balance issues. Before enabling by default, test longer careers and vary
the circle size against these outcomes. The inferred regulars and contact
rates are modeling assumptions, not measured repeat purchases.

#### Repeat attachment screen (2026-12-13)

```powershell
& .\SimTools\RunFandomScreen.ps1 -Arms repeat -Seeds 1001,2002,3003,4004,5005,6006 -BatchSize 3
py SimTools/cell_fandom_arms.py --arms control circle repeat --seeds 1001 2002 3003 4004 5005 6006
```

Repeat keeps Circle's 60 contacts. For each regional audience group, track
depth separately from the original commitment estimate. At week four add
the existing uptake evidence clipped to [0,1], capping accumulated depth
at three. The existing retention rule halves depth over 52 weeks and
dilutes it when the group grows. At launch multiply retained commitment by
`0.5 + 0.5 * min(1, depth / 2)` before counting regulars. One release
can earn at most 75% of Circle's commitment. Two retained credits restore
full weight. The discount does not feed back directly into stored strength.
The thresholds are assumptions. Uptake excludes rush purchases and is
attributed to groups from regional data. Individual buyers are unobserved.

Six paired seeds, 105 weeks each. Control and Circle reuse the archived
runs. Launch and debut windows match the Circle screen above.

| Outcome | Control | Circle | Repeat |
|---|---:|---:|---:|
| New signing launches | 35,959 | 35,922 | 35,896 |
| New signing Hot 100 | 3,649 | 3,468 | 3,546 |
| New signing Top 40 | 1,415 | 1,360 | 1,396 |
| New signing Top 10 | 591 | 546 | 605 |
| New signing Top 40 weeks | 13,311 | 12,572 | 13,010 |
| Ordinary Top 40 with 3+ priors | 4/92 | 22/102 | 7/87 |
| Ordinary Top 40 for 3+ weeks with 3+ priors | 2/92 | 15/102 | 6/87 |
| All 3+ Top 40 at control draw weights | 20.0% | 29.2% | 23.3% |
| Second-year #11–40 with 4+ priors | 8/101 | 39/138 | 13/105 |

Repeat gained 78 newcomer entries and 36 newcomer hits versus Circle.
New signing Top 40 counts rose on four seeds, tied on one and fell on one.
The 4+ middle rate fell on all six. For the first four it fell from 23/79
to 9/70, and for 5005 and 6006 from 16/59 to 4/35. History is 46/100.
The worlds generate different slates, so these are aggregate differences.

Among launches with at least one prior Top 40, weeks 4–6 priority units
per 1,000 launch fans fell from 3.12 to 1.18 after one earlier observed
single, 23.40 to 11.34 after two, 40.54 to 22.28 after three and 62.67
to 44.28 after four or more. Count all strictly earlier single launches
from week one, excluding opening stock. Release count is a proxy for
opportunities to learn. It does not measure depth directly.

**Decision.** Retain Circle as the leading opt-in candidate. The penalty
still costs 29% of late priority units in the longest release histories.
The same evidence affects both strength and depth, and reducing regulars
also lowers their chance of meeting. A narrower follow-up could discount
only the first unconfirmed response and restore Circle once a second
release confirms uptake in that group. No chart rank enters the rule.

All six Repeat runs completed with empty error logs and passed the market
and fan settlement checks. The commercial fit suite passed 108 checks.

#### Confirm pilot (2026-12-13)

```powershell
& .\SimTools\RunFandomScreen.ps1 -Arms confirm -Seeds 1001,2002 -BatchSize 2
py SimTools/cell_fandom_arms.py --arms control circle repeat confirm --seeds 1001 2002
```

Confirm halves retained commitment at launch until two releases each earn
at least 0.15 on the existing week-four evidence measure in the same region,
cohort and sex. The cutoff and half weight are pilot assumptions. Evidence
is attributed from regional uptake, not observed repeat buyers or a 15%
purchase rate. Below-threshold releases do not advance the count. A group
with zero heads at update loses its count. Otherwise confirmation persists
while underlying strength still decays and dilutes with audience growth.
Circle's 60 contacts and ordinary learning rule are unchanged.

Only Confirm ran new worlds. Both completed 105 weeks with clean error logs
and passed the existing market and fan settlement checks. The commercial
fit suite passed 110 checks. Same windows as the six-seed Repeat screen.

| Outcome | Control | Circle | Repeat | Confirm |
|---|---:|---:|---:|---:|
| New signing launches | 11,859 | 11,902 | 11,858 | 11,794 |
| New signing Hot 100 | 1,239 | 1,202 | 1,214 | 1,174 |
| New signing Top 40 | 485 | 465 | 458 | 478 |
| New signing Top 10 | 206 | 195 | 194 | 205 |
| Ordinary Top 40 with 3+ prior hits | 1/36 | 5/26 | 2/24 | 5/22 |
| Second-year #11–40 with 4+ prior hits | 3/36 | 11/40 | 1/36 | 8/39 |

Priority purchases in weeks 4–6 per 1,000 launch fans among acts with a
prior hit went from 2.69 under Circle to 0.85 under Confirm after one
earlier single, 23.81 to 13.75 after two, 40.94 to 35.49 after three and
57.69 to 58.56 after four or more. The early discount largely disappeared
in longer release histories. The live release pools differ.

| Seed | New Hot 100, Circle → Confirm | New Top 40 | New Top 10 | 4+ middle |
|---|---:|---:|---:|---:|
| 1001 | 610 → 576 | 232 → 244 | 98 → 106 | 7/19 → 3/18 |
| 2002 | 592 → 598 | 233 → 234 | 97 → 99 | 4/21 → 5/21 |

**Decision.** Keep Confirm opt-in. Pooled newcomer entry fell from 10.10%
to 9.95% even as Top 40 conversion among entrants rose from 38.69% to
40.72%. Seed 1001 accounts for 12 of 13 extra newcomer Top 40 hits.
The 4+ middle rate fell from 27.5% to 20.5%, below the historical 46%.
Two seeds give mixed evidence. Retain Circle as the reference and freeze
these settings for any wider comparison.

#### Confirm on four additional seeds (2026-12-13)

**The newcomer gain held up. The cost was fewer durable ordinary
established-act hits and fewer middle hits overall among 4+ entries.**
Keep Confirm as an opt-in compromise for further career testing. Retain
Circle as the comparison for established acts. No default changed.

The pilot build ran four more 105-week worlds with the same half weight,
0.15 evidence cutoff, two qualifying releases per local group and 60
contacts. The comparison reuses the two pilot worlds and archived Control,
Circle and Repeat worlds. All four new worlds completed with empty error
logs. All 24 runs passed the scorer's chart, market and fan checks.

```powershell
& .\SimTools\RunFandomScreen.ps1 -Arms confirm -Seeds 3003,4004,5005,6006 -BatchSize 4
py SimTools/cell_fandom_arms.py --arms control circle repeat confirm --seeds 1001 2002 3003 4004 5005 6006
```

**Additional seeds only.** New signing counts are for releases in weeks
2–79 followed for 26 weeks. Middle conversion uses entries in weeks 53–93
with 4+ earlier Top 40s at debut and best rank #11–40 over 13 weeks.

| Seed | New Hot 100, Circle → Confirm | New Top 40 | New Top 10 | 4+ middle |
|---|---:|---:|---:|---:|
| 3003 | 575 → 576 | 231 → 231 | 82 → 90 | 5/26 → 7/23 |
| 4004 | 589 → 572 | 219 → 233 | 96 → 95 | 7/13 → 3/14 |
| 5005 | 545 → 582 | 217 → 222 | 85 → 92 | 11/42 → 7/30 |
| 6006 | 557 → 584 | 228 → 231 | 88 → 97 | 5/17 → 7/27 |
| Pooled | 2,266 → 2,314 | 895 → 917 | 351 → 374 | 28/98 → 24/94 |

New signing Top 40 rates rose from 3.73% to 3.80% on 24,020 and 24,103
launches. Seed 4004 accounted for 14 of 22 additional hits. Ordinary
singles with 3+ priors at launch fell from 17/76 to 10/61 hits, including
12/76 versus 5/61 lasting three or more weeks. In the pilot both variants
had five ordinary hits and three lasting at least three weeks.

**Six seeds pooled**

| Outcome | Control | Circle | Repeat | Confirm |
|---|---:|---:|---:|---:|
| New signing launches | 35,959 | 35,922 | 35,896 | 35,897 |
| New signing Hot 100 | 3,649 | 3,468 | 3,546 | 3,488 |
| New signing Top 40 | 1,415 | 1,360 | 1,396 | 1,395 |
| New signing Top 10 | 591 | 546 | 605 | 579 |
| New signing Top 40 weeks | 13,311 | 12,572 | 13,010 | 12,803 |
| Ordinary Top 40 with 3+ priors | 4/92 | 22/102 | 7/87 | 15/83 |
| Ordinary Top 40 for 3+ weeks | 2/92 | 15/102 | 6/87 | 8/83 |
| All 3+ Top 40 at control draw weights | 20.00% | 29.15% | 23.33% | 28.80% |
| Second-year #11–40 with 4+ priors | 8/101 | 39/138 | 13/105 | 32/133 |

Confirm raised newcomer Top 40 rates on five seeds. The pooled count
recovered 35 of the 55 hits lost under Circle relative to control. Of the
35 extra hits, 33 peaked in the Top 10 and two at #11–40. Hot 100 access
still lagged control (9.72% versus 10.15%). Live release pools differ, so
these are aggregate changes. Total Top 10 titles also rose from 1,007 to
1,028 across all career states.

Priority units in weeks 4–6 per 1,000 launch fans among acts with a prior
hit went from 3.12 to 0.89 after one earlier single, 23.40 to 13.21 after
two, 40.54 to 34.31 after three and 62.67 to 59.49 after four or more.
Confirm preserved about 95% of Circle's late purchase rate in the longest
histories. Middle conversion still slipped from 28.3% to 24.1% versus
46% historically. Ten middle hits lasted only one Top 40 week in each
variant. Small samples and repeated acts limit the precision of the
comparison. A longer career test should track discovery and hit duration
separately before any default change.

#### Five-year regional spread, conversion and priority timing (2026-12-13)

**Keep the defaults. Test spread independently of demand.** A draw just
above zero unlocks regional spread. Even with all seven regions already
open, strangers respond more strongly to changes in the draw than
acquaintances do. Flattening the purchase quality curve cuts demand for
most of these established acts. Moving purchases earlier produces many
one-week crossings but does little for sustained hits.

Run `python SimTools/cell_career_conversion.py` on the archived 260-week
Circle and Confirm replays for seeds 1001, 2002 and 3003. The scorer
writes launch observations and summary CSVs under `SimLogs/cell-conversion-*`.
All six charts, market ledgers and recorded quality factors passed checks.
Each launch in weeks 2–235 has 26 weeks of chart follow-up. Count distinct
earlier Top 40 singles strictly before launch, including opening inventory.
The 124,610 launches include 820 ordinary singles (−.35 ≤ national draw
< .36) with at least three priors. The results below use these 820 unless
specified. Pooling describes the six worlds. Releases can share an act,
and the two arms develop different slates.

**1. Separate the launch footprint, spread and purchase cap.** In this
profile the launch and push weights and chart clock are off. The raw
national log factor exceeds the unexposed cap precisely above zero.
The public conversion kink is much higher, at 1.0364. Launch exposure
comes from home markets, reach and promotion. After launch, the national
chart, local sales and sustained station support require the first test.
Confirmed requests can spread on either side. Count arrivals observed
through age six, excluding scheduled future arrivals. Records withdrawn
early contribute only observed weeks.

| National draw within .10 of zero | Held regions opened at or below zero | Held regions opened above zero |
|---|---:|---:|
| All career stages | 85/12,721 (0.7%) | 1,994/12,565 (15.9%) |
| At least three priors | 6/180 (3.3%) | 80/141 (56.7%) |

Every below-zero arrival came through requests. For the 392 ordinary
launches with some region held, applying the logged uncapped listener
response to the same opening broad demand adds a median 116–254 intended
purchases across the four arm/sign groups. This isolates the direct cap
and leaves future clocks, contact, supply and competition unchanged.

**2. Already national at launch.** The other 428 ordinary releases had
all seven regions open from day one. Broad intent counts strangers and
people who know the act without liking or following it. Rates use total
aware buyer-weeks during ages 1–4. Fill measures nonpriority units sold
as a fraction of nonpriority serviceable demand, including ordinary fans.

| Measure | Draw ≤ 0 | Draw > 0 |
|---|---:|---:|
| Circle Top 40 | 12/84 | 30/104 |
| Confirm Top 40 | 13/108 | 29/132 |
| Three or more Top 40 weeks, pooled | 12/192 | 41/236 |
| Median launch quality | .753 | .756 |
| Median opening broad fit, equal regional weights | .679 | 1.096 |
| Median broad intent per 1,000 aware buyer-weeks | 8.40 | 15.45 |
| Median ordinary fill | 11.0% | 11.0% |

The positive side had a higher Top 40 rate in all six runs. These are
comparisons across the ordinary band. They do not demonstrate a jump in
buyer response at zero. At the group level, Stranger familiarity starts
continuously at zero and reaches full strength at .35. At full sound
continuity, acquaintances reach the plateau at .25. Both curves retain
the same upside beyond the public kink.

**Within-act check.** For each act with fully exposed ordinary singles
on both sides of zero in one world, take the pair closest in quality.
Break ties by the smaller release interval and then by record ID. No
chart outcomes enter selection. Of 56 pairs, 33 differ by at most .05
in quality. In those 33, the positive draw has higher opening fit in
27 pairs and more broad intent per aware buyer in 26. Mean intent per
1,000 rises from 12.45 to 22.70 with both ordinary fill rates near 11%.
The nonpositive side has 5 Top 40s and 2 durable hits versus 12 and 11
on the positive side. Tightening the quality gap to .025 leaves 15 pairs
and 1 versus 4 durable hits. Week-four priority also rises on average.
The records differ in release date, promotion and other inputs, so these
pairs cannot isolate the effect of the broad purchase curve alone.

For a paired comparison, reconstruct the group draws and verify their
connected weights against the live replay. Price the same buyer mix in
each region at national draws −.15 and +.15 with the same group residuals,
affinity, recognition and sound continuity. The median increase is 82.8%
with no familiarity, 72.6% for strangers and 41.0% for acquaintances.
Starting the Stranger ramp at −.20 and ending at .35 reduces its increase
to 68.1%. Lowering the acquaintance threshold by .25 times continuity
reduces its increase to 27.1%. These are per-buyer curve sensitivities.
The archive lacks separate group weights for strangers and acquaintances.
The larger acquaintance discount can put them ahead of the Likes threshold,
and the earlier purchase replay found little sales benefit from it.

**3. Quality and commercial fit multiply.** At fixed exposure and fit,
changing the broad purchase exponent from four to K multiplies intent by
`(quality / .68)^(K - 4)`. This leaves the relative fit gap unchanged at
equal quality. The absolute change grows with broad demand. For example,
among fully exposed Circle singles at quality .75 or above, exponent three
removes a median 4,655 intended purchases below zero and 11,582 above it
over weeks 1–4. The other quality effects, attached purchases, inventory,
chart and radio feedback are frozen. These are changes in intent before
market clearing.

| Fully exposed | Launches | Median total intent change at 3 | At 2 |
|---|---:|---:|---:|
| Quality below .68 | 75 | +1.3% | +2.6% |
| Quality at least .68 | 353 | −3.9% | −7.3% |

**4. Timing and duration.** The normal collector schedule ends at age
three. Move half of each region's filled wave purchases in weeks 5 and 6
one week earlier, limited by unused stock, or half in weeks 4 and 5 one
week later with their copies. Round down by region and preserve each
title's six-week sales there. Reprice existing chart observations with
the recorded survey multiplier and #40 cutoff. Of 820 releases, 599 have
at least one score in weeks 4–6. Off-chart weeks stay unscored. The
calculation holds other records, airplay, reorders and later chart paths
fixed. It cannot predict new chart entries or market displacement.

| Treatment | New crossings among misses | Existing hits lost | Hits lasting 3+ weeks |
|---|---:|---:|---:|
| Observed | — | — | 68 |
| Earlier | 50 | 0 | 65 |
| Later | 17 | 9 | 67 |

All 50 earlier crossings last one week. Among fully exposed releases,
23 of the 33 new crossings are on positive draws. Of the observed 109 hits, 67
still reached the Top 40 after week six. Track duration separately from
entry when screening a live change.

**Reproduction and opt-in probes.** The command below runs one new
five-year evidence test. Omit `-Probe` and `--probe` to reproduce the
reference configuration. Existing runs are protected from overwrite.

```powershell
$screen = @{ Arms='demo'; Weeks=260; TagSuffix='-career5'; Seeds=1001
    Relationships=$true; GroupDraws=$true; GroupVariance=.25; Enthusiasm=$true
    RequestCutoff=$true; ActAffinity=$true; Fandom='circle'; Replay=$true }
& .\SimTools\RunCellChannelScreen.ps1 @screen -Probe evidence
python SimTools/cell_career_conversion.py --arms circle --seeds 1001 --probe evidence
```

* `evidence` allows the existing sales, chart and station signals to
  schedule spread regardless of national draw. It preserves the initial
  footprint, delays, request route and regional cap until arrival.
* `q3` and `q2` select the existing purchase exponent probe.
* `advance` gives a wave with prior filled purchases a second chance in
  week four. For weekly chance p the combined chance is p + (1−p)p.
  It reads only prior settlements and retains the pool limit. Six-week
  volume can change in a live world. The fixed-volume calculation above
  only measures sensitivity to timing.

**Live verification, Circle seed 1001.** The nine-week control matched
all 26,530 demand rows in the five-year archive. The evidence run opened
93 below-zero regions across all career stages in that window (59 through
neighbouring stations, 33 through local stations and one through the
national chart). Control opened none. The advance run matched the first
nine weeks, then changed week-four intent in simulation week ten. In
weeks 11–13 the first substantial wave shifted from 53, 54 and 9 filled
orders at ages 4–6 to 85, 32 and 2. The test ran through week 18. All
short runs passed market, stock and fan limits. Both regional settings
passed 126 commercial fit checks. These runs verify the mechanisms only.
They are too short to evaluate career outcomes or newcomer displacement.

#### Can a different conversion curve sustain ordinary singles? (2026-12-13)

**A large direct increase in broad demand mainly extends existing hits.**
Run `python SimTools/cell_conversion_threshold.py` on the six five-year
archives above. The 428 fully exposed ordinary singles with three or more
priors include 84 hits, 53 of which lasted at least three Top 40 weeks.
The scorer writes `SimLogs/cell-conversion-thresholds.csv` and a summary.

For each title independently, increase stranger and acquaintance demand
by the same percentage across its first six weeks. Keep other intent,
priority purchases, weekly stock, survey weights, airplay and #40 points
fixed. Each additional order uses one copy of unused serviceable capacity
up to week-start stock. Recompute the title's share of the regional
nonpriority singles budget, including competing launches outside the
study window. Add the difference to recorded units to preserve rounding.
The largest absolute baseline allocation error was 0.56 units.

Find the smallest percentage that clears each scored week's gap. Credit
all observed Top 40 weeks in the 26-week window. For a single with one
Top 40 week, for instance, the second cheapest additional crossing gives
its three-week threshold. Of 344 misses, 31 lack a score in weeks 1–6.
Of the 313 scored misses, 272 cannot reach #40 even with enough orders to
use all available stock under this allocation. These limits apply to the
fixed path only. The calculation ignores shelf limits and jitter on new
orders, freezes later inventory instead of carrying extra sales forward,
and cannot create new chart entries, reorders or chart feedback.

| Additional broad intent | New Top 40s | Additional titles with 3+ weeks | Of those, previously misses |
|---|---:|---:|---:|
| 10% | 12 | 3 | 0 |
| 25% | 16 | 4 | 0 |
| 50% | 24 | 7 | 0 |
| 100% | 31 | 13 | 1 |
| 200% | 36 | 17 | 2 |

**Curve sizes.** Compare each relationship on the same replayed buyer
mix. Start Stranger familiarity at −.20 instead of zero, keeping .35 as
the endpoint. For acquaintances, reduce the threshold by .15 times sound
continuity, reaching the Likes threshold of .10 at full continuity.
The median Stranger lift is 8.6% on nonpositive draws and 5.2% on positive
ones. The corresponding acquaintance lifts are 18.8% and 11.2%. Applying
each title's standardized percentage to its entire broad audience as a
sensitivity check gives 9 and 12 new crossings respectively, but just 2
and 3 additional durable titles. All five durability results come from
seed 2002 across the two arms and all involve existing hits. The scenarios
overlap. Neither estimates the true relationship mix.

**Which limit matters?** Repeat the 50% stress test with one constraint
relaxed at a time. Supplying enough copies for the extra orders while
keeping the budget fixed gives 19 additional durable titles, including
five former misses. Keeping actual stock but filling every incremental
serviceable order gives 71, including 43 former misses. Both relaxations
are deliberately optimistic. In particular, the latter spends money
outside the observed budget. It measures how much ordinary rationing
suppresses the response. Before changing either curve, trace how much
of the remaining purchase budget goes to competing titles by release age
and how the normal and priority pools interact. Check displacement of
new signings under a fixed total budget.

#### Who gets the ordinary singles budget? (2026-12-13)

**The market has roughly nine serviceable orders per purchase.** Priority
changes who wins those purchases, especially in the first three weeks.
Most of the competing demand comes from singles already past week six.

Run `python SimTools/cell_market_clearing.py` after the threshold screen.
Outputs use the `SimLogs/cell-clearing-*` prefix. The six 260-week worlds
cover all 10,920 region-weeks. Use years 2–5 for the estimates below to
exclude opening inventory buildup. Pool units before dividing. This is a
market-wide rate, whereas the earlier 11% was a median across titles.

**Weekly national means.** ChartManager sets base capacity from regional
economic population × buying fraction × 1.34. In these runs the separate
album channel leaves the base available to singles. The off-chart Major
reserve divides the budget by 1.12 and the retail envelope scales the
remainder by .95, with rounding in each region. All 8,736 region-weeks
in years 2–5 exhausted this ceiling. No region had spare singles capacity
for spillover. Unused LP capacity stays in its own channel.

| Stage | Units |
|---|---:|
| Raw singles demand | 29,256,152 |
| Serviceable singles demand | 22,033,388 |
| Base capacity | 2,901,430 |
| After off-chart reserve | 2,590,562 |
| Cleared singles after retail scaling | 2,461,030 |
| Priority units within those sales | 157,945 |
| Remaining ordinary budget | 2,303,085 |
| Remaining ordinary orders | 21,875,443 |

Subtract priority from both sales and orders. Ordinary fill is **10.53%**.
It falls from 11.21% in year two to 9.94% in year five as serviceable
demand rises from 20.85M to 23.19M per week against the same capacity.
The East Coast fills 8.75% and the Rockies 20.84%. Priority takes roughly
6–7% of sales in every region.

**Competition by age.** Release ages 1–3 get 7.01% of all singles sales,
ages 4–6 get 14.13%, and older releases get 78.85% on 83.60% of orders.
The archive only identifies regional title demand through week six.
Subtract those rows from regional totals for the older pool. Use national
chart sales for the independent breakdown below. Rank is measured after
settlement, so these shares do not identify a causal effect of rank.

| Charting age | #1–10 | #11–40 | #41–100 | Share of all singles sales |
|---|---:|---:|---:|---:|
| 7–12 | 18.08% | 16.93% | 7.96% | 42.97% |
| 13–26 | 5.41% | 13.92% | 3.64% | 22.96% |
| 27+ | 0.01% | 0.03% | 0.05% | 0.09% |

**The value of priority.** Keep each serviceable order in its region
and week. Let it compete proportionally instead of buying first. Fill
would be 11.17% with equal treatment. In the observed allocation the
priority buyers gain 139,463 purchases per week over their proportional
share. Older releases absorb 117,399 of the displaced units. A title
with priority can still lose sales on its ordinary orders.

| Group in weeks 1–6 | Net effect of all priority as % of observed sales | Effect of priority at ages 4–6 alone |
|---|---:|---:|
| New signings | −0.71% | −1.40% |
| Established career state | +35.66% | +15.67% |
| Fully exposed ordinary singles with 3+ priors | +45.35% | +22.27% |

The late comparison leaves weeks 1–3 priority intact. The two columns
are separate experiments. New signings with no recorded priority lose
6.08% of observed sales under the full rule. Those receiving priority
gain 1.80%. The small pooled loss masks that difference. These figures
cover settlement weeks in years 2–5, including partial runs at the edges.

**Sensitivity.** Reducing the allocation weight of all serviceable orders
past week six by 10% while retaining priority moves 32,959 purchases per
week to younger releases. First-six-week sales rise 8.59% for new signings
and 4.14% for the fully exposed ordinary cohort. Every transfer balances
within a region-week. The proportional reconstruction differs from recorded
sales by at most 0.69 units per recent title-region-week in years 2–5.
These fractional comparisons hold demand, inventory and future chart
paths fixed. They cannot establish whether the older sales are excessive.
Before adopting an age penalty, examine repeat demand and the rank-driven
retail multiplier during weeks 7–12 and check the cost to chart longevity.

## Source check of the hours and music-share tables (2026-12-08)

Web search only; the primary issues on worldradiohistory.com are image scans with no text layer and need OCR.

**Hours (answer 1):**
- **Teen girls 2 hr 13 min: confirmed, with a different source.** *U.S. Radio*, June 1961, reports the Eugene Gilbert
  study for *Seventeen*: 4,532 teenage girls, a *median* of 2 hr 13 min of radio a day. The reviewer's Billboard
  attribution is wrong, the fielding year (1960 or 1961) isn't stated in the snippet, and the 2 hr 12 min "playing
  records" figure wasn't found. A median below a skewed mean means the mean is probably higher, which fits the heavy
  tier.
- **Adult morning concentration: supported.** Nielsen, March 1960: 31% of a week's in-home radio listening falls in
  weekday 6 AM–noon (*U.S. Radio*, 1960). That covers 30 of the week's 126 waking hours, so morning listening runs
  about 1.3× its share of hours. This fits the adult rows' 30–40% morning shares. In-home meters miss teens' transistor
  and car listening, so they say nothing about the teen rows.
- **Black multiplier: supported in direction, not in size.** There is no 1960s per-person comparison. What exists:
  - Pittsburgh 1968, 5.5 hours a day per Black *household* (no white figure in the same study);
  - a 1969 Negro Market study, radio as 39% of Black leisure media time against 15% for whites, a share of media
    time, not hours;
  - Jackson, MS, 1959 (*Sponsor*), 600 Black families: 51.3% listen 1–3 hours a day, 21% 4–6 hours;
  - mid-1950s *Sponsor*: 60.3% of Black Southerners over 12 tuned in on an average day.

  The Jackson split gives a median of 1–3 hours, near the white adult rows. Applied to everyone and every format,
  the ×1.4 isn't sourced. Keep it as an upper bound and check it against slice 1's race skew (Black cells know every
  act best), which says it is too high, or should apply only to Black-appeal formats.

**Music share (slice 4):**
- **Top 40 .75 is high.** A mid-1960s study of a typical Top 40 hour found about 12 songs, about 20 ad spots, about
  3 minutes of news, plus weather, time and contest announcements. At 2.5–3 minutes a song that is 30–36 minutes, a
  music share of .50–.60. A DJ's account of a mid-1960s station gives 5-minute newscasts at :00 and :30, 18 minutes
  of ads, and about 32 minutes left for music and patter: about .5.
- **Full Service .30–.55: plausible, not sourced.** CBS Radio promised affiliates "at least 10 minutes of hourly news
  weekdays" in 1965, so network full-service stations carried more talk than Top 40. No national figure turned up.
- **What changes if Top 40 goes to .55.** A uniform cut is undone by L (L .067 was set as .05 ÷ .75). Only the ratio
  between formats matters. At .55 the Top 40 / Full Service ratio drops from 1.4–2.5 to 1.0–1.8, and the teen/adult
  gap from slice 4 narrows. Don't change the table until the other rows have sources too: *Broadcasting* program
  logs, or the Routt–McGrath–Weiss *Radio Format Conundrum* (1978), which has format clock data for later years.

**Still unverified:** the teen daypart shares, Arbitron's summer midday index, the sex split for adults, peer rates,
Politz's quintiles, and the night-station table.

Sources: [U.S. Radio, June 1961](https://www.worldradiohistory.com/Archive-US-Radio/61/U-S-Radio-1961-Jun.pdf);
[U.S. Radio, 1960 volume (text)](https://archive.org/stream/usradio4196usra/usradio4196usra_djvu.txt);
[Waves of Empowerment (Yale)](https://economics.yale.edu/sites/default/files/black_radio_paper_april2021_ada-ns.pdf);
[U.S. Radio, Dec 1959](https://www.worldradiohistory.com/Archive-US-Radio/59/U-S-Radio-1959-Dec.pdf);
[Media & Culture: Top 40 format](http://digfir-published.macmillanusa.com/mediaculture9eupdate/mediaculture9eupdate_ch5_17.html);
[A 1960s DJ show](https://1547blog.blogspot.com/2016/01/a-1960s-dj-show.html);
[The Radio Format Conundrum (1978)](https://www.worldradiohistory.com/BOOKSHELF-ARH/Business/The-Radio-Format-Conundrum-Routt-McGrath-Weiss-1978.pdf).
