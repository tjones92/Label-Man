# Where hit careers stall under the #30 retail plateau

The ordinary profile now uses #30 alone. To repeat the old control, pass
`--chart-exposure-plateau-rank=20`. The two archived #30 runs in
[SingleDemandAge](SingleDemandAge.md) also use experimental Circle fandom
and cell response. These results apply to that combination. The profile
change only adopts the retail setting.

Run `python SimTools/career30.py` on those archives and the recovered charts.
The two career30 CSVs in SimLogs retain the milestone and entry rows.
History starts on 1959-12-28 and covers 105 charts. Simulations include the
opening chart at week zero and weeks 1–105, as in the original benchmark.
Count distinct records reaching the Top 40 by printed credit and title in
history and by IDs in simulation. Earlier careers are unobserved.

## Distinct acts reaching a milestone

| Top 40 hits | History | 1001 | 2002 |
|---|---:|---:|---:|
| 1 | 308 | 387 | 404 |
| 2 | 111 | 109 | 101 |
| 3 | 61 | 37 | 38 |
| 4 | 33 | 17 | 12 |
| 5 | 24 | 8 | 7 |
| 6 | 17 | 2 | 4 |

For each milestone through week 79, count whether the act adds another
hit by 26 weeks later, including simultaneous hits and records already
charting. Separately count new releases and new Hot 100 debuts strictly
after the milestone in those 26 weeks. Pool the two seeds.

| Hit reached | Advance in history | Advance in sim | Sim released again | Sim charted another record |
|---|---:|---:|---:|---:|
| 1 | 80/241 | 104/627 | 587/627 | 285/627 |
| 2 | 47/87 | 44/153 | 148/153 | 124/153 |
| 3 | 27/44 | 20/52 | 50/52 | 45/52 |
| 4 | 22/26 | 13/18 | 18/18 | 18/18 |
| 5 | 15/19 | 3/7 | 7/7 | 6/7 |

After hit two there were 295 singles, two observed drops and three
disbandments or retirements. All 145 comparable first follow-ups were
on the same label. After hits three and four there were no observed drops.
This measures continued releases and affiliation. Promotion effort is
not identified. Across milestones 2–5 with paired launches, the fan pool
grew in 211/220 cases and mean regional recognition grew in 199/220.
These are aggregate audiences, not individual retention histories.

## Opportunity versus conversion

Restrict milestones to week 67 so every new debut in the next 26 weeks
gets a full 13 chart weeks. A title may occur in several milestone windows.
History only observes charting titles. Two sides can chart separately.

| Milestone | History entries per act | Sim singles per act | Sim entries per act | History hits per entry | Sim hits per entry |
|---|---:|---:|---:|---:|---:|
| 2 | 125/73 | 253/132 | 184/132 | 74/125 | 50/184 |
| 3 | 89/40 | 77/39 | 65/39 | 54/89 | 28/65 |
| 4 | 59/22 | 23/12 | 20/12 | 39/59 | 10/20 |

After hit two, expected new hits per act are 0.38 versus 1.01.
Holding simulated conversion fixed and substituting historical entries
per act yields 0.47. Holding entries fixed and substituting historical
conversion yields 0.83. These are arithmetic comparisons with no feedback.
Both seeds show low conversion (29/97 and 21/87). At four hits even
historical distinct debut weeks per act (55/22) exceed simulated releases
per act. Check the recent-hit major label gap in LabelReleaseProgramme
and paired sides before adjusting release schedules.

## Follow-ups in the original second-year benchmark

For debuts in weeks 53–93 count hits strictly before debut and score the
first 13 chart weeks. Here 4+ includes the scarce deeper careers.

| Priors | History #11–40 | Sim #11–40 | History #61–100 | Sim #61–100 |
|---|---:|---:|---:|---:|
| 2 | 16/58 | 19/163 | 21/58 | 105/163 |
| 3 | 4/34 | 15/76 | 22/34 | 38/76 |
| 4+ | 46/100 | 11/36 | 20/100 | 14/36 |

Exactly four priors produced 12/23 simulated hits versus 11/17 in history.
Across 4+ the figures are 17/36 versus 66/100. Removing simultaneous
same-act debuts leaves 54/80 historical hits. The 63 historical entries
with six or more prior hits count follow-ups by a much smaller set of acts.

Median sales by release age, with priority purchases separated in week four.
Ordinary includes fan purchases outside priority. Column medians need not add.

| Priors and peak | Launch fans | Week 1 | Week 4 | Priority 4 | Ordinary 4 | Quality | National fit draw |
|---|---:|---:|---:|---:|---:|---:|---:|
| 2, #11–40 | 121092 | 3947 | 11913 | 5983 | 5660 | .784 | .80 |
| 2, miss | 108135 | 3776 | 4985 | 3202 | 1319 | .721 | .10 |
| 4+, #11–40 | 164445 | 5885 | 21010 | 12905 | 6321 | .763 | .88 |
| 4+, miss | 165901 | 5422 | 4941 | 3860 | 1174 | .739 | −.45 |

The revised scorer reads the combined song, performance and record draw
from FAME_PAIR. The original calculation used the record component alone.
At two priors the Top 40 rate is 1/51 with a negative national draw and
42/112 otherwise. At 4+ it is 0/13 and 17/23. The draw is one component
of commercial fit. Quality, exposure, sales and chart feedback also vary.
Circle's WaveShare uses current response and prior filled purchases, so a
large audience can coexist with weak subsequent buying. Compare matched
quality and exposure while varying the dependence of returning fans on
the new record's public response. Track Top 10 overshoot, new acts and
six-hit careers across more seeds. This screen cannot establish causation.

## Live tests of regular buyers and release timing

Both experiments keep the #30 plateau and ordinary buyer overlap. Run
the following with the `$screen` and `$extra` definitions from
[SingleDemandAge](SingleDemandAge.md) and the archived demand26-30 control.

```powershell
$common = $extra + '--chart-exposure-plateau-rank=30'
& ./SimTools/RunFanAttachmentScreen.ps1 @screen -RunTag career30-resilient -Extra ($common + '--cell-circle-resilience')
& ./SimTools/RunFanAttachmentScreen.ps1 @screen -RunTag career30-gap9 -Extra ($common + '--slate-major-hit-act-gap=9')
python SimTools/career30_screen.py
python SimTools/test_career30_screen.py
```

The scorer writes career30-screen-summary.csv and career30-screen-launches.csv
in SimLogs. Run with `--control` to score only the archive. Each world runs
105 weeks. Compare seeds 1001 and 2002 separately before pooling. The worlds
diverge, so matching a record ID across runs would not hold the song fixed.

* **Regular buyers.** SingleCommercialFit.AudienceResponse uses the same
  underlying appeal in fan and public response, with different thresholds
  and group weights. The fan response does not directly read public chart
  success. In weeks 2–6 only, the experiment uses (1 + fan commitment) / 2
  in the Circle diffusion pool. It retains the initial audience, local
  circle size, continuity, awareness, attention and prior purchase limits.
  It leaves the collector schedule, ordinary orders and requests unchanged
  directly. Subsequent outcomes feed back into all of these.
* **Timing.** The separate nine-week arm changes the minimum spacing of
  programme singles at AI majors for acts with a Top 40 in the last 26 weeks.
  There is no guarantee that a record will launch at the minimum.
* **Two sides.** As in analyze_hit_followups.py, chain consecutive debuts by
  the same act less than four weeks apart. Keep the better position each
  week, recompute first hit dates, then count careers and chart windows
  from scratch. This proxy can group separate discs and miss delayed flips.
  It reduces historical six-hit acts from 17 to 15. After the second hit
  there are 100 events for 71 historical acts and 179 for 127 simulated
  controls over the next 26 weeks, both 1.41 per act. Within 13 weeks
  59/100 versus 50/179 convert. After four hits the respective frequencies
  are 40/20 and 18/10 with conversion of 31/40 and 10/18.

### Promotion in the #30 control

Here the denominator is all singles released in weeks 2–79 with at least
two observed hits before release. Follow each for 26 weeks. This includes
off-chart records and differs from the second-year chart-entry benchmark.

* Of 95 major-label launches, 75 received the full plug, 19 were routine
  and one lacked a routing observation. These groups produced 25, six and
  zero hits. Routing is selective and limited to participating labels.
* Across labels, 86 of 400 releases hit. Only three received extra campaign
  spending. Six hit before week four, 31 in week four and 49 later.
  RecordCampaignSpend.IsBreaking requires a non-falling Top 40 position
  in weeks 2–12. CompetitorManager.ProcessRecordCampaigns also checks
  capacity, cash reserves and booking expiry. For booked singles the
  four-week programme limits both additional spending and weekly push.
* There were 121 titles at #41–60 with a flat or improving rank or a new
  entry in weeks 2–12 before crossing into the Top 40. Of these 78 made
  it anyway and 43 missed. Of 111 campaign cuts, 106 never charted and
  none hit. An observed cut or absent extra spend cannot establish what
  buying another week of promotion would do.

### Results and decision

Retain the #30 control, including the 12-week major gap. Leave Circle
resilience off. All six archives passed the regional inventory, allocation,
reconciliation and settlement checks. The second historical sample resets
the clock on charts 106–210. After grouping likely paired sides it has
22 six-hit acts and 65/109 conversions after hit two.

For the original title benchmark, career counts below are averages per
world. The remaining columns pool both seeds. Progression follows acts
for 26 weeks from their second hit. Peak bands use weeks 53–93 debuts
with at least two earlier hits and 13 weeks of follow-up.

| Arm | 3 hits | 4 hits | 5 hits | 6 hits | Advance 2 to 3 | #11–40 | Top 10 |
|---|---:|---:|---:|---:|---:|---:|---:|
| History | 61 | 33 | 24 | 17 | 47/87 | 66/192 | 33/192 |
| Control | 37.5 | 14.5 | 7.5 | 3 | 44/153 | 45/275 | 41/275 |
| Resilience | 37.5 | 12.5 | 5.5 | 2.5 | 37/160 | 46/270 | 27/270 |
| Nine weeks | 31 | 11 | 6.5 | 2.5 | 34/148 | 38/241 | 23/241 |

Under resilience the middle band rises from 19/163 to 23/155 at two
priors and 11/36 to 15/43 at four or more, but falls from 15/76 to 8/72
at three priors. Overall middle counts move from 24 to 20 on 1001 and
21 to 26 on 2002. Multi-hit Top 10 counts decline on both seeds.
New signings' Top 10 counts are 185/11855, 186/11706 and 218/11763
respectively across the three simulated arms, measured at launch.

For all eligible launches with two or more priors, split at zero on
the logged combined national appeal draw. Sales are fourth-week medians.
Ordinary sales include non-priority fan orders.

| Arm and draw | Priority | Ordinary | Total | Charted | Peak #41–60 | Top 40 |
|---|---:|---:|---:|---:|---:|---:|
| Control negative | 1473 | 702 | 2324 | 100/183 | 11/183 | 3/183 |
| Resilience negative | 2926 | 764 | 3967 | 118/193 | 24/193 | 2/193 |
| Control nonnegative | 4035 | 3379 | 8285 | 194/217 | 32/217 | 83/217 |
| Resilience nonnegative | 4086 | 3479 | 8685 | 162/188 | 28/188 | 76/188 |

On negative draws median launch fans were 105035 and 106071 and quality
was .732 and .735. Priority rose on both seeds. The response moved sales
and lower chart positions without reliably generating hits. A much larger
ordinary sales gap remains. Check the demand of familiar occasional buyers,
radio exposure and campaign expiry on marginal titles before raising
priority further. The chart comparison cannot distinguish those causes.

At majors with a hit in the prior 26 weeks, median spacing fell from 12
weeks on each seed to nine and ten. Launches rose from 184 to 195, but
hits fell from 45 to 35 (21 to 18 and 24 to 17). Routine launches rose
from 21 to 37. Full or purchased plugs fell from 158 to 154, with six
and four unobserved decisions respectively. Top 10 counts held at 18.
This suggests checking promotion capacity before shortening spacing.
After grouping likely paired sides, conversions after hit two were
50/179 in control, 44/166 under resilience and 33/148 under shorter spacing.
Two seeds give a directional screen. They do not establish a stable effect
size or prove that promotion limits cause the shortfall.
