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

## Reproduction

```powershell
# Single-seed parity check vs p33-live-requests-5101
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag p36a -Arm live -Weeks 52 -Seeds 5101 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -VisitTargeting alpha

# Experimental Combo A preset (run one seed per invocation via powershell -File)
powershell -ExecutionPolicy Bypass -File SimTools/RunPromotion30.ps1 -RunTag fresh -Arm live -Weeks 105 -Seeds 5101 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA
```
