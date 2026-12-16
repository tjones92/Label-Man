# When singles enter the Hot 100

The six five-year Circle and Confirm runs put 23.1% of debuts in release weeks 7–12.
That is high against the raw Motown sample. Much of the gap disappears when comparing
similar chart careers. The stronger finding is that the game separates established
and unproven acts too sharply at launch.

## A small dated control

[The ledger](single_debut_control.csv) has an anchor date and a first Hot 100 issue
date for each observation. Count days 0–6 as week 1, 7–13 as week 2 and so on.
Weeks 7–12 therefore span 42–83 days. These are cover dates. A distributor's
release, first local availability, survey collection and publication can differ
by days or weeks. The game can publish a chart in the very tick that a record ships.

| Sample | Entries | Median week | 1–3 | 4–6 | 7–12 | 13+ |
|---|---:|---:|---:|---:|---:|---:|
| Selected Motown family singles | 62 | 5 | 8 | 43 | 8 | 3 |
| Selected Elvis Presley singles on RCA | 15 | 3 | 15 | 0 | 0 | 0 |
| Billboard pop Spotlight review to debut | 29 | 3 | 19 | 8 | 2 | 0 |
| Simulation, years 2–5 | 17,150 | 4 | 45.1% | 30.5% | 23.1% | 1.3% |

Keep the samples separate. The Motown dates come from Adam White's selected U.S.
singles in [1961](https://www.adampwhite.com/westgrandblog/timeline-1961),
[1962](https://www.adampwhite.com/westgrandblog/timeline-1962),
[1963](https://www.adampwhite.com/westgrandblog/timeline-1963) and
[1964](https://www.adampwhite.com/westgrandblog/timeline-1964). I used day-specific
dates with identifiable artist and title matches in the project's 1960–64 weekly
Hot 100. Month-only releases and entries beyond the panel are excluded. The 1964
cutoff can miss slow entries. These are selected sides from one label family.
A one-week shift earlier or later in the age assigned to each debut changes the
7–12 count from 8 to 3 or 14. Treat 12.9% as a sample observation.

The [official RCA Presley discography](https://www.elvisthemusic.com/discography/releases/)
provides a superstar check using 15 selected singles from 1961–64, one charting
side per issue. The sample includes Viva Las Vegas under its first chart credit
with the Jordanaires. The later shortened credit is a re-entry.

The review check uses charting selections from Billboard's pop Spotlight pages on
[March 2](https://www.worldradiohistory.com/Archive-Billboard/60s/1963/Billboard%201963-03-02.pdf#page=26),
[July 27](https://www.worldradiohistory.com/Archive-All-Music/Billboard/60s/1963/BB-1963-07-27.pdf#page=30),
[August 24](https://www.worldradiohistory.com/Archive-Billboard/60s/1963/Billboard%201963-08-24.pdf#page=24)
and [November 9, 1963](https://www.worldradiohistory.com/Archive-Billboard/60s/1963/Billboard%201963-11-09.pdf#page=18),
plus [April 18, 1964](https://www.worldradiohistory.com/Archive-Billboard/60s/1964/Billboard%201964-04-18.pdf#page=22).
These picks were editorially favored. The clock starts at review. Two records
also have release dates in the Motown sample. Heat Wave took 24 days from release
to debut and seven days from review. Locking Up My Heart took 36 and 21 days
respectively. Combining those clocks would make entries look faster.

## Where the simulation differs

Prior means the billed act had a different Top 40 record before debut in the
observed panel. It cannot identify an act's whole career. Stevie Wonder credits
are combined, collaborations remain separate. Historical sides can chart
individually. The game usually represents a release with one entry.

| Prior Top 40 | Motown median | Sim median | Motown weeks 7–12 | Sim weeks 7–12 |
|---|---:|---:|---:|---:|
| None observed | 5.5 | 6 | 4/20 (20%) | 44.1% |
| At least one | 4 | 1 | 4/42 (9.5%) | 6.4% |

In the game, 55.2% of prior-hit debuts come in the release week. No Motown
example in this sample debuted that early. The issue-date lag matters here.
For acts without a prior hit, 68.3% of entries that peak below #40 arrive in
weeks 7–12, compared with 11.8% for those reaching the Top 40.

Of the Motown matches, 43/62 reach the Top 40 compared with 33.4% in the
simulations. Weighting by prior success alone puts the simulated share at
18.6%. Weighting by eventual Top 40 status alone gives 14.5%.
Weighting the simulated rates by Motown's four cells (no prior
and below #40, no prior and Top 40, prior and below #40, prior and Top 40,
with counts 9, 11, 10 and 32) gives 13.9% in weeks 7–12. Eventual peak is an
outcome. This is a composition check only. It would hide a problem with who
gets to the Top 40 if used as a calibration target. A stronger market-wide
benchmark would sample more independent labels and ordinary chart entries.

Run `python SimTools/single_debut_control.py` to validate the dates and chart
matches and compare the six career5 panels. The historical source file is
`SimLogs/historical-hot100-1960-64/hot100_weekly.csv`. Each run contributes
its own debut observations and the two arms share initial seeds.
