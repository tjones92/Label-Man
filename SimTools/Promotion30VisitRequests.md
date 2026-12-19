# Can listener requests earn a second week after a rep visit?

**Keep the rule experimental.** In four 52-week simulations, 27 extra weeks of play produced two immediate graduations among 25 observable extensions. They cost 27 other records an audition. Eight of those records had no other reporter that week, and five still had no reporter play over the next four weeks.

## What changed

The [visit experiment](Promotion30Visits.md) ran on seeds 5101, 5202, 5303 and 5404 with 50% group variance and ordinary regional expansion. Only new fit seats won through a fourth-week visit qualified, including held-back contacts. This isolates the gap found in the [retention audit](Promotion30Retention.md). Other fit trials retain their usual rules. No live defaults changed.

The following meeting uses the existing listener request calculation, prior spin tier, station reach, regional enthusiasm, threshold and keyed draw. Ordinary ranking goes first. Supported continuations compete with name requests in the existing two Light slots, ahead of new picks. The visit receives no further request check. Each review also replays the same meeting with only the new eligibility removed. This keeps other pitches, ordinary requests and rival scores fixed.

| Seed | Redirected wins reviewed | Supported | Regular without change | Extra weeks | Displaced |
|---|---:|---:|---:|---:|---:|
| 5101 | 9 | 7 | 0 | 7 | 7 |
| 5202 | 9 | 7 | 0 | 7 | 7 |
| 5303 | 11 | 6 | 1 | 6 | 6 |
| 5404 | 12 | 9 | 2 | 7 | 7 |
| Total | 41 | 29 | 3 | 27 | 27 |

All 41 received a check. Two supported titles already graduated and one unsupported title graduated. Every other supported title won a second week. Retention rose from 3/41 (7.3%) to 30/41 (73.2%) in the same meetings. Four additional held-back wins received checks and none stayed. End-of-run placements without a review are excluded.

## What happened to the records

The extra weeks displaced 26 fit trials and one name trial. Twelve had no other station in their region at that meeting. Each group contains 27 distinct records. Two changes in week 52 lack follow-up and are excluded below. Week zero is the extension decision.

| Subsequent outcome | Extended (25) | Displaced (25) |
|---|---:|---:|
| Same station at +1 | 2 regular | 1 regular, 6 trials |
| Same station at least once in +1 to +4 | 2 | 9 |
| Same station at +4 | 1 | 3 |
| Any reporter in that region in +1 to +4 | 16 | 17 |
| Any reporter anywhere in +1 to +4 | 22 | 17 |
| National Top 40 at least once in +1 to +4 | 6 | 2 |

The immediate seat exchanges are attributable to the rule. Later outcomes are descriptive. The two groups differ in release age, previous airplay and demand. These data cannot establish lost hits or incremental sales. The archived p31D playlists matched exactly up to the first change in each seed, and the replay identified the exact first gains and losses. In those four cases, none of the displaced records would have stayed at that station the following week in the archive. Later records are never matched across diverging worlds.

The next test should ask whether request strength predicts graduation well enough to justify displacing a fresh trial. Compare the strongest and weakest supported bids over more seeds before choosing a threshold. Keep the same capacity and measure lost first hearings.

## Reproduction

~~~powershell
dotnet build "Label Man.sln" --no-restore
./SimTools/RunPromotion30.ps1 -RunTag p32 -Arm live -Weeks 52 -Seeds 5101,5202,5303,5404 -GroupVariance .50 -Visits all -VisitRequests
python SimTools/promotion30_visit_requests.py
~~~

Use an unused tag for reruns and pass the same tag to the scorer with --tag. It requires the p31D archive. SimLogs/p32-review-results.csv contains the 45 reviews. SimLogs/p32-seat-followup.csv contains both sides of each change, indexed by seed, week, station and record. All 54 have artist and record IDs. Eleven titles were unavailable in the lean logs. Blank future observations indicate censoring. Control columns apply only to the first changed week in each seed.
