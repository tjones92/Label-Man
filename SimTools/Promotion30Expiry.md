# Campaign expiry and first releases

Keep the current expiry rule. The two 105-week screens show no improvement
in follow-up conversion. They also point to a separate problem with access
to releases at mid-tier labels.

## Expiry only

Compared with the existing [p30a meeting baseline](Promotion30Baseline.md),
p30b changes only weekly AI single radio push. The audit remembers the last
active intensity including the booked share and any paid lift. The first
expired week gets half of that intensity times the normal age/hold factor.
The second gets zero. A replacement booking supersedes the old one.
There is no extra booking, staff reservation, payment or restock. This is a
free diagnostic. The snapshot is transient, so run it without checkpoints.

Use the same cohort as the baseline. Acts have two earlier Top 40s.
Singles launched in weeks 2–79 have yet to make the Top 40 by age four.
Wide play means four or more stocked regions reporting play at age six.
Every title was observed and stocked in at least four regions at six.

| Seed | Arm | Top 40 by age 26 | Wide play | Positive residual weeks | Added push | Launch marketing | Follow-up spend |
|---|---|---:|---:|---:|---:|---:|---:|
| 1001 | Baseline | 30/188 | 58/188 | 0 | 0 | $2,266,250 | $14,990 |
| 1001 | Expiry | 24/175 | 38/175 | 8,986 | 678.62 | $2,252,627 | $15,327 |
| 2002 | Baseline | 19/175 | 52/175 | 0 | 0 | $2,175,974 | $14,025 |
| 2002 | Expiry | 19/189 | 61/189 | 9,185 | 696.11 | $2,184,870 | $15,527 |

Push and spending cover whole runs. Spending changes downstream as the
simulations diverge. Market units fell 0.62% and 0.94%. The first four
weekly summaries and RNG witnesses match within each seed. All 2,940
regional closes reconcile. The scorer checks timing, uniqueness and
half-intensity arithmetic for each logged residual.

Conversion went from 16.0% to 13.7% and 10.9% to 10.1%. Wide play moved
in opposite directions. The cohorts themselves change. Two worlds per
arm give little precision and cannot establish that the fade harms a
particular record.

## Where first signings go

For the unchanged baseline, match first signing events to the same artist
and label in single launches and released album projects. Join album
record IDs to composition for artist and verify drop weeks. Include early
exits. Count the signing week as week one. Use signings through week 80
for 26 weeks and through week 54 for 52 weeks.

| Tier | Seed | No single at 26 | LP among those | Neither at 26 | No single at 52 | Neither at 52 |
|---|---|---:|---:|---:|---:|---:|
| Major | 1001 | 92/144 | 77 | 15/144 | 25/70 | 1/70 |
| Major | 2002 | 117/160 | 90 | 27/160 | 36/83 | 0/83 |
| MidTier | 1001 | 86/116 | 1 | 85/116 | 42/83 | 32/83 |
| MidTier | 2002 | 95/124 | 1 | 94/124 | 37/81 | 32/81 |

All 65 acts without either format at 52 weeks also had zero recorded
contract releases at their observed roster closes. The window cannot
establish lifetime non-release.

**Scouting fills headcount.** [RosterManager](../Systems/RosterManager.cs)
uses operating vacancies and affordability in the daily market.
BuildTalentServiceState sets service deficit to headcount, even when
enough artists are already eligible. A signing reserves no release date.

**Release budgets differ.** From programme-resources, multiply each
tier's summed weekly rates by 26 and divide by summed roster counts.
Majors planned 0.91–0.94 singles and 1.46–1.50 LPs per act per half year.
Mid-tier labels planned 0.57–0.65 singles and 0.37–0.43 LPs. These are
expected opportunities before delays. [MonthlyCapacity](../Systems/LabelReleaseProgramme.cs)
uses separate major rates and a work budget for mid-tier singles.
The major LP programme accounts for most apparent inactivity.

**Selection is the main mid-tier constraint.** Among 181 without a single
at 26 weeks, 162 were scored and never chosen. Of the remaining 19, 13
had their earliest intended date beyond the window and only three saw a
promotion-congestion delay. At 52 weeks, 52 of 64 with neither format
had never won a single slot, and 60 were present for all 52 closes.
Majors also repeatedly passed over 148 of 209 without a single at 26
weeks. The median such act lost 59 and 61 decisions across the two
seeds, versus nine and eight at mid-tier labels.

[PlanProgramme](../Systems/CompetitorManager.ReleaseProgramme.cs) ranks
the eligible roster for each future slot. A new signing without history
starts its spacing clock at signing. Career priority starts at 0.4 versus
0.7 for Established. Material, momentum, expected contribution, waiting,
obligations and other terms also matter. The logs identify the stage
where acts lose but cannot apportion the loss among individual score terms.

The next useful test would hold mid-tier capacity fixed and compare a
first-release preference for long-waiting signings against the displaced
winner. Track both formats, total releases, net income and lost follow-ups.
No signing or selection policy changed here.

## Reproduce

With the completed p30a baseline, use an unused run tag if repeating.
The scorer writes a summary CSV and baseline artist access files in SimLogs.

```powershell
dotnet build 'Label Man.sln' --no-restore
./SimTools/RunPromotion30.ps1 -RunTag p30b -Arm expiry
python SimTools/promotion30_expiry.py --baseline p30a-meeting --expiry p30b-expiry
```
