# Band fame redesign: fame belongs to people, to the unit and to the name

Draft, 2026-12-02. Branch `band-breakup-expansion`. Status: design, revised after an outside review (§9). The author has
agreed the §5 answers and asked for fan cells with age cohorts and segment-keyed claims (§3.1). Nothing built yet.

## 1. The problem

The act keeps all of its audience, and the people in it hold almost none of it. A simulated artist's audience lives in
act-level stores. When a member leaves, all of it stays with the act. A member who goes solo starts close to nothing.
When an act ends, its audience disappears.

Evidence (156 weeks, seed 1001):

- **The act keeps the fame of people who have left.** Among groups still active with act recognition of at least .05,
  an intact group's recognition is a median 2.3x its best-known member's (quartiles 1.9-2.6). A group that has lost a
  member is at 3.8x (2.8-4.9), up to 6.7x. Example: artist_02756 has act recognition .52, and its best-known current
  member .08.
- **The leaver's fans go nowhere.** Parent groups of the 16 spin-outs in `bbx156-sghsteactlc` had a median peak
  following of 259,000. Their solo acts peaked at a median of 4,000. Dennis White's group had 672,000; he had 9,000.
  With the label clause fixed, all 16 solo acts signed and released 25 singles and 12 LPs, but only 6 made the Hot 100
  and 1 the Top 40. In history, 2 of the 3 leads who left in 1960 had solo hits (Dion, Ben E. King).
- **Losing the voice barely matters.** `--voice-change` (not in the profile) removes `1 - .6 x voiceShare` of the
  audience, but only when the act's *only* lead singer leaves *and the act carries on*. The removed fans are deleted, not
  given to the leaver. A famous non-lead, a lead writer, or a lead whose exit ends the act changes nothing.
- **An ended act's audience dies with it.**
- **Fans never age.** Fan heads are keyed region x segment (`AudienceSegment`), and segments are taste groups. A 1960
  Youth fan stays a Youth fan until the 104-week half-life removes them; nothing moves them into the adult segments
  they would have joined.

## 2. What a simulated artist holds today

| Store | Where | Class (§3.3) | On a lineup change today |
|---|---|---|---|
| `fanbase` (returning buyers, region x segment heads) | act | A: count | unchanged (`--voice-change`: x retained, deleted) |
| media following heads (young cohorts, adults; `MediaFollowingState.Regions`) | act, media-owned | A: count | unchanged (`--voice-change`: x retained, deleted) |
| `publicRecognition`, `culturalStanding` | act | B: awareness | unchanged (`--voice-change`: x retained) |
| `reputation`, `criticalAcclaim`, `momentum`, regard (adult heat by region) | act | C: quality | unchanged (`--voice-change`: momentum x retained) |
| hit record (`hitCadence`/`hype`/`seniorCooling` last-Top-40 weeks, `LastTop40Day`), `hitTenure`, hit counts | act | D: dates | unchanged (`--voice-change`: aged) |
| `vocalPower`, `musicianship`, `songwritingAbility`, `live`/`studioPerformance`, `groupCohesion` | act, derived | — | recomputed from the lineup |
| `personalRecognition`, `liveReputation`, `creativeReputation` | person | — | travel with the person |
| writer's song book (`--writer-song-stock`) | person | — | travels with the writer |

Member fame is a *read-down*: `MusicianRecognitionService` adds 90% of each realized act gain to the members' own
recognition, split by visibility (`.20 + .40 lead vocal + .15 band leader + .35 x stagePresence`), but leaves the act's
stock untouched. So a member's fame is a running total of gains, not a share of the act's audience. Nothing converts it
back into fans when they leave.

`CelebrityRecognitionDirective.md` §8 planned "recognition following a departing singer" but blocked it because
lineup churn never fired. It fires now.

## 3. Proposed model

### 3.1 Fan cells: region x segment x birth cohort

Fan heads and following heads gain a third key, the **birth cohort** (five-year bands: born 1951-55, 1946-50, ...
1916-20, and one band for everyone older). A *fan cell* is one region x segment x cohort. Fan cells are the unit
that claims, departures, escrow and overlap all work in.

- **Cohort sizes** come from the 1960 census age structure, scaled per region to its `youthPercentage` and rolled
  forward from births by year. This needs a new data file (`Data/CensusAgeCohorts.csv`).
- **Balance is kept by construction.** The cohort is a sub-key. For every region, segment and year, the cohorts'
  capacities sum to today's `SegmentCapacityModel` capacity. Readers that read region x segment (launch capture,
  follower demand, settlement) sum over cohorts and see the same totals as today. Phase 1 changes no number a reader
  sees.
- **Ageing** (opt-in, Phase 3). Each year, the Youth heads of a cohort that has aged past Youth leave it for the adult
  segments their act's genre routes to (`ArtistFanbase.Route`, without the Youth weight), within those segments'
  capacity. Ageing moves heads and never creates them; heads beyond capacity count as departed. A head keeps its
  claim split (§3.2) as it ages.
- **Not in this directive:** letting the Youth segment's *capacity* follow the birth cohorts (the boomers reaching 13
  from 1959) instead of today's shares. That changes what readers see and gets its own screen.

### 3.2 Claims

An act's audience is claimed by three kinds of holder, and the claims sum to 1:

- **members**, `c_m` each: the people the public came for;
- **the unit**, `c_unit`: these particular people together (the harmony, the sound of the line-up). It cannot be
  carried out of the act by anyone;
- **the name**, `c_name`: the trademark, which survives any lineup.

**Claims are kept per fan cell.** Each cell an act has fans in carries its own split between members, unit and name.
The act-level claim is the head-weighted mean over its cells; the awareness, quality and date classes (§3.3) use it.
Storage is sparse: an act's fans sit in a few dozen cells, so this is a few hundred floats per act with fans.

Claims are **persisted on the act**. They are not rebuilt from member recognition, because `personalRecognition` is a
lifetime total: a famous veteran joining band B would get a retroactive claim on B's older audience, and `c_name` and
constitution history cannot be rebuilt from it. Old saves get a one-time migration from member recognition and
constitution (the same split in every cell); after that the claims are state.

**Seeding** (opening acts, new formations) from `LineupConstitution` and the lineup:

| Constitution | `c_name` | `c_unit` | members |
|---|---|---|---|
| `NameOwned` (the Drifters) | high | low | by visibility |
| `LeaderAndSidemen` | low | low | leader high, sidemen low |
| `Band` (self-contained: the Belmonts) | low | high | by visibility |
| `Duo` (the Everlys) | low | high | split between the two |

**Accrual.** A realized gain accrues in the cells that produced it: the cells whose heads bought or followed. Each
cell's share of the gain is split between the name, the unit and the members by these weights:

- **visibility:** lead vocal, band leader, stage presence;
- **cohort tilt:** young cohorts lean toward visible members (the heartthrob), adult cohorts toward the name and the
  unit. One tilt parameter, flat until a target scores it (§6). Because claims are per cell, this tilt carries
  through to departures by itself: a youth cell holds more of the singer, so more of it follows the singer;
- **billing:** a member billed in the name ("Dion and the Belmonts") takes more of each gain, and the name and unit
  take less. Today the naming code writes "X and the Ys" as text and links it to no member, so billing needs a member
  link;
- **authorship:** writer of the charting side. Near zero for audience claims in 1960-64; the writer takes the song
  book and `creativeReputation`. The weight rises in the late decade with album rock and liner-note culture;
- **era and segment:** instrumentalists and studio auteurs (the lead guitarist, the drummer who is a personality, the
  writer-producer) gain visibility in rock and album segments from about 1966. Stage presence already gives a
  non-singer a share today; this adds an era ramp.

### 3.3 Store classes

The stores are of four different kinds, and a lineup change treats each kind differently. One conservation rule cannot
cover them all.

- **A. Counts** (fanbase heads, following heads). These are people who buy and follow. They move cell by cell, with
  overlap (§3.4).
- **B. Awareness** (`publicRecognition`, `culturalStanding`). Awareness is not used up, so the leaver gets their claim
  *without* the act being debited for it. The act keeps `name + unit-retained + remaining members' claims`. It loses
  the leaver's claim and the part of the unit claim that left with them, because the sim reads recognition as draw,
  not only as knowing the name. Uses the act-level claim.
- **C. Quality** (`reputation`, `criticalAcclaim`, `momentum`, regard). These are scores, not stocks. Dividing them is
  meaningless: an acclaimed group does not fall from .80 to .60, and the leaver is not left at .20. The act keeps its
  value. A new act starts at the **audience-weighted mean**: the parent's value weighted by the audience it brought,
  its own (or the person's) by the rest. The same rule applies when a joiner brings fans in (§3.6).
- **D. Dates** (last-Top-40 weeks, hit tenure). These are copied, not divided. A leaver whose claim is above a floor
  inherits the parent's hit dates, aged as `--voice-change` ages them today; the act keeps its own.

### 3.4 Departure

When member *j* leaves, each fan cell is settled on its own:

1. **The unit breaks.** The unit loses the fraction `b` of the core (the members on the charting records, by
   visibility) that *j* was. In a duo `b = 1`; in a four-piece an evenly visible member is about a quarter, a lead
   singer more. The broken part of the unit goes neither to *j* nor to the name.
2. **Two chances per fan.** In the cell, with name `n`, unit `u`, members `m_i`, and two rates set by constitution
   (`σ`, how much of the leaver's claim stays with the name; `φ`, how much follows them):
   - `p_stay = n + u(1 - b) + Σ_{i≠j} m_i + σ m_j`, the chance a fan keeps buying the act;
   - `p_follow = φ m_j`, the chance a fan follows *j*.
3. **Overlap comes from the two chances.** A fan can do both. The share who do both is `k x p_stay x p_follow`,
   held inside the bounds any two shares of one group must meet: at least `p_stay + p_follow - 1`, at most the
   smaller of the two. `k = 1` means the two choices are independent. Above 1, fans who follow the leaver are more
   likely to keep the old act as well (they came for the sound). `k` is the one overlap parameter, calibrated on the
   Drifters and Ben E. King (§6). Per cell, `before + overlap = after(act) + moved + lost`, with
   `after = p_stay x before` and `moved = p_follow x before`. Overlap can never exceed either side, so repeated splits
   cannot multiply an audience.
4. The act's remaining claims in the cell are renormalised.

This supersedes `--voice-change`: losing the voice becomes the case where the leaver's claim is large, the name's
share is small and the unit is broken.

### 3.5 Escrow: a leaver with no act yet

A leaver who goes to the pool, waits out a contract dispute or shops for a label holds their fans in a **person-level
portable store**: fan cells and following cells, on the `Musician`, keyed like the act's. It decays at the fanbase
half-life while they are inactive. Inactivity is the third source of loss, after the broken unit and the leaver's own
lost share. The store lands on the next act the person releases with: a solo act takes all of it; an existing act
takes it as a brought claim (§3.6).

### 3.6 Joining

A joiner who brings no escrow brings no claim and earns one through new gains. A joiner who brings escrow gets, in each
cell, a claim of `brought / (existing + brought)` the moment their fans land. Without it, the host band would keep the
joiner's fans when the joiner later left. Supergroups (Cream, CSN) are the limiting case: no name, all joiner claims.
That is why joining must be built before the decade A/B (§7).

### 3.7 The act ends

Each member's claim goes to their escrow. The unit's claim is lost. The name's claim is lost unless the name carries
on (an owner-retired name, which a later reunion could read).

### 3.8 Readers do not change

Launch demand, follower demand and the chart read the act's stores as they do today, summing over cohorts. Two
effects the review asked for are already in those readers, so the redesign must not add them a second time:

- **Genre distance.** `ArtistFanbase.CaptureLaunch` weights every fan head by `sqrt(segment fit)` of the release's
  genre. Moved heads keep their segment keys, so a leader who changes lane (Tony Williams into supper-club pop) already
  converts fewer of them. Departure takes no genre term. One is added only if the Phase 2 A/B shows the reader's
  discount is too soft.
- **Label marketing.** Follower demand already reads awareness, the label's cold fit and its push. A leaver at a
  small independent converts fewer fans through those terms; no extra loss.

## 4. The standing check (the profile audit)

A world-level audit, run at every lineup change in checks and as telemetry in runs:

- **Cohort balance:** for every region, segment and week, the cohorts' heads and capacities sum to what the act stores
  held before the cohort key (Phase 1: exactly; with ageing: heads moved between segments, none created).
- **Conservation, class A:** for every departure and every cell, `before + overlap = after(act) + moved + escrowed +
  lost`, to rounding, with overlap inside its bounds.
- **Awareness, class B:** the act's recognition after = before x (its kept claim share); the leaver's (or escrow's)
  recognition rises by no more than their claim.
- **Quality, class C:** no store drops on the staying act; a new act's value lies between its own and the parent's.
- **Lineup fit, by constitution:** an act's recognition divided by its best-known current member's, banded per
  `LineupConstitution`. A name-owned act with an unknown new lead is *meant* to sit high (the Drifters keeping .375 with
  a .05 lead is 7.5x). The failure signature is a *self-contained* group or a duo in the 2.8-6.7 tail. The intact
  band (today 1.9-2.9) is measured on the sim, so it is a consistency check, not a historical target.
- **No orphan audience:** an ended act holds no fans that weren't moved, escrowed or booked as lost; escrows decay
  and land, and none outlives its person.
- **Fixtures:** relational, on real objects:
  - a four-member, evenly visible self-contained group loses about a quarter of its members' claims plus a quarter of
    its unit;
  - a voice-of-the-act lead takes most of it;
  - a name-owned act keeps most of it;
  - a duo losing one member loses all of its unit (more than half its audience);
  - a co-lead group (two leads) losing one of them loses more than an evenly visible member would;
  - a billed member's claim grows faster than an unbilled member of the same visibility;
  - a joiner with escrow who leaves again takes their brought fans back out;
  - with a cohort tilt, a lead singer takes a larger share of the act's youth cells than of its adult cells;
  - with ageing, an act's 1960 Youth heads sit mostly in adult segments by 1967, and none of its heads is created by
    ageing.

## 5. Decisions (agreed with the author, 2026-12-02)

1. **Do fans follow both?** Yes. Overlap comes from each fan's two chances in their cell (§3.4), scaled by one
   parameter and held inside its bounds. Awareness is not used up (§3.3 B).
2. **Writers.** Near-zero audience claim for non-singing writers in 1960-64. They take the song book and
   `creativeReputation`, which hurts the old band's future material rather than deleting its fans. A modest claim for
   writers and instrumentalists ramps up in the late decade (§3.2).
3. **How much is lost.** Not one constant. Three sources: the broken unit (§3.4 step 1), the fans who neither stay nor
   follow (§3.4 step 3), and inactivity decay (§3.5). Genre distance and label strength act through the existing
   readers (§3.8). Each is calibrated on §6.
4. **The player's acts** follow the same rule. The Band Room shows the claim split ("who the fans came for") alongside
   the levers that move it: billing order, lead vocal assignment and press focus. Spotlighting a star raises their draw
   now and the share they can walk away with later.
5. **Fan cells** carry a birth cohort, and claims are kept per cell (§3.1-3.2). Requested by the author.

## 6. Calibration targets

- Solo spin-outs from groups first charting 1960-61: 3 of 16 within 1960-62 (`Data/LineupReferenceSet.csv`).
- Those solo careers: 2 of 3 with a Top 40 hit within two years (Dion, Ben E. King; Tony Williams none).
- **Overlap (`k`):** the Drifters and Ben E. King both had Top 40 hits in 1961.
- Groups after losing the voice: the Teenagers, Crests and Penguins never charted again; the Belmonts had two minor
  hits; the name-owned Drifters kept charting. `VoiceChange` lists these; the reference set should carry a
  "charted again" column to score them.
- **The name survives a whole-lineup swap:** Treadwell replaced every Drifter with the Five Crowns in 1958, and "There
  Goes My Baby" reached the Top 2 in 1959. A name-owned act whose whole lineup is replaced must still be able to hit.
- The lineup-fit bands in §4, per constitution.
- **Cohort tilt:** no target yet; flat until one exists. Candidate: adult-segment acts (the Platters after Williams)
  against youth ones (the Teenagers after Lymon).
- **Ageing:** no historical score yet; held to the §4 fixture. Candidate later: the late-decade album shift and
  oldies demand from the 1955-60 youth cohort.

## 7. Phases

1. **Fan cells and claims, observe-only.** Add the cohort key to fan and following heads, summing exactly to today's
   capacities (no ageing), with `Data/CensusAgeCohorts.csv`. Persist per-cell claims (name, unit, members) with
   constitution seeding, accrual by visibility, authorship and cohort tilt, and the save migration. Run the §4 audit
   as telemetry; no store moves. A byte-compare against a control run proves nothing a reader sees has changed.
   Confirms that claims match who the public knows (leads high, sidemen low, name-owned acts' names high,
   self-contained units high).
   **Built 2026-12-02: fan cells.**
   - `FanCohorts` splits each region's segment capacity across ten birth bands (1956-60 ... 1915 and older). The
     sizes are the cell table's 1960 persons by region (`Data/BuyerPopulationCells1960.csv`; it replaces the planned
     `Data/CensusAgeCohorts.csv`). The weight is an authored buying curve by age times a segment age window, so the
     split sums to 1 and the cohorts' capacities sum to today's.
   - Each head in `ArtistFanbaseData.regions` carries a cohort split, `cells`, which is always rescaled to the head.
     Opening heads and old saves take the capacity mix. Losses keep the split. Gains go to the cohorts in proportion
     to their headroom.
   - Telemetry: `fan-cells.csv` every 13 weeks, and a `FAN_CELLS` console audit.
   - 104 weeks, seed 1001 (`fc104-1001` against `crk104-ctl-1001`): all 138 telemetry files byte-identical. Cell
     balance error at most 6e-16. Save round trip passes. Checks in `ArtistFanbaseChecks`.
   - **Read:** buyers aged 18 and under hold 48% of fan heads in 1960 and 45% in 1961, against the 54% of pop singles
     in the 1958 Billboard study. Youth heads are 71% aged 18 and under, MainstreamAM 40%. The 1941-50 cohorts hold
     56% of heads. The curve is authored and has not been fitted to the 54%.
   - Media following is not keyed by birth cohort yet. Its young followers are already kept by join year (about
     birth year + 16) and age into adults. Only its adult heads would need a split.
   - Still to do in Phase 1: per-cell claims with seeding, accrual and migration, and the §4 audit.
2. **Departure transfer and escrow**, opt-in (`--fame-claims`), replacing `--voice-change` under it: store classes,
   unit break, per-cell overlap, escrow and its decay, and spin-outs landing their escrow. 156-week A/B on the
   band-life bundle with `--solo-gate-headliner --opening-leaving-clause`; score §6. If Tony Williams-type lane changes
   still convert too well, screen a departure-time genre term (§3.8).
3. **Ageing**, opt-in (`--fan-cohorts`), its own A/B, kept apart from Phase 2 so the two effects are not confounded.
4. **Act end and joining:** escrow on act end, brought claims for joiners (supergroups), and billing with its member
   link. Before the decade A/B, because late-decade supergroups launch as unknowns without it.
5. **Era ramp and player levers:** the late-decade visibility and authorship ramp, and the Band Room claim view with its
   billing, lead vocal and press-focus levers.
6. Decade A/B at branch end, two seeds.

## 8. Built before this directive (opt-in, same branch)

- `--solo-gate-headliner[=.10]`, `--solo-gate-share=X`: the solo gate passes a member as known as a typical solo
  Top 40 act, whatever the rest of the band's fame.
- `--opening-leaving-clause`: the 1960 opening roster carries the leaving-member clause (`RosterManager.InitialSignArtist`
  never set it). With it the option fired for all 6 and 16 spin-outs in the two arms.
- `leaving-member-option` events in `lineup-events.csv` (detail: exercised, unsigned, label-gone, no-clause, below-bar,
  cannot-afford). Known telemetry gap: `lineup-annual.csv` `spinOuts` and `leavingMemberOptions` undercount under
  continuous band life.

## 9. Outside review (2026-12-02): what was taken

Adopted: store classes (§3.3), the unit claim (§3.2, §3.4), overlap (§3.4, now from per-cell chances rather than a
flat bound), persisted claims (§3.2), escrow (§3.5), joiner claims and the joining contradiction (§3.6), lineup fit by
constitution (§4), duo and co-lead fixtures (§4), billing, the late-decade ramp and supergroups (§3.2, §3.6), the
cohort tilt (§3.2, now carried by per-cell claims, flat until targeted), and the answers in §5.

Taken through existing readers instead of a new term: genre distance and label marketing (§3.8).

Deferred: exit circumstances and a breakup curiosity bump. `lineup-events` already records why a member left, so a
bump could key off it, but there is no target to score it against yet.

Not taken: an explicit "Ship of Theseus" erosion of the name with turnover. The 1958-59 Drifters show a fully replaced
lineup hitting harder under the name. In this model a name with no new hits fades with the fanbase half-life, and new
members earn their own claims, so the nostalgia-circuit knockoff happens without a term. The §4 audit watches
name-owned acts after a whole-lineup swap.

## 10. Relation to a buyer panel

A panel of simulated buyers (weighted agents, discussed 2026-12-02) is not part of this directive. Fan cells are built
so one can be added later without reworking this one:

- the cells are the strata a panel would sample, and its weights would be fitted to the cell totals, which keeps the
  balance this directive keeps;
- each fan's two chances (§3.4) are the rule a panel buyer would follow, so a panel would *measure* the overlap that
  `k` sets here;
- escrow and per-cell claims are the per-buyer attachments a panel would hold, in aggregate.
