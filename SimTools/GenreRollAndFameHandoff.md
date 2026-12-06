# Genre roll, fame and hits: review and design

First written 2026-12-03 on branch `band-breakup-expansion` as a handoff for outside review. Revised the same day
after two outside reviews (Gemini, Astra), a check of their claims against the code, and new measurements against the
1960-64 Hot 100. Status: findings and design. Nothing in Part 5 is built.

**The author's priority (2026-12-03).** Hits must respect fame, the song and the genre. Fame must emerge from what
people hear and do, and the model must have the systems that let it. "Think of this project like the Dwarf Fortress of
music industry sims. We want complete fidelity."

All runs are 156 weeks, seed 1001, with this bundle:

```
--weeks=156 --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle --default-simulation-profile
--act-decides --solo-gate-headliner --spotlight-tenure-exempt --opening-leaving-clause --gzip-telemetry
```

Telemetry is in `SimLogs/<run>-*.csv(.gz)`. History is in `SimLogs/historical-hot100-1960-64/`.

| Run | What it adds to the bundle |
|---|---|
| `bbx156-sghsteactlc-1001` | Control (fame stays on the act). |
| `fc2-arm-1001` | `--fame-claims`: a leaver takes their share of the act's fans. |
| `fcf15-1001`, `fcf15no55-1001` | `--fame-claims-follow=1.5`, then also `--fame-claims-nameowned-members=.55`. |
| `fs52-1001` | `--force-solo-week=52`: the best-known group member goes solo at week 52, without fame claims. |
| `fs52fc-1001` | The same force, with `--fame-claims`. |

---

## Part 0. Summary

**What decides a hit today.** A single's sales are multiplied by a hidden response drawn once per record. Below a
threshold the record barely sells; above it, it sells. In the active profile only one thing moves that threshold: how
recently the act had a Top 40 hit. The draw ignores the song, the genre, the act's fans, its followers and its
recognition. The song and the genre still change how much a record sells, by about 3x across the quality range. The
draw changes it by more than 10x.

**What fame does today.** Fame reaches a record through nine channels. Six of them read a chart clock (weeks since the
act's last Top 40 or Top 10). Three read people (recognition, fan heads, followers), and those three change only how
much a record sells, never whether it hits.

**What history says fame does** (Part 2). A known act's records chart far more often, debut higher and peak sooner.
But once a record is in the Top 40, a new act's record is *more* likely to reach the Top 10 (44%) than a known act's
(30%). And an act's second hit is the hardest: acts with exactly one prior Top 40 convert their next entries worst.
Fame buys a hearing; the record decides how far it goes. The sim gets the first part roughly right, and the other two
backwards.

**The design** (Part 5). Fame lives in people: each region, taste segment and birth cohort holds a relationship with
each act (knows the name, likes them, fan, die-hard). Gatekeepers (distributors, jukebox operators, programmers,
reviewers, TV bookers) read trade evidence, including chart history, and decide who gets heard. The people who hear a
record respond to the song, the performance and the style, through their own taste and their attachment to the act,
plus luck. What they do writes fame back. Each chart-clock shortcut is retired when the mechanism it stands for is
built.

**Corrections to the first draft of this handoff:**

1. "Week 1 looks the same for hits and flops" was true of cleared units only. Raw week-1 demand differs by up to 40x;
   first stock and the singles purse hide it (Part 1.5).
2. The declining-genre penalty `x (1 - .8 x (1 - position))` does not apply to DooWop, which has a death year
   (Part 3.1).
3. Fan capture is not a plain `sqrt(fit)` on the genre. Segments are weighted by their size in the region, segments
   the new genre does not reach count zero, and the record's second genre is ignored (Part 4.2).
4. Recognition does not lift a record "into the range where ignition can happen". It moves no odds at all (Part 1.2).
5. The forced-solo runs change several inputs at once (fans, followers, reputation, momentum, hit dates, record ids),
   so they cannot price what fans alone are worth (Part 4.5).
6. The DooWop leave rate comes from ordinary weighted transitions (252 of 257 in 1961), not the annual floor.

---

## Part 1. What decides a hit today

### 1.1 The demand chain

`ChartSimulator.CalculateRegionalSales` (about line 441) computes each region's weekly demand for a single as
potential buyers x aware fraction x conversion rate.

- **Aware fraction:** a 40/60 blend of national and regional awareness, chart floors, then discovery odds from chart,
  momentum and radio (their geometric mean, `CalculateSingleDemandStages`, about line 727).
- **Conversion:** `.07 x quality^4`, multiplied by market exhaustion, label reach, chart exposure (racks, jukeboxes,
  booth), `SingleCommercialFit.Multiplier` (line 551), the release ramp, age decay, genre acceptance, regional genre
  taste, format, sentiment, distribution and season.
- **Fans:** `ArtistFanbase.Demand` (line 650) then swaps the captured fans' share of anonymous demand for their own
  purchase intent.
- **Supply:** demand is clipped by stock in shops and shelf capacity, then rationed against the regional singles purse.

### 1.2 The connect draw

`SingleCommercialFit.National` (`Systems/SingleCommercialFit.cs`, about line 182) draws `z ~ N(0,1)`, keyed by the
record's id. The record connects if `z` clears a threshold `k`:

```
k = kink - LaunchWeight x (awareness - .2) - PushWeight x (push - .35) - ActRecordWeight x actRecord
```

- `kink` = 1.04 (a 15% hit share).
- Below `k`, the factor falls 2.5 per standard deviation, floored at .12 of the mean.
- Above `k`, it rises 1 per standard deviation, measured from the unshifted kink (odds-only mode), and a proven act's
  connected record adds `.4 x actRecord` in log (`--single-commercial-fit-act-record-size`).
- Profile values (`Systems/SimulationArguments.cs`, about line 277): launch weight **0** (it was 1.25 in
  media-atmosphere-v3), push weight **0**, act-record weight **2**, odds only.
- `actRecord` = `0.5^(weeks since the act's last Top 40 / 26)`, zero after 104 weeks.

So the odds of connecting depend on one thing:

| Act's last Top 40 | `actRecord` | `k` | Odds of connecting |
|---|---|---|---|
| None in 104 weeks | 0 | 1.04 | 15% |
| Dennis White's first solo single (copied hit dates) | .335 | .37 | 36% |
| About 8 weeks ago | .8 | -.56 | 71% |
| This week | 1.0 | -.96 | 83% |

- **Not read:** the song (hook, production), the record's genre, the act's fan heads, followers and recognition, launch
  awareness, the label's push.
- `z` is keyed by record id, so a different release week or departure path gives the same person a different public
  response.
- The station pick (`--station-picks-score=fit`, `StationNetwork.Playlist.cs` about line 574) lets programmers hear a
  noisy copy of the same draw, so radio and shops agree on the draw before either has evidence.

### 1.3 Where fame enters today

| Channel | Flag (profile value) | Reads | Acts on |
|---|---|---|---|
| Act record, odds | `--single-commercial-fit-act-record-weight=2` | weeks since the last Top 40 | the connect threshold |
| Act record, size | `--single-commercial-fit-act-record-size=0.4` | the same | how far a connected record sells |
| Hit-act fit floor | `--hit-act-fit-floor=0.6` | weeks since the last Top 10 | a floor under a later record's response |
| Hit-act hype | `--hit-act-hype=0.3` | weeks since the last Top 10 / Top 40 | launch awareness |
| Known-act airplay | `--known-act-airplay=0.1` | a Top 40 in the lane's hot window | radio push while on the Hot 100 |
| Senior cooling | `--senior-cooling` | a year without a Top 40 | cools launch recognition |
| Recognition | `--enable-artist-recognition` | act recognition, standing, best member | awareness up to +.115, stock up to x1.30, radio up to +.075 |
| Fan heads | `--artist-fanbase=0.25` | `ArtistFanbase` cells | launch demand (replaces the anonymous share) |
| Followers | `--follower-demand`, `--advance-orders-sell-through` | media following | share of the purse, advance orders, live rooms |

The first six read a chart clock. Only the last three are held by people.

### 1.4 What the song and the genre do today

- **The song** enters conversion as `quality^4` and fan demand as `quality^1.5`. Across the quality quartiles of
  1961-62 launches by acts with no Top 40 in the run (`fs52fc-1001`, 6,907 singles), the Top 40 rate is .6%, 1.3%,
  2.9% and 6.7% (median quality .59, .66, .71, .78). Inside the top quality quartile, launch awareness quartiles run
  4.0% to 8.7%. Recognition above .10 gives 8.4% against 2.6% for acts at or below .02 (n = 83).
- **The genre** enters conversion through acceptance, regional taste, format and specialist normalizers, and enters
  fan demand through launch capture (Part 4.2).
- Neither enters the draw, which moves sales by more than an order of magnitude. Quality moves conversion by about 3x
  between the medians of the bottom and top quartiles (`(.78 / .59)^4`).

### 1.5 Week 1 (correction)

The first draft read cleared units. Raw demand tells a different story (`fs52fc-1001` and `fc2-arm-1001`, summed over
regions):

| Record | Run | Week-1 raw demand | Week-1 serviceable | Week-1 cleared | First-stock fill | Peak |
|---|---|---|---|---|---|---|
| gen_14949 | `fs52fc` | 72,117 | 11,536 | 1,372 | .42 | #1 |
| gen_15303 | `fs52fc` | 58,511 | 14,211 | 1,480 | .34 | #1 |
| gen_10022 | `fs52fc` | 6,428 | 6,462 | 814 | .90 | #5 |
| gen_17957 | `fc2-arm` | 8,998 | 6,353 | 762 | .79 | #7 |
| gen_11759 | `fc2-arm` | 5,304 | 6,865 | 780 | .93 | none |
| gen_12515 | `fc2-arm` | 1,667 | 6,434 | 716 | 1.00 | none |
| gen_16651 | `fc2-arm` | 2,189 | 8,299 | 1,009 | 1.00 | none |

- The hit is mostly decided at launch, by the draw.
- First stock fills a third to a half of the biggest launches in week 1. Reorders catch up in week 2, which is the
  "ignition" the first draft saw.
- **Every record clears 10-13% of its serviceable demand, every week.** Market-wide serviceable singles intent was
  .99B units (1960), 1.24B (1961) and 1.27B (1962) against a purse of about 127M a year (`market-clearing-weekly`).
  This is the known open item that singles intent runs 6-10x the purse (follower die-hard design, part B). It is
  uniform, so it does not separate hits from flops. But it rations fans exactly like casual intent.

### 1.6 Dennis White, read again

`fs52fc-1001` (fame claims, forced solo at week 52, 30k fan heads and 87k followers carried):

| Single | Genre | Quality | `actRecord` | Odds | Debut | Peak |
|---|---|---|---|---|---|---|
| gen_10022 | EasyListening | .89 | .34 | 36% | 95 | #5 |
| gen_11012 | Country | .82 | .88 | 76% | 85 | #6 |
| gen_14949 | DooWop | .84 | .81 | 72% | 52 | #1 |
| gen_15303 | TraditionalPop | .81 | .79 | 71% | 49 | #1 |
| gen_19722 | RnB | .79 | .77 | 69% | 87 | #87 |
| gen_22985 | DooWop | .82 | .97 | 82% | 67 | #10 |
| gen_24547 | Soul | .80 | .81 | 72% | 71 | #71 |

- Without claims (`fs52-1001`) he had no copied hit dates (`actRecord` 0, 15% odds), awareness .42-.44, and sold
  30-150 copies a week.
- Astra reconstructed the seven national draws: the five that cleared the threshold reached the Top 10, and the two
  that missed peaked at #87 and #71.
- His odds came from copied hit dates, which a solo act gets only if its claim on the group's fans reaches 10%
  (`FameClaims.HitDateFloor`). The 30k fans moved none of them.

---

## Part 2. What history says fame does

Hot 100 entries 1961-64 (`hot100_weekly.csv`, 2,743 entries), against AI singles launched in 1961-62 in `fs52fc-1001`
(1,164 Hot 100 entries). "Prior Top 40s" counts the act's earlier Top 40 records from the data start (December 1959 in
history, run week 1 in the sim), so "0" includes acts with 1950s hits in both.

**Per Hot 100 entry:**

| Prior Top 40s | History n | Top 40 | Top 10 | Median debut | Debut in top 60 | Weeks to peak | Sim n | Top 40 | Top 10 | Median debut | Debut in top 60 | Weeks to peak |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 0 | 1,010 | 42.0% | 18.6% | 92 | 1.8% | 5 | 559 | 35.2% | 13.1% | 93 | 0.7% | 4 |
| 1 | 539 | 33.4% | 10.0% | 90 | 1.3% | 4 | 229 | 35.4% | 15.7% | 92 | 0.0% | 5 |
| 2-3 | 499 | 39.1% | 13.6% | 89 | 1.6% | 4 | 179 | 44.7% | 26.3% | 91 | 2.2% | 6 |
| 4+ | 695 | 52.7% | 16.0% | 85 | 4.9% | 4 | 197 | 48.2% | 23.4% | 88 | 2.0% | 6 |

**Per Top 40 record, the share that reached the Top 10:**

| Prior Top 40s | History | Sim |
|---|---|---|
| 0 | 44.3% (424) | 37.1% (197) |
| 1 | 30.0% (180) | 44.4% (81) |
| 2-3 | 34.9% (195) | 58.8% (80) |
| 4+ | 30.3% (366) | 48.4% (95) |

**Per release.** Sim 1961-62: acts with 0 / 1 / 2-3 / 4+ prior Top 40s chart 8% / 35% / 53% / 82% of their singles,
and reach the Top 40 with 3% / 12% / 24% / 39%. History has no full release list. The discography sample
(`discography_sample.csv`, 38 act-years of star acts, 178 singles) has 85 Hot 100 entries per 100 singles and 51 Top
40s (two-sided hits count twice). Release cadence: star acts (8+ charting releases in 1960-64) put 2.96 charting
releases on the Hot 100 per active year, against 1.11 for one- and two-hit acts (`release-cadence-history.txt`).

**Reading.** The sim gets per-release charting roughly right. It misses four things:

1. **Fame makes hits bigger in the sim, not in history.** Among Top 40 records, new acts reach the Top 10 most often
   in history (44% against 30-35%) and least often in the sim (37% against 44-59%). The act-record size lift and the
   fit floor make a proven act's hit larger. In history, fame gets the record heard and the record sets its height.
2. **Known acts start faster in history and slower in the sim.** History: a 4+ act debuts at a median 85 against 92,
   is 2.7x as likely to debut in the top 60, and peaks a week sooner. Sim: the debut gap is smaller, and known acts
   peak two weeks *later*. In history a known act's record is played and bought in its first week (adds on name,
   advance orders, fans). In the sim, fans' first-week demand is cut by first stock and the purse.
3. **No second-record stall.** History's acts with exactly one prior Top 40 convert their next entries worst (33% Top
   40, 10% Top 10). The public bought the song and did not attach to the act. The sim treats a one-hit act like a
   proven one (35%, 16%), because one Top 40 sets the same clock.
4. **Fame stops at the clock.** After 104 weeks without a Top 40, an act gets no odds help, whatever its following. A
   star back after two fallow years, an act famous from television, and a leaver carrying 30k fans but no copied hit
   dates all launch like unknowns.

Other references, from earlier work: history's hit acts put 2.43 records on the Hot 100 in the 52 weeks after their
first Top 10 (sim 1.07, October 2026); repeat-hit share of Top 40 acts in 1966 is 63-65%; the top 5% of hit acts hold
about 24% of chart weeks; 2 of the 3 group leads who left in 1960 had solo hits (Dion, Ben E. King; Tony Williams did
not).

---

## Part 3. The genre roll

### 3.1 What happens (corrected)

Each time an AI label prepares a project, it searches for material, approves the project, rolls a genre, records the
master, and stamps the rolled genre on it.

- **Material is searched in the act's own genre** (`CompetitorManager.MaterialSearch.cs`, about line 174).
- **The roll comes after the project review** (`CompetitorManager.ReleaseProgramme.cs`, about line 118):
  `ChooseEnabledGenreSupply` calls `GenreSupplyService.ChooseGenreWithSelection`.
- **The master is made from the real artist**, then `ApplyProjectGenre` (`CompetitorManager.cs`, about line 2869) sets
  the record's primary genre to the rolled one and its second genre to the act's. On an LP every track gets the rolled
  genre.
- **A failed profit gate re-rolls.** The slot is postponed and tried again in a later week, with the week in the roll's
  key, so a session can change genre without anyone changing the plan.
- **Step 1, keep the act's genre.** A keyed roll against `GetProjectIdentityRetention` (`GenreSupplyService.cs`, about
  line 303): `.22 + .60 x (baseline / peak baseline)`. Genres with a death year fade toward .18 after it. Only genres
  *without* a death year take `x (1 - .8 x (1 - position))` on a falling slope. Any falling slope adds `slope x .5`. The
  act gets `+.03` per past release, up to 3. Clamped to .12-.88. **The act's own results are never read.**
- **Step 2, otherwise draw** from every genre available that year, weighted by `GetSupplyWeight`: demand, identity
  fit (in the profile, `--enable-adjacency-identity-fit`: primary high, secondary 2.25, adjacent genres by edge
  strength, no edge .55), label fit, declining x.35, concentration brakes, British bridge and formation affinity.
- **Country's x2.2 formation affinity also weights project moves**, because `--split-formation-affinity` is not in
  the profile. For a DooWop act, Country's weight is about `.55 x 2.2 = 1.2` times demand, as large as an adjacent
  genre's.
- **The annual floor** adds genres with fewer than 3 picks world-wide that year to the candidates.
- Telemetry: `supply-selections.csv.gz`, `artist-project-identity.csv.gz`, `song-material.csv.gz`, `writer-songs.csv`.

### 3.2 What it does (`fs52fc-1001`)

- **All 1961 project picks:** 16% leave the act's genre.
- **DooWop acts in 1961:** 257 of 1,010 picks leave (252 weighted transitions, 5 annual floor), to RnB 38, Soul 35,
  Country 35, EasyListening 22, TeenPop 20, TraditionalPop 20 and Jazz 13. Issued singles by DooWop acts in another
  genre: 30 of 264 in 1960, 97 of 345 in 1961, 119 of 270 in 1962.
- **Artist-written recordings in a genre other than their book song:** 552 of 2,746 (20.1%). The first draft's 20.5%
  also counted 1,009 covers of recent hits, which should be measured apart: reinterpreting a hit is real behaviour.
- **Hit acts leave as often as anyone.** Singles by acts with a Top 40 in about the last six months (`actRecord` > .5)
  are off-genre 16.4%, against 16.0% for acts with none. For DooWop acts, 20% against 29%.
- **Dennis White:** every song he wrote is DooWop. In `fs52fc-1001` his singles were EasyListening, Country, DooWop,
  TraditionalPop, RnB, DooWop and Soul. "Bedroom of Maybe" (`wss_mus_004032_25`, DooWop) was released as Country and
  reached #6. In `fc2-arm-1001` the same person drew DooWop every time.

### 3.3 History

- **Fading doo-wop and R&B singers were usually moved upmarket**, to standards and adult pop: the Platters' standards,
  Jackie Wilson's "Night" (1960), Clyde McPhatter at MGM and Mercury, Tony Williams into supper-club pop. So DooWop ->
  TraditionalPop and EasyListening moves fit the period, and Gemini's proposed floor cut would choke them.
- **Distant crossovers came through a song.** Solomon Burke's first Atlantic hit, "Just Out of Reach" (1961), was a
  country song cut by an R&B singer. Ray Charles pitched his own country album to a doubtful ABC-Paramount (1962).
  Ben E. King took material meant for the Drifters into his solo work ("Stand by Me").
- **Labels kept hit acts in their lane.** Changing a working formula was the exception; experiments followed failure
  or a fading style.

### 3.4 Design

1. **A session has one direction, set once and kept through postponements.** A label-led session picks a lane and
   finds songs for it. A writer-led session starts from the writer's song, and the record's genre is the song's, at
   most moved to an adjacent style by the arrangement. The direction is saved on the slate item, so a re-roll cannot
   happen.
2. **A distant crossover needs a concrete cause:** an outside song in that genre, or a producer or arranger from it.
   Then DooWop -> Country happens only when a country song was chosen, as with Solomon Burke.
3. **Retention reads the act's own results.** A hit act stays in its lane. An act that keeps failing is moved, more
   often when its genre is fading. Genres then drift because acts fail in dying genres, which the genre curves already
   produce, rather than at a flat 16%. The 16% world-wide rate and the three historical soloists are reference points,
   not targets.
4. **Test `--split-formation-affinity` (with its Country 3.0) in this bundle.** It is built and had the best decade
   score measured (sumAbsErr 302.1 against 309.2), and it removes the Country leak into project moves.
5. **Genre costs fans through taste, not a capture discount** (Part 5.2 C): a record in a style the fans do not like
   gets a weaker response from them.

Each of 1-3 moves project genres and needs the decade A/B on genre shares against the canonical decade flags.

---

## Part 4. What an artist's audience holds today (corrected)

### 4.1 Recognition (awareness of the name)

- **Stores:** `publicRecognition` and `culturalStanding` (0-1) on `SimulatedArtist`; `ArtistRecognitionService`.
- **Earned at milestones**, once per record, with diminishing returns: chart entry .007, Top 40 .022, Top 10 .045,
  #1 .085; a run-complete gain; landmark albums; television and media; live draw.
- **Decay per week:** recognition x.9975, standing x.9992.
- **Read at launch:** `LaunchRecognition` = recognition + .20 x standing + .15 x the best member's
  `creativeReputation`, cooled by `--senior-cooling`. It adds up to +.115 launch awareness, x1.30 stock and +.075
  radio heat. **It does not move the connect odds** (launch weight 0).
- **Members' fame:** 90% of each act gain is added to current members' `personalRecognition`, split by visibility. A
  solo spin-out starts with `publicRecognition = personalRecognition`.

### 4.2 Returning buyers (`ArtistFanbase`)

- **Store:** `fanbase.regions[region][segment]` heads, with birth-cohort cells and per-holder claims.
- **Recruitment** (`SettleWeek`): anonymous cleared units x .35 x `clamp((quality - .4) / .4)`, routed by the
  record's primary genre (`Route`: the genre's segment weights x segment capacity in the region), saturating against
  capacity. Quality below .6 loses returning buyers.
- **Decay:** half-life 104 weeks (group fandom may differ).
- **Launch capture** (`CaptureLaunch`, about line 202): each segment's heads x `min(1, sqrt(route weight / largest
  route weight))` for the record's primary genre. Because the route weight includes segment size, a fan in a small
  segment counts less even when the genre suits them. A segment the genre does not reach counts zero. The second genre
  is not read.
- **Demand** (`Blend`, about line 236): removes the captured fans' share of the region's anonymous demand and adds
  their intent: `trial rate (.25) x quality^1.5 x (.5 + .5 x cold fit) x (awareness + .35) x attention share x
  .5^(age / 8)`. Cleared fan units are the fans' share of the region's cleared units.
- **Size:** Dennis White's Easy Listening debut captured 16,667 heads, with raw fan intent 1,859, of which 468 cleared
  (57% of the single's 814 week-1 units). His later #1 captured 106,261 heads: raw fan intent 15,794 exceeded all the
  single's serviceable demand (11,536), and 527 cleared.

### 4.3 Media following

- **Store:** per act and region, young followers by join year (they age into adults), adult followers, adult regard,
  salience and a state (sensation, phenomenon).
- **Read** (`--follower-demand`): followers' intent moves units within the purse, dealers stock their intent as
  advance orders (sized to the region's sell-through since 2026-12-01), and followers come to live rooms.
- **Size:** for Dennis White's hits, followers were granted 2-9% of units.

### 4.4 Quality and heat on the act

`reputation`, `criticalAcclaim`, `momentum`, adult regard, `careerState` (the old ladder; in the profile its
awareness arm is replaced by recognition) and the hit clocks (`hitCadence`, `hype`, `seniorCooling`).

### 4.5 What the forced-solo runs can and cannot show

With `--fame-claims`, Dennis White received about 30,174 fan heads, 86,909 followers, part of the parent's
reputation and momentum, and aged hit dates. His first single's `actRecord` went from 0 to .335. The two runs also
drew different record ids. So `fs52` against `fs52fc` prices the whole transfer, not fans alone. Pricing each input
needs the replay probe (Part 5.5, F0).

---

## Part 5. Design: fame that lives in people

### 5.1 Principles

1. **Fame is held by people.** Every effect fame has on a record is computed from the people who know or like the act,
   region by region and cell by cell. A chart date is never a property of the public.
2. **Gatekeepers read the trade.** Distributors, one-stops, jukebox operators, programmers, trade reviewers and
   television bookers decide who gets heard, from evidence: the act's last records' sales, the label, their own ear,
   fan mail and requests. Chart history belongs here, as evidence these people read.
3. **The record decides.** Once heard, people respond to the song, the performance and the style, through their own
   taste and their attachment to the act. Luck stays, as taste no one can foresee, not as the whole answer.
4. **Fame is earned from encounters.** People who hear a record and like it learn the name. People who like several
   become fans. Television and press spread the name without the liking. Absence, disappointment, ageing and changing
   taste take it away.
5. **No shortcut where a mechanism exists.** Each chart-clock channel in Part 1.3 is retired in the same step that
   builds what it stands for, so nothing is counted twice.

### 5.2 The model

**A. The audience ledger.** The strata are the fan cells already built: region x segment x birth cohort
(`FanCohorts`), which a buyer panel would later sample (`Data/BuyerPopulationCells1960.csv`, panel 1:250). For each
act, each cell holds counts of people on a ladder:

| Rung | Meaning | Today's nearest store |
|---|---|---|
| Knows the name | has heard of the act | `publicRecognition` (one national number) |
| Likes them | has heard records and liked them | follower regard (adults only) |
| Fan | buys a new record when they hear it and like it | fan heads, followers |
| Die-hard | seeks the record out and buys on release | not modelled (agreed design, follower part B) |

The three stores today overlap and disagree in kind (a share, heads, followers). The ledger makes them one account,
held in people. A member of a group can hold their own rungs (the voice, the face), which is what the band-fame claims
are (`BandFameRedesignDirective.md` §3.2).

**B. Exposure: who hears the record.** Per cell per week, the chance a person hears it, by channel:

- radio, from spins on the stations in the region whose formats the cell listens to (the station network exists);
- jukeboxes, from operators' purchases, mostly youth cells;
- television (Bandstand, variety shows) from the media atmosphere;
- shops and listening booths, from stock and rack position;
- word of mouth, from people in the cell who took the record;
- seeking: fans and die-hards hear it because they look for it (fan clubs, teen magazines, release-day trips).

Knowing the name raises the chance a heard record is noticed and attributed ("the new Dennis White"). This replaces the
recognition awareness lift and the single blended awareness.

**C. Response: who takes the record.** A person who hears it takes it (wants it) with probability
`Phi((appeal - threshold) / spread)` for their cell. The record's appeal to a cell is a sum of named parts:

- **Song:** a property of the composition (hook, lyric, novelty, danceability). The same song cut by two acts shares
  it, so covers and answer records compete for the same appeal, as they did. Labels see only a noisy read (the A&R
  ear), which keeps hits unforeseeable.
- **Performance:** the act and the session (voice, arrangement, production).
- **Style fit:** the record's genre and second style against the cell's taste (segment x cohort x region). This
  replaces launch capture's `sqrt(segment fit)` and is the cell-level form of genre acceptance.
- **Attachment:** the cell's rungs for this act. Fans give a record a fair hearing and like a familiar voice more; that
  shifts appeal up, but does not guarantee a take. A fan who hears a weak record and does not take it is disappointed.
- **Trend:** genre heat, dance crazes, novelty fatigue.
- **Taste noise:** keyed by record, with a national part and regional and segment parts, sized to history's
  unpredictability. This is today's `z`, reduced to what is truly unforeseeable.

Die-hards buy on release whatever the appeal (about one release in three, per the agreed follower design), and clear
ahead of the purse ration. Takers buy through the cell's purse and format preference.

"Most records connect with nobody but their fans" becomes an outcome: the spread of appeal against the cells'
thresholds. The 15% hit share and the flop bottom become calibration checks, not parameters. A star's weak record sells
to its fans and stalls in the 30s to 60s; a strong one spreads past them through word of mouth and radio.

**D. Gatekeepers: who gets heard.** Each is an actor with evidence and a decision:

| Gatekeeper | Reads | Decides | Built today |
|---|---|---|---|
| Distributors, one-stops, racks | the act's last records' sell-through in their region, the label, trade picks, fan-club and follower intent | advance orders, so first stock | launch stock share .1, sell-through reorders, follower advance orders |
| Jukebox operators | the act's name and recent sales, youth locations | which new records go on the boxes | no |
| Programmers and DJs | their ear (a noisy read of the record's appeal to *their* audience), the act's chart record, requests from fans, label push, payola | add, trial on name, keep or drop | station picks (`fit`, reads the draw), trials, known-act airplay, playlist meetings |
| Trade reviewers | their ear and the act's name | weekly picks, read by programmers and dealers | no |
| Television bookers | fame and current hits | bookings | standing guests, residencies |
| The label (A&R, song pluggers) | the act's results | genre direction (Part 3.4), promotion, which songs get pitched to the act | release programme, material search |

A known act gets a trial on name; listeners' response (requests, local sales) decides whether it stays. That is "fame
buys a hearing, the record decides", built from the people who did it.

**E. Earning and losing fame.** The ledger is written from encounters, per cell:

- **Heard -> knows the name**, with a chance that depends on how identifiable the act is (back-announcing, a face on
  television, a distinctive voice, several records). A record heard many times by people who never learn the name is a
  hit for the song, not the act. This is the second-record stall, from mechanism.
- **Took -> likes them** more. **Bought, and liked several records -> fan.** Fans with live and television contact ->
  die-hards.
- **Television and press -> knows the name** without a record. **Live shows -> likes them, die-hards** (local rooms).
- **Losses:** disappointment (fans who hear weak records), absence (nothing new heard), ageing (a cohort moves to
  adult segments and its tastes), taste drift (the cohort's genre tastes move, as with the British Invasion).
- Chart milestones stop writing fame directly. The chart is a measurement; the fame came from the people who heard the
  record. Television bookers reading the chart is how a chart position spreads a name.

**F. Persons.** Attachment can point at a member. A spin-out keeps what people felt for the voice. The band-fame
claims become the share of each cell's attachment held by each member, the unit and the name.

### 5.3 What each shortcut becomes

| Shortcut today | What it stands for | Replaced by | Phase |
|---|---|---|---|
| Act record, odds (weight 2) | the public gives a proven act's record a better hearing | attachment in the response (C), programmers' trial on name (D) | F3, F4 |
| Act record, size (.4) | nothing in history (Part 2, point 1) | retired | F3 |
| Hit-act fit floor (.6) | stations and fans hold a known act's record a few weeks | die-hards and fans buying (C), trial on name (D) | F3, F4 |
| Hit-act hype (.3 awareness) | trade buzz after a hit | distributors' orders and programmers' adds reading recent sales (D) | F4 |
| Known-act airplay (.1) | programmers play a known act on name | the programmer's add rule (D) | F4 |
| Senior cooling | an act out of the charts fades | absence (E), gatekeepers reading recent results (D) | F4, F5 |
| Recognition launch lifts | knowing the name gets a record noticed | knows-the-name in exposure (B) | F3 |
| `sqrt(segment fit)` capture | fans do not follow a style they do not like | style fit (C) | F2 |
| Fan replacement blend | fans are part of the market | rungs in the response, die-hards ahead of the ration (C) | F3 |
| Recruitment from anonymous units x quality | buyers who liked it come back | encounter writers (E) | F5 |
| Station `fit` pick reading the draw | the programmer's ear | the programmer hears appeal to his audience, noisily (D) | F2 |
| Genre roll after the master | the label's direction | the session direction (Part 3.4) | F6 |

### 5.4 Targets and guards

**Targets** (Part 2; history first, sim today second):

| Target | History | Sim today |
|---|---|---|
| Top 10 share of Top 40 records, new acts against known acts | 44% against 30-35% | 37% against 44-59% |
| Median debut, 4+ prior Top 40s against none | 85 against 92 | 88 against 93 |
| Debut in the top 60, 4+ against none | 4.9% against 1.8% | 2.0% against 0.7% |
| Weeks to peak, 4+ against none | 4 against 5 | 6 against 4 |
| Entry -> Top 40 after exactly one prior Top 40 | 33% (below new acts' 42%) | 35% (same as new acts) |
| Hot 100 entries per single, star acts | about 85% | 82% (4+ prior) |
| Records on the Hot 100 within 52 weeks of a first Top 10 | 2.43 | 1.07 (October 2026) |
| 1960 group leads with solo hits | 2 of 3 | 1-2 of 12-13 hit-group spin-outs |

**Guards** (must hold): decade genre shares (canonical decade flags), Big-5 and Major Top 10 share, the flop bottom
(early-single median, share under 2k units), #1 weekly sales, repeat-hit share (1966 history 63-65%), the top 5% of
hit acts' chart weeks (about 24%), total single units and the economy.

### 5.5 Phases

Each phase is opt-in until adopted, screened on paired 104- or 156-week runs, with one decade A/B at the end of the
branch.

- **F0. Repair and measure.**
  - Fix the hit-date wrap (Part 7).
  - Build a fame scorer that prints Part 2's tables for history and any run.
  - Build a replay probe: the same master, draw, label, release week and competing slate, changing fan heads,
    followers, recognition and hit dates one at a time. That prices each input before anything is tuned.
- **F1. The audience ledger, observe only.** Build the ledger from today's stores and log it. No reader changes; the
  run is byte-identical. Design: "F1 design" below.
- **F2. Named appeal.** Split the draw into song, performance, style fit and taste noise, scaled so the total spread
  and the 15% connect share hold. Move the programmers' `fit` ear onto appeal. Retire `sqrt(segment fit)`. Watch for
  double counting quality (5.6).
- **F3. Attachment.** Fans' rungs shift appeal; die-hards buy on release and clear ahead of the ration; knowing the
  name raises noticing. Retire act-record odds and size, the fan replacement blend, and recognition's launch lifts.
- **F4. Gatekeepers.** Advance orders read the act's regional sell-through; programmers trial known acts on name and
  keep them on requests and sales; jukebox operators and trade picks. Retire hit-act hype, known-act airplay, the fit
  floor and senior cooling's launch read.
- **F5. Fame from encounters.** Ledger writers per cell: heard, took, bought, television, live, disappointment,
  absence, ageing. Retire milestone gains and recruitment from anonymous units.
- **F6. Genre direction** (Part 3.4). It touches different files from F2-F5 and can run alongside them.
- **F7. Persons.** Members' rungs; band-fame claims read them.
- **F8. Buyer panel.** Replace cells with weighted panel agents for overlapping fandoms (`BandFameRedesignDirective.md`
  §10).

### F0 tools (built 2026-12-03)

- **Fame scorer:** `python SimTools/fame_scorer.py [RUN ...]` prints Part 2's tables for the 1960-64 Hot 100 (entries
  1961-64) and for each run (Hot 100 entries of AI singles launched 1961-62, plus per-release rates). Priors are counted
  at the record's debut week; weeks to peak counts the debut as week 0. It reproduces Part 2 within a few entries per
  band (history 1,014 / 544 / 496 / 689 against 1,010 / 539 / 499 / 695; every rate within a point).
- **Replay probe:** `--replay-act=ID --replay-week=N [--replay-strip=fans,followers,recognition,hitdates]` on the audit
  runner (`SimTools/ChartAuditRunner.Replay.cs`) strips inputs from one act at the start of week N of a fresh run.
  Runs on one seed are identical up to N, so arms share every master and draw until a decision diverges. Compare with
  `python SimTools/replay_compare.py ACT CONTROL_RUN ARM_RUN ...`. Since `5f6b24c` the game profile resumes exactly from a
  `--checkpoint-world` save with `--continue-checkpoint` (the checkpoint writes the continuation state the local
  probes, retail list and LP-audience ledger keep), so arms can start at a year end instead of 1960.

**First replay (Dennis White, `rp61-*-1001`, stripped at week 61, the week his first solo single launched).** Same
bundle as `fs52fc` plus the hit-date fix; the control matches the unstripped run byte for byte through week 86. At the
strip he held 28,607 fan heads, 82,121 followers, recognition .293 and copied hit dates (Top 40 clock at week 19).

| Arm | gen_10022 "Darling Flame" (same master, same draw in every arm) | gen_11012 "Bedroom of Maybe" |
|---|---|---|
| Control | wk-1 814 units, peak #5, 508k units | #6, 527k |
| No fans | 807, #6, 494k | #6, 502k |
| No followers | 254, #6, 511k | #8, 439k |
| No recognition | 781, #6, 477k (launch awareness .58 -> .55) | #7, 477k |
| No hit dates | 812, #17, 275k (launch awareness .58 -> .48) | released week 68, not week 72: never charted, 3.9k |

- **Hit dates are the whole of his fame's effect.** 30k fans move one chart place. Followers move the launch week
  only (the advance orders), not the outcome. Recognition moves one or two places. The copied hit dates make the
  difference between #5 and #17, and between a second hit and a flop.
- **Only the first one or two records per arm are clean.** From the third, the arms record different masters (ids
  shift with the global counter) and about 40% of all other charting records change peak: one act's change reshuffles
  the world's stream. Later records cannot be priced from one act.
- **Next:** strip a whole launch cohort at once (every act with a single launching in week N) so each arm prices
  dozens of first records, each with its own master and draw. Keep `replay_compare.py` for single acts.

**Cohort replay (`rpc-*-1001`, plan `SimLogs/rpc-plan-57-96.csv`).** `--replay-plan` strips 195 known acts (prior Top 40
1: 130, 2-3: 44, 4+: 21), each at the start of its first launch week in weeks 57-96; `replay_plan.py` writes the plan
and `replay_cohort.py` pairs records with the control `rp61-ctl-1001` (same id, title, act and quality). Pairing fails
from about three weeks after the first strip: launches in weeks 57-59 pair 39 of 39, from week 60 almost none, after
week 70 none. The master is cut about three weeks before release, and its song and quality come from the shared
stream, so once the world diverges every later act records a different song. So each arm prices 33-57 records, not 195.

| Arm (paired) | Top 40 | Hot 100 | mean d log units | d launch awareness |
|---|---|---|---|---|
| No hit dates (34) | 32% -> 18% | 59% -> 32% | -1.34 (about 74% fewer) | -0.14 |
| No fans (48) | 29% -> 27% | 60% -> 63% | -0.23 (about 20% fewer) | 0 |
| No followers (48) | 29% -> 33% | 60% -> 56% | -0.01 | 0 |
| No recognition (57) | 26% -> 25% | 54% -> 51% | -0.01 | -0.03 |
| All four (33) | 30% -> 18% | 58% -> 24% | -3.08 (about 95% fewer) | -0.17 |
| Untouched launches, drift (170-340) | 0 -> 0 | 4-6% | -0.00 to +0.21 | 0 |

- Hit dates carry most of an act's fame in every prior band; fans are worth about a fifth of the units; followers and
  recognition nothing measurable at launch. The fan, follower and recognition Top 40 shifts are one or two records.
- **The inputs interact:** all four together cost -3.08 log units, more than twice the sum of the single strips
  (-1.58). With the hit dates gone, fans and followers seem to be what keeps a record selling. Thin (33 records); the
  windowed run below should confirm it.
- **Windows:** `replay_plan.py CONTROL --window=W [--span=3]` strips every act launching in weeks W..W+2 at the start of
  week W, while those masters are already cut. Arms resume from a year-end checkpoint (`--checkpoint-world=NAME
  --checkpoint-keep` keeps each as `NAME-w<week>`; `--resume-world=NAME-wN --continue-checkpoint`) and run 26 weeks;
  each window's control is the same resume without a strip. `replay_cohort.py` reads the control only as far as the arm
  ran.

**Windowed replay (`rpw53-*`, `rpw105-*`, 1961 and 1962 openers; 36 and 29 acts) and pooled result.** Two resumes from
one checkpoint match each other and the uninterrupted run byte for byte (weeks 53-78). Pairing is now on id, title and
act: a record's quality is settled at release and moves with the strip (and, by about 0 on average, with the world's
drift), so the old quality key dropped exactly the records the strip changed. Pooled over the three sources (260
planned launches per arm; the cohort run re-paired the same way):

| Arm (paired of 260) | Top 40 | Hot 100 | mean d log units (se) | units kept |
|---|---|---|---|---|
| No hit dates (88) | 27% -> 11% | 60% -> 28% | -1.27 (.13) | 50% |
| No fans (128) | 23% -> 23% | 53% -> 48% | -0.25 (.03) | 95% |
| No followers (102) | 25% -> 25% | 55% -> 52% | -0.08 (.02) | 96% |
| No recognition (128) | 25% -> 25% | 57% -> 49% | 0.00 (.02) | 100% |
| All four (75) | 25% -> 12% | 59% -> 16% | -3.25 (.23) | 52% |

By prior Top 40s, no hit dates: 4+ priors Top 40 50% -> 6%, 17% of units kept (18 paired); 2-3: 38% -> 19%, 60%; 1:
11% -> 9%, 67%.

- **The connect odds read only the hit dates.** Removing them halves the Top 40 rate and the Hot 100 rate, and the
  more hits an act has, the more they are worth (an act with 4+ hits keeps a sixth of its units without them). Fans,
  followers and recognition move no Top 40 outcome.
- **Fans and followers are a sales floor, not hit odds.** Alone they are worth 5% of units, all of it on records that
  miss: the mean log falls while the Top 40 does not move. All four together keep the same 52% of units as hit dates
  alone, but the Hot 100 rate falls to 16% and the mean log to -3.25: with the hit dates gone, the fans' and followers'
  floor is what keeps a marginal record on the Hot 100.
- **The strip changes release decisions too:** without hit dates only 88 of 260 planned launches are the same song in
  the same window (fans 128, recognition 128). Releases read the hit dates (what to release, when, whether), so part
  of fame's effect is choosing the record, outside these pairs.
- **For Part 5:** fame today is a clock, not a stock. History's known-act advantage (Part 2) has to come from the
  audience the act built (fans, followers, the trade's memory), and today that audience is worth a floor of sales and
  no chart odds. F1+ should move the connect odds onto what the act's audience and the gatekeepers hold.

### F1 design: the audience ledger, observe only (2026-12-03)

**Goal.** One account of who holds each act, per cell, built from today's three stores, logged at every single launch
and each quarter. Nothing reads it; the run stays byte-identical. F1 answers three questions before F3 makes the
odds read the ledger:

1. **Does the ledger carry what the hit clock carries?** F0 showed the odds read only the hit dates. If the ledger
   separates proven acts from one-hit acts and unknowns as well as `actRecord` does, F3 can move the odds onto it
   without losing the sim's per-release charting. If not, F5 (fame from encounters) has to come first.
2. **Is there a second-record stall in it?** History's one-hit acts convert their next entries worst (Part 2, point
   3): the public knew the song, not the act. In the ledger, that is a high knows-the-name rung with few fans. If
   one-hit acts hold as many fans per known name as 2-3-hit acts, the stall cannot come from attachment and needs F5's
   "heard, not attributed" writer.
3. **How fast does fame fade?** The clock halves every 26 weeks and stops at 104. Fan heads halve every 104 weeks;
   followers age out by cohort. F1 shows how the rungs actually fade after a last hit, against Part 2, point 4 (a
   star back after two fallow years launches like an unknown today).

**The cell.** Region x segment x birth cohort, as the fan cells: 7 regions, 11 segments (`AudienceSegment`), 10
cohorts (`FanCohorts`), 770 cells. Each cell's **reach** is the people who buy or listen in it: 1960 persons x
`FanCohorts.Buying(age)` x `Membership(segment, age)` in the cell's segment share of the region (the same split
`FanCohorts.Mix` gives fan capacity). Rungs are counts of people, nested: die-hard <= fan <= likes <= knows <= reach.

**The rungs, from today's stores** (a read, never a write):

| Rung | Built from | Mapping to cells | Authored? |
|---|---|---|---|
| Fan | `ArtistFanbase` cells (returning buyers) | already region x segment x cohort | no |
| Likes them | media following: young followers by join year, adult followers, per region | young: join year - 16 = birth year, so cohort; adults spread over adult cohorts by reach. Segments by the act's genre route (`ArtistFanbase.Route`), only segments whose age window holds the cohort. Then `likes = max(followers, fans)` per cell | yes: the segment split |
| Knows the name | `publicRecognition` (one national number) and `culturalStanding` | `knows = max(likes, recognition x reach x shape)`, where `shape` per region is a 50/50 blend of the act's likes distribution and population, normalised to mean 1 | yes: the whole mapping |
| Die-hard | not modelled (follower part B) | logged as 0, so F3 sees the hole | - |

- **Followers are "likes them", not fans.** They are the casual stock (millions, about 3% buy; the agreed follower
  design), while fan heads are returning buyers. Dennis White at week 61: 28.6k fan heads, 82.1k followers.
- **Regard** (adults, 0-1 per region) is carried as the likes rung's warmth, not a count.
- **Fame claims** (`--fame-claims`) split the fan rung by holder (name, unit, member); F1 carries the split as it
  stands. Members' own rungs are F7.
- **Recognition has no geography or age.** The knows rung's shape is invented in F1 and labelled as such; F5
  replaces it with encounters. F1's checks report how often recognition x reach falls below likes (then recognition
  understates who knows the act).

**What F1 builds.**

- `Systems/AudienceLedger.cs`: `AudienceLedger.Read(SimulatedArtist, int year)` returns rungs[region, segment, cohort,
  4] and reach, computed on demand and never stored. It must not call `ArtistFanbase.Cell`, which writes a missing
  split into the save: a read-only twin computes `heads x FanCohorts.Mix` without storing it. No RNG.
- **Launch row** (`<run>-audience-ledger-launch.csv.gz`), one per AI single launch, written beside
  `single-launch-quality` (`ChartAuditRunner.ReleaseJudgement.cs`):
  - record, act, week, primary and second genre, quality; the clock (`actRecord`, weeks since last Top 40 and Top 10,
    the connect threshold `k`);
  - national rungs (knows, likes, fans, die-hard) and reach;
  - the same rungs **in reach of the record**: cells weighted by the record's genre route, the quantity F3's
    attachment would read; and the share of the act's fans in cells the record's genre does not reach (Dennis White's
    Country single);
  - the largest region's share of fans (regional acts against national ones);
  - for group acts with claims, the share held by the name, the unit and the largest member.
- **Quarterly rows** (`<run>-audience-ledger-quarterly.csv.gz`): per act with any fans or likes, national rungs by
  cohort and by region. Two narrow tables, not 770 cells per act.
- **Checks line** (`AUDIENCE_LEDGER week=N acts=... nestingFixes=... overReach=... knowsBelowLikes=...`) each
  quarter: how often the stores contradict the nesting (`max` fixed it), and any rung over its reach.
- `--skip-telemetry=audience-ledger` turns all of it off. No new run flag: it is telemetry.
- `SimTools/ledger_report.py RUN`: joins launch rows to outcomes (peak, units) and prior Top 40s (`fame_scorer`) and
  prints:
  1. by prior band (0, 1, 2-3, 4+): median rungs and rung ratios (fans per known name, likes per known name);
  2. how well each predicts a Top 40 (logistic fit and AUC): `actRecord` alone, the in-reach rungs alone, both
     together. If the rungs add nothing beside the clock and do worse alone, the ledger is not ready to carry odds;
  3. rungs against weeks since the last Top 40, against `0.5^(weeks/26)`;
  4. the Dennis White trace in `fs52fc`-style runs.

**Checks before F1 is done.**

- Byte-identical: the records and weeks CSVs match a run without the ledger (seed 1001, 104 weeks), and a checkpoint
  resume still matches (nothing new is saved).
- `ArtistFanbaseChecks`: the read is pure (a fanbase without cells is unchanged after `Read`), rungs nest, cell reach
  sums to the region's buying population, a young follower who joined in 1958 lands in the 1941-45 cohort.
- Cost: the launch read is 770 cells per launch (about 100 launches a week); timing must stay inside run noise.

**Out of scope for F1.** Any reader change; die-hards; members' own rungs (F7); the buyer panel (F8). Exposure and
response (B, C) start in F2-F3.

**Author decisions (2026-12-03).**

1. Followers are "likes them" and fan heads are "fan". The die-hard rung stays 0 in F1; how much of it to calibrate is
   decided once the ledger shows the rungs.
2. Knows-the-name is spread over the cells with the provisional shape (half the act's likes, half population) and
   tuned in F5, when encounters write it.

### F1 built and first read (2026-12-03, `led-1001`)

Built: `Systems/AudienceLedger.cs` (the read), `SimTools/ChartAuditRunner.AudienceLedger.cs` (launch rows and quarterly
tables, `AUDIENCE_LEDGER` lines), 12 checks in `ArtistFanbaseChecks` (1,169 pass), `SimTools/ledger_report.py`. The
ledger reads `ArtistFanbase.Capacity` and the genre route without caching them (`store: false`), and computes weeks
since the last Top 40 without seeding the clock. `led-1001` (105 weeks, the replay bundle) matches `rpw-ctl-1001` byte
for byte (records and weeks), with no run-time cost.

**Scale.** Counts are in the sim's record-buying population (`GetRecordBuyingPopulation`, about 2.2M nationally), not
1960 persons: Dennis White's 258k fans at his second #1 are 12% of all buyers; the median 4+ act holds 166k fans. F8's
panel (178M persons, 1:250) will need the conversion.

**1. The ledger carries most of what the clock carries** (8,753 AI single launches, 486 Top 40; 5-fold CV AUC):

| Model | AUC | Among acts with a prior Top 40 (972 launches) |
|---|---|---|
| quality | .797 | |
| quality + clock (`actRecord`) | .861 | .857 |
| quality + ledger (log fans and likes in reach, share of reach that knows the name) | .847 | .840 |
| quality + clock + ledger | .863 | .861 |
| clock alone / ledger alone | .751 / .755 | |

So F3 can move the odds onto the ledger and lose little. What the ledger misses is **recency**: Top 40 rate by weeks
since the last Top 40 runs 35% (0-13), 19% (14-26), 14% (27-52), 5% (53-104), while median fans run 73k, 68k, 45k,
15k. Fans fade on a 104-week half-life; the clock on 26. In the sim the recency is partly the clock causing itself,
but history has it too (a hit act's next record is played on name). In Part 5's model that fast part is trade
evidence, read by gatekeepers (F4: dealers and programmers reading the last record's sales), not a property of the
audience.

**2. No second-record stall in the ledger.** Fans per person who knows the name: 1 prior Top 40 .28, 2-3 .22, 4+ .15
(likes per name flat at .36). One-hit acts hold the *most* fans per known name, because fans are recruited from units
bought while recognition grows slowly from milestones. The stall cannot come from attachment as the stores stand;
it needs F5's "heard, not attributed" writer (a hit for the song, not the act).

**3. Fame fades as Part 2, point 4 says.** Acts 105+ weeks past their last Top 40 (53 launches, mostly opening
careers) have 35% of their reach knowing the name, 3.3k fans and 78k likes, and none reached the Top 40: famous, but
launched like unknowns, because only the clock carries odds.

**Store contradictions** (per launch read, of 770 cells): followers below fans in 55 cells on average (followers are
spread by the genre route, fans sit where they were recruited); recognition x reach below likes in 40 (recognition
understates fame where fans are concentrated); a rung over reach in 0.3. All resolved by the nesting `max`; F5's
writers remove the cause.

**For F2-F3.** The ledger's in-reach fans, likes and knows share can carry attachment. The fast recency needs a
gatekeeper reading (F4), and the second-record stall needs encounter writers (F5); F3 alone would reproduce neither.

### F2 design: named appeal (2026-12-03, not built)

**Goal.** Give the connect draw `z` named parts, so a record's public response comes from its song, its performance and
what no one could foresee; make the programmers' ear hear only the parts a person can hear; and make fans' response to a
style read their taste instead of `sqrt(route / max route)`. All behind one opt-in flag, `--named-appeal`; off is
byte-identical. F2 does not touch the act clock (F3) or any gatekeeper rule (F4).

**What the code holds today.**

- `z` is one keyed normal per record (`SingleCommercialFit.NationalZ`), independent of everything the record is made of:
  `hookStrength`, `productionQuality`, `danceability` (quality, which enters conversion as `quality^4`) and the song's
  `compositionQuality`, `commercialHook`, `melodicStrength` (`SongComposition`).
- The record's quality already contains the song: `CompetitorManager.cs` about line 4130 builds `hookStrength` from the
  act's songwriting and craft, and material selection then reshapes hook and originality from the chosen song.
- **Records share songs a lot.** In `led-1001`, 4,340 of 9,081 records with a song (singles and LP cuts) use a song that
  another record also uses: 69% of covers of recent hits (2,712 records), 61% of standards, 39% of professional songs,
  16% of artist-written ones.
- **The programmers' ear hears the act clock.** `FitPickScore` (`StationNetwork.Playlist.cs` about line 574) reads
  `NationalLog`, which is `z` with the act-record threshold shift applied, plus keyed noise of .5 in log. With a
  below-kink slope of 2.5, the ear hears a flop almost exactly and a connected record to about .5 log. So a station's
  pick knows both the draw and the hit clock before any listener has heard the record.
- **A persistent act draw was screened and rejected** (`--single-commercial-fit-act-share`, `LpGenreAllocationFollowup.md`
  §93): at R .6 hit acts climbed more and fresh acts less (Top 10 per entry 11.7% -> 8.0%, history 16.7%), and closures
  rose. Part 2 says the same: a known act's record does not go further once heard. So F2 puts no act part in `z`.

**The parts.** With `--named-appeal`, a record's national draw is

```
z = sqrt(S) x song(songId) + sqrt(P) x performance(recordId) + sqrt(1 - S - P) x taste(recordId)
```

three independent keyed standard normals, so `z` stays standard normal, and the 15% connect share, the kink, the
normalizer and total units hold by construction for every act. The regional draw (`--single-commercial-fit-regional`,
.5) stays as it is: it is the regional part of taste.

- **Song** (share `S`): keyed by `songId`, so every record of a song shares it: a cover, a re-recording, a standard cut
  again in 1963. A record without a song id uses its record id (the part becomes performance). It is the song's appeal
  that no one has measured yet, beside the craft scores labels already see.
- **Performance** (share `P`): keyed by record; the voice, arrangement and production on this side.
- **Taste** (the rest): keyed by record; the public's mood that season. Unforeseeable by anyone.
- **Style fit is not added to `z`.** Genre already enters conversion four times (acceptance, regional taste, format,
  specialist normalizers). Adding it to `z` would count it again and change the spread. In F2, style fit enters only
  where it was a shortcut: fans (below).

**The ear.** A programmer hears the record, not its future:

```
audible = (sqrt(S) x song + sqrt(P) x performance) / sqrt(S + P)
ear     = sqrt(S + P) x audible + sqrt(1 - S - P) x earNoise(station, record)
heard   = National(ear, awareness, push, actRecord = 0)
```

The ear is a standard normal whose correlation with `z` is `S + P`, read through the same curve without the act clock,
so the fit bar keeps its meaning on the log scale. Programmers stop hearing the hit clock; a trial on name returns in F4
as an explicit rule. More stations will pick records that then flop and miss some that hit. That is the point, and it
moves outcomes; the screen measures how much.

**Fans' style fit** (replaces capture's `sqrt(route / max route)` in `ArtistFanbase.CaptureLaunch`). A fan in segment
`g` gives a record

```
fit(g)          = floor + (1 - floor) x max(taste(primary, g), .6 x taste(second, g))
taste(genre, g) = SegmentWeights[genre][g] / max over segments of SegmentWeights[genre]
```

- Taste is the genre's own segment weight, not weight x segment capacity, so a fan in a small segment is not discounted
  for its size (Part 0, correction 3).
- The second genre counts, at .6 (a DooWop act's Country side keeps its DooWop flavour).
- `floor` (proposed .25): fans hear a record by their act even in a style they do not like. Segments the genre does not
  reach count `floor`, not zero.
- Applied where the sqrt was, to the captured heads. The `.5 + .5 x cold fit` response in `Blend` stays until F3 makes
  attachment a part of appeal.

**Shares.** History work found between-act variance 23% and hook 21% of hit variance (Part 5.6). Proposed `S = .20`,
`P = .20` (the ear then correlates .4 with `z`), taste .60. All are flags for the screen: `--named-appeal-song`,
`--named-appeal-performance`, `--named-appeal-fan-floor`.

**Risks to measure.**

1. **Hit covers.** With `S = .2`, a cover shares the original's song part. Hit songs have high song parts, so a cover of
   a song whose original connected connects about 23% of the time instead of 15%. 2,712 records in `led-1001` are hit
   covers. History check before the screen: in `hot100_weekly.csv` 1960-64, how often did two acts chart the same title
   within a year, and how often did the later version reach the Top 40? If history has fewer double-charting songs than
   the screen, the song needs a competition rule (the first version takes the song's market), which is not F2.
2. **Release choice.** Material search does not read the song part and must not (no foreknowledge). Covering a hit is
   selection on outcome, which is real behaviour; the risk is only its size (1).
3. **Station picks.** A noisier ear changes which records get the early plays, and fit picks feed Big-5 share (the
   tastemaker-indie and fit-bar flags were tuned on the clairvoyant ear). Guards: Big-5 and Major Top 10 share, the flop
   bottom.
4. **Fans.** The floor lets fans buy more of off-genre records, and the taste read lifts fans in small segments. Fan
   units were worth 5% of units in F0, so the effect should be small; the replay arms measure it.

**Screen.** Paired 104-week runs, seeds 1001 and 2002, the F1 bundle plus `--named-appeal`, against `led-1001` and a
2002 control, in four arms: the song/performance split only; plus the ear; plus fans' style fit; all three. Read with
`fame_scorer.py` (Part 2 tables) and `ledger_report.py`, plus: the Top 40 rate of hit covers against history (risk 1);
the ear's correlation with the realized `z` and the later Top 40 rate of station picks; Big-5 and Major Top 10 share; the
flop bottom; total single units. Pass: the guards in Part 5.4 hold and the Part 2 tables do not move away from history.
F2 is not expected to close the Part 2 targets; F3 and F4 do.

**Checks.** `--single-commercial-fit-shape-check` gains: off byte-identical; `z` standard normal over many records; two
records of one song correlate `S`, records of different songs do not; the ear correlates `S + P` with `z` and does not
read `actChartRecordAtLaunch`. `--artist-fanbase-check` gains: fan fit is `floor` in a segment the genre does not
reach, 1 in its strongest, and does not fall with segment size.

**Open questions for the author.**

1. Shares: `S = .2`, `P = .2` as a start, or a different split?
2. Should a hit cover share the original's song part (the design), or should the song part wait for a song competition
   rule?
3. Fan floor .25 in a style the fans do not like: too generous, or too harsh?

**Author decision (2026-12-03):** build with the defaults (S .2, P .2, hit covers share the song part, fan floor .25).

### F2 built and screened (2026-12-03, `na-*`)

Built: `Systems/NamedAppeal.cs` (switches, `Combine`, `Ear`, `FanFit`); `SingleCommercialFit.NationalZ` splits the draw,
`SingleCommercialFit.EarLog` is the programmer's hearing; `StationNetwork.Playlist.cs` `FitPickScore` reads `EarLog`
(the old `--station-picks-fit-noise` log noise stays on top); `ArtistFanbase.CaptureLaunch` uses `FanFit`.
`--named-appeal-parts=draw,ear,fans` (default all) switches the parts for the screen. Checks: fit shape 49 pass (same-song
correlation .2, different songs 0, standard normal, ear .4 with the draw, ear blind to the act clock, one ear per
station), fanbase 1,184 pass (fan fit floor, 1 at the strongest segment, second genre .6). Off is byte-identical:
`na-ctl-1001` matches `led-1001` (records and weeks). Runs take about 6 minutes each (105 weeks).

History check before the screen (`hot100_weekly.csv`, by title, 1960-63): 3.6% of Top 40 songs were charted by a second
act within 52 weeks, 1.5% reached the Top 40 again. `led-1001` already had 5.5% and 2.1%.

**Guards** (`SimTools/named_appeal_screen.py`; seeds 1001 / 2002):

| | ctl | draw | draw+ear | draw+fans | all |
|---|---|---|---|---|---|
| Top 40 % of launches | 5.5 / 5.6 | 5.7 / 5.7 | 5.7 / 5.6 | 5.7 / 5.7 | 5.6 / 5.7 |
| Median units | 838 / 805 | 856 / 840 | 933 / 869 | 859 / 826 | 860 / 808 |
| Under 2k % | 63.9 / 64.6 | 63.5 / 63.7 | 62.8 / 63.2 | 63.8 / 63.6 | 63.3 / 64.4 |
| Market units M | 374 / 365 | 374 / 365 | 371 / 369 | 374 / 363 | 374 / 369 |
| Big-5 Top 10 % | 30.0 / 28.9 | 27.1 / 22.7 | 27.0 / 23.7 | 28.4 / 29.5 | 26.4 / 31.1 |
| Top 40 songs charted again by another act % | 5.5 / 8.4 | 8.0 / 5.9 | 10.6 / 7.5 | 8.3 / 14.7 | 13.4 / 8.4 |
| ... and in the Top 40 again % | 2.1 / 4.4 | 5.0 / 3.8 | 4.1 / 3.8 | 3.7 / 8.2 | 6.7 / 4.4 |

- Hit share, flop bottom and units hold by construction and do. Big-5 moves -6 to +2 with no sign common to both seeds
  (Top 10 shares need about 8 seeds).
- Hit covers: about 210 charting songs per run, so 1-2 points of noise per song. The song part raises "charted again"
  on average (ctl 7.0, all 10.9 pooled) and puts the sim further above history (3.6). Not decisive; watch in the decade
  run, and a song competition rule is the remedy if it holds.

**Fame tables** (`fame_scorer.py`, both seeds pooled; history in brackets):

| Arm | Top 10 share of Top 40 records, 0 / 1 / 2-3 / 4+ priors [44 / 30 / 35 / 30] | Hot 100 per release, 4+ [about 85] |
|---|---|---|
| ctl | 34.7 / 50.0 / 48.2 / 56.1 | 82.5 |
| draw | 41.1 / 36.8 / 45.7 / 60.0 | 81.5 |
| draw+ear | 41.5 / 43.5 / 41.3 / 55.7 | 76.2 |
| draw+fans | 38.2 / 50.5 / 47.8 / 43.4 | 73.8 |
| all | 38.9 / 42.3 / 36.6 / 52.5 | 67.1 |

Top 40 records per band: 53-199, so each share carries about 5-7 points of error.

- **New acts convert a little better in every arm** (34.7 -> 38-42), toward history's 44. Known acts mostly convert
  a little worse. In `all` every band moves toward history, but no single band move is outside the noise.
- **Known acts chart less per release with the ear** (4+: 82.5 -> 76 with the ear, 67 with all, history about 85).
  The programmers no longer hear the hit clock, so a star's marginal record loses early plays. This is the trial on
  name that F4 is meant to return as an explicit rule; until then, F2 alone moves this row away from history.
- Debut position and weeks to peak do not move (debut in the top 60 for 4+: 5.0% ctl, 5.3% all).

**Reading.** F2 does what it was built to do: the draw has named parts, the ear no longer knows the future or the clock,
fans hear style through taste, and the guards hold. It moves the Part 2 tables slightly toward history except known-act
charting per release, which needs F4. Recommendation: keep `--named-appeal` opt-in and carry it as the base for F3,
whose attachment term reads the ledger and should restore known acts' hearing from their audience instead of the
clock. Adopt with F3-F4 together, on the decade A/B.

### Follow-up experiment: same-song competition on radio

`--station-same-song-penalty=.8` tests competition for new station adds on top of F2. Each region and station
format remembers completed playlist spins by song and recording, weighted by station reach and spin tier.
Exposure retains 75% of its value each week and fades when the stations stop playing that version. The score
discount grows with exposure to other versions of the song and caps at 80% in this screen. A new version can
still win a slot on its merits. Incumbents continue through the ordinary retention rules. Versions arriving
together carry no penalty from each other wherever neither has aired yet.

The treatment acts on new entries through regular ranking and the programmer's pick ranking. The screen measures
the response to a radio rule, including any resulting change in the release slate. Direct A&R decisions about
whether to issue a cover remain a separate experiment.

**105-week screen, December 4, 2026.** Full F2 with fame claims, seeds 1001 and 2002. Compare fresh
`song-radio-v1-ctl-*` controls with `song-radio-v2-on-*` at `.8`. Both pairs match through live week one,
before any recorded airplay can affect an add. The fresh controls match the archived `na-all-*` controls
through week 52, so the numbers below use the fresh controls for the full run.

| Measure | Control | Penalty |
|---|---:|---:|
| New station adds where another version aired in the same region and format in the prior eight weeks | 3,846 / 85,246 (4.51%) | 3,304 / 84,960 (3.89%) |
| Top 40 songs charted again within 52 weeks, seed 1001 | 33 / 239 (13.8%) | 23 / 249 (9.2%) |
| Top 40 songs charted again within 52 weeks, seed 2002 | 23 / 248 (9.3%) | 22 / 253 (8.7%) |
| Top 40 songs reached the Top 40 again, pooled | 28 / 487 (5.7%) | 22 / 502 (4.4%) |
| Repeat charting versions debuting 9–52 weeks later, pooled | 53 | 37 |

Station adds are counted from `--station-playlists` in weeks 9–105. The eight-week lookback is a reporting
window. The rule itself reads decaying, reach-weighted exposure. The chart rates use the F2 screen's later-debut
definition. The combined repeat rate falls from 11.5% to 9.0%, with most of the drop in seed 1001. The historical
title-based benchmark is 3.6% over the longer window, or 5.3% in an opening-year comparison. This is a two-seed,
opt-in result. The first screen supports the radio mechanism and leaves a gap for additional investigation.

### Follow-up experiment: discount exposed covers at single issue

`--cover-single-exposure-penalty=.85` uses the same completed-playlist history independently of the station-add
rule. The label reads its home and distribution regions. Stations count in proportion to reach and squared
format admittance for the new record's primary genre, so a version aimed at a different format can still reach
a relatively unexposed audience. The discount scales up to 85% of forecast single contribution at a weighted
exposure of .18. It leaves production and campaign costs in the forecast. At issue, a paid master uses the
incremental decision after estimated production is sunk. The gate reads the actual proposed song, after the
release programme knows which recording it wants to issue.

The check applies to standalone singles, album advances and catalogue extractions. A declined advance leaves the
original track on the album. A declined standalone ends that issue attempt, so it does not automatically reserve
an album slot. Album track selection does not use the discount.

**Four-arm screen, December 4, 2026.** Two 105-week seeds. Use the matched `song-radio-v1-ctl-*` and
`song-radio-v2-on-*` runs for control and radio only, and `cover-issue-v1-release-*` and `cover-issue-v1-both-*`
for the new release gate arms. The new arms match their respective references until the first recorded issue
refusal, in week 2 for seed 1001 and week 9 for seed 2002.

| Measure (both seeds unless marked) | Control | Radio only | Release only | Both |
|---|---:|---:|---:|---:|
| Top 40 songs charted again, seed 1001 | 33/239 (13.8%) | 23/249 (9.2%) | 12/238 (5.0%) | 22/259 (8.5%) |
| Top 40 songs charted again, seed 2002 | 23/248 (9.3%) | 22/253 (8.7%) | 27/250 (10.8%) | 18/244 (7.4%) |
| Pooled charted again | 56/487 (11.5%) | 45/502 (9.0%) | 39/488 (8.0%) | 40/503 (8.0%) |
| Pooled reached Top 40 again | 28 | 22 | 20 | 20 |
| Repeat versions debuting 9–52 weeks later | 53 | 37 | 38 | 39 |
| Other acts' versions debuting the same week or within 8 weeks | 10 | 12 | 7 | 8 |
| Other acts' follow-up singles issued by week 52 of the song's first chart debut | 267 | 244 | 265 | 233 |
| Of those issues, charted later within the same window | 59 | 44 | 42 | 44 |
| Station adds in another format in a region recently playing another version | 1,380 | 1,212 | 1,493 | 1,349 |

Release-only repeat charting fell in one seed and rose in the other. The combined arm issued the fewest follow-up
singles and did not bring the pooled late-version count below radio alone. Quick versions were scarce in all
arms. For the radio crossover proxy, the destination format had no other version in the preceding eight weeks,
and another format in the same region had played one. That proxy continued to occur with both rules active.
Across all arms and seeds, 5.6–5.8% of single launches reached the Top 40. These results leave the additional
chart effect of the release gate uncertain at this setting.

### Where the late repeat versions broke

Trace all 37 repeat versions that debuted 9–52 weeks after the first charting version in the two radio-only runs.
The leading market is the region where the cover had the highest share of cleared singles sales over a three-week
window ending at debut where launch timing allows. Repeating the calculation with raw units gives the same leading
region in 25/37 cases. The leading format is the largest tier-weighted playlist share in that region and window.
Local Top 40 here means rank by cleared weekly units in the region. Recent means the eight weeks before the window.

| First version's sales history in the cover's leading region | Late repeats |
|---|---:|
| Reached the local sales Top 40 in the preceding eight weeks | 11 |
| Reached it earlier in the run | 19 |
| Never reached it in the observed weeks | 7 |

The first version recorded zero local units in the preceding eight weeks in 19 cases. Including other recordings
of the same song reduces that count to 14. All five additional exposed covers peaked between #59 and #92.
Among the 30 covers with local playlist spins, six followed recent spins for the first version in the same format,
four followed recent spins in another format only, and 20 had no recent local spins of the first version. Counting
other versions adds no recent same-format overlap. The raw-units definition gives 30 prior local Top 40s and
10 recent ones, close to the market-share result of 30 and 11.

For a launch-to-launch comparison, 34 charting versions and 163 uncharted versions were issued 9–52 weeks after
the first version's chart debut. The first version had recently reached the local sales Top 40 for 11/34 winners
and 54/163 misses. Matching within seed and song by closest release gap gives only 14 comparisons with an uncharted
version, of which four share the same leading region. The market histories show where covers broke. They cannot
identify overlap in individual buyers or estimate the chart effect of a purchase-side penalty.

`Spacey Heartache` reached #1 in seed 2002. The first version had cleared 218,745 East Coast units and had played
on Top 40 there, then sold zero units in the eight weeks before the cover's launch and debut. The late repeats
include versions selling in previously served markets and versions finding a different radio audience.
The data support a fixed-slate test of longer memory from cumulative song sales, with a separate decay rate from
radio rotation. It should be measured against the crossover cases before moving the release gate again.

### Follow-up experiment: regional song purchase memory

`--song-purchase-saturation=.45` discounts anonymous weekly demand for a single by purchases of other versions
of its song in the same region. Settled sales enter at the end of the week. They decay with a 26-week half-life,
and a version leaves the ledger 104 weeks after its last sale. Genre overlap is 1.0 for the same primary genre,
.65 for another genre in the same family, and .25 across families. The 45% cap is reached when weighted prior
purchases total 20% of the new record's modeled regional potential audience. Fan purchase intent still goes
through the existing fan formula. The ledger is stored with the world save.

**Fixed-slate demand calculation.** Hold the 37 prior radio-only late repeats, airplay, sales history and
observed stock and shelf limits fixed. In the leading region near debut, the median raw-demand reduction is
17.6% in the 30 markets where the first version previously reached the local Top 40, and 1.1% in the seven
others. The corresponding estimates after stock and shelf clipping are 12.7% and 0.7%. Across the 14 cases
where no earlier version sold any local units in the preceding eight weeks, the median raw reduction is 9.4%.
The calculation holds fan intent fixed and leaves rationing and chart feedback to the live simulation.

**Live screen.** `song-purchase-v1-on-*` adds the purchase penalty to the radio-only `song-radio-v2-on-*`
references for seeds 1001 and 2002, 105 weeks each. The opening week of records and playlists matches both
references. The first differences occur in week two, after the first settlement.

| Measure | Radio only | Radio plus purchase memory |
|---|---:|---:|
| Top 40 songs charted again, seed 1001 | 23/249 (9.2%) | 23/248 (9.3%) |
| Top 40 songs charted again, seed 2002 | 22/253 (8.7%) | 14/238 (5.9%) |
| Pooled charted again | 45/502 (9.0%) | 37/486 (7.6%) |
| Pooled reached Top 40 again | 22/502 (4.4%) | 14/486 (2.9%) |
| Repeat versions debuting 9–52 weeks later | 37 | 33 |
| Of those, first version had previously reached the local Top 40 in the cover's leading region | 30 | 29 |
| Of those, first version had recently reached the local Top 40 in that region | 11 | 11 |
| Late versions in a different primary genre | 11 | 12 |

The lower pooled repeat rate came from seed 2002. The live screen left the targeted late repeats in previously
served markets close to the reference, despite the larger direct demand effects in those markets on the fixed
slate. The leading market and release slate can change in the live run. The result supports keeping the rule
opt-in. The build, 66 focused checks, the 13-week save/load roundtrip and both 105-week runs passed.

### F3 attachment screen

The screens below record their original configurations. The subsequent [F3/F4 chart economics audit](F3F4ChartEconomicsAudit.md) documents the current rung-response default, the revised name-audition rule and fixed-input reproduction commands.

`--fan-attachment` reads the regional audience ledger at an AI single's release. Fans seek the record from
week one and their response reads the record's appeal and continuity with the act's sound. The continuity score
is 1 when the primary genres match, .7 when either primary matches the other's secondary, and .25 otherwise.
Broad demand still reads regional genre taste. The regional Knows share increases noticing for eight weeks,
with a linearly declining effect. It replaces the single's recognition launch lifts to awareness, radio and stock.

The first screen treats 20% of each Fan cell as die-hard equivalents. About a third of those seek a release-week
purchase at full continuity, with reduced intent for a departure. Their purchases are counted once against shelf
stock and the regional singles purse. Local promotion and media transfers work on ordinary intent, leaving the
die-hard request in its original geography and with its original title. Actual units deplete the title's launch
cohort. The 20% share is a proxy for the missing encounter-based rung.

`--fan-attachment-die-hard-share=0.04` sets the fraction of the Fan rung counted as die-hard equivalents.
The option requires `--fan-attachment`, accepts values from 0 to 1, and defaults to 0.20. It controls both
the ledger's die-hard rung and release-week priority demand. The screen launcher exposes it as `-DieHardShare`.

`RunFanAttachmentScreen.ps1` runs the paired clock-off and attachment arms for seeds 1001 and 2002. Both use full
F2 and the .8 radio cover rule. `--single-fit-no-chart-clock` removes the chart clock from fit odds and size in both
arms. The other cover penalties are off. `fan_attachment_screen.py` scores first-week fulfilled units and stock
fill, chart rates, debut rank and weeks to peak by prior Top 40s at release. The default report uses releases
from week 53 with at least 12 later chart weeks. Each arm evolves its own release slate.

**First read (2026-12-04, `f3-attachment-v3-attachment-*` against `f3-attachment-v2-clock-off-*`, seeds 1001 and
2002, 105 weeks).** v3 reran only the attachment arms after the media-transfer clearing fix. The control is
`--control-tag f3-attachment-v2`. All four runs completed with empty error logs. The script's audit passed: no
priority purchase exceeds die-hard intent, opening stock or cleared units. Inventory and allocation violations are 0.

Per release, both seeds pooled (clock-off -> attachment):

| Priors | Releases | Week-1 median units | Week-1 stock sold | Hot 100 / release | Top 40 / release | Top 40 / Hot 100 | Median debut | Debut <= 60 | Weeks to peak | Median chart weeks |
|---|---|---|---|---|---|---|---|---|---|---|
| 0 | 5,645 / 5,809 | 30 -> 60 | 2.4 -> 6.0% | 11.1 -> 10.9% | 4.4 -> 4.0% | 39.7 -> 36.8% | 92 -> 93 | 0.2 -> 0.6% | 5 -> 4 | 7 -> 7 |
| 1 | 902 / 816 | 629 -> 3,567 | 12.0 -> 63.5% | 24.5 -> 78.7% | 7.2 -> 9.0% | 29.4 -> 11.4% | 92 -> 82 | 0.5 -> 4.4% | 4 -> 0 | 6-8 -> 1 |
| 2-3 | 289 / 292 | 1,195 -> 6,694 | 13.9 -> 66.7% | 42.6 -> 97.3% | 12.1 -> 9.9% | 28.5 -> 10.2% | 89 -> 69 | 2.4 -> 22.5% | 1 -> 0 | 3-4 -> 1 |
| 4+ | 8 / 8 | 3,899 -> 11,029 | 14.2 -> 68.7% | 100 -> 100% | 37.5 -> 0% | 37.5 -> 0% | 73 -> 54 | 13 -> 75% | 4 -> 0 | 8 -> 2 |

Guards hold: market units 374/365M -> 375/369M, median #1 units 99k/97k -> 106k/102k, early-single median and
share under 2k units unchanged. Big-5 Top 10 moves 16.7/22.0 -> 21.6/20.9 (noise at two seeds).

- **Die-hards are almost all of a known act's first week.** The median priority share of week-1 units is 94-95% for
  acts with 1+ priors. In the clock-off arm, mean ordinary fan units were 614 (1 prior) and 1,232 (2-3). The die-hard
  proxy (20% of Fan x about 1/3) clears 3.7k and 6.4k per release. It is about 5x too large.
- **The spike charts the record for one week and stops.** Known acts' records now enter the Hot 100 almost every time,
  at their peak (weeks to peak 0), and leave the next week (median chart run 1 week). Top 40 per release does not
  rise (1 prior 7.2 -> 9.0, 2-3 priors 12.1 -> 9.9), and conversion from entry to Top 40 drops from about 29% to 10-11%.
  History has 33-39%. The release-week purchase does not reach anyone beyond the fans: nothing carries it into airplay
  or new buyers.
- **Against the Part 2 targets it overshoots in the right direction.** Debut median 89 -> 69 and debut-in-top-60
  22.5% for 2-3 priors, against history's 89 and 1.6%. 4+ is 54 and 75% against 85 and 4.9%. Weeks to peak 0
  against 4.
- **No second-record stall.** One-prior acts get the same lift as 2-3 (Hot 100 79% per release). The Fan rung
  does not separate one-hit buyers from attached fans, which is the F5 encounter gap the 20% proxy stands in for.
- New acts are unchanged except a small week-1 gain from fans of acts the ledger already knows.

**Reading.** The clearing mechanics are correct and the guards hold, but the die-hard proxy is far too large, and with
no gatekeeper reading (F4) a die-hard spike is a one-week chart blip rather than a faster start. Do not adopt. Next:
(1) cut the die-hard share to bring priority to roughly the clock-off fan units (a share around 4% of Fan instead of
20%, or calibrate against history's debut-in-top-60 of about 5% for 4+); (2) rerun the attachment arm only, against
the same v2 control; (3) expect weeks to peak and the Top 40 conversion to need F4 (programmers and dealers reading
week-1 sell-through) rather than more die-hard intent.

**4% read (2026-12-04).** `f3-attachment-v4-4pct-attachment-*` reran seeds 1001 and 2002 for 105 weeks
against the existing `f3-attachment-v2-clock-off-*` controls. The comparison uses launch weeks 53–93.

```powershell
./SimTools/RunFanAttachmentScreen.ps1 -RunTag f3-attachment-v4-4pct -Arms attachment -DieHardShare 0.04
python SimTools/fan_attachment_screen.py --tag f3-attachment-v4-4pct --control-tag f3-attachment-v2
```

Per release, both seeds pooled (v2 clock-off → 4% attachment):

| Priors | Releases | Week-1 median units | Hot 100 / release | Top 40 / release | Top 40 / Hot 100 | Median debut | Debut ≤ 60 | Median weeks to peak | Median chart weeks |
|---|---|---|---|---|---|---|---|---|---|
| 0 | 5,645 → 5,738 | 30 → 43 | 11.1 → 11.1% | 4.4 → 4.3% | 39.6 → 38.2% | 91.5 → 91 | 0.2 → 0% | 5 → 5 | 7 → 7 |
| 1 | 902 → 844 | 629 → 1,278 | 24.5 → 30.5% | 7.2 → 7.5% | 29.4 → 24.5% | 92 → 91 | 0.5 → 0% | 4 → 1 | 7 → 3 |
| 2–3 | 289 → 290 | 1,195 → 2,715 | 42.6 → 64.8% | 12.1 → 11.0% | 28.5 → 17.0% | 89 → 88 | 2.4 → 1.1% | 1 → 0 | 4 → 1 |

The 4+ band has eight releases per arm. Its median debut was 81.5 at 4%, versus 72.5 in the control and 54 at 20%.
For one prior and two to three priors, mean priority purchases were 826 and 1,462 units per release, close to the
control's 614 and 1,232 ordinary fan purchases. Priority accounted for a median 58% and 54% of launch units,
down from 94% and 95% at 20%. Ordinary fans still bought in the attachment arm, and median week-one sales for
known acts were roughly double the control. Debut ranks were near history (90 and 89). One-prior acts got a
smaller Hot 100 lift than the two-to-three group. The extra entries still produced little change in Top 40 per
release, and the two-to-three group still typically peaked on debut and charted for one week. This leaves the
sell-through response for F4 to test.

Both attachment runs and both controls completed with empty error logs. Across 125,972 attachment launch-region
rows, no priority purchase exceeded intent, opening stock or cleared sales. The intent formula recovered 4%
on 35,525 rows with at least 100 launch fan heads and positive priority intent. Inventory and allocation
violations were zero. Total market units rose 0.5% and 1.2%. Median #1 sales rose 3.2% and 13.6%, and the share
of scored releases under 2,000 units moved 58.2% → 58.4% and 59.6% → 57.7%. Big-5 Top 10 share moved in opposite
directions, 16.7% → 22.8% and 22.0% → 12.4%. The per-seed comparison is in
`SimLogs/f3-attachment-v4-4pct-comparison.txt`.

#### Audience response by rung

`--fan-attachment-rung-response` extends the 4% F3 screen. In the first 26 weeks, the regional launch snapshot
separates Likes from Fans. Casual Likes respond through existing radio, shop and chart discovery with a threshold
of +0.10 on the national draw. Ordinary Fans seek the record as in F3, with a threshold between +0.10 and −0.25
based on the region's fan-weighted segment taste and continuity with the act's sound. Stranger conversion keeps the existing public
kink, and connected draws keep the same upside. The week-one die-hard request uses the same share and priority
clearing as F3. Casual purchases clear through the ordinary singles purse and deplete the title's launch cohort.

This arm also drops the recent-Top-10 fit floor and replaces the old single follower purchase grant in regions
with a rung snapshot. Followers still inform opening stock. The changes therefore screen the replacement as a
bundle against the archived 4% F3 run, which retained both the fit floor and the old grant. Song supply,
same-song radio, and station pick rules use the F3 setup. The four paired cover replays below close the
listener-request investigation. Requests remain an opt-in experiment.

```powershell
./SimTools/RunFanAttachmentScreen.ps1 -RunTag f3-rung-response-v1-screen -Arms attachment -DieHardShare 0.04 -Extra '--fan-attachment-rung-response'
python SimTools/fan_attachment_screen.py --tag f3-rung-response-v1-screen --control-tag f3-attachment-v2
python SimTools/fan_attachment_screen.py --tag f3-rung-response-v1-screen --control-tag f4-gatekeepers-v1 --control-arm attachment --covers
```

The `f4-gatekeepers-v1` attachment runs reproduce the archived 4% F3 chart and add song IDs, so they supply
the repeat-cover comparison. The clock-off archive has no song ID rows.

**Two-seed result (2026-12-05).** Both 105-week runs completed. Launches in weeks 53–93:

| Metric | v2 clock-off | 4% F3 | Audience response |
|---|---:|---:|---:|
| Releases with 4+ prior Top 40s | 8 | 8 | 25 |
| Top 40 per release, 2–3 priors | 12.1% | 11.0% | 12.5% |
| Top 40 per release, 4+ priors | 3/8 | 2/8 | 2/25 |
| Median chart weeks, 2–3 priors | 4 | 1 | 1 |
| Median weeks to peak, 2–3 priors | 1 | 0 | 0 |
| Top 10 per Top 40, zero priors | 42.6% | 40.2% | 42.6% |
| Top 10 per Top 40, 2–3 priors | 54.3% | 59.4% | 50.0% |

Median debut for the 2–3 group was 90 and 53.1% of its releases entered the Hot 100, compared with 88 and
64.8% in the 4% arm. Mean casual Like heads, intent and cleared purchases in week one were 91,392, 241 and 21
per 2–3-prior release. The median priority share for this group rose from 54% to 62% of launch units. The
lower thresholds still leave most of the casual audience outside ordinary sales at launch. Repeat charting by
another act within 52 weeks rose from 34/435 (7.8%) to 41/440 (9.3%). Repeat Top 40s rose from 13/435 (3.0%)
to 18/440 (4.1%). Both repeat-rate increases were concentrated in seed 1001.

The result leaves the chart-duration and Top 10 conversion targets unmet. Keep the switch experimental and hold
the F4 rerun until the ordinary response can sustain follow-ups. The run changes three reads together, so the
chart comparison cannot isolate the effect of each read. Both error logs were empty, and both clearing guards
and the launch-cohort purchase bounds held. See `SimLogs/f3-rung-response-v1-vs-clock-off.txt`,
`SimLogs/f3-rung-response-v1-vs-4pct.txt` and `SimLogs/f3-rung-response-v1-like-attribution.txt`.

**Discovery follow-up.** The attachment screen now records stages through age six for the rung-response arm,
including awareness after local listening and word of mouth and the local radio panel. The 73-week replay uses
the same parameters as the original screen. Its 2–3 prior cohort includes launches in weeks 53–68 with a
complete six-week window. Each region's estimated reached Likes are its remaining Like heads times the
post-contact awareness share. Cleared Likes come from the weekly change in that cohort's purchases.

```powershell
./SimTools/RunFanAttachmentScreen.ps1 -RunTag f3-discovery-audit -Weeks 73 -Arms attachment -DieHardShare 0.04 -Extra '--fan-attachment-rung-response'
```

The replays matched the archived chart and launch-week clearing rows through week 73. Across 94 releases,
ordinary discovery reached 51.3% of remaining Likes in week two. Local listening and word of mouth raised
that to 63.7%. Of the Likes reached, 1.30% generated purchase intent, and 12.73% of that intent cleared.
Likes accounted for 93 week-two units per release out of 1,404 ordinary cleared units.

An offline calculation added contact for 10% of unreached Likes in each region with measured airplay.
At the observed regional response and clearing rates, this added 1.7 week-two units per release
(1.5 and 1.9 in the two seeds). Even reaching every remaining Like in every region added only 32 units
at those rates. These calculations hold conversion and fulfillment fixed and omit sales feedback.
The measured response offers little reason to add a radio-noticing bonus. Isolate purchase intent among
Likes already reached before changing gatekeeper behavior. Per-age and seed results are in
`SimLogs/f3-discovery-audit-results.txt`.

**Matched purchase intent.** The shadow calculation uses each region and week's exposure, quality, ordinary
Fan demand, die-hard request, stock and shelf capacity from the rung-response replay. It prices the same
reached Likes under the cold curve and the lower attachment threshold. It then adds the legacy follower
book to the cold arm, with the existing shelf headroom rule. A separate comparison restores the recent-hit
floor on broad demand. It applies to the cold Likes and strangers in the legacy arm and to strangers in the
rung arm. The shadow comparison ends before local promotion and media redistribute intent, before the
purse clears and before sales feed back into other systems.

```powershell
./SimTools/RunFanAttachmentScreen.ps1 -RunTag f3-matched-intent -Weeks 73 -Arms attachment -DieHardShare 0.04 -Extra '--fan-attachment-rung-response','--fan-attachment-matched-audit'
python SimTools/fan_attachment_matched_intent.py
```

Both seeds reproduced the discovery audit's chart and demand rows. For 94 releases with 2–3 prior Top 40s,
the lower Likes threshold added 382 serviceable week-two requests per release over the cold curve.
The legacy follower book added 7,829 requests to the cold arm, and the fit floor alone added 374 to the
rung arm or 414 to the cold arm. With the floor and grant together, the legacy arm exceeded the rung arm
by 7,610 week-two requests per release. That gap was 8,768 in seed 1001 and 6,501 in seed 2002.
The book expired after week three. In the pooled sample the rung arm then generated more intent than
the combined legacy arm. These are shelf-serviceable requests, before promotion and purse clearing.
See `SimLogs/f3-matched-intent-results.txt`.

### F4 gatekeeper screen

`--fame-gatekeepers` is an opt-in screen for live F3 AI singles. In the first two weeks a station may use an
existing fit pick to trial a record that missed its ear bar if at least 20% of the regional audience knows the
act. The name score scales with that audience share. Format, availability, service, pick capacity and the
same-song radio discount still apply. A name trial lasts one meeting. At the next meeting the record can earn
rotation through the ordinary regional sales ranking or qualify as an ordinary ear pick. It cannot repeat the
name trial at that station.

Distributors read the act's latest completed launch week's regional sales divided by opening shelf stock.
Multiple singles settling in the same week pool their units and stock. Above 20% sell-through, the excess
raises the next opening order by up to 25%, with 1,000 stock units of smoothing. The evidence halves in 26
weeks and expires after 52. This is a regional launch-stock scale applied through the existing inventory and
distribution rules. It replaces the launch reads of hit hype, senior cooling, the hit-act fit floor and the
known-act airplay override for these singles. The career ladder continues to cool. The programmer follow-up
uses retail sales. Listener requests, jukebox placements and trade-review picks remain separate F4 work.

The comparison holds the 4% die-hard share and the .8 same-song radio rule in both arms. Both arms log song
IDs for charting records so repeat charting can be counted by composition. The original F3 screen kept chart
rows but did not emit song identity.

```powershell
./SimTools/RunFanAttachmentScreen.ps1 -RunTag f4-gatekeepers-v1 -Arms attachment,gatekeepers -DieHardShare 0.04
python SimTools/fan_attachment_screen.py --tag f4-gatekeepers-v1 --control-arm attachment --treatment-arm gatekeepers --covers
```

**Read (2026-12-04, seeds 1001 and 2002, 105 weeks).** The fresh F3 controls matched the archived 4% runs in
weekly, chart, launch and clearing data. F4 seated 298 and 340 name trials and increased the opening stock
scale on 5,027 and 5,153 release-region orders. All four error logs were empty. The 4% share and priority
purchase bounds held, and there were zero inventory and allocation violations.

F3 → F4 for releases in weeks 53–93, both seeds pooled:

| Priors | Hot 100 / release | Top 40 / release | Top 40 / Hot 100 | Median debut | Median weeks to peak | Median chart weeks |
|---|---|---|---|---|---|---|
| 0 | 11.1 → 11.9% | 4.3 → 4.5% | 38.2 → 37.6% | 91 → 91 | 5 → 4 | 7 → 7 |
| 1 | 30.5 → 30.7% | 7.5 → 8.5% | 24.5 → 27.7% | 91 → 90 | 1 → 1 | 3 → 3 |
| 2–3 | 64.8 → 59.2% | 11.0 → 10.3% | 17.0 → 17.4% | 88 → 86 | 0 → 0 | 1 → 1 |
| 4+ | 8/8 → 12/12 | 2/8 → 1/12 | 2/8 → 1/12 | 81.5 → 74.5 | 0.5 → 0 | 2 → 2 |

Stars and superstars at launch charted on 32/35 releases in v2, 36/38 in F3 and 25/28 in F4. Their Top 40
counts were 9, 8 and 6. The small samples leave the effect on stars uncertain. F4 improved the pooled
one-prior conversion by three points, with most of the improvement in seed 1001. The two-to-three group
charted less often pooled, and the typical record in that group still peaked on debut and charted for one
week. The screen gives no clear recovery in chart performance for established acts.

**Hit covers.** With the .8 same-song radio rule in both arms, 34/435 Top 40 songs charted again within
52 weeks in F3 (7.8%) and 61/436 in F4 (14.0%). Seed 1001 moved 17/214 → 27/212 and seed 2002 moved
17/221 → 34/224. Repeat versions reaching the Top 40 rose from 13/435 (3.0%) to 27/436 (6.2%). Both seeds
moved away from the historical title-based opening-year benchmark of 5.3% for charting again. The package
changes the release slate as well as radio and stock, so the comparison cannot identify which change drove
the repeats.

Market units moved +0.3% and −0.7%. Median #1 sales moved +1.4% and −4.1%. The share of releases under
2,000 units moved by less than half a percentage point in each seed. Full per-seed results are in
`SimLogs/f4-gatekeepers-v1-comparison.txt`.

#### F4 isolation screen

Use the archived 4% F3 and bundled F4 as the chart anchors. All three isolation arms retire the same
shortcut reads as bundled F4. `retire` leaves both replacement mechanisms off, `radio` adds the existing
name trials, and `orders` adds the existing regional sell-through opening orders. The .8 same-song radio
rule applies in every arm. Each seed evolves its own release slate.

```powershell
./SimTools/RunFanAttachmentScreen.ps1 -RunTag f4-isolation-v2 -Arms retire,radio,orders -DieHardShare 0.04 -GatekeeperAudit
./SimTools/RunFanAttachmentScreen.ps1 -RunTag f4-isolation-v2 -Arms attachment,gatekeepers -Seeds 1001 -DieHardShare 0.04 -GatekeeperAudit
python SimTools/fame_gatekeeper_screen.py --detail-anchor-seeds 1001
```

The audit writes composition IDs for off-chart singles, each regional station seat with its source and
the applied same-song score multiplier, and demand stages for the first two weeks. The seed-1001 anchor
replays recover these measurements for both archived configurations. The report checks the replayed
chart and market metrics against the archives. It counts versions issued after the first charting version
reached the Top 40 and within 52 weeks of its chart debut, alongside the published repeat-charting measure.

| Arm | Hot 100, 2–3 priors | Week-2 retention of week-1 entries, 2–3 priors | Hit songs charted again | Hit songs reached Top 40 again |
|---|---:|---:|---:|---:|
| 4% F3 | 188/290 (64.8%) | 63/162 (38.9%) | 34/435 (7.8%) | 13/435 (3.0%) |
| Retirement only | 182/280 (65.0%) | 62/157 (39.5%) | 43/440 (9.8%) | 18/440 (4.1%) |
| Retirement + name trials | 196/278 (70.5%) | 65/170 (38.2%) | 60/428 (14.0%) | 30/428 (7.0%) |
| Retirement + opening orders | 195/290 (67.2%) | 64/175 (36.6%) | 48/428 (11.2%) | 20/428 (4.7%) |
| Bundled F4 | 161/272 (59.2%) | 61/150 (40.7%) | 61/436 (14.0%) | 27/436 (6.2%) |

Adding name trials produced the larger rise in repeat charting in both seeds. In the cohort of versions
issued after the first version was a known hit, retirement-only issued 212 versions and charted 47.
The name-trial arm issued 232 and charted 71. The extra issues came from seed 2002, while more versions
charted in both seeds. Three of the 232 received a name trial, and one of those three charted. The
same-song discount applied to two name-trial seats for this cohort. The specific indirect route remains
open. With 2–3 priors, chart entry rose in both isolated arms versus retirement alone, then fell in
the bundle. The highest pooled week-two retention among the three isolation arms was retirement alone.

The seed-1001 bundled replay issued 98 versions of known hits versus 108 in F3. Of those versions, 63
versus 78 earned station seats, and 24 versus 20 charted. Zero in this bundled cohort received a name
trial. Both replays matched archived weekly, chart, launch and clearing data byte for byte. The six
isolation runs and both replays completed with empty error logs, complete composition IDs for audited
launches, and zero inventory or allocation violations. See `SimLogs/f4-isolation-v2-comparison.txt`.

#### Listener request screen

`--fame-listener-requests` adds one opportunity to continue a name trial on the same station. The
previously aired tier and the station's share of regional reporter reach supply a slice of the local
listening-contact model. That exposure and the regional conversion estimate give modeled takers.
The screen uses an expected call rate of 10% of modeled takers, with a keyed draw for at least two
Poisson calls. This is a response proxy, with dose chosen for the screen. A supported trial may take
one more reserved pick seat after ordinary graduation has been decided. Its original trial clock and
the station's capacity still apply. The meeting after the extension uses ordinary graduation.

```powershell
./SimTools/RunFanAttachmentScreen.ps1 -RunTag f4-listener-v1 -Arms requests -DieHardShare 0.04 -GatekeeperAudit
python SimTools/fame_listener_request_screen.py
```

The control is the archived two-seed name-trial arm of `f4-isolation-v2`. The request arm records each
observed response and resolves the same meeting inputs with the request option switched off for a
one-meeting comparison. The full-run comparison also reads age-two Hot 100 retention, Top 40 and
Top 10 per release, and the repeat-composition chart measures.

**Read, 105 weeks per seed (1001 and 2002).** Same-station retention rose from 47/644 (7.3%) to
245/733 (33.4%). The same-input meeting replay attributed 196 extra seats to requests. Eight of those
196 graduated at the following meeting. Sufficient requests arrived for 200/365 auditions above their
seed's median regional conversion (54.8%) and 29/368 at or below it (7.9%). Regional conversion is a
modeled response measure. It reflects distribution and audience mix as well as the record's appeal.

| Outcome | Name trials | Name trials + requests |
|---|---:|---:|
| Hot 100 per release, 2–3 prior Top 40s | 196/278 (70.5%) | 191/318 (60.1%) |
| On the Hot 100 at age two, among age-one entries in that band | 65/170 (38.2%) | 76/171 (44.4%) |
| Median Hot 100 weeks among entries in that band | 1 | 2 |
| Top 40 per release in that band | 38/278 (13.7%) | 29/318 (9.1%) |
| Top 10 per release in that band | 21/278 (7.6%) | 18/318 (5.7%) |
| Hit songs charted again | 60/428 (14.0%) | 50/434 (11.5%) |
| Hit songs reached Top 40 again | 30/428 (7.0%) | 22/434 (5.1%) |

The age-two and cover improvements were concentrated in seed 2002. Unretained name trials fell from
597 to 488 despite more auditions. Among versions issued after the first version was a known hit,
eight charting versions in the control and zero in the request arm got a regular fit pick before debut
at a station that had dropped a name trial at the previous meeting. That timing can support a churn
hypothesis; the arm also changes the slate, so the specific path behind the lower repeat rate remains
open. Stations gave extra meetings more readily than they granted lasting rotation. Keep this dose
opt-in given the fall in Hot 100, Top 40 and Top 10 per release.

The build and focused playlist checks passed. A 13-week switch-off replay matched archived weeks,
charts, launches, market clearing, station seats, compositions and demand stages row for row. Both
treatment runs finished with empty error logs, complete song IDs for the logged launches, and zero
inventory or allocation violations. Full output is in `SimLogs/f4-listener-v1-comparison.txt`.

#### Same-input request seat replay

`-RequestStationDecisions` captures candidates and seats for each meeting that had a supported
request. The replay verifies the recorded result, then turns requests off with the same candidates,
scores, capacities and prior station state. It compares seats for every record at the meeting.
The scorer checks the regenerated telemetry against the archived treatment runs and joins seat
changes to the audited composition and chart records. Effects through subsequent meetings and
release decisions require a separate comparison.

| Seat outcome | Seed 2002 | Seed 1001 | Total |
|---|---:|---:|---:|
| Extra request holds | 96 | 100 | 196 |
| Other seats displaced | 69 | 66 | 135 |
| Regular fit picks displaced | 63 | 56 | 119 |
| New name trials displaced | 6 | 10 | 16 |
| Covers displaced from a regular fit pick | 33 | 29 | 62 |
| Displaced covers in the known-hit repeat cohort | 2 | 2 | 4 |

The other 61 holds increased the number of occupied seats. The earlier audition-only audit missed
all 16 displaced new name trials because it tracked records coming back for a second meeting. All
four displaced covers in the known-hit cohort went uncharted in the requests-on runs. Both seed 2002
records still got airplay at other stations, so the lost pick was a loss of one outlet for each record.
Direct displacement affected covers in both seeds. The four cases in the repeat cohort establish a
route from request holds to lost cover seats. The replay leaves their counterfactual chart outcomes
and the seed 2002 decline in repeat charting unresolved.

All 227 captured meetings reproduced exactly before switching requests off. Eight telemetry files per
seed matched the archived treatment runs byte for byte after decompression. Both runs had empty error
logs and zero inventory and allocation violations. Seat-level results are in
`SimLogs/f4-request-seat-audit-comparison.txt`.

```powershell
./SimTools/RunFanAttachmentScreen.ps1 -RunTag f4-request-seat-audit -Seeds 2002,1001 -Arms requests -DieHardShare 0.04 -GatekeeperAudit -RequestStationDecisions
foreach ($seed in 2002,1001) {
    $run = "SimLogs/f4-request-seat-audit-requests-$seed"
    dotnet run --project SimTools/PlaylistMeetingTests -- "$run-station-decisions.jsonl.gz" --requests-off "$run-request-seat-changes.jsonl"
}
python SimTools/fame_request_seat_replay.py
```

#### Paired follow-up on displaced covers of known hits

The four cases restart just before the affected meeting and run through four subsequent weeks.
Both arms start with the same saved world, including its release programme. One arm switches off
requests for the affected station meeting and requires the displaced cover to take the fit pick.
Later meetings and release decisions follow ordinary rules. The scorer checks the actual releases
week by week and distinguishes the weeks for which the release slate remains the same.

The seed 2002 cases start after audit weeks 24 and 79. The seed 1001 cases start after weeks 37 and 67.
Create the snapshots with `--checkpoint-world=f4-cover-<seed> --checkpoint-keep` and
`--checkpoint-weeks=24,79` or `--checkpoint-weeks=37,67`, respectively. Use the same request-arm flags
as above. For each paired run, add `--resume-world=f4-cover-<seed>-w<priorWeek> --continue-checkpoint`
and `--track-single=<recordId>`. The restored-pick arm also takes
`--fame-requests-off-at=<week>,<stationId>,<recordId>`. The scorer reads run tags of the form
`f4-cover-followup-v2-w<week>-<on|off>-requests-<seed>`.

All four picks were restored. The pick lasted through the next meeting for `gen_4345` (seed 2002,
week 25) and one meeting for each of the other three covers. `gen_4345` reached five stations in the
following week versus three in the control. Its week-28 chart points rose from 288 to 617, with
1,795 points required for the Hot 100 in the restored-pick branch. None of the four covers entered
the Hot 100 in either arm during the observed window.

The release slate matched for 17 of 20 paired weeks, including each intervention week and the
three following weeks. It diverged in the final week of three pairs as the simulation continued
under ordinary release rules. All four controls reproduced the archived chart, station, release
and market-clearing rows in their windows. All eight runs had empty error logs and zero inventory
and allocation violations. These four cases show a short-lived station effect with no chart-entry
changes. The full traces are in `SimLogs/f4-cover-followup-v2-comparison.txt`.

### 5.6 Risks

- **Quality counted twice.** Quality enters conversion as `quality^4`. If the song and the performance enter appeal,
  the conversion exponent must shrink to match. Earlier history work found hits are largely the record (between-act
  variance 23%, hook 21%); the scorer must check that share.
- **Calibrations rest on the shortcuts.** Major and Big-5 share, the hit-act hype lift of repeat acts and the flop
  bottom were tuned with them in place. Each retirement must land its replacement on the same guards first.
- **The purse.** With intent 8-10x the purse, everything is rationed proportionally. Die-hard priority clearing (F3) is
  part of the fix; why intent is so high is a separate open item.
- **Cost.** Cells x live singles x channels each week. Cells first; panel agents only after a timing check.
- **No foreknowledge.** Labels, programmers and dealers must read noisy versions of appeal, never the true value.

### 5.7 Questions for the author and reviewers

1. Should recognition, fan heads and followers become one ledger (recommended), or stay three stores with attachment
   added on top?
2. Cells first and panel agents later (recommended), or straight to the 1:250 panel?
3. How should taste noise divide between national and regional parts? More regional variance gives more regional hits
   that never cross over.
4. Is the history figure for how much of a hit belongs to the act (about a quarter of the variance) the right target?

---

## Part 6. The outside reviews: what was taken

| Proposal | Verdict |
|---|---|
| Gemini: genre first, then the song (Option 3) | Right direction; taken in Astra's form (Part 3.4, 1-2) |
| Gemini: cut the other-family floor from .55 to .12 | Not taken. Country's leak is the x2.2, and the floor also carries DooWop -> TraditionalPop and EasyListening, which history supports |
| Gemini: exempt high-retention acts from the annual floor | Not taken: 5 of 257 DooWop exits |
| Gemini: fan demand partly additive in weeks 1-2 | Not taken. First stock and the purse absorb added intent, and it moves no odds. Die-hard priority (F3) is the mechanism |
| Gemini: radio heat +.18-.22 from recognition | Not taken. It would lift every famous act regardless of the record, and Part 2 shows fame should not enlarge hits |
| Gemini: bridge `careerState` in the awareness bonus | Already done in the profile |
| Gemini: soften `sqrt(fit)` for high standing | Superseded by style fit (F2) |
| Gemini: DooWop's declining-slope penalty drives the exits | Wrong: DooWop has a death year |
| Astra: one musical direction per session, kept through postponements | Taken (Part 3.4) |
| Astra: fame buys access; listeners decide | Taken; the basis of Part 5 |
| Astra: replay one input at a time | Taken (F0) |
| Astra: fix the hit-date bug first | Taken (F0) |
| Astra: measure covers apart from own songs; track crossovers across consecutive singles | Taken (Part 3.2; F6 telemetry) |

---

## Part 7. Bugs found

- **Hit dates wrap on transfer (fixed 2026-12-03).** `FameClaims.cs`, about line 456: `Aged(when, unset)` protects only `int.MinValue`.
  `HitActHype` marks "checked, never had a hit" as `int.MinValue + 1`; subtracting a shift of 2 or more weeks wraps it
  to near `int.MaxValue`, and `HitActHype.Decay` reads that as a hit this week: full hype (+.30 awareness). Only the two
  hype clocks use that marker. Affects `--fame-claims` only.
- **The same pattern in `VoiceChange.cs`**, about line 113 (predates this work; `--voice-change` only). Fixed with it.
- **The fix:** `HitActHype.NeverHit` names the marker and `HitActHype.AgeClock` ages any hit clock, leaving every
  sentinel at the bottom of `int` alone. `FameClaims` and `VoiceChange` both use it; `--artist-fanbase-check` covers
  it (1,157 checks pass). Runs before the fix with `--fame-claims` (`fc2-arm`, `fcf15*`, `fs52fc`) carry the bug.
- **The 10% claim cliff.** A solo act inherits hit dates only if its claim reaches `FameClaims.HitDateFloor` (.10), so
  two near-identical leavers can get very different odds. Not a code error; it goes away when F3 retires the act-record
  odds.

---

## Part 8. Code changed this session (uncommitted, branch `band-breakup-expansion`)

- `Systems/FameClaims.cs`: `--fame-claims-nameowned-members=X` (default .35; the name gets .90 - X).
- `Systems/BandLife.cs`, `Systems/BandLifeService.cs`: `--force-solo-week=N` probe (`BandLifeService.ForceSolo`). At
  week N the best-known member of any AI group goes solo through the ordinary departure path, with `FORCE_SOLO` log
  lines.
- Neither changes a default run.
- **F0** (Part 7 fix, scorer, replay): `Systems/HitActHype.cs` (`NeverHit`, `AgeClock`), `HitActFitSupport.cs`,
  `FameClaims.cs`, `VoiceChange.cs`; `SimTools/ChartAuditRunner.Replay.cs` (`--replay-act/-week/-strip/-plan`) and its
  two hooks in `ChartAuditRunner.cs`; `SimTools/fame_scorer.py`, `replay_compare.py`, `replay_plan.py` (`--window`,
  `--prior-run`), `replay_cohort.py`.
- **Resume** (merged from `claude/relaxed-shirley-26459c`, commits `5f6b24c` and `218cbd3`, so committed): default-profile
  runs resume with `--continue-checkpoint`. On top, uncommitted: `--checkpoint-keep` (`ChartAuditRunner.Checkpoint.cs`,
  `Resume.cs`).
- **F1**: `Systems/AudienceLedger.cs`, `SimTools/ChartAuditRunner.AudienceLedger.cs` and its hooks
  (`ChartAuditRunner.cs`, `ChartAuditRunner.ReleaseJudgement.cs`), `ArtistFanbase.RouteFor` and the cache-free
  `Capacity`/`Route` reads, `SimTools/ledger_report.py`. Telemetry only.
- **F2** (uncommitted): `Systems/NamedAppeal.cs`, `SingleCommercialFit.cs` (`SongZ`, `PerformanceZ`, `EarLog`),
  `Radio/StationNetwork.Playlist.cs`, `ArtistFanbase.cs`, checks in `SingleCommercialFitShapeChecks.cs` and
  `ArtistFanbaseChecks.cs`, `SimTools/named_appeal_screen.py`. Off is byte-identical.
- `--artist-fanbase-check` passes (1,184 checks) with all of the above.
- These sit on top of the uncommitted Phase 1/2 fame-claims work already on the branch (see `git status`).
- The review and the measurements in this revision changed no code. History measurements were made with throwaway
  scripts; F0's scorer will make them repeatable.
