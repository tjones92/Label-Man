# What carries a single into the next market or the next release?

**Advance 50% group variance to wider testing. Keep defaults unchanged.** It had the strongest middle-chart result on the two new seeds while preserving most of the first-time Top 10 count. Check more worlds before combining it with expansion or changing the audition rules.

These are separate opt-in experiments on the [live Circle profile](Promotion30Appeal.md). Each comparison uses two matched 105-week worlds. Opening releases and major rosters must match and all seven regions must reconcile each week. Decisions and releases diverge after treatment. Counts describe entire worlds, so differences cannot identify individual records rescued. No arm rewards chart history directly.

## Expansion and memory

Seeds 1001 and 2002 use 25% audience variance. The spread test removes the national connection prerequisite for existing sales, chart and station routes. The memory test doubles the signed contribution of learned local taste from .35 to .70 before sound continuity and time decay. Negative responses also carry forward. No group learns from another region's success.

| Measure | Live | Evidence spread | Strong memory |
|---|---:|---:|---:|
| Initially held markets reached by age six | 4,395/29,984 | 5,782/30,108 | 4,274/30,062 |
| Singles with age-six data / weeks 2–79 issues | 11,516/14,119 | 11,470/14,150 | 11,635/14,151 |
| Follow-up hits within 26 weeks | 90/430 | 96/387 | 96/412 |
| Of those launched below −.5 nationally | 0/126 | 0/124 | 1/131 |
| Established chart entries peaking at #11–40 / Top 10 | 51 / 33 | 38 / 29 | 47 / 44 |
| Middle hits with four or more Top 40 weeks | 40 | 28 | 38 |
| Top 10 with no observed prior hit | 94/535 | 89/547 | 76/545 |
| Artists with six or more hits | 7 | 10 | 10 |
| Major company pretax earnings | $188.73M | $183.60M | $187.65M |

The launch cohort requires two prior Top 40s strictly before release in weeks 2–79. The chart benchmark uses prior hits at chart debut and a 13-week window. Only the expansion measure requires an age-six observation. Held markets have a positive exposure age, including markets still waiting. Arrival counts ages one through six, independently of radio play or sales.

Expansion rose in both seeds. Follow-up hits moved from 28 to 53 and 62 to 43. Stronger memory moved those same counts to 50 and 46. Both treatments had opposite earnings effects across seeds. Keep the existing defaults. Expansion changes geography reliably in this pair but does little for low-draw follow-ups. Doubling memory concentrates more Top 10s among established artists.

## What audiences carried forward

[Within each consecutive pair](promotion30_relationships.py), compare markets above and below median first-four-week sales per thousand potential listeners on the earlier record. Require four stocked reports before the next launch, both issues exposed at launch, next issue stocked and both listener groups present. Drop simultaneous releases, ties and pairs without both sides. Each pair contributes one difference. Recognition and audience growth subtract the previous launch level. Intent uses week-one raw demand per thousand current group members, before clearing. Priority intent is separate.

| Median stronger minus weaker market | 1001 | 2002 |
|---|---:|---:|
| Live release pairs | 2,429 | 2,535 |
| Recognition change, percentage points | +1.51 | +1.04 |
| Fan growth per thousand prior potential listeners | +0.31 | +0.29 |
| Casual intent per thousand | +0.92 | +0.93 |
| Ordinary fan intent per thousand | −0.09 | +0.31 |
| Contact awareness, percentage points | +7.72 | +7.16 |
| Strong memory, ordinary fan intent per thousand | −0.02 | −0.14 |

Priority intent differences were essentially zero. Contact, supply, local taste and audience composition differ by market. The same artist can contribute several pairs. These associations do not isolate a causal effect of purchases. To understand established fans, next separate the public demand ceiling from willingness before the cap and compare equal-contact cases.

## Sharing commercial uncertainty

Seeds 3003 and 4004 have their own live controls. Song and performance retain 20% each. Group taste takes 25%, 40% or 50%, leaving 35%, 20% or 10% for the shared record surprise. The same group's preference persists across markets. These are variance shares before the response curve. No label reads the draw.

| Measure | 25% | 40% | 50% |
|---|---:|---:|---:|
| Follow-up hits within 26 weeks | 75/426 | 103/480 | 109/454 |
| Hits among low-draw follow-ups | 0/115 | 2/135 | 2/139 |
| Established chart entries | 281 | 319 | 316 |
| Middle hits, seeds 3003 + 4004 | 16 + 21 | 23 + 22 | 20 + 29 |
| Top 10s, seeds 3003 + 4004 | 16 + 15 | 20 + 28 | 13 + 20 |
| Middle hits with four or more Top 40 weeks | 26 | 31 | 35 |
| Mean Top 40 weeks per middle hit | 4.62 | 4.82 | 4.96 |
| Top 10 with no observed prior hit | 104/577 | 84/553 | 101/543 |
| Third hit within 26 weeks of second | 41/167 | 53/189 | 53/177 |
| Artists with six or more hits | 4 | 8 | 8 |
| Major company pretax earnings | $181.70M | $183.95M | $181.59M |

At 50%, middle hits increased from 13.2% to 15.5% of established chart entries. The effect includes more entries as well as a higher conversion rate. Major pretax moved by +$4.26M and −$4.37M. First-time Top 10 counts were close in aggregate, although fewer first-time contenders entered. The 50% setting still leaves very few low-draw hits. Two seeds cannot establish an optimum or an earnings benefit.

## What a fourth visit buys

The [fixed calendar](Promotion30LocalAge.md) supplies a booked fourth-week market and dose. Select one reporter deterministically before the meeting, using the record ID and sorted regional roster. Reopen the two-week age gate there for a previously unplayed positive bid. Keep station eligibility, format, trial history, ear threshold, same-song penalty and slot competition. Resolve all offers at a station together, then restore eligibility. This is a one-meeting replay. It does not charge extra time, move the booking, commit play or estimate later sales.

| Outcome | 1001 | 2002 |
|---|---:|---:|
| Fourth visits | 5,369 | 5,611 |
| Format rejection | 1,457 | 1,637 |
| No positive bid | 3,184 | 3,255 |
| Eligible auditions | 166 | 172 |
| New placements / displaced seats | 18 / 18 | 22 / 22 |
| Follow-up visits / auditions / new placements | 192 / 0 / 0 | 231 / 5 / 0 |

Both worlds matched the live controls across 22 streams, including seats and accounts. An age exception alone produced few auditions. No bid can reflect existing service rules or a programmer's judgment. Distinguish these before relaxing eligibility. Next compare choosing a reporter by observable format and prior play against the same one-visit calendar. Keep the displaced seat and refusals in the calculation.

## Reproduction

Build the solution first. Use fresh run tags when repeating simulations and update scorer tags accordingly. The original live controls and six-week titles are described in [the prior investigation](Promotion30Appeal.md). The scripts save CSVs under SimLogs.

```powershell
./SimTools/RunPromotion30.ps1 -RunTag p30o -Arm live -EvidenceSpread
./SimTools/RunPromotion30.ps1 -RunTag p30p -Arm live -Seeds 3003,4004
./SimTools/RunPromotion30.ps1 -RunTag p30q -Arm live -Seeds 3003,4004 -GroupVariance .40
./SimTools/RunPromotion30.ps1 -RunTag p30r -Arm live -Seeds 3003,4004 -GroupVariance .50
./SimTools/RunPromotion30.ps1 -RunTag p30s -Arm live -StrongAffinity
./SimTools/RunPromotion30.ps1 -RunTag p30t -Arm localAge -RepAudition
python SimTools/promotion30_group_taste.py --tag p30o-live --variance .25 --evidence
python SimTools/promotion30_group_taste.py --control p30p-live --seeds 3003 4004 --tag p30q-live --variance .40
python SimTools/promotion30_group_taste.py --control p30p-live --seeds 3003 4004 --tag p30r-live --variance .50
python SimTools/promotion30_group_taste.py --tag p30s-live --variance .25 --strong
python SimTools/promotion30_relationships.py
python SimTools/promotion30_relationships.py --tag p30s-live
python SimTools/promotion30_local_age.py --tag p30t-localAge --rep
python -m unittest discover -s SimTools -p 'test_promotion30*.py'
```
