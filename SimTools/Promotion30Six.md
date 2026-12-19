# What happens to a hit-maker's next single?

**Test local pitch timing first.** Keep the same visits and budgets. The best lead is a stocked region where sales are growing but the record has yet to get a hearing. The apparent benefit of adding another station in a region already playing the single shrinks sharply when comparing the same record across regions. Neither result measures the return on paying a promoter.

## Scope

This [read-only trace](promotion30_six.py) follows the [Promotion 30 directive](Promotion30.md). It reads p30g-live seeds 1001 and 2002. Both use the experimental live-memory and Circle settings. No simulator changes, resource reallocations or new draws. These are the same worlds as the control for the finished-master test. Do not count that test as independent replication.

Start with every single released in weeks 2–79 by an act with at least two distinct Top 40 records in the observed charts strictly before launch, including opening inventory. Age one is the issue week. Trace six weeks and score the best position over 26 weeks including release. This answers what becomes of **launches**. The frozen chart benchmark instead starts with second-year Hot 100 debuts and follows 13 weeks. Keep its denominator separate.

| Seed | Launches | Top 10 | #11–40 | #41–60 | #61–100 | Never charted |
|---|---:|---:|---:|---:|---:|---:|
| 1001 | 193 | 14 | 14 | 21 | 87 | 57 |
| 2002 | 237 | 28 | 34 | 26 | 82 | 67 |
| Total | 430 | 42 | 48 | 47 | 169 | 124 |

## From selection to the first playlist

* 427 issues linked to single slate records. Three were LP advances. 405 had a matching observed choice, made a median eight weeks before release. Missing decisions stay blank. The sample excludes rejected alternatives and never-issued plans.
* Of 225 major and mid-tier selections with an A&R ranking, 131 were originally ranked first and 19 peaked at #11–40. Six of 94 lower-ranked selections reached that band. Different bids and roster obligations prevent treating that difference as a cost of development.
* Of 105 standalone major launches, 75 had a full or purchased plug and 30 were routine. The former produced 17 Top 40s including 11 middle hits. The latter produced two Top 40s, both Top 10. The label chose what to promote.
* All 430 had a positive launch booking and opening stock in all seven regions. At age four, 426 were booked and 424 stocked everywhere. None remained booked at age five. A booking does not establish that a rep visited.
* 111 singles had no first-week playlist seat. Seven eventually hit, including six middle hits. Of 1,620 initial placements, 1,230 returned to that station in week two. First placements count accepted seats, with no denominator of pitches or refusals. They measure neither spins nor audience size.
* By week two, 135 had seats in at least four regions. 63 of those eventually hit, versus 27 of 295 with narrower coverage. The split was 20/47 versus 8/146 in seed 1001 and 43/88 versus 19/149 in 2002. No title had hit yet. Wider early play is informative, but stronger material can earn both play and sales.

## The first six weeks

Medians per title by eventual peak. Each pair shows **#11–40 / #41–60**. Ordinary purchases are cleared copies less priority purchases and include other fans. The demand panel uses the preceding playlist. A week-four station choice can first enter that panel in week five.

| Age | Stations | Regions | Ordinary purchases | Priority purchases |
|---|---:|---:|---:|---:|
| 1 | 3 / 2 | 2 / 2 | 998 / 1,066 | 3,016 / 3,817 |
| 2 | 6 / 5 | 4 / 3 | 2,849 / 2,396 | 2,890 / 3,759 |
| 3 | 6.5 / 6 | 4 / 3 | 3,779 / 2,813 | 3,572 / 5,648 |
| 4 | 13 / 7 | 5 / 4 | 6,494 / 3,998 | 4,812 / 7,592 |
| 5 | 17 / 9 | 5 / 4 | 10,000 / 6,327 | 2,686 / 3,579 |
| 6 | 21.5 / 12 | 6 / 4 | 15,249 / 7,258 | 212 / 278 |

The near misses had **more** priority purchases at every age. The gap in ordinary purchases opened before bookings ended. Of 48 middle hits, 26 first reached the Top 40 after age six. A six-week verdict would miss over half of them. The 169 records peaking at #61–100 had a different trajectory, with median station counts of 2, 2, 1, 1, 1 and 1. A late intervention near #40 cannot reach most of that group.

To limit feedback from crossing the threshold, exclude titles that hit by the end of age four. For the remaining 34 future middle hits and 47 near misses, decompose the **mean** week-four playlist count.

| Source of week-four seat | Future #11–40 | #41–60 |
|---|---:|---:|
| Same station last week | 9.74 | 7.06 |
| First add at station in previously playing region | 3.53 | 1.70 |
| First add in a region new to the record | 0.65 | 0.66 |
| Return after a gap | 0.03 | 0.06 |

Both groups retained most week-three seats. More returning stations largely reflects more existing placements. Additional stations inside previously playing regions separated the groups in both seeds. The national song, performance and record draw also differed. Across all 430 titles, none of 126 below −0.5 hit. In the moderate band [−0.5,+0.5], 14/57 with wide week-two play hit versus 8/117 with narrower play. Median quality was .764 versus .728. Keep hidden draws and future chart outcomes out of AI decisions.

### One artist, two follow-ups

In seed 1001, artist_00803 had two singles on the same label, each chosen 15 weeks ahead. At age three gen_3982 was #62 on 23 stations across five regions with 4,557 ordinary purchases. Gen_7549 was #59 on seven stations across six regions with 4,653 ordinary purchases. At age six the first had 35 stations and 20,959 ordinary purchases, the second six stations and 5,948. The first peaked at #26, the second #56. The second had four prior hits versus two and higher recorded quality, but a weaker national draw. Counting regions alone misses the difference in rotation depth.

## Which opportunity deserves a test?

Use a retrospective comparison inside the same title and seed. Require stable ownership through age five, a live booking at three, no Top 40 through three, three observed stocked reports, distribution coverage and copies remaining before restock at three. Separate never-played regions from those with one or two current stations. Exclude regions that lost all play and those with three or more current seats. Growth means week-three total sales exceeded each of the two prior reports. Compare a first placement at any additional station in week four against none. Look at the change in ordinary units from three to five.

| Age-three territory | New station next week with growth | Without growth |
|---|---:|---:|
| Never played | 94/443 | 12/1,024 |
| One or two stations | 159/397 | 11/124 |

In growing territories with one or two stations, median ordinary growth was 798 copies with a new station versus 190 without. That comparison mixes different records. Within each record and exact week-three station count, average the change separately over regions with and without an add, then subtract. Keep only groups with both outcomes.

| Starting play | Matched groups | Median difference | Seed 1001 | Seed 2002 | Positive |
|---|---:|---:|---:|---:|---:|
| None | 40 | +106 | +178 | +48 | 25/40 |
| One or two | 50 | −2 | −104 | +24 | 25/50 |

These 90 comparisons span 74 titles. The second row has a skewed distribution with a pooled mean of +175, so a near-zero median cannot rule out valuable individual adds. Region size, local taste, sales before the add, station reach, competition and other changes remain uncontrolled. The same title can contribute multiple groups. The stable-owner filter, station counts and ordinary purchase split are research diagnostics. The label cannot know future transfers or read hidden buyer categories.

## Next controlled comparison

Follow stage 1 of [Promotion 30](Promotion30.md). Instrument dated service and confirmed independent play first. A silent playlist cannot prove a rep never visited. Compare global and local pitch age on the same reference visits, retaining the national age curve, staffing, booking duration, cash, release dates and buyer rules. Check a week-six first hearing against a repeat, with identical immediate inputs outside the target territory. Separately screen supply for stockouts and inbound orders. Do not add a free visit or grant automatic rotation.

If that works, test moving one existing visit for one label with a keyed holdback. Record refusals, the displaced market, incremental label contribution after costs, repeat play and ordinary sales at +1, +2 and +4. Keep the historical chart and career checks separate. A station add is not a sale, and the matched differences above are not incremental return estimates.

## Reproduce

```powershell
python SimTools/promotion30_six.py --tag p30g-live --seeds 1001 2002
python -m unittest discover -s SimTools -p 'test_promotion30*.py'
```

The scorer checks complete runs and regional reconciliation, station coverage and unique seats, launch clocks, seven reports per title-week, sales totals, and the lag between station placement and the listener panel. Under SimLogs, p30g-live-six- prefixes titles, weekly, adds, regions, local, matched and summary CSVs. Join by seed and recordId, then age and region where applicable. The adds table groups first placements by seed, age and station decision source. Age seven is read only to check continuation of week-six placements. Weekly net is cumulative label net for that record, so never sum it over ages.
