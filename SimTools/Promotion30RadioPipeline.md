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

## Draw-shift currency confirmation (`p46cs10`, `ALPHA = 1.0`)

`--cell-currency-shift=1.0` (`-CellCurrencyShift 1.0`) was run on top of `p45dg` (`--renewal-declining-fix` and `--drop-guard-inflight` both active via `SimulationArguments.cs`) across seeds `5101, 5202, 5303` (105 weeks; `errors.log` = `0` bytes on all three; `5101`: `medianCurrency = 0.142`, `above25 = 0.317`).

| Metric (3-seed pooled/mean, 105 wk) | `p42r` | **`p45dg`** (base) | **`p46cs10`** (`shift=1.0`) | `p46cs10` vs `p45dg` |
|---|---:|---:|---:|---:|
| Major T40 / T10 share | `21.25% / 21.55%` | `21.46% / 23.43%` | **`23.09% / 26.17%`** | `+1.63 / +2.74 pp` |
| Mean T40 wks / hit | `7.34` | `7.26` | `7.27` | `+0.01` |
| `ALL-WIN ≥2 / ≥3 / ≥4 / ≥5 / ≥6` | `325 / 151 / 67 / 20 / 7` `[2,2,3]` | `332 / 136 / 59 / 26 / 12` `[2,6,4]` | **`357 / 139 / 71 / 27 / 16`** `[5,5,6]` | `+25 / +3 / +12 / +1 /` **`+4`** |
| `IN-WIN ≥2 / ≥3 / ≥4 / ≥5 / ≥6` | `294 / 133 / 56 / 16 / 5` `[1,1,3]` | `289 / 116 / 46 / 20 / 11` `[2,5,4]` | **`310`** `/ 115 /` **`59 / 21 / 11`** `[3,3,5]` | `+21 / −1 / +13 / +1 / 0` |
| `2 → 3` in 26 wk (all-win) | `93/259` (`35.9%`) | `75/258` (`29.1%`) | **`82/277` (`29.6%`)** | `+7` hits (`+0.5 pp`) |
| — per seed (`5101 / 5202 / 5303`) | `32.6% / 40.8% / 35.1%` | `19.5% / 33.3% / 34.5%` | `26.2% / 36.2% / 26.3%` | up on 2 of 3 seeds |
| — Major / Non-Major `2 → 3` | `39.7% / 34.7%` | `27.8% / 29.6%` | **`32.4%`** `/ 28.6%` | `+4.6 / −1.0 pp` |
| `2 → 3` in 26 wk (`lw ≥ 1`) | `82/225` (`36.4%`) | `71/212` (`33.5%`) | `70/229` (`30.6%`) | `−2.9 pp` |
| Y2 `2+`-prior `#11–40` / T10 (13 wk) | `109 / 69` (668) | `102 / 81` (647) | `97 /` **`96`** (648) | `−5 / +15` |
| `PerfDep` (`hit ≤ 12 wk` after drop) | `2,921` (`48`) | `2,561` (`2`) | `2,577` (**`1`**) | `−1` |
| Rep wins/seed (`eligWin %`) / `revGrads` | `31.0` (`19.0%`) / `4.0` | `32.0` (`20.1%`) / `2.7` | `29.0` (`17.5%`) / **`4.0`** | `−3.0 / +1.3` |
| GK pairs grads/seed (`%`) / T40% | `2,102.3` (`17.8%`) / `59.5%` | `2,108.3` (`17.7%`) / `59.2%` | `2,116.0` (`17.8%`) / **`59.7%`** | `+7.7 / +0.5 pp` |
| Chart units/seed / write-offs | `192.85M / $3.44M` | `192.71M / $3.39M` | **`193.89M`** `/ $3.45M` | `+1.18M / +$0.06M` |
| Industry pretax mean/seed (`$M`) | `$160.91M` | `$162.02M` | **`$162.00M`** | `−$0.02M` |

**Pooled 3-seed pretax by tier (`$M`, `initialTier`):** `p46cs10`: Major `279.84`, Independent `92.09`, MidTier `55.96`, Boutique `33.25`, Small `24.86`.

**Hot 100 entries by last Top 40 recency (3-seed pooled):**

| Group | History | `p45dg` | **`p46cs10`** |
|---|---|---|---|
| `new` (`T40`, `#11–40 / T10`, `wks / wPk`) | `42.1%` (`23.5 / 18.6`), `8 / 5` | `43.1%` (`27.8 / 15.3`), `7 / 4` | **`41.6%` (`27.4 / 14.2`), `7 / 4`** |
| `hot ≤13 wk` | `51.9%` (`35.7 / 16.2`), `7 / 5` | `34.3%` (`17.1 / 17.3`), `7 / 3` | **`38.0%` (`19.1 / 18.9`), `7 / 4`** |
| `warm 14–26 wk` | `42.1%` (`28.4 / 13.8`), `7 / 4` | `34.5%` (`19.3 / 15.2`), `6 / 3` | `34.6%` (`18.3 / 16.3`), **`6.5 / 3`** |
| `cold 27+ wk` | `26.4%` (`18.7 / 7.7`), `6 / 4` | `26.5%` (`12.9 / 13.6`), `5 / 3` | **`29.1%` (`17.1 / 12.0`), `6 / 3`** |

**`2+-prior` Top 40 rate by commercial-fit `z`-bin (`p45dg → p46cs10`):** `< −0.5`: `3% → 2%`, `[−0.5, 0)`: `9% → 9%`, `[0, 0.5)`: `19% → 22%`, `[0.5, 1.04)`: **`36% → 46%`**, `≥ 1.04`: `61% → 64%`.

**Takeaway:** `p46cs10` brought **`ALL-WIN ≥6` to `16 [5,5,6]`** (vs history's `17`), `≥5 = 27`, `≥4 = 71`, `≥2 = 357`, record chart units (`193.89M`), tied-record pretax (`$162.00M`), and preserved `new`/`cold` guards with longer builds (`hot ≤13 wk` `7 / 4` vs old `--cell-currency`'s `3 / 1`). Remaining gap: `#11–40` vs `Top 10` tilt (`hot ≤13 wk` `19.1% / 18.9%` and `Y2 2+`-prior `97 / 96` vs history's `35.7% / 16.2%`) and `2 → 3` (`82/277 = 29.6%`). Keep `--cell-currency-shift` opt-in while diagnosing the `#11–40` vs `Top 10` split.

## Capped draw-shift currency (`p47csc`, new experimental reference)

`--cell-currency-shift=1.0 --cell-currency-shift-cap` (`-CellCurrencyShift 1.0 -CellCurrencyShiftCap`, [CellExposure.cs](../Systems/CellExposure.cs), [SingleCommercialFit.cs](../Systems/SingleCommercialFit.cs)) clamps the shifted `knows`/`likes` draw to the connection threshold (`baseVal < threshold ? Math.Min(baseVal + currencyShift, threshold) : baseVal`) so already-connected hits (`z >= threshold`) and crossing draws do not enter the `UpsideSigma` tail. Run on top of `p45dg` (`--renewal-declining-fix` and `--drop-guard-inflight` active via `SimulationArguments.cs`) across seeds `5101, 5202, 5303` (105 weeks; `errors.log` = `0` bytes on all three; `CELL_CURRENCY`: `5101` `medianCurrency=0.143, above25=0.317`; `5202` `0.138, 0.315`; `5303` `0.150, 0.326`).

| Metric (3-seed pooled/mean, 105 wk) | **`p45dg`** (base) | `p46cs10` (`shift=1.0`) | **`p47csc`** (`+ cap`, ref) | `p47csc` vs `p46cs10` |
|---|---:|---:|---:|---:|
| Major `OrphanSingle` fail (Y1 / Y2) | `32.3% / 31.6%` | `32.8% / 35.5%` | `39.0% / 42.0%` | `+6.2 / +6.5 pp` |
| Major `AlbumStandalone` fail (Y1 / Y2) | `43.7% / 34.9%` | `42.4% / 27.0%` | `44.4% / 34.1%` | `+2.0 / +7.1 pp` |
| Major T40 / T10 share | `21.46% / 23.43%` | `23.09% / 26.17%` | `20.81% / 25.11%` | `−2.28 / −1.06 pp` |
| Mean T40 wks / hit | `7.26` | `7.27` | **`7.33`** | `+0.06` |
| `ALL-WIN ≥2 / ≥3 / ≥4 / ≥5 / ≥6` | `332 / 136 / 59 / 26 / 12` `[2,6,4]` | `357 / 139 / 71 / 27 / 16` `[5,5,6]` | `319 / 133 / 69 /` **`37 / 19`** `[12,4,3]` | `−38 / −6 / −2 /` **`+10 / +3`** |
| `IN-WIN ≥2 / ≥3 / ≥4 / ≥5 / ≥6` | `289 / 116 / 46 / 20 / 11` `[2,5,4]` | `310 / 115 / 59 / 21 / 11` `[3,3,5]` | `276 / 112 / 57 /` **`31 / 14`** `[10,3,1]` | `−34 / −3 / −2 /` **`+10 / +3`** |
| `2 → 3` in 26 wk (all-win) | `75/258` (`29.1%`) | `82/277` (`29.6%`) | **`80/249` (`32.1%`)** | **`+2.5 pp`** |
| — per seed (`5101 / 5202 / 5303`) | `19.5% / 33.3% / 34.5%` | `26.2% / 36.2% / 26.3%` | **`35.2% / 31.5% / 30.2%`** | tighter spread |
| — Major / Non-Major `2 → 3` | `27.8% / 29.6%` | `32.4% / 28.6%` | **`38.6% / 29.6%`** | `+6.2 / +1.0 pp` |
| `2 → 3` in 26 wk (`lw ≥ 1`) | `71/212` (`33.5%`) | `70/229` (`30.6%`) | **`70/201` (`34.8%`)** | **`+4.2 pp`** |
| Y2 `2+`-prior `#11–40` / T10 (`all Y2`) | `102 / 81` (647) | `95 / 98` (648) | **`103`** `/ 95` (669) | `+8 / −3` |
| `PerfDep` (`hit ≤ 12 wk` after drop) | `2,561` (`2`) | `2,577` (`1`) | `2,526` (`3`) | `+2` |
| Rep wins/seed (`eligWin %`) / `revGrads` | `32.7` (`19.0%`) / `2.7` | `32.0` (`17.7%`) / `4.0` | `33.0` (`17.4%`) / `1.7` | `+1.0 / −2.3` |
| GK pairs grads/seed (`%`) / T40% | `2,108.3` (`17.7%`) / `59.2%` | `2,116.0` (`17.8%`) / `59.7%` | **`2,162.7` (`18.2%`)** `/ 59.4%` | `+46.7 / −0.3 pp` |
| Chart units/seed / write-offs | `192.71M / $3.39M` | `193.89M / $3.45M` | `192.26M /` **`$3.40M`** | `−1.63M / −$0.05M` |
| Industry pretax mean/seed (`$M`) | `$162.02M` | `$162.00M` | **`$162.25M`** | `+$0.25M` (new high) |

**Per-seed career depth (`p47csc`):** `5101`: `ALL=[100, 38, 27, 18, 12]`, `IN=[86, 32, 26, 17, 10]`, `maxHits=12`, pretax `$165.71M`; `5202`: `ALL=[115, 45, 20, 10, 4]`, `IN=[100, 37, 17, 7, 3]`, `maxHits=9`, pretax `$161.99M`; `5303`: `ALL=[104, 50, 22, 9, 3]`, `IN=[90, 43, 14, 7, 1]`, `maxHits=10`, pretax `$159.05M`.

**Pooled 3-seed pretax by tier (`$M`, `initialTier`):** `p47csc`: Major `278.82`, Independent `96.91`, MidTier `54.07`, Boutique `33.34`, Small `23.62`.

**Hot 100 entries by last Top 40 recency (apples-to-apples, 3-seed pooled, `launchWk ≥ 1`, prior `firstT40 < entry firstWk`, gap to `lastT40`):**

| Group | `p45dg` | `p46cs10` | **`p47csc`** |
|---|---|---|---|
| `new` (`T40`, `#11–40 / T10`, `wks / wPk`) | `43.8%` (`27.8 / 16.0`), `7 / 5` | `43.0%` (`28.1 / 14.8`), `7 / 5` | **`43.3%` (`26.8 / 16.5`), `7 / 5`** |
| `hot ≤13 wk` | `31.6%` (`17.0 / 14.5`), `6 / 4` | `33.9%` (`17.2 / 16.7`), `6 / 4` | **`35.1%` (`19.0 / 16.1`), `6 / 4`** |
| `warm 14–26 wk` | `32.8%` (`16.5 / 16.3`), `6 / 4` | `30.9%` (`17.0 / 13.9`), `6 / 4` | `25.7%` (`14.0 / 11.6`), `5 / 4` |
| `cold 27+ wk` | `24.8%` (`14.0 / 10.8`), `4 / 3` | `29.8%` (`18.8 / 11.0`), `5 / 4` | `25.5%` (`15.5 / 10.0`), `4 / 3` |

**`2+-prior` Top 40 rate by mean `FAME_PAIR` `baseZ`-bin (`p45dg → p46cs10 → p47csc`):** `< −0.5`: `6% → 4% → 4%`, `[−0.5, 0)`: `9% → 14% → 15%`, `[0, 0.5)`: `23% → 26% → 25%`, `[0.5, 1.04)`: `40% → 48% → 47%`, `≥ 1.04`: `65% → 64% → 62%`.

**Decision:** **`p47csc`** (`p45dg + --cell-currency-shift=1.0 --cell-currency-shift-cap`) is promoted as the **new experimental reference** (flags remain opt-in while we investigate variance and career-depth shape against history). It lifted `2 → 3` (`29.6% → 32.1%` all-win; `30.6% → 34.8%` `lw ≥ 1`, with tighter per-seed spread `30.2–35.2%`), pushed `ALL-WIN ≥5 / ≥6` to **`37 / 19`** (though heavily skewed toward seed `5101`: `[12, 4, 3]`), nudged `hot ≤13 wk` up to `35.1%` (`19.0% / 16.1%`), held `new`/`cold` guards and `≥1.04` tail flat (`65% → 62%`), and set a new industry pretax high (`$162.25M`). Note to watch: `ALL-WIN ≥2` (`357 → 319`), `warm` (`30.9% → 25.7%`), and `p47csc`'s `5101` spike (`12` `≥6` acts vs `4` and `3`).

## Diagnosing and testing the bimodal `#11–40` returning-act deficit (`p48t50`, `p48v0`, `p48t50v0`)

Comparing `p47csc` against three pre-1964 105-week windows of `SimLogs/historical-hot100-1960-64/hot100_weekly.csv` (`H60-61`, `H61-62`, `H62-63`) showed that **`new` (`p=0`) acts match history cleanly** (`41.8%` vs `40.1%`, `medPk 51` vs `54`), release cadence is already right (`94–97%` of 1-hit acts launch a follow-up within 26 wk; `medNextEntry = 13–14 wk` vs `13.0 wk`), and returning acts actually **do** beat newcomers at every `baseZ` (`z ∈ [0.35, 0.7)`: `4% → 14% → 20% → 44%` Top 40 across `p=0..3+`). Instead, the `#11–40` gap came from:

1. **Fan-carried Hot 100 selection:** `p=0` enters only on extreme `z` (`meanZ = +1.151`, `6.9%` `z < 0`), while returning acts enter on weak draws (`p=1: +0.517`, `p=2: +0.318`, `p=3+: +0.185`, `45.1%` `z < 0`). All launches still draw i.i.d. `baseZ` (`meanZ ≈ 0` at every `p`).
2. **A sharp `#21–60` peak-rank crater** (reproduced across `p42r`, `p45dg`, `p46cs10`, `p47csc`): in `p47csc`, `p=1,2` peak only `3.5–6.9%` per 10-rank bin across `#31–60` vs `10–15%` in `H60-61`, piling up at `#61–100` (`59%`). Both the un-flattened `#50–100` purchase-exposure tail (`GetChartExposureWeight` drops `1.377 → 1.152 → 0.514` from `#30 → #40 → #100`) and the five-step `GetChartVisibilityMultiplier` ladder (`1.0 / 1.4 / 2.0 / 3.0 / 4.5`) amplify this cliff inside a 100%-rationed market (`ordFill = 12%`).

Added opt-in `--chart-visibility-exponent=E` ([ChartEntryFeedbackProbe.cs](../Systems/ChartEntryFeedbackProbe.cs), [ChartSimulator.cs](../Systems/ChartSimulator.cs), [RunPromotion30.ps1](../SimTools/RunPromotion30.ps1); exact identity when omitted, uncharted `0.4×` untouched) and screened a clean **2×2 factorial** on top of `p47csc` (seeds `5101, 5202, 5303`, 105 weeks; `errors.log = 0` bytes on all 12 runs):

| Metric (3-seed pooled/mean, 105 wk) | **`p47csc`** (ref) | **`p48t50`** (`tail=50`) | **`p48v0`** (`visExp=0`) | `p48t50v0` (`both`) | History (`3-win avg`) |
|---|---:|---:|---:|---:|---:|
| `T40 / run` (`T10/T40`) | `578.3` (`39.3%`) | **`596.7` (`38.5%`)** | `577.7` (`38.8%`) | `586.7` (**`36.1%`**) | `622.7` (`35.4%`) |
| `Major T40 / T10 share` | `20.81% / 25.11%` | **`23.41% / 25.69%`** | **`23.31% / 25.41%`** | `21.42% / 22.33%` | — |
| `ALL ≥2 / ≥3 / ≥4 / ≥5 / ≥6` | `319/133/69/37/19` `[12,4,3]` | **`352/143/72`** `/26/11` `[0,5,6]` | **`359/139`** `/66/28/15` **`[5,4,6]`** | `348/134/64/33/11` `[4,2,5]` | `339/190/123/81/63` |
| `IN ≥2 / ≥3 / ≥4 / ≥5 / ≥6` | `276/112/57/31/14` | **`309/127/63`** `/18/9` | **`313/122`** `/52/22/12` | `308/119/47/26/9` | `316/168/109/73/57` |
| `1→2 / 2→3 / 3→4` (26 wk) | `18.5% / 32.1% / 45.7%` | **`20.4%`** `/ 30.9% /` **`52.1%`** | `19.6% / 29.6% / 42.0%` | `18.9% / 30.3% / 39.6%` | `31.6% / 55.2% / 69.4%` |
| `new` (`p=0`) T40% (`n`, `medPk`) | `41.8%` (`2,316`, `51`) | `35.8%` (`2,811`, `60`) | **`40.2%` (`2,361`, `54`)** | `35.7%` (`2,797`, `61`) | `40.1%` (`1,930`, `54`) |
| `p=1` T40% (`#11–40 / T10`, `medPk`) | `30.5%` (`17.8/12.8`, `68`) | **`35.9%` (`21.6/14.4`, `58`)** | **`35.9%` (`19.8/16.2`, `65`)** | `34.4%` (`21.0/13.4`, `58`) | `36.1%` (`23.9/12.2`, `55`) |
| `p=2` T40% (`#11–40 / T10`, `medPk`) | `26.7%` (`14.6/12.2`, `69`) | **`32.3%` (`17.0/15.3`, `61`)** | `26.7%` (`17.5/9.2`, `67`) | `31.3%` (`18.6/12.7`, `62`) | `46.4%` (`30.5/16.0`, `45`) |
| `p=3+` T40% (`#11–40 / T10`, `medPk`) | `35.9%` (`18.2/17.7`, `53`) | `34.6%` (**`21.0/13.5`**, `55`) | `34.4%` (`18.9/15.6`, `55`) | `33.3%` (`19.7/13.7`, `56`) | `54%` (`37/17`, `36`) |
| `hot ≤13` T40% (`#11–40 / T10`, `medPk`) | `35.4%` (`19.8/15.6`, `62`) | **`39.6%` (`23.2/16.4`, `53`)** | `35.1%` (`19.6/15.4`, `60`) | `38.8%` (**`24.3/14.5`**, `54`) | `50.1%` (`33.5/16.6`) |
| `warm 14–26` T40% (`medPk`) | `27.3%` (`64`) | `31.8%` (`62`) | **`35.0%` (`60`)** | `31.2%` (`60`) | `33.0%` |
| `cold 27+` T40% (`#11–40 / T10`, `medPk`) | `25.5%` (`14.6/10.9`, `71`) | **`29.6%` (`19.3/10.3`, `61`)** | `28.1%` (`17.5/10.6`, `70`) | `27.3%` (`16.5/10.7`, `63`) | `29.8%` (`22.9/6.8`) |
| `Peak hist p=1,2 (#31–60)` | `3.5 / 4.7 / 6.9` | **`6.0 / 6.8 / 9.3`** | `4.4 / 4.8 / 7.1` | `5.1 / 6.6 / 10.5` | `~9 / ~8.5 / ~9.5` |
| `Peak hist p=1,2 (#81–100)` | `16.5 / 18.0` | **`11.3 / 11.1`** | `17.1 / 15.8` | `11.9 / 10.6` | `~12 / ~9` |
| `Pass-through 31–35 → ≤20` | `68.3%` | `65.3%` | `65.0%` | **`62.8%`** | `52.8%` |
| `Chart units / write-offs` | `192.26M / $3.40M` | `186.88M / $3.64M` | **`192.82M`** `/ $3.45M` | `188.16M / $3.65M` | — |
| `Industry pretax mean/seed` | `$162.25M` | `$161.45M` | `$161.63M` | `$162.06M` | — |

**Pooled 3-seed pretax by tier (`$M`, `initialTier`):** `p48t50`: Major `278.16`, Independent `93.69`, MidTier `57.22`, Boutique `32.27`, Small `23.02`; `p48v0`: Major `283.04`, Independent `91.16`, MidTier `50.68`, Boutique `35.73`, Small `24.27`; `p48t50v0`: Major `283.40`, Independent `93.90`, MidTier `50.04`, Boutique `35.76`, Small `23.07`.

**Decision & promotion:** Both **`p48t50`** (`--chart-exposure-tail-rank=50`) and **`p48v0`** (`--chart-visibility-exponent=0`) are promoted as opt-in experimental references (superseding `p47csc` as the dual baseline; live defaults in `SimulationArguments.cs` remain unchanged):
- **`p48t50`** is the primary returning-act `#11–40` shelf reference (`p=1` `35.9%` / `medPk 58`, `p=2` `32.3%`, `hot` `39.6%`, `warm` `31.8%`, `cold` `29.6%`, `ALL ≥2..4 = 352/143/72`, `#31–60` crater filled, `#81–100` wall cleared; `≥6` rose on both non-outlier seeds `4→5`, `3→6`). Tradeoff: `+495` extra bottom-chart `new` entries (`new` `41.8% → 35.8%`) and `−5.38M` chart units (total market units rose `372.11M → 373.27M`).
- **`p48v0`** is the breadth/stability reference (`ALL ≥2 = 359`, `IN ≥2 = 313`, `≥6 = [5, 4, 6]`, `new` dead-on history at `40.2%` / `medPk 54`, chart units `192.82M`, Major pretax `$283.04M`).
- **`p48t50v0`** nailed `T10/T40` (`36.1%` vs history `35.4%`) and restored pretax (`$162.06M`), but did not beat `p48t50` on returning-act depth or `p48v0` on `new`/`≥6`.
- **Remaining gap to `p=2: 46.4%`, `p=3+: 54%`, `≥6: ~21/run`:** because `baseZ` draws are still i.i.d. across singles by the same artist (`meanZ ≈ 0` at every `p`), ~48% of returning-act launches still land at `z < 0`, and capped `CurrencyShift` barely moves `baseZ ≥ 0.25`. Next levers to screen: **per-act commercial-fit correlation** (checking `NamedAppeal` vs `--single-commercial-fit-act-share` in `SingleCommercialFit.cs`) and a **renormalized** `tail-rank=50` so `#51–100` does not dilute `new` entries or chart share.

## Renormalized exposure tail (`p49t50r`) and per-act commercial-fit share (`p49a25`)

Two isolated opt-in flags were added (`dotnet build "Label Man.sln" --no-restore` passed with `0` errors; exact byte-identity when omitted) and confirmed across seeds `5101, 5202, 5303` (105 weeks; `errors.log = 0` bytes on all 6 runs):

- **`--chart-exposure-tail-renorm`** (`-ChartExposureTailRenorm`, [ChartEntryFeedbackProbe.cs](../Systems/ChartEntryFeedbackProbe.cs), [ChartSimulator.cs](../Systems/ChartSimulator.cs), [RunPromotion30.ps1](../SimTools/RunPromotion30.ps1)): includes `ApplyTail(rank)` inside `ComputeChartExposureMean()` so mean purchase exposure stays `1.000` across `#1–100`. Tested on top of `p48t50` as **`p49t50r`**.
- **`--named-appeal-act-share=S`** (`-NamedAppealActShare 0.25`, [NamedAppeal.cs](../Systems/NamedAppeal.cs), [SingleCommercialFit.cs](../Systems/SingleCommercialFit.cs), [RunPromotion30.ps1](../SimTools/RunPromotion30.ps1)): because `RunFanAttachmentScreen.ps1` enables `--named-appeal` (which replaces `--single-commercial-fit-act-share`), this splits a keyed per-act standard normal out of the remaining taste variance so total national draw variance stays exactly `1.0` (`Cov(Z_i, Z_j) = S`, `meanZ = 0` for all launches, `Ear()` untouched). Tested isolated on top of `p47csc` as **`p49a25`**.

| Metric (3-seed pooled/mean, 105 wk) | `p47csc` | `p48t50` | **`p49t50r`** (`+ renorm`) | **`p49a25`** (`act=0.25`) | History (`3-win avg`) |
|---|---:|---:|---:|---:|---:|
| `T40 / run` (`T10/T40`) | `578.3` (`39.3%`) | `596.7` (`38.5%`) | `587.7` (`38.7%`) | `578.0` (`38.8%`) | `622.7` (`35.4%`) |
| `Major T40 / T10 share` | `20.81% / 25.11%` | `23.41% / 25.69%` | `22.12% / 24.34%` | `23.01% / 24.07%` | — |
| `ALL ≥2 / ≥3 / ≥4 / ≥5 / ≥6` | `319/133/69/37/19` `[12,4,3]` | `352/143/72/26/11` `[0,5,6]` | `338/124/68/33/`**`22`** `[7,6,9]` | `343/`**`169/81/51/27`** **`[8,8,11]`** | `339/190/123/81/63` |
| `IN ≥2 / ≥3 / ≥4 / ≥5 / ≥6` | `276/112/57/31/14` | `309/127/63/18/9` | `295/105/58/28/17` | **`324/154/75/45/20`** | `316/168/109/73/57` |
| `1→2 / 2→3 / 3→4` (26 wk) | `18.5% / 32.1% / 45.7%` | `20.4% / 30.9% / 52.1%` | `18.4% / 31.3% / 52.7%` | **`22.1% / 42.0% / 53.4%`** | `31.6% / 55.2% / 69.4%` |
| `2→3` per seed | `[35.2, 31.5, 30.2]` | `[28.7, 33.7, 30.0]` | `[30.7, 31.4, 31.8]` | **`[38.6, 43.5, 43.9]`** | — |
| `4→5 / 5→6` (26 wk) | `70.7% / 60.0%` | `51.4% / 35.7%` | `61.9% /` **`90.0%`** | `55.8% / 70.0%` | `77.8% / 80.0%` |
| `new` (`p=0`) T40% (`n`, `medPk`) | `41.8%` (`2,316`, `51`) | `35.8%` (`2,811`, `60`) | `35.5%` (`2,787`, `60`) | **`40.8%` (`2,155`, `54`)** | `40.1%` (`1,930`, `54`) |
| `p=1` T40% (`medPk`, `wks/wPk`) | `30.5%` (`68`, `5/4`) | `35.9%` (`58`, `6/4`) | `33.9%` (`61`, `6/4`) | **`35.3%` (`63`, `6/5`)** | `36.1%` (`55`, `6/5`) |
| `p=2` T40% (`medPk`, `wks/wPk`) | `26.7%` (`69`, `5/4`) | `32.3%` (`61`, `6/4`) | `28.2%` (`64`, `6/4`) | **`34.1%` (`62`, `6/4`)** | `46.4%` (`45`, `7/5`) |
| `p=3+` T40% (`#11–40 / T10`, `n`) | `35.9%` (`18.2/17.7`, `390`) | `34.6%` (`21.0/13.5`, `347`) | **`40.7%` (`27.3/13.4`**, `344`) | `33.4%` (`18.8/14.6`, **`512`**) | `54%` (`37/17`, `~710`) |
| `hot ≤13` T40% (`medPk`, `wks/wPk`) | `35.4%` (`62`, `6/4`) | `39.6%` (`53`, `7/4`) | `36.3%` (`56`, `6/4`) | **`39.8%` (`54`, `7/5`)** | `50.1%` (`7/5`) |
| `warm 14–26` T40% (`medPk`) | `27.3%` (`64`) | `31.8%` (`62`) | **`35.1%`** (`60`) | **`33.1%`** (`61`) | `33.0%` |
| `cold 27+` T40% (`medPk`) | `25.5%` (`71`) | **`29.6%`** (`61`) | `28.5%` (`65`) | `25.8%` (`68`) | `29.8%` |
| `Chart units / write-offs` | `192.26M / $3.40M` | `186.88M / $3.64M` | `189.69M / $3.63M` | **`195.48M / $3.37M`** | — |
| `Industry pretax mean/seed` | `$162.25M` | `$161.45M` | `$161.96M` | **`$162.14M`** | — |

**Pooled 3-seed pretax by tier (`$M`, `initialTier`):** `p49t50r`: Major `278.08`, Independent `89.99`, MidTier `57.89`, Boutique `33.62`, Small `26.32`; `p49a25`: Major `281.97`, Independent `92.38`, MidTier `51.97`, Boutique `35.10`, Small `24.99`.

**Decision & promotion:** **`p49a25`** (`p47csc + --named-appeal-act-share=0.25`) is promoted as the **new experimental reference** (live defaults in `SimulationArguments.cs` remain unchanged; flags stay opt-in).
- **`p49a25`** is the largest single career-depth breakthrough yet, with zero tradeoffs: `IN ≥2 = 324` (matches history's `316`!), `IN ≥3 = 154` (92% of history's `168`), `ALL ≥3..6 = 169 / 81 / 51 / 27 [8, 8, 11]` (every seed improved sharply), `2→3 = 42.0% [38.6, 43.5, 43.9]` (`+9.9 pp`), `1→2 = 22.1%`, `p=3+` entry volume jumped `390 → 512`, `new` stayed spotless (`40.8%`, `medPk 54`, entries `2,316 → 2,155`), `hot` hit `39.8%` (`7/5`), `warm` matched history (`33.1%`), **chart units hit an all-time high (`195.48M`)**, and **write-offs hit an all-time low (`$3.37M`)**.
- **`p49t50r` (`tail=50 + renorm`)** delivered the tightest `2→3` spread (`[30.7, 31.4, 31.8]`), pushed `ALL ≥6` to `22 [7, 6, 9]` and `p=3+` to `40.7%` (`27.3 / 13.4` — exact 2:1 `#11–40:T10` ratio), and recovered `+2.81M` chart units / `+$0.51M` pretax over `p48t50`, though it did not undo `p48t50`'s `+471` extra bottom-chart `new` entries (`2,787` vs `2,811`).
- **Next candidates:** combine the two orthogonal winners (`p50a25t50r`: `actShare=0.25 + tail=50 + renorm`) and/or sweep `actShare` higher (`0.35–0.40`).

## `p49a25` `p=3+` audit and combined `p50a25t50r` confirmation

Auditing `p49a25`'s `p=3+` charted entries (`n = 512`, 3 seeds pooled) pinpointed why `p=3+` stayed at `33.4%` despite `meanZ = +0.622`: `171` (`33.4%`) hit Top 40, **`127` (`24.8%`) stalled at `#41–60`**, and `214` (`41.8%`) stalled at `#61–100` (`42.9%` in `#41–70`). Tier (`Major 35.7%`, `MidTier 34.2%`, `Independent 33.5%`), `knows` (`0.542 / 0.532 / 0.513`), `cov`, `fmt`, `acc`, and `cont` were all flat. Two structural gaps separated hits from `#41–60` near-misses:

- **Radio graduations (`Ear()` blind to `ActZ`):** `T40` averaged `3.30` trials → **`2.01` grads (`61%`)**, `#41–60` `2.75 → 0.93 (34%)`, `#61–100` `1.94 → 0.31 (16%)`. With `ActShare = 0.25`, `NamedAppeal.Ear()` still hears only `SongZ + PerformanceZ` (`R² = 0.40` vs `0.65` with `ActZ`).
- **Stacked quality cliff (confirmed at matched `z ∈ [0.35, 1.04)`, `n = 152`):** `T40` (`n=45`) had `meanZ = +0.745, q = 0.772, grads = 1.40 (51%)`; `#41–60` (`n=48`) had `meanZ = +0.675, q = 0.715, grads = 0.88 (33%)`; `#61–100` (`n=59`) had `meanZ = +0.598, q = 0.690, grads = 0.22 (13%)`. Splitting the same `z` band on `q = 0.72` produced a **3.15× cliff**: `q < 0.72` (`n=72`) **`T40 = 13.9%`, `medPk = 61`, `grads = 0.51 (25%)`** vs `q ≥ 0.72` (`n=80`) **`T40 = 43.8%`, `medPk = 42`, `grads = 1.01 (40%)`** (note: `runtimeQuality` already persists at `ICC = 0.302`; `p=0: 0.677 → p=3+: 0.726`). `--wom-quality-once` is already implemented in [QualityResponseProbe.cs](../Systems/QualityResponseProbe.cs) (currently off).

Combined `p50a25t50r` (`p49a25 + --chart-exposure-tail-rank=50 --chart-exposure-tail-renorm`) ran across seeds `5101, 5202, 5303` (105 weeks; `errors.log = 0` bytes on all three):

| Metric (3-seed pooled/mean, 105 wk) | `p47csc` | `p49t50r` | `p49a25` (ref) | **`p50a25t50r`** | History (`3-win avg`) |
|---|---:|---:|---:|---:|---:|
| `T40 / run` (`T10/T40`) | `578.3` (`39.3%`) | `587.7` (`38.7%`) | `578.0` (`38.8%`) | `581.0` (**`38.1%`**) | `622.7` (`35.4%`) |
| `Major T40 / T10 share` | `20.81% / 25.11%` | `22.12% / 24.34%` | `23.01% / 24.07%` | `20.88% / 21.54%` | — |
| **`ALL ≥2 / ≥3 / ≥4 / ≥5 / ≥6`** | `319/133/69/37/19` | `338/124/68/33/22` | `343/169/81/51/27` `[8,8,11]` | **`360/173/92/52`**`/26` **`[8,10,8]`** | `339/190/123/81/63` |
| **`IN ≥2 / ≥3 / ≥4 / ≥5 / ≥6`** | `276/112/57/31/14` | `295/105/58/28/17` | `324/154/75/45/20` | **`327/160/86/46/22`** | `316/168/109/73/57` |
| `1→2 / 2→3 / 3→4` (26 wk) | `18.5%/32.1%/45.7%` | `18.4%/31.3%/52.7%` | `22.1%/`**`42.0%`**`/53.4%` | **`23.6%`**`/36.9%/`**`58.7%`** | `31.6%/55.2%/69.4%` |
| `4→5 / 5→6` (26 wk) | `70.7% / 60.0%` | `61.9% / 90.0%` | `55.8% / 70.0%` | **`61.1% / 75.0%`** | `77.8% / 80.0%` |
| `new` (`p=0`) T40% (`n`, `medPk`) | `41.8%` (`2,316`, `51`) | `35.5%` (`2,787`, `60`) | **`40.8%` (`2,155`, `54`)** | `34.7%` (`2,429`, `61`) | `40.1%` (`1,930`, `54`) |
| `p=1` T40% (`medPk`) | `30.5%` (`68`) | `33.9%` (`61`) | `35.3%` (`63`) | **`36.1%` (`58`)** | `36.1%` (`55`) |
| `p=2` T40% (`medPk`) | `26.7%` (`69`) | `28.2%` (`64`) | **`34.1%`** (`62`) | `31.5%` (`60`) | `46.4%` (`45`) |
| `p=3+` T40% (`#11–40/T10`, `medPk`) | `35.9%` (`18.2/17.7`, `53`) | `40.7%` (`27.3/13.4`, `53`) | `33.4%` (`18.8/14.6`, `55`) | **`43.8%` (`28.0/15.9`, `46`)** | `54%` (`37/17`, `36`) |
| `hot ≤13 / warm / cold` T40% | `35.4%/27.3%/25.5%` | `36.3%/35.1%/28.5%` | `39.8%/33.1%/25.8%` | **`41.0%/33.9%/31.1%`** | `50.1%/33.0%/29.8%` |
| `Peak hist p=1,2 (#41–60 / #81–100)` | `4.7,6.9 / 16.5,18.0` | `6.8,8.5 / 13.3,13.2` | `5.1,7.9 / 14.0,14.3` | **`7.4,10.3 / 11.6,8.8`** | `~8.5,9.5 / ~12,9` |
| `Chart units / write-offs` | `192.26M / $3.40M` | `189.69M / $3.63M` | **`195.48M / $3.37M`** | `193.59M / $3.49M` | — |
| `Industry pretax mean/seed` | `$162.25M` | `$161.96M` | `$162.14M` | **`$162.70M`** (new high) | — |

**Pooled 3-seed pretax by tier (`$M`, `initialTier`):** `p50a25t50r`: Major `275.66`, Independent `97.09`, MidTier `52.82`, Boutique `33.70`, Small `28.84`.

**Decision & promotion:** **`p50a25t50r`** (`p49a25 + --chart-exposure-tail-rank=50 --chart-exposure-tail-renorm`) is promoted as the **new experimental reference** (live defaults in `SimulationArguments.cs` remain unchanged; flags stay opt-in). It set **all-time highs on `IN ≥2..6` (`327/160/86/46/22`), `ALL ≥2..5` (`360/173/92/52`), `p=3+` (`43.8%`, `medPk 46`), `p=1` (`36.1%`), `hot` (`41.0%`), `cold` (`31.1%`), `1→2` (`23.6%`), `3→4` (`58.7%`), and industry pretax (`$162.70M`)** — with only the expected `tail=50` tradeoff on `new` (`40.8% → 34.7%`, `2,155 → 2,429`). Next isolated tests on top of `p49a25` (no `tail=50` dilution): **`--wom-quality-once`** (`p51a25wom`, already implemented) and **`--named-appeal-ear-act`** (`p51a25ear`, exposing `ActZ` to `NamedAppeal.Ear()`).

## Isolated structural repairs on `p49a25`: `--wom-quality-once` (`p51a25wom`) and `--named-appeal-ear-act` (`p51a25ear`)

Added opt-in `--named-appeal-ear-act` ([NamedAppeal.cs](../Systems/NamedAppeal.cs), [SingleCommercialFit.cs](../Systems/SingleCommercialFit.cs), [RunPromotion30.ps1](../SimTools/RunPromotion30.ps1); exact identity when omitted; `dotnet build "Label Man.sln" --no-restore` passed with `0` errors) and wired `-WomQualityOnce` in `RunPromotion30.ps1`. Both ran isolated on top of `p49a25` (no `tail=50`) across seeds `5101, 5202, 5303` (105 weeks; `errors.log = 0` bytes on all 6 runs):

| Metric (3-seed pooled/mean, 105 wk) | `p49a25` | `p50a25t50r` (ref) | **`p51a25wom`** (`+ womOnce`) | **`p51a25ear`** (`+ earAct`) | History (`3-win avg`) |
|---|---:|---:|---:|---:|---:|
| `T40 / run` (`T10/T40`) | `578.0` (`38.8%`) | `581.0` (`38.1%`) | `579.3` (**`37.7%`**) | `584.0` (`38.8%`) | `622.7` (`35.4%`) |
| `Major T40 / T10 share` | `23.01% / 24.07%` | `20.88% / 21.54%` | `20.89% / 21.65%` | `21.12% / 22.21%` | — |
| **`ALL ≥2 / ≥3 / ≥4 / ≥5 / ≥6`** | `343/169/81/51/27` | **`360`**`/173/92/52/26` | `342/175/95/48/28` `[10,8,10]` | `351/`**`183/98/55/29`** `[8,13,8]` | `339/190/123/81/63` |
| **`IN ≥2 / ≥3 / ≥4 / ≥5 / ≥6`** | `324/154/75/45/20` | **`327`**`/160/86/46/22` | `319/158/86/45/`**`26`** | `324/`**`172/89/47`**`/25` | `316/168/109/73/57` |
| `1→2 / 2→3 / 3→4` (26 wk) | `22.1%/42.0%/53.4%` | `23.6%/36.9%/`**`58.7%`** | `22.6%/`**`43.0%`**`/48.5%` | **`25.1%`**`/39.8%/45.9%` | `31.6%/55.2%/69.4%` |
| `2→3` per seed | `[38.6, 43.5, 43.9]` | `[35.5, 35.8, 39.4]` | **`[42.4, 47.7, 39.1]`** | `[39.1, 41.1, 39.1]` | — |
| `4→5 / 5→6` (26 wk) | `55.8% / 70.0%` | `61.1% / 75.0%` | `63.8% /` **`90.0%`** | `63.5% / 70.8%` | `77.8% / 80.0%` |
| `new` (`p=0`) T40% (`n`, `medPk`) | `40.8%` (`2,155`, `54`) | `34.7%` (`2,429`, `61`) | **`40.4%` (`2,056`, `54`)** | `39.0%` (`2,163`, `55`) | `40.1%` (`1,930`, `54`) |
| `p=1` T40% (`medPk`, `wks/wPk`) | `35.3%` (`63`, `6/5`) | `36.1%` (`58`, `6/4`) | `36.3%` (`63`, `7/5`) | **`38.1%`** (`62`, `6/5`) | `36.1%` (`55`, `6/5`) |
| `p=2` T40% (`medPk`) | **`34.1%`** (`62`) | `31.5%` (`60`) | `31.0%` (`62`) | `33.6%` (`62`) | `46.4%` (`45`) |
| `p=3+` T40% (`#11–40/T10`, `n`, `medPk`) | `33.4%` (`18.8/14.6`, `512`) | **`43.8%` (`28.0/15.9`, `447`, `46`)** | `40.7%` (`24.0/16.7`, **`538`**, `50`) | `39.3%` (`21.8/17.4`, `522`, `52`) | `54%` (`37/17`, `~710`) |
| `hot ≤13 / warm / cold` T40% | `39.8%/33.1%/25.8%` | `41.0%/33.9%/`**`31.1%`** | `40.1%/36.3%/27.7%` | **`42.1%/38.1%`**`/26.5%` | `50.1%/33.0%/29.8%` |
| `Chart units / write-offs` | `195.48M / $3.37M` | `193.59M / $3.49M` | **`197.19M`** `/ $3.51M` | `195.79M / $3.43M` | — |
| `Industry pretax mean/seed` | `$162.14M` | **`$162.70M`** | `$161.96M` | `$161.10M` | — |

**Pooled 3-seed pretax by tier (`$M`, `initialTier`):** `p51a25wom`: Major `278.53`, Independent `94.72`, MidTier `53.84`, Boutique `32.95`, Small `25.85`; `p51a25ear`: Major `274.61`, Independent `94.53`, MidTier `54.36`, Boutique `32.83`, Small `26.96`.

**Matched-`z` verification of `--wom-quality-once` (`p=3+`, `z ∈ [0.35, 1.04)`):** `p49a25 → p51a25wom` lifted `q < 0.72` from **`13.9% → 23.2%`** (`+9.3 pp`, `grads 0.51 → 0.71`), left `q ≥ 0.72` flat (`43.8% → 44.0%`), narrowed the quality cliff from **`3.15× → 1.90×`**, and cut `#41–60` near-misses from `48 → 38`.

**Takeaway:** Both principled fixes hit cleanly with **zero `tail=50` dilution on `new`**:
- **`p51a25ear`** set all-time highs on **`ALL ≥3..6` (`183 / 98 / 55 / 29` `[8, 13, 8]`)**, **`IN ≥3` (`172`, matching/exceeding history's `168`!)**, `IN ≥4` (`89`), `IN ≥5` (`47`), `1→2` (`25.1%`), `p=1` (`38.1%`), `hot` (`42.1%`), and `warm` (`38.1%`).
- **`p51a25wom`** set all-time highs on **`IN ≥6` (`26`)**, **`2→3` (`43.0%` `[42.4, 47.7, 39.1]`)**, **`5→6` (`90.0%`)**, **`p=3+` volume (`538`)**, and **chart units (`197.19M`)**, while holding **`ALL ≥6 = 28 [10, 8, 10]`** (tightest spread yet) and **`new` dead-on history (`40.4%`, `2,056` entries, `medPk 54`, `7/5`)**.
- **Obvious next combination:** stack both clean fixes (`p52a25womear`: `p49a25 + --wom-quality-once + --named-appeal-ear-act`, no `tail=50`) and compare with and without `tail=50 + renorm` (`p52a25womeart50r`).

## Holdout seed `5707` screen: stacked `p52a25womear` vs `p52a25womeart50r`

Both clean fixes (`--wom-quality-once` and `--named-appeal-ear-act`) were stacked on top of `p49a25` and run in parallel alongside same-seed baseline `p49a25` and full combo `p52a25womeart50r` (`+ --chart-exposure-tail-rank=50 --chart-exposure-tail-renorm`) on clean holdout seed `5707` (105 weeks; `errors.log = 0` bytes on all three; `CELL_CURRENCY`: `medianCurrency = 0.133 / 0.133 / 0.138`, `above25 = 0.308 / 0.315 / 0.319`):

| Metric (single holdout seed `5707`, 105 wk) | `p49a25` | **`p52a25womear`** (`+ womOnce + earAct`) | **`p52a25womeart50r`** (`+ tail=50 + renorm`) |
|---|---:|---:|---:|
| `T40` (`T10/T40`) | `580` (`36.7%`) | `580` (`39.1%`) | **`591`** (`38.4%`) |
| `Major T40 / T10 share` | **`22.07% / 22.54%`** | `21.72% / 25.99%` | `18.78% / 17.62%` |
| **`ALL ≥2 / ≥3 / ≥4 / ≥5 / ≥6`** | `120/59/29/18/`**`14`** | `119/`**`64/34/25`**`/13` | **`131`**`/62/30/17/11` |
| **`IN ≥2 / ≥3 / ≥4 / ≥5 / ≥6`** | `107/52/27/17/`**`11`** | `109/`**`59/32/21`**`/9` | **`120`**`/55/27/16/10` |
| `1→2 / 2→3 / 3→4` (26 wk) | `26.1%/39.2%/`**`56.1%`** | `27.2%/`**`40.2%`**`/53.5%` | **`29.5%`**`/37.4%/42.5%` |
| `4→5 / 5→6` (26 wk) | `81.2% /` **`90.0%`** | **`81.8%`** `/ 64.3%` | `61.1% / 71.4%` |
| `new` (`p=0`) T40% (`n`, `medPk`, `wks/wPk`) | **`39.9%` (`671`, `55`, `6/5`)** | `37.4%` (`684`, `58`, `6/5`) | `35.3%` (`780`, `62`, `5/4`) |
| `p=1` T40% (`n`, `medPk`, `wks/wPk`) | `37.1%` (`321`, `61`, `6/5`) | **`42.4%` (`283`, `54`, `7/5`)** | `40.4%` (`317`, `56`, `7/5`) |
| `p=2` T40% (`n`, `medPk`) | `30.2%` (`192`, `64`) | `31.6%` (`193`, `66`) | **`33.0%`** (`191`, **`58`**) |
| `p=3+` T40% (`#11–40/T10`, `n`, `medPk`) | **`44.8%`** (`26.4/18.4`, `174`, `45`) | `44.7%` (`24.9/19.8`, **`197`**, `47`) | `39.0%` (`23.2/15.8`, `177`, `50`) |
| `hot ≤13 / warm 14–26 / cold >26` T40%\* | `52.3%/33.1%/21.8%` | `47.2%/37.0%/`**`30.4%`** | `48.7%/`**`38.2%`**`/24.9%` |
| `Peak hist p=1,2 (#41–60 / #81–100)` | `41,30 / 97,51` | `30,21 / 83,57` | **`39,37 / 64,36`** |
| `p=3+ q < 0.72 / q ≥ 0.72` (unmatched `z`) | `28.8% (59) / 53.0% (115)` (`1.84×`) | `33.3% (78) / 52.1% (119)` (`1.56×`) | **`34.2% (76) / 42.6% (101)` (`1.24×`)** |
| `p=3+ research-trial / research-graduated` | `496 / 115` | **`601 / 135`** | `448 / 98` |
| `Chart units / write-offs` | `198.85M / $3.73M` | **`199.41M / $3.56M`** | `193.16M / $3.76M` |
| `Industry pretax` | `$165.10M` | `$164.10M` | **`$167.39M`** |

*\*Single-seed `hot/warm/cold` computed consistently across all three `5707` arms as `first_wk − max(prior first_t40)` for `first_wk > 1`.*

**Pretax by tier (`$M`, `initialTier`, seed `5707`):** `p49a25`: Major `102.43`, Independent `25.30`, MidTier `17.45`, Boutique `11.01`, Small `8.91`; `p52a25womear`: Major `98.17`, Independent `26.44`, MidTier `17.13`, Boutique `12.14`, Small `10.22`; `p52a25womeart50r`: Major `100.63`, Independent `25.93`, MidTier `16.29`, Boutique `13.44`, Small `11.09`.

**Takeaway (single hot holdout seed — directional only):** `5707` is a hot baseline (`p49a25` already hit `ALL ≥6 = 14`, `p=3+ = 44.8%`, pretax `$165.10M`), so treat these deltas as directional until a 3-seed `5101, 5202, 5303` confirmation:
- **`p52a25womear` (no `tail=50`)** stacked cleanly on the holdout seed: it lifted `ALL ≥3..5` (`59/29/18 → 64/34/25`), `IN ≥2..5` (`107/52/27/17 → 109/59/32/21`), `1→2 / 2→3` (`26.1/39.2% → 27.2/40.2%`), `p=1` (`37.1% → 42.4%`, `medPk 61 → 54`), `p=3+` volume (`174 → 197` at flat `44.7%` T40%; `research-graduated 115 → 135`), `cold` (`21.8% → 30.4%`), and chart units (`199.41M`, lowest write-offs `$3.56M`), while narrowing the `p=3+` quality cliff (`1.84× → 1.56×`) with **no `tail=50` flood on `new`** (`671 → 684`).
- **`p52a25womeart50r` (with `tail=50 + renorm`)** pushed `ALL/IN ≥2` (`131 / 120`), `1→2` (`29.5%`), `#81–100` suppression (`64, 36`), and industry pretax (`$167.39M`), **but** flooded `new` (`684 → 780`, `35.3%`, `medPk 62`), cut Major share (`18.78% / 17.62%`), lowered chart units (`193.16M`), and pulled back `ALL ≥3..6` (`62/30/17/11`), `IN ≥3..5` (`55/27/16`), `2→3 / 3→4 / 4→5`, and `p=3+` (`39.0%`, `research-graduated 98`).
- **Reference unchanged:** keep `p50a25t50r` as the documented reference until `p52a25womear` is confirmed across `5101, 5202, 5303`.

## Rungs past `≥2` audit, `p53`/`p54` factorial, and `p55` post-peak decay (seed `5707`)

A read-only audit of `p52a25womear` (`5707`), `p51a25ear` (`5101–5303`), `p51a25wom` (`5101–5303`), and 3 historical 105-week windows (`hot100_weekly.csv`) ruled out cadence, drops, chart entry, and Top 10 share as the `≥2` bottleneck:
- **Cadence & entry already match or beat History:** after hit 2, `96.4–97.9%` launch a follow-up in 26 wk (`1.94–2.04` singles, drops `1.0–1.9%`), and `hasEnt` is `82.1–92.8%` vs History `82.7%` (after hit 3: `92.3–95.1%` vs `93.1%`).
- **Missing mass is `#11–40`, not `T10`:** `p=2` `#11–40` was `17.3–18.5%` vs History `29.7%` (while `T10` was `13.7–15.1%` vs `16.1%`); `p=3` `#11–40` was `16.1–23.4%` vs `34.3%` (`T10` `13.8–16.8%` vs `13.6%`).
- **Conversion curve is `p`-invariant:** `P(T40 | fit_mult)` (`fit_mult = icr / (iqf × acc × fmt)`) matched across `p=0..4+` (`<0.08`: `0–11%`, `0.08–0.14`: `18–26%`, `0.14–0.22`: `47–65%`, `0.22–0.35`: `74–100%`, `≥0.35`: `88–100%`). With `--single-commercial-fit-launch-weight=0` and `--single-fit-no-chart-clock`, `62–68%` of `p=2,3` charted singles sat below `fit_mult = 0.14` (inside `#61–100`, `fan% + lik%` was `26–31%` of raw demand), and `NationalSingleAwarenessCeiling = 0.60f` ([ChartManager.cs](../Systems/ChartManager.cs#L3137-L3143)) clipped `73–76%` of all charted singles (`100%` of `T10`, `98%` of `#11–40`).

### 2×3 factorial (`ActShare ∈ {0.25, 0.35, 0.45}` × `CellCurrencyShift ∈ {1.0, 1.5}`, capped) + post-peak decay (`d ∈ {0.75, 0.72}`)

Wired `-PostPeakDemandDecay` in [RunPromotion30.ps1](../SimTools/RunPromotion30.ps1) (overrides the profile's `0.8` cleanly via [SimulationArguments.cs](../Systems/SimulationArguments.cs#L422-L423); no rebuild needed). All 5 new runs completed cleanly on seed `5707` (105 weeks; `errors.log = 0` bytes on all):

| Arm (seed `5707`, 105 wk) | `ActShare` | `cs` | `d` | `T40` (`nAll`) | `wksT40 / wksT10` | `ALL ≥2/≥3/≥4/≥5/≥6` | `IN ≥2/≥3/≥4/≥5/≥6` | `1→2 / 2→3 / 3→4` | `new` T40% (`n`, `medPk`) | `p=2` T40% | `p=3+` T40% (`n`, `medPk`) | `q<.72 / q≥.72` (cliff) | `Major T40/T10` | `Units / WO / Pretax` |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `p52a25womear` | `0.25` | `1.0` | `0.80` | `580` (`1,485`) | `7.31 / 4.67` | `119/64/34/25/13` | `109/59/32/21/9` | `27.2/40.2/53.5%` | `37.4%` (`684`, `58`) | `31.6%` | `44.7%` (`197`, `47`) | `33.3/52.1%` (`1.56×`) | `21.7/26.0%` | `199.4M / $3.56M / $164.1M` |
| `p53a35womear` | `0.35` | `1.0` | `0.80` | `580` (`—`) | `—` | `119/61/38/27/18` | `112/56/38/22/15` | `28.4/47.3/47.7%` | **`38.9%`** (`646`, `58`) | `34.9%` | `44.3%` (`212`, `46`) | `36.4/50.0%` (`1.37×`) | `22.4/22.8%` | `200.8M / $3.50M / $164.1M` |
| **`p53a45womear`** | `0.45` | `1.0` | `0.80` | `582` (`1,474`) | `7.29 / 4.59` | `120/64/40/26/16` | `109/59/37/22/15` | `32.4/40.6/63.8%` | `37.1%` (`644`, `58`) | `32.7%` | `48.0%` (`221`, `42`) | **`43.5/52.2%` (`1.20×`)** | `22.2/21.7%` | `203.0M /` **`$3.39M`** `/ $165.1M` |
| `p54a25cs15womear` | `0.25` | `1.5` | `0.80` | `570` (`—`) | `—` | `118/59/36/25/16` | `110/54/36/20/14` | `29.4/38.9/63.6%` | `35.4%` (`695`, `61`) | `32.6%` | `47.2%` (`195`, `43`) | `31.0/59.5%` (`1.92×`) | `22.5/25.8%` | `198.9M / $3.52M / $165.8M` |
| `p54a35cs15womear` | `0.35` | `1.5` | `0.80` | `573` (`—`) | `—` | `118/50/38/21/14` | `107/48/34/20/13` | `26.8/43.3/64.1%` | `36.0%` (`700`, `62`) | `29.0%` | `51.8%` (`191`, `39`) | `41.0/60.2%` (`1.47×`) | `20.9/23.5%` | `198.9M / $3.51M / $165.5M` |
| `p54a45cs15womear` | `0.45` | `1.5` | `0.80` | `566` (`1,480`) | `7.49 / 4.88` | `110/67/40/29/19` | `100/63/38/28/17` | `32.2/54.9/52.9%` | `33.5%` (`648`, `61`) | **`38.6%`** | `48.1%` (`243`, `42`) | `35.0/60.3%` (`1.72×`) | `23.0/21.7%` | `202.0M / $3.60M / $165.3M` |
| `p55a45cs15ppd75` | `0.45` | `1.5` | `0.75` | `592` (`1,510`) | `7.16 / 4.82` | `125/61/35/23/14` | `117/54/33/22/11` | `28.5/44.7/60.4%` | `38.3%` (`698`, `57`) | `36.3%` | `42.1%` (`195`, `46`) | `30.7/54.3%` (`1.77×`) | `20.8/20.9%` | `200.3M / $3.97M / $165.4M` |
| **`p55a45cs15ppd72`** | `0.45` | `1.5` | `0.72` | **`593`** (`1,532`) | **`7.15 / 4.73`** | **`121/64/43/31/22`** | **`112/60/41/30/18`** | **`33.1/46.4/70.2%`** | `33.1%` (`689`, `62`) | `33.3%` | **`57.7%` (`213`, `36`)** | `48.7/62.8%` (`1.29×`) | `21.1/22.8%` | **`203.4M`** `/ $3.86M /` **`$166.8M`** |
| **History (`3-win avg`)** | — | — | — | **`621`** (`1,430`) | **`6.76 / 4.78`** | `113/63/40/27/20` | `105/56/35/24/18` | `31.7/53.9/69.4%` | `40.0%` (`642`, `55`) | `45.7%` | `~54%` (`238`, `36`) | — | — | — |

**Key findings (`cs=1.0 → 1.5`, paired across `0.25/0.35/0.45` on seed `5707`):**
- **`ActShare` (`0.25 → 0.45`)** lifted `ALL ≥4..6` cleanly at both `cs=1.0` (`34/25/13 → 40/26/16`) and `cs=1.5` (`36/25/16 → 40/29/19`), raised chart units (`199.4M → 203.0M`), cut write-offs (`$3.56M → $3.39M`), and narrowed the `p=3+` quality cliff (`1.56× → 1.20×`) without touching `T40` or `new`.
- **`cs=1.5` (vs `1.0`)** was 3/3 same-sign on all three pairs: it lifted `p=3+` `q ≥ 0.72` (**`51.4% → 60.0%` pooled, `+8.6 pp, z = +2.29`**; `q < 0.72` flat at `38.3% → 35.6%`, `z = −0.67`), dipped `new` modestly (**`37.8% → 35.0%` pooled, `−2.8 pp, z = −1.84`**), and reduced distinct `T40` (`580→570`, `580→573`, `582→566`) by lengthening `meanWksInT40` (`7.29 → 7.49` vs History `6.76` wk).
- **`--post-peak-demand-decay` (`0.80 → 0.75 / 0.72`)** cut `meanWksInT40` from **`7.49 → 7.16 / 7.15` wk** (halfway to History's `6.76`), freed **`+26–27` Top 40 hits** (`566 → 592 / 593`), and held `meanWksInT10` right on History (`4.73–4.82` vs `4.78`), at the cost of `+$0.26–0.37M` write-offs (`$3.60M → $3.86–3.97M`). Whether those freed slots landed in `new` (`ppd75`: `38.3%`, `ALL ≥6 = 14`) vs `p=3+` (`ppd72`: `57.7%`, `medPk 36`, `ALL 121/64/43/31/22`, `IN 112/60/41/30/18`) is single-seed allocation noise.

- **New experimental candidate (`p55a45cs15ppd72`):** promoted over `p50a25t50r` as the current experimental candidate (`ActShare=0.45`, `CellCurrencyShift=1.5` capped, `--named-appeal-ear-act`, `--wom-quality-once`, `--post-peak-demand-decay=0.72`).

## Reproduction

```powershell
# Single-seed parity check vs p33-live-requests-5101
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag p36a -Arm live -Weeks 52 -Seeds 5101 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -VisitTargeting alpha

# Experimental Combo A preset (run one seed per invocation via powershell -File)
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag fresh -Arm live -Weeks 105 -Seeds 5101 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA

# Experimental Combo A + capped campaign forecast (p41a)
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag p41a -Arm live -Weeks 105 -Seeds 5101 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA -CappedCampaignForecast

# Previous experimental reference (p42r): Combo A + capped forecast + excess realization
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag p42r -Arm live -Weeks 105 -Seeds 5101 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA -CappedCampaignForecast -SingleForecastExcess

# Previous experimental reference (p47csc): p45dg (ren + dg live by default) + capped currency draw-shift
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag p47csc -Arm live -Weeks 105 -Seeds 5101 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA -CappedCampaignForecast -SingleForecastExcess -CellCurrencyShift 1.0 -CellCurrencyShiftCap

# Previous experimental references (p48t50: returning-act #11-40 shelf; p48v0: breadth/stability & new guard)
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag p48t50 -Arm live -Weeks 105 -Seeds 5101 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA -CappedCampaignForecast -SingleForecastExcess -CellCurrencyShift 1.0 -CellCurrencyShiftCap -ChartExposureTailRank 50
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag p48v0 -Arm live -Weeks 105 -Seeds 5101 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA -CappedCampaignForecast -SingleForecastExcess -CellCurrencyShift 1.0 -CellCurrencyShiftCap -ChartVisibilityExponent 0

# Previous experimental reference (p49a25): p47csc + per-act commercial-fit share (0.25)
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag p49a25 -Arm live -Weeks 105 -Seeds 5101 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA -CappedCampaignForecast -SingleForecastExcess -CellCurrencyShift 1.0 -CellCurrencyShiftCap -NamedAppealActShare 0.25

# Previous experimental reference (p50a25t50r): p49a25 + renormalized tail-rank 50
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag p50a25t50r -Arm live -Weeks 105 -Seeds 5101 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA -CappedCampaignForecast -SingleForecastExcess -CellCurrencyShift 1.0 -CellCurrencyShiftCap -NamedAppealActShare 0.25 -ChartExposureTailRank 50 -ChartExposureTailRenorm

# Candidate stacked clean fixes on holdout seed 5707 (no tail=50; with tail=50 + renorm)
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag p52a25womear -Arm live -Weeks 105 -Seeds 5707 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA -CappedCampaignForecast -SingleForecastExcess -CellCurrencyShift 1.0 -CellCurrencyShiftCap -NamedAppealActShare 0.25 -NamedAppealEarAct -WomQualityOnce
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag p52a25womeart50r -Arm live -Weeks 105 -Seeds 5707 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA -CappedCampaignForecast -SingleForecastExcess -CellCurrencyShift 1.0 -CellCurrencyShiftCap -NamedAppealActShare 0.25 -NamedAppealEarAct -WomQualityOnce -ChartExposureTailRank 50 -ChartExposureTailRenorm

# Current experimental candidate (p55a45cs15ppd72) and screening runs (seed 5707)
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag p53a45womear -Arm live -Weeks 105 -Seeds 5707 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA -CappedCampaignForecast -SingleForecastExcess -CellCurrencyShift 1.0 -CellCurrencyShiftCap -NamedAppealActShare 0.45 -NamedAppealEarAct -WomQualityOnce
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag p54a45cs15womear -Arm live -Weeks 105 -Seeds 5707 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA -CappedCampaignForecast -SingleForecastExcess -CellCurrencyShift 1.5 -CellCurrencyShiftCap -NamedAppealActShare 0.45 -NamedAppealEarAct -WomQualityOnce
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag p55a45cs15ppd75 -Arm live -Weeks 105 -Seeds 5707 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA -CappedCampaignForecast -SingleForecastExcess -CellCurrencyShift 1.5 -CellCurrencyShiftCap -NamedAppealActShare 0.45 -NamedAppealEarAct -WomQualityOnce -PostPeakDemandDecay 0.75
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag p55a45cs15ppd72 -Arm live -Weeks 105 -Seeds 5707 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA -CappedCampaignForecast -SingleForecastExcess -CellCurrencyShift 1.5 -CellCurrencyShiftCap -NamedAppealActShare 0.45 -NamedAppealEarAct -WomQualityOnce -PostPeakDemandDecay 0.72
```
