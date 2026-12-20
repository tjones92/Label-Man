# AI label coordination trial

**Keep these changes experimental.** In two 105-week worlds, the combined policy gave more newcomers singles and reduced cancellations. It also reached fewer existing mid-tier artists and reduced major-label market net in both seeds. The [design handoff](AILabelRealismHandoff.md) describes the wider programme. This trial implements the four scheduling priorities.

## What changed

All new [runner arms](RunPromotion30.ps1) build on [live memory](Promotion30Memory.md). Defaults and player decisions are unchanged.

| Arm | Decision |
|---|---|
| link | An actual LP advance can fulfill a funded first-single launch on the same label, artist and deal. The [slate](../Systems/CompetitorManager.ReleaseProgramme.cs) cancels the redundant booking, releases its holds and desk, preserves any sunk cost and leaves the LP awaiting delivery. An ordinary LP or a failed launch earns no credit. |
| hear | Includes link. For a still-unrecorded funded single within its window, [A&R](../Systems/CompetitorManager.AlbumReleasePractice.cs) can hear an LP track even when the routine commission roll declines it. The extra route checks single spacing, market eligibility, an unissued track and positive incremental economics. Normal launch gates remain. This is a first test of a launch commitment. It does not model a contractual promise to record a specific song. |
| rights | [Single ranking](../Systems/CompetitorManager.Development.cs) discounts a term with little room for delay. At four weeks of slack there is no adjustment. Each week closer costs a quarter point and a quarter of the retention premium, capped at one point and the entire premium at expiry. Unknown dates incur no penalty. Spare work can prioritize a booking that could still beat the deadline. Renewal policy stays unchanged. |
| second | When the oldest eligible cohort loses a single to an ordinary act, younger bids can win by strict improvement. A winning older plan, an ordinary first-ranked due follow-up, financed slots and LP precedence remain protected. |
| cool | Halve only the lifetime hit premium after at least three recorded flops, across career states. The existing career counter can bridge peaks of 41–60. |
| combined | Enable all five switches. |

## Two-seed comparison

The control is p30g-live. The trial is p30h-combined. Seeds 1001 and 2002 each ran for 105 weeks. First signings in weeks 1–54 have 52 weeks of follow-up at the signing label, including signing week. Counts pool both seeds. Signing decisions diverge, so the newcomer samples differ.

| Outcome | Live | Combined |
|---|---:|---:|
| Major first-year single | 81/147 (55.1%) | 134/180 (74.4%) |
| Major any format by 26 weeks | 132/147 | 165/180 |
| Major any format by 52 weeks | 147/147 | 178/180 |
| Mid-tier first-year single | 89/128 (69.5%) | 110/147 (74.8%) |
| Mid-tier any format by 52 weeks | 96/128 (75.0%) | 124/147 (84.4%) |
| Opening mid-tier roster with either format | 615/925 | 602/925 |
| Opening mid-tier roster with a new Top 40 | 74 | 74 |
| Major follow-up within 26 weeks of first observed Top 40 | 77/79 | 86/90 |
| Mid-tier follow-up on the same measure | 72/77 | 71/76 |
| Major market ledger net | $419.62M | $406.42M |
| Mid-tier market ledger net | $105.07M | $105.42M |

Market net excludes company expenses. Major units barely changed, from 202.32M to 202.53M. Major net fell by $3.04M in seed 1001 and $10.17M in seed 2002. Check promotion, unit margins, returns and catalogue mix separately before drawing conclusions about the cost of extra launches.

### What happened to the bookings?

- **Major first-year single plans.** Control delivered 52 of 136 through the booked session and 84 expired. Combined delivered 67 of 164 through the session and 48 through an LP advance. Another 47 expired and two were shelved. Direct and alternate delivery are separate columns in the [development scorer](promotion30_development.py).
- **All 105 weeks.** The 78 substitutions (32 and 46) were all at majors. Every one matched a same-week AlbumWithPromo issue and a terminal cancellation of the redundant slot. None followed another observed single by less than six weeks. Of the 78, 77 had no paid take on the replaced slot. In seed 2002, artist_08057 had a $3,807.18 approved master gen_9166 in week 53. The week-60 advance gen_10602 closed the plan. The original payment remained attached to gen_9166. The practice logs contain 72 extra-route approvals, which are decisions and should not be counted as 72 additional releases.
- **Rights.** Using the previous close-of-selection-week definition and intended dates through week 97, bookings at or beyond term fell from 104 to 34. Among these, 55 versus 15 ended for rights or artist unavailability and 40 versus 17 issued. Across all observed major and mid-tier single bookings the combined cancellation reason fell from 154/3,475 to 94/3,551. This category still includes non-contract exits. The new meeting file also captures the term known at ranking time. Its 39 selected at-risk dates across the full horizon use a different window and exclude dedicated financed work.
- **Second pass.** Of 4,181 ordinary single meetings, 83 changed winner in local replay (79 major and four mid-tier). Of 60 changes with 26 further weeks, 36 selected artists had a later same-label single in that window. This includes releases from other projects. Restoring full hit credit for rows with three or more flops while retaining the second pass changed 302 choices (152 and 150). Neither replay measures additional records in a changed world.

## Verification and next comparison

The build passed with the existing HolderMoveChecks.Name warning. All 118 native checks and 33 Python tests passed. The 26-week smoke test passed 182 regional closes. Both full combined runs passed 1,470 regional closes in total, meeting replay, desk and payment checks, and issue matching. Both earlier live controls also passed the updated replay. Full trials were uninterrupted. Checkpoint continuation of the new combination remains unverified.

Use a fresh run tag for repeats and substitute it in the comparison commands. The scorer expects the earlier p30g-live control files.

```powershell
dotnet build 'Label Man.sln' --no-restore
./SimTools/RunPromotion30.ps1 -RunTag p30h -Arm combined
python SimTools/promotion30_memory.py --check-run p30h-combined-requests-1001
python SimTools/promotion30_memory.py --check-run p30h-combined-requests-2002
python SimTools/promotion30_memory.py --arm p30h-combined --controls p30g-live
python -m unittest discover -s SimTools -p "test_promotion30*.py"
```

Run link against live, then hear against link. Compare rights, second and cool separately against live. The combined trial cannot tell us which intervention produced the net decline. Keep the opening cohort and measure the later opportunities of displaced acts alongside newcomer access.
