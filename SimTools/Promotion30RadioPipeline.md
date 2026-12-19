# Promotion 30 — Radio targeting, local sales standing, and programmer ear

**Combo A is available as the opt-in `-ComboA` experimental preset in `RunPromotion30.ps1`.** Live defaults in `SimulationArguments.cs` and archived `p30–p35` benchmarks remain unchanged and byte-identical when flags are omitted.

## Three bottlenecks diagnosed

1. **Visit targeting concentration (`45/47` `FullService`, `42/47` `-00`):**
   [PromotionVisits.cs](../Systems/Radio/PromotionVisits.cs) picked destinations with `OrderByDescending(recent).ThenByDescending(fit).ThenBy(stationId, StringComparer.Ordinal)`. In the six-world `p35` archive (`3,190` moved visits), `FullService` saturated `FormatMatch` (`1.0` across four segments simultaneously), `94.6%` of visits tied at top `fit`, and alphabetical tie-breaking routed `92.0%` of visits to `-00` — causing `25.7%` of eligible visits at `-00` to collide with 2–4 rival rep visits competing for the same two Light slots (`13.05%` eligible win rate vs `17.3–39.3%` elsewhere).
2. **Local sales standing cliff:**
   Under `--station-regional-support=standing` (`rank-scale=25`, `rank-noise=0.5`), [StationRegionalSupport.cs](../Systems/Radio/StationRegionalSupport.cs) pinned `standing` to its `0.02` floor at perceived rank `98.8` (`34/51` extensions and `50/76` reviews sat on the exact floor). With the autonomy exponent `1 + (1 − autonomy) × 2`, rank `#100` (~500 local copies/week) received the same `0.0062` (`FullService`) or `0.0004` (`Top40`) factor as rank `#971`. Eventual Top 40 hits among extensions had a median score of `7.13%` of regular-rotation cutoff (`5.26%` across all 51 extensions).
3. **Disconnected, dead-code programmer ear:**
   Audition ([FitPickScore](../Systems/Radio/StationNetwork.Playlist.cs)) read `EarLog + 0.5 × N(0,1)` (already capped at `AudibleShare = 0.40` in [NamedAppeal.cs](../Systems/NamedAppeal.cs)), ignored `dj.taste`, and then discarded that conviction at regular rotation (`Spearman(ear, judgment) = -0.019`; among `eligible_LOST`, `Spearman(bid, pressingBookSold) = 0.039`). Meanwhile `Deejay.genreAffinity` ([Deejay.cs](../Systems/Radio/Deejay.cs)) was never populated anywhere in `Systems/` or `Data/`, so `GenreAffinity()` always returned `1.0f`. *(Note: as a coarse pass/fail gate at audition, `EarLog` still separated hits from misses — `eligible_LOST` reached `21.18%` Top 40 vs `6.69%` for ear-rejected visits — though it missed `60.3%` of eventual Top 40s in the visited set.)*

## Independent opt-in flags added

- `--promotion30-visit-targeting=alpha|tie|recent|fit-reach` ([PromotionVisits.cs](../Systems/Radio/PromotionVisits.cs)) — keyed `BandLife.Unit` draw, zero live RNG stream impact; `alpha` verified byte-identical to `p33-live-requests-5101` across all 7 archived outputs.
- `--station-regional-support-standing-mode=exp|power|volume-sqrt` and `rank-noise=0` support ([StationRegionalSupport.cs](../Systems/Radio/StationRegionalSupport.cs)) — `volume-sqrt` scales by `sqrt(perceivedLocalUnits / regionLeaderUnits)` so `Top40` (`exp = 2.0`) scales linearly with actual local copies sold and `FullService` (`exp = 1.3`) scales as `share^0.65`.
- `--station-ear-taste` ([StationPicks.cs](../Systems/Radio/StationPicks.cs)) — scales audition `FitNoise` by `clamp(2 × (1 − dj.taste), 0.15, 1.8)`.
- `--station-ear-carry` ([StationPicks.cs](../Systems/Radio/StationPicks.cs), [StationNetwork.Playlist.cs](../Systems/Radio/StationNetwork.Playlist.cs)) — carries bounded `[0.5×, 2.0×]` audition conviction (`heard − logBar`, deterministically recomputed) into `Candidacy`, scaled by `autonomy`, decaying with a 4-week half-life.
- `--station-dj-genre-affinity` ([StationNetwork.cs](../Systems/Radio/StationNetwork.cs)) — deterministically populates `Deejay.genreAffinity` (SD `0.15`, clamped `[0.70, 1.35]`, matching the Rolodex `0.85`/`1.15` thresholds) and applies `ln(affinity)` in `FitPickScore`.

Unit tests in [SingleCommercialFitShapeChecks.cs](SingleCommercialFitShapeChecks.cs) passed (`148` checks); `dotnet build "Label Man.sln" --no-restore` passed with `0` errors.

## Screening progression (seed `5101`, 52 weeks)

| Arm | Rep wins | Grad (rev / fu) | Med. frac (ext / fu) | World trial grad % (`grads`) | **Grad Top 40 %** | Pretax (\$M) |
|---|---:|---:|---:|---:|---:|---:|
| `old` (`alpha+exp25`, `p36a`) | 9 | 0 / 1 | `0.043` / `0.087` | 6.91% (`463`) | 31.4% | \$72.13 |
| `F1` (`recent`, `p36r`) | 22 | 1 / 0 | `0.049` / `0.119` | 6.95% (`464`) | 33.8% | \$75.01 |
| `F1+F2` (`power`, `p37p`) | 13 | 0 / 0 | `0.308` / `0.442` | 7.49% (`499`) | 34.5% | \$74.43 |
| `F1+F2` (`volume-sqrt`, `p37v`) | 12 | 1 / 0 | `0.139` / `0.116` | 6.94% (`465`) | — | \$72.21 |
| `F1+F3a` (`EarTaste`, `p38t`) | 16 | 0 / 1 | `0.045` / `0.063` | 7.47% (`501`) | 38.4% | \$72.96 |
| `F1+F3b` (`EarCarry`, `p38c`) | 11 | 1 / 0 | `0.076` / `0.079` | 8.50% (`560`) | 34.7% | \$73.81 |
| `F1+F3c` (`GenreAff`, `p38g`) | 17 | 1 / 2 | `0.390` / `0.699` | 6.35% (`422`) | 39.6% | \$73.34 |
| `F1+power+all ear` (`p38all`) | 30 | 4 / 0 | `0.586` / `0.586` | 11.05% (`731`) | **25.3%** | \$73.34 |

Combining `power` with full `EarCarry` over-graduated marginal records (`Grad Top 40%` fell to `25.3%`). Replacing `power` with `volume-sqrt` (**Combo A**) resolved this in a 2-seed 52-week check (`5101`, `5202`): Combo A averaged `665` graduations (`10.13%`) with **`35.65%`** Top 40 precision vs Control's `447` (`6.73%`) and `33.75%`, beating Combo B (`power`, no `EarCarry`: `521.5` grads, `31.95%` precision) on both seeds.

## Three-seed 105-week confirmation (`5101`, `5202`, `5303`: `p40a` vs `p40c`)

| Metric (3-seed mean, 105 weeks) | Control (`p40c`) | Combo A (`p40a`) | Delta |
|---|---:|---:|---:|
| Distinct stations visited | 39.67 | **69.33** | `+29.67` |
| `-00` flagship share | 91.50% | **12.87%** | `−78.63 pp` |
| Multi-label eligible collisions | 23.47% | **4.30%** | `−19.17 pp` |
| Rep-visit wins (`eligWin %`) | 23.00 (13.33%) | **29.67 (18.41%)** | `+6.67` (`+5.08 pp`) |
| Direct rep graduations (rev / fu) | 1.33 / 2.00 | **4.67 / 2.00** | `+3.33 / 0.00` |
| Median cutoff fraction (ext / fu) | `0.05 / 0.09` | **`0.17 / 0.26`** | `+0.12 / +0.18` |
| Worldwide trial graduations (`%`) | 832.33 (`6.10%`) | **1,248.67 (`9.17%`)** | `+416.33 (+3.07 pp)` |
| Graduated Top 40 hit rate | 36.73% | **36.70%** | `−0.03 pp` |
| Trial Top 40 hit rate | 9.30% | 8.97% | `−0.33 pp` |
| Unique `#11–40` / Top 10 entries | 364.0 / 223.0 | 348.0 / 220.7 | `−16.0 / −2.3` |
| Mean Top 40 weeks per hit | 7.23 | **7.46** | `+0.23` |
| In-window acts with `≥3` / `≥5` / `≥6` Top 40s | 45.67 / 10.33 / 3.33 | 38.33 / 7.00 / 1.33 | `−7.33 / −3.33 / −2.00` |
| Major Top 40 / Top 10 share | 21.37% / 24.50% | 17.53% / 19.17% | `−3.83 / −5.33 pp` |
| Industry pretax (\$M) | \$161.76M | **\$163.77M** | `+$2.02M` *(up all 3 seeds)* |
| Chart units (M) / write-offs (\$M) | 194.01M / \$3.50M | **195.60M / \$3.48M** | `+1.59M / −$0.02M` |

**Pooled 3-seed pretax by tier (\$M):** Major `279.57 → 276.24` (`−1.2%`), Independent `93.68 → 97.53`, MidTier `52.72 → 53.21`, Boutique `35.16 → 37.46`, Small `23.67 → 26.49`.

**Caveat before flipping global defaults:** Every core bottleneck fixed cleanly with zero precision loss across `+50%` more graduated records and higher industry pretax on all three seeds. The tradeoff is a real second-year tilt toward non-Major acts (`Major` Top 40 `−3.8 pp`, Top 10 `−5.3 pp`) and fewer in-window repeat-hit acts (`≥3` Top 40s `45.7 → 38.3`, `≥6` Top 40s `10 → 4` pooled). Combo A is therefore promoted as the opt-in `-ComboA` preset in `RunPromotion30.ps1` rather than modifying `SimulationArguments.cs`.

## Diagnosis and fix of the Year-2 Major caveat (`--release-forecast-capped-campaign`)

Tracing the Year-2 Major drop inside `PrepareSlateMasterCore` (`CompetitorManager.ReleaseProgramme.cs`) showed that cash (`0` label-weeks under `$20k`), `material-search`, and `ReviewProgrammeProject` were **not** the blocker. The stall came from `PassesReleaseProfitGate`:

- **7× phantom marketing cost in `DecideRelease`:** `ReleaseAllInEconomics.ExpectedCampaign` read uncapped `GetReleaseMarketingBudget(artist, "release-forecast")` (Major Y2 median **`$2,188–$2,242`**) instead of the `ProgrammePromotionPool`-clamped launch budget (actual `release-campaign-costs` seed `5101` median **`$325`**, `p90 = $419`). Non-Majors saw only `1.7×` (`$142` vs `$83`) and failed `<0.5%` of the time.
- **Absorbing Year-2 lock-out:** With ~$1,900 of phantom cost subtracted before `selectedProfit > 0`, Majors depended on non-negative `OrphanSingle` memory residuals. Under Combo A, individual label-seed Y1 residuals tipped negative (e.g. seed `5101`: `RCA Victor` `−0.158 → −0.347`, Y2 fail `8% → 92%`; `Capitol` `−0.344 → −0.633`, `14% → 73%`; `Mercury` `+0.122 → −0.306`, `0% → 60%`), pushing Major Y2 gate refusals from `31.7%` → `63.3%` and cutting Major Y2 standalone `OrphanSingle` releases **`−20.5%`** (`1,503 → 1,195`).
- **Opt-in fix:** `--release-forecast-capped-campaign` (`-CappedCampaignForecast` in `RunPromotion30.ps1`) clamps `DecideRelease`'s `expectedMarketing` via `ReleaseAllInEconomics.CapForecastCampaign` to `ReservedMarketing` (if already reserved) or `min(available, poolShare) × statusFactor`.

| Metric (3-seed `5101, 5202, 5303`, 105 weeks) | Control (`p40c`) | Combo A (`p40a`) | **Combo A + Capped (`p41a`)** | `p41a` vs `p40c` |
|---|---:|---:|---:|---:|
| Major `OrphanSingle` gate fail (Y1 / Y2) | 81.4% / 31.7% | 82.0% / 63.3% | **35.3% / 20.2%** | `−46.1 / −11.5 pp` |
| Major Y2 `medCamp` in gate | `$2,242` | `$2,188` | **`$293`** | matches actual `$325` |
| Major single releases (Y1 / Y2) | `981` / `1,640` | `986` / `1,334` | **`1,498` / `1,657`** | `+517 / +17` |
| All-window Major T40 / T10 share | `21.35% / 24.36%` | `17.53% / 19.18%` | **`22.06% / 24.23%`** | `+0.71 / −0.13 pp` |
| Y2 Major T40 / T10 share | `25.03% / 29.14%` | `17.59% / 20.00%` | **`22.32% / 26.38%`** | `−2.71 / −2.76 pp` |
| Acts with `≥2` / `≥3` / `≥6` T40s (pooled) | `323 / 137 / 10` | `341 / 115 / 4` | **`351 / 128 / 10`** | `+28 / −9 / 0` |
| `2 → 3` within 26 wk (`wk ≤ 79`) | `82/247` (`33.2%`) | `57/250` (`22.8%`) | **`80/255` (`31.4%`)** | `−1.8 pp` |
| Y2 `2+`-prior `#11–40` / T10 (13 wk) | `82 / 63` (of 444) | `77 / 51` (of 453) | `71 / 60` (of 455) | `−11 / −3` |
| Mean T40 wks (`2+`-prior `#11–40`) | `4.99` | `5.43` | **`5.24`** | `+0.25 wks` |
| Distinct stations / `-00` share | `39.7 / 91.5%` | `69.3 / 12.9%` | **`70.0 / 11.8%`** | `+30.3 / −79.7 pp` |
| Rep-visit wins (`eligWin %`) | `23.0` (`13.3%`) | `29.7` (`18.4%`) | **`28.3` (`18.2%`)** | `+5.3` (`+4.8 pp`) |
| Unique trial grads/seed (`%`, `gatekeeper-seats`) | `1,782` (`15.29%`) | `2,170` (`18.26%`) | **`2,068` (`17.44%`)** | `+286` (`+2.15 pp`) |
| Unique grad T40 rate (`gatekeeper-seats`) | `62.51%` | `60.37%` | `58.78%` | `−3.73 pp` |
| Industry pretax mean/seed (`$M`) | `$161.75M` | `$163.77M` | **`$161.81M`** | `+$0.06M` |

**Pooled 3-seed pretax by tier (`$M`), `p40c → p41a`:** Major `279.57 → 280.23`, Independent `94.12 → 95.53`, MidTier `52.72 → 50.66`, Boutique `35.16 → 32.34`, Small `23.70 → 26.66`. Note: `p41a` lowers Y1 Major gate refusals (`81.4% → 35.3%`), letting `+517` more Y1 Major singles enter the funnel, which slightly trims `gatekeeper-seats` graduation precision (`62.51% → 58.78%`) and returns industry pretax to parity with `p40c`.

## Excess realization (`p42r`, new experimental reference) vs uncapped whole-slate visits (`p42w`)

Inspecting `format-memory-revisions.csv.gz` showed why `normalizedResidual` reads strongly negative even when portfolios beat forecast (`p41a` Major `2.35×` actual/expected, `avgRes = −0.348`; Non-Major `1.61×`, `avgRes = −0.540`): the symmetric `±3.0` clamp clips power-law upside hits (e.g. `Mercury` `5101` `gen_3811`: `$639` expected vs `$175,867` actual, clamped to `+3.000`). While `OrphanSingle` already uses `SingleForecastRealization` (`--single-forecast-realization=12` in `SimulationArguments.cs`), its `Shrunk` formula had a cliff at `expected ≤ 0` (`Mercury` `5101` `p40a`: `wk=52` `3.00` → `wk=75` `1.00` when `E` dipped to `−$4,804` despite `A = +$232,522` → `wk=100` `3.00`).

Two separate opt-in flags were added and tested on top of `p41a` (3 seeds `5101, 5202, 5303`, 105 weeks):

- `--single-forecast-realization-excess` (`-SingleForecastExcess`, `SingleForecastRealization.cs`): smooth scale-normalized excess ratio `1 + (realized − expected) / (scaleSum + K × meanScale)` bounded `[0, 3.0]`, eliminating the `E ≤ 0` cliff and vanishing pseudo-mass.
- `--promotion30-visits-whole-slate` (`-VisitsWholeSlate`, `PromotionVisits.cs`): extended visit eligibility to ages `4–12` (including `knownActRadioPush ≥ 0` and **post-expiry** `paid != null` singles) with a decayed Top-40 act prior (`1.5× → 1.0×` past 52 weeks).

| Metric (3-seed mean/pooled, 105 wk) | `p41a` (baseline) | **`p42r` (`+ Excess`, ref)** | `p42w` (`+ WholeSlate`) |
|---|---:|---:|---:|
| Major gate fail (Y1 / Y2) | 35.3% / 20.2% | 32.6% / 39.7% | 31.6% / 17.8% |
| Major releases (Y1 / Y2) | `1,498 / 1,657` | `1,475 / 1,556` | `1,553 / 1,735` |
| All-win Major T40 / T10 share | `22.06% / 24.23%` | `21.25% / 21.55%` | `23.98% / 26.58%` |
| Mean T40 wks / hit | `7.23` | **`7.34`** | `7.39` |
| `≥2` / `≥3` / `≥4` T40 acts (pooled) | `351 / 128 / 60` | `325 /` **`151 / 67`** | `324 / 111 / 48` |
| `≥5` / `≥6` T40 acts (pooled) | `23 / 10` `[4,1,5]` | `20 / 7` `[2,2,3]` | `25 /` **`12`** `[3,6,3]` |
| `2 → 3` in 26 wk (`wk ≤ 79`) | `80/255` (`31.4%`) | **`93/259` (`35.9%`)** | `59/246` (`24.0%`) |
| — Major / Non-Major `2 → 3` | `30.1% / 31.9%` | **`39.7% / 34.7%`** | `21.8% / 25.2%` |
| Y2 `2+`-prior `#11–40` / T10 (13 wk) | `71 / 60` (455) | **`90`** `/ 57` (505) | `62 / 50` (434) |
| Visits/seed: moves (`distSt`, `-00%`) | `1,177` (`70.0`, `11.8%`) | `1,168` (`69.0`, `12.5%`) | **`6,249`** (`74.0`, `12.3%`) |
| Rep wins (`eligWin %`) / `revGrads` | `28.3` (`18.1%`) / `1.7` | **`31.0` (`19.3%`) / `4.0`** | `171.3` (`17.6%`) / `25.0` |
| Gatekeeper grads/seed (`%`) / T40% | `2,068` (`17.4%`) / `58.8%` | `2,102` (`17.8%`) / `59.5%` | `2,112` (`17.8%`) / `59.8%` |
| Industry pretax mean/seed (`$M`) | `$161.81M` | `$160.91M` | `$160.87M` |

**Pooled 3-seed pretax by tier (`$M`):** `p42r`: Major `278.96`, Independent `96.97`, MidTier `50.13`, Boutique `32.75`, Small `23.90`; `p42w`: Major `281.06`, Independent `91.38`, MidTier `54.73`, Boutique `31.67`, Small `23.77`.

**Decision:** **`p42r`** (`-ComboA -CappedCampaignForecast -SingleForecastExcess`) is the new experimental reference: `2 → 3` improved on all three seeds (`+4.5 pp`), `≥3`/`≥4` acts and Y2 `2+`-prior `#11–40` peaks all hit series highs, and rep precision improved. Do **not** adopt `p42w` as written: dropping `r.currentLabelPush > 0` turned post-expiry singles into `5.3×` more free weekly rep pitches (`1,177 → 6,249`), lifting Major/6-hit concentration while displacing middle-band follow-ups (`2 → 3` fell `31.4% → 24.0%` on all 3 seeds). Future whole-slate tests must stay budget-neutral and isolate `actPrior` from `ages 4–12`.

## Isolated `actPrior` (`p43p`) and once-per-record best-week (`p43b`) follow-ups

Two opt-in flags were added in [PromotionVisits.cs](../Systems/Radio/PromotionVisits.cs) (plus `ChartAuditRunner.Promotion30.cs` and `RunPromotion30.ps1`) to separate the two halves of `p42w` on top of `p42r` (3 seeds `5101, 5202, 5303`, 105 weeks):

- `--promotion30-visit-act-prior` (`-VisitActPrior`, **`p43p`**): applies `ActPriorMultiplier` (`1.5× → 1.0×` over 52 weeks since last Top 40) inside the existing age-4, `currentLabelPush > 0` visit rule.
- `--promotion30-visits-best-week` (`-VisitsBestWeek`, **`p43b`**): allows at most one visit per record across ages `4–12` (including `knownActRadioPush >= 0` and post-expiry `paid != null` singles), without `actPrior`.

*(Apples-to-apples RFC-4180 quote-safe CSV analysis of `p42r`, `p43p`, and `p43b` from `SimLogs/*-live-requests-{5101,5202,5303}-*.csv.gz`; career metrics match the `p41a/p42r/p42w` table above identically: `currentPosition ∈ [1, 100]`, `firstT40`-anchored `2 → 3` within 26 weeks for `firstT40 ≤ 79`, and `initialTier` from `label-directory.csv.gz`.)*

| Metric (3-seed mean/pooled, 105 wk) | **`p42r` (ref)** | `p43p` (`+ ActPrior`) | `p43b` (`+ BestWeek`) |
|---|---:|---:|---:|
| Major gate fail (Y1 / Y2) | 32.6% / 39.7% | 32.6% / 39.7% | 35.7% / 38.9% |
| Major single releases (Y1 / Y2) | `1,475 / 1,556` | `1,475 / 1,556` | `1,484 / 1,565` |
| All-win Major T40 / T10 share | `21.25% / 21.55%` | `21.25% / 21.55%` | `22.05% / 22.37%` |
| Mean T40 wks / hit | `7.34` | `7.34` | `7.40` |
| `≥2 / ≥3 / ≥4 / ≥5 / ≥6` T40 acts (all-win) | `325 / 151 / 67 / 20 / 7` `[2,2,3]` | `325 / 151 / 67 / 20 / 7` `[2,2,3]` | `342 / 133 / 54 / 20 / 9` `[2,4,3]` |
| `≥2 / ≥3 / ≥4 / ≥5 / ≥6` T40 acts (`lw ≥ 1`) | `294 / 133 / 56 / 16 / 5` `[1,1,3]` | `294 / 133 / 56 / 16 / 5` `[1,1,3]` | `302 / 111 / 40 / 15 / 8` `[2,3,3]` |
| `2 → 3` in 26 wk (`firstT40 ≤ 79`, all-win) | **`93/259` (`35.9%`)** | **`93/259` (`35.9%`)** | `65/261` (`24.9%`) |
| — per seed (`5101 / 5202 / 5303`) | `32.6% / 40.8% / 35.1%` | `32.6% / 40.8% / 35.1%` | `26.5% / 23.6% / 24.7%` |
| — Major / Non-Major `2 → 3` (all-win) | `39.7% / 34.7%` | `39.7% / 34.7%` | `29.9% / 23.2%` |
| `2 → 3` in 26 wk (`lw ≥ 1`) | **`82/225` (`36.4%`)** | **`82/225` (`36.4%`)** | `55/217` (`25.3%`) |
| Y2 `2+`-prior `#11–40` / T10 (13 wk) | `109 / 69` (668) | `109 / 69` (668) | `97 / 72` (655) |
| Visits/seed: moves (`distSt`, `-00%`) | `1,167.7` (`69.0`, `12.5%`) | `1,168.0` (`69.0`, `12.5%`) | `2,020.7` (`71.3`, `12.4%`) |
| Capacity passes/seed (`p30-visits` `outcome=capacity`) | `64.7` (`66 / 67 / 61`) | `64.7` (`66 / 67 / 61`) | `378.0` (`424 / 316 / 394`) |
| Rep wins/seed (`eligWin %`) / `revGrads` | `31.0` (`19.0%`) / `4.0` | `31.0` (`19.0%`) / `4.0` | **`68.0` (`21.4%`) / `10.7`** |
| Gatekeeper pairs grads/seed (`%`) / T40% | `2,102.3` (`17.8%`) / `59.5%` | `2,102.3` (`17.8%`) / `59.5%` | `2,160.3` (`18.3%`) / `58.7%` |
| Industry pretax mean/seed (`$M`) | `$160.91M` | `$160.91M` | `$160.28M` |

**Pooled 3-seed pretax by tier (`$M`, `initialTier`):** `p42r` and `p43p`: Major `278.96`, Independent `96.97`, MidTier `50.13`, Boutique `32.75`, Small `23.90`; `p43b`: Major `274.39`, Independent `96.33`, MidTier `53.74`, Boutique `33.12`, Small `21.90`.

**Diagnosis & decision:**

- **`p43p` is a no-op under age-4-only competition:** only `64.7` `capacity` passes/seed occur when visits are restricted to `weeksSinceRelease == 4` and `currentLabelPush > 0`. `actPrior` swapped literally **one** winner across all three seeds (`5101`: `0`, `5202`: `1` swap at wk 8 `label_0004` `gen_1449` → `gen_932`, `5303`: `0`), leaving every chart, career, and pretax metric unchanged.
- **`p43b` still reproduces the `p42w` displacement signature:** capping each record to a single visit across ages `4–12` still widened the eligible pool (`moves` `1.73×`, `capacity` passes `5.8×`) and raised rep wins (`31.0 → 68.0`, `eligWin 19.0% → 21.4%`) and `revGrads` (`4.0 → 10.7`), yet dropped `2 → 3` on **all three seeds** (`35.9% → 24.9%` all-win; `36.4% → 25.3%` `lw ≥ 1`), `≥3` (`151 → 133`), and `Non-Major 2 → 3` (`34.7% → 23.2%`).
- **Keep `p42r` as the experimental reference.** Neither `p43p` nor `p43b` improves career depth; the remaining `2 → 3` / `≥6` gap is no longer a rep-visit timing question. Next levers to inspect from `Promotion30.md`: `±3.0`-clamped `normalizedResidual` on LP/promo lanes, Stage 5 (`Declining` renewal eligibility, term-scoped hit credit, opportunity review before drops/penalties), and station track-record / `actMemory` / credibility.

## Stage 5 `Declining` renewal fix + LP/promo excess realization (`p44rl`)

Two independent opt-in flags were implemented and screened bundled on top of `p42r` (3 seeds `5101, 5202, 5303`, 105 weeks):

- `--renewal-declining-fix` (`-RenewalDecliningFix`, [RenewalEligibilityFix.cs](../Systems/RenewalEligibilityFix.cs), [RosterManager.cs](../Systems/RosterManager.cs), [AILabel.cs](../Data/AILabel.cs)): rejects terminal/inactive acts first, uses explicit `Star`/`Superstar` membership in `ShouldResignArtist` and `GetMinimumReleaseCooldown` (fixing the `careerState >= CareerState.Star` shortcut that auto-renewed `106/106` `Declining` acts in `p42r`), and preserves separate earned-retention (`HitActCadence.ShouldRenew`) and affordability checks. **Adopted permanently** in `SimulationArguments.cs` (`stature-fanbase-v1`; opt-out `--no-renewal-declining-fix`).
- `--lp-promo-forecast-excess` (`-LpPromoForecastExcess`, [SingleForecastRealization.cs](../Systems/SingleForecastRealization.cs), [CompetitorManager.cs](../Systems/CompetitorManager.cs)): extends scale-normalized `ShrunkExcess` (`allInEconomics` and `careerBand` filtered, `K = 12`) to `AlbumComponent`, `StandaloneAlbum`, `PromoSingle`, and `AlbumWithPromo` (label + pooled). Kept **opt-in**.

| Metric (3-seed mean/pooled, 105 wk) | **`p42r` (ref)** | **`p44rl`** | Delta |
|---|---:|---:|---:|
| `Declining` zero-hit renewals (excl. bidder) | `25 / 31` (`0` `not-wanted`) | **`0 / 33`** (`33` `not-wanted`) | bug fixed |
| Major `OrphanSingle` gate fail (Y1 / Y2) | `32.6% / 39.7%` | `35.4% / 35.6%` | `+2.8 / −4.1 pp` |
| Major `AlbumStandalone` gate fail (Y1 / Y2) | `46.0% / 23.9%` | `46.6% / 26.0%` | `+0.6 / +2.1 pp` |
| Non-Major `AlbumStandalone` fail (Y1 / Y2) | `37.7% / 32.4%` | `37.3% / 32.6%` | `−0.4 / +0.2 pp` |
| Major single releases (Y1 / Y2) | `1,475 / 1,556` | `1,491 / 1,645` | `+16 / +89` |
| Total album projects (pooled) | `17,315` | `17,359` | `+44` |
| All-win Major T40 / T10 share | `21.25% / 21.55%` | **`23.42% / 25.11%`** | `+2.17 / +3.56 pp` |
| Mean T40 wks / hit | `7.34` | `7.29` | `−0.05` |
| `≥2 / ≥3 / ≥4 / ≥5 / ≥6` T40 acts (all-win) | `325 / 151 / 67 / 20 / 7` `[2,2,3]` | **`352`** `/ 130 / 62 /` **`26 / 12`** `[4,4,4]` | `+27 / −21 / −5 / +6 / +5` |
| `≥2 / ≥3 / ≥4 / ≥5 / ≥6` T40 acts (`lw ≥ 1`) | `294 / 133 / 56 / 16 / 5` `[1,1,3]` | **`317`** `/ 115 / 49 /` **`21 / 9`** `[4,2,3]` | `+23 / −18 / −7 / +5 / +4` |
| `2 → 3` in 26 wk (all-win) | **`93/259` (`35.9%`)** | `73/250` (`29.2%`) | `−6.7 pp` |
| — per seed (`5101 / 5202 / 5303`) | `32.6% / 40.8% / 35.1%` | `28.9% / 37.3% / 22.8%` | down all 3 seeds |
| — Major / Non-Major `2 → 3` | `39.7% / 34.7%` | `30.4% / 28.7%` | `−9.3 / −6.0 pp` |
| `2 → 3` in 26 wk (`lw ≥ 1`) | **`82/225` (`36.4%`)** | `67/216` (`31.0%`) | `−5.4 pp` |
| Y2 `2+`-prior `#11–40` / T10 (13 wk) | `109 / 69` (668) | `105 / 68` (642) | `−4 / −1` |
| Visits/seed: moves (`distSt`, `-00%`, `cap`) | `1,167.7` (`69.0`, `12.5%`, `64.7`) | `1,173.0` (`68.3`, `12.5%`, `71.3`) | `+5.3` moves |
| Rep wins/seed (`eligWin %`) / `revGrads` | `31.0` (`19.0%`) / `4.0` | `29.3` (`18.2%`) / `2.0` | `−1.7 / −2.0` |
| GK pairs grads/seed (`%`) / T40% | `2,102.3` (`17.8%`) / `59.5%` | `2,109.7` (`17.8%`) / `58.0%` | `+7.4 / −1.5 pp` |
| Chart units/seed / write-offs | `192.85M / $3.44M` | `193.38M / $3.46M` | `+$0.53M / +$0.02M` |
| Industry pretax mean/seed (`$M`) | `$160.91M` | `$160.59M` | `−$0.32M` |

**Pooled 3-seed pretax by tier (`$M`, `initialTier`):** `p44rl`: Major `279.80`, Independent `92.72`, MidTier `52.67`, Boutique `32.54`, Small `24.06`.

**Diagnosis & decision:**

- **`--renewal-declining-fix` works cleanly and is now permanent in `SimulationArguments.cs`:** it eliminated all `25/31` hitless-term `Declining` renewals (`0/33` now; `33` `not-wanted`, split `0:1, 1:16, 2+:16` by lifetime Top 40s) while keeping all `65` earned-retention renewals. Zero `p44rl` `2 → 3` misses had a `Declining` non-renewal inside their 26-week window, so it did **not** cause the `2 → 3` drop.
- **`--lp-promo-forecast-excess` stays opt-in (keep `p42r` as reference):** it drove a major upper-tail jump (**`≥6 = 12 [4,4,4]` vs `7 [2,2,3]`**, `+71%` and up on every seed; `≥5` `20 → 26`; Major T40 `+2.17 pp` / T10 `+3.56 pp`), **but** cut `2 → 3` on all three seeds (`35.9% → 29.2%` all-win; `36.4% → 31.0%` `lw ≥ 1`). That tradeoff is why `p42r` stays the reference while we trace the `2 → 3` follow-up bottleneck.

## In-flight single drop guard (`p45dg`) and stalled `#41–100` follow-up audit

Tracing the `p42r` `2 → 3` misses (`166` acts, RFC-4180 quote-safe CSV) uncovered a live Stage 5 bug inside the `15` `zeroSingles` acts: **`5` acts were dropped for `performance-departure` 2–6 weeks *before* their 2nd Top 40 hit landed** (plus `2` band dissolutions). Meanwhile, the bulk of the `2 → 3` gap sits in **already-released follow-ups stalling below `#40`**: `41` peaked `#81–100`, `36` `#61–80`, `28` `#41–60`, `34` uncharted, `12` hit Top 40 after week 26, and `15` had no single.

- `--drop-guard-inflight` (`-DropGuardInFlight`, [InFlightDropGuard.cs](../Systems/InFlightDropGuard.cs), [SimulatedArtist.cs](../Data/SimulatedArtist.cs), [AILabel.cs](../Data/AILabel.cs)): blocks performance drops while another single by the same act is unresolved (`#1–100` or `weeksSinceRelease ≤ 12`). **Adopted permanently** in `SimulationArguments.cs` (`stature-fanbase-v1`; opt-out `--no-drop-guard-inflight`).
- Screened across seeds `5101, 5202, 5303` (105 wk) as `p45dg` (`p42r + --renewal-declining-fix + --drop-guard-inflight`; `--renewal-declining-fix` was picked up automatically from `SimulationArguments.cs`).

| Metric (3-seed mean/pooled, 105 wk) | **`p42r`** | `p44rl` (`ren` + `lp`) | **`p45dg`** (`ren` + `dg`) |
|---|---:|---:|---:|
| `performance-departure` total | `2,921` | `2,861` | **`2,561`** (`−360`) |
| Hit within 12 wk after drop (any / 2nd hit) | `48 / 6` | `35 / 14` | **`2 / 1`** (`−96%`) |
| `Declining` zero-hit renewals (excl. bidder) | `25 / 31` | `0 / 33` | **`0 / 41`** |
| Major `OrphanSingle` fail (Y1 / Y2) | `32.6% / 39.7%` | `35.4% / 35.6%` | `32.3% / 31.6%` |
| Major `AlbumStandalone` fail (Y1 / Y2) | `46.0% / 23.9%` | `46.6% / 26.0%` | `43.7% / 34.9%` |
| Major single releases (Y1 / Y2) | `1,475 / 1,556` | `1,491 / 1,645` | `1,481 / 1,617` |
| All-win Major T40 / T10 share | `21.25% / 21.55%` | `23.42% / 25.11%` | `21.46% / 23.43%` |
| `≥2 / ≥3 / ≥4 / ≥5 / ≥6` T40 acts (all-win) | `325 / 151 / 67 / 20 / 7` `[2,2,3]` | `352 / 130 / 62 / 26 / 12` `[4,4,4]` | `332 / 136 / 59 /` **`26 / 12`** `[2,6,4]` |
| `≥2 / ≥3 / ≥4 / ≥5 / ≥6` T40 acts (`lw ≥ 1`) | `294 / 133 / 56 / 16 / 5` `[1,1,3]` | `317 / 115 / 49 / 21 / 9` `[4,2,3]` | `289 / 116 / 46 /` **`20 / 11`** `[2,5,4]` |
| `2 → 3` in 26 wk (all-win) | **`93/259` (`35.9%`)** | `73/250` (`29.2%`) | `75/258` (`29.1%`) |
| `2 → 3` in 26 wk (`lw ≥ 1`) | **`82/225` (`36.4%`)** | `67/216` (`31.0%`) | `71/212` (`33.5%`) |
| Y2 `2+`-prior `#11–40` / T10 (13 wk) | `109 / 69` (668) | `105 / 68` (642) | `102 /` **`81`** (647) |
| Rep wins/seed (`eligWin %`) / `revGrads` | `31.0` (`19.0%`) / `4.0` | `29.3` (`18.2%`) / `2.0` | **`32.0` (`20.1%`)** / `2.7` |
| Chart units/seed / write-offs | `192.85M / $3.44M` | `193.38M / $3.46M` | `192.71M /` **`$3.39M`** |
| Industry pretax mean/seed (`$M`) | `$160.91M` | `$160.59M` | **`$162.02M`** (`+$1.11M`) |

**Pooled 3-seed pretax by tier (`$M`, `initialTier`):** `p45dg`: Major `274.47`, Independent `97.92`, MidTier `53.54`, Boutique `35.72`, Small `24.41`.

**Cross-run attribution:**

- **`--drop-guard-inflight` cleanly eliminated premature mid-flight drops** (`48 → 2` hits within 12 wk after drop; `6 → 1` second hits; `−360` total `performance-departure` events), doubled `lw ≥ 1` `≥6` acts (`5 → 11`, up on every seed), lifted Y2 `2+`-prior T10 (`69 → 81`), and raised industry pretax to `$162.02M` (`−$0.05M` write-offs).
- **Shared shift comes from `--renewal-declining-fix`, not `--lp-promo-forecast-excess`:** both `p44rl` (`ren + lp`) and `p45dg` (`ren + dg`, no `lp`) reached `≥6 = 12` / `≥5 = 26` and `2 → 3 = 29.1–29.2%`.
- **Next lever built (opt-in):** `--cell-currency-shift=ALPHA` ([CellExposure.cs](../Systems/CellExposure.cs), [SingleCommercialFit.cs](../Systems/SingleCommercialFit.cs), [FanAttachment.cs](../Systems/FanAttachment.cs)) shifts `z` by `ALPHA × currency × continuity` for `knows` and `likes` only (following `StationTrackRecordDesign.md` L1182 instead of pulling toward a fixed `MID = 0.30` plateau share).

## Reproduction

```powershell
# Single-seed parity check vs p33-live-requests-5101
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag p36a -Arm live -Weeks 52 -Seeds 5101 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -VisitTargeting alpha

# Experimental Combo A preset (run one seed per invocation via powershell -File)
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag fresh -Arm live -Weeks 105 -Seeds 5101 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA

# Experimental Combo A + capped campaign forecast (p41a)
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag p41a -Arm live -Weeks 105 -Seeds 5101 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA -CappedCampaignForecast

# Current experimental reference (p42r): Combo A + capped forecast + excess realization
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag p42r -Arm live -Weeks 105 -Seeds 5101 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA -CappedCampaignForecast -SingleForecastExcess
```
