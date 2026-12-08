# Act genre continuity: the next project leans toward the hit genre

Status: design only, nothing built. Opt-in switch proposed: `--act-genre-anchor`.
Companion to `SimTools/StationTrackRecordDesign.md`, whose last section names this problem as a separate fix.

## 0. Summary

- An act's next single picks its genre from the act's **identity**, never from its **results**. The only history the roll
  reads is how many projects the act has released (`releaseHistory.Count`, worth up to +0.09 retention). Top 40 hits,
  the genre they were in, and flops since the last hit are never read.
- Measured on the four control seeds (1960-61, 24,176 consecutive single pairs): **26.5% of follow-up singles change
  genre**. After a Top 40 the rate is 24.6%; after a single that did not chart it is 27.1%. Acts with 1 or 2-3 prior Top
  40s switch at 24.5% and 26.8%, the same as acts with none (27.0%).
- **74% of switches move the record to a different home radio format** (Top 40 / R&B / MOR / Country / Jazz / Gospel).
  So about one follow-up in five goes to a format its stations were not playing.
- When the hit was **off identity** (13% of Top 40 hits), the act leaves the hit genre on **90%** of follow-ups,
  76% straight back to identity. The roll anchors on identity, so a hit outside identity counts for nothing.
- The 1960-64 practice was the opposite. A follow-up to a hit was nearly always a formula sequel in the same style.
  Acts changed style after flops, on LPs, or to join a fashion next to their own style. A deliberate move to another
  format by a hit act was rare and was news (Ray Charles going country in 1962).
- Proposed rule: each Top 40 hit adds **hit evidence** to the act for the hit's genre. The evidence fades over a year,
  each flop since the last hit wears it down, and it shrinks as the anchor genre's lifecycle declines. That pull (a)
  retains the **hit genre** rather than identity, (b) when the roll still transitions, favours genres on the anchor's
  home format, and (c) exempts the act from the annual-floor override. With no hits, or after a run of flops, the
  roll is the current one, so moves next to the act's style (Folk to FolkRock in 1965) and pivots after flops survive.
- Expectation, stated honestly: in today's sim a genre switch barely changes the follow-up's own Top 40 odds at the
  population level (§2.4). Format continuity pays off mostly through station memory of the act, which does not exist
  until the track-record build lands. **Screen this alone and stacked on the track-record switch.**

## 1. Code path: where a single's genre is decided

Live regime = `GenreMarketV2.Enabled && ChartManager.IsGenreMarketV2Live` and `ArtistPopulationLifecycle.IsLive`.

### 1.1 Two entry points, one picker

| Path | Order of operations | Genre call |
|---|---|---|
| Release programme (`CompetitorManager.ReleaseProgramme.cs` `PrepareSlateMasterCore`, ~l.103-145) | material search (`AdvanceProgrammeMaterial`) -> project review (`ReviewProgrammeProject`) -> **genre roll** -> decision shadow -> `DecideRelease` -> profit gate -> `GenerateRecordFromArtist` -> `ApplyProjectGenre` | `ChooseEnabledGenreSupply` l.118 |
| Weekly release (`CompetitorManager.cs` `TryReleaseRecord`, ~l.2475-2560) | **genre roll** (unless a prepared programme master carries its genre) -> decision shadow -> `DecideRelease` -> issue/profit gates -> extraction or `GenerateRecordFromArtist` -> `ApplyProjectGenre` (skipped for album extractions) | `ChooseEnabledGenreSupply` l.2500 |

- **Material is chosen for the identity, not the rolled genre.** `CompetitorManager.MaterialSearch.cs` scores songs
  against `artist.primaryGenre` (l.72, 87, 174), and in the programme path the search runs before the roll. An
  off-identity project gets identity-fit songs and is then stamped with the rolled genre.
- **Project review does not see the genre.** It runs before the roll.
- **The decision shadow** (`CreateProjectDecisionArtist`, `CompetitorManager.cs` l.2708) copies the act with
  `primaryGenre = projectGenre` and the identity as `secondaryGenre`. It exists so the economics see the project
  genre. It never writes the real artist.
- **`ApplyProjectGenre`** (l.2888) stamps `record.primaryGenre = projectGenre`. When the project is off identity, it
  sets `secondaryGenre = identity` and gives every LP track the project genre. `--lp-act-genre` overrides an LP
  project back to identity after its gate. Singles keep the roll.
- **Re-rolls.** The roll is keyed `GetDeterministicSupplyRoll(labelId, artistId, year, pipelineWeek, recent count)`.
  A gate failure releases the supply slot (`UndoSupplySlot`), and the next attempt gets a fresh key, so it can land in
  another genre. Seed 1001 control logged 28,258 supply selections for 14,997 released projects, so roughly half of
  all rolls are thrown away and re-rolled. I did not measure how often a re-roll changes the genre: `supply-selections`
  has no project id to pair rolls with.

### 1.2 The picker: `GenreSupplyService.ChooseGenreWithSelection` (l.111)

1. **Annual floor.** `ChooseEnabledGenreSupply` passes a `candidateOverride` of the genres with fewer than 3 global
   selections this year. When an override is passed, **identity retention is skipped entirely**. This path is small:
   0.9% of selections on seed 1001, and 199 of 246 of them leave identity.
2. **Retention.** `roll < GetProjectIdentityRetention(identity, year, artist)` keeps the identity. 78.8% of selections
   are Retained. The retention value is:
   `.22 + .60 x (identity's baseline / its peak)`, with a decline slope and death-tail decay, plus **`min(releaseHistory, 3) x .03`**,
   clamped to .12-.88. The value is 0.80 before emergence. **This is the only artist input, and it counts releases,
   not results.**
3. **Weighted transition** (20% of selections; 71% of them leave identity). Each available genre is weighted by
   `GetSupplyWeight` = demand x **identity fit** x label fit x lifecycle x label/global concentration brakes x British
   bridge x (formation affinity, off under the split).
   - Identity fit (l.359): primary 4.0 (2.6 when fully restless), secondary 2.25, same family 1.10-1.90 by authored
     adjacency, cross family 0.55-1.05. Restlessness comes from `ArtistEvolutionPressureService`, where commercial
     pressure reads **`consecutiveFlops`**. **Flops are the one outcome that reaches the roll**, and only to push the
     act *away* from its identity. **Hits never pull toward anything.**
   - The psychedelic compatibility filter is lineage-only.

### 1.3 Where hit history exists but is not read

| Fact | Where it lives | Read by the genre roll? |
|---|---|---|
| Top 40 count, Top 10, #1 | `SimulatedArtist.top40Hits` etc. Credited the week the record first reaches Top 40 (`ArtistManager.OnRecordChartUpdated` l.196 -> `RegisterTop40Hit`) | No (the decision shadow copies them for the economics only) |
| Genre of each hit | `record.primaryGenre` at that same hook. Not stored on the artist | No. Nothing remembers it |
| Flops since the last hit | `consecutiveFlops` (reset by `RegisterTop40Hit`) | Only indirectly: restlessness, i.e. away from identity |
| Pre-1960 discography | `PublicReleaseEntry` (peak, no genre). Generated from identity | No |
| Identity drift | `ArtistEvolutionService` ratifies a coherent off-identity majority into `primaryGenre` (432 ratifications in seed 1001's 105 weeks; 1,320 projects with current identity != formation genre). Counts project genres, not hits | Yes: the new identity is retained thereafter |

Correction to an older note: "0 of 22,513 artists ever change identity" (memory `artist-identity-is-frozen`) is
**stale**. Evolution ratification is live in these runs. It still never reads results.

**Natural insertion point:** `RegisterTop40Hit` (the hit week, and the genre is on the record) records the hit genre.
`GetProjectIdentityRetention` / `ChooseGenreWithSelection` read it. Both are pure reads at selection time and draw no RNG.

## 2. Measurements (existing runs, no new sims)

Scripts (read-only): `SimLogs/act_genre_continuity.py`, `SimLogs/act_genre_continuity_cuts.py`,
`SimLogs/hist_hit_act_sample.py`. Outputs: `SimLogs/act-genre-continuity-summary.csv`,
`SimLogs/act-genre-continuity-pairs.csv.gz`, `SimLogs/hist-hit-act-entries-1960-64.csv`.

Runs (105 weeks, 1960-61): control = `followup-airplay-live-v1-control-requests-1001/2002`,
`followup-cover-holdout-control-requests-3003/4004`. Replicate arm = `followup-isolated-v1-contact-telem-requests-1001..4004`,
which gives the same numbers within about 1 point everywhere. Unit = consecutive **singles** by one act, from
`artist-project-identity` (`format == Single`), with peak taken from `lifecycles` + `records`. "Top 40" = peak <= 40.
Prior Top 40 counts are **in-run only**: hits from pre-1960 opening careers are not counted. Home format = the format
with the highest `FormatFitForGenre` among Top40/RnB/Country/MOR/Jazz/Gospel, from the catalog segment weights. This
mirrors `StationNetwork.Playlist.FormatSegments` and leaves out FullService, the 1960 generalist, which admits nearly
everything.

### 2.1 Switch rate by hit history (control, 4 seeds)

| Cut | pairs | genre switch | cross family | cross home format | off identity |
|---|---:|---:|---:|---:|---:|
| all | 24,176 | 26.5% | 19.7% | 19.7% | 15.0% |
| prior Top 40 = 0 | 18,852 | 27.0% | 20.2% | 20.0% | 15.3% |
| prior Top 40 = 1 | 3,986 | 24.5% | 17.6% | 18.9% | 13.4% |
| prior Top 40 = 2-3 | 1,185 | 26.8% | 19.1% | 18.8% | 15.5% |
| prior Top 40 = 4+ | 153 | 17.0% | 9.8% | 14.4% | 7.8% |
| right after a Top 40 | 2,017 | 24.6% | 17.6% | 19.1% | 16.3% |
| right after a #41-100 | 3,177 | 24.3% | 18.2% | 18.2% | 14.8% |
| right after no chart | 18,982 | 27.1% | 20.1% | 20.0% | 14.9% |

Per seed, "all" ranges from 26.0% to 27.0%. The 4+ dip is mostly the +.09 release-count retention plus a small sample.
It is not a response to hits.

- **Leaving the last hit's genre**, among acts with at least one hit: 25.7%. Ending in a genre the act has **never hit
  in**: 23.9%.
- Switches cross a home format **74%** of the time. Biggest flows: RnB->Top40 672, Top40->RnB 624, Top40->MOR 543,
  MOR->Top40 484, MOR<->Country 456. Top pairs: RnB->DooWop 212, RnB->Soul 198, DooWop->RnB 167, TeenPop->TraditionalPop
  146, Folk->Country 117, Soul->DooWop 116, TeenPop->EasyListening 92.
- Among hit acts' follow-ups that leave the last-hit genre, **76% cross that hit's home format**. 52% land back on the
  act's identity.

### 2.2 The off-identity hit is thrown away

| Hit just landed... | n | next single leaves the hit genre | next single back on identity |
|---|---:|---:|---:|
| on identity | 1,017 | 13.4% | 87.9% |
| off identity | 152 | **90.1%** | 76.3% |

### 2.3 Cohorts and tiers

- Switch rate by cohort: InitialLegacy 25.4%, RuntimeFormation 32.9%, EnabledInitialReserve 31.2%.
- Hit acts leaving the last-hit genre, by tier: Major 30.3%, Independent 27.0%, Small 27.0%, Boutique 22.7%, MidTier
  18.5%. Label fit pulls Majors toward their broad specialty lists.

### 2.4 Does a switch cost the follow-up? (population level: barely, today)

Hit acts' next-single Top 40 rate, control:

| prior Top 40 | same genre as last hit | off, same home format | off, crosses format |
|---|---:|---:|---:|
| 1 | 10.6% (n 2,953) | 6.3% (238) | 9.6% (795) |
| 2-3 | 17.2% (882) | 17.5% (80) | 19.7% (223) |
| 4+ | 22.3% (121) | 0/5 | 7.4% (27) |

Among follow-ups that charted at all: same 27.8% vs off 25.6% (band 1), 22.9% vs 26.0% (band 2-3), 23.5% vs 6.5% (4+, n=31).

The station-level fact from the follow-up trace stands: at stations that had played the act, format rejection was 30%
when the genre changed vs 2.5% when it matched. It does not show up as a population outcome difference **because
stations do not remember the act today**. A same-genre follow-up gets no credit at the stations that played the hit,
so changing genre loses little. Once `StationTrackRecordDesign.md` gives stations act memory, format continuity is
what lets that memory land. That is why the screen in §6 is stacked.

Context for the parent goal (not genre): the **sim's** follow-up odds fall as an act's hit count grows, while
**history's** rise.

| Hits so far | Sim (control, charted follow-ups) | History (charted Hot 100 entries 1960-64) |
|---:|---:|---:|
| 1 | 27% | 36% |
| 2-3 | 24% | 41% |
| 4+ | 20% | 53% |

## 3. Historical grounding (1960-64)

**Data we have:** `SimLogs/historical-hot100-1960-64/hot100_weekly.csv` (all Hot 100 positions, 1960-64) has **no
genre column**, and `discography_sample.csv` gives one genre per act. So consecutive-single style consistency cannot
be measured from our data. `hist_hit_act_sample.py` lists 136 acts with 3+ Top 40 hits in 1960-64 and their 1,537
charted entries (`SimLogs/hist-hit-act-entries-1960-64.csv`) as a tagging frame. Hand-tagging those entries' home
format would make the target measurable. A cheap check: tag a 30-act sample and look for each title on the Billboard
R&B and C&W charts.

**General knowledge. Flag every specific for verification before it calibrates anything:**

- **The follow-up to a hit was a sequel.** Producers re-cut the formula: Chubby Checker's twist and dance-craze run
  ("Let's Twist Again", "Slow Twistin'", "Limbo Rock"); Del Shannon's "Hats Off to Larry" after "Runaway"; the Four
  Seasons' falsetto string; the Shirelles, Drifters, Bobby Vee, Brenda Lee and Connie Francis singles runs. My rough
  estimate is that well over 85% of a hit act's next single stayed in the same radio format as the last hit.
  Unverified.
- **Style moves happened at the edges.** (a) On **LPs**: teen idols' standards albums, and Connie Francis's
  ethnic-language and country LPs, while her singles stayed pop. (b) **Next to the act's style, riding a fashion**:
  twist records in 1961-62 by acts from many styles (Sam Cooke's "Twistin' the Night Away"), and the folk-to-folk-rock
  turn in 1965. (c) **After a cold streak**: acts re-tooling, which the existing restlessness/roots mode already
  models.
- **A deliberate move to another format by a hit act was rare and newsworthy.** Ray Charles's *Modern Sounds in
  Country and Western Music* (1962) is the canonical case: an established star's LP-led move, with a label
  (ABC-Paramount) that let him make it. Bobby Darin's range (rock and roll -> standards -> folk) is the other famous
  case, and it was an identity statement, not a roll.
- **Records crossing over was not acts switching.** Nashville Sound records (Patsy Cline, Jim Reeves) played on both
  Country and Pop *as the same record*. The sim already models this through segment weights.

Implication: after a hit, keep the act in the hit's style and format, with a small sequel-adjacent wobble. After flops,
let it wander as today. Let a dying genre release its acts. Keep fashion moves to nearby styles open.

## 4. Proposed rule: hit-genre anchor (`--act-genre-anchor`)

### 4.1 State (new, saved on `SimulatedArtist`)

- `hitGenreEvidence: Dictionary<Genre, float>`, small. On each **single's** Top 40 credit in `RegisterTop40Hit`'s
  caller (`ArtistManager.OnRecordChartUpdated`, which has the record): add `1.0` to the record's canonical genre. Top
  10 adds `+0.5` more, #1 adds `+0.5` more. LP chart hits add half weight: an LP is the act's record, but radio
  continuity is about singles.
- `hitEvidenceWeek`: last update week. Decay is applied lazily at read time as `0.5^(weeksSince / 52)`, so there is no
  weekly pass.
- Flops reuse `consecutiveFlops`. It is already reset by a Top 40 and advanced by peak > 60 or never charted.
- Pre-1960 careers: seed evidence from `PublicReleaseEntry` hits, credited to the identity genre with the same decay
  from Jan 1960. This is optional; without it the 1960 stars start unanchored.
- Save/load: two fields. They are absent in old saves, which means empty evidence, which reproduces the current behaviour.

### 4.2 Pull

```
anchor   = argmax_g decayedEvidence[g]       (ties -> most recent hit)
H        = 1 - exp(-decayedEvidence[anchor]) one fresh Top 40 -> .63, two -> .86
F        = 0.55 ^ consecutiveFlops           1 flop -> .55, 2 -> .30, 3 -> .17
L        = clamp(baseRetention(anchor, year) / .82, 0, 1)    the anchor genre's lifecycle (existing curve)
P (pull) = H x F x L x Scale                 Scale default 1.0 (--act-genre-anchor-scale)
```

`L` is what keeps genre evolution working. When DooWop declines after 1963 or Folk dies in 1966, the anchor's own
retention curve falls, the pull fades with it, and the existing transition weights (adjacency, restlessness, roots
mode) move the act on.

### 4.3 Where the pull acts, in `ChooseGenreWithSelection`

1. **Retention target.** When `P >= .25` and the anchor is available (`CanRetainExistingProjectGenre(anchor)`),
   retain the **anchor** instead of the identity:
   `r = baseRetention(anchor) + (1 - baseRetention(anchor)) x .85 x P`.
   After one fresh on-identity hit in an established genre: r ~= .82 + .18 x .85 x .63 ~= .92. After one flop: ~.87.
   After three flops: ~.84, about today's value. A new `SelectionMode.RetainedAnchor` marks it.
2. **Format continuity in transitions.** On the weighted-transition branch, multiply each candidate's weight by
   `M(g) = 1 + .8 x P` if `FormatFitForGenre(g, homeFormat(anchor)) >= .5`, else `1 - .6 x P`.
   **Fashion exemption:** no penalty when g is Emerging/Established and rising with `GetAdjacency(anchor, g) >= .5`.
   This covers FolkRock from Folk, twist/dance genres from TeenPop and RockAndRoll, and Soul from RnB.
3. **Annual floor.** Acts with `P >= .5` skip the `candidateOverride` (0.9% of rolls) and take the normal path. Other
   acts still fill the floor.
4. **Identity is unchanged.** The anchor never writes `primaryGenre`. If an off-identity hit keeps the act there, the
   anchored singles form the coherent off-identity majority that `ArtistEvolutionService` already ratifies, so identity
   follows the hits through the existing budget, cooldown and outflow caps. Do **not** add a second ratification path.

### 4.4 What it deliberately leaves alone

- The label still decides whether the project happens (review, profit gate, issue gate). The anchor only changes
  which genre a project the label already wants is cut in. Label fit stays in the transition weights, so a Major can
  still drag an act toward its specialties when the pull is weak.
- Acts with no hits: no change at all, so formation and new-act genre supply are untouched.
- LPs: unchanged by default. `--lp-act-genre` keeps filing LPs under identity, and LPs are historically where the style
  experiments lived.

### 4.5 Optional sub-switches (screen separately, each reshuffles RNG)

- `--act-genre-anchor-reroll-key`: key the roll on (artist, project sequence) instead of `pipelineWeek`, so a gate
  failure re-rolls the same genre. First add a `projectSeq` column to `supply-selections` and measure how often
  re-rolls change genre.
- `--act-genre-anchor-material`: run the programme material search against the anchored genre when it differs from
  identity. This fixes identity-fit songs being stamped with another genre. It moves the roll ahead of the material
  search in `PrepareSlateMasterCore`.

## 5. Telemetry

- `supply-selections.csv` gets new columns: `anchorGenre, anchorEvidence, anchorPull, flopsSinceHit,
  anchorHomeFormat, retainedTarget (Identity|Anchor), formatMultiplier, fashionExempt, floorSkipped`.
- `artist-project-identity.csv` gets new columns: `anchorGenre, anchorPull, offAnchor`.
- No new file. `SimLogs/act_genre_continuity.py` reruns unchanged on the new run; add the run names.
- Log line at start: `ACT_GENRE_ANCHOR on scale=1.0 decayWeeks=52 flop=0.55 retainCap=0.85 format=+0.8/-0.6 adj=0.5`.

## 6. Screen plan

The user prefers short single-seed runs first. Each step is run only if the previous one passes.

1. **One seed, 105 weeks**, seed 1001, using the same flag set as `followup-airplay-live-v1-control-requests-1001`
   (reuse it as the control; name `--default-simulation-profile` per the headless rule; `--gzip-telemetry`). Run name
   `act-genre-anchor-v1-1001`.
   - Mechanism gates:
     - switch right after a Top 40 falls from 24.6% to <= 10%
     - leaving the hit genre after an off-identity hit falls from 90% to <= 35%
     - switch after 2+ flops unchanged within about 3 points
     - prior-0 switch rate unchanged
   - Guards:
     - annual genre unit shares within the seed noise floor (±3-4 points on any one genre is noise per `vacuum-filling-vs-sampling-variance`)
     - Retained+RetainedAnchor share does not exceed about 85%
2. **Stacked with the track-record switch** (when `StationTrackRecordDesign.md` lands), same seed. Outcome reads:
   - format rejection at stations that had played the act
   - next-single Top 40 rate by prior-hit band (target: rising with band, as in history)
   - count of acts reaching a 4th Top 40
   - Top 40 slots taken by repeat acts
3. **Four seeds** (1001-4004) for the outcome reads. Top 10 share claims need 8 seeds (`three-seed-paired-se-understates-reshuffle`).
4. **Decade check, last** (it is the only way to see genre evolution). One paired decade seed, per
   `decade-ab-only-at-audit-end`. Read:
   - FolkRock 1965-67 project count and the number of Folk-identity acts converting
   - DooWop / TraditionalPop decline curves
   - Soul and Country share against the formation-affinity calibration
   - British bridge genres
   - evolution ratification counts by trigger

## 7. Risks

- **Rich-get-richer genre supply.** The anchor retains whatever genre hit, and retained rolls skip the label and
  global concentration brakes. A hot genre could gain supply from its own hits. Watch annual genre shares. If it
  drifts, apply the global brake to RetainedAnchor rolls.
- **Calibrations sized on today's transition flow.** Country's split-compensated affinity (3.0) and Soul's ramp were
  sized with 20% of rolls transitioning. Anchoring hit acts trims transitions a little (hit acts are about 22% of
  pairs), which could shift those shares.
- **Ratification feedback.** Anchored off-identity singles will ratify more identities. Retention then reads the new
  identity's baseline, which is the positive feedback noted in `artist-identity-is-frozen`. The existing caps
  (budget, cooldown, outflow) must hold. Read the ratification counts.
- **Evolution blocked.** If `L` lags a genre's decline, acts stay in a fading genre. The fashion exemption and the
  flop decay are the release valves. Check FolkRock 1965 and the DooWop tail in the decade check.
- **Small payoff alone.** §2.4 shows little outcome difference today. Do not judge the switch on Top 40 counts
  without the station-memory build.
- **RNG.** Any change to selection reshuffles the stream (`one-conversion-reshuffles-the-rng-stream`). Judge by the
  mechanism gates on one seed, and judge outcomes on four seeds.
- **Measurement caveats.** Prior hit counts are in-run only, so the 1960 stars' pre-1960 hits are invisible. Home
  format leaves out FullService. The historical consistency figure is an estimate until the tagging in §3 is done.
