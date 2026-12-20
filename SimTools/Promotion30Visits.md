# Promotion 30 — booking a fourth-week audition

**Use 50% audience variance as the research baseline. Keep the live defaults unchanged.** Redirecting visits made it easier to get a first play, but only 13 of 178 new placements lasted into the next week. The promotion arm had 25 fewer sustained middle hits than the same audience model without promotion. I would investigate which auditions earn a second week before expanding the programme.

## Single-label pilot

Seed 3003, label_0005, 105 weeks, 50% group variance. This label had the most third-week booked singles in the archived world. Only its representatives could make a direct pitch. The reference run sent the rep to the original station on qualifying bookings. The treatment redirected the visit unless the keyed holdback retained its original station. Both runs had the same opening releases and major rosters.

| Result | Reference | Treatment |
|---|---:|---:|
| Visits | 49 | 50 |
| Redirected / held back | 0 / 49 | 38 / 12 |
| New seats / displaced seats | 2 / 2 | 3 / 3 |
| Label market net | $40,234,643 | $40,278,059 |
| Label campaign costs | $166,553 | $166,841 |
| Label pretax earnings | $17,614,845 | $17,618,516 |

Only one of the three treatment wins came from a move. The pretax difference was +$3,671. Subsequent release and booking decisions can diverge, including how many eligible visits arise. This pilot verified execution. It cannot establish a reliable return per visit.

## Six fresh seeds

Each configuration ran 105 weeks on 5101, 5202, 5303, 5404, 5505 and 5606. All use the experimental live Circle profile. A is the 25% control. B moves 25 percentage points of shared record variance to audience groups, keeping song and performance at 20% each and shared record uncertainty at 10%. C adds evidence-based expansion to B. D adds the direct audition and allocation policy to B, with the ordinary expansion rules. C and D are separate. Compare B to A, then C and D to B.

| Pooled result | A · 25% | B · 50% | C · 50% + spread | D · 50% + visits |
|---|---:|---:|---:|---:|
| Established chart entries | 937 | 895 | 928 | 983 |
| Peaks #11–40 | 142 | **169** | 156 | 152 |
| Of those, at least four Top 40 weeks | 108 | **123** | 111 | 98 |
| Established Top 10s | 123 | 135 | 141 | 152 |
| Top 10s with no observed prior hit | 240/1,608 | 250/1,559 | 250/1,589 | 251/1,591 |
| Follow-up hits within 26 weeks | 290/1,353 | 323/1,352 | 342/1,311 | 329/1,400 |
| Hits among follow-ups below −.5 nationally | 1/394 | 15/425 | 17/390 | 8/407 |
| Third hit within 26 weeks of second | 150/508 | 161/513 | 165/494 | 165/504 |
| Acts with six or more hits | 19 | 33 | 37 | 35 |
| Initially held markets reached by week six | 14.8% | 12.6% | **18.4%** | 12.4% |
| Industry pretax, millions | $980.13 | $972.30 | $983.59 | $982.18 |
| Major pretax, millions | $561.56 | $557.62 | $560.80 | $549.34 |
| Industry campaign costs, millions | $13.66 | $13.78 | $13.86 | $13.90 |
| Inventory write-offs, millions | $19.99 | $20.91 | $20.69 | $20.70 |

The title benchmark counts two prior hits at chart debut and measures 13 weeks. Grouping same-act debuts less than four weeks apart yields 142, 166, 156 and 150 middle hits respectively. Follow-ups require two prior hits strictly before release in weeks 2–79. The regional measure uses age-six observations only. The groups change as the simulation progresses. Never match later titles by ID between worlds.

| Seed | A middle hits | B | C | D |
|---|---:|---:|---:|---:|
| 5101 | 16 | 25 | 22 | 22 |
| 5202 | 23 | 33 | 28 | 22 |
| 5303 | 28 | 29 | 26 | 19 |
| 5404 | 22 | 23 | 31 | 25 |
| 5505 | 24 | 24 | 23 | 35 |
| 5606 | 29 | 35 | 26 | 29 |

B gained middle hits in five seeds and tied in one. It also lost industry pretax in five. C improved geographic arrival in all six and had the best pooled follow-up conversion, although it lost middle hits against B in five. D increased industry pretax in five, while majors lost in five. Pooled pretax changes for D versus B were +$10.37M mid-tier, +$5.86M independent, +$4.14M small, −$2.21M boutique and −$8.27M major. These include LPs and downstream changes. Single units totaled 1,531,003,721 in B and 1,531,003,722 in D. Campaign spending rose by about $122,000. There is no useful incremental industry sales return here.

## What was allocated

[PromotionVisits](../Systems/Radio/PromotionVisits.cs) uses the [earlier reference calendar](Promotion30LocalAge.md). An active AI label with at least 0.1 promotion staff equivalent may redirect one already paid fourth-week contact per week. It keeps the same record, booking and campaign share. It compares proposals across eligible singles. No new order, hire, paid tranche, chart points, awareness or heat is added. The existing general campaign stays in force. The experiment assumes a visit can be routed within that budget at equal cost. It does not price travel or move work across records.

The source must already have play, lack a compatible format at the scheduled station, or have inadequate supply evidence. Protect a stocked, compatible, untried original contact. The target must have no prior play for that record, three consecutive covered, stocked reports with the same owner, sales above both earlier weeks, no inbound shipment and stock above four weeks of average sales. Among compatible stations prefer those playing that genre in the past four weeks. Rank by a hypothetical 10% lift capped at spare stock, valued at $0.20 per unit. These are ranking assumptions only. Break ties deterministically. Retain the original destination on a keyed 25% holdback. A refusal consumes the visit.

A delivered copy opens the ordinary fit audition at one reporter. The station still applies format, city reach, prior trial, cooldown, ear and capacity rules. B has no direct pitch. D versus B therefore measures the whole policy. Within D, compare moves with held-back contacts to study destination choice. Competing offers resolve together. A replay of that meeting without the offers identifies new and displaced placements.

| All-label visits | Moved | Held back |
|---|---:|---:|
| Contacts | 7,015 | 2,420 |
| Format refusals | 0 | 1,483 |
| Positive bids losing competition | 924 | 95 |
| New seats | 178 (2.54%) | 17 (0.70%) |
| Same reporter retained next week | 13 | 1 |
| Mean proposed-market sales before decision | 302.5 | 284.6 |
| Mean proposed-market sales four weeks later | 981.7 | 988.3 |
| Median title net change through +4 | $928 | $889 |
| Same-owner observations at +4 | 6,165 | 2,122 |

6,067 moves crossed regions. The rest changed stations within a region. The new-seat rate was higher on moves in all six seeds. Meetings displaced 196 seats in total. Count losses once per meeting, since several labels can pitch at once and the ordering of other titles can change. Baseline sales differed, later observations are censored on missing reports or ownership changes, and rivals compete for seats. The net figures are descriptive changes since the pre-visit close. They do not establish the profit caused by a visit.

## Artist opportunities and constraints

| Pooled result | A | B | C | D |
|---|---:|---:|---:|---:|
| Signings with 52 weeks of observation | 3,152 | 3,152 | 3,107 | 3,136 |
| Single or LP in first year | 2,830 | 2,799 | 2,808 | 2,823 |
| Single / Top 40 single in first year | 2,549 / 176 | 2,497 / 153 | 2,482 / 169 | 2,538 / 154 |
| Drops without an observed stocked single / in-window contract drops | 344/1,229 | 334/1,126 | 269/1,073 | 296/1,140 |
| Renewals / unaffordable decisions | 2,780 / 550 | 2,940 / 549 | 2,944 / 588 | 2,934 / 565 |
| Renewals with regional breakouts / incumbent decisions with breakouts | 482/661 | 437/591 | 471/632 | 427/596 |
| Early regional sellouts | 1,016 | 967 | 962 | 1,016 |
| Labels with at least two insolvent month ends | 282 | 237 | 224 | 238 |
| Label-weeks with commitments above current pool | 34 | 28 | 26 | 38 |

The opportunity diagnostic links artist and contract sequence at issue, then checks for sales or stock during ages one through four. It excludes contracts starting before the observed period. It does not change retention decisions. A stocked single alone cannot demonstrate adequate promotion. Early sellouts require sales and zero copies before restock. Existing bookings can exceed a later weekly pool even in A. Six D visits coincided with such weeks. All six failed. The allocator never created a booking or added spend, but this remains a constraint to resolve before wider adoption.

## Verification and reproduction

All 24 worlds plus the two pilot runs finished with empty error logs. Opening issues and major artist rosters matched within seed. Every world passed 735 regional closes, company cash checks, sales reconciliation and programme checks. Visits were checked against preceding field reports, the booking clock, previously unplayed markets, seat outcomes and the one-visit limit. The visit ledger is transient and checkpoint runs are disabled. These are 105-week screens, not multi-contract confirmation.

Build the solution first. Use fresh prefixes for new simulations. Results for the completed experiments use p31. The scorer writes per-seed comparisons, paired differences, tier accounts, response rows, station outcomes and visit summaries under SimLogs.

```powershell
./SimTools/RunPromotionVisits.ps1 -Tag fresh -Case ref -Seeds 3003
./SimTools/RunPromotionVisits.ps1 -Tag fresh -Case pilot -Seeds 3003
python SimTools/promotion30_visits.py --tag fresh --pilot
foreach ($case in 'A','B','C','D') {
    ./SimTools/RunPromotionVisits.ps1 -Tag fresh -Case $case -BatchSize 2
}
python SimTools/promotion30_visits.py --tag fresh
python -m unittest discover -s SimTools -p 'test_promotion30*.py'
```
