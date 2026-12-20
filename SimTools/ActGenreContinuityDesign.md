# Act Simulation Fidelity Directive: Rich, Consistent, Emergent 1960s Artists

> **Status:** Design directive (supersedes the narrow single-switch draft of `ActGenreContinuityDesign.md`). Retains the original path so existing links stay intact.
> **Experimental baseline** is now `act55-combined`. Archived controls are `act55-combined-live-requests-{5707,5101}`.
> **Companion docs:** `SimTools/StationTrackRecordDesign.md`, `SimTools/ArtistEvolutionDirective.md`, `SimTools/GenreRollAndFameHandoff.md`, `SimTools/ArtistMemoryAudit.md`, `SimTools/Promotion30RadioPipeline.md`, `SimTools/PolarModelDiagnosis.md`.

---

## 0. Executive Summary & Core Principle

**A player should be able to recognize an act across three records, explain what changed on the fourth, and make an informed bet on the fifth.** Start with the people, the songs they can get, the rooms they work and the decisions they have already made. A chart position is one kind of evidence about that history.

Consider a harmony trio whose ballad sells well in two cities. The label wants another slow side. Their alto has been closing shows with a faster original. The writer of the ballad is booked elsewhere and the group has enough money for one session. The player can hear the case for either song. A delayed national breakthrough might change which master gets promoted next week. It cannot change who sang at yesterday's session.

### 0.1 What the simulation needs to remember

| Question | Authority | What it changes |
|---|---|---|
| What can they do, and what do they want? | Members, relationships, repertoire, evolution and formation history | Which songs they can carry, who gets a say, what they propose |
| What can they actually make here? | Access to writers, players, rooms, time, money and contractual control | Feasible alternatives and the cost of a compromise |
| What did they make? | Dated master, composition link, credits and realized sound | The record heard by fans, stations and critics, even years later |
| Who heard it, and who came back? | Local exposure and response, sales, reviews and chart milestones | Where the next offer comes from and which risks look worthwhile |
| What can the player know? | Discography, public events and information available through the label | A decision with a visible trade-off and a result the player can trace |

Use §§3–7 for the mechanics, §8 for playable careers and §9 for verification. The proposed constants are starting points for experiments. The historical examples establish possibilities. Neither supplies measured population frequencies. The profile audit in §1 is independent of these design changes.

---

## 1. Flag & Default Profile Audit

**Default profile.** `act-development-v1` adopts the p55 gameplay settings, the [combined recognition and writing configuration](ActRecognitionWriterResults.md), and the artist-development layers through `--act-history`, with LP identity selected before material and release gates. Promotion visits and their logs remain part of the audit runner. Use `--stature-fanbase-v1-profile` to replay the previous game profile. The [experiment runner](RunActExperiments.ps1) inherits that archived profile and applies the published p55 recipe and its selected experiment explicitly.

### 1.0 Reproduce the comparison

Run from the repository root. Neither command launches Godot or writes simulation logs.

```powershell
./SimTools/AuditActFlags.ps1 -All | Group-Object Status | Select-Object Count, Name
./SimTools/AuditActFlags.ps1 | Format-Table Status, Ordinary, Candidate -Wrap
```

[SimulationArguments.cs](../Systems/SimulationArguments.cs) applies the ordinary profile outside editor and headless mode. Bare headless runs get no automatic profile. Pass `-P55` to the audit to compare p55 with the archived game profile. The [published p55 command](Promotion30RadioPipeline.md#L529) calls `RunPromotion30.ps1` and then `RunFanAttachmentScreen.ps1`, which requests `--stature-fanbase-v1-profile`. The tag names the output. It does not select the settings.

| Comparison | Keys | Meaning |
|---|---:|---|
| Ordinary profile | 317 | 58 in the old profile, 216 cumulative after media additions, 317 after stature replacements and additions |
| Inherited | 313 | Includes album session production, adjacency fit, cultural memory, evolution pressure, renewal and in-flight drop fixes |
| Repeated | 3 | `--enable-genre-market-v2`, `--enable-artist-population-lifecycle`, `--chart-exposure-plateau-rank=30` |
| Overridden | 1 | `--post-peak-demand-decay=0.8` becomes `0.72`. The separate top rate stays at `0.92`. |
| Added | 62 | 45 model options, two visit settings initialized by the audit scene and 15 controls |
| Candidate total | 379 | Unique keys including controls, excluding engine arguments before the Godot separator |

The audit reads literal arrays, checks counts against [SimulationArgumentsChecks.cs](SimulationArgumentsChecks.cs) and previews the runner's actual arguments. It mirrors the resolver's value and `--no-` rules and rejects duplicate explicit keys. Presence alone cannot prove execution. The archived `p55a45cs15ppd72-live-requests-5707.log` confirms 105 completed weeks, recent-target visits, fame transfers, one-pass WOM quality, circle fandom and cell learning. Its error log is empty. One archived run cannot establish multi-seed balance.

### 1.1 Candidate settings beyond the ordinary profile

These rows describe the options the combined experiment adds to the archived control.

| Subsystem | Flags active in `act55-combined` | Why it matters for act fidelity |
|---|---|---|
| **Live recognition** | `--weekly-chart-recognition` | Accrue sustain, Top 10 weeks and regional breadth during the run. Milestone awards remain immediate. |
| **Group writers** | `--group-writer-realism`, `--group-writer-craft`, `--group-writer-roll` | Both modifiers require realism. Vocal-group self-written share fell from 29.0% to 14.2% in the combined comparison. Monitor outside-song quality. |
| **Band & fame claims** | `--act-decides`, `--solo-gate-headliner`, `--spotlight-tenure-exempt`, `--opening-leaving-clause`, `--fame-claims` | Members carry portable fame and make real stay/leave decisions (see §1.3 for the older voice-change experiment). |
| **Named appeal & fit** | `--named-appeal`, `--named-appeal-act-share=0.45`, `--named-appeal-ear-act`, `--single-fit-no-chart-clock` | Gives acts persistent appeal & removes raw chart-clock shortcuts from connect odds. |
| **Fan attachment** | `--fan-attachment`, `--fan-attachment-die-hard-share=0.2`, `--fan-attachment-rung-response`, `--fan-attachment-stranger-familiarity=.90`, `--fan-attachment-stranger-half-saturation=.10` | Activates `soundContinuity`, die-hard launch buyers, and graduated knows/likes/fans rungs. |
| **Gatekeepers & radio** | `--fame-gatekeepers=radio`, `--fame-listener-requests`, `--station-same-song-penalty=.8`, `--station-regional-support-standing-mode=volume-sqrt`, `--station-ear-taste`, `--station-ear-carry`, `--station-dj-genre-affinity` | Connects radio rotation to listener requests and programmer ear/taste. |
| **Cell exposure & fandom** | `--cell-exposure=.067`, `--cell-age-split`, `--cell-music-hours`, `--cell-relationships`, `--cell-group-draws`, `--cell-enthusiasm`, `--cell-request-cutoff`, `--cell-group-variance=0.5`, `--cell-act-affinity`, `--cell-fandom=circle`, `--cell-demographic-response`, `--cell-currency-shift=1.5`, `--cell-currency-shift-cap` | Demographic, age-split, listening-hour, circle-fandom, and heard-airplay currency foundations. |
| **Promotion & development** | `--promotion30-visits=all`, `--promotion30-visit-targeting=recent`, `--funded-first-session`, `--development-parallel-lp`, `--development-label-memory`, `--development-live-buzz` | Gives labels memory of developing acts and parallel LP pipelines. |
| **Forecast & quality fixes** | `--release-forecast-capped-campaign`, `--single-forecast-realization-excess`, `--wom-quality-once`, `--post-peak-demand-decay=0.72` (overrides default `0.8`) | Cleaner hit-tail turnover (`meanWksInT40` 7.49 → 7.15) and removes double-counted WOM quality curve. |

**Runner controls.** The other 15 additions are `--default-simulation-profile`, `--run`, `--seed`, `--weeks`, `--chart-history`, `--demand-trace-26`, `--fame-gatekeeper-audit`, `--fan-attachment-screen`, `--gzip-telemetry`, `--lean-probe`, `--observe-artist-recognition`, `--skip-telemetry`, `--promotion30`, `--promotion30-visit-requests` and `--promotion30-visit-margins`. The default already enables recognition. Observation leaves live recognition enabled.

**Dependencies and portability**

- **Visits.** [OpenPromotionAudit](ChartAuditRunner.Promotion30.cs#L40) reads raw arguments and creates `PromotionVisits.Current` for `--promotion30` with a visit scope. The playlist consumes that object. Visits require uninterrupted runs. Before GUI adoption, give the game a lifecycle for visit state and test save/load. Compare p55 against the same run without visits, targeting or their request and margin logs.
- **Band life.** Act decisions require continuous strain. Spotlight exemption needs positive sustained-hit protection. Both prerequisites are present. The bare headliner switch selects 0.10. See [BandLife](../Systems/BandLife.cs).
- **Audience.** Named draws and fan fit support attachment and rung response. Gatekeeping requires attachment. Requests need live regional trials and local listening. Group draws need named draws, enthusiasm needs requests, and cutoff needs enthusiasm. Age split precedes music hours. The currency cap needs a positive shift, currently at the 1.5 ceiling. See [FanAttachment](../Systems/FanAttachment.cs), [FameGatekeepers](../Systems/FameGatekeepers.cs) and [CellExposure](../Systems/CellExposure.cs).
- **Development.** A funded first session requires the judged slate without newcomer priority. Parallel LP work and label memory need development. Live buzz and rights options need label memory. The live arm omits the rights bundle. See [LabelReleaseProgramme](../Systems/LabelReleaseProgramme.cs).

### 1.2 Options absent from both profiles

| Decision | Switches | Evidence and next comparison |
|---|---|---|
| **Diagnostic only** | `--group-fandom-decay` | [Earlier decision](WriterSongStockDirective.md#L7) rejected a general youth-group penalty. Seed 1001 launch momentum fell from 0.56 to 0.42 while the 1961 Top 10 run persisted. Keep the existing opening treatment separate. |
| **Hold population change** | `--period-type-mix-act-basis` | Requires period artist mix, already present. In the [five-seed writer-roll comparison](WriterSongStockDirective.md#L845) charting-act share approached history (22.7% vs 23.3%) but youth-group Top 10 share overshot (23.5% vs 17.1%). Inspect outside-song follow-ups and orchestras before revisiting. |
| **Channel experiments** | `--cell-night`, `--cell-tv`, `--cell-jukebox` | Test individually on p55. Night needs age split. TV and jukebox need cell exposure. Measure incremental reach by region and age alongside displacement of existing listening. [Channel design](StationTrackRecordDesign.md#L1187) |
| **Dependent experiments** | `--cell-peer-talk[=R0]`, `--cell-buzz-liking[=CAP]`, `--cell-buzz-match`, `--cell-buzz-smooth` | Add in order on cell exposure. Match needs CAP ≥ R0. Track new listeners separately from repeat exposures. |
| **Hold catalog tuning** | `--opening-evergreen-lps=N`, `--lp-hit-life-*` | [LP screens](LpGenreAllocationFollowup.md#L4852) found interactions between renewal, tail length, old catalog share and label closures. Compare those outcomes together. |
| **Research only** | `--singles-phenomenon=S`, `--single-appeal-drift=S` | The [fixed phenomenon prototype](LpGenreAllocationFollowup.md#L5597) requires a fresh world and was set aside for an audience-driven design. [Appeal drift](Top10TurnoverFindings.md#L300) added churn and duplicates modeled events. |
| **Separate cover study** | `--song-purchase-saturation=S`, `--long-cover-memory`, `--recent-cover-novelty` | Novelty requires long memory, which requires rung response. Long memory alone enables cover saturation at 0.50. Explicit strength changes scope beyond covers. [Parser](../Systems/SongPurchaseSaturation.cs#L25) |
| **Separate industry studies** | `--physical-pressing-inventory`, `--indie-distributor-access=A`, `--development-rights*`, `--hit-follow-up-finance*`, `--regional-fit-exposure-evidence`, `--campaign-renew-climbers` | Inventory needs the pressing book and market settlement. Finance needs slate capacity. Evidence spread needs regional exposure. Test access, financing and promotion independently so a stockout cannot be mistaken for audience rejection. |

### 1.3 Hold pending a mechanism change

| Flag | Why it's currently OFF (doc evidence) | Required fix before re-screening |
|---|---|---|
| `--station-track-record` | Screen 1 (`StationTrackRecordDesign.md:172-240`): 90% dropped after hold (median score 2% of Light cutoff); 2–3-hit `#11–40` fell `11.2% → 6.6%`; 43% of adds went to 1-hit acts. | Raise bar above 1-hit wonders (`MinCredit ≈ 6` or graduated Light/Mid entry), store **home format/genre** on memory, pair with `--act-genre-anchor`, and write `artistLoyalty` (§7.2). |
| `--fame-station-memory` | Live screen `4,3` (`FollowupAirplayReplayResults.md:107-138`): lowered 2–3-prior Top 40 rate (`19.0% → 16.7%`, `14.9%` w/ weekly rec). | Re-screen only after genre-anchored follow-ups exist and compare format-matched vs cross-format memory. |
| `--lp-act-genre` | `LpGenreAllocationFollowup.md:616-625`: cut off-identity LPs `25% → 3.5%`, **but** loss-making LPs rose (`6.6%→8.9%` / `6.7%→11.8%`) because format decision & profit gate still read the picker's genre; seed 2002 OOM'd at wk 101. | Move the LP identity decision **before** `DecideRelease`, material search, and `PassesReleaseProfitGate` (§3.3). Fix XML doc at `GameyAuditSwitches.cs:131`. |
| `--split-formation-affinity` | `ArtistEvolutionDirective.md:598`: eliminated Folk→Country leak, **but** total `sumAbsErr` worsened (`309.1 → 324.5`) and FolkRock error worsened (`6.1 → 8.5`). | Recalibrate Country/Soul formation affinities alongside `--act-genre-anchor` and fashion exemptions (§3.2) rather than toggling in isolation. |

> **Keep out of the default profile.** `--voice-change` (replaced by `--fame-claims`), `--staggered-opening-contracts` (replaced by `--anniversary-opening-contracts`), `--heard-knows` (replaced by `--cell-exposure`), `--professional-writing` (replaced by `--professional-writing-market`), `--label-operator-monthly-pay` (incompatible with `LabelCorporateModel`), `--purchase-quality-exponent` (ablation-only probe), and diagnostics used only for data collection. Keep the original observation and telemetry arguments when reproducing an archived run.

---

## 2. Historical Grounding & Verified Codebase Diagnosis

### 2.1 Measured Baseline: Follow-Up Genre Continuity (1960–61, 4 control seeds)

**Current combined baseline.** Applying `SimLogs/act_genre_continuity.py` to the two 105-week runs on 5707 and 5101 gives the following next-issue rates. A previous record could have peaked after the next session was commissioned.

| Cut | Pairs | Genre switch | Cross family | Cross home format | Off identity |
|---|---:|---:|---:|---:|---:|
| All | 12,433 | 25.4% | 19.3% | 19.1% | 14.1% |
| No prior Top 40 | 9,740 | 25.6% | 19.8% | 19.4% | 14.3% |
| One prior | 1,716 | 25.0% | 18.2% | 18.5% | 13.3% |
| Two or three priors | 721 | 23.6% | 16.2% | 16.8% | 12.8% |
| Four or more | 256 | 27.7% | 18.8% | 17.6% | 14.8% |
| After Top 40 | 1,148 | 23.9% | 17.6% | 16.6% | 14.7% |
| After #41–100 | 1,490 | 23.7% | 17.6% | 17.3% | 13.4% |
| After no chart | 9,795 | 25.9% | 19.8% | 19.6% | 14.2% |

Of 152 Top 40 predecessors outside the act's identity at the next issue, 92.8% were followed by another genre.

**Historical control for reference.** From `SimLogs/act_genre_continuity.py` and `SimLogs/act_genre_continuity_cuts.py` (24,176 consecutive single pairs, `followup-airplay-live-v1` / `followup-cover-holdout` control seeds 1001–4004):

| Cut | Pairs | Genre switch | Cross family | Cross home format | Off identity |
|---|---:|---:|---:|---:|---:|
| All consecutive singles | 24,176 | **26.5%** | 19.7% | 19.7% | 15.0% |
| Prior Top 40 = 0 | 18,852 | 27.0% | 20.2% | 20.0% | 15.3% |
| Prior Top 40 = 1 | 3,986 | 24.5% | 17.6% | 18.9% | 13.4% |
| Prior Top 40 = 2–3 | 1,185 | 26.8% | 19.1% | 18.8% | 15.5% |
| Prior Top 40 = 4+ | 153 | 17.0% | 9.8% | 14.4% | 7.8% |
| Right after a Top 40 | 2,017 | **24.6%** | 17.6% | 19.1% | 16.3% |
| Right after #41–100 | 3,177 | 24.3% | 18.2% | 18.2% | 14.8% |
| Right after no chart | 18,982 | 27.1% | 20.1% | 20.0% | 14.9% |

- **74%** of switches cross a home radio format (`RnB↔Top40`, `Top40↔MOR`, `MOR↔Country`).
- **Off-identity hits are seldom followed by another issue in that genre:** when a Top 40 hit landed off identity (`n = 152`), **90.1%** of follow-ups left the hit genre and **76.3%** snapped straight back to `artist.primaryGenre` (vs 13.4% leaving an on-identity hit, `n = 1,017`).
- **By tier:** Majors leave the last-hit genre at **30.3%** (vs MidTier 18.5%) in this sample. Test the contribution of label specialty lists separately.
- **By cohort:** `InitialLegacy` 25.4%, `RuntimeFormation` 32.9%, `EnabledInitialReserve` 31.2%.
- **Historical question.** How often was the next *new session commissioned after a hit* a sequel? The next issue could be an earlier master. A second chart audience could discover the very same performance. Separate those cases before fitting a retention rate. The tagging frame in `SimLogs/hist-hit-act-entries-1960-64.csv` can establish chart overlap among observed entries. It cannot recover all uncharted follow-ups, session dates or musical distance. Report unknowns and compare like samples.
- **Two useful listening tests.** Ray Charles had played country music before recording *Modern Sounds*. A surprise to buyers can draw on a musician's long-standing repertoire. [Library of Congress on *Modern Sounds*](https://www.loc.gov/item/prn-26-037). Aretha and Carolyn Franklin reworked the tempo and phrasing of Otis Redding's “Respect.” A familiar composition can become a distinctive new performance through interpretation. [Library of Congress on “Respect”](https://blogs.loc.gov/loc/2018/08/aretha-franklin-and-respect/).

### 2.2 Verified Structural Disconnects in Current Code (`HEAD = 34fc446`)

1. **Genre picker ignores hits:** `GenreSupplyService.ChooseGenreWithSelection` (`:114–156`) and `GetProjectIdentityRetention` (`:303–324`) read only lifecycle curves, `min(releaseHistory.Count, 3) * 0.03f`, and restlessness. Annual-floor override (`candidateOverride != null`, `:124`) skips retention altogether.
2. **Material, titles, and LP tracks are chosen *before* the genre roll and overwritten post-hoc:**
   - `CompetitorManager.ReleaseProgramme.cs:111–122` runs `AdvanceProgrammeMaterial` and `ReviewProgrammeProject` *before* `ChooseEnabledGenreSupply`.
   - `CompetitorManager.MaterialSearch.cs:72, 87, 96, 174, 183–184` scores strictly against `artist.primaryGenre`.
   - `CompetitorManager.cs:2571–2575` and `ReleaseProgramme.cs:144–147` run `GenerateRecordFromArtist` *before* `ApplyProjectGenre` (`CompetitorManager.cs:2905–2912`), which then stamps `record.primaryGenre = projectGenre` and **every `track.genre` on the LP**.
3. **Re-rolls mutate project genre:** `GetDeterministicSupplyRoll` (`CompetitorManager.cs:2787–2794`) hashes `pipelineWeek`, so gate failures reroll a different genre for the same stalled project.
4. **Persona & LP traits are mostly uniform rolls or flavor:**
   - `GenerateRecordFromArtist` (`CompetitorManager.cs:4209–4218`) rolls `danceability` and `controversy` uniformly per single.
   - `GenerateAlbum` (`CompetitorManager.cs:4299–4449`) draws `thematicCohesion` uniformly under a ceiling, flips a flat `24%` coin for `Concept`, flips a flat `12%` coin for `Live`, and picks `RandRange(9, 13)` tracks — ignoring `conceptualThinking`, `artisticAmbition`, `rootsAttachment`, and `livePerformance`.
   - `ArtistEvolutionProfile.lastReleaseIntent` (`Data/ArtistEvolution.cs:58`) is explicitly write-only flavor.
   - `ArtistManager.GenerateMusician` (`:669–679`) uses identical genre-blind Gaussians for all 10 traits; `ChooseRuntimeSecondaryGenre` (`:1251–1257`) picks uniformly among adjacent genres.
   - `SongMaterialSelectionService.BuildArtistWritten` (`:251`) reads `artist.members[0].creativity` instead of `GetWriters()`.
5. **No producer/arranger entity or artist–writer–crew memory:** AI records read scalar `label.productionQuality`; `SessionEmploymentService` tracks `RegularScore(labelId, personId)` (label regulars, not artist sound) and doesn't persist crews on `Record`; `SongMaterialSelectionService` doesn't remember winning `ProfessionalSongwriter` partnerships.
6. **Single-genre arcs never leave `Formative`:** `ArtistEvolutionService.DerivePhase` (`:435–453`) runs only inside `Ratify()` (`:366`). An act that stays true to one genre remains `ArtistArcPhase.Formative` even as a Superstar.
7. **Audience, radio, critics, and A&R are disconnected from artistic history:**
   - `FanAttachment.Continuity` (`:109–117`) checks `artist.primaryGenre`/`secondaryGenre`, NOT the hit genre fans actually bought — so anchoring an off-identity hit drops `continuity` to **`0.7`**, hurting `SingleCommercialFit.AudienceResponse`, `FanAttachment.Capture`, `FanAttachment.LikeDemand`, and `CellCurrencyShift`.
   - `StationRuntime.artistLoyalty` is read at `StationNetwork.Playlist.cs:681` with **zero production writers**.
   - `ArtisticMeritService.GetCraft` / `ArtistCriticalAcclaimService` / `MediaCritics` judge each record in isolation and remain read-only to the economy.
   - `CreateProjectDecisionArtist` (`CompetitorManager.cs:2725–2734`) strips `evolution`, `criticalAcclaim`, `publicRecognition`, `culturalStanding`, and `fanbase` before `DecideRelease`.
   - `PublicReleaseEntry` (`Data/PublicReleaseEntry.cs:6–19`) carries no genre; `artist.publicHistory` is invisible to genre anchoring.

---

## 3. Pillar I — Outcome-Aware Genre Continuity & Pre-Material Ordering

**First implementation.** `-GenreAnchor` enables hit evidence, weighted supply and fan continuity. `-OrderProjects` includes that switch and saves a stable genre before material selection, including on retries. `-LpIdentity` adds identity-based LP pricing and generation. Use a fresh tag per run.

```powershell
./SimTools/RunActExperiments.ps1 -Tag baseCheck -Seeds 5707 -Weeks 16
./SimTools/RunActExperiments.ps1 -Tag orderCheck -Seeds 5707 -Weeks 16 -OrderProjects -LpIdentity
```

The first pass uses raw chart peaks, award history by master, and a saved proposal week. Only charted misses at #61–100 without a regional breakout count against an anchor. Non-charting releases lack a reliable exposure threshold. The stable key travels with the brief. Persona, intent negotiations and formation-affinity calibration remain separate work.

**Seed 5707 implementation check, 16 weeks.** `actbase1-combined` matched the 105-week control's first 16 weeks on weekly totals, records, launch quality, supply choices and clock. In `actbrief3-combined`, 1,238 issued slate singles linked by slot and artist to a proposal and all kept that genre. The 207 other issues were opening work in weeks 1–2 before a live choice was logged. Of 244 single proposals with a hit anchor, 232 selected its genre. Just three anchors differed from current identity. All three were retained, far too few to infer a stable rate. All 902 album observations were on identity with the LP option. Each run had zero inventory, allocation, reconciliation and settlement discrepancies.

The first ordered run made 270 floor selections because pending work competed for the same vacancies. Reserving vacancies for open, unprepared proposals reduced that to 51 (65 in the control). Cancelled projects release their reservations. Check the annual genre distribution and LP losses over a full run before drawing a balance conclusion.

### 3.0 Keep the dates straight

| Point in time | Decision and saved facts | What remains open |
|---|---|---|
| Proposal | Read evidence through the last completed week. Save the act's pitch, label response, agreed intent, format, target sound and reason on the project. | Search and negotiations. An explicit revision records its cause and replaces the brief. |
| Session | Freeze the composition, actual performers and roles, producer, arrangement, taxonomy and realized fit on the master. Pay for work through the existing budget path. | Hold, issue, sequence, license where permitted, or pay for another take. |
| Issue | Link each side or LP cut to its master. Snapshot expectations before hearing this issue. | Promotion, local response and later use of the same recording. |
| Reception | Date each new milestone and attribute it to the actual release and recording. | Future proposals, offers, promotional choices and public summaries. |

Use `ReleaseSlateItem.Id` for a scheduled project, `SongMasterMetadata.masterId` for a performance, `songId` for the composition and `recordId` for a commercial issue. Carry a stable project ID on the direct path too. A reissue can earn revenue and reach new listeners. It earns no new session chemistry, writing credit, creative streak or identity vote. For a compilation, preserve each cut's history and keep portfolio results separate from evidence of a new direction.

### 3.1 Hit-Genre Evidence State (saved on `SimulatedArtist`)
- `Dictionary<Genre, float> hitGenreEvidence` (compact; serialized cleanly with empty default for old saves).
- `int hitEvidenceWeek`: lazy decay at read time via `0.5 ^ (weeksSince / 52)` (no weekly pass).
- **Write hook:** `ArtistManager.OnRecordChartUpdated` (`:198`, caller has `record.baseRecord.primaryGenre`).
  - Single Top 40 adds `+1.0` to canonical `primaryGenre`, Top 10 adds `+0.5`, `#1` adds `+0.5`.
  - LP Top 40/10/`#1` adds **half weight** using **raw `record.peakPosition`** (avoiding distortion from `AlbumScaleCareerMilestones`, which rescales `peak` for career counters at `:188`).
  - Credit only the increase over the saved highest raw tier for this issue. A jump from #43 to #8 pays 1.5 once. Three more weeks at #8 pay zero. A later #1 pays 0.5. Decay the whole sparse map to the event week before adding and advancing its timestamp. Reads are pure. Aggregate simultaneous awards before resolving ties by recency and then stable genre ID.
  - Cap repeated credit for one master at its highest earned tier across single issues. Keep an LP's aggregate evidence on the album, without awarding every cut a hit. Preserve the credited tier across saves and re-entry. For old saves initialize the watermark from known peaks without paying them again.
  - Keep display-only `publicHistory` out of the picker. Unknown opening genres stay unknown. Use existing identity as a fallback until observed evidence arrives.
- **Secondary hit genre tracking:** store `Genre? lastHitGenre` and `int lastHitWeek` (for tie-breaking and `FanExpectation` / critic comparisons).

### 3.2 Anchor Pull Formula & Picker Integration (`GenreSupplyService.ChooseGenreWithSelection`)
```text
anchor   = argmax_g decayedEvidence[g]                       (ties -> lastHitGenre)
H        = 1 - exp(-decayedEvidence[anchor])                 1 fresh T40 -> .63, 2 -> .86
F        = 0.55 ^ flopsSinceHit                              1 flop -> .55, 2 -> .30, 3 -> .17
L        = clamp(baseRetention(anchor, year) / 0.82, 0, 1)   existing genre lifecycle curve
S        = 0.70 + 0.60 * persona.sequelTendency              §4.1: Chubby Checker holds tighter than Bobby Darin
P        = clamp(H * F * L * S * Scale, 0, 1)                             Scale default 1.0
```
With no evidence use the ordinary picker. Use neutral S = 1 until persona exists. Count completed misses on distinct new projects commissioned after the latest hit became known. Exclude holds, reissues and projects with insufficient distribution to assess demand. A late finish by an older flop cannot cancel a newer breakthrough. Apply intent once to P and clamp again before use.

1. **Retention target:** when `P >= 0.25` and `CanRetainExistingProjectGenre(anchor, year)`, retain `anchor` instead of `identity`:
   `r = baseRetention(anchor) + (1 - baseRetention(anchor)) * 0.85 * P`, tagged `SupplySelectionMode.RetainedAnchor`.
2. **Format continuity on transitions:** multiply candidate weight by `1 + 0.8 * P` if `FormatFitForGenre(g, homeFormat(anchor)) >= 0.5`, else `1 - 0.6 * P`.
   - **Fashion exemption:** no penalty when `g` is Emerging/Established, rising, and `GetAdjacency(anchor, g) >= 0.5` (covers Twist/dance crazes, Soul from R&B, Folk → FolkRock in 1965).
   - **Global brake guard:** if `RetainedAnchor` inflates a hot genre's annual unit share beyond ±3–4 pp, apply the existing global concentration brake to `RetainedAnchor` rolls.
3. **Annual-floor exemption:** acts with `P >= 0.5` skip `candidateOverride` (0.9% of rolls).
4. **No second ratification path:** `ArtistEvolutionService` still owns `artist.primaryGenre` via existing majority, cooldown, budget (3%/yr), and outflow caps. Anchored off-identity hits simply feed legitimate majority evidence so identity *follows* sustained hit success.

### 3.3 Ordering, Re-Roll & Material Fixes (Eliminating "Country Songs With R&B Titles")
- **Scheduled path.** Resolve the brief for the slate's known format before the first commission or material search. `PrepareSlateMasterCore`, `ReviewProgrammeProject`, `DecideRelease`, LP assembly, the profit gate and generation all read the same choice. Score the existing shortlist against that brief. Do not relabel a song to make it fit.
- **Direct path.** In `TryReleaseRecord`, where format is still open, build a provisional single and LP option for eligible formats. Price each in its own genre before choosing. Only the committed option can reserve material, spend money, consume supply or advance artist history. Reuse the existing selection authority in both paths.
- **Retry.** Key each option by label, act, persistent project sequence, revision and format. Persist the selected brief as well as the key since candidate weights can change between weeks. Retry cash or scheduling failures unchanged. If a writer becomes unavailable, substitute within the brief, wait or explicitly revise. Release reservations on cancellation. Preserve paid costs and any completed master.
- **LPs.** Favor artistic identity for new cuts unless the agreed intent supports a departure. Price reused sides, fresh performances and outside material separately. A single pulled from the LP carries its actual performance. Retire blanket genre stamping in `ApplyProjectGenre`. A mixed LP can have one marketing category and several track genres.
- **Recalibrate `--split-formation-affinity` alongside `--act-genre-anchor`:** split Country/Soul formation affinity cleanly out of runtime transitions *only* in a paired calibration pass that checks `sumAbsErr` and FolkRock 1965 conversions.

### 3.4 Fixing the `FanAttachment.Continuity` Seam
In `Systems/FanAttachment.cs`, use a confidence-weighted blend until §7.1 has observed listener evidence. Let I be the existing tag match, A the same comparison against the anchor and w the bounded evidence confidence H. Use `(1 − w) × I + w × A`. For I = 0.7, A = 1 and w = 0.95 the result is 0.985. Reversing I and A gives 0.715. Once a segment has evidence, blend toward its own expectation and retire the proxy in proportion to confidence. Apply continuity once per response path.

---

## 4. Pillar II — Persistent Artist Persona & Sonic Fingerprint (Zero Flavor-Only Traits)

### Phase 2 implementation and first check

To reproduce this isolated check, enable `--act-persona` on the archived profile or pass `-Persona -LpIdentity` to `RunActExperiments.ps1`. Persona implies ordered genre proposals. LP identity stays independent.

The act owns its formation signature, learned signature, current lineup contribution and four recent session references. A brief owns a copy of the agreed sound and intent. Paid sessions teach once even if the master is shelved. LP sessions use fresh cuts only. The first fresh cut represents the arrangement and their average represents the groove. The released record carries the original plan through the record save path. An extraction or reissue earns no extra practice.

`actpersona2-combined-live-requests-5707` covered 16 weeks of 1960. Run `python SimTools/score_act_persona.py actpersona2-combined-live-requests-5707` against the local audit. The comparison gives each of 155 repeat acts equal weight across 314 singles. Adjusted between-act variance subtracts the average within-act sampling variance of each act's mean.

| Measure | Within acts | Between act means | Adjusted between |
|---|---:|---:|---:|
| Danceability | .003016 | .014713 | .013213 |
| Controversy | .000281 | .000884 | .000744 |
| Proposed polish | .005108 | .019619 | .017087 |

The first pass assigned overdubs to 1,288 of 1,293 singles. The revised period thresholds and experiments relative to the reference yielded 582 live-room and 716 overdubbed singles. One Soul act (`artist_02554`) recorded a live-room single, tried overdubs on the next and returned to a live-room sound on an LP lead side. Danceability stayed near .55, .55 and .58 across weeks 3, 11 and 14.

The audit saw 1,489 consolidations, 195 experiments, 165 statements, 20 peer responses and 11 hit chases. The focused checks cover all six intents including roots returns. This sample saw no roots returns or concept LPs. The eight live LPs averaged .641 live performance against .714 for standard LPs. Live concentration remains unverified. Test later years and compare eligible acts with similar catalogue depth and recent bookings before tuning that probability.

Current limits include a 44-minute estimated LP runtime cap without per-side sequencing, era and craft proxies for studio access, and originality relative to the reference performance. Peer comparisons across the market, outlet-specific standards and named producer continuity remain separate work.

### 4.1 `ArtistSonicPersona` (Layered Cleanly *Beside* Polar Axes — No Duplication)

Existing Polar `SongAxis` already models **6 demand axes** (`VocalPower`, `VocalNuance`, `Musicianship`, `Ensemble`, `LyricDelivery`, `StudioCraft`) and **4 identity axes** (`Toughness`, `Sophistication`, `Sincerity`, `Maturity`). Do **not** duplicate those.

Add a compact, serializable `ArtistSonicPersona` on `SimulatedArtist` capturing the **missing behavioral/stylistic fingerprint**:

```csharp
[Serializable]
public sealed class ArtistSonicPersona
{
    // Sonic & Aesthetic Tendencies (0..1, baseline derived from formation genre + lineup + scene, drifts slowly)
    public float grooveBias;              // ballad/rubato <-> kinetic/dance-floor pulse (drives danceability)
    public float tempoBias;               // slow-burn <-> uptempo (drives pace/archetype weights)
    public float edgeBias;                // polite/safe <-> provocative/raw (drives controversy & press friction)
    public float polishBias;              // LiveInRoom (0) <-> Overdubbed (.35) <-> Layered (.70) <-> Constructed (1.0)
    public float harmonicRichness;        // 3-chord directness <-> extended/orchestral/chamber ambition
    public float sonicConsistency;        // tight signature sound vs chameleon range across releases

    // Lyrical & Vocal Signature
    public SongLyricMode preferredLyricMode;      // e.g., RomanticAddress, Narrative, TopicalTestimony, Confessional
    public SongLyricMode secondaryLyricMode;
    public SongVocalApproach preferredVocal;      // Crooned, Shouted, HarmonyBlend, Belted

    // Career & Release Temperament
    public float sequelTendency;          // 0 = restless chameleon (Bowie/Darin) .. 1 = formula hitmaker (Chubby Checker)
    // Read experimentalAppetite and current confidence from evolution for risk.
    public float auteurDrive;             // desire for self-production, album sequencing, creative control
    public float studioAffinity;          // preference for live-room capture vs experimental studio craft

    // Anchors & Imprint Provenance
    public float[] formationBaseline;     // preserves roots snapshot for RootsReturn / aging comparisons
    public int lastImprintWeek;
    public string lastProducerId;         // last producer whose sound colored this persona
}
```

**Derive a signature from work the act has done.**

1. Start with a weak genre prior, actual roles, formation lineup and `ArtistEvolutionProfile`. Use `sceneParticipations` to find accessible collaborators and repertoire. Two acts from the same city can come up through different rooms. Keep the original baseline immutable, with versioned field order and unknown values for missing history.
2. Give each act one or two recognizable habits within its range. A trio trades lead lines and answers in harmony. A guitarist turns ballads into shuffles. Derive these preferences from feasible combinations of vocal approach, meter, form, pace and personnel in `SongTaxonomy`. Use them to rank material and arrangements. Instrumental acts need neither a fictional singer nor a lyric preference.
3. Keep the last few **distinct performances** as references. A consolidation can reuse the beat and writers while changing the narrator or lead. An experiment can keep the singer and songbook while changing the backing. Weight `harmonicRichness` only where arrangement choices can express it. Omit any field that has no reader.
4. Repeated practice can change the act. Nudge learned preferences once per completed session toward the parts the act actually performed. A hired string section affects that master immediately. Only repeated work can make it a preferred arrangement. A hit strengthens the case for booking the team again. A flop raises pressure without teaching the act to play the opposite way.
5. On a lineup change use the existing person-ID hash to replace only the departing contribution. Keep learned arrangements, surviving voices and repertoire. Estimate the audible difference by comparing feasible performances with and without the member. A nonperforming founder's exit may matter principally at the bargaining table.

### 4.2 Making `ArtistSonicPersona` & `ReleaseCreativeIntent` Drive *Real* Record Generation

| Pipeline site | Current (flat/flavor) | New (persona- and intent-driven) |
|---|---|---|
| `GenerateRecordFromArtist` `danceability` (`CompetitorManager.cs:4214`) | `RandRange(0.3, 0.95)` | `Clamp(persona.grooveBias * 0.65 + persona.tempoBias * 0.25 + intentDanceShift + noise(±0.10))` (variance narrowed by `sonicConsistency`!) |
| `GenerateRecordFromArtist` `controversy` (`:4215`) | `RandRange(0, 0.2)` | Driven by `persona.edgeBias`, realized material, and the receiving outlet’s standards. Separate a station declining a side from general audience reaction. |
| `GenerateRecordFromArtist` `originality` (`:4213`) | `OriginalityCreativity * 0.7 + rand` | Compare the realized arrangement with prior masters and contemporary peers. An adventurous pitch can still produce a routine take. |
| `SongProduction` choice (`SongTaxonomy.production`) | Mostly static taxonomy | Driven by `persona.polishBias`, producer signature, available room, engineers, paid hours and period costs, and `rootsMode` (pulls back toward `LiveInRoom`!). |
| `SongArchetype` & `SongLyricMode` selection | Broad genre pool | Weighted by `preferredLyricMode`/`secondaryLyricMode`, `tempoBias`, `grooveBias`, `preferredVocal`, and `MemberIdentity` axes. A heartbroken soul ballad crooner stops randomly cutting novelty dance chants unless chasing a craze! |
| `GenerateAlbum` `thematicCohesion` (`CompetitorManager.cs:4304`) | Uniform `[0.10, ceiling]` | Beta/skewed draw centered on `cohesionCeiling * (0.25 + 0.45 * conceptualThinking + 0.20 * artisticAmbition + 0.15 * persona.auteurDrive + intentCohesionShift)`. |
| `GenerateAlbum` `AlbumFormat.Concept` (`:4318`) | Flat `0.24` coin flip | Logistic probability from `conceptualThinking`, `artisticAmbition`, `auteurDrive`, prior released work, period studio access, and `criticalAcclaim`. |
| `GenerateAlbum` `AlbumFormat.Live` (`:4331`) | Flat `0.12` coin flip | Driven by `artist.livePerformance`, actual recent touring/residency activity (`MediaResidencies` / live draw), catalog depth (`top40Hits + charted >= 2`), and `persona.studioAffinity` (low studio affinity favors Live!). |
| `GenerateAlbum` `targetTracks` (`:4347`) | Uniform `9..13` | Period + format + genre + `auteurDrive` (1960 pop LPs 10–12 short tracks; 1967+ rock/concept LPs 8–11 longer/suite tracks; check running time and side capacity before adding tracks. Defer double LPs until manufacturing and pricing support them). |
| `Album` `isStereo` | Existing check | Respects `studioCraft`, label tier, and `polishBias` (early-60s mono-first rock/R&B vs stereo standards/jazz/soundtracks). |

### 4.3 Turning `ReleaseCreativeIntent` From Flavor-Only Into a Live Contract

Use `ArtistEvolutionPressureService.Intent` to propose a direction from current pressures. Save the agreed intent on the project. Write `lastReleaseIntent` at issue from that snapshot, so a second project cannot overwrite the first one's motive. Treat `Unknown` as neutral. A label can negotiate the means even when it agrees with the goal.

| Intent | What the act asks for | Cost or compromise |
|---|---|---|
| `Consolidate` | Favor the anchor and retain a recognizable feature of the reference master | Wait for the same team or use substitutes. Listeners can tire of repeated arrangements. |
| `ChaseHit` | Audition current hooks and accessible professional pitches | Commission fees and delays can outlast a fashion. |
| `Experiment` | Halve anchor pull and try a new arrangement, player or song source | Rehearsal time competes with the number of takes. A stripped-down performance can be the experiment. |
| `Statement` | Build an LP around a theme or repertoire, including a sustained cross-genre idea | Pass up an available hit side if it breaks the sequence. A gifted interpreter can build this LP entirely from outside songs. |
| `ReturnToRoots` | Revisit formation material, an old room or former partner | Past collaborators may be unavailable. A polished vocal group can have polished roots. |
| `FollowPeer` | Use the strongest relevant `ArtistInfluenceMemory.sourceGenre` and an accessible feature of its source | Without a known source, fall back to normal selection. Copying a texture requires access to the means of making it. |

The audience hears the master. No intent automatically grants originality, sincerity, merit or sales. Preserve authored composition data and legal repertoire access. Use `LiveRepertoire` and `AiRepertoireService` for candidate availability. Record a new interpretation under the same composition ID with a new master ID and fresh performance fit.

### 4.4 Two Targeted Generation Fixes
1. **Fix `SongMaterialSelectionService.BuildArtistWritten` (`:251`):** compute originality from the actual songwriter(s) returned by `GetWriters()` / `ArtistWriterCraft` (weighted by share), NOT `artist.members[0].creativity`.
2. **Genre- & scene-aware musician and secondary-genre generation:**
   - Condition opportunities and practice on role and work history. Audition a harmony singer for blend and a touring rhythm section for ensemble strengths. Keep broad overlap in talent. Genre membership cannot establish sincerity, age, work ethic or authorship.
   - Weight eligible secondary genres by adjacency, repertoire and actual scene contacts. Draw from formative inputs before deriving the finished persona to avoid circular selection.

---

## 5. Pillar III — Collaborator Continuity: Producers, Writer Stables & House Crews

In the 1960s, an artist's *sound* was frequently a **human triangle**: **Artist × Producer/Arranger × Songwriters/House Band**. Without it, sonic continuity and sudden pivots lack real causal stories.

### 5.1 Lightweight `ProducerProfile` Entity (`Data/ProducerProfile.cs`)
*(Small pool per city/label, ~60–120 active across the decade — tiny CPU/save footprint.)*
- **Identity:** `producerId`, `name`, `homeRegionId`, `labelId` (nullable = freelance/independent), `activeStartYear`, `activeEndYear`, `isAuteur` (Wall of Sound / Phil Spector / Joe Meek / Brian Wilson style).
- **Craft:** `ear` (song/hook picking), `arrangementCraft`, `studioCraft`, `sessionDiscipline`, `ego`, `trendSensitivity`.
- **Signature sonic imprint:** `signatureProduction` (`SongProduction`), `grooveShift`, `polishShift`, `edgeShift`, `cohesionBonus`, `genreFluencies` (2–3 weighted genres).
- **Track record:** `top40Hits`, `top10Hits`, `numberOnes`, `acclaimedAlbums`, `reputation`, `fatigue/burnout`.
- **Downstream effect.** Keep studio resources and the producer's contribution separate in `PolarSessionContext`. A producer's ear changes the shortlist, discipline changes session time, and arranging skill affects the feasible backing. Use a bounded blend for the existing production input. Avoid paying for chemistry again in final quality. Allow the arranger and producer to be different credited people.

### 5.2 `CollaboratorBond` on `SimulatedArtist`
Tracks active creative relationships with producers, writing teams (`ProfessionalSongwriter.teamPartnerId`), and session crews:
```csharp
public struct CollaboratorBond
{
    public string collaboratorId;
    public CollaboratorKind kind;      // Producer, Songwriter, WritingTeam, SessionCrew
    public int projectsTogether;
    public int top40Together;
    public int flopsTogether;
    public int lastProjectWeek;
    public float chemistry;            // 0..1: climbs with hits & compatibility, erodes with flops/ego clashes
    public float creativeStaleness;    // builds after 4+ consecutive formula projects; lowers originality
}
```
- **Booking order.** Check access, affiliation, calendar, travel and fee before ranking by past work and fit. A producer occupied on another session can offer a later date. A departing act can retain a relationship while losing access to a label's house band. Use `SessionEmploymentService` for the actual hires and payment.
- **Shared history.** Record performer, writer, arranger and producer IDs by role on the master. Keep label regulars separate from personal ties. A writer's bond follows that person across teams. Credit the partnership only when both contributed. Update chemistry from work together and commercial confidence from reception. A happy session can yield a flop.
- **Creative control.** `SimulatedArtist.artistCreativeControl` is a contractual boolean. Respect its veto on material. Model bargaining leverage separately. An act can start by arranging a side, earn a co-production credit, then pitch self-production using demonstrated studio experience and a budget. A strong outside producer may remain the act's choice indefinitely.

### 5.3 A band can disagree without breaking up

When a scarce opportunity is contested, identify the people involved using existing roles, relations and ambitions. A singer wants the promoted side, a writer wants a first cut, and a bandleader wants the road players on the session. Resolve one salient conflict with an affordable alternative. A B-side credit, shared lead or trial arrangement can satisfy a specific request. Keep one outstanding promise per affected person with a due project and a clear condition.

At the due session or issue, check actual credits and placement. A song recorded and shelved fulfills a promise to cut it, but leaves a promise to release it outstanding. Resolve once through existing relation strain and `BandLifeService` decisions. A later departure carries personal credits, skill and working relationships. Catalog rights, the group name and the entire fanbase do not automatically travel with the departing member.

---

## 6. Pillar IV — Full-Career Arcs, Aging & Creative Life Without Genre Switching

### 6.1 Fix the `Formative` Trap (`ArtistEvolutionService.DerivePhase`)
The original `DerivePhase` only runs inside genre ratification. Under `--act-arcs-v2`, weekly settlement resolves chapters independently of genre. The experiment implies persona and ordered proposals. The combined baseline and the game defaults stay unchanged.

**Implementation check.** Run `RunActExperiments.ps1 -Tag actarc1 -Arcs -LpIdentity -Weeks 16 -Seeds 5707` with a fresh tag, then score the corresponding run name with `python SimTools/score_act_arcs.py actarc1-combined-live-requests-5707`. In this first run none of 271 single-genre repeat-hit acts stayed Formative. Six had at least two distinct new hit performances observed during the run. Five ended in Consolidation and one in Experimental. Opening totals can include repeat versions and are reported separately. One lineup change altered the signature. Neither studio breaks nor comebacks occurred in this short window.

The `--act-arcs-check` fixtures exercise both comeback routes, save/load with a pending return, repeated callbacks, legacy work, rest and vocal growth. The miss screen is provisional. Count completed singles cut after the previous national run, at least four weeks old, with launch or current awareness of .15 or higher, positive pressing and unsold stock, no regional breakout and no Top 40 credit. An unexposed side supplies no negative evidence. Current availability and awareness are proxies for distribution. A newly paid single must reach the national Top 40 to earn the return. LP milestones still inform ordinary chapters.

Use the existing member-growth pass for vocal control. A studio break gates new AI recording plans, with the first review after eight weeks. Lineup changes affect the range of new arrangements for 13 weeks after the change is detected. These are experimental settings. The existing audience system still owns listener aging and recruitment.

Evaluate after issue, a newly credited milestone, a completed run and year-end. Read a single end-of-week snapshot. Keep three questions separate.

- **How is the career going?** `CareerState` and existing contract evaluation own commercial standing. Continue to consider realized net, regional breakouts, activity and obligations. One acclaimed record cannot pay a pressing bill.
- **What chapter is the act in?** Use `ArtistArcPhase` for the current public chapter. Append `Comeback` to preserve serialized values. `Legacy` already exists. Open with `Formative` for genuine novices. Use established opening state for veterans. Sustained local work or three issued projects can move an act into `HitSeeking` even without a chart entry. A first national hit opens `Breakthrough`. A second distinct hit or sustained established career supports `Consolidation`.
- **What are they trying next?** A project intent can differ from both. Require realized changes over multiple sessions or one substantial released work before labeling an experimental, conceptual, commercial or roots chapter. Preserve the actual trigger. Check reputation readers so a chapter name alone never awards innovation.

**Resolve conflicting evidence.** A renewed success after a documented cold period takes precedence over lifetime hit totals. Next consider a first breakthrough, then a sustained change in working direction, then the underlying career trend. Keep a breakthrough or comeback through the next distinct project review, then reassess. Consume each qualifying event once. A year-end refresh cannot repeat it. Keep chapter dates within the current genre era. Only ratification starts a new genre era or resets its evidence window.

### 6.2 Aging, work and changing audiences

Use `MemberGrowthService`'s existing work, headroom and decline curves. Road wear can make a demanding key less practical. A singer can transpose, share a lead, choose a conversational song or take time off. Practice can improve phrasing while range narrows. Age alone confers no sincerity, genre preference or loss of fans.

Let the audience age too. Track returning listeners separately from new recruitment where cohort data exists. An act can fill the same rooms for loyal listeners while losing teenage discovery. Compare its new songs with what each audience hears elsewhere. A residency, arranging jobs, an LP audience or a smaller profitable touring circuit can sustain a career. Use work proxies when dates are unavailable and never invent a named engagement from a proxy.

### 6.3 Setbacks, inactivity and returns

- Distinguish poor response after adequate exposure, distribution failure, a blocked session and voluntary rest. They suggest different actions such as changing material, changing a distributor, settling a dispute or waiting. Only the first supplies strong evidence against the sound.
- Record the reason and next review date for a break. A studio break may include road work. Check existing obligations, income, exhaustion and availability before resuming. Use observed continuing requests or catalog demand to justify anticipation.
- Reserve `Declining` for repeated deterioration against the act's own prior results with adequate opportunity. A previously successful act earns `Comeback` when a fresh single reaches the national Top 40 at least 104 weeks after the act last occupied it, or after five consecutive well-exposed misses since its last national hit. Count from the last week in the Top 40, including holdovers. A catalog revival can prompt an offer and refreshes the clock. It cannot earn the chapter. Neither `Declining` nor `Legacy` alone qualifies.
- Use `Legacy` for a sustained catalog or residency livelihood with little new recording. Allow a return to active work. For a dissolved act, keep the catalog accessible and route future work through eligible people or an actual reunion. Never schedule a disbanded lineup on the strength of a reissue.

---

## 7. Pillar V — Audience, Radio, Press & A&R Expectation

### Phase 4 implementation

Use `--act-expectations` or `-Expectations -LpIdentity` in `RunActExperiments.ps1`. This opt-in experiment enables the previous three layers and the local version of station track record. It keeps the combined baseline unchanged. Use `--act-expectations-check` with the headless check runner. Score finished runs with `python SimTools/score_act_expectations.py actarc1-combined-live-requests-5707 actexpect2-combined-live-requests-5707`.

- A public performance stores the master, recorded lead where known, approach, beat, arrangement and production. At issue it compares against earlier public work of the same format. Review taste uses that frozen comparison. Specialist outlets can tire of repeated arrangements, while a trade reviewer may welcome a recognizable follow-up. The existing published-review ledger controls acclaim. Private intent stays out of the comparison.
- A market keeps up to six distinct singles with attributable returning purchases. A hundred purchases fill one master’s vote. The vote halves over 52 weeks. The launch snapshot blends genre and available sound evidence at 65/35, backing off to existing continuity for small samples. Three close matches reduce expected continuity on the fourth by up to 10%. This affects existing listeners’ trial demand. Unserved markets keep their existing launch estimate.
- Station credit requires rotation alongside a local Top 40 sales rank. Local Top 10 support earns the full tier weight, ranks 11–40 earn 60%. Credit decays over 26 weeks. The same master and other formats cannot supply trial credit. A fit of .40 and four credits are the initial minimums. Six and ten credits extend the trial from one week to two and three respectively. Supported requests can extend a short trial one meeting at a time within that ceiling. Only one Light seat is reserved. The loyalty summary caps the same evidence and adds no separate ranking premium.
- Label A&R profiles derive from existing label archetypes. An ordered slate LP can propose an eligible peer, roots or secondary genre. The label can agree or offer the home genre. A decision to price the alternative still faces assembly, cash, capacity and profit checks. Compare `supply-selections` with `lp-assembly` by proposal and artist, then follow the album record into the issue and chart audits. An unissued project at the cutoff can still be pending.

**First check, 16 weeks of 1960, seed 5707.** Phase 3 had seven repeat Top 40 records with four peaking at 11–40. Phase 4 had ten with six in that range. First hits without opening credits represented 44 of 82 new entries and 48 of 86 respectively. These counts include only results visible at the cutoff. They cannot establish a longer-run improvement.

The first station pass graduated 16 of 100 closed trials. With the seat cap and request extensions, 23 of 80 graduated and removing requests in replay cost 41 station-weeks of rotation. Of 409 alternative LP pitches, 33 were accepted, 27 reached a paid master, 18 were issued and one charted. A RockAndRoll act reached #18 with a TeenPop LP. No pitches involved contractual creative control. Only 43 of 1,294 singles had measured regional continuity adjustments. The mean change across those singles was −.083 and none was positive. No fourth-cut fatigue case appeared. Test those effects over longer careers before promoting this layer.

### Phase 5 implementation and first check

Use `--act-collaborators` or `-Collaborators -LpIdentity` in `RunActExperiments.ps1`. The flag includes Phase 4. Normal settings stay unchanged. This pass covers AI projects with creative plans. The player still hires through the existing studio workflow.

- Each label has two staff producers and can consider two local freelancers where the city is known. The booking checks weekly capacity and a fee allowance within the existing recording budget. Discipline changes the time reserved. Producers influence the song ranking, the studio craft input and the balance of groove, polish and edge. The proposal stays intact. The session gets its own copy.
- Paid masters build artist relationships with the producer, individual professional writers, mutually credited writing teams and hired musicians. Covers do not create writing partnerships. Chemistry reflects shared work. Top 40 appearances and exposed singles that miss affect commercial confidence separately. The weight of familiarity halves over 78 weeks. A label change can remove access without erasing history.
- Local session employment retains its availability, pay and regulars. Fill distinct primary roles after accounting for active members. The audit reranks the same eligible pool with the same draw and the same label preferences, removing only the artist's personal ties. This measures the immediate booking effect. It cannot measure the long-run effect on entry by itself.
- An act can arrange, then co-produce after two arrangements. After two co-productions, a qualifying act with funds can compete for the producer chair. Contractual control remains separate. An LP single reuses the credited session for that cut. The public discography and chart description tooltip show credits without exposing relationship scores.

**First check, 16 weeks of 1960, seed 5707.** Run `--act-collaborators-check` with the headless check runner. Reproduce the issue analysis with `python SimTools/score_act_collaborators.py actexpect2-combined-live-requests-5707 actcrew2-combined-live-requests-5707`. The Phase 5 error log was empty. Of 1,855 issued original projects, 270 of 425 with a previous producer retained that producer. Professional writers worked on 486 projects, including 152 with a credited team and 39 with returning writers. There were 499 act arrangements, eight co-productions and no self-productions in this short window. The controlled check exercises self-production.

The initial pass allowed several pianists to fill the same date. After enforcing distinct roles, 108 players filled 4,257 seats on 1,662 projects. There were 631 return bookings versus 592 without personal ties. Personal ties increased returns on 34 projects. The first 16 weeks cannot establish whether new players keep breaking in.

**Deferred to the end of the directive.** Run the paired 520-week comparison with fresh run tags. The cancelled `act5decExpectations` and `act5decCollaborators` logs are incomplete. Check entry, genre transitions, late-decade production, album formats and errors then. This version has no travelling producer market, individual producer career ledger or explicit burnout model.

### 7.1 Who remembers which record?

Keep sparse, decaying expectations for observed audiences. A Detroit listener who bought the ballad and a listener who discovered the dance side elsewhere need not agree about the act's signature.

1. **Reach.** Use spins, bookings and distribution to establish opportunities to hear or buy. Repeated spins alone establish familiarity. Keep unserved markets unknown.
2. **Preference.** Update from response among exposed listeners. Use attributable purchases or repeat liking where available, backing off to act-wide evidence for thin samples. Avoid adding chart rank, spins and sales as three votes for the same demand. Cap the contribution from one master and use the pre-issue snapshot for launch.
3. **Recognition.** Begin with 65% genre match and 35% realized sound match. Compare lead or ensemble, groove, arrangement and production on known dimensions, renormalizing for missing data. Test the weights against a cross-genre performance with a familiar voice and a same-genre performance with a replacement lead. If neither dimension is known, use §3.4.
4. **Novelty.** After three closely similar distinct cuts, test modest fatigue among listeners who heard them. A fourth issue of one master belongs to existing saturation logic. A fresh arrangement can interrupt the streak within the same genre.
5. **Discovery.** A surprise can reduce immediate trial among existing buyers. Reaching a new audience requires an actual channel, such as a local add, a booked appearance or a review. Let ordinary fit and listener response decide whether anyone stays. Permit acclaim without sales, sales without acclaim, both and neither.

### 7.2 Radio Station Memory Rework (`StationTrackRecord` + `artistLoyalty`)
Fixes the Screen 1 failure documented in `StationTrackRecordDesign.md:172–240` *and* finally writes the dead `StationRuntime.artistLoyalty` field (`StationNetwork.Playlist.cs:681`):
1. Remember the station's actual format at rotation, genre, master, week and local response. Track where different stations picked up the same master. This is crossover without a genre switch.
2. Test stronger qualification and graduated trial lengths for repeat local support. Compare hold expiry with normal adds at similar request levels. National chart rank alone cannot establish a local relationship.
3. Use one station preference contribution. If `artistLoyalty` is retained, derive it from the same bounded evidence as rotation memory. A mismatched release may not qualify for a trial. Keep earlier goodwill available for a later suitable side, subject to decay.
4. Give an outlet latitude according to its actual programming and capacity. A long cut may fit a specialist show while a short edit reaches a different audience. Avoid a nationwide calendar switch in taste.

### 7.3 Reviews and public reputation

Compare the issued work to the previous public catalog in `MediaCritics`. Keep craft assessment separate from a critic's preferences. A trade reviewer may praise an obvious follow-up that a specialist finds repetitive. Only published coverage can influence discovery. Aggregate acclaim can inform later offers or renewal patience within budget.

| Possible reading | Evidence available to this reviewer | What could contradict it |
|---|---|---|
| Reinvention | Familiar voice in a striking new arrangement | The act performed much the same material on an earlier LP |
| Formula wearing thin | Several heard singles repeat a hook, backing and delivery | The new arrangement hands the lead to another member |
| Commercial turn | Public change in repertoire and presentation | A long history of playing those songs locally |
| Difficult second record | A reviewable follow-up falls short of the debut's craft | Strong performance despite weak distribution |
| Return to form | A new recording recalls a specific earlier strength | A reissue offers no evidence about the current lineup |

Do not infer private motives, use a future peak in a release-week review or award permanent prestige for taking a risk. Route each effect through one existing reader and measure its incremental effect before adding another.

### 7.4 Artistic-Aware Label A&R & Shadow Artist
- **Stop stripping context in `CreateProjectDecisionArtist` (`CompetitorManager.cs:2725–2734`):** carry `evolution.phase`, the agreed project intent, `persona` summary, `criticalAcclaim`, `culturalStanding`, and `hitGenreAnchor` into the decision shadow so label economics & A&R *see* the real artist.
- **Label A&R personalities (`LabelArProfile` on AI labels):**
  - **Hit Factory** (e.g., Motown / Brill-style / ruthless pop indies): strongly rewards `Consolidate`/`ChaseHit`, tightly polices formula/producer pairing, reluctant to fund radical cross-format LPs.
  - **Prestige / Artist Patron** (e.g., Columbia / ABC-Paramount / Atlantic / Impulse-style): tolerates `Statement`/`Experiment` LPs from proven stars & critically acclaimed acts, greenlights the *Ray Charles* pitch, accepts slower payback for catalog/prestige!
  - **Roots / Scene Indie** (Chess / Sun / Stax / Folkways / Elektra-style): strong `LiveInRoom` + `Sincerity` bias, discovers raw talent early, struggles to hold superstars seeking broad pop reach or big studio budgets.
  - **Cautious Corporate Major:** broad specialty list, slow to sign radical youth styles early, strong distribution/promo once proven, quick to try standards/MOR aging pivots.
- **Label–act mismatch.** Let a label weigh a short session now against waiting for a preferred arranger or financing an unfamiliar LP. Show the artist's counteroffer and the label's financial exposure. Keep archetypes as tendencies. A patient label can run out of cash and a singles specialist can take an affordable chance.

---

## 8. From simulation to playable history

### 8.1 Before the first record

Give new acts a route into the business using existing formation, scene, member and repertoire data. A working dance band may have a tested set and no original songs. A staff writer stepping to the microphone has material and little stage practice. A studio-assembled group may have a producer and a finished side before it can fulfill a live booking. Each route changes available actions. Derive only what the world supports. Leave gaps in opening careers visible.

Model access at the point where it matters. A room can introduce a player, a promoter can secure a date, and a distributor can fail to supply a second market. Represent unequal or segregated access through historically documented venue, booking, distribution and broadcast practices where data permits. Keep uncertain coverage explicit. Never infer talent, audience taste or authenticity from demographic identity. Compare who received a chance with who succeeded once heard.

### 8.2 What the player sees

Extend the existing artist detail and discography views. Keep dated facts with subject IDs, project or master link, source event, visibility and any explicit cause. Use the existing era summary grammar for public history. Keep private offers with the relevant parties. Render text from facts without parsing `careerEvents` strings or consuming simulation randomness.

- **Before a commitment**, show the act's request, a feasible alternative, the people and money involved, the evidence behind the recommendation and what is uncertain. The AI chooses from the same feasible set as the player.
- **At recording and issue**, show who actually played, wrote and produced, what was reused, and what changed from a named earlier recording. Separate recorded and issued dates.
- **Afterward**, surface a short update only when a decision changed, a promise came due, a relationship shifted or a new opportunity opened. Link it to the relevant record and person. Preserve corrections and discovery dates. Public copy can say “after” when the simulation knows only chronology.

**Example of one decision as it unfolds** *(fictional, illustrative values)*

> **March 1963 · Session offer**
>
> The Marigolds want to cut alto June Bell's “Last Bus Home.” Their last ballad earned repeat orders in Cleveland and Detroit. Its arranger is free in six weeks. June can bring the club trio in on Friday for $280 less. The label promises her song a place on the next single.
>
> **April · Session sheet**
>
> June sang lead on “Last Bus Home.” The label held the master and issued a ballad from January. The label missed its promised release slot for June’s song.
>
> **July · Public discography**
>
> The January ballad became the trio's first national hit. “Last Bus Home,” recorded before the breakthrough, followed in July with June Bell on lead.

April’s issue broke the promise. The June release can repair relations without erasing the breach. If the ballad stalls instead, the same April session still exists and a cash-strapped label may shelve it. The player's next decision changes because of facts accumulated during play.

### Phase 6 implementation and first check

Start with `--act-history`, or use `-History -LpIdentity` on `RunActExperiments.ps1`. This includes Phase 5. Normal settings are unchanged.

**Reading the act.** Overview shows a working room with appearances on file and distinguishes pre-1960 dates. Discography shows recording and issue dates where known, lead vocals, changes since a named earlier issue, reused masters, regional breakouts in served markets and the first Top 40 date. A master already cut when another record broke through is identified. Public issues survive retirement from the runtime chart list. Refusals, unissued work, costs and contract promises remain private.

**At the desk.** The Contract tab lists held recordings and dated commitments, including breaches that have since affected a renewal. Studio booking shows pending deadlines, a held alternative where available, and evidence from a previous release or a live room. TRY THE ALTERNATIVE changes the selected song and recalculates the quote. It keeps the room, crew and booked hours fixed, checks all resulting material slots for refusal and allows time for setup, passes and finishing. The ordinary booking action still validates the date. A suggestion spends nothing.

**After recording.** The kept pass supplies the date, known lead and session credits. A player single retains both sides on shipment. Changing the promoted side dates the switch without creating another chart run. Existing desk notices continue to report new distribution opportunities and contract outcomes.

**Verification.** Use `--act-history-check` with the headless check runner. For the 16-week replay on seed 5707 run `python SimTools/score_act_history.py actcrew2-combined-live-requests-5707 acthistory1-combined-live-requests-5707`. Shared columns matched on 16 weeks, 1,700 chart rows, 2,742 project rows and 1,887 planned issues. The error log was empty. Recording dates were available for 1,885 planned issues, lead IDs for 1,708 and master IDs for all 1,292 singles. Two LPs have no verified session date.

**Limits.** Earlier careers retain existing opening and legacy evidence. AI album sessions describe the new material as a project. They do not reconstruct every participant on reused tracks. This pass uses the existing offers and contract terms. Song-specific release promises and additional pre-debut access rules remain open.

### 8.3 Careers the model must support

| Starting position | Choice with a cost | Equally credible outcomes |
|---|---|---|
| Regional dance band with repeat bookings and no national entry | Leave paid dates for an out-of-town session | A second market opens, or local earnings sustain the group for years |
| Vocal interpreter with a strong outside song | Retain the familiar arrangement or pay for a different reading | A distinctive cover becomes a signature, or the earlier version dominates |
| One-hit act with a restless writer | Follow the hit or give the writer a first lead | A durable partnership, a brief craze, or a writer who finds success supplying other acts |
| Band losing its best-known voice | Promote from within, audition or wind down | The old name sells tickets while the new singer struggles, or the ensemble proves the main attraction |
| LP specialist whose singles miss | Fund a live set or demand a radio edit | A modest profitable catalog, a surprise single, or an expensive unsold pressing |
| Veteran with an unexpected catalog revival | Reunite, license an old side or decline | A short nostalgic run, a genuine new chapter, or no return to the studio |

Across 1960–69, vary opportunities through the available songs, routes to market, studio costs, peers and outlets. Inspect early dance records, mid-decade folk and electric arrangements, and later ambitious LPs alongside artists who keep working in older styles. A year can change the available choices without dictating a biography.

---

## 9. Telemetry, Acceptance Gates & Phased Rollout Plan

### 9.1 Anchor & Experimental Discipline
- **Baseline.** Use `act55-combined` from `RunActExperiments.ps1`. Start with a short mechanism check on 5707. The archived 105-week runs supply controls for 5707 and 5101.
- **Save compatibility:** every new field defaults cleanly to empty/neutral on old saves so legacy behavior reproduces identically when switches are off.
- **Opt-in switches (screen independently, then stack):**
  - `--act-genre-anchor` (`--act-genre-anchor-scale`, `--act-genre-anchor-material` including stable retries)
  - `--act-persona` (adds `ArtistSonicPersona` + live `lastReleaseIntent` + trait-driven `GenerateAlbum` + musician/secondary-genre priors)
  - `--act-collaborators` (`ProducerProfile`, `CollaboratorBond`, artist–crew persistence, writer-stable bonds, auteur self-production)
  - `--act-arcs-v2` (continuous `DerivePhase`, `Comeback`/`Legacy`, aging vocal-to-nuance shift, AI creative-control friction, lineup-loss persona shock)
  - `--act-expectations` (`FanExpectation` shock/reward, reworked `StationTrackRecord` + `artistLoyalty` writer, arc-relative critics with real feedback, `LabelArProfile` + richer shadow artist)

### 9.2 New Telemetry Columns (No Unnecessary New Files)
- `supply-selections.csv`: `projectSeq, anchorGenre, anchorEvidence, anchorPull, flopsSinceHit, anchorHomeFormat, retainedTarget (Identity|Anchor), formatMultiplier, fashionExempt, floorSkipped, releaseIntent`.
- `artist-project-identity.csv`: `anchorGenre, anchorPull, offAnchor, phase, releaseIntent, producerId, changedProducer, expectedContinuity, criticVerdict, isAuteurSelfProduced`.
- Optional lightweight `act-persona-audit.csv` (opt-in telemetry): tracks per-act variance of `danceability`, `controversy`, `polishBias`, and `thematicCohesion` *within* vs *between* acts (proves artists are distinct individuals, not interchangeable dice!).

### 9.3 Career checks before aggregate tuning

Sample acts at formation or opening, before observing success. Include unsigned, dropped, inactive and dissolved acts. Follow people across acts by ID. At years two, five and ten report the share still observable, active, earning from prior work, working elsewhere or exited. Mark careers cut short by the end of the run as incomplete. Report counts and uncertainty by seed, formation cohort, career length, region, label tier and exposure. Show both act-weighted and release-weighted results.

| Replay or comparison | Required observation |
|---|---|
| Move the same breakthrough from just before to just after a session | An already cut master stays identical. Only decisions still open may respond. Separate the next issue from the first new proposal after the hit. |
| Hold the song fixed and change the lead, then hold the lead fixed and change the producer | Credits, relevant performance dimensions and summaries reflect the specific change. No automatic quality penalty. |
| Hold local response fixed and remove distribution elsewhere | The missing market cannot supply evidence of rejection. The act can still receive a local offer. |
| Issue an LP cut as a single, reissue it, then record it anew | One composition, two performances, distinct issues and no duplicate session rewards. |
| Save during negotiation, after a session and during a rising chart run | Reload reproduces offers, costs, credits, outstanding promises, milestone deltas and chapter boundaries. Reverse same-week callback order and check identical results. |
| Change a private dispute while holding the released master fixed | Affected people can change their plans. Public reviews cannot reveal the dispute. Every named cause in the biography resolves to a dated fact. |

**Read actual careers.** For each seed inspect a fixed panel including a local survivor, a short career, a long-running specialist, an interpreter, a split and a veteran where available. Report missing cases. Read the discography without debug scores, identify a recurring trait and a turning point where supported, then verify both against the trace. A quiet career is valid. Flag interchangeable acts, fabricated causes and major decisions whose consequences never appear.

**Interpretation of the roadmap.** Treat the numeric thresholds below as provisional stress tests. Rebase on comparable observations before adopting gates. First build one complete path from proposal through recording, local response, the next offer and its visible history. Use existing credits and one market before adding new collaborator pools. Check this path at every phase.

### 9.4 Phased Implementation Roadmap & "Signature Tests"

| Phase | Scope | Signature Acceptance Gates |
|---|---|---|
| **Phase 0: Baseline and isolated comparisons** | The combined baseline is measured in §2.1. Use the [five-run comparison](ActRecognitionWriterResults.md) for weekly recognition and the writer bundle. Preserve the original p55 controls. Keep material fixes and any profile changes out of the baseline. | Track Top 40, fourth hit within 26 weeks, `ALL/IN ≥2..6`, newcomer and Major shares, and label finances. Report denominators and seed variation. |
| **Phase 1: Pillar I (Genre Anchor & Ordering)** | Build `--act-genre-anchor` + pre-material genre ordering + stable reroll key + LP-safe `--lp-act-genre` + hit-aware `FanAttachment.Continuity`. Paired check with `--split-formation-affinity`. | **"Chubby Checker Test":** report the original next-issue rates separately. Test ≤10% switching and ≤35% leaving an off-identity hit among newly commissioned follow-ups with evidence available; switch after 2+ flops unchanged (±3 pp); prior-0 unchanged; loss-making LPs do **not** spike under `--lp-act-genre`. |
| **Phase 2: Pillar II (Persona & Live Intent)** | Build `--act-persona`: `ArtistSonicPersona`, live `ReleaseCreativeIntent`, trait-driven `GenerateAlbum`, genre-conditioned `GenerateMusician` & `ChooseRuntimeSecondaryGenre`. | **"No-Stale-Flavor Test":** within-act variance of `danceability`, `controversy`, `polishBias` drops sharply below between-act variance; test whether `Concept` LPs concentrate among ambitious acts with the means to make them; `Live` LPs concentrate among touring/high-`livePerformance` acts; changing the agreed intent shifts the proposed material or arrangement when feasible. Inspect all six intents. |
| **Phase 3: Pillar IV (In-Genre Arcs & Aging)** | Build `--act-arcs-v2`: continuous `DerivePhase`, `Comeback`/`Legacy`, vocal maturation, hiatus/sabbatical, lineup-loss persona shock. | **"Formative Trap Test":** single-genre stars leave `Formative` after a breakthrough (0% stuck after 2+ distinct Top 40s) and can remain in consolidation; measurable `Comeback` arcs and post-departure sonic shifts. |
| **Phase 4: Pillar V (Expectations, Radio & Critics)** | Build `--act-expectations`: `FanExpectation` (continuity + fatigue + shock/reward), reworked `StationTrackRecord` (`MinCredit` + format memory + `artistLoyalty` writer), arc-relative critics with real feedback, `LabelArProfile`. | **"Ray Charles Test"** Compare off-format LP proposals, approvals and outcomes by prior repertoire, control, budget and label. Check that a familiar interpretation can carry listeners across formats and that a well-funded pivot can fail. Report rarity without imposing a quota. **"Formula Fatigue Test":** compare repeated and fresh arrangements at matched craft, reach and reviewer. Changing only the private intent must have zero effect. Reworked `StationTrackRecord` improves repeat-hit `#11–40` (reversing Screen 1's `11.2% → 6.6%` drop). |
| **Phase 5: Pillar III (Collaborators & Decade Check)** | Build `--act-collaborators`: `ProducerProfile`, `CollaboratorBond`, artist–crew persistence, writer-stable bonds, auteur self-production. Run **paired 1960–69 decade check**. | **"Wrecking Crew / Motown Sound Test":** producer/crew changes measurably shift sonic profile; repeat bookings exceed a cost-, availability- and genre-matched shuffle without crowding out new entrants; **decade check** shows healthy Folk→FolkRock 1965 wave, DooWop/TradPop decline, Country/Soul calibration, post-1966 `Concept`/`Layered` surge, and `errors.log = 0`. |
| **Phase 6: Playable history and decision context** | Build `--act-history` from §8 using dated public issues, private contract and studio records, and actionable alternatives. | Preserve the session across later hits, member changes and flips. Check visibility, save round trips, booking constraints and unchanged AI outcomes. Defer the paired decade check until the end of the directive. |

---

## 10. Risk Register & Safeguards

- **Rich-get-richer genre supply:** `RetainedAnchor` bypasses concentration brakes if left unchecked → guard annual unit shares (±3–4 pp) and apply global concentration brake to `RetainedAnchor` if a hot genre balloons.
- **Ratification feedback loop:** anchored off-identity singles accelerate `ArtistEvolutionService` ratifications → preserve existing 3%/yr conversion budget, 2-year cooldown, and outflow caps; audit ratification counts by trigger.
- **Evolution lock-in:** if anchor lifecycle `L` lags a dying genre, acts freeze in declining lanes → rely on `L`, `flopsSinceHit` decay, and the fashion exemption (`FolkRock`, `Soul`, dance crazes).
- **Double-counted repeat-hit bias:** `act55-combined` already runs `--named-appeal-act-share=0.45`, `--named-appeal-ear-act`, and `--cell-currency-shift=1.5`. Adding `--act-genre-anchor`, `FanExpectation`, and reworked `StationTrackRecord` stacks multiple repeat-hit channels → **re-check `new` T40 share (target ~35–40%) and `ALL ≥2..6` distribution after each phase** so newcomers aren't choked out!
- **Over-smoothing into predictability:** excessive `sonicConsistency` or `sequelTendency` can flatten surprise → keep a nonzero performance variance floor even at maximum consistency and ensure `Experiment`/`Statement`/cross-format outliers still happen organically.
- **RNG reshuffling:** every picker/generation change reshuffles streams → use single-seed runs strictly for mechanism gates, 4-seed runs for outcome claims, and 8-seed runs for Top 10 share claims.
- **Performance & save size:** keep `hitGenreEvidence`, `CollaboratorBond`, and `ProducerProfile` sparse/compact; lazy decay on read (zero unnecessary weekly loops over 20k+ inactive acts).
- **Historical verification gap:** `SimLogs/historical-hot100-1960-64/hot100_weekly.csv` lacks genre tags. Complete the 30-act Billboard R&B/C&W cross-tag check from `SimLogs/hist-hit-act-entries-1960-64.csv` before hard-calibrating the target sequel percentage.
