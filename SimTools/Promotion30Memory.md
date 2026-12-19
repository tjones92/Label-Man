# Scheduling with label memory

Ordinary LP access recovered much of the lost six-month coverage at majors. The new priorities also reached more artists on the opening mid-tier roster. The trade-off was fewer early singles, fewer mid-tier newcomers released within a year and fewer opening acts reaching the Top 40. Keep the switches experimental.

## Two comparisons

Both new policies use the [funded development](Promotion30Development.md) rules, existing staff and budgets. The first opens LP access and changes scheduling together. The second adds evidence from live shows to that same policy. Two uninterrupted 105-week runs per policy use seeds 1001 and 2002. The original and development controls are the prior completed runs. The separate LP-only switch is available for isolation, but these results measure the combined scheduling changes.

First contracts signed in weeks 1–54 have a full 52 weeks of follow-up at the signing label, including the signing week. Counts pool both seeds. The signings differ across simulated worlds.

| Tier and policy | Signed | Any by 13 weeks | Any by 26 weeks | Any by 52 weeks | Single by 52 weeks |
|---|---:|---:|---:|---:|---:|
| Major baseline | 153 | 22 | 142 (92.8%) | 152 (99.3%) | 92 |
| Major development | 147 | 35 | 112 (76.2%) | 146 (99.3%) | 113 |
| Major memory | 148 | 14 | 134 (90.5%) | 146 (98.6%) | 90 |
| Major memory and live draw | 147 | 19 | 132 (89.8%) | 147 (100%) | 81 |
| Mid-tier baseline | 164 | 24 | 43 (26.2%) | 100 (61.0%) | 85 |
| Mid-tier development | 167 | 35 | 105 (62.9%) | 135 (80.8%) | 118 |
| Mid-tier memory | 125 | 15 | 75 (60.0%) | 96 (76.8%) | 85 |
| Mid-tier memory and live draw | 128 | 17 | 76 (59.4%) | 96 (75.0%) | 89 |

With live draw, 40/53 and 56/75 mid-tier newcomers released in year one. At majors, all 147 newcomers released an LP. Among 136 major single plans, 54 LPs came out before the plan closed. Only 52 plans delivered their intended single and 84 expired. The earlier development model delivered 84 of 138. After opening LP access, an LP can satisfy the any-release measure while a single project stalls.

Of 77 major single plans that never recorded in the live variant, 53 encountered promotion congestion, 45 waited for stronger material, 35 encountered preparation capacity limits and 26 faced capital risk. These overlap. At mid-tier labels 22 of 32 acts without a first-year record returned to ordinary scheduling after waiting, and 10 bookings expired.

### Opening mid-tier roster

The same 925 opening artist-label pairs were verified across policies. Counts are artists through week 105. The hit measure follows new singles.

| Policy | Single | LP | Either | Top 40 |
|---|---:|---:|---:|---:|
| Baseline | 457 | 482 | 594 | 89 |
| Development | 439 | 469 | 575 | 89 |
| Memory | 455 | 508 | 605 | 80 |
| Memory and live draw | 467 | 511 | 615 | 74 |

## How meetings work

- A single plan no longer excludes its artist from ordinary LP decisions, including while a session is booked. An LP still has to clear the usual independent format clock, project, capacity and finance checks. It cannot consume the single commitment.
- A plan must be eligible, affordable, staffed and in the reviewed pool. Only the earliest signing week among bids competes with the rest of the roster. Recut requests retain the signing date. Within the oldest group, ordinary LP scores decide LP bids. Single decisions use adjusted scores. Dedicated financed slots and an ordinary first-ranked due follow-up retain priority.
- The ordinary score already includes material, expected contribution, career, momentum, contract obligations, spacing and current audience evidence. The experiment adds 1.25 points plus one eighth of a point per week waiting, capped at 4.25 total. Lifetime Top 40s plus Top 10s contribute a quarter point each up to one point. Top 10s get credit in both counts.
- An unbooked act with no active bid gets growing urgency after 13 weeks without a release as expiry approaches within 26 weeks. It peaks at 26 weeks idle, and the date must be no later than expiry. This uses contract risk as a proxy. The simulation does not add a new threat to leave or change renewal decisions.
- A bidder's momentum and follower order estimate contribute up to one extra point, fading over 13 weeks from signing. In the live variant an act can instead use a stronger room draw. Each room uses average arrivals specifically attributed to that act divided by capacity, capped at one point at 14%. The strongest room counts, fading to zero over 91 days from its last performance. This is a historical average with a recency adjustment. A single performance can qualify.
- Memory follows the label's current tier. A label that falls outside Major or MidTier keeps its existing plans under ordinary development rules. Seven such bookings occurred in the memory runs and five with live draw.

## Which signals changed choices?

The [meeting replay](promotion30_memory.py) removes one term at a time, holding available candidates and prior events fixed. These are local choices, not estimates of extra releases. Counts can overlap. The live variant had 4,089 scored ordinary single meetings.

| Removed factor | Different single winners |
|---|---:|
| Hit history | 1,192 |
| Commitment and waiting score | 530 |
| Oldest signing week rule | 259 |
| Expiry urgency | 100 |
| Buzz | 27 |

Only 117 of the 259 choices changed by strict age precedence went to an older plan. In the other 142, a roster artist won because the younger bid could no longer compete. This is a reason to test a second pass for younger bids when the oldest plan would lose to a roster artist.

Momentum and following alone changed zero choices in the memory runs. All 27 decisive buzz readings in the live runs used venue evidence. Nineteen had 26 weeks left. Ten issued from that slot and eleven winners had any subsequent same-label single. All 19 passed artists won a later-week single selection, and 15 issued a same-label single. These counts allow earlier work to issue and exclude later selections within the same meeting.

- At Barn Dance in seed 2002, Sonny L. Wright won in week 29 and issued in week 37. June Wells won the following week and issued in week 38.
- At Capitol in seed 1001, Del Carroll won in week 28 but the booking expired in week 45. Kim Black and the Strollers won in week 33 and released in week 58.

### Interpreting 14%

The [scouting threshold](../Systems/PlayerDesk.Leads.cs) concerns people attributed to one act on a bill. The [room model](../Systems/LocalSceneRoomService.cs) estimates that attribution from billing shares, prior appearances and keyed variation. It sets aside a house share. In the earlier seed-1001 week-12 save, using each act's strongest room and the scout's rounded average arrivals, 344 of 2,699 acts with credited shows reached 14% and 34 reached 20%. The median was 9.9%. Among 633 acts with at least five attributed nights in a room, 162 reached 14% in such a room. The cutoff signals a promising draw in this simulation. It cannot establish headliner strength or real-world ticket demand.

## Further scheduling tests

1. Check rights at the proposed issue date and move work forward or seek renewal before committing. In the live runs 55 of 104 single bookings dated at or after the recorded expiry were cancelled for rights or artist availability. The memory runs had 54 of 104. These use close-of-week terms and dates through week 97 for full expiry observation. Deals can renew, so a blanket veto would also block successful releases.
2. At majors, check for an LP advance single, pending material, competing campaigns and preparation work before booking another session for the act. Keep a separate measure of completed singles. Test whether a suitable LP advance actually satisfies the development brief.
3. Test the second pass described above, and reduce the weight of old hits after consecutive flops. The lifetime bonus changed far more decisions than either retention or buzz. Two seeds are insufficient for broad commercial conclusions.

## Reproduction

Use fresh tags when the outputs already exist. The memory scorer uses the p30f-development comparison files and raw controls.

```powershell
dotnet build 'Label Man.sln' --no-restore
./SimTools/RunPromotion30.ps1 -RunTag p30g -Arm memory
./SimTools/RunPromotion30.ps1 -RunTag p30g -Arm live
python SimTools/promotion30_memory.py
python SimTools/promotion30_memory.py --arm p30g-live --controls p30g-memory
python -m unittest discover -s SimTools -p "test_promotion30*.py"
```

The memory arm enables funded sessions, parallel LPs and label memory. The live arm adds only venue evidence. The build passed with the existing HolderMoveChecks.Name warning. All 108 native checks and 30 Python tests passed. The four new runs passed all 2,940 regional closes, plan replay and meeting checks. Defaults remain unchanged.
