# Mid-tier repeat displacement protection

Keep the rule experimental. It stopped consecutive overrides and more displaced artists got a replacement single. The same opening roster gained nine single artists over unrestricted priority by week 105, while slightly fewer artists released anything. Newcomers lost eight percentage points of first-year access, concentrated in one seed.

## Policy

Start with [unrestricted newcomer priority](Promotion30Priority.md). When a newcomer takes the ordinary winner's single slot, protect that winner at that label for the current signing. If the artist ranks first again before winning a single slot, keep the ordinary result. Any single selection clears protection, even if the booking expires. Protection gives no boost to a lower rank. Capacity, eligibility, follow-up rules, financing and promotion stay unchanged. Both switches are opt-in.

## New mid-tier signings

First signings in weeks 1–54 have a full year of observation through week 105. Week one is the signing week. Count a single or LP at the signing label. Pool counts across seeds. Signing cohorts change as the runs diverge.

| Policy | Signed | By 13 weeks | By 26 weeks | By 52 weeks | Neither by 52 | Seed 1001 by 52 | Seed 2002 by 52 |
|---|---:|---:|---:|---:|---:|---:|---:|
| Baseline | 164 | 24 | 43 | 100 (61.0%) | 64 | 51/83 | 49/81 |
| Unrestricted | 163 | 53 | 114 | 145 (89.0%) | 18 | 66/72 | 79/91 |
| Protected | 159 | 41 | 102 | 129 (81.1%) | 30 | 63/69 | 66/90 |

Seed 1001 stayed near 91% under either priority rule. Seed 2002 fell from 86.8% to 73.3%. Of the 30 protected-arm signings without a release, 14 never won a single selection, compared with 1 of 18 unrestricted and 52 of 64 at baseline.

## Who gave up a date?

The baseline has no newcomer overrides. Across 105 weeks the replay counted every actual change from the ordinary first-ranked choice.

| Policy | Overrides | Distinct artists displaced | Displaced more than once | Most losses per artist | Repeat losses before a win in the same signing | Protected wins |
|---|---:|---:|---:|---:|---:|---:|
| Unrestricted | 248 | 112 | 50 | 11 | 123 | 0 |
| Protected | 196 | 166 | 24 | 5 | 0 | 94 |

An artist can lose again after a win or on a new contract. The 94 protected wins occurred in a different sequence of meetings from the unrestricted run. They cannot be subtracted from 248 to predict the new override count.

Count each displaced artist once per seed, from the first loss with the full follow-up available. Outcomes are at the original label. A replacement requires a later selection that actually issued for that artist. Any single also includes work already in progress.

| Policy | Weeks | Artists | Selected again | Replacement issued | Any single | LP only | Neither |
|---|---:|---:|---:|---:|---:|---:|---:|
| Unrestricted | 26 | 85 | 60 | 47 (55.3%) | 52 | 10 | 23 |
| Protected | 26 | 111 | 93 | 79 (71.2%) | 82 | 8 | 21 |
| Unrestricted | 52 | 57 | 46 | 39 (68.4%) | 42 | 8 | 7 |
| Protected | 52 | 69 | 60 | 56 (81.2%) | 58 | 5 | 6 |

Within eight weeks, 44/85 unrestricted and 72/111 protected had won again. Among those issuing a single within 26 weeks, median waits were 12.5 and 12 weeks. The main difference was how many came back. The policies displaced different people, so these rates alone cannot establish an individual benefit.

Of 48 protected decisions with 26 weeks left, 40 yielded a single from the protected booking and six of those reached the Top 40 within the window. The passed newcomer won another selection in 45 cases, issued a single in 35 and issued neither format in 10. These are decisions involving 41 distinct passed newcomers, with overlapping windows.

- In seed 1001, Tommy Snyder kept the week 39 date at the week 31 meeting and issued on time. Janis Allison won in week 33 and issued in week 41.
- In seed 2002, Gina Mills kept a week 23 booking that expired. The Four Velvetones won in week 17 and issued in week 25. Mills got a single in week 29.

## Same opening roster and wider effects

The same 925 opening mid-tier artist and label pairs were verified across all three arms. Count distinct artists with a release at their opening label and Top 40 entries from newly issued singles.

| Policy | Single by 52 | Either by 52 | Single by 105 | LP by 105 | Either by 105 | Top 40 by 105 |
|---|---:|---:|---:|---:|---:|---:|
| Baseline | 411 | 557 | 457 | 482 | 594 | 89 |
| Unrestricted | 401 | 556 | 442 | 489 | 592 | 90 |
| Protected | 408 | 558 | 451 | 483 | 591 | 89 |

Across all mid-tier artists over 105 weeks, in baseline, unrestricted and protected order, singles totaled 1,344 / 1,424 / 1,361 and LPs 923 / 971 / 924. Follow-up singles within 26 weeks of a first observed new Top 40 came to 88/96, 87/99 and 86/96 eligible artist-label pairs. Units were 122.91M / 118.74M / 110.23M and market ledger label net was 111.10M / 109.09M / 107.05M. Label net excludes company-level expenses. The protected arm's net moved in opposite directions across seeds relative to unrestricted priority.

Two seeds are insufficient to establish a reliable commercial effect or a stable cost to newcomer access. Run more paired seeds before changing defaults. Track both first-year access and the absolute number of displaced artists still without a release after 26 weeks. Here that count moved only from 23 to 21 despite better recovery rates.

## Reproduction and checks

Reused the completed p30a and p30d controls and their scored files. Ran fresh protected simulations for seeds 1001 and 2002. With those controls in SimLogs, use a fresh run tag and matching scorer argument for a repeat.

```powershell
dotnet build 'Label Man.sln' --no-restore
./SimTools/RunPromotion30.ps1 -RunTag p30e -Arm protected
python SimTools/promotion30_protected.py --protected p30e-protected
python -m unittest discover -s SimTools -p "test_promotion30*.py"
```

The protected arm enables both `--midtier-newcomer-priority` and `--midtier-repeat-protection`. The [comparison script](promotion30_protected.py) writes summary, decisions, followup, opening, artists and protected-dates CSVs with the p30e-protected prefix. Artist and protected-date calendars use absolute weeks. Blank dates mean no observed event through week 105.

All 4,410 regional closes passed validation. Runs agreed before the first override against baseline and before the first protected decision against unrestricted priority (weeks 31 and 15 respectively for seeds 1001 and 2002). A seed 2002 save after week 14 reproduced nine streams through week 17, including a protected win. All 86 programme checks and 19 Python tests passed. The build retained the unrelated HolderMoveChecks.Name warning.
