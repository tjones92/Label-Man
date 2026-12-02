# Group splits after a hit, and production teams

Two follow-ups to the youth-group repeat work (WriterSongStockDirective.md §8, §10):

- **A. The hit splits the group.** Hit money and credit strain the members, so the voice or the writer leaves.
- **B. Strong outside songs go to acts tied to a producer or writer team.**

This document records:
- the historical research for A;
- what the sim does today;
- what was built for A (`--voice-change`);
- a design sketch for B.

`--writer-song-stock` is **not** in the default profile. Name it on every run in this work. The departing writer's
unrecorded book only leaves with them when it is on.

## 1. History: did the hit split the group?

### 1.1 Method

This is a hand tally of youth vocal groups whose first big hit came in 1954–62, from memory plus spot checks. Adult
groups and instrumental combos are excluded. The spot-checked cases are listed in §1.4.

- The sample is the groups whose history is documented well enough to say who left and when: about 30 acts.
- It is not a census. Most one-off groups have almost no documented personnel history (Safaris, Ivy Three,
  Dreamlovers, Monotones, Elegants).
- Treat the rates as ±10 points.

### 1.2 Cases

**A core member left over tension: money, credit, a solo push or direction.**

| Act | First hit | Who left, when | Cause | After |
|---|---|---|---|---|
| Del-Vikings | "Come Go With Me" (early 1957) | Split into two groups about 4 months later | Under-age contract voided; members jumped to Mercury | Each version had one more hit, then nothing |
| Rosie & the Originals | "Angel Baby" (1960–61) | Broke up almost at once | Credit: the label put a bandmate's name on her song | One-off |
| Little Caesar & the Romans | "Those Oldies But Goodies" (1961) | Split by 1962 | Lead and talker fought over the billing; money dispute with the label | One-off |
| Penguins | "Earth Angel" (1954–55) | Left Dootone for Mercury | Royalties: no advances | Never charted again |
| Teenagers | "Why Do Fools Fall in Love" (1956) | Lymon went solo about 17 months later | Label pushed him solo | Group never recovered; Lymon's solo career faded |
| Chantels | "Maybe" (1958) | Arlene Smith left in 1959 | Solo career; label trouble; credit taken by the label owner | One modest hit without her (1961, #14) |
| Crests | "16 Candles" (1958–59) | Maestro left at the end of 1960 | Coed wanted him solo | Crests finished; Maestro had modest solo records |
| Dion & the Belmonts | "I Wonder Why" (1958) | Split in 1960 | Direction and money (Dion's heroin treatment is also cited) | Dion became a star; the Belmonts had two minor hits |
| Drifters (name owned by George Treadwell) | — | Whole group fired in 1958; Ben E. King left in 1960 | Money, both times | Kept hitting: Treadwell owned the name, and Leiber–Stoller stayed on the records |
| Jive Five | "My True Story" (1961) | Billy Prophet left within about a year | Solo career | Minor charting only |
| Platters | not a first hit | Tony Williams left in 1960–61 | Solo career | Mercury would not issue Platters records without him; the hits stopped |

**Lineup changes not caused by the hit.**

- Marcels: the white members left in 1961 after trouble touring the South as a mixed group.
- Fleetwoods and Five Satins: a member was drafted (the sim's draft covers this).
- Danleers: a new lineup by 1960, after Mercury dropped them.
- Capris: had already split before their record charted.

**No split within two years:** Shirelles, Marvelettes, Miracles, Tokens, Dovells (Len Barry left in 1963), Orlons,
Elegants, Monotones, Skyliners, Safaris, Dreamlovers.

### 1.3 What this says

| Measure | History (about 30 groups) | Sim (`wss104-onb1`, groups with a 1960 Top 10) |
|---|---|---|
| A core member leaves over tension before the follow-up single | about 2 of 30 (Del-Vikings, Rosie) | 0 of 49 and 1 of 50 |
| Lead or writer leaves within about a year of the hit | about 4–5 of 30 (13–17%) | 17 of 49 and 21 of 50 (35–42%) |
| Any member leaves at the first year-end after the hit | not countable, probably 25–40% | 35 of 49 and 41 of 50 (71–82%) |
| Lead or key member leaves over tension within about 2.5 years | about 12 of 30 (40%) | (104-week runs see only one more pass) |
| Voice leaves, the act carries on: does it chart again? | almost never, unless a manager owned the name *and* the production team stayed | the audience never notices |

1. **The split rarely comes between the hit and the follow-up.** The typical pattern is a hit, one to three
   follow-ups, then the lead goes 12–30 months later. Often the label pushed the solo move (Lymon, Maestro). So a split
   explains why one-hit groups had no *third* hit and why their names died. It does not explain the missing *second*
   hit.
2. **The sim splits Top 10 groups 2–3× too often**, and all at once at year end. In the year of the hit, edge strain
   saturates at 1.0 (median strain at departure is 1.0). Charted groups overall lose a member at 22%, close to the fit's
   ~10–20%. The overshoot is concentrated in *hit* groups: the success solvent (≤ .35) cannot absorb the credit and
   spotlight terms once `money` and `fame` reach 1.
3. **When the voice went, the act went.** The Drifters are the one clean exception, and their exception is B: the name
   belonged to the manager and the records belonged to Leiber–Stoller.

### 1.4 Sources (spot checks)

[Del-Vikings](https://en.wikipedia.org/wiki/The_Del-Vikings) ·
[Rosie and the Originals](https://en.wikipedia.org/wiki/Rosie_and_the_Originals) ·
[Little Caesar & the Romans](https://en.wikipedia.org/wiki/Little_Caesar_%26_the_Romans) ·
[Penguins](https://middleagemusicexpress.blogspot.com/2022/12/one-hit-no-more-chapter-2-penguins.html) ·
[Frankie Lymon](https://en.wikipedia.org/wiki/Frankie_Lymon) · [Chantels](https://en.wikipedia.org/wiki/The_Chantels) ·
[Crests](https://en.wikipedia.org/wiki/The_Crests) · [Belmonts](https://en.wikipedia.org/wiki/The_Belmonts) ·
[Jive Five](https://en.wikipedia.org/wiki/The_Jive_Five) · [Platters](https://en.wikipedia.org/wiki/The_Platters) ·
[Marcels](https://singers.com/group/Marcels) · [Danleers](https://en.wikipedia.org/wiki/The_Danleers) ·
[Silhouettes](https://en.wikipedia.org/wiki/The_Silhouettes) · [Elegants](https://en.wikipedia.org/wiki/The_Elegants) ·
[Skyliners](https://en.wikipedia.org/wiki/The_Skyliners)

## 2. A, built: `--voice-change`

**The gap.** `BandLifeService.Depart` takes a lead singer out of an act and `HireReplacement` puts a pool singer in.
After that, only `vocalPower` (in `RecalculateStats`) changes. None of the act's audience stores read the lineup:
recognition, momentum, `ArtistFanbase`, the media following, and the hit record behind the follow-up lane, act-record
fit and hype. So the follow-up launched as if nothing had happened.

**The switch.** `Systems/VoiceChange.cs`. Off by default; control `--no-voice-change`; `--voice-change-strength=` (default
.6) implies on.

When a departure takes the act's **only** lead singer and the act carries on (it did not dissolve, and the singer was
not drafted, jailed or injured), every audience store is multiplied by

`retained = 1 − strength × voiceShare`

- `voiceShare` = the leaver's share of the members' personal recognition, at least .5. The public knows the lead
  before it knows the name.
- A name-owned act (`LineupConstitution.NameOwned`, a Svengali-managed vocal group) takes 60% of that share.
- The stores: public recognition, momentum, fanbase heads (every region and segment, counted as departed),
  following (young cohorts, adults, regard).
- The hit record (`hitCadenceLastTop40Week`, `hypeLastTop40Week`, `hypeLastTop10Week`,
  `seniorCoolingLastTop40Week`) is aged by `26 × log2(1/retained)` weeks. The act-record term's 26-week half-life then
  reads `retained` of its old value.
- Writers are not handled here: under `--writer-song-stock` a departing writer's book already leaves with them.
- Each application writes a `voice-change` row to `lineup-events.csv`, with `retained` in `detail`.
- It runs for player acts too. Losing your singer costs you the audience.

No RNG and no new saved state. With the switch off, `OnVoiceLost` returns before touching anything.

**Not built, on purpose:**
- **Mid-year (hit-time) splits.** History says these are rare before the follow-up. Building them would also mean
  recalibrating an adopted strain fit that already over-fires on hit acts. Do the over-fire first (§2.2).
- **Fans following the departed singer to their solo act.** `CreateSoloSpinOut` already seeds the spin-out with the
  person's own recognition and half the act's momentum.

### 2.1 Results

See §5 (filled in when the 104-week A/B finishes).

### 2.2 Why hit groups over-fire, and the continuous bundle (2026-12-02)

**Target.** `Data/LineupReferenceSet.csv` has 82 top-40 groups. Counting each group's first lineup change against its
first top-40 year:
- in the hit year: 20% had a change, 13% to a tension cause;
- by the end of the next year: 46% had a change, 23% to a tension cause.

The sim (`blp56-annual-1001`, the default profile plus `--writer-song-stock`) loses a member at the first year-end pass
in 62% of 1960 Top 40 groups and 71% of Top 10 groups, almost all to tension.

**Diagnosis.** From the per-pair log (`--log-band-life-pairs`, scored by `tmp/strain-terms.py`). For a Top 10 group's
worst pair in its hit year:
- weighted terms: credit and money .42, direction .37, spotlight .24, reliability .13;
- road load multiplies all of them by 1.2 (uncharted acts .6);
- total 1.25 against a success solvent of .37, an excess of .87;
- the one annual step then lands that pair straight past the .85 departure line.

That happens to 54% of Top 10 groups' worst pairs. The defects:
1. **The annual step books the whole year at once,** so a hit skips Brewing and Ultimatum. The member walks the
   first time the ladder is read, and the AI's concede-or-pay policy (which runs at Ultimatum) never gets its chance.
2. **Money saturates the moment a record sells.** `money = this year's units / 150k`, so any Top 10 pins it at 1.
   Dropping only the money part takes one-year departures from 54% to 17%. Historically members felt hit money (or its
   absence) through royalty statements: semiannual, paid months later, often short.

**The bundle:**
- `--continuous-band-life` (`BandLifeService.OnWeek`, called each chart week from the lifecycle advance):
  - **Strain.** Every group in scope accrues one week of pair strain from its trailing-year evidence. The retention is
    `0.6^(1/52)` and the gain is `(1 − r)/(1 − 0.6)`, so a constant excess reaches the annual level after 52 weeks and
    settles where the annual step does. The trailing year comes from snapshots every 4 weeks in
    `SimulatedArtist.bandLifeEvidence`.
  - **Stages.** They resolve the week strain crosses a threshold. Brewing→Ultimatum and Ultimatum→departure-at-Brewing
    need the stage held 52 weeks (one annual pass).
  - **Cooldown and breaker.** The cooldown is 52 weeks since the last lineup change. The breaker counts the year to
    date. The annual summary row collects the year's weekly counts.
  - **Still annual:** romance, rivalry, morale, substance load, marriage and children. Life exits were too, until
    `--weekly-life-exits` (§2.4).
  - Lineup events now carry a `week` column.
- `--band-life-royalty-lag[=W]` (needs the above; default 26 weeks). The money term reads the units of the trailing year
  that closed W weeks ago, not this week's sales.

**Check.** The switches-off build matches `vc104-off-1001` through week 56: records, launches, label finance,
population events and lineup events are all identical. So `vc104-off-*` are the controls.

**56-week screen, continuous only, no lag** (`blp56-cont-1001`):

| Groups with a 1960 hit | Lost any member by week 56 | Tension departure |
|---|---|---|
| Top 40, annual | 62% | 59% |
| Top 40, continuous | 19% | 17% |
| Top 10, annual | 71% | 67% |
| Top 10, continuous | 24% | 22% |

Strain departures spread over weeks 13–56 instead of all landing in week 53.

### 2.3 Next for A
1. **Hit-group over-fire.** Diagnosed and bundled in §2.2.
2. **Life events through the year.** Built (§2.4, results §5.3).
3. **A label push toward solo.** Labels made the decision in Lymon's and Maestro's cases. A Svengali or label-owned act
   could convert a high-spotlight lead's Ultimatum into a SoloCareer exit on the label's initiative.
4. **Second-year excess (§5.2).** Recommended: a success solvent that builds with consecutive hit years and fades when
   the hits stop, leaving the money term as it is. The money grievance is about the split (it already multiplies the
   credit gap); what held hit groups together was the rising cost of leaving. Rescaling the money term would only
   delay the same ceiling. Built as `--sustained-hit-solvent[=X]` (results §5.4: X = .5 lands on the reference).

### 2.4 Weekly life exits, and the player's daily pass (2026-12-02)

- `--weekly-life-exits` (needs `--continuous-band-life`):
  - **What moves.** Death, the draft, busts and jail, exhaustion, injury, breakdown, the church, session work, day
    jobs, family and school roll in `OnWeek` for every act in scope, solo acts included.
  - **Hazards and keys.** Each hazard is `1 − (1 − p)^(1/52)` of its annual rate `p`, keyed on the week. The annual
    pass rolls none of them and only counts draft eligibility.
  - **Coming home.** The drafted, jailed and injured come back the week their term ends (`Musician.lifeStateUntilWeek`)
    instead of at a year-end pass.
  - **Road wear.** The annual pass adds the year's road load and then reads exhaustion and breakdown. The weekly and
    daily passes read what that pass would see today: the stock plus one trailing year of load (`FatigueAt`,
    `RoadYearsAt`). Without it, nobody wore out in 1960.
  - **Still annual.** Substance load, marriage, children, romance, rivalry and morale.
- **The player's daily pass.** The desk sets `BandLifeService.PlayerDailyClock`. The player's own acts then leave the
  weekly pass. Each morning `OnPlayerDay` gives them:
  - one day of strain (retention `0.6^(1/364)`);
  - a stage check;
  - with `--weekly-life-exits`, a life-exit roll at the daily hazard, keyed on the scene day.

  A walkout or a draft notice can then land on any day. Daily rates go as low as about 3e-8, below the keyed draw's
  2^-24 step, so the daily pass uses `BandLife.ChanceFine` (two draws under 2^-12). Headless runs have no desk, so
  every act stays weekly. The game does not turn on `--continuous-band-life` by default, so until the bundle is
  adopted the player's acts still go through the year-end pass.

## 3. B, design sketch: production teams

### 3.1 What history says a team was

From 1958 to 1965, repeat hits by vocal groups ran through a *team*: a producer who made the records, plus writers in
the producer's circle. The team chose or was handed a few acts and fed them its best songs, written to fit.

| Kind | Examples | How acts were tied |
|---|---|---|
| Label staff producer-writers | Luther Dixon at Scepter (Shirelles); Kal Mann and Dave Appell at Cameo-Parkway (Orlons, Dovells); Motown's in-house teams | The label assigned its acts |
| Independent producers leasing masters | Leiber–Stoller to Atlantic (Drifters, Coasters); Spector's Philles (Crystals, Ronettes); Bob Crewe (Four Seasons) | The producer created or signed the act, then placed the masters |
| Publisher writer pairs who also produced | Aldon's Goffin–King and Mann–Weil; Hill & Range's Pomus–Shuman | Songs went first to the acts their own circle produced; the rest were pitched |

- **Teams are scarce and small.** Each team kept 3–5 acts going at once.
- **They grew over time.** Most were young in 1960 and peaked in 1962–64. Aldon's pairs matured in 1960–62, Philles
  opened in 1961, and Motown's hits began in 1961. That is the 1962–63 group repeat wave.
- **The 1960–61 one-off group sat on a regional label with no team.** The owner "produced" and often co-credited the
  song (Highland, Eldo, Del-Fi).
- **Ties broke when the team left.** Leiber–Stoller left Atlantic in 1963. They also broke when the act left the label
  over royalties (the Penguins), or after a few flops.

### 3.2 What the sim has already
- **Pro writers as suppliers.** `ProfessionalWritingMarket`: `WritingSupplier` (a writer or a writing pair), with
  reputation, capacity (`BusyUntilWeek`), commissions and licences.
- **Label contracts.** `WritingContract` with Preferred and Exclusive kinds: retained writers.
- **A tie ledger.** `ProfessionalWritingPartnership`, keyed label|artist|writer, with Assignments, Recordings and Hits.
  `Offers` already ranks a writer first for an act after a hit together (`Hits × .25`).
- **Missing:**
  - a *producer*;
  - any first call on a team's best songs;
  - team capacity limits on acts;
  - an act-level tie that the follow-up reads.

  Today a hit act at a bigger label gets better outside songs through the label: its tier, its fee, and the review
  bar. It does not get them through a relationship.

### 3.3 Proposed model

**`ProductionTeam`**

| Field | Meaning |
|---|---|
| `producer` | A person with ear, arranging and sound skills. Proposal: a non-performing `Musician` in the `PersonPool`, so the people layer can staff, move and strain them |
| writer suppliers | 1–3 existing `WritingSupplier` ids |
| `home` | A label's staff, or independent (leases masters to labels) |
| `lane` | Genre family plus a sound signature |
| `capacity` | Acts carried at once (3–5) and sides per year |
| `reputation` | Earned from the team's hits |

**`TeamTie`** (team, act)

`strength` rises with each side recorded together and more with a hit. It decays with weeks since the last session. A
team keeps only its `capacity` strongest ties, so a new tie can push out a weak one.

**What a tie gives**

1. **First call.** A team writer's new song is held for the team's tied acts for a few weeks before it enters the pitch
   pool. The best songs are taken first. This replaces the tier conduit: an untied act sees the pool after the teams have
   picked.
2. **Written to order.** Commissions for a tied act fit its lane and the hit's shape, and arrive faster.
3. **Production.** The team's producer sets the record's production, not the label's average.
4. **Continuity, which links back to A.** A strong tie offsets `VoiceChange`: the records still sound the same. This is
   how the Drifters survive in the sim without a special case.

**How ties form.** All three routes are earned.
- **Label assignment.** A label with a staff team assigns it to its acts by evidence, hit acts first, up to capacity
  (the Shirelles at Scepter). A label without a team assigns nobody, so its hit group gets the general pool.
- **Independent producers** scout or build acts and lease the masters to a label for a royalty (Spector).
- **A hit on a team's song** makes that team bid for the act (the existing partnership `Hits`).

**Team supply over time.**
- A pro writer pair with enough hits founds a production company.
- A label that can afford it hires a staff producer.
- Teams dissolve or move on their own strain:
  - money and credit disputes with labels;
  - raids by Majors.

  This ramp, not a calendar, should produce the 1962–63 wave. Before building, check that it reaches about 9 of 41
  repeat Top 10 youth groups in 1962–63.

**The player can:**
- hire a staff producer and retain a writer pair (contracts exist), which makes them your team;
- lease masters from an independent producer, who brings the act and the songs and takes a share of the masters;
- see an act's tie strength on its panel;
- lose a team to a raid or a credit fight.

### 3.4 Measurement targets
- 1960–61: youth-group Top 10 acts with two or more Top 10s = 3 of 32.
- 1962–63: youth-group Top 10 acts with two or more Top 10s = 9 of 41.
- Repeat youth Top 10s on a tied team's songs: nearly all.
- Self-written group Top 10s by one-hit acts: about .67 (history).
- Major vs Independent hook on professional singles: the gap should come from ties, not tier.

### 3.5 Open for the author
1. Is the producer a person in the people layer (moves, strains, can be poached) or a label attribute? The sketch
   assumes a person.
2. With ties on, should the label-tier conduit for outside songs be removed, or kept as a weak residual?
3. Teams are fictional people, like the rest of the world. Do any real ones get period stand-ins, or none?

## 4. What else is missing for one-hit wonders

These come from the history above and from the sim's follow-up path.
- **Follow-up supports are big and type-blind.** The follow-up lane (`--hit-act-cadence`), hit-act hype (.3),
  act-record fit weight 2 and the hit-act fit floor .6 all lift *any* hit act's next single. History's 3 of 32 group
  repeats say most of that lift should come from a team tie (B), not from having had a hit.
- **Novelty and studio one-offs.** "Alley-Oop", "Yogi" and the Hollywood Argyles sold a song, not an act. The record's
  appeal was its gimmick, so act heat from such a hit should be small. Today a hit credits the act fully.
- **Small labels could not carry a follow-up.** They were slow to pay distributors, a hit drained their cash, and they
  had no promotion muscle after the 1960 payola hearings (Little Caesar's "Keene failed to promote"). Check whether a
  regional label's second single after a hit is cash- or slot-starved in the sim.
- **Acts left the label after the hit over royalties.** The Penguins and Del-Vikings moved to Mercury and lost what made
  the hit. The sim has no post-hit label jump over money.
- **The label took the credit.** Owner co-credits (Highland, Goldner) cut the writer's royalty and fed the money
  grievance. Under `--writer-song-stock`, a label co-credit could enter the stint credit share that the CreditAndMoney
  term reads.

## 5. Results

**Runs.** `vc104-{off,on}-{1001,1002}`: 104 weeks, `--default-simulation-profile --writer-song-stock`, with and without
`--voice-change`. Score with `python -I tmp/voice-change-ab.py vc104-off-SEED vc104-on-SEED`, run from SimLogs.

**Seed 1001.**
- Records through week 52 are identical on and off. The first application is the 1960 year-end pass.
- 36 voice changes at the 1960 pass:
  - 15 at charted acts, 4 at name-owned acts;
  - `retained` median .70 (p10 .69, p90 .76).
- Causes: acrimony or solo careers 14, day jobs 9, school 5, the rest life exits.

| 1961 singles by acts whose voice changed | off | on |
|---|---|---|
| All 36 acts: singles / Hot 100 / Top 40 / Top 10 | 46 / 19 / 12 / 7 | 43 / 13 / 5 / 1 |
| All 36 acts: units | 5.17M | 2.45M |
| The 9 with a 1960 Top 10: singles / Top 40 / Top 10 | 25 / 12 / 7 | 21 / 4 / 1 |
| The 9 with a 1960 Top 10: median launch recognition / momentum | .424 / .110 | .319 / .015 |

- 1961 Top 10 records: group 61 → 47, all 109 → 107.
- Groups with two or more Top 10s: 26 → 24.
- One seed: the world-level moves include divergence noise. The voice-change acts' own rows are the clean read.

**Seed 1002.** 52 voice changes. The 13 groups with a 1960 Top 10 charted no worse in 1961:
- Top 40: 16 → 17. Top 10: 8 → 8.
- Their recognition at launch still fell, .509 → .413, and momentum .090 → .068.

The two seeds disagree. On 1001, aging the hit record cost the acts most of their follow-up lift. On 1002 the acts kept
charting. **Not adopted; unresolved.**

### 5.2 The continuous bundle, 104 weeks (`cbl104-on-{1001,1002}` vs `vc104-off-*`)

Arm: `--continuous-band-life --band-life-royalty-lag`. Scored by `tmp/continuous-band-life-ab.py`.

- **Tension exits** are Acrimony, SoloCareer, Fired, WalkedOut and strain splits. Rows with event `dissolution` are
  act-end markers and are not counted.
- **The year rollover still fires a wall of `dissolution` rows** (53 and 66 in week 54). They come from life exits,
  which are still annual. Fixed by `--weekly-life-exits` (§5.3).

| | ctl 1001 | bundle 1001 | ctl 1002 | bundle 1002 | reference |
|---|---|---|---|---|---|
| Tension exits in the busiest week | 78 (wk 53) | 4 | 83 (wk 53) | 4 | |
| 1960 Top 40 groups, tension exit in the hit year | 57% | 9% | 62% | 12% | 13% |
| Same groups, by the end of 1961 | (no pass) | 44% | (no pass) | 39% | 23% |
| 1960 Top 10 groups, tension exit in the hit year | 67% | 12% | 82% | 17% | |
| Ultimatums / AI concessions | 72 / 13 | 193 / 38 | 74 / 7 | 202 / 17 | |
| CreditAndMoney share of tension exits | .60 | .47 | .70 | .44 | kill .45 |
| Group share of Top 10 slot-weeks, 1961 | .52 | .55 | .71 | .61 | |

**Reading:**
- The hit-year rate is on the reference.
- Splits spread through the year.
- The warning stages now fire, and the AI concedes or pays more often.
- **The second year still runs about 2× the reference** (39–44% against 23%). A group that keeps hitting still pins
  the lagged money term (any trailing year over 150k units), and the success solvent is capped at .37 however big the
  success. Next lever: the money scale or a success solvent that grows with sustained hits. One more 104-week pair.
- **The controls cannot show the second year.** A 104-week run ends before the 1961 pass.

### 5.3 Weekly life exits, 104 weeks (`cblw104-on-{1001,1002}` vs `cbl104-on-*`)

Arm: `--continuous-band-life --band-life-royalty-lag --weekly-life-exits`.
- **Check.** With the switch off, the build reproduces `blp56-cont-1001` byte for byte: lineup events, records, label
  finance and population events.
- **Caveat.** The arms ran before two later changes: the double-precision hazard conversion (under 1% on any weekly
  rate) and the road-wear read (`FatigueAt`, `RoadYearsAt`). The road-wear fix is checked separately below.

| | ctl 1001 | weekly 1001 | ctl 1002 | weekly 1002 |
|---|---|---|---|---|
| `dissolution` rows in the busiest week | 53 (wk 54) | 5 | 65 (wk 54) | 5 |
| Life exits dated 1960 | 239 (all wk 54) | 158 (wk 1–53) | 222 (all wk 54) | 158 (wk 1–53) |
| Life exits, weeks 54–104 | 0 (no pass) | 232 | 0 (no pass) | 228 |
| Exhaustion exits (`LifeEvent`) dated 1960 | 23 | 0 | 20 | 0 |
| 1960 Top 40 groups, tension exit in the hit year | 9% | 10% | 12% | 11% |
| Same groups, by week 104 | 44% | 41% | 39% | 41% |
| Ultimatums / AI concessions | 193 / 38 | 182 / 24 | 202 / 17 | 185 / 16 |

**Reading:**
- **The January wall is gone.** Life exits spread across the year.
- **The steady-state rate holds.** The weekly pass's second year (232 and 228) matches the annual pass's one year (239
  and 222).
- **1960 is about 30% lower, for two reasons:**
  - The annual pass charged a full year's hazard to every act alive at the rollover, including acts formed in
    November. The weekly pass charges each act only for the weeks it existed. That part is a correction, not a loss.
  - Exhaustion read no road wear until the first year-end pass, because `roadYears` (and fatigue) is only added there.
    That was a bug, fixed by the road-wear read. On `cblw56-wear-1001`, 1960 exhaustion gives 7 exits and 12 moves to
    studio-only (control 23 and 13), and 168 life exits in all. The rest of the gap is exposure, as above.
- **Tension splits are unchanged.** The second-year excess (41% against the reference 23%) is still open (§2.3 item 4).

### 5.4 The sustained-hit solvent, 104 weeks (`shs{25,50}-104-*` vs `cblw104-ctl-*`)

**Switch.** `--sustained-hit-solvent[=X]`, default .25.
- `SimulatedArtist.hitTenure` goes up by 1 at each year-end pass with a Top 40 hit (capped at 3) and halves after a
  year without one.
- `X × hitTenure` is added to the success that absorbs strain in `AccrueStrain`, before the wealth discount and the
  solvent scale.
- The money term is untouched.
- The hit year reads tenure 0, so only the second hit year onward is protected.

**Controls and check.**
- The control is the weekly-exits arm rerun on the current code: `cblw104-ctl-*`, after the road-wear fix.
- With the switch off, `blp56-cont-1001` still reproduces byte for byte (`blp56-cont-recheck3-1001`).
- Arms: `--continuous-band-life --band-life-royalty-lag --weekly-life-exits`, plus the switch.

| | ctl 1001 | .25 | .5 | ctl 1002 | .25 | .5 | reference |
|---|---|---|---|---|---|---|---|
| 1960 Top 40 groups, tension exit in the hit year | 11% | 11% | 11% | 12% | 12% | 12% | 13% |
| Same groups, by week 104 | 46% | 32% | **24%** | 41% | 29% | **22%** | 23% |
| 1960 Top 10 groups, tension exit by week 104 | 60% | 45% | 33% | 55% | 45% | 38% | |
| Tension exits / ultimatums | 64 / 206 | 53 / 185 | 37 / 151 | 68 / 186 | 51 / 154 | 43 / 131 | |
| Solo spin-outs | 7 | 5 | 3 | 9 | 5 | 3 | |
| CreditAndMoney share of tension exits | .34 | .45 | .49 | .51 | .61 | .56 | kill .45 |
| Group share of Top 10 slot-weeks, 1961 | .47 | | .52 | .58 | | .59 | |

**Reading:**
- **.5 puts the second year on the reference on both seeds.** The hit year is unchanged by construction.
- **What survives is mostly money and credit.** That is the historical kill cause.
- **Watch: solo spin-outs fall** (7→3, 9→3). The solvent also damps spotlight strain, so fewer famous leads leave to go
  solo. History has those exits after the hit (Ben E. King, Lymon). If the spin-out rate matters, exempt a solo-viable
  lead's Spotlight edge from the extra solvent.
- **Opening careers start at tenure 0.** Acts that already had hits before 1960 are not protected in 1960.
- **Not adopted.** Candidate bundle: `--continuous-band-life --band-life-royalty-lag --weekly-life-exits
  --sustained-hit-solvent=0.5`. Owed: a check of the spin-out rate against the reference set, and a longer run, since
  tenure is capped at 3 years and 104 weeks only reach tenure 1.
