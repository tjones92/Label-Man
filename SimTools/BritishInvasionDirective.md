# British Invasion expansion: design directive

Status: **design directive, 2026-12-26.** Nothing here is built yet, and no simulation was run for it. Supersedes the
scope sketch in [BritishInvasionExpansionHandoff.md](BritishInvasionExpansionHandoff.md) (2026-11-19). Reconciles and
claims the British section of [WorldEventsDirective.md](WorldEventsDirective.md) §4. Code references come from reading
the repository directly. Numbers marked *(proposed)* are starting points to screen, not history.

---

## 1. The idea

From 1964, US singles and LP charts were reshaped by acts from a market this game does not simulate. Previously, the game
faked that arrival with **dated hard keys** — year-gated supply bridges, a fixed 1964 `britishInfluence` cliff, and
pre-shaped genre baselines — so the wave arrived on schedule regardless of what anybody released, licensed, played, or
fought.

This directive replaces those hard keys with a **living, transatlantic import loop**:

> **Britain is an abstract pool of acts, not a second economy. The Invasion hits in every game, because Britain keeps
> pitching credible records until something sticks — never because a calendar flipped or stats crept past 10/10. Its
> timing, leader, shape, and length are emergent, and the player can either help carry it or fight to turn the tide.**

### Core rulings (author, 2026-11-19 & 2026-12-26)

1. **A British pool, not a UK market.** No UK chart, UK retail economy, UK cash ledgers, or UK consumer simulation.
2. **Remove hard keys on British genres.** Replace dated cliffs with state driven by realized US results and import
   activity.
3. **Always hits in every game.** Every full run produces a British Invasion. A run never silently skips Britain — what
   varies is *when* it breaks, *who* leads it, *how big* it gets, and *how long* it lasts.
4. **No unbounded stat escalation.** The guarantee comes from *bounded, escalating import traffic and pitching readiness*,
   never from inflating act quality toward unrealistic 10/10 super-acts.
5. **Master-licensing first, direct signing after breakthrough.** UK acts belong to UK source labels (`Parlophone`,
   `Decca UK`, `Pye`, `EMI`). US labels license masters first; direct US contracts and touring open once the scene breaks.
6. **Help OR Fight — full symmetric play.** Players can be importers/allies (up to a US imprint / output-deal partnership
   with a UK source label) *or* domestic defenders fighting to turn the tide. No forced faction lock-in.
7. **Emergent phenomenon, open to US acts too.** Replace the prototype's fixed `W`, `A`, and 52-week fade with earned
   audience compounding, die-hard first claim, historically sized new-buyer purse growth, and earned fade. Domestic US
   acts are eligible after 1964 so beating the British is a real player goal.
8. **Three-phase rollout.** Phase 1: de-keying + UK pool + transatlantic licensing & imprint deals. Phase 2: emergent
   singles phenomenon + purse growth + domestic eligibility. Phase 3: LP carryover ("one act, one public") + Sunday-night
   TV + event beats + Help/Fight polish.

### Reconciliation with `WorldEventsDirective.md`

`WorldEventsDirective.md` §1 noted that a triggered event *"may never happen in a run"*. For the British Invasion
specifically, ruling #3 supersedes that: **the Invasion arrives in every run**; what may never happen in a given run is a
*Beatles-scale phenomenon*. Three emergent shapes cover every run:

| Shape | What happened | Expected frequency *(proposed)* |
|---|---|---|
| **Phenomenon** | One act breaks everything open (multi-slot Top 5 dominance, massive singles + LP run) | Rare (minority of runs) |
| **Wave without a face** | Several strong UK acts reshape 1964–66 with no single dominant supernova | Common |
| **Foothold** | Imports break through and chart, but domestic competition (or the player) contains and shortens the wave | Common |

---

## 2. Audit: hard keys to remove or replace

Every dated British gate currently in the codebase:

| File | Current hard key | Replacement under this directive |
|---|---|---|
| `Systems/GenreSupplyService.cs` (L65, L93–102, L219, L352–360) | `IsBritishSupplyBridgeActive` hard year-gate (`>= EmergenceYear`); `GetBritishBridgeWeight` jumps `BritishBeat` `.03` → `3.5` (1964) → `2.25` (1965), `BritishPop` `3.5` / `2.25`, `BritishBlues` `.50` / `.75` | Remove the dated cliff. Gate UK-origin supply by the live **British Pool** and `BritishWaveState`; let domestic imitation (`GarageRock`, `FolkRock`, `PopRock`) follow through existing adjacency and momentum |
| `Data/GenreCatalog.cs` (L158, L195, L202, L418, L431, L519–523) | `BritishBeat` (1963–67, `.68` peak at 1964), `BritishPop` (1964–68, `.65`), `BritishBlues` (1964+, `.16→.69`); `ChartSlotBenchmark` (`BritishBeat` 24 in 1964, `BritishPop` 12 in 1965, `BritishBlues` 5 in 1965); `RadioAcceptanceOverrides` (`BritishPop = 0.88`, `BritishBlues = 1.15`) | Separate **latent musical viability** (no hard 1964 step; smooth gentle emergence curve from early 1960s) from **realized US scene appetite** (`BritishWaveState`). Keep `ChartSlotBenchmark` / radio guards from acting as a hard ceiling or artificial crutch for British genres during calibration |
| `Data/Zeitgeist.cs` (L73, L83, L106, L111, L133, L138, L166, L180, L199, L227, L233, L260, L269) | `britishInfluence` jumps `.15` (1962) → `.90` (1964) → `.80/.75/.65/.60`; legacy `genreAcceptance[Genre.BritishInvasion]` jumps `.05` → `.95` | `britishInfluence` becomes a **derived/stateful scalar** read from `BritishWaveState` (with a modest cultural-curiosity lean, not a cliff). Retire legacy `BritishInvasion` jumps once mapped cleanly to canonical genres |
| `Data/MarketRegion.cs` (L493, L516) | `GetYearEvolution`: `Genre.BritishInvasion => year >= 1964 && year <= 1967 ? 0.3f : 0f`; `IsTop40Genre` checks legacy `BritishInvasion` | Replace legacy `BritishInvasion` references with canonical `BritishBeat` / `BritishPop` / `BritishBlues` and drive the bonus from `BritishWaveState` rather than `year >= 1964` |
| `Systems/GenreMarketMomentumService.cs` (L146, L164) | `NudgeZeitgeist` nudges `britishInfluence` from hits; `GetZeitgeistFactor` centers `z.britishInfluence + delta` | Reuse this exact feedback seam as one input to `BritishWaveState`, ensuring player-owned British hits and AI British hits drive the same metric |
| `Systems/AILabelFactory.cs` (L57–65, L150–184) | Four London templates (`Parlophone`, `Decca UK`, `Pye`, `EMI`) generated then dropped under `--defer-british-labels` / `--historical-majors` / `--historical-label-gen` | Repurpose those four identities as **UK Source Labels** owning the abstract British Pool (never operating as US retail labels or competing for US local scenes) |
| `UI/Portraits.cs` (L95–99) | Mop-top hair spread triggers on hard `year >= 1963` / `year >= 1965` | Condition mop-top adoption on `BritishWaveState` crossing the arrival/breakthrough threshold (cosmetic, zero sim RNG impact) |

### Existing systems to reuse (do not reinvent)

- **British source geography & access:** `Systems/SceneSourceService.cs` (`gb_london`, `gb_liverpool`, `gb_manchester`,
  `gb_birmingham`, `gb_glasgow`, `gb_bristol`, `SceneBusinessConnection`, US Major agency portfolios) and
  `Systems/PlayerDesk.SceneSources.cs` (`ArrangeSourceIntroduction` at `$150` / 52 weeks, `ReviewSourceDemos`).
- **Master leasing & passes:** `Systems/AiMasterDeals.cs` (AI ear, bars, advances, leases, quarterly statements,
  reversion) and `Systems/PlayerDesk.MasterDeals.cs` (`MasterDeal`, `MasterDealTerms`, `MasterDealOffer`, `MasterPass`).
- **British act identity:** `Systems/BandLifeService.cs` (L674–676 `IsBritishAct`, draft exemption, bust climate).
- **Network TV awareness:** `Systems/CellExposure.Tv.cs` (`TvAiring` writing per-cell awareness + buzz).
- **Audience & die-hard tiers:** `Systems/FanAttachment.cs` (`DieHardShare`, rung response), `Systems/ArtistFanbase.cs`,
  and `Systems/ChartSimulator.cs` (L720–724 `likeRaw`, `fanRaw`, `priorityRaw`, `anonymousRaw`).
- **Phenomenon harness:** `Systems/SinglesPhenomenon.cs` (share ledger, onset telemetry, `Shares()` weighted ration,
  inertness pattern, `SimTools/score_singles_phenomenon.py`).

---

## 3. Phase 1 — British Pool, `BritishWaveState`, and Transatlantic Licensing

### 3.1 The British Pool

No UK simulation runs. Instead, a compact, deterministic **British Pool** holds Britain's exportable roster and finished
masters across the six cities already defined in `SceneSourceService.cs`, owned by the four UK source label identities
(`Parlophone`, `Decca UK`, `Pye`, `EMI` — keeping their parent/imprint roles accurate: e.g. Parlophone as an EMI pop/beat
imprint, Decca UK, Pye).

Each pool entry carries:
- **Act:** ordinary `SimulatedArtist` generated through existing talent/persona rules, tagged as UK-origin (`basePlaceId`
  in `gb_*`, `IsBritishAct == true`, exempt from the US draft).
- **Source label:** one of the four UK licensors.
- **UK Standing:** abstract export readiness — `HomeFollowing`, `UKCharted`, or `UKNo1` (advances via simple deterministic
  pool ticks, *not* a UK chart simulation).
- **Available master(s):** finished single (and, post-breakthrough, LP) masters ready to license, with their real
  underlying hook/production attributes read through US buyers' noisy ears (never leaking hidden scores).
- **Genre:** `Skiffle` / `RockAndRoll` / `RnB` / `Folk` / `TraditionalPop` early, naturally shifting toward `BritishBeat`,
  `BritishPop`, and `BritishBlues` as the pool refreshes and as US appetite opens.
- **US pass history:** which US labels already passed on this master or act (so a pass has memory and costs the label the
  act, mirroring Capitol/Decca/Vee-Jay/Swan/London Records).

### 3.2 `BritishWaveState` (replaces hard year curves)

A single saved world-state object tracking how the US market receives British imports:

- **`Appetite` (`0..1`):** replaces `Zeitgeist.britishInfluence` cliffs and `GetBritishBridgeWeight`. Starts low in
  1960–62 (small curiosity, occasional novelty/instrumental/pop import). Moves week by week from:
  - **Realized US results** (British chart entries, Top 40/Top 10 share, #1 singles, TV airings, sell-through) push
    `Appetite` up. **Player-licensed British hits feed this identically to AI hits.**
  - **Flops and domestic displacement** pull `Appetite` down via gentle decay when British share falls.
  - **Soft clamps & floor:** `Appetite` cannot collapse permanently to 0 once the pool is actively pitching, nor lock at
    1.0 forever after fatigue sets in.
- **`Stage`:** `PreWave` → `FirstBreak` (first notable US British hit / #1) → `Arrived` (sustained Top 40 share for
  several consecutive weeks) → `Receding` (share falls back and stays down) → `Integrated` (British acts are normal
  competitors, no longer an "Invasion").
- **`PoolPressure` (`0..1`):** see §3.3 below.
- **Counters & history:** first US British #1 (title, act, US label), notable passed masters that later broke, active
  imprint deals, Sunday-night TV appearances, peak British Top 40 share, who led the wave, and who beat it back.

### 3.3 Guaranteeing arrival without unrealistic 10/10 super-acts

The hard design constraint from author ruling #4: **never escalate act stats to force a breakthrough.**

- **Strict quality ceiling:** every act generated in the British Pool uses the **exact same talent, hook, production,
  and song-quality ceilings and variance** as the domestic US talent pool. `PoolPressure` never adds a bonus to an act's
  `hookStrength`, `productionQuality`, charisma, or song score.
- **What `PoolPressure` actually raises** (from 1962 onward, slowly, until `Stage >= FirstBreak`, then decaying to baseline
  once the wave arrives):
  1. **Submission volume / pitch cadence:** more pool acts reach `UKCharted` / `UKNo1` standing and knock on US doors
     (including independents and smaller offices, not only Majors).
  2. **Licensing readiness & discount:** UK source labels lower upfront advance demands and widen trial terms when US
     buyers keep passing, so *someone* takes a swing (historically Vee-Jay/Swan picking up what Capitol passed).
  3. **Second-chance pitching:** a master passed by a Major stays shoppable to indies and the player for a bounded window
     before returning to the shelf.
  4. **Curious US ear (modest, capped):** a small bounded lift on US *radio trial / licensing willingness* for the next
     import — capped low so a weak record still flops on the chart.
- **Net effect:** Because Britain keeps sending *normal, good* records on increasingly accessible terms until one lands in
  an open slot, **every game guarantees a British Invasion**, even if Majors pass early or the player blocks the first wave.
  At the same time, no single imported record is artificially rigged to be a 10/10 monster. Whether the game produces a
  *Foothold*, a *Wave without a face*, or a rare *Phenomenon* depends on real chemistry, timing, promotion, competition,
  and player choices.

### 3.4 Transatlantic licensing and direct US signing

1. **Pre-`Arrived` (Master-licensing first):**
   - US labels cannot sign UK pool acts directly to ordinary domestic contracts yet. They acquire US rights to **masters**
     from UK source labels via `TransatlanticMasterDeal` (built on `MasterDeal` / `AiMasterDeals` terms: advance,
     royalty rate, release deadline, lease term, reversion, optional first-option on the next 1–2 singles).
   - **Standing changes the price and the room:**
     - `HomeFollowing`: cheap gamble; accessible to small indies and the player via `SceneSourceService` intros.
     - `UKCharted`: competitive; MidTier/Major offices pay attention; modest bidding war.
     - `UKNo1`: expensive bidding war; Majors with agency portfolios (`SceneSourceService.EnsureConnections`) get first
       look, unless they pass.
   - **Passes matter:** passing on a UK master records a `MasterPass` tied to the act. Passing frees the master for a
     rival (and lowers the source label's willingness to bring that act back to you first). If a passed master later hits
     the US Top 10, the passer eats the Suit's line and the trade-press sting.
2. **Post-`FirstBreak` / `Arrived` (Direct signing & touring open):**
   - Once `BritishWaveState.Stage >= Arrived` (or an act has personally charted in the US Top 40), unencumbered UK acts
     and newly formed scene acts can enter direct US contract negotiations and US tour routing (still keeping `IsBritishAct`
     identity and US draft exemption).
   - Domestic US imitation (`GarageRock`, `FolkRock`, `PopRock`) ramps through the existing `GenreMarketMomentumService`
     adjacency graph once `Appetite` rises — no hard 1964 domestic garage/folk-rock switch.

---

## 4. Fighting OR Helping the British

Both paths use ordinary desk verbs plus one new partnership contract for the Help side. **No "Support/Resist Invasion"
toggle button**, and no lock-in — a player can license an early British single to buy breathing room while building a
Detroit soul act that eventually knocks Britain off #1.

### 4.1 Help / Importer / Ally path

| Move | Mechanism | Cost / Risk |
|---|---|---|
| **Open a UK pipeline** | Existing `SceneSourceService.ArrangeSourceIntroduction` (`$150`, 52 weeks) + `ReviewSourceDemos` | Cash + desk hours; opens early `HomeFollowing` masters before Majors look |
| **Pre-breakout master gamble** | License a cheap UK master before it climbs to `UKNo1`, release and work it through normal pressing/radio/press verbs | Upfront advance + release deadline; flops still hurt cash and UK trust. Hits raise `BritishWaveState` — *you can trigger the Invasion* |
| **Pick up a Major's pass** | Watch for `MasterPass` fallout when a Major turns down a UK act (historically Vee-Jay/Swan) | Short release window and option disputes when the act breaks big |
| **Broker Sunday-night TV** | Push your licensed/signed UK act for the marquee network variety slot (fires `CellExposure.TvAiring`, see §6) | Competing against domestic stars and rival UK importers; high visibility if they bomb |
| **US Imprint / Output-Deal Partnership** *(new)* | Formal agreement with one of the 4 UK source labels (`Parlophone`, `Decca UK`, `Pye`, `EMI`) once standing/cash allow: first-look access to a slice of their outgoing UK masters, shared promo/advance schedule, and label-branding prestige | **Two-sided risk:** (1) *UK option & reversion risk* — minimum release counts, quarterly recoupment, loss of rights or renegotiation once a single breaks huge (higher-tier US rivals court the UK licensor). (2) *Domestic neglect / credibility* — existing domestic acts and local jocks notice if pressing, budget, and promo tilt heavily toward imports (rapport hit, higher renewal/poaching risk, press jabs) |

### 4.2 Fight / Turn-the-Tide path

| Move | Mechanism | Reward / Effect |
|---|---|---|
| **Take the slots** | Schedule strong domestic singles against known UK landing weeks | Early UK imports fall short of Top 40/Top 10, holding down `Appetite` and shortening the wave |
| **Take the Sunday** | Win the network Sunday-night TV slot with your own US act (or counter-program opposite a British airing) | Captures the national awareness blast (`CellExposure.TvAiring`) for a domestic face instead |
| **Take the song** | Cut an unestablished UK song first with a better domestic act (reusing cover-song rules) | Steals chart momentum before the import clears US distribution |
| **Take the sound** | Develop a loud young US answer (`GarageRock`, `FolkRock`, `Soul`, `SurfRock`, `PopRock`) | Gives teen buyers an authentic domestic alternative; eligible for a **domestic phenomenon** post-1964 |
| **Hold the jocks** | Lean on loyal `RolodexDJ` contacts, local promo, and station trust | Keeps domestic spins ahead of unfamiliar imports when playlists tighten |
| **Outlast & flip** | Survive peak wave pressure until `Receding`, then lead the chart recovery | Holder eats his words at the December sitting; epilogue credits you with turning the tide |

### 4.3 Social memory & December sitting

Neither side imposes an artificial morality meter. Contacts remember concrete facts:
- Passing on a future #1 stays in the Suit's memory and the UK source label's ledger.
- Neglecting a domestic act while pushing imports shows up in that act's contract renewal and local jock rapport.
- The **December 1963 sitting** is conditional: the holder only warns about Britain if the British Pool genuinely holds
  high-standing acts. The *fact* in the warning is true; his conclusion can prove wrong.

---

## 5. Phase 2 — The Emergent Phenomenon (Singles + Purse Expansion)

### 5.1 What the §97 prototype proved — and what changes

`--singles-phenomenon=S` ([SinglesPhenomenon.cs](file:///c:/Project/Label-Man/Systems/SinglesPhenomenon.cs),
`LpGenreAllocationFollowup.md` §97) proved that an *emergent onset* works (it picks the natural leader), while its
*size* was artificial (~80% from fixed ration weight `W = 6`, ~10% from fixed audience multiplier `A = 1.5`, <10% from
chart feedback).

| Keep from prototype | Drop from prototype |
|---|---|
| Smoothed national singles share ledger & onset telemetry | Fixed ration weight `W = 6` |
| `SinglesPhenomenon.Shares()` weighted ration helper | Fixed audience multiplier `A = 1.5` |
| Inertness test pattern (byte-identical below onset) | Fixed 52-week fade clock |
| `SimTools/score_singles_phenomenon.py` & §97 decomposition method | Fresh-world-only restriction (once shipped, state must save/load) |

### 5.2 Earning the explosion from audience state

A phenomenon's scale must be **derived from its live audience**, with no arbitrary flat multiplier:

1. **Compounding recruitment (positive feedback while hot):**
   - When an act achieves simultaneous high chart presence, broadcast reach (radio + `CellExposure.TvAiring`), press buzz,
     and peer talk (`CellExposure`), recruitment into its follower pool compounds nonlinearly — *only* while new records
     keep landing and the audience stays excited.
2. **Die-hard first claim on the purse:**
   - Rather than multiplying an act's ration weight by a fixed `W`, derive clearing priority directly from its **die-hard
     tier** (`FanAttachment.DieHardShare` / `priorityRaw` in `ChartSimulator.cs` L720). Die-hard buyers buy on sight and
     claim their share of the region's purse first; casual buyers remain in the ordinary proportional ration.
   - Multi-single stacking happens naturally: a phenomenon act with two or three strong singles in the market pulls
     die-hard orders on all of them without a hardcoded "Top 5 lock."
3. **New buyers entering the singles purse:**
   - Beatlemania did not purely cannibalize other acts; it brought new young buyers into the market. Part of a
     phenomenon's demand **expands the regional singles purse** rather than only displacing existing titles.
   - **Open historical sizing:** exact US 1963→1964 annual singles unit growth is **not yet sourced** (RIAA public
     annual format tables start in 1973; leads in [BritishInvasionExpansionHandoff.md](BritishInvasionExpansionHandoff.md)
     point to *Billboard* 1964 on worldradiohistory, Jan 1965 *Survey of Current Business*, and *Music Business* 1964).
     Phase 2 must ship behind a parameterized **provisional** cap until that source lands, never silently baked in as
     history.
4. **Earned fade (no fixed clock):**
   - A phenomenon ends when the audience cools: gaps between releases, weaker follow-ups, disappointment, cohort aging,
     and cold loss draw down die-hard share and recruitment momentum until clearing returns naturally to normal rationing.

### 5.3 Eligibility and rarity constraints

- **Era eligibility:** zero phenomenon onset in **1960–62**. A *very, very small* chance is allowed in **late 1963**.
  From **1964 onward**, **any act** — British import *or* domestic US act — can become a phenomenon if it builds the
  audience.
- **Rarity:** score the **distribution**, not the peak. A Beatles-scale run (3–5M single, 3–5 simultaneous Top 5 hits)
  must be reachable but rare — not guaranteed in every game.
- **No UK-only favoritism:** domestic and British acts share the exact same phenomenon equations.

---

## 6. Phase 3 — LP Carryover, Sunday-Night TV, and Event Beats

### 6.1 LP carryover ("one act, one public")

In §97, a phenomenon act's LP topped out around **0.6–0.8M** at chart stores, against *Meet the Beatles!* at **3.65M in
about ten weeks**.

Crucially, per [AlbumFanbaseAndPlayerLpDirective.md](AlbumFanbaseAndPlayerLpDirective.md), **do not invent a second
phenomenon-only LP fan pool.** Instead:
- Wait for / align with the unified act public (`One act, one public`, removing the `format == Single` gate on
  `ArtistFanbase` and retiring the abrupt 50/30/20 3-week cutoff in `MediaFollowerDemand`).
- Let a phenomenon act's massive die-hard & newly recruited singles public convert into LP intent through that shared
  public — weighted realistically by age, album trust, and tracklist quality (a rushed cash-in LP can still disappoint!).
- Verify non-phenomenon LPs stay inside existing calibration bands while phenomenon LPs can reach multi-million runs.

### 6.2 Sunday-night television

A concrete, repeatable **network variety booking** (modeled on Ed Sullivan without requiring a copyrighted name if not
used elsewhere):
- Opens to high-hype acts (British imports or domestic stars).
- Fires `CellExposure.TvAiring` into demographic cells nationwide — the single largest awareness-and-buzz leap available
  outside sustained #1 radio.
- Creates a direct clash point for **Help** (book your import) vs **Fight** (take the slot for your US act or
  counter-program against it).

### 6.3 World event beats (from `WorldEventsDirective.md` §4)

Every beat fires from real sim state and names the real record, act, and label:

| Beat | Trigger | Voice |
|---|---|---|
| "**[Title]** tops the American chart. They're from *where*?" | First US #1 by a British act (`OnRecordHitNumberOne`) | Ear |
| "A small label got **[title]** for next to nothing" | US indie licenses a British master a Major passed on (`MasterPass`) | Suit |
| "**[Act]**'s cover of a British hit" | US act cuts a cover of a pool/imported song (line depends on who charted higher) | Ear or Street |
| "The noise over there" | High-standing pool act (`UKNo1`) has no US release yet | Fixer |
| **Sunday night** | British act (or contesting US act) with real hype books the network variety show | Everyone |
| **The arrival** *(set piece)* | `BritishWaveState.Stage` enters `Arrived` (sustained Top 40 share) | Everyone |
| **The tide goes out** | `Stage` enters `Receding` / `Integrated` | Everyone, naming who did it |

- **Conviction hook:** noticing 2–3 early tells unlocks *"something's coming over the water"* (non-single evidence hook in
  `PlayerDesk.Convictions.cs`).
- **Epilogue:** credits the player's actual role (ignited/rode the wave, ran a UK imprint, fought and broke the wave, or
  missed the boat after passing on a superstar).

---

## 7. Guards, validation, and telemetry

Every phase ships behind an opt-in switch until its checks pass, following repo conventions:

1. **1960–63 baseline guard:** runs before the pool escalates stay compatible with calibrated 1960–63 baselines (and
   phenomenon switches stay byte-identical below onset).
2. **Big-5 family share bands:** re-base for 1962–64 (per §96: Epic, Smash, and Philips matter from 1962) before using
   Big-5 bands to pass/fail Invasion runs.
3. **Anti-weakness & shape distribution check (Phase 1+):** multi-seed decade screen confirming:
   - **100% of seeds** trigger a British Invasion (`Stage >= Arrived`).
   - All three shapes (*Phenomenon*, *Wave without a face*, *Foothold*) occur at healthy frequencies.
   - No seed gets stuck in a dead pool or locked at permanent 1.0 `Appetite`.
4. **Bounded-pool-stat audit (Phase 1):** assert every British Pool act's generated stats fall inside the same ceiling
   distribution as domestic acts across all values of `PoolPressure` (zero hidden stat inflation).
5. **§97 decomposition (Phase 2):** arm vs. control from the same world to onset, proving the phenomenon's share comes
   from compounding audience, die-hard priority, and new-buyer purse expansion — *not* an imposed weight constant.
6. **Health & LP checks (Phases 2–3):** Top 10 turnover, label closures, Big-5 share, and LP sales distributions (both
   ordinary LPs and phenomenon LPs).
7. **Save/load determinism:** `BritishWaveState`, pool entries, pass history, imprint deals, and phenomenon share/onset
   ledgers serialize cleanly and replay identically across save/resume.
8. **Player Help vs. Fight smoke checks:** verify a player can (a) trigger/accelerate the Invasion via licensed UK hits,
   (b) enter and lose/keep a UK imprint partnership, and (c) shorten/defeat a wave and trigger a domestic phenomenon
   post-1964.

---

## 8. Open questions to resolve during implementation

1. **Historical 1963→1964 US singles purse growth:** source an authoritative figure (worldradiohistory *Billboard* 1964,
   Jan 1965 *Survey of Current Business*, or *Music Business* 1964) before finalizing Phase 2's purse-expansion cap.
2. **Imprint / output-deal contract parameters *(provisional)*:** exact standing/cash gate to sign one of the four UK
   source labels, minimum annual releases, royalty split, and trigger threshold for UK licensor poaching/renegotiation.
3. **`Stage` thresholds *(provisional)*:** exact Top 40 share and consecutive-week count that flip `FirstBreak` →
   `Arrived` → `Receding` → `Integrated`.
4. **Controversy / "bigger than Jesus" tie-in:** defer exact mechanics to `WorldEventsDirective.md`'s shared Outcry
   system, keeping this directive focused on the Invasion loop itself.
