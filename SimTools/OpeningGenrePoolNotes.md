# Opening genre pool: fewer Rock and Roll acts in 1960

2026-12-24, branch `claude/opening-genre-pool` (from `da7b5b2`). Switch `--opening-rock-pool[=share]`, **off by default**.

**Why.** Rock and Roll takes about twice its historical year-end slots because it releases the most singles, not because
they hit more often. The volume is the opening pool: 17.6% of acts.

**What it does.** Lowers that to 13.5% (or the share named). The rest goes to Jazz, Soul, Folk, Blues, Latin, Gospel and
Children's, in proportion to their 1960-61 market shortfall. Traditional Pop gets none: its market share is on target.
The draw count is unchanged. Off, an 8-week run matches the control in all eight weekly files compared.

**Result**, 106 weeks, seeds 1001, 1002, 2002 (`op106-on-*` against `fb106-final-1001`, `fb106-final-1002`, `fbt-ctl-2002`). Rock and Roll, mean %:

| | 1960 off | on | history | 1961 off | on | history |
|---|---:|---:|---:|---:|---:|---:|
| Singles released | 17.6 | 14.3 | | 15.6 | 13.2 | |
| Market share | 15.5 | 13.7 | 13.5 | 14.5 | 13.1 | 12.8 |
| Hot 100 weeks | 18.7 | 15.8 | | 17.5 | 15.1 | |
| Year-end slots | 19.3 | 17.7 | 12.7 | 19.7 | 20.3 | 11.4 |

- Market share, Hot 100 weeks and volume fall in every seed and year. Total market-share error falls in five of six seed-years.
- Year-end slots do not move clearly: -11 / +2 / +4 in 1960, -3 / +1 / +4 in 1961. Mean -0.5, standard error 2.3, against
  about -3 expected from the fall in chart weeks, so three seeds cannot tell a real fall from none.
- **Not the opening stars** (traced on `mdc-on-3003..6006`, year-end charts rebuilt per record, exact match): the six Rock and
  Roll opening stars a world hold 1 of its 20.5 year-end slots a year. Leaving them out, the genre still has 21% of the rest.
  A charted Rock and Roll song makes the year-end list 13.5% of the time (Teen Pop 17.1, R&B 15.7, Traditional Pop 12.2).
- Watch: Traditional Pop's 1960 year-end slots fell in all three seeds (14.3 to 8.7, history 20) though its release share
  held (9.7 to 9.6). Total slot error rose in all three seeds in 1960 and fell in two of three in 1961.
- Not tested: past 1961, and the 1964 demand keyframe (.42).

Analysis: `SimTools/analyze_opening_genre_pool.py CONTROL=ARM ...`.
