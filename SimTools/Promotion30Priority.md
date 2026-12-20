# Who waits when a newcomer gets the next single?

First-year release access rose from **100/164 (61.0%) to 145/163 (89.0%)**. The cost was concentrated. A few artists repeatedly came first in the ordinary ranking and lost again to the next signing. I would test protection against repeat displacement before adopting unrestricted priority.

## First signings

| Seed | Arm | Signed | Issue by week 13 | By 26 | By 52 | Single by 52 | Neither format by 52 |
|---|---|---:|---:|---:|---:|---:|---:|
| 1001 | Baseline | 83 | 12 | 20 | 51 | 41 | 32 |
| 1001 | Priority | 72 | 25 | 59 | 66 | 62 | 6 |
| 2002 | Baseline | 81 | 12 | 23 | 49 | 44 | 32 |
| 2002 | Priority | 91 | 28 | 55 | 79 | 70 | 12 |

Through week 26, the pooled share with a release rose from 43/164 to 114/163. Neither arm issued a record within the first eight weeks for these mid-tier cohorts. Of those with no issue by week 52, 52/64 had never won a single selection in the baseline versus 1/18 with priority. The remaining failures occur mostly after a selection. A funded session would target that later stage.

## The displaced artists

Over all 105 weeks the rule changed 128 and 120 assignments. That affected 61 and 51 distinct original winners. Of these 112 artists, 50 lost at least twice, 22 at least four times and one 11 times. The median newcomer selected by override had ranked ninth on each seed. No due hit slot was overridden. A recently successful artist can still lose an ordinary slot.

| Within 26 weeks of first loss | 1001 | 2002 | Pooled |
|---|---:|---:|---:|
| Distinct artists with full observation | 47 | 38 | 85 |
| Already had another open single | 4 | 4 | 8 |
| Won another selection within eight weeks | 22 | 22 | 44 |
| Won another selection within 26 weeks | 32 | 28 | 60 |
| Issued a single from a later selection | 25 | 22 | 47 |
| Issued any single at that label | 29 | 23 | 52 |
| LP only | 6 | 4 | 10 |
| Neither format | 12 | 11 | 23 |
| Still on the label at 26 weeks without a single | 15 | 14 | 29 |
| New single entered the Top 40 | 2 | 6 | 8 |

Among the 52 who got a single, the median wait was 12.5 weeks from the meeting, 4.5 weeks past the date they lost. Of the 23 with no issue of either format, 21 were still on the same roster at the deadline. Career status alone is misleading. The game classified 70 of the 85 as NewSigning, but only 22 had no observed single or LP anywhere in the run through that decision. Opening history can predate the run.

Count losses from the first override through the next 26 weeks, including the deadline. Of the 49 who lost once, 37 released a single (75.5%). Of the 36 who lost repeatedly, 15 did (41.7%). Release itself restarts spacing and reduces exposure to further losses. The contrast identifies concentrated waiting, not a causal effect per extra loss.

For the earlier subset with 52 weeks available, 42/57 got a single, eight got only an album and seven had neither format on the original label. These are different denominators from the 26-week table.

## Which records took their place?

Of 179 changed slots with 26 weeks of follow-up, 137 issued the selected newcomer's single, 20 issued for someone else after further slate changes and 22 were cancelled. Seven of the 137 reached the Top 40 by the deadline. Including other projects, 141/179 newcomers issued a single in that window. Selection gives the label a chance to make a record, without guaranteeing the release.

Three simulated cases illustrate the difference between lost dates and lost output.

- **Duane Wells, ABC-Paramount Recording Co., seed 1001.** At week 18 he lost the week-26 slot to Albert and the Silvers. He won that same slot and issued in week 26 in the baseline. In the trial the group issued in week 33. Wells next won in week 44 and issued in week 52.
- **The Movements, Liberty Records, seed 2002.** Eleven losses from weeks 38 to 69. The Sullivan Strings issued on the first lost date, week 46. The Movements had an LP in week 61, won another single selection in week 83 and issued in week 91. There is no comparable baseline contract for this case.
- **Gina Mills, Dot Music, seed 2002.** Seven losses, but two other open singles at the first decision. Her next single came out in week 15 in both arms. A later selection in week 17 produced another single in week 31.

## Baseline comparison and trade-offs

Of 85 displaced artists, 56 met the shared-contract criteria below. In the next 26 weeks 39 issued a single in the baseline and 38 in priority. The overlap was only 27. Twelve issued only in baseline and 11 only in priority. Of those issuing in both, 16 issued later with priority, eight in the same week and three earlier. Median difference was two weeks later. Top 40 counts were seven versus four. Only 22 of the 56 actually won the identical dated slot in baseline, with 19 versus 18 releasing a single in the window. The displaced artists' observed misses cannot all be attributed to the rule.

| Whole-run mid-tier measure | 1001 baseline → priority | 2002 baseline → priority |
|---|---:|---:|
| Singles issued | 573 → 647 | 771 → 777 |
| LPs released | 427 → 443 | 496 → 528 |
| Next single within 26 weeks after first observed Top 40 | 38/42 → 42/47 | 50/54 → 45/52 |
| Units across formats | 54.66m → 53.06m | 68.25m → 65.68m |
| Market ledger label net | $49.83m → $47.90m | $61.27m → $61.19m |

The follow-up measure uses one artist/launch-label pair with a new single reaching the Top 40 by week 79. More releases coincided with fewer units on both seeds. Two worlds cannot resolve the size or stability of this effect. No extra work was granted. Conversion of plans, subsequent signings, active labels and rosters can all change after the first decision.

**Next isolated test.** After an artist loses a slot to priority, protect their next ordinary first-place finish until they win another single selection or leave the label. Keep the existing eligibility, scoring and spending rules. Check whether this reduces long waits without sacrificing most of the first-year access gain. Compare the original control, unrestricted priority and this protected version before combining anything with session funding.

## Experiment

The [first-session proposal](FirstSessionPlan.md) separates time on the release schedule from funding a recording. This test changes the winner of a newly planned single slot. The control is the unmodified p30a meeting run with the original clocks. Both arms use the requests profile, seeds 1001 and 2002, and 105 weeks.

1. [PlanProgramme](../Systems/CompetitorManager.ReleaseProgramme.cs) builds its ordinary list of eligible candidates in score order. It records the original winner before applying any priority. No existing booked project is removed.
2. On an ordinary mid-tier AI single slot, keep a due hit follow-up. Otherwise take the highest-scoring eligible newcomer if one exists. A newcomer must be in the first 52 weeks of their first live contract, without a release, prior single selection, open slate project in either format or pending LP. Opening acts, repeat signings, player artists and financed slots are excluded. A recent hit that is not yet due can still lose.
3. Count a normal single win toward the same one opportunity. Cancellation, a later breakout reassignment, or a failed funding decision does not restore it. Store the consumed opportunity on the [programme clock](../Systems/LabelReleaseProgramme.cs) and omit the field when false.
4. Preserve score, original date, capacity, spacing, material, production, cash, pressing and promotion rules. No compensation or priority for the displaced act. No debut-clock change, extra session guarantee or signing restriction.

## Measurement

The ordinary winner is the artist who ranked first in that meeting's actual candidate list. That is a precise measure of the assignment changed. It does not tell us that the artist would have released or charted. The two worlds can have different rosters and later plans. Do not treat each override as a lost record.

The [scorer](promotion30_priority.py) checks both sides of each override against the full slate log. It uses row order to distinguish a subsequent win in the same meeting from an earlier booking. For a given follow-up horizon, include only decisions with that much time remaining. Count each original artist once per seed, from their first loss. Count every newcomer, as each gets at most one override.

- A later choice is a fresh selection in ordinary planning for the original label. A replacement issue requires a later selection of that artist and an actual issue by them on that later slot. A breakout reassignment alone does not count as a selection.
- Any subsequent single includes earlier work, breakout assignments and album promotional singles. Album dates are released project drops. Follow-up starts after the decision close and includes the deadline. A Top 40 must come from a new single issued after the decision and enter by the deadline. A roster check at the deadline is a snapshot, not continuous employment.
- For the baseline comparison, require matching roster membership, label, sequence and original signing start immediately before the first intervention in each seed and at the decision close in both arms. Also record whether the same artist actually won the identical dated slot in the baseline. This is a selected subset of surviving relationships. It is descriptive, not a randomized artist-level estimate.
- First-year access uses first signings in weeks 1–54 and counts the signing week as week one. This is a separate cohort from the displaced artists. World totals use all 105 weeks. Label net is the market-revenue measure, not company profit.

## Reproduction

With the p30a baseline available, use a fresh tag for a repeat.

```powershell
dotnet build 'Label Man.sln' --no-restore
./SimTools/RunPromotion30.ps1 -RunTag p30d -Arm priority
python SimTools/promotion30_priority.py --baseline p30a-meeting --priority p30d-priority
python -m unittest discover -s SimTools -p "test_promotion30*.py"
```

SimLogs contains the per-artist calendar (`p30d-priority-artists.csv`), completed windows (`p30d-priority-followup.csv`), world and tier comparisons (`p30d-priority-summary.csv`) and a detailed `-displacements.csv` for each seed. Calendar weeks in the artist file are absolute. Follow-up columns prefixed with `original_` or `newcomer_` in the detailed files are elapsed weeks. Empty dates mean no event observed through week 105. Missing stage names retain their artist IDs.

Checks passed for 2,940 regional closes across all four worlds. Weekly totals, RNG witnesses and the preceding roster matched through the last close before the first override (weeks 6 and 9 were the first changes). A separate seed-1001 checkpoint after week 7 reproduced the continuation through week 10, including both later priority pairs. The native programme suite passed 78 checks and the promotion suite passed 14 tests. The build retained an unrelated member-hiding warning in HolderMoveChecks.
