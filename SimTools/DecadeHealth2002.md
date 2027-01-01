# Label and chart health, seed 2002

The [28-minute run](DecadeRuntime.md) supports a playable early market with two concerns already apparent by 1964. Successful small firms advance, but their replacements have a harder path. The charts turn over at a plausible rate while the genre mix drifts. A separate album chart problem starts abruptly in January 1969.

This is one uninterrupted run, `d30-final-2002`. Calendar years use the year printed in the relevant series. Week 521 closes 1969 in the chart files. Week 522 is in 1970 and is included only for the runtime, end snapshot and follow-up observations.

## 1960–64

### Small labels move up

| Year | Active firms | Active Small firms | Singles units sold by Small firms | By the original 226 across all tiers | Originals now Independent | Originals closed |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1960 | 587 | 223 | 9.44% | 9.58% | 7 | 0 |
| 1961 | 579 | 174 | 8.63% | 13.58% | 47 | 21 |
| 1962 | 581 | 148 | 2.42% | 14.34% | 77 | 39 |
| 1963 | 606 | 138 | 2.32% | 10.75% | 94 | 52 |
| 1964 | 614 | 124 | 2.20% | 8.68% | 97 | 66 |

The two percentage columns overlap. The first uses the selling label's tier that week. The second follows the original Small firms through promotions. Both use tracked singles in `label-sales-weekly`, joined to `label-finance` on week and label. The tier totals match `market-revenue`. Firm counts are year-end snapshots.

The Small tier lost 6.21 percentage points of singles volume in 1962. Firms promoted out of Small by the end of 1962 accounted for 7.11% of all sales while Small in 1961, falling to 1.07% in 1962. That explains almost the entire drop in the tier's share. The original firms' combined share rose that year.

| Five years from opening or founding | Ever promoted | Dormant exits | Bankruptcies | All closures |
| --- | ---: | ---: | ---: | ---: |
| 226 opening Small firms | 107 (47.3%) | 42 | 24 | 66 (29.2%) |
| 70 new Small firms with five years of follow-up | 15 (21.4%) | 30 | 11 | 41 (58.6%) |

The opening rate is inside the project's [20–35% band](README.md). The [economy review](analyze_economy_retune.py) counts Bankrupt and Defunct labels together. Bankruptcy alone was 10.6%. The project requires three seeds for acceptance. The band applies to the opening firms.

For new firms, use `birthWeek` in `runtime-label-profiles` and count events through birth week plus 260. Promotions and closures can overlap. New entrants start with different resources and face a different market. The gap suggests checking their first signings, first releases and dormancy clocks before changing costs for all labels.

### Singles turnover is close overall

The table pairs the simulation and the project's local `historical-hot100-1960-64/hot100_weekly.csv`. Each side covers 260 charts and 259 changes, counting re-entries. Historical titles are keyed by trimmed, case-insensitive artist and title. Minor credit variations can split a historical recording.

| Year | Entries per week, run / history | Distinct Hot 100 titles | Distinct Top 40 titles | No. 1 titles | Median weeks on chart for closed Top 40 hits, run |
| --- | ---: | ---: | ---: | ---: | ---: |
| 1960 | 14.49 / 12.27 | 779 / 683 | 300 / 303 | 19 / 19 | 10 |
| 1961 | 13.58 / 14.37 | 771 / 783 | 299 / 342 | 19 / 22 | 12 |
| 1962 | 13.65 / 14.38 | 765 / 768 | 299 / 323 | 17 / 21 | 12 |
| 1963 | 13.40 / 13.92 | 758 / 754 | 322 / 324 | 21 / 21 | 11 |
| 1964 | 13.23 / 14.46 | 752 / 811 | 325 / 338 | 19 / 23 | 11 |

The five-year weekly mean is 13.67 versus 13.89. The busy opening year offsets slower turnover in 1961–64. The run had 93 distinct No. 1 records across the five years, versus 102 in the historical file. The longest uninterrupted run at No. 1 lasted seven weeks versus nine.

Use `concentration.top40Entries` for distinct annual Top 40 titles. The [weekly counter](../SimTools/ChartAuditRunner.cs#L2766) counts arrivals directly into the Top 40 from outside the prior Hot 100. It misses records climbing from positions 41–100.

### The early genre mix drifts

The references below are the [project's chart benchmarks](../Data/GenreCatalog.cs), normalized to 100 slots per year following [the period mix analysis](analyze_period_singles_mix.py). These are model calibration references. They are sensitive to how artists are classified.

| Year-end Hot 100 places, run / reference | 1960 | 1961 | 1962 | 1963 | 1964 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Rock and Roll | 21 / 12.7 | 23 / 11.4 | 23 / 10.9 | 23 / 10.3 | 24 / 8.1 |
| Traditional Pop | 10 / 20.0 | 7 / 15.2 | 6 / 13.6 | 8 / 18.7 | 6 / 14.1 |
| Teen Pop | 25 / 25.5 | 15 / 17.1 | 18 / 18.2 | 23 / 7.5 | 26 / 5.1 |
| British Beat, Pop and Blues | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 3 / 26.3 |

Across 500 slots, Rock and Roll gets 114 against 53.4, Traditional Pop 37 against 81.7. Teen Pop tracks the reference through 1962, then stays high as the British surge fails to materialize. The [British Invasion expansion](BritishInvasionExpansionHandoff.md) is pending. This run uses the default genre catalogue. Its Rock and Roll 1964 baseline was 0.42 and Traditional Pop's singles orientation was 0.45. It does not test the optional [period singles mix](PeriodSinglesMixNotes.md).

### Albums are persistent early

| Year | No. 1 albums | Longest consecutive run at No. 1 within year | New Top 10 entries per week | Top 40 still present four weeks later |
| --- | ---: | ---: | ---: | ---: |
| 1960 | 9 | 17 | 1.00 | 80.3% |
| 1961 | 13 | 9 | 1.12 | 81.7% |
| 1962 | 10 | 10 | 0.94 | 79.5% |
| 1963 | 13 | 7 | 0.87 | 79.3% |
| 1964 | 5 | 17 | 0.73 | 78.0% |

Overlap is assigned to the later chart. In 1964, the [historical comparison](FollowerBuyingNotes.md) has 1.0 Top 10 entries per week and 73% four-week Top 40 retention. Two soundtracks took 36 of 52 No. 1 weeks in the run. The opening act LPs have more typical lifetimes. Among first Top 50 appearances in weeks 9–105, median weeks in the Top 50 during the first 78 weeks were 41.5 for No. 1 acts, 25 for peaks 2–5 and 19 for peaks 6–10. The project's later historical sample gives 42, 28 and 19. Early weekly LP history is sparse.

## How the decade ends

* Active firms went from 596 to 573. Of 478 new firms, 271 remained active at week 522. Of the original 226 Small firms, 112 closed through dormancy and 59 through bankruptcy. Of 55 survivors, 50 were Independent. The five Majors held 48.3% of active cash at week 522. Cash varies around January settlements.
* The Hot 100 had 281 charting firms in 1960 and 196 in 1969. The largest four firms' share of chart units rose from 15.7% to 21.8%. The Small tier's roster fell from 617 acts in week 1 to 88 in week 522, against 2,995 to 2,869 overall.
* Grouping by the selling label's tier in the launch week, 190 of 2,570 Small singles made the chart in 1960–62 (7.4%) and 17 of 708 in 1966–68 (2.4%). The corresponding Top 40 counts were 59 and 3. All these releases have a closed lifecycle. Annual tier counts can differ when a label moves up before a hit peaks.
* Store LP units alone give a misleading downward trend. Including racks, retail LP sales rose from 107.6 million in 1960 to 131.3 million in 1964 and 156.3 million in 1969. Store units, rack units and unspent capacity reconcile to the budget in all 3,654 region-weeks. Record clubs are separate.
* All 522 population reports have zero ownership conflicts, duplicate roster or pool entries, terminal acts still rostered or release eligible, and premature probation drops. The final member income file stops at 1968. Live income at the 99th percentile was about $104,150, with a high of $949,802. The upper tail still merits review against the [touring notes](LiveTouringDirective.md).

## Album chart eligibility fails in 1969

There were **no** cases of a Top 10 album falling completely off the album chart the next week through the end of 1968. From week 471 through week 521 there were **404 such events affecting 90 titles**. Each missing album sold at least 11,966 rack copies that week, with a median of 27,429. Of the 383 that reappeared the next week, all 383 had exactly zero intervening store sales, inferred by differencing their cumulative store units and subtracting the return week's sales.

| Week | Album rank of *Excursion to the Edge of the Dream* | Store units | Rack units |
| --- | ---: | ---: | ---: |
| 470 | 1 | 3,564 | 60,979 |
| 471 | Off chart | 0 | 55,545 |
| 472 | 1 | 583 | 44,745 |

In 1968, 9.00 of the Top 10 were also there one week earlier on average. In weeks 471–521 that falls to 1.24, while 6.69 match two weeks earlier. The previous touring build also shows the pattern, with 3.08 and 5.35 respectively.

The [rack reach curve](../Systems/ChartSimulator.cs#L1308) reaches 100% in 1969. [Channel choice](../Systems/LpChannelExperiment.cs#L42) can then move all store demand for a title onto racks. [Album chart points](../Systems/AlbumSimulator.cs#L365) include rack sales at the active weight of 1, but [both ranking paths and the optional raw ranking](../Systems/ChartManager.cs#L1736) require positive store sales. That leaves a best-selling LP ineligible. The three expansion weeks with a one-week mismatch between declared and published chart size are separate. Published ranks are contiguous.

The first balance experiment should test eligibility on positive chart-counted sales, including the active rack weight, in a separate change. Keep zero-sales exclusions and the rack-disabled case. Check both chart paths, the optional raw ranking, store demand feedback and the retail budget. Changing eligibility affects future sales and chart history. This performance branch preserves the existing results.
