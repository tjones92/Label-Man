# Period singles mix: Rock and Roll down, Traditional Pop up

2026-12-24, branch `claude/singles-mix` (from `da7b5b2`). Switch `--period-singles-mix[=pool,format,rock,pop]`, **off by default**.

**TODO: fix Rock and Roll's 1963 level.** With the switch on it gets 4 and 5 year-end slots (history 10.3) and 5.5% of units
(table 10.0) in both five-year worlds, while 1964 is about right (9 slots, history 8.1). Keyframes sit at 1960/62/64, so 1963
is the midpoint of .36 and .27 (.315); it needs its own 1963 value, or a higher 1964 with its overshoot accepted. Retest on two
five-year seeds before the switch goes on by default.

**Why.** A genre's year-end slots equal its share of singles units (r .93-.99 every year 1960-64), so the chart works and the
singles mix was wrong. Rock and Roll had too many opening acts, then a demand keyframe that stayed flat at .42 to 1964.
Traditional Pop is LP-heavy (about half its units), so more acts alone would overshoot the LP chart.

**What it does.** `pool`: Traditional Pop .0959 to .135 of the opening acts, out of Rock and Roll's .1764 (now .1373).
`format`: Traditional Pop SingleOrientation .45 to .60. `rock`: Rock and Roll 1960/62/64 keyframes .45/.42/.42 to .39/.36/.27. `pop` (added after
the first five-year run): Traditional Pop 1964 keyframe .44 to .36.

**Which target wins.** The author chose the charts over `AdjustedHistoricalGenreShareTargets.csv` for these two genres
(2026-12-24): the singles and LP charts together imply about 11% of units for Rock and Roll and 18-21% for Traditional Pop.

**Off is inert** (rechecked with all four parts)**:** 8 weeks, seed 1001, 143 of 143 files identical to the untouched build. 19 checks (`--period-singles-mix-check`).

**Two years, first three parts only, mean of seeds 1001, 1002, 2002** (`psm106-on-*` against `fb106-final-1001/1002`, `fbt-ctl-2002`):

| Year-end slots | off | on | history | by seed |
|---|---:|---:|---:|---|
| Rock and Roll 1960 | 19.3 | 13.0 | 12.7 | -13 -4 -2 |
| Rock and Roll 1961 | 19.7 | 15.7 | 11.4 | -6 -4 -2 |
| Traditional Pop 1960 | 14.3 | 20.0 | 20.0 | +3 +5 +9 |
| Traditional Pop 1961 | 8.0 | 15.0 | 15.2 | +7 +10 +4 |

Weekly chart share: Rock and Roll 18.7 to 12.1 and 17.5 to 12.6; Traditional Pop 12.8 to 18.2 and 10.8 to 16.4. Traditional
Pop's LP chart share 24.0 / 27.2 (switch-off `mdc-on` seeds 23.7 / 28.7). Singles units unchanged; Major share flat.

**Five years, first three parts only, seed 1001** (`psm260-on-1001` against `fb260-on-1001`), slots off / on / history:

| | 1960 | 1961 | 1962 | 1963 | 1964 |
|---|---|---|---|---|---|
| Rock and Roll | 23 / 10 / 12.7 | 21 / 15 / 11.4 | 18 / 19 / 10.9 | 20 / 14 / 10.3 | 24 / 5 / 8.1 |
| Traditional Pop | 13 / 16 / 20.0 | 6 / 13 / 15.2 | 6 / 13 / 13.6 | 8 / 19 / 18.7 | 12 / 24 / 14.1 |
| Slot error, all genres | 40 / 30 | 53 / 18 | 37 / 38 | 55 / 48 | 77 / 83 |

- Rock and Roll's 1964 market share is 6.2% (table 6.8; 15.6 off).
- **Traditional Pop overshoots in 1964**: 24 slots, 21.5% of units, because its keyframe rises .40 to .44. Hence `pop`.

**Five years, all four parts, seeds 1001 and 2002** (`psm260-on4-*` against `fb260-on-1001`, `psm260-ctl-2002`), mean off / on / history:

| Slots | 1960 | 1961 | 1962 | 1963 | 1964 | five years |
|---|---|---|---|---|---|---|
| Rock and Roll | 19 / 15 / 12.7 | 18.5 / 16.5 / 11.4 | 15 / 16 / 10.9 | 20 / 4.5 / 10.3 | 20.5 / 9 / 8.1 | 93 / 61 / 53 |
| Traditional Pop | 14 / 18 / 20.0 | 10.5 / 10.5 / 15.2 | 7.5 / 13 / 13.6 | 9.5 / 16.5 / 18.7 | 12.5 / 17 / 14.1 | 54 / 75 / 82 |
| Slot error, seed 1001 | 40 / 38 | 53 / 36 | 37 / 29 | 55 / 44 | 77 / 67 | 262 / 214 |
| Slot error, seed 2002 | 36 / 36 | 22 / 27 | 40 / 34 | 58 / 49 | 75 / 81 | 231 / 227 |

- **Rock and Roll undershoots in 1963 in both worlds**: 4 and 5 slots, 5.5% of units (table 10.0). Not tuned: 1964 is right, and
  1963 is interpolated between 1962 and 1964, so raising it means raising 1964 too.
- Traditional Pop's 1964 units are 16.6% against the table's 11.0; the table was deliberately outranked by the charts.
- Freed slots go mostly to R&B (18.5 in 1964, history 10). British Beat has 4.5 of 24.
- Watch: Easy Listening's LP chart share rose 14.7 to 23.5 in 1961 and 16.5 to 22.1 in 1962. Unexplained.
- Units, firms charting and Major share stay in the controls' range.

Not tested: later than 1964, or the parts one at a time. Analysis: `SimTools/analyze_period_singles_mix.py`.

## Decades on the merged game, 2026-12-25 (all four parts on, `--ai-touring` on, no controls)

Rock and Roll, seeds 1001 / 2002 (history or table):

| | 1960 | 1961 | 1962 | 1963 | 1964 |
|---|---:|---:|---:|---:|---:|
| Units, % | 14.9 / 12.7 (14) | 12.7 / 11.6 (13) | 12.6 / 11.6 (11) | 12.6 / 12.7 (10) | 8.2 / 6.7 (7) |
| Year-end places | 20 / 18 (13) | 21 / 18 (11) | 16 / 14 (11) | 19 / 21 (10) | 11 / 10 (8) |

1963 ran at .365, which overshot; the level is now .34 and has not been run. Its share of singles released matched the earlier
four-part runs, but each record sells more on the merged game, so units before the merge are not comparable.
