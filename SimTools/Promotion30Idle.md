# Can spare capacity save singles before expiry?

## Follow-up with finished masters only

**Leave ordinary scheduling unchanged.** The `masters` arm adds `--development-rights-masters` to live memory. Only a recorded single that has cleared its issue lead can gain expiry priority for spare capacity. This option gives no extra priority to studio work. It leaves ordinary sessions, booking scores and contract decisions alone.

Across 105 weeks on each of seeds 1001 and 2002, the decompressed single slate and roster logs matched live byte for byte. Weekly market net, random sequences and company pretax also matched. Compared with the broader idle experiment, this preserved 80 more single issues and $1.54M of major pretax earnings. There was no incremental gain over live.

Of 104 at-risk bookings in live, only three had a recorded master with a full week left to issue before the original term ended. Two shipped in time. The third was recorded in week 29 of seed 2002. The label tried to issue it in weeks 30 and 31, but both failed the general material, economics, funding or availability check. Its original term ended in week 32. The single shipped in week 39.

### What happened to the other 101?

Follow the final observed review of each label, artist and slot in the two live runs. The date recorded at booking can precede the actual renewal decision.

| Last observed outcome | Slots |
|---|---:|
| Issued on or after the original expiry date | 37 |
| Cancelled for rights or artist availability | 55 |
| Release window expired | 6 |
| Label became inactive or player-owned | 1 |
| Still proposed at cutoff | 2 |

Of the 55 rights or availability cancellations, 51 had no recorded master for that slot. Matching the first contract decision for the same label and artist between booking and cancellation gives 38 unwanted renewals, 10 unaffordable renewals, one competing bidder, four renewals and two without a matching decision. Two of the four cancellations with a recorded master followed renewals. Cancellation alone cannot identify a lost recording or a failed renewal.

### Separate session plans from control of recordings

An unrecorded plan can lapse when an act leaves. Existing recordings warrant a separate decision. [Billboard, 19 December 1960, pp. 2 and 14](https://www.worldradiohistory.com/Archive-All-Music/Billboard/60s/1960/Billboard%201960-12-19.pdf#page=14) reported managers negotiating permission requirements or return of unissued masters after departure. This supports variation in terms, without establishing a historical cancellation rate.

The [LP shelf](../Systems/CompetitorManager.LpAssembly.cs) currently requires roster membership to store a cancelled master and can prune older shelved work after departure. This experiment leaves that behavior unchanged. A separate catalogue experiment could track who controls each master and whether release needs consent, without granting a former label access to new sessions.

```powershell
./SimTools/RunPromotion30.ps1 -RunTag p30k -Arm masters -Weeks 105
python SimTools/promotion30_isolation.py --prefix p30k --policies masters --idle-reference p30j-idle
```

## Original idle experiment

**Keep idle priority experimental.** In two 105-week runs it moved work forward in the queue, but only one of 110 at-risk bookings shipped before the original term ended. The saved live controls delivered two of 104. These are different booking cohorts and too few early releases to establish an effect.

## What changed

The [runner](RunPromotion30.ps1) adds each option separately to the same live memory baseline. Ordinary gameplay stays unchanged.

| Arm | Switch | Effect |
|---|---|---|
| idle | `--development-rights-idle` | Prioritize existing singles due at or beyond expiry during spare preparation or issue time |
| penalty | `--development-rights-penalty` | Deduct up to one point from a new single bid over the last four weeks of margin |
| retention | `--development-rights-retention` | Reduce only the retention bonus over the same interval |
| rights | `--development-rights` | Reproduce the original combination of all three |

The idle arm preserves existing cash, staff, release gates and LP queue positions. An unrecorded single needs a further week to ship. The live baseline already allows an ordinary LP alongside a booked single. Advance credit and hearings remain separate experiments, as do flexible newcomer precedence and the reduced hit premium after three misses. Neither booking adjustment was tested here.

## Paired results

For major and mid-tier labels, follow chosen single slots intended through week 97. At-risk slots had an intended date at or beyond the contract end recorded at booking. A later renewal can allow an eventual release. Only an issue strictly before that original end qualifies in the early column.

| Seed | Arm | At risk | Early | At risk issued | At risk cancelled for rights or availability | All issued | All rights or availability cancellations |
|---|---|---:|---:|---:|---:|---:|---:|
| 1001 | Live | 44 | 2 | 22 | 21 | 1,013 | 67 |
| 1001 | Idle | 48 | 1 | 16 | 27 | 934 | 89 |
| 2002 | Live | 60 | 0 | 18 | 34 | 1,136 | 87 |
| 2002 | Idle | 62 | 0 | 20 | 35 | 1,135 | 88 |

The first changes in single review order illustrate a limitation. In week 13 of seed 1001 two postponed preparation attempts traded places. In week 2 of seed 2002 RCA tried an extra preparation ahead of an issue and postponed it. Neither example produced a master in that attempt. Priority alone cannot resolve a material or funding problem.

Changes for the five majors in millions of simulation dollars, idle minus live.

| Seed | Market net | Single net | LP net | Company pretax |
|---|---:|---:|---:|---:|
| 1001 | −3.494 | −3.458 | −0.033 | −1.684 |
| 2002 | −0.210 | −0.926 | +0.823 | +0.143 |
| Total | −3.704 | −4.384 | +0.790 | −1.542 |

Major first-year single access changed from 81/147 to 79/139 and mid-tier access from 89/128 to 102/145. The signings differ. Most of the commercial decline came from seed 1001. The weekly random sequences first diverged in weeks 16 and 72 respectively, so the totals include downstream changes. Before expanding this rule, test priority for finished masters alone and track which other issue loses its place.

## Reproduce

The [scorer](promotion30_isolation.py) checked opening catalogues and artist membership, meeting choices, company periods, market accounts and 2,940 regional closes across four runs. Use an unused prefix for repeats. For fresh seeds run both live and idle with the same seeds and supply the new live tag with `--control` and seed numbers with `--seeds`.

```powershell
./SimTools/RunPromotion30.ps1 -RunTag p30j -Arm idle -Weeks 105
python SimTools/promotion30_isolation.py --prefix p30j --control p30g-live --policies idle
```
