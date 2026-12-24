# Follower buying: 45 or LP, and how long fans wait

2026-12-24, branch `claude/follower-buying`. The two LP switches are **on in the game profile**
(control: `--no-follower-lp-fan-split --no-follower-lp-wait`). The player-single switch is off. Code: `Systems/Media/FollowerPatience.cs`.

## What was wrong

| | Rivals' singles | Player singles | All LPs |
|---|---|---|---|
| Fans and casual followers told apart | Yes | Partly | **No**: 0.12 of the young, 0.30 of adults |
| Media followers' order | Spread over 26 weeks | **50/30/20, then nothing** | **50/30/20, then nothing** |

A casual teenage follower (never bought the act) ended up with a rival's 45 about 3.4% of the time and its LP about 9% (1961).

## The switches

| Switch | Default values | What it does |
|---|---|---|
| `--follower-lp-fan-split` | `0.20,0.03,0.47,0.19` | LP order rate for young fans, young casuals, adult fans, adult casuals |
| `--follower-lp-wait` | `4,7` | Weeks by which half the adults and half the young have bought. The order stays open 52 weeks |
| `--player-single-follower-wait` | `4` | A player single's casual followers buy with a 4-week half-life over 26 weeks, counted apart from its returning buyers |

- "Fans" are the act's earned buyers (`ArtistFanbase`), split young/adult at 22 from the stored birth cohorts, capped at the following.
- These rates are what followers *ask* for. Shops then fill about 78% of LP demand in 1960 and 47% by 1965.
- The rates were picked so a typical following asks for about the same total as before. Fan-poor acts ask for less, fan-rich acts more.
- After a disappointing LP, everyone still waiting is less likely to buy. A longer wait exposes more of the order to that.
- An order already open when a switch changes keeps its old rules. Saves without the switches are unchanged.

**Fitted, not sourced.** NORC Report 85 (1961) has no LPs by age. It says 55% of buyers usually wait, not for how long.

## Overlap with the opening-hit audit

`--player-act-recognition` (branch `claude/opening-hit-audit`) gives player singles the full rival response: knows, likes and fans.
Where it covers a single, the order book is skipped and `--player-single-follower-wait` does nothing. If that switch is adopted, this one can go.

## Checks and runs

**Checks (2026-12-24).** `FollowerPatienceChecks` 22 pass. `PlayerFanbaseChecks` 15 pass with the singles switch off and on.
`MediaAtmosphereChecks` passes, but its "promised drummer" test runs on a random seed and fails about 48% of launches with or without this work.
With the switches off, a 52-week run is byte-identical to the unmodified control in the nine files compared.

**Runs.** 104 weeks compared, both LP switches on (`fb106-final-*`) against off (`fb104-ctl-*`):

| | 1001 off | 1001 on | 1002 off | 1002 on |
|---|---:|---:|---:|---:|
| LPs sold, two years | 113.8M | 116.9M | 111.2M | 109.6M |
| Young acts' LPs, week 4 sales as a share of week 3 | 0.38 | 0.96 | 0.43 | 0.86 |
| Young acts' share of LP chart places, 1960 / 1961 | 18% / 13% | 22% / 16% | 11% / 9% | 13% / 12% |
| LPs that charted, 1961 | 210 | 181 | 210 | 181 |

- The week 3 to 4 row covers LPs that charted by week 3, launched in weeks 8-78 (12-31 young LPs an arm).
- LP orders against the old rates: 80% / 87% in 1960, 99% / 102% in 1961. The 1960 gap is the opening world: acts start with few earned buyers.
- A static read of the 1960-65 run `mt65-c3-3003` puts the total within about 10% of the old rates each year, 1961-65.
- Alone, the wait fixes the week 4 drop and slows chart turnover. The split alone does not fix the drop (0.49).
- Not tested: a full run past 1961, and a player single in a live year (these runs have no player label).

Analysis: `SimTools/analyze_follower_buying.py CONTROL ARM`.

## LP chart turnover against Billboard (2026-12-24)

Script: `SimTools/analyze_lp_chart_turnover.py` (same rules for Billboard and for runs made with `--album-chart-history`).

Sources, and their limits:
- **1960:** Billboard's mono Action Albums (best 40 titles on the chart 39 weeks or less), 4 July and 1 August 1960, exactly
  four weeks apart (scans in `SimLogs/Research/album-promo-research`, matched by hand from the scanned text). 32 of 40 titles
  are on both (80%). One summer pair, so a rough mark.
- **1962:** the "New on the Top LP's" lists: 5 new mono titles on 150 places, 4 and 2 new stereo titles on 50 (two issues).
- **From 17 August 1963:** weekly charts in `billboard200-kaggle/raw/billboard-200.db`. **Its weeks from 5 January to
  10 August 1963 are one chart copied over and over; do not use them.**
- **1961 has no weekly source here.**

The 106-week arms above also ran two weeks longer than their controls, so the closure counts are not strictly like for like.
