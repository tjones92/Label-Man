# First-release clock experiment

The spacing change removes the artificial 18-week LP peak. It mainly accelerates major-label albums. Mid-tier labels still leave roughly one signing in three without either format after a year. Keep this switch experimental while testing the [first-session proposal](FirstSessionPlan.md).

## What changed

`--programme-debut-clock` changes only the spacing check in [CanProgrammeArtist](../Systems/CompetitorManager.ReleaseProgramme.cs). For AI acts with a first contract starting after week zero, [IsFormatDebut](../Systems/LabelReleaseProgramme.cs) checks that the clock still points to signing and neither the discography nor the release IDs show a prior issue in that format. A single does not disqualify a debut LP, or vice versa. An actual release starts its usual spacing clock, even if it occurs in the signing week.

Selection scores still read the original waiting age. Booking conflicts, lead times, material review, pending LP checks, budgets, promotion expiry, signing and contract accounting all retain their previous rules. No A&R intervention is active. The comparison reuses the [unchanged p30a meeting worlds](Promotion30Baseline.md) against p30c debut, 105 weeks each.

## Access by signing tier

First signings during weeks 1–54, including exits. Look for a single launch or released album by the same act on the signing label within 52 weeks, counting the signing week as week one. LP-first excludes simultaneous debuts. Timing peaks use elapsed weeks since signing.

| Tier | Seed | Arm | Signed | Issued by 8 | By 13 | By 26 | By 52 | LP first | LP first exactly 18 elapsed weeks |
|---|---|---|---:|---:|---:|---:|---:|---:|---:|
| Major | 1001 | Baseline | 70 | 1 | 11 | 65 | 69 | 51 | 26 |
| Major | 1001 | Debut | 88 | 24 | 62 | 81 | 87 | 74 | 0 |
| Major | 2002 | Baseline | 83 | 6 | 11 | 77 | 83 | 59 | 25 |
| Major | 2002 | Debut | 96 | 24 | 60 | 91 | 96 | 78 | 2 |
| Mid-tier | 1001 | Baseline | 83 | 0 | 12 | 20 | 51 | 15 | 0 |
| Mid-tier | 1001 | Debut | 77 | 0 | 6 | 20 | 49 | 13 | 0 |
| Mid-tier | 2002 | Baseline | 81 | 0 | 12 | 23 | 49 | 5 | 0 |
| Mid-tier | 2002 | Debut | 76 | 0 | 14 | 29 | 51 | 9 | 1 |

**Majors.** Median time among LP-first debuts fell from 19 to 9 elapsed weeks pooled. The peak at 18 fell from 51/110 to 2/152. Of 152 LP-first debuts, 136 now arrive before 18 weeks, including 13 in just three weeks. Only one artist in each arm went a year without a release. The major first-signing count rose from 153 to 184. Check the effect of earlier LP credits on deal turnover separately before adopting this timing.

**Mid-tier.** Both arms reached 100 artists in a year. The share rose from 61.0% to 65.4% because the cohort shrank from 164 to 153. Of the 53 still without either format, 46 never won a single-slot comparison and only two reached Ready on a single. The two seeds disagree on the direction of the change in artists released by week 13. The six-week single floor rarely binds at initial ranking because ordinary plans look eight weeks ahead.

**Across tiers.** Releases by week 13 rose from 252/1,069 to 381/1,072. By week 52 the gap narrowed to 920/1,069 versus 932/1,072. First releases in both formats in the same week rose from 1 to 20. A future test should review competing launch plans for the same act. These are different simulated populations. The two seeds do not establish precise effects on careers or finances.

## Wider effects

| Seed | Arm | Singles | LPs | Another single within 13 weeks of hit | Within 26 | Market units | Label net |
|---|---|---:|---:|---:|---:|---:|---:|
| 1001 | Baseline | 9,327 | 5,859 | 228/279 | 259/279 | 374.51m | $401.66m |
| 1001 | Debut | 9,268 | 5,989 | 226/288 | 266/288 | 375.96m | $404.59m |
| 2002 | Baseline | 9,601 | 5,633 | 236/287 | 264/287 | 369.09m | $394.80m |
| 2002 | Debut | 9,535 | 5,849 | 222/287 | 262/287 | 368.16m | $397.85m |

Whole-run launches and released album projects. Label net is the market revenue ledger measure, not company profit. Count each artist and launch label once at their first observed Top 40 on a new single by week 79. Look for a subsequent single launch on that label starting the next week. Thirteen-week follow-up rates fell on both seeds. Twenty-six-week rates were closer. This flags possible competition for work without identifying which projects were displaced.

Across the first-year cohorts' observed release histories through run end, there were no repeat album gaps below 18 weeks. Single gaps below six weeks numbered 16 in baseline and 21 in debut. Every short gap ended with an album promotional single, which follows a [separate decision](../Systems/CompetitorManager.AlbumReleasePractice.cs). No change was made to that path.

**Session feasibility.** The [calendar screen](first_session_capacity.py) also ran on the debut worlds. Among 255 mid-tier first signings through week 80, an eight-week session fits 155 original slots planned from signing onward, or 234 if earlier plans can move. The stricter signing-close screen finds only 74 untouched candidates after protections, all replacing another act. The baseline had 60 of 240. These are calendar scenarios before funding. The recommended first test is assigning existing work before introducing a contractual guarantee.

## Reproduction and checks

Use the completed baseline and a fresh tag for a rerun. The scorer writes the summary and artist-level files to SimLogs.

```powershell
dotnet build 'Label Man.sln' --no-restore
./SimTools/RunPromotion30.ps1 -RunTag p30c -Arm debut
python SimTools/promotion30_debut.py --baseline p30a-meeting --debut p30c-debut
python SimTools/first_session_capacity.py --arm p30c-debut
python -m unittest discover -s SimTools -p "test_promotion30*.py"
```

All four runs completed with aligned clocks and 2,940 clean regional closes. The first weekly summary and RNG witness matched for each seed. A separate five-week switch-off replay matched 17 existing streams on seed 1001. The native release programme suite passed 68 checks including eight debut cases. Ten promotion tests and four career tests passed.
