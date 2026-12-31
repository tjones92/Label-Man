# Town hits: design

2026-12-24. **Design approved by the author. Phases 0 and 1 are built and on by default; phase 2 is built and on by default (see the results sections).** Evidence: `RegionalHitLifecycleAudit.md`.

## What it is for

A small label should break at home, then next door, then nationally. Today it can't: sales are counted in seven big regions, so the first list a record can
make is already as hard as the Hot 100, and the player's records count as known everywhere from day one.

What the player should see:

- A first 45 sells to a few kids at local shops. With work it might reach #14 in Memphis, and that place is worth something in the next town.
- A rival label in the same town is one place above. In another town, a small label's single has just gone Top 10, and the paper says so.
- A flop hurts, and it isn't the end.

**Approved by the author:** town Top 40s, a Breakouts box, stronger home-first for the player, rivals listed on town charts, the player included in the local
systems it skips. A small rise in the Majors' share is acceptable.

## Order of work

| Phase | What | Who it moves | Switch |
|---|---|---|---|
| 0 | Keep city reach in ordinary saves | Rivals, after a load only | none (fix) |
| 1 | The player joins the local systems | Player | `--player-local-reach` |
| 2 | Town charts and the Breakouts box | Nobody (views) | `--town-charts` |
| 3 | A town place opens doors for the player | Player | `--town-place-counts` |
| 4 | Rivals act on their own local hits | Rivals | `--rival-town-hits` |
| 5 | Stations and buyers read the town, for everyone | Rivals and player | `--town-demand` |

Each phase is off until its checks pass, and each can stand alone if the next is dropped. Phases 1 and 3 need `--player-record-reception`. It and phase 1 have been on by default since 2026-12-24.

## Phase 0: keep city reach in saves

`CityReach` holds which of 38 places (31 cities, 7 remainders) each rival single has reached. Only the test checkpoints save it (`WorldSaveData.cs`). A single with no state counts as fully reached
(`CityReach.Fraction`, `CityReached`), so **loading a normal save appears to open every live rival single everywhere at once**. That is from reading the code; confirm it with a save, load and compare before fixing.

Fix: write the reached places and exposure in every save. Older saves without them behave as now.

## Phase 1: the player joins the local systems

The systems below skip player records today. Removing the check isn't enough, because each starts from a rival label's territory. The player's starting points must be things the player has done.

**A town is reached for a player single when any of these is true:**

1. It is the label's home town.
2. A station there holds a copy (`servicing`).
3. People there have bought it from shops or tables the player supplies (`CopiesBoughtIn`).
4. A wholesale house carries the line in that region. Its towns all open, as a rival's do.
5. It spreads there: the existing weekly spread by sales standing and road distance.
6. It makes the national Top 40, which opens everywhere, as for rivals.

Rivals also get every town within 250 road miles of home free. **The player doesn't**: those are the towns the player can drive to.

| System | Now | For the player |
|---|---|---|
| City reach (`CityReach.Launch`) | Skipped, so reached everywhere | Rules above |
| Arrival hold (`RegionalAudience.HoldUntilArrival`, `TryArrive`) | Skipped | A region waits until it is home, has a line, or a station there holds a copy (`HasWorkedMarket`); the existing triggers also open it |
| Home and following boost at release (`ApplyLaunchDeposit`) | Skipped | The same sums, from the act's home and the crowds it has really drawn |
| Campaign focus (`PrepareCampaignAudience`) | Skipped | Same rule, once regions can be held |
| Local promotion (`LocalPromotion.Shifts`) | Skipped | Footprint = home region, plus regions where the player or staff have visited a station or shop in the last 4 weeks |

Things that must hold:

- **No free sales.** Player records still reach shops only through a line (`ChartManager.cs:2461`), and trunk sales stay exactly as they are.
- **No double credit.** `PlayerDesk.LocalFollowing` already helps counter sales. The release boost feeds the public's awareness instead; check that one live date isn't paid twice on the same copy.
- **Local promotion moves sales, not adds them.** It keeps a record's national total, so it can only bring copies home.

**Home first, tightened** (`PlayerDesk.LinePitch.cs`). Today 500 copies in any region, or a breakout score of .25, removes a distant house's doubt; that came too easily in the openings. In phase 1 the 500 copies must be sold
within 8 weeks and the breakout score stops counting. Phase 3 then replaces the copy count with a town place.

## Phase 2: town charts and the Breakouts box

### Whose copies count in a town

New class `TownSales`. After each settled week, for each live single:

- **Wholesale copies** in a region are divided over its places. A place's weight = population × taste for the genre × reach (1 if reached, .25 if not) × home pull.
- **Home pull** starts high in the act's or label's home town and fades with age. It is the one invented number here. The audit's paper model used a 3.5-week fade.
- **The player's trunk copies** are not estimated: they go to the town where they were sold. Today only the region is kept (`CountRegionalTrunkSale`), so the row gains a city.

A region's places always add up to the region's own total. The split creates no copies and moves none.

**Try it without home pull first.** City reach may already localize enough; by population alone, 98% of town-list records were on the Hot 100 at some point.

### The list

- Score = copies, plus up to 25% more for airplay on that town's own stations. Copies must carry it: about 65 stations cover 31 towns, and only some are Top 40.
- **As many places as records with 10+ copies that week, up to 40.** Billings gets a list of about 20, New York a full 40. One rule, no town sizes to tune.
- Ties break on record id. No random numbers.
- Saved: the last 4 weeks of lists, and each player single's best place in each town.

### Where it is read

- A **TOWN SURVEY** tab beside Regional Action in the trades. It can be read for the home town, the town the player is in, and towns where the player knows a DJ.
- Local acts and labels are marked, so the rival down the street stands out. Copies are shown only for the player's own record, as now.
- A station's DJ mentions a place his town really printed.

### Breakouts box

Replaces `AddBreakoutNews`, which lists only records already on the Hot 100.

- Up to 10 singles, each with one town, that stand in a town's Top 20 and are not on the Hot 100. New ones first, then the highest placed.
- The player's records qualify on the same terms.
- The paper model found 4-7 new independent candidates a week. Billboard's box averaged about 7 records, and half later charted.

### What stays honest

Rivals' town sales are an estimate from their regional sales, and nothing in the simulation reads them in this phase. You can lose a place to a rival, but not a buyer. Station playlists have limited places, so that contest is already real.

## Phase 3: a town place opens doors

Each of these replaces a breakout-stage test **for the player only**. `AiMasterDeals` keeps its own.

| Door | Rule |
|---|---|
| **Wholesale house elsewhere** | Doubt (`LineHold`) falls with the best place: Top 40 half, Top 20 most, Top 10 all. Next door counts in full, further away 60%, as now. A Hot 100 place still clears it. |
| **DJ in another town** | A printed place in a town within 250 miles counts like `TownSales01` does for his own. Bringing the survey is a line in the pitch. |
| **Payment** | A house pays sooner on a single in its region's town Top 20: 8 weeks instead of 12-18. |
| **Master buyers** | A Top 20 place brings a call, and the offer rises with places held, not breakout markets. Advances stay in today's $150-1,500 range: the research found no typical figure. |
| **One flop** | No rescue money. Faster payment and a sellable local hit are the help. The game should also tell a new player that invoices can be sold. |

A place counts while it is on the list and for 4 weeks after, so an old hit doesn't open doors for ever.

### Phase 3 results (2026-12-24)

Built behind `--town-doors`, on by default since 2026-12-24 (`--no-town-doors` turns it off), in `Systems/PlayerDesk.TownDoors.cs`. A printed place is graded for the disc jockey as for the house (half, most, all). "Places held" for a master buyer is read as markets where a town
has the record Top 20. `TownDoorsChecks` passes 22; `MasterDealChecks` pins the switch off. 37 paired openings, 182 days:

| Measure | Off | On |
|---|--:|--:|
| Ordinary openings closed (16) | 8 | 7 |
| Ordinary openings, median cash | -$79 | -$73 |
| Strong openings closed (21) | 1 | 1 |
| Strong openings that chart | 5 | 5 |
| Strong openings, median cash | $463 | $586 |
| Chart peaks | 14, 25, 53, 62, 68 | 12, 25, 52, 53, 66 |

11 ordinary and 13 strong runs are unchanged. Cash moves most in runs that charted (faster payment): $43k to $88k, $11k to $41k, $5.6k to $15k. Wholesale lines placed do not rise in strong runs (117 both).

## Phase 4: rivals act on their local hits

- **Deals:** `AiMasterDeals.PickupMarkets` also accepts a home-town Top 10 held in the last 4 weeks.
- **Growth:** a small label with a home-town Top 20 may place that record with a house in one neighbouring region. The house's ordinary capacity and terms apply.

This is what makes a neighbour's rise real. It changes who gets hits, so it ships only on the full rival tests below.

### Phase 4 results (2026-12-24)

Built behind `--town-rivals`, **on by default** since 2026-12-24 on the author's call (`--no-town-rivals` turns it off). Town lists are then kept with no player too. A new neighbouring-market line is an ordinary label-wide line, Small and Boutique labels only, one keyed roll per record. Eight paired 52-week runs
(`SimTools/run-town-rivals.sh`, `score_town_rivals.py`; independents = Independent + Boutique + Small):

| Guard, mean of 8 | Off | On | Limit |
|---|--:|--:|---|
| Majors' share of all singles | 27.3% | 27.5% | 28-34% |
| Independents' Top 40 records | 178.6 | 183.4 | no more than 5% fewer |
| Label closures | 15.9 | 16.8 | no more than now |

Per seed closures change by -1 to +4. About 98 town lines and 1.6 town pickups a year. **The four five-year pairs are not run** (stopped at the author's request): the switch ships without them, with closures slightly over the guard.

## Phase 5: town-level sales, only if wanted

Stations would read their own town's rank instead of the region's, and spread to the next town would use the town's standing. This is the deepest version and the riskiest. City reach alone, on today's game, moved the Majors' share of
all singles +2.4 and +3.2 points and cost independents 14 and 34 Top 40 records in two worlds. Decide after living with phases 1-4.

## Checks

**Every phase**

- With the switch off, runs are byte-identical to before. For phases 1-3, a run with no player is byte-identical with it on too.
- Save, load and continue gives the same weeks as not saving.
- Weekly time is measured with a full late-decade world. Phase 2 ranks every live single in 31 towns.

**Phase 1 and 3: openings** (`run-opening-hit.sh`, same 16 ordinary and 20 strong worlds, switch off and on)

| Measure | Now | Want |
|---|--:|--:|
| Player's copies sold in the home region | about 25% | over half in the first 8 weeks |
| Ordinary openings closed in 182 days | 8 of 16 | no more than now after phase 1; fewer after phase 3 |
| Strong records that chart | 7 of 20 | not clearly fewer |
| Trunk copies per single | median 194 | unchanged |

**Phase 2: lists**

| Measure | History | Paper model |
|---|--:|--:|
| Town-list records that never chart nationally | up to 16.5% (leans high) | 4-5% |
| Two towns' Top 10s shared | 39% | 27-46% |
| Breakouts that later chart | 51% | about 50% |

Report these; don't tune home pull until they all match, because the history covers five cities and no Southern one.

**Phase 4 and 5: rivals** (paired seeds with the switch on and off: 8 for one year, then 4 for five years)

| Guard | Limit |
|---|---|
| Majors' share of **all** singles, off-chart lines included | 28-34% (history about 32%, today about 30%) |
| Independents' Top 40 records | no more than 5% fewer |
| Label closures | no more than now |
| Records that make the national Top 40 | largely the same songs. Report the overlap against the overlap between two unrelated reshuffles |

## Phase 0 and 1 results (2026-12-24)

Phase 0 is done (city reach is kept in every save). Phase 1 (`--player-local-reach`, which needs `--player-record-reception`) is built. The author turned both on by default; `--no-player-local-reach` and `--no-player-record-reception` turn them off. Paired openings, tag `lr`:
16 ordinary and 21 strong worlds, 182 days, staggered, both arms with `--player-record-reception --player-act-recognition`.

| Measure | Off | On | Want |
|---|--:|--:|---|
| Home-region share, median single, ordinary | 57% | 78% | over half |
| Home-region share, median single, strong | 30% | 61% | over half |
| Ordinary openings closed | 8 of 16 | 8 of 16 | no more than off |
| Strong records that chart | 6 of 21 | 5 of 21 | not clearly fewer |
| Copies sold outside the wholesale houses, median single, ordinary / strong | 224 / 405 | 227 / 426 | unchanged |
| Median cash at the end, ordinary / strong | -$108 / $383 | -$79 / $463 | |

Home share is over the whole 182 days, not the first 8 weeks as the check asks (the runs do not keep region sales by week), and it is by region, not town.
Weighted by copies it is 41% to 62% (ordinary) and 23% to 37% (strong): the biggest sellers still sell mostly away from home.
The one record that lost its chart place with the switch on was at #98. A 12-week world with no player is byte-identical with the switch on. The save round trip and line-pitch checks pass with it on. Weekly time was not measured.

## Phase 2 results (2026-12-24)

Built behind `--town-charts`, on by default since 2026-12-24 (`--no-town-charts` turns it off): `Systems/TownSales.cs`, the TOWN SURVEY and BREAKOUTS tabs, the paper's box, and a line from a DJ whose town printed the record.
Checks: `SimTools/TownChartsChecks.tscn`. One world (seed 1001), 30 weeks, **no home pull**:

| Measure | History | Paper model | Built |
|---|--:|--:|--:|
| Town-list records that never chart nationally | up to 16.5% | 4-5% | 10.1% |
| Two towns' Top 10s shared | 39% | 27-46% | 45% |
| Breakouts that later chart | 51% | about 50% | 50% (14 records) |
| Breakouts box per week | about 7 | 4-7 new | 0.7 rows |

- The first three are close enough that home pull was not added. The box is far thinner than Billboard's; home pull is the obvious lever if that matters.
- The box takes records that have **never** been on the Hot 100, not merely those off it this week.
- The town step takes about 8 ms in a week of about 3 s (early 1960; a late-decade world was not timed). The survey adds about 350 KB to a save.
- A 12-week world with no player is byte-identical with the switch on. The DJ's line is not covered by a check.

### Home pull, tried (2026-12-24)

`--town-home-pull=WEEKS`, on at 3.5 by default (`--town-home-pull=0` turns it off). In the home town's own region the home town takes exp(-age / WEEKS) of what its neighbours would have had. Sales are identical with and without
it, so each world is its own control. 30 weeks, seeds 1001 / 2002 / 3003; the one-week fade ran on 1001 only.

| Measure | History | Off | 1 week | 3.5 weeks |
|---|--:|--:|--:|--:|
| Records listed anywhere that never chart (each counted once; not comparable with history) | | 10-12% | 26% | 40-45% |
| Two towns' Top 10s shared | 39% | 41-45% | 44% | 35-40% |
| Breakouts that later chart | 51% | 50-80% (10-14 records) | 49% | 42-54% |
| Breakouts box per week | about 7 | 0.6-0.8 | 3.5 | 9.5-10 |
| Local records among town Top 10 places | | 8-9% | 9% | 16-19% |

**Never charting, counted as the history counts it** (one line per town and record; lines first listed by week 28 of 40, so each had 12 weeks to chart):

| Lines that never chart | History | Off | 1 week (1001) | 3.5 weeks |
|---|--:|--:|--:|--:|
| Town Top 40 | 16.5% | 1.4-2.2% | 3.4% | 5.1-5.8% |
| Top 20 | 8.9% | 0.1-0.4% | 1.0% | 2.6-3.7% |
| Top 10 | 5.7% | 0.0-0.1% | 0.4% | 1.9-2.6% |
| Los Angeles, Chicago, Minneapolis, New York | 16.5% | 0.9-1.8% | 2.0% | 2.5-3.5% |

The game matches the paper model (2-3% off, 4-5% at 3.5 weeks). Every setting is below history, which itself leans high. The earlier 40% counted each record once across all towns.

### Other levers on never-charting lines (2026-12-24)

`TownChartsChecks --levers` ranks the same weeks several ways. Averages of seeds 1001 / 2002 / 3003, 40 weeks, home pull 3.5. Fade N: after four weeks a record's score is
multiplied by exp(-(age - 4) / N). Sales are untouched.

| Measure | History | Now | Fade 8 | Fade 4 | Fade 3 | Fade 2 |
|---|--:|--:|--:|--:|--:|--:|
| Town Top 40 lines that never chart | 16.5% | 5.4% | 8.0% | 11.2% | 13.5% | 17.7% |
| Top 20 | 8.9% | 3.0% | 4.9% | 7.2% | 8.7% | 11.8% |
| Top 10 | 5.7% | 2.2% | 3.7% | 5.6% | 6.9% | 9.1% |
| Places 31-40 held by one | 14.4% | 6.7% | 9.6% | 12.8% | 14.9% | 19.3% |
| Weeks a line stays listed | 4.5 | 7.1 | 6.7 | 6.2 | 5.9 | 5.3 |
| Weeks, Top 10 lines | 7.2 | 10.5 | 10.0 | 9.4 | 9.0 | 8.2 |
| Two towns' Top 10s shared | 39% | 38% | 37% | 36% | 35% | 35% |
| Breakouts that later chart | 51% | 48% | 45% | 47% | 46% | 44% |

Fade 3 was turned on by default on 2026-12-24 (`--town-fade=3`; `--town-fade=0` turns it off). The box stays at about 10 a week under every setting. Airplay weight (1 or 3 for 0.25), marking down unspun records and zero weight for unreached places left the Top 40
figure at about 5%. History weeks-listed figures are from `SimLogs/regional-hit/surveys.pkl`.

## Decisions (author, 2026-12-24)

1. **Towns near home do not open free for the player.** Driving to them is the early game. Rivals keep their 250 miles.
2. **Town charts the player can read:** the home town, the town the player is in, and towns where the player knows a DJ. The Breakouts box covers the rest.
3. **A house pays in 8 weeks** for a single in its region's town Top 20. It is the number here most likely to need changing after the openings.

`--player-record-reception` went on by default with phase 1.

## Risks

- **Openings get harder before they get better.** Phase 1 cuts far-away sales and phase 3 brings the rewards. Don't ship phase 1 alone if closures rise.
- **Small towns may be too easy.** Billings' #10 is about 25 copies a week. A Billings place should impress a Billings house more than one in Denver; if it proves too strong, scale proof by the town's list length.
- **Big towns may be too hard.** New York's #40 is about 1,230 copies a week. That matches history, where WABC's list was close to the national one. The opening screen should say so.
- **Quiet towns stay quiet.** The median town has about three active labels. More local labels would fill them, and would move rivals' results, so that is a separate question.
