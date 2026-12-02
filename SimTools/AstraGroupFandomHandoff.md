# Opening youth groups chart *more* when their fandom is cut: handoff for Astra (2026-12-01)

Branch `player-experience`. Nothing is committed: the changes below sit in the working tree next to the author's uncommitted
player-experience work. Run logs (startup `OPENING_CAREER` lines) and the analysis scripts are in
`SimLogs/group-fandom-handoff/`. The CSVs are in `SimLogs/<run>-*.csv`.

## The problem

In a first-week playtest, a vocal group formed in 1955 walked into January 1960 as a current Superstar, with four #1s in
1957-59, and charted high in week 1. The author holds that 1950s youth groups were short-lived fads: one or two years of national
hits, and the name faded fast. (The Platters, Coasters and Drifters are the exceptions.) The author asked for group fandom and
hype to be modelled in the opening prewarm.

The prewarm change does what it says. But in 104-week runs, **opening star groups chart more in 1960 with it on**, and they only
sometimes fall back in 1961. Two distortions in how a big following converts to sales explained part of that; both are fixed
behind switches. What remains comes from the group change itself.

**The author's question for you:** how should youth-group fandom behave so that a 1957-58 group is hot at its height and then
fades by 1961-62 faster than a solo act? And is anything else in the sales engine still rewarding acts with smaller followings?
The aim is behaviour, not a tax on groups: fans of a group follow the records more than the people, so their loyalty should
decay faster.

## What is built (all in the stature-fanbase-v1 game profile; each has a `--no-` control)

| Switch | Files | Does |
|---|---|---|
| `--opening-group-fandom` | `Systems/OpeningCareers.cs` (rules and constants), `OpeningCareerService.cs`, `Media/MediaAtmosphereService.Following.cs`, `Media/MediaAtmosphereService.Fans.cs`, `ArtistFanbase.cs` | Applies to youth groups: Band, Trio or VocalGroup with `TeenFit` ≥ 0.65 (R&B and up); duos excluded. At Star/Superstar rung, the group's national debut is redrawn to 1957-58, its arc is 1.5 years wide, and its #1s are capped at the archetype's ordinary maximum. For every youth group, in the prewarm only: replayed public recognition half-life 104 weeks (solo ~277), opening following keeps 0.5 a year (solo 0.75), opening `ArtistFanbase` half-life 1.5 years (solo 3), teen attachment ×0.6. Members' personal fame is untouched. |
| `--organic-sales-clock` | `Systems/OrganicSalesClock.cs`, `ChartSimulator.FinalizeWeeklySales` / `UpdateMomentum` / `GetSalesSupportRatio`, `ChartManager` settlement | A record's momentum (week-on-week unit change, a 0.8-1.5× demand multiplier), its `weeksSincePeakUnits` clock and its sales-support ratio read total units minus the regions' `settledFollowerUnits`. New saved fields: `organicUnitsThisWeek`, `organicUnitsPreviousWeek`, `peakOrganicUnits`. |
| `--advance-orders-sell-through` | `Systems/AdvanceOrderSellThrough.cs`, `MediaAtmosphereService.StockAdvanceOrders`, `ChartManager` (saved `RegionalSingleSellThrough`) | A single's advance copies = fan intent × the region's singles sell-through in its last clearing (cleared / serviceable; 10-30% in 1960). Before this, the whole three-week intent was stocked. LP advance orders are unchanged. |

Checks: the build passes, `--simulation-arguments-check` passes (308 flags), and a 12-week `SaveLoadRoundTripRunner` passes
with all three on. `OPENING_CAREER` log lines now also print `type`, `formed`, `recognition` and `youthGroup`.

## What is measured (don't redo)

Runs: 104 weeks, `--default-simulation-profile`, seeds 1001 and 1002, unless noted. "Group stars" = youth groups at Star or
Superstar rung (7-8 acts a seed); "solo stars" = the other Star/Superstar opening acts (~21).

**1. The prewarm change works as designed** (two-week runs). Star-rung youth groups debut 1957-58 instead of 1948-57, and their
opening recognition falls ~0.47 → ~0.31. Solo acts are byte-identical.

**2. Without the fixes, the group switch inverts** (`ogf104-{off,on}-{seed}`). Opening star groups' 1960 Top 10 weeks went
9 → 23 and 16 → 45, and their #1 weeks 0 → 4 and 2 → 14. Launch awareness didn't move (0.753 → 0.758), so the lift is not in
the launch.

**3. Cause A: a big following made its own singles look like fading hits.** Fans buy 50/30/20% over the first three weeks, so
week 1 became the record's sales peak, momentum turned negative, and the post-peak decay
(`--post-peak-demand-decay=0.8`, grace 1) began in week 3. The same groups' charted 1960 singles, both seeds pooled:

| | Median fan intent | Sales peak in week 1 | Top 10 | Median units |
|---|---|---|---|---|
| Big followings (switch off) | 104k | 77% | 13.5% | 39k |
| Smaller followings (switch on) | 76k | 51% | 28% | 92k |

Example (seed 1001, `artist_02445`, second single): a 188k book, all 188k stocked, opened #50 at 14k units, momentum went
negative from week 2, and it died at 33k. The paired single with 88k stock kept setting new highs and sold 715k.

**4. Cause B: advance stock killed the stock-out signal.** The singles purse clears only 10-30% of serviceable intent, fans'
included, so most advance copies never sold. A shelf that never empties raises no unmet demand, and unmet demand is what the
breakout pass reads. Single-seed 1960 attribution (seed 1001, group switch off; `--weeks=56`, scored on 1960 singles):

| Arm | Group stars Top 10 | Group stars median units | Solo stars Top 10 | Solo stars median units |
|---|---|---|---|---|
| Baseline | 15% | 33k | 24% | 61k |
| `--organic-sales-clock` | 24% | 119k | 22% | 98k |
| + `--advance-orders-sell-through` | 4.5% | 57k | 29% | 143k |
| `--follower-demand-no-advance-stock` (benchmark) | 44% | 275k | 23% | 86k |

`--follower-demand-no-purchase-intent` can't run under the profile: `--follower-recruit-from-new-buyers` requires intent.

**5. Group switch off → on, with both fixes** (`ast104-{nogrp,grp}-{seed}`):

| Group stars | Seed 1001 | Seed 1002 |
|---|---|---|
| 1960 Top 10 weeks | 4 → 33 | 14 → 35 |
| 1960 singles reaching Top 10 | 1/22 → 7/20 | 5/20 → 6/19 |
| 1961 Top 10 weeks | 21 → 26 | 41 → 34 |
| Launch awareness (1960 singles) | 0.73 → 0.83 | 0.74 → 0.73 |
| Artist momentum at launch | 0.39 → 0.54 | 0.40 → 0.43 |
| Public recognition at launch | 0.51 → 0.45 | 0.53 → 0.36 |

Turnover doesn't move across any of these arms: ~110-127 Top 10 records a year, 4.1-4.9 weeks each. Major-label Top 10 share
and CR4 swing ±5-10 points between arms on reshuffle alone, in both directions.

**6. Fix-on vs fix-off, group switch on** (`osc104-{seed}` vs `ogf104-on-{seed}`, organic clock only): turnover is unchanged.
Major Top 10 share went +9.5, +4.6, +3.5 and −2.1 points. That fits Majors holding the biggest followings, but it is not
confirmed.

## What is left (my reading, not checked against history)

1. **The group switch raises opening momentum.** `OpeningCareerService.DeriveMomentumAndReputation` sets momentum from hits in
   the last two years. Packing a group's run into 1957-59 puts more of its hits there, so momentum goes up. Momentum carries
   weight 0.5 in `SimulatedArtist.GetNewReleaseAwarenessBonus`. Recognition, the term the switch cuts hardest, carries 0.115
   (`ArtistRecognitionService.MaxAwarenessLift`). Reputation carries 0.3, and hype adds 0.3 × `HitActHype`. A group at the
   height of a fad being hot in 1960 is defensible. The missing half is the fade.
2. **No fade after January 1960.** Live decay is type-blind: `ArtistRecognitionService.DecayRegistryForWeek`, the artist
   momentum half-life (`--artist-momentum-half-life=52`), `ArtistFanbase` (half-life 104 weeks), the `MediaFollowing` drift and
   silence losses, and `HitActHype` (26-week half-life) all treat a group like a solo act. So a group formed after 1960 also
   keeps its fans like a solo star. The author's "groups were short-lived" is not modelled anywhere live.
3. **Sell-through sizing hurt groups in the one seed tested.** Opening star groups fell to 1/22 Top 10s in seed 1001 under
   `--advance-orders-sell-through`, while solo stars improved. That is n = 22 and a reshuffled world, but the direction is
   worth a look. Groups' following is younger (`YoungBuyerShare`). Is youth intent rationed differently from adult intent
   in the purse?
4. **Stock-outs as the climb engine.** With no advance stock, group singles open at 1.5k units with 9k unmet demand, then
   climb to 22k a week by week 8 with 110k unmet. A record that can't be bought grows faster than one on the shelf. Is
   `unitsBackordered` / `unmetRegionalDemand` → breakout (`ChartManager` breakout pass, `CalculateRestockDemandSignal`) a cliff
   that rewards stock-outs too much? This reaches past groups.
5. **The tail rule and fan books.** `ChartTailProbe` was calibrated before follower demand went causal (CelebrityFanbase
   Phase 4). The organic clock fixes its input, but the 0.8 / 0.92 rates may want rechecking against history with fans in.

## Standing decisions (the author's)

- The opening prewarm must show group fandom and hype. Youth groups were short-lived fads.
- The author judged two paired seeds enough to read these effects, because they are large. Turnover and shares are still
  noisy on two seeds (the existing guidance is 8 seeds for Top 10 shares; see the 3-seed SE note in memory).
- The author kept `--opening-group-fandom` in the profile while the fixes went in ("Only the fix").
- Closures earned, no taxes or hand-tuned handicaps (standing project rule).

## How to reproduce

```
<Godot_console> --headless --path . SimTools/ChartAuditRunner.tscn -- --default-simulation-profile --weeks=104 --seed=1001 --run=<name> [--no-opening-group-fandom] [--no-organic-sales-clock] [--no-advance-orders-sell-through]
```

About 6-11 minutes a run alone. Two at once on this 7.4 GB machine paged and took ~25 minutes. Scripts take the log directory as
the first argument: `arms.py <logdir> <runs...>` (1960 singles by act class), `launch.py` / `launch2.py` (launch inputs),
`unmet.py` (weekly signals), `ast.py` / `osc.py` / `score104.py` (paired yearly tables), `peract.py` (per-act singles),
`intent.py` (fan intent bins). Python 3.14 + pandas is at `%LOCALAPPDATA%\Programs\Python\Python314\python.exe`.
