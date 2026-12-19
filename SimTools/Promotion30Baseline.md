# Promotion 30 — read-only baseline

The [directive](Promotion30.md) starts with observation. No additional
visit, pressing, appointment, renewal or payment occurs in either arm.
The meeting ranks options offline using only evidence through the close.
It cannot estimate the causal return on promotion from this comparison.

## What the comparison found

**Separate two decisions.** Established acts in the target sample usually
had copies available. Their records often failed to spread on radio.
For new signings, a substantial bottleneck occurs before a record even
reaches the promotion meeting. Changing the campaign curve cannot help
an artist who has no release.

### Follow-ups by acts with at least two earlier Top 40s

Take launches in weeks 2–79 still outside their first Top 40 at the close
of age four. Follow each through age 26 under the unchanged policy. Count
an earlier hit from the charts in this world, strictly before launch.

| Evidence | Seed 1001 | Seed 2002 | Pooled |
|---|---:|---:|---:|
| Titles in cohort | 188 | 175 | 363 |
| Stock at the start in all seven regions at age four | 178 | 167 | 345 |
| Fewer than four stocked regions at age six | 0 | 0 | 0 |
| Top 40 among titles with four or more stocked regions reporting play at six | 27/58 | 17/52 | 44/110 |
| Top 40 among the remainder | 3/130 | 2/123 | 5/253 |
| Top 40 with three growing, stocked, playing regions at four | 22/43 | 14/42 | 36/85 |
| Top 40 if selected for a hypothetical visit at four | 13/84 | 8/69 | 21/153 |

The age-six split describes titles selected at age four. It includes hits
already achieved by six. Do not interpret that split as a forward prediction
from six. Growth here uses total observable sales above both previous
reports, unlike the earlier non-priority research screen. Even the
age-four growth signal may simply identify records already on course.
The visit rule selects many marginal titles. Its hit rate of 13.7% is
close to the full cohort's 13.5%. That cannot tell us whether a visit
would change an outcome.

### All working singles

| Weekly screening measure | Seed 1001 | Seed 2002 |
|---|---:|---:|
| Positive visit proposals before constraints at 5% / 10% / 20% lift | 7,998 / 15,699 / 25,976 | 7,962 / 15,815 / 26,165 |
| Blocked by bookings at 10% | 4,392 | 4,400 |
| Blocked by cash at 10% | 1,197 | 1,398 |
| Preferred visits | 5,831 | 6,015 |
| In the last booked week or after expiry | 5,419 | 5,571 |
| Preferred visits with a possible donor | 557 | 538 |
| Preferred stock orders | 2 | 8 |
| Initially silent preferred markets playing at +2 among observed pairs | 1,267/5,272 | 1,378/5,489 |

Three stocked reports are required. That design leaves little time
before a four-week booking expires and partly explains the 92.8% late
share. A quarter of the silent targets with follow-up acquired play
under existing policy. The narrow stock rule requires prior sales and
a recent sellout after accounting for automatic shipments. It cannot
detect latent demand where copies never arrived. These are repeatable
weekly decisions, not unique records or measured returns.

**Next promotion test.** Isolate expiry with the existing allocator.
In parallel, define a reference visit calendar and validate actual
movable work. Only 1,095 of 11,846 preferred visits had a plausible
continuing donor under this screen. Include the displaced title and
a restock-only control. Compare against a keyed holdout before changing
the ordinary policy. Do not pay every promising record or set the visit
lift from these observational rates.

### First signings and access to a release

Count first signings in weeks 1–80, including early departures. Search
the signing week and following 25 weeks for an issue from the same
label. Check the result against artist-population-events joined to
single-launch-quality independently of the end-of-week roster.

| Label at signing | No issue, seed 1001 | No issue, seed 2002 | Pooled share |
|---|---:|---:|---:|
| Major | 92/144 | 117/160 | 69% |
| MidTier | 86/116 | 95/124 | 75% |
| Independent | 123/397 | 119/438 | 29% |
| Small | 84/234 | 65/203 | 34% |
| Boutique | 99/179 | 60/148 | 49% |
| All | 484/1,070 | 456/1,073 | 44% |

Of the 940 without a single, **559 were scored but never selected**,
341 were selected at least once without an issue yet and 40 never
appeared among scored candidates. 932 remained visible for all 26
closes. Only 71 of the 940 had a recorded promotion-congestion
postponement. That reason can overlap others, and a later date may
still be pending. The missing releases cannot all be assigned to a
shortage of promotion slots.

These are single issues. An artist may have an album, a session in
progress or a later scheduled date. Investigate first-release access
separately by following each actual slot loss through to issue, option
or exit. Compare artists' waiting time, material holds and competing
commitments before changing scoring or protecting a fixed quota.

### Verification

Both seeds matched on all 17 compared streams, including every weekly
global RNG state, chart records, cash balances, roster flows and
campaign payments. All 1,470 seed-region-week checks per arm reconciled.
Seven common streams also matched the original demand26-30 archive
on both seeds (weeks, records, label finance, population events, campaign
payments, regional clearing and contract expiry). On seed 1001, saving
after week three and continuing through week five reproduced both later
weeks across nine streams including the raw meeting inputs. The loaded
opening chart at week zero is excluded from that continuation check.

## Reproduce

Run from the project root with the local Godot console build and Python
with pandas and NumPy. Use an unused tag. The two arms can run sequentially.

```powershell
dotnet build 'Label Man.sln' --no-restore
./SimTools/RunPromotion30.ps1 -RunTag p30a -Arm control
./SimTools/RunPromotion30.ps1 -RunTag p30a -Arm meeting
python SimTools/test_promotion30_meeting.py
python SimTools/test_career30_screen.py
python SimTools/promotion30_meeting.py p30a
./SimTools/RunPromotion30.ps1 -RunTag p30check -Arm meeting -Seeds 1001 -Weeks 5 -CheckpointWeek 3
./SimTools/RunPromotion30.ps1 -RunTag p30resume -Arm meeting -Seeds 1001 -Weeks 5 -ResumeFrom p30check-meeting-requests-1001
python SimTools/promotion30_meeting.py p30check --check-resume p30resume 3 --seeds 1001
```

Both arms use the #30 requests configuration, weeks 1–105, seeds 1001
and 2002. For a shorter screen pass the same weeks and seeds to both
launches and to the scorer. Summary cohorts with insufficient follow-up
will be empty. The campaign control flag writes only an additional weekly
clock and random state. The scorer compares decompressed streams, checks
the seven regional closes per week and stops on disagreement.

## What to inspect

Outputs go to SimLogs under the run prefix, for example
`p30a-meeting-requests-1001-p30-`. Record IDs identify singles in one
world. The game currently lacks separate playable sides on the same issue.
Keep these files together with the ordinary audit outputs.

| Output | Interpretation |
|---|---|
| clock | Audit, chart and programme week plus global RNG state at each close |
| resources | Cash, open slate holds, campaign reserve, minimum room over the next four weeks and promotion staff equivalents |
| roster | Every rostered AI act at close, including acts with no issued records. Raw dealNet is banked net on retired releases |
| slate | Individual single slot decisions and transitions with intended week, reasons and slot key for the programme material log |
| field | All active AI single territories. Requested and shipped quantities are the automatic restock calculation and dispatch. Neither is a dealer order. Ignore the optional linear rotation scratch field panel in this profile |
| meeting | One alternative or pass per record and region, with reasons, winner, possible donor and subsequent observations |
| opportunity | One row per rostered act and close with term, slot counts, postponement reasons, material, issued singles, stock and reporter exposure. optionNext and exitNext are later outcomes |
| issues | One row per active single and week. Use this for title totals so regional rows do not multiply money or chart credit |
| age4 | Prior-hit launches still outside their first Top 40 through age four. Later outcomes are for analysis only |
| `<tag>-p30-summary.csv` | One row per matched seed |

The roster key combines label, artist, signing sequence, net start and
expiry. A renewal need not advance signing sequence. Keep old masters
with the issuing term. Opening stock without an observed issue has
unknown origin. A release before a same-week departure can use the
immediately preceding close with matching label and signing sequence.
The lastClose flag identifies these assignments. exitWeekIssuesNext is
an outcome only. A transferred record retains its issue key but buyer
activity does not count as the seller working its roster. A signing or
departure entirely between closes remains in artist-population-events.
No new identity is written back to game state.

Eligible counts actual scored slots for future dates. Exclusion, losing a
slot, selection, preparing a master and issuing one are distinct events.
Several may occur in a week. The slate's Issued count excludes releases
outside that path. The opportunity column issues counts observed launches.
Tested means stocked at the start and nonzero prior reporter play in that
region. It measures an opportunity for buyers to respond, without proving
the label visited or that exposure was sufficient. Booking indicates a
positive share during its four weeks. It does not establish delivered work.

## Decision rules and assumptions

Read the previous playlist from listenerPanel in single-demand-stages
only through age 26. Use a missing report outside that window. Sales,
closing inventory and automatic dispatch come from the current close.
Ignore hidden demand, buyer composition, quality, future charts and
automated order quantities when scoring. A stocked sale through a
one-stop can occur without a permanent local line. Preserve coverage as
a separate diagnostic. A genre already playing on the local reporter
panel is a coarse compatibility check, without station-level targeting.

* Require three consecutive stocked reports with the same owner. Treat
  sales in sellout weeks as lower bounds. Growth means current sales
  exceed both earlier reports. A stocked record with growth and no
  current reported play suggests service, or expansion if another
  territory has both growth and play. Slipping rotation with rising
  sales suggests defense. An inbound shipment takes priority over a
  second order. A recent sellout and less than one week's cover can
  suggest replenishment.
* For a screening forecast, project the three-week mean over four weeks
  and cap it at known stock plus incoming copies. Assume 10% extra units
  from one $15 visit, bounded by unused shelf stock, at $0.20 net margin
  per sold copy. Test 5% and 20% as well. At zero lift the entire action
  cost is lost. For a replenishment, cover one week's shortfall at $0.14
  a copy plus $5 shipping. Assume half sell incrementally. Only unsold
  copies incur a further pressing loss beyond unit margin. These values
  illustrate sensitivity. No lift has been measured.
* Subtract open holds, three months of overhead and the corporate
  reserve from cash. Visits also require four-week booking room and
  at least 0.1 promotion employee equivalent including founder time.
  Rank one marginal action per label by positive incremental dollars,
  then stable IDs. A possible donor is a growing title with two recent
  positive play reports, stock for two weeks, no current sellout and
  a paid booking continuing next week. Take the strongest play signal
  first. Check both territories by week, label, record and region.
  A payroll equivalent cannot tell us which visits are free to move.
* No proposal changes subsequent evidence. A repeated recommendation
  may refer to the same unresolved opportunity. After columns measure
  exact weeks +1, +2 and +4, leaving gaps and ownership changes blank.
  Net changes are title-wide changes in lifetimeLabelNet, before sunk
  launch costs. They cannot be attributed to one region or to a
  hypothetical action.
