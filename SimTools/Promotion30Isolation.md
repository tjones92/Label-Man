# Which AI label policies drove the commercial decline?

The [idle-only follow-up](Promotion30Idle.md) separates all three rights options and tests the work queue alone.

**The current rights rule is the strongest suspect.** With just that change, the five majors lost $20.29M in market net and $11.54M in company pretax earnings across two seeds. Almost all the market loss came from LPs. The rule did save bookings. Rights or availability cancellations across majors and mid-tier labels fell from 154 to 103.

**Keep the rights rule experimental.** Separate its penalty on new bookings from its attempt to bring existing work forward. The second pass for younger bids and the smaller hit-history bonus each improved market net in both seeds. The latter also improved pretax earnings in both. Test those independently on fresh seeds before changing defaults.

## Paired results

Changes in millions of simulation dollars over 105 weeks. The last three columns sum the two seeds. Each row compares with [live memory](Promotion30Memory.md) except where a different reference is explicit. The LP hearing includes credit for an actual advance. The incremental hearing row isolates what happens when A&R can also commission one.

| Change | Market net 1001 | Market net 2002 | Market net total | Of which LP net | Company pretax |
|---|---:|---:|---:|---:|---:|
| Credit an existing advance | −0.54 | 0.00 | −0.54 | −0.89 | −0.71 |
| Add a hearing vs credit alone | −3.55 | +2.70 | −0.85 | −0.83 | −0.96 |
| Credit and hearing together | −4.10 | +2.70 | −1.40 | −1.73 | −1.68 |
| Rights awareness alone | −6.44 | −13.85 | **−20.29** | −20.43 | −11.54 |
| Second pass alone | +0.26 | +7.95 | +8.21 | +5.51 | +3.00 |
| Halve the premium after three flops | +2.42 | +3.06 | +5.48 | +4.15 | +2.92 |
| All changes except rights | −6.52 | +11.40 | +4.89 | +2.43 | +2.25 |
| [All changes](Promotion30Coordination.md) | −3.04 | −10.17 | −13.21 | −14.68 | −8.44 |
| Add rights vs all other changes | +3.48 | −21.57 | **−18.09** | −17.12 | −10.68 |

The last row is the most direct test of rights in the combined policy. Its market effect reverses between seeds. Pretax falls by $0.41M and $10.27M respectively. The overall commercial risk is credible, but a fixed cost per intervention cannot be inferred. Adding separate effects would miss changes in later signings, schedules, competitors and the random sequence.

## Where the money went

The baseline majors earned $419.62M in the [market ledger](ChartAuditRunner.cs) and $188.73M in [company pretax earnings](../Systems/LabelCompanyAccounts.cs). These measures answer different questions. The first covers record economics and additional channels. Company accounts also include operating expenses, inventory and other accruals. Campaign and recording costs should never be subtracted a second time from pretax earnings.

| Change against live, both seeds | Rights alone | All changes |
|---|---:|---:|
| Major LPs released, by scheduling tier | +10 | +2 |
| LP copies sold | −5.96M | −3.61M |
| LP net change attributable to volume | −$15.02M | −$9.14M |
| LP net change attributable to net per copy | −$5.41M | −$5.54M |
| Single net | +$0.57M | +$1.83M |
| Record clubs, budget LPs and publishing receipts combined | −$0.44M | −$0.35M |
| Recording expense | −$0.274M | +$0.350M |
| Campaign expense | −$0.026M | +$0.017M |

In each seed, multiply the change in copies by the average of the two net-per-copy values. Multiply the change in net per copy by average copies. Together these recover the exact LP net change. Net per copy can move with repertoire mix, prices, pressing exposure and deductions. This calculation does not identify a particular cost line. The rights-only volume loss spans Top 10 weeks (1.78M), other charting weeks (2.09M) and off-chart weeks (2.09M).

**Direct competition from advance singles is too small to explain the loss.** The [album simulator](../Systems/AlbumSimulator.cs) measures demand before linked-single competition and how much it removes before retail clearance. Major project demand removed was about 75,000 in live, 43,600 with rights alone and 77,900 combined. The combined increase was about 2,900 against a decline of 3.61M copies. These figures cannot measure indirect effects such as a later launch, a lost marketing date or a different LP being chosen.

## Which artists lost ground?

The same 290 opening major artist-label pairs per seed were present in every arm, with matching week-one Top 40 counts. Of the 580 pairs, 460 had no recorded Top 40. Match released LPs to the original label and artist. Count demand accrued within the run, before linked-single competition. This is a measure of opportunity, distinct from sales. Later LPs have fewer observed weeks.

| LP cohort | Live releases | Rights releases | Live raw demand | Rights raw demand | Combined raw demand |
|---|---:|---:|---:|---:|---:|
| Opening pair without a Top 40 | 1,736 | 1,657 | 72.90M | 57.52M | 63.24M |
| Opening pair with a Top 40 | 496 | 491 | 43.24M | 45.82M | 44.14M |
| Other pair, including later signings | 777 | 871 | 29.81M | 33.84M | 31.53M |

The absence of a prior hit does not imply a novice. This group includes LP specialists and established artists outside the singles chart. With rights alone they lost 20 releases and 7.86M raw demand in seed 1001, then 59 releases and 7.52M in seed 2002. Demand per released LP fell from about 42,000 to 34,700 pooled. Columbia's market net fell $9.76M and $6.64M respectively, while RCA gained $3.43M in one seed and lost $9.62M in the other. The firm results help identify where to trace projects. They do not justify firm-specific corrections.

The [rights rule](../Systems/CompetitorManager.Development.cs) changes single scores and the [idle queue](../Systems/CompetitorManager.ReleaseProgramme.cs) changes spare single work. Neither directly penalizes LP scores. The major market ledger already differs in week one with rights, and the random sequence diverges by week two in both seeds. The other individual arms first change major net in weeks 25–48, or never for credit alone in seed 2002. The evidence identifies the exposed cohort and the financial mechanism. It cannot prove that specific cancelled singles displaced particular LPs.

## What the policy buys

First-year measures cover signings in weeks 1–54 and releases by the signing label during elapsed weeks 0–51. The cohorts change across arms. The final columns use major and mid-tier single slots intended through week 97 and the recorded term at the selection week's close, matching the earlier study.

| Policy | Major first-year single | Mid-tier first-year release | At or beyond term | Rights or availability cancellations / bookings |
|---|---:|---:|---:|---:|
| Live | 81/147 | 96/128 | 104 | 154/3,475 |
| Credit | 80/146 | 96/128 | 99 | 163/3,478 |
| Credit and hearing | 96/149 | 93/111 | 110 | 170/3,493 |
| Rights | 94/167 | 113/138 | 37 | 103/3,508 |
| Second pass | 80/140 | 97/120 | 105 | 157/3,522 |
| Smaller hit premium | 83/147 | 92/123 | 108 | 165/3,478 |
| All except rights | 101/152 | 101/127 | 102 | 152/3,480 |
| All | 134/180 | 124/147 | 34 | 94/3,551 |

Rights alone reduced at-risk cancellations from 55 to 15, but successful issues among those bookings also fell from 40 to 20. Total single issues from all audited slots fell from 2,149 to 2,066. Fewer cancellations can coexist with fewer completed projects. Removing rights from the full combination also lowers first-year single access from 74.4% to 66.4%. A blanket veto would miss this trade-off.

## Next experiment

1. Split the booking penalty, retention reduction and idle work priority. Start with idle priority only. Keep the same staff, money and release dates available. Test a narrower alternative that considers the penalty only where the intended date reaches the term and no feasible earlier opening exists.
2. Log the original and replacement winner, active LP obligations, proposed rehearsal and issue dates, staff time and holds. Follow the displaced act through renewal and its next two LP meetings. Record whether the obstacle was a missing master, a weaker choice, funding, promotion or a departure.
3. Use fresh paired seeds and compare the fixed opening cohort, late signings, first-year access, LP demand at equal ages, company pretax and expiry cancellations. Include a branch starting after the opening slate to separate week-one changes. Keep the opportunity to sign and develop a risky act.

## Reproduce

The [runner](RunPromotion30.ps1) used the existing live and combined controls and 12 new 105-week runs. The [scorer](promotion30_isolation.py) checked the opening catalogues, roster identities, company periods, linked issues, meeting decisions and all 11,760 regional closes across 16 runs. The major ledger reconciled to the two formats, club, budget and publishing totals within $2.46 per run. All 37 Promotion 30 Python tests passed. No simulation code or defaults changed in this study.

Use an unused prefix for repeats. The scorer defaults to p30g-live and p30h-combined as references. Supply the corresponding control tags if regenerating those worlds.

```powershell
foreach ($arm in 'link','hear','rights','second','cool','withoutRights') {
    ./SimTools/RunPromotion30.ps1 -RunTag p30i -Arm $arm -Weeks 105
}
python SimTools/promotion30_isolation.py --prefix p30i
python -m unittest discover -s SimTools -p 'test_promotion30*.py'
```

The three CSVs under SimLogs are p30i-isolation-levels (one row per trial and seed), p30i-isolation-changes (paired differences) and p30i-isolation-firms (individual major companies). Monetary fields are in dollars.
