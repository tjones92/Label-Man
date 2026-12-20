# How much of a follow-up's fate is fixed at release?

**The shared record draw is a substantial constraint. Keep the current default pending further tests.** Reallocating its entire buyer-response variance to audience groups allowed weaker national draws to succeed in both seeds. Much of the chart gain went to Top 10 records. The simulation still falls well short of historical middle hits and sustained careers.

This investigation follows the [six-week trace](Promotion30Six.md). The main evidence comes from live memory, seeds 1001 and 2002, under experimental Circle fandom. The 430 launches in weeks 2–79 had at least two distinct Top 40s strictly before issue. Each has 26 weeks of follow-up. Earlier career history outside observed charts is unknown.

## Where the draw came from

[SingleCommercialFit](../Systems/SingleCommercialFit.cs) entered the repository on October 21 in commit e098acb as a demand experiment. Its original job was to let competent releases fail commercially. The source records that the earlier model sold a median of about 14,000 copies and almost never sold fewer than 2,000. [Demand Attention Research](DemandAttentionResearch.md) called for persistent, correlated market preferences that labels could learn from but could not see in advance. That design goal still matters.

The current model distributes that uncertainty differently at different stages. [NamedAppeal](../Systems/NamedAppeal.cs) combines independent, persistent normal draws. In this experiment the national number is

```
sqrt(.20) × song + sqrt(.20) × performance + sqrt(.60) × record
```

The song uses the song ID. The performance and record terms both use the record ID with distinct random keys. Performance here is a random component shared with programmers, separate from the recorded quality rating. The [reconstruction](promotion30_appeal.py) reproduced all 430 logged national values to within 1e−10. A new issue by the same act does not inherit its predecessor's record draw.

| Decision | What is shared |
|---|---|
| [Station fit audition](../Systems/Radio/StationNetwork.Playlist.cs) | Song and performance plus a station-specific hearing. A DJ does not read the record-only surprise in this configuration. Sales and heat affect ordinary ranking. |
| [Group purchase response](../Systems/SingleCommercialFit.cs) | Song .20, performance .20, record .35, audience group .25. Shares describe random variance before style, performer fit, learned affinity and regional effects. The group draw is shared for that group across markets. |
| [Enthusiasm](../Systems/SingleCommercialFit.cs) | The same adjusted group draw enters a gentler curve. Evidence can feed requests as well as purchases. |
| [Regional spread](../Systems/RegionalFitExposure.cs) | The original national value controls eligibility for several routes. A confirmed request can still open a market. |
| [Attached buyers](../Systems/FanAttachment.cs) | Familiarity, sound continuity and taste change thresholds. Commitment affects purchasing over time. Some cap decisions still use the original national connection flag. |

The public curve bends near +1.036, the 85th percentile of a standard normal. Below it, an increase of 0.4 in a group's draw multiplies the basic public response by about 2.72 where the floor, exposure cap and familiarity adjustment do not bind. Above it the same move multiplies response by 1.49. The 15% parameter sets the bend in the curve. It does not impose a 15% hit quota. The old direct hit-recency advantage is disabled by the fan attachment profile. Launch and push weights on this threshold are both zero. This is specific to the runs tested.

## Comparing releases by the same act

Within each seed, pair releases by the same act on the same label. Require a difference of at least one standard deviation in the record-only component, at most .08 in runtime quality and at most .40 in the weighted song-plus-performance contribution. Pick the closest pair per act and seed by the sum of the two normalized absolute distances, breaking ties by record ID. This reduces 73 overlapping pairs to 48. No outcome enters selection.

| Measure | Higher record draw | Lower record draw |
|---|---:|---:|
| Top 40 in seed 1001 | 4/17 | 1/17 |
| Top 40 in seed 2002 | 15/31 | 2/31 |
| #11–40, both seeds | 11/48 | 3/48 |
| Top 10, both seeds | 8/48 | 0/48 |
| Median quality | .740 | .716 |
| Median launch fans | 109,232 | 103,577 |
| Median opening stations | 2 | 2 |
| Median week-four stations | 7.5 | 0 |
| Median week-four ordinary purchases | 3,392 | 808 |

In 17 pairs only the higher-draw side hit. In one pair only the lower-draw side hit. The higher side had greater opening broad response in all 48 pairs and higher ordinary purchases at week four in 47. Among the 22 pairs where it had no quality advantage it still led six hits to one. Among 17 pairs with both singles exposed nationally at launch it led eight to zero. Dates, campaigns, competition and prior careers differ. This comparison selects large contrasts and cannot price a change in the distribution.

The logged launch comparison averages regional broad response with and without learned act affinity while keeping the other inputs fixed. Across all 430 records, the median absolute proportional change was 1.14%. That measures one memory channel only. Fans, prior familiarity, accumulated contact, promotion and programmer recognition can carry career value separately.

## Two ways to lose a market

**Access.** At these settings the raw national log exceeds the unexposed cap only above zero. That is a separate test from the public response bend at +1.036. The [regional rules](../Systems/RegionalFitExposure.cs) require it for the usual chart, local sales and sustained station paths. Among initially held regions through week six, only 3/163 opened for nonpositive draws, all through requests. For positive draws 108/186 opened. These are fit exposure dates, distinct from delivery, stock and playlist inclusion.

**Conversion.** Even with all seven markets exposed at launch, only 3/140 nonpositive records hit versus 56/126 positive. Restrict the comparison to draws within half a standard deviation of zero and the rates are 3/58 and 12/49. This is an association across ranges, not proof of a discontinuity in purchase response at zero.

[Earlier station research](StationTrackRecordDesign.md) also found weak conversion among fully exposed singles. It tested group variances .15–.30 in a different profile and verified that the existing evidence-only spread switch can open markets. It did not establish a career benefit for that switch.

## Independent full-world test

Run p30n-groupTaste against p30g-live for 105 weeks on each of the same seeds. Only `--cell-group-variance` changes, from .25 to .60. The [group adjustment](../Systems/SingleCommercialFit.cs) replaces the shared record coefficient with the square root of .60 minus the group variance, and the group coefficient with the square root of the group variance. This keeps modeled variance per group fixed before other shifts. In the treatment the shared record coefficient becomes zero for the group draw. Song and performance remain shared. Enthusiasm and purchase response both use adjusted draws. The national exposure gate and title-wide flags still use the original value. This tests the distribution of disagreement, not deletion of the whole commercial-fit model.

No local-age replay, new visits, extra capacity, retail change, release-gap change or contract change ran in this test. Policies remain fixed but outcomes, later spending, signings and release slates can diverge. Opening records and major artist membership matched within seed. The [scorer](promotion30_group_taste.py) checked 2,940 regional closes, company reporting and market reconciliation across the four runs. Compare populations within each world. Do not match later records by ID.

### Fixed historical benchmark

Count Hot 100 debuts in weeks 53–93 with at least two observed Top 40s before debut. Use the first 13 weeks for peaks. History pools the two separate 105-chart windows in the [original benchmark](Promotion30.md). Career transitions allow 26 weeks after the second hit. The historical mid-chart rate was 138/380 (36.3%).

| Seed | Control #11–40 | Group taste #11–40 | Control second to third | Group taste second to third |
|---|---:|---:|---:|---:|
| 1001 | 15/126 | 32/179 | 15/88 | 34/95 |
| 2002 | 36/168 | 33/173 | 34/82 | 28/87 |
| Pooled | 51/294 (17.3%) | 65/352 (18.5%) | 49/170 (28.8%) | 62/182 (34.1%) |

There were more chances. At the old rate, 352 entries would have produced about 61 middle hits. Only four of the 14 additional middle hits exceed that arithmetic expectation. This is a descriptive split, not causal attribution. Grouping closely spaced same-act entries gives 50/291 versus 65/344. Across all acts combined the number of middle hits stayed at 243.

| Additional check | Live | Group taste |
|---|---:|---:|
| Proven acts peaking in Top 10 | 33/294 | 54/352 |
| Proven acts peaking #61–100 | 161/294 | 174/352 |
| Middle hits lasting at least four Top 40 weeks | 40/51 | 44/65 |
| Mean Top 40 weeks per middle hit | 4.96 | 4.77 |
| Acts reaching six hits, sum across seeds | 7 | 7 |
| First-time contenders reaching Top 10, zero observed priors | 94/535 | 84/533 |
| Major first-year single access | 81/147 | 102/146 |

### All follow-ups including uncharted releases

Use the launch cohort defined above, with 26 weeks to chart. The national draw is measured the same way in both worlds even though it plays different roles.

| National value | Live Top 40 | Group taste Top 40 | Live #11–40 | Group taste #11–40 |
|---|---:|---:|---:|---:|
| Below −.5 | 0/126 | 17/145 | 0 | 11 |
| −.5 to +.5 | 22/174 | 42/188 | 16 | 23 |
| Above +.5 | 68/130 | 66/156 | 32 | 29 |
| Total | 90/430 | 125/489 | 48 | 63 |

Seven low-draw hits came from seed 1001 and ten from 2002. Six of the 17 reached the Top 10. The low band is less predictive by construction when its residual no longer drives group purchases. These are different releases, so the 17 do not identify specific records rescued.

Industry single units moved from 510.07M to 509.70M. Major market net increased by $9.94M pooled, of which $0.92M was single net. Major company pretax increased by $3.71M, positive in both worlds. Campaign expense increased by about $19,000 with no budget rule change. The commercial gain includes LP and downstream changes. Two seeds cannot establish a durable gain.

## Recommendation

Preserve persistent song and performance differences and some possibility of commercial failure. Test the existing `--regional-fit-exposure-evidence` option independently under live memory. It lets observed local evidence qualify regardless of the raw draw, retaining the launch footprint and buyer cap. Then test an intermediate group variance on additional seeds. Track the joint distribution of #11–40, Top 10, duration, first-hit competition, long careers and company earnings. Test the two mechanisms separately before combining them. Do not let labels read the latent draw or add a chart-rank bonus.

## Reproduce

The [local-age test](Promotion30LocalAge.md) uses separate runs. Use fresh run tags for new simulations. The appeal reconstruction consumes the saved live six-week output. Its closest column selects the 48 non-overlapping within-seed act comparisons.

```powershell
python SimTools/promotion30_six.py --tag p30g-live
python SimTools/promotion30_appeal.py
./SimTools/RunPromotion30.ps1 -RunTag p30n -Arm groupTaste
python SimTools/promotion30_group_taste.py --tag p30n-groupTaste --control p30g-live
python -m unittest discover -s SimTools -p 'test_promotion30*.py'
```
