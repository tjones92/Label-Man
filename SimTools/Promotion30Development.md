# Funded first sessions

The experiment improved mid-tier first-year access in both seeds. It also reduced release coverage for the opening mid-tier roster and delayed some major-label debuts. Keep it opt-in while testing how labels allocate scarce bookings.

## How it works

The [development plan](../Systems/CompetitorManager.Development.cs) covers live first contracts at AI majors and mid-tier labels. Existing contracts, ordinary re-signings and other tiers keep their usual rules. The player sale-with-act transfer has a separate finished-master path. The thresholds below are experimental assumptions.

1. At signing, an acquired master takes precedence. With albums enabled, Jazz or musicianship of at least .75 plus songwriting of at least .65 leads to an LP plan. Otherwise studio performance of at least .60 or positive momentum means immediate single. The remaining performers get four weeks before bidding for a single. That lead adds no automatic skill increase.
2. Each label uses one numbered desk per whole A&R staff equivalent, including founder coverage. The least loaded desk takes the plan and can manage one funded project at a time. The desk controls availability and the keyed listening error. Existing repertoire search, material review and LP assembly do the musical work. Desk zero means waiting for staff. A purchased master with its act follows the buyer's existing deal and delivery terms without a second studio charge. The headless screen had no such transfers.
3. The label signs first. A commitment starts when an eligible plan wins a real dated slot and can reserve forecast production after existing obligations. Among competing plans the highest ordinary score wins. A due first-ranked follow-up or dedicated financed slot cannot be overridden. While waiting, the plan restricts ordinary bidding to the intended format. An unbooked plan returns to ordinary scheduling after 26 weeks from signing. A booked plan retains its normal expiry window. Holds survive delays and clear on payment or cancellation. Actual cost is charged once at recording. Material, marketing, risk, preparation capacity, cash and issue gates still operate.
4. A&R hears the paid master using the existing quality blend plus a scouting-dependent error. A result within .10 of the act's expected quality or better is approved. A first single up to .20 below expectation can receive one recut. It has to win a different slot and secure new money. Lower scores, failed second takes and rejected LPs end the booking. Cancelled singles use the existing shelf. An approved master can still miss its release window.

## First-year access

Two 105-week runs, seeds 1001 and 2002. The three controls are the previous completed runs. Count first contracts in weeks 1–54 and a single or LP issued by the signing label within 52 weeks including the signing week. Cohorts change as each world evolves.

| Tier and policy | By 26 weeks | By 52 weeks | Single by 52 | LP by 52 |
|---|---:|---:|---:|---:|
| Mid-tier baseline | 43/164 | 100/164 (61.0%) | 85 | 40 |
| Mid-tier unrestricted priority | 114/163 | 145/163 (89.0%) | 132 | 59 |
| Mid-tier protected priority | 102/159 | 129/159 (81.1%) | 124 | 52 |
| Mid-tier development | 105/167 | 135/167 (80.8%) | 118 | 65 |
| Major baseline | 142/153 | 152/153 (99.3%) | 92 | 150 |
| Major development | 112/147 | 146/147 (99.3%) | 113 | 146 |

Mid-tier access reached 67/82 and 68/85, compared with baseline 51/83 and 49/81. Major single access rose from 60.1% to 76.9%, while any release within six months fell from 92.8% to 76.2%. The plan can hold up an LP while a single is being attempted.

| Tier and purpose | Signed | Funded | Recorded | Approved | Issued via plan | Any release |
|---|---:|---:|---:|---:|---:|---:|
| Major immediate | 40 | 40 | 27 | 25 | 23 | 40 |
| Major developing | 98 | 98 | 65 | 64 | 61 | 97 |
| Major LP | 9 | 9 | 9 | 9 | 9 | 9 |
| Mid-tier immediate | 37 | 32 | 30 | 27 | 26 | 29 |
| Mid-tier developing | 117 | 92 | 87 | 80 | 78 | 93 |
| Mid-tier LP | 13 | 12 | 12 | 11 | 11 | 13 |

Each column counts people once. The 314 plans led to 294 bookings and 239 paid recordings costing about $765,340. The first-year reviews included 20 recut decisions and three outright shelves. Approval led to 208 releases via the plans. Ordinary scheduling also delivered releases after plans ended.

At Bayside Records in seed 1001, The Six Pearls signed in week 5. Desk 1 booked a session in week 9. Their $2,004 first take in week 16 earned a recut. A new booking in week 19 led to a $2,044 recording in week 33, approved and issued in week 34.

### Where plans stalled

- Of 32 mid-tier acts with no first-year release, 22 never secured funding, three secured a booking without recording, five recorded without approval and two received approval without issue. Of all 31 unfunded acts, 24 encountered a busy desk and 27 lost on score at least once. These groups overlap. No explicit production-cash rejection appeared for these acts in the single meetings.
- At majors, 46 funded artists never recorded through the plan. All 46 bookings expired. Of these, 26 faced preparation capacity delays and 26 faced promotion congestion at least once. The causes overlap. Of those 46 artists, 45 still released through ordinary scheduling.
- The full runs included another 39 late mid-tier signings with no whole desk available at assignment, all from week 87 onward. None reached funding before the run ended. All artists in the complete first-year cohort had desks.

### Existing artists and label results

For the identical 925 opening mid-tier artist-label pairs, by week 105 the number releasing either format was 594 at baseline, 592 with unrestricted priority, 591 with protection and 575 with development. Development fell below baseline in both seeds (272 vs 280 and 303 vs 314). The number with a new Top 40 was 89, 90, 89 and 89 respectively.

Development overrode 165 mid-tier and 399 major single choices. Among artists with 26 weeks after their first displacement, 48/76 mid-tier and 107/143 major acts issued a same-label single in that window, including earlier work. The audit captures single decisions only. A changed choice does not prove a lost release.

Mid-tier output was 1,370 singles and 936 LPs against 1,344 and 923 at baseline. Units fell from 122.91M to 117.65M. Market ledger label net was $111.08M against $111.10M at baseline. This measure excludes company expenses. Two seeds cannot establish a reliable commercial effect.

The next useful test is to let a normal LP proceed while a single plan waits, and separately test oldest eligible signing first among plans. Track both newcomer access and the same opening roster.

## Reproduction

With the earlier p30e comparison and raw controls available, choose unused run tags for repeats.

```powershell
dotnet build 'Label Man.sln' --no-restore
./SimTools/RunPromotion30.ps1 -RunTag p30f -Arm development
python SimTools/promotion30_development.py --arm p30f-development
python -m unittest discover -s SimTools -p "test_promotion30*.py"
```

The arm adds only `--funded-first-session`. The [scorer](promotion30_development.py) checks desk occupancy, bookings, payments, verdicts and issues. SimLogs contains the p30f-development summary, plans, opening and losses CSVs and each seed's compressed p30-development event file.

The build passed with the existing HolderMoveChecks.Name warning. All 96 native checks and 24 Python tests passed. All eight runs passed regional reconciliation. Seed 1001 checkpoints after weeks 8 and 12 matched continuations through weeks 12 and 19 across eight streams. The audit-only weeksSinceLastSingle field starts empty on reload. The comparison reconstructs it from launch history. Main results use uninterrupted runs.
