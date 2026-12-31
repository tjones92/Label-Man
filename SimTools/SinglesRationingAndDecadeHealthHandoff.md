# Singles Rationing & Upstream Demand Calibration Handoff

Branch: `fix/decade-health-1969` (worktree `C:/Project/Label-Man/.claude/worktrees/decade-health-1969`, branched from `perf/decade-runtime` at `9d5e189`).

Status: `--single-demand-scale` is implemented as an **opt-in probe, OFF by default (`1.0`, inert)** in [SingleDemandScale.cs](../Systems/SingleDemandScale.cs) + [ChartSimulator.cs](../Systems/ChartSimulator.cs#L582-L585). Nothing in the default gameplay economy has changed for singles rationing.

---

## Already Settled on This Branch (Do Not Redo)

1. **1969 alternating Top 10 album chart — fixed & unit-tested (`e477f07`)**
   - `ChartManager.AlbumChartUnits`, `RankRawAlbums`, `BuildAlbumRanking`, and `ActNetAlbumPoints` now gate/tie-break on positive chart-counted units (`store + W * rack`) instead of `unitsThisWeek > 0`, preserving zero-sales and `--album-chart-racks=0` exclusions.
   - Five native checks passed (`--gamey-audit-switches-check`, `--rack-jobber-check` 65, `--lp-channel-check` 38, `--retail-purchase-envelope-check` 4044, `--founder-label-check` 20).
   - `ChartAuditRunner.WriteAlbumChartRows` now reads `GetAlbumChartSize(ChartWeekEndingDate.AddDays(-1))`; all 4 sweep arms reported `[]` expansion-week `chartSize` mismatches (eliminating weeks `66`, `187`, `383`).
   - **Still pending:** one full 522-week run on `fix/decade-health-1969` to confirm the 1969 Top 10 drop-off count goes from `404` to `0` end-to-end.
2. **Album chart blend — keep `--album-chart-blend=0.22`**
   - Matched 4-arm 104-week sweep (`acb-sweep-{022,035,050,100}-2002`, seed `2002`): `L=0.22` wins on `#1`s (`10/11` vs Billboard `10/12`), max `#1` run (`12/9` vs `13/10+`), Top 10 debuts (`4/0` vs `~0`), Top 10 breadth (`57/52` vs `~50`), and soundtrack share (`12%/14%`).
   - **Benchmark caveat:** `SimLogs/Research/billboard200-kaggle/album-chart-1963-69.csv` silently dropped Top 10 soundtracks (`1965` averaged only `7.19` rows/week). Always use `SimLogs/Research/billboard-utdata/billboard-200-current.csv` (complete 10-for-10, starts `1967-04-15`) for 1967–69: `lag-1` = `8.97 / 8.77 / 8.87`, `lag-2` = `8.08 / 7.75 / 8.02`, `new/wk` = `1.03 / 1.23 / 1.13`. Against that, `L=0.22` (`9.08 / 9.00` in 1967–68) is right on target.
3. **Flat weekly singles (`2,461,030/wk`) — already fixed in `9d5e189`**
   - Verified in `seasonality-perf-104-2002` (1961): singles vary `2.07–2.70M/wk` (`127.98M/yr`), albums vary `0.88–1.83M/wk` (`66.60M/yr`).
   - Annual cleared totals match the Billboard 1969–70 Buyer’s Guide (`128M` singles vs `129/130/126M`; `131.7/140.6/149.1M` retail LPs vs `133/143/147M`; retail LP share `50.7/52.3/53.8%` vs `50.8/52.4/53.8%`). **Do not raise the purses** just to relieve rationing.
4. **Genre mix:** deferred until the British Invasion expansion.

---

## Problem at Hand: Upstream Singles Demand Inflation & Hidden Shelf Compression

Even though cleared annual singles stay anchored at `128.0M/yr`, upstream singles demand sits **~10–16× above the purse** and grows steadily per record across the decade (`d30-final-2002`, before `9d5e189` seasonality):

| Year | `activeSingles` | Raw / wk (`per rec`) | Serviceable / wk (`per rec`) | Budget / wk | Cleared / Svc | Avg Ration |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1960 | 1,407 | 26.8M (`19,052`) | 18.7M (`13,268`) | 2.38M | 12.8% | 0.267 |
| 1961 | 1,273 | 37.1M (`29,105`) | 26.6M (`20,929`) | 2.46M | 9.2% | 0.156 |
| 1964 | 1,137 | 44.1M (`38,783`) | 30.6M (`26,956`) | 2.46M | 8.0% | 0.124 |
| 1969 | 1,159 | 42.9M (`36,977`) | 31.7M (`27,339`) | 2.46M | **7.8%** | **0.101** |

- `activeSingles` *fell* (`1,407 → 1,159`) while per-record demand nearly **doubled** (`19k → 39k` raw/rec/wk).
- Aggregate singles stay peg-flat at the cap, and retail LP envelope hits `0.0M` unspent in 1967–69 (`storeBefore` grew `68.7M → 139.1M`, front-line rack demand `33.7M → 98.6M`).
- **Related Small-label squeeze** (`d30-final-2002`, 5-year follow-up): unsigned artist supply doubled (`4,040 → 8,311`), yet new Small births deteriorated monotonically by birth year — `1960` (`n=4`): `0%` closed, `$153.8k` med 5-yr gross → `1961` (`n=12`): `50.0%`, `$25.2k` → `1962` (`n=21`): `52.4%`, `$13.6k` → `1963` (`n=23`): `69.6%`, `$8.5k` → `1964` (`n=10`): `80.0%`, `$5.3k`. Opening Smalls still Small at wk 104 (`n=158`) also rose from `29.2%` to `46.2%` closed (`$161.5k → $97.3k`). Tightening rationing (`0.267 → 0.101`) compounds with the 13–19 week cold-start lag.

### Why a Flat `--single-demand-scale` Alone Fails

Week-100 decomposition (`seasonality-perf-104-2002-single-demand-stages.csv`, 1,282 singles, `37.09M` raw / `28.20M` svc / `2.55M` cleared):

| Rank band | Raw (M) | Svc (M) | Clipped by shelf/stock | Cleared (M) |
| --- | ---: | ---: | ---: | ---: |
| Top 10 | 11.15 (30.1%) | 6.30 (22.3%) | **−43.5%** | 0.53 (20.9%) |
| `#11–40` | 13.28 (35.8%) | 10.09 (35.8%) | −24.0% | 0.85 (33.1%) |
| `#41–100` | 7.20 (19.4%) | 6.53 (23.2%) | −9.3% | 0.61 (23.9%) |
| `#101–300` | 3.65 (9.8%) | 3.52 (12.5%) | −3.5% | 0.40 (15.8%) |
| `#301+` | 1.81 (4.9%) | 1.76 (6.2%) | −2.8% | 0.16 (6.3%) |

`totalCapacity` (the store/dept shelf cap in [ChartSimulator.cs](../Systems/ChartSimulator.cs#L821-L828)) was secretly acting as a **Top-10 compressor**. A `#1` hit (`gen_15498`, wk 100) had `1.86M` raw demand (`avgConv = 22.6%/wk` on `1.59M` aware buyers), clipped to `790k` svc, then rationed to `65k`.

Matched 104-week screen on `fix/decade-health-1969` (`e477f07`, seed `2002`, `--album-chart-blend=0.22`, logs `SimLogs/acb-sweep-022-2002` and `SimLogs/sds-{050,025,015}-2002`):

| 1961 Metric | `S=1.00` | `S=0.50` | `S=0.25` | `S=0.15` | Billboard 1961 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Raw / Svc (M) | 1,756 / 1,352 | 933 / 774 | 446 / 399 | 295 / 271 | — |
| Cleared / Svc % | 9.5% | 16.5% | 32.0% | 47.3% | — |
| Avg ration factor | 0.161 | 0.265 | 0.460 | 0.630 | — |
| Region-wks unspent (of 364) | 0 | 0 | 0 | 4 | — |
| Physical backorders (M) | 568.0 | 219.1 | 60.4 | 34.1 | — |
| Hot 100 ent/wk / distinct | 13.44 / 770 | 13.90 / 773 | 15.08 / 797 | 16.33 / 859 | 14.37 / 783 |
| `#1`s / longest `#1` | 21 / 4 | 17 / 7 | 15 / 7 | 17 / 7 | 22 / 7 |
| **`#1` avg weekly units** | **67,810** | **113,083** | **147,832** | **146,431** | — |
| **`#1` share of chart units** | **3.50%** | **5.63%** | **7.20%** | **7.07%** | — |
| **`#1` med lifetime units (k)** | **763** | **1,145** | **1,305** | **1,400** | *(target ~800)* |
| Major-family share % | 37.8% | 34.4% | 45.3% | 44.6% | — |
| Small entries / Top 40 | **55 / 26** | **47 / 10** | 61 / 16 | 65 / 18 | — |
| Store LP (M) | 66.6 | 67.0 | 65.9 | 63.4 | 68 |
| Opening Small closed wk 104 | 23 (10.2%) | 25 (11.1%) | 34 (15.0%) | 25 (11.1%) | — |

Lowering `conversionRate` evenly drops `#11–300` straight down while Top 10 hits stay near/above the shelf cap — doubling `#1` volume and squeezing Small labels’ Top 40 share. Even at `S=0.15`, only `4/364` region-weeks leave unspent singles budget.

---

## Downstream Unscaled Readers to Account For

Before adopting any lower `rawDemand` scale:
- **Shelf cap:** [ChartSimulator.cs](../Systems/ChartSimulator.cs#L821-L828) (`totalCapacity`, `1.5f` top-20 boost).
- **Restock triggers/amounts:** [ChartManager.cs](../Systems/ChartManager.cs#L2832-L2891) (`CalculateRestockDemandSignal`, `CalculateRestockAmount`, `data.rawDemandThisWeek > data.unitsInStores * ...`).
- **Regional breakout score:** [ChartManager.cs](../Systems/ChartManager.cs#L3279) (`CalculateBreakoutVolumeInput`: `(rawDemandThisWeek - 150f * scale) / (3500f * scale)`).
- **Local lifecycle intro:** [ChartManager.cs](../Systems/ChartManager.cs#L3301) (`localUnits >= 150f * GetRegionalDemandScale(region)`).
- **Local signals when reading demand:** [RegionalAudience.cs](../Systems/RegionalAudience.cs#L85), [line 119](../Systems/RegionalAudience.cs#L119).
- **Fan attachment priority:** [ChartManager.cs](../Systems/ChartManager.cs#L2184-L2196) deducts `attachmentPriorityUnits` straight off the top of the singles budget *before* proportional rationing — verify its share of the budget doesn’t crowd out anonymous demand as broad demand drops.

---

## Suggested Starting Plan for Astra

1. Measure the exact `attachmentPriorityUnits` share and shelf-clipping profile at `S=1.00 / 0.50 / 0.25 / 0.15` (add a small `single-demand-stages` capture on 1–2 weeks if needed).
2. Prototype **coupled** scaling (or a softer top-of-chart curve / `exposure` / `BASE_PURCHASE_RATE` split): scale `rawDemand` together with the shelf cap and the `150f` / `3500f` breakout/lifecycle/restock thresholds so `#1` stays near `~800k` lifetime, Small Top 40 share doesn’t collapse, and `avgRation` lands in a healthier band (e.g., `0.40–0.80`) with realistic backorders.
3. Also check what drives per-record raw demand doubling from `19k` (1960) to `39k` (1964) (`awareBuyers` / `knows` / `likes` / `fans` growth vs `BASE_PURCHASE_RATE = 0.07f`).
4. Keep changes opt-in and test at 104 weeks (2 seeds) first, then run a full 522-week decade verification (3 seeds for any default adoption) — which also closes out the end-to-end verification of `e477f07` on 1969 album chart continuity against `billboard-utdata`.

### Reproduce the Probe

```powershell
# PowerShell (from fix/decade-health-1969 worktree, --single-demand-scale defaults to 1.0 = off)
$env:DOTNET_gcServer = '1'; $env:DOTNET_GCHeapCount = '4'
$godot = 'C:/Users/grohl/Downloads/Godot_v4.7-stable_mono_win64/Godot_v4.7-stable_mono_win64/Godot_v4.7-stable_mono_win64_console.exe'
$flags = @(
    '--default-simulation-profile', '--lean-probe', '--profile-performance',
    '--musician-work', '--rehearsal-room', '--real-tours', '--live-fans',
    '--support-slots', '--work-the-tour', '--hard-road', '--shows-in-town',
    '--late-sixties', '--ai-live-growth', '--ai-line-up-tightness', '--ai-touring',
    '--writer-growth', '--log-band-life-members', '--small-label-finance',
    '--album-chart-blend=0.22', '--single-demand-scale=0.50'
)
& $godot --headless --path . SimTools/ChartAuditRunner.tscn -- --run=sds-repeat --weeks=104 --seed=2002 @flags
```
