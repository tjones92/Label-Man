# Familiarity, name trials and competing versions

## What the previous screen establishes

The two 105-week seeds cover releases in weeks 53–93. A “prior” here is a distinct record by the act that had reached the Top 40 before the launch week. The same seed produces different rosters and releases once purchases change. The 352 Option A follow-ups and the 280 continuous-cap follow-ups are different populations. A change in the count of Top 10s cannot identify which individual records moved.

- Option A reached the Top 40 on 64/352 follow-ups with two or three priors. The continuous-cap package reached it on 33/280. Below the public fit kink those counts were 27/291 and 13/241. Option A had 25 above-kink Top 10s, compared with 16 under the continuous cap.
- The claimed pooled inversion at the kink does not appear in the attachment. In the sub-plateau + Fan cap arm the just-below and just-above Top 40 rates were 12/28 and 9/19. With the ramp they were 6/23 and 7/19. The small bins cannot establish the shape of the underlying purchase formula.
- The quoted 5,002 Fan and 2,295 Likes units were medians at each title’s best observed early demand week among 68 selected borderline releases. The median age was six weeks. Those figures measure intent before rationing. They do not measure per-person weekly purchase rates or losses attributable to a cap.

Sources in `SimLogs` are `f3-stranger-smooth-cap-v1-results.txt` and `f3-stranger-familiarity-v1-results.txt`.

## Where the cap enters demand

`SingleCommercialFit.AudienceResponse` computes a regional public ceiling from the greater of baseline Stranger fit and the plateau, then applies the region’s exposure ceiling. Below the kink the ceiling generally uses plateau fit. `FanAttachment.BroadResponse` converts it to units through the actual broad demand and its weighted fit. `FanAttachment.Demand` uses the result as a ceiling on each ordinary Fan’s probability and on remaining Likes intent. The effective ceiling therefore carries the launch’s public contact, purchase exposure, release ramp and other retail modifiers. It can constrain self-seeking Fans even when their own purchase probability is higher. Whether it binds on a given record depends on both rates. The older Likes cap only operates on publicly connected draws.

`ChartSimulator` passes intent through retail and stock limits and the finite regional market. `FanAttachment.Settle` depletes cohorts from fulfilled purchases. Neither raw intent nor the fit multiplier alone determines chart position.

In the original archive’s 68 borderline launches, the median title’s best observed early demand week had 97.4% of raw intent serviceable, and 13.9% of serviceable intent cleared. Among below-kink attachment titles stalling at #41–80, median sales at the best position were 4,826 against 17,068 for the same week’s #40. Their median weighted airplay was 230 against 842. These are group medians. A few thousand additional requests do not translate one-for-one into either sales or chart points. See `f3-stranger-familiarity-v1-results.txt` and `f3-f4-bridge-archive-results.txt`.

## Checking the proposed curve against the archive

Option A already used saturation. At 23.5% regional recognition, full sound continuity and a draw of at least 0.35, its shift was `0.90 × .235 / (.10 + .235) = .6313` SD before the Knows threshold bound. The proposed curve gives `1.15 × .235 / (.20 + .235) = .6213` SD, with a 0.70 slope below the public kink. The 0.21 figure assumes a linear formula. On the first affected week in seed 1001 the linear reconstruction missed one regional broad-intent observation by 220 units. The saturating reconstruction came within 0.013 unit across that week's rows. In seed 2002 the corresponding maximum errors were 225 and 0.002. The suggested gain of 20–28 Top 40 titles cannot be derived from these widths.

There is also a result for **every draw** under this profile. Below the kink the added log response is the effective shift times (public downside slope − familiarity slope). Before the shared bounds, Option A gives `2.5 × .90 × f / (.10 + f)` and the proposal gives `1.8 × 1.15 × f / (.20 + f)`, where `f` is recognition times sound continuity. Their ratio for positive familiarity is `.92 × (.10 + f) / (.20 + f)`, always below one. The weak-material taper multiplies both shifts equally. Capping each shift by the distance to the kink and the Knows threshold preserves the ordering, as do the common floor and exposure ceiling. Above the kink the curves coincide. On identical inputs the proposed curve can only tie or reduce Stranger response. Any chart increase would have to come through changes elsewhere in the evolving market.

### Same releases, same regional weeks

The replay uses the completed Option A launch slate, recognition at launch, disjoint audience counts, prior settled purchases, regional fit exposure, sales modifiers and radio contact. It reprices one component at a time. It checks both the flat arm and the continuous-cap arm against actual archived purchases requested in week two, the first week with measurable differences. The maximum error across regional cohort intents was under 0.013 unit in 1,512 rows for seed 1001 and under 0.002 in 1,820 rows for seed 2002. The underlying CSV rounds some inputs to six decimal places.

Mean nationwide units of weekly purchase intent for the **same 86 borderline follow-ups**, ages one through five. These are 430 title-weeks, with `0.25 ≤ z < 1.0364`. “Broad” includes Strangers and Knows-only listeners. Total includes die-hards.

| Formula replayed | Broad | Ordinary Fans | Likes | Total |
| --- | ---: | ---: | ---: | ---: |
| Original, zero Stranger familiarity | 13,013 | 7,288 | 3,968 | 24,562 |
| Option A, flat | 22,061 | 7,288 | 3,968 | 33,610 |
| Previous revised curve alone (.95 width, .95 slope, .20 half-saturation) | 16,889 | 7,288 | 3,968 | 28,438 |
| Same revised curve with the continuous cap | 16,889 | 1,330 | 2,026 | 20,539 |
| Proposed curve alone (1.15 width, .70 slope, .20 half-saturation) | 18,226 | 7,288 | 3,968 | 29,775 |

The previous curve cost 5,172 units of borderline weekly intent versus Option A. Applying its cap cost a further 7,899. The proposed isolated curve also reduced total intent versus Option A in both seeds, by 3,860 units in seed 1001 and 3,814 in seed 2002. For the 61 records already above the kink, the curves alone all give 103,886 units. The continuous cap cuts that to 98,067. These comparisons freeze downstream stock, budgets, rankings, radio decisions and later releases. They cannot assign chart positions to the repriced sales requests.

**F3 change.** The existing opt-in `--fan-attachment-rung-response` now uses the archived Option A curve by default (.90 width, .10 half-saturation, flat slope). Passing `--fan-attachment-stranger-familiarity=0` reproduces the original zero-width response. The ordinary Fan ceiling and ramp still require their explicit experimental switches. I kept Option A’s original connected-Likes ceiling so the selected behavior has a measured reference. That ceiling can still create a kink for Likes. The audit does not establish a need to suppress their early below-kink demand.

### Stars and second versions in the existing worlds

The star cohort uses career status (Star or Superstar) at release. The repeat denominator uses distinct first-charting compositions reaching the Top 40 with a full 52-week observation window, under the repository’s archived later-debut rule. A repeat is another act’s version. Each cell gives seed 1001 / seed 2002.

| Archive | Stars on Hot 100, per release | Stars in Top 40, per release | Songs charting again | Songs reaching Top 40 again |
| --- | --- | --- | --- | --- |
| Original | 9/17 · 23/30 | 4/17 · 11/30 | 30/224 · 14/226 | 7/224 · 7/226 |
| Option A | 17/24 · 24/33 | 8/24 · 13/33 | 10/223 · 19/224 | 6/223 · 6/224 |
| Continuous cap | 8/16 · 20/37 | 2/16 · 10/37 | 23/212 · 26/214 | 14/212 · 15/214 |

All three arms already used the .8 same-song radio rule. It discounts a new version’s bid in proportion to prior spins of other recordings of the same composition in that region and format. The original arm to Option A comparison moves repeat charting in opposite directions across seeds. Option A to continuous cap moves it up in both. Raw song counts alone cannot tell whether more competing versions were issued or an issued version was likelier to chart.

The earlier radio-only comparison found 3,304/84,960 new adds with recent competing local airplay versus 3,846/85,246 with the penalty off. The separate purchase-memory experiment lowered repeat charting from 45/502 to 37/486, with the reduction coming from one seed. The fixed-slate work for that experiment also found late covers breaking in previously unserved markets. Those results support local competition and give little basis for a blanket cover prohibition. No additional cover penalty was introduced. See the same-song and purchase-memory sections in `GenreRollAndFameHandoff.md`.

## What the programmer could see

In `StationNetwork.FitPickScore`, after failing the station's hearing test, a locally recognized act could lose its name audition solely because its latent nationwide draw crossed the public kink from below. A record serviced everywhere was also excluded by an ordinary fit-pick rule intended for regional breakouts. The later F4 radio arm additionally kept `KnownActAirplay` on charting titles. That override substituted the configured 0.1 push for the label's ordinary push after chart entry when the act was hot at launch. It could reduce radio support. It did not supply early plays to uncharted titles.

**F4 change.** A station's chance of recognizing the act now equals the share of the regional audience that knew the act at launch. One keyed draw per world, act and station makes the decision stable across successive releases. Growing recognition reaches additional programmers. This treats public recognition as a proxy for programmer recognition. The former 20% cutoff can still be specified explicitly as an additional eligibility restriction.

In weeks one and two a programmer who knows the act can bid for an existing audition slot at the ordinary ear bar. A stronger ear pick can beat it. The record still competes on format, local suitability, availability, same-song airplay and scarce seats. A wholly serviced record can qualify on name. The station makes this decision independently of the record’s hidden national draw. Under F4 the usual label push applies after chart entry. When the optional request bridge is active, a confirmed local request continuation can open regional exposure even if national fit is below the ordinary spread threshold. The local clock and neighbour lag still apply. The underlying audience response stays specific to the record.

The request model still counts calls above a reference conversion rate of 0.72%, and ordinary regional spread still uses the fit condition. These are distinct from the programmer’s decision to try a release. The F3 hearing and F4 radio changes remain within their existing opt-in paths.

### Archived meeting replays

The C# replay first reproduced every captured seat, source, trial start and rejection. It then repriced existing name bids using the recorded regional recognition and the same station, act and seed as the live code. The archived bid contains its format and competing-version multipliers. Removing its old exponential name bonus preserves those factors.

| Capture | Meetings reproduced | Recorded name bids | Original name seats | Seats from repriced recorded bids | Maximum including unpriced bids |
| --- | ---: | ---: | ---: | ---: | ---: |
| Earlier requests, seed 1001 | 119 | 61 | 4 | 2 | 103 |
| Earlier requests, seed 2002 | 108 | 65 | 6 | 3 | 82 |
| Later requests, seed 1001 | 546 | 522 | 41 | 11 | 480 |

The captures omit the full scoring inputs for candidates historically assigned a zero bid. For the upper bound the replay gives every potentially eligible newly recognized candidate the strongest possible competing bid. The wide ranges describe missing evidence. For instance, historical positive bids alone gave 11 seats in the later capture, and 1,603 previously unpriced candidate-meetings could potentially compete. These are selected meetings with listener requests. Future airplay, cleared sales and chart positions depend on feedback outside a fixed meeting.

The two earlier capture files were available for the replay that produced the table. At final verification both were absent from their original `SimLogs` paths. The later 546-meeting capture was present and reproduced the table again. The older table rows require the original archived files to rerun.

**What remains unmeasured.** In the archived Option A runs, 64/352 two-to-three-prior releases reached the Top 40 and 32 of those 64 reached the Top 10. The fixed-input checks establish the demand arithmetic and radio decision rules. The historical chart-frequency and conditional Top 10 targets have not been validated for the combined change.

## Calibration priorities from the historical chart

I compared the archived Option A worlds to the weekly historical chart with priors counted at **chart debut** in both. In the first test I numbered the first chart week 1, counted new debuts in weeks 53–93 and observed peaks through week 105. The historical chart uses artist and title as printed. The sim uses artist and recording IDs and the AI single-launch census. The earlier 64/163 calculation uses a *release* window and priors at release. Both comparisons put two-to-three-prior chart entries reaching the Top 40 close to the four-year historical rate.

| Measure | History, matched window | Option A pooled | History, 1961–64 debuts |
| --- | ---: | ---: | ---: |
| Two-to-three-prior entries reaching Top 40 | 33/92 (35.9%) | 66/169 (39.1%) | 191/496 (38.5%) |
| Two-to-three-prior Top 40s reaching Top 10 | 13/33 (39.4%) | 33/66 (50.0%) | 66/191 (34.6%) |
| One-prior Top 40s reaching Top 10 | 12/38 (31.6%) | 44/79 (55.7%) | 55/183 (30.1%) |
| Zero-prior Top 40s reaching Top 10 | 43/111 (38.7%) | 75/196 (38.3%) | 189/427 (44.3%) |

By week 52, history had 19 acts with four or more distinct Top 40 records. Seeds 1001 and 2002 had one and two. In weeks 53–93, acts already credited with at least four hits by debut supplied 100/557 historical entries, versus 10/491 and 15/489 in the sim. Chart turnover also differed. The historical chart credited 303 distinct Top 40 records by week 52, versus 277 and 275. The count of established acts is affected by opening history, two-sided hits and artist-credit conventions.

I also followed acts whose third distinct title first reached the Top 40 in weeks 2–79. Every act has a full 26 weeks of follow-up within week 105. A new entry debuts after the third hit week. A fourth hit is any fourth distinct recording reaching the Top 40 by the deadline, including an existing chart entry.

| Within 26 weeks of a third hit | History | Option A, seed 1001 | Option A, seed 2002 |
| --- | ---: | ---: | ---: |
| Acts in cohort | 44 | 30 | 26 |
| Acts issuing another single | unavailable | 28 | 25 |
| New singles issued | unavailable | 52 | 52 |
| Acts with another Hot 100 debut | 39 | 18 | 19 |
| Total new Hot 100 debuts | 94 | 28 | 28 |
| Acts reaching a fourth Top 40 | 27 | 7 | 11 |

Of the 104 new sim singles, 53 entered by the act’s deadline and 58 were seen on the chart by week 105. The 56 total chart debuts above can include singles issued before the act's third hit. Among titles that missed the deadline, the median share of week-one purchase intent that could be served was 97.8%, versus 59.7% among titles that entered. Median week-one awareness before additional radio contact was 35.4% versus 56.0%. These are observations on different titles. They motivate a matched hearing test and give little support for increasing opening stock across the board.

**Recommendation.** Keep F3 fixed. Prioritize getting the next record a hearing at stations where the act actually earned listeners. Compare an audition bid informed by the station’s own past rotations and local sell-through to the current recognition-only bid, on the same available titles and seats. Use observations available before the meeting. Judge later retention on the new recording’s response. Independently trace the ascent from first Top 40 entry to Top 10 for zero-, one- and two-to-three-prior acts. Test removal of an overlapping sales, airplay or chart signal only if the trace shows the same evidence entering twice. Track initial adds, cities reached, cuts that displace another record, and progression to a fourth hit. Keep cover competition at its current setting during those tests.

The full chart history supplies entry and peak denominators. The star discography sample supplies roughly 85 chart entries per 100 singles, with two charting sides counted separately. It cannot establish a 22–26% Top 40 rate per release specifically for acts with two or three prior hits. A benchmark for that rate requires dated single issues including uncharted releases and consistent handling of A/B sides. Recalculate the tables from `historical-hot100-1960-64/hot100_weekly.csv` and the two `f3-stranger-familiarity-v1-attachment` archives using `fame_scorer.entries`. For the follow-up cohort, sort each act’s distinct records by `t40_week`, take its third, and count debuts and issues in the next 26 weeks. This comparison used archival data only.

## Reproduction

From the repository root, with Python, pandas, NumPy, the .NET SDK and the named archives under `SimLogs`, the following commands use existing data only. The demand replay prints counts by seed and pooled, including the lower-draw and above-kink groups.

```powershell
python SimTools/replay_attachment_economics.py
dotnet build 'Label Man.sln' --no-restore
dotnet build SimTools/PlaylistMeetingTests/PlaylistMeetingTests.csproj --no-restore
$replay = 'SimTools/PlaylistMeetingTests/bin/Debug/net8.0/PlaylistMeetingTests.dll'
dotnet $replay
$run = 'f3-f4-audit-fixes-v2-requests-1001'
dotnet $replay "SimLogs/$run-station-decisions.jsonl.gz" --reprice-names "SimLogs/$run" 1001
```

The solution built with one existing CS0108 warning in `HolderMoveChecks.cs`. The standalone playlist checks exercise deterministic name recognition, scarce seats, the optional local-sales ranking, and request-driven regional exposure. An isolated check of the compiled F3 configuration verified the default, explicit zero width, proposed parameters and switch-off cases.

Four headless runs had started before the replay-only instruction. They were stopped, and all reported market results use the earlier completed archives. The partial runs have tags `f3-audit-curve-v2` and `f3-audit-cap-off-v2`.
