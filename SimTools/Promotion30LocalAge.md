# Does a fresh regional pitch change the playlist?

**Keep the current age rule.** The [Promotion 30](Promotion30.md) local-age test changed no immediate station placements or rotation tiers for the [430 established-act follow-ups](Promotion30Six.md). Even in a week-six first hearing, the median lift to a positive station score was just 0.050% in seed 1001 and 0.051% in seed 2002. This measures the existing paid radio channel. A direct pitch to a programmer would be a separate mechanism.

## What the two clocks changed

Both clocks used the same stations, sales, format restrictions, DJ evaluations, playlist competition, congestion and commitments. The global clock deliberately remains in use for national heat, sales ramp, eligibility for fit trials, exposure, retirement and fatigue. Local pitch age starts at the first reference service or confirmed playlist placement for that side and region. Calendar weeks continue through gaps. Earlier service is never inferred for opening inventory.

The game has bookings and playlists but no AI log of delivered rep visits. The [headless replay](ChartAuditRunner.LocalAge.cs) therefore assumes one territory per positive booked week. A stable record key picks a starting region. The next two contacts rotate to different regions. The fourth either revisits the starting market or continues to another region according to the key's parity. A held territory awaiting arrival is skipped. Substituted radio inputs, player records and missing launch campaigns are excluded. The comparison is conditional on the resulting reference contacts.

In the paid weeks the global replay reproduces actual targeted seats. In the separate age-six scenario both versions price the same week-four dose and territory at age six, holding the actual market history fixed. The week-four reference visit does not start that scenario's clock. Observed earlier play still counts. No extra booking is purchased. This is a one-meeting timing sensitivity. It cannot estimate a six-week campaign, the cost of giving up week four or future sales. All four-week bookings in the follow-up sample had expired by week five.

| Sample and scenario | Record-region contacts | Station evaluations | Scores changed | Targeted seat or tier changes |
|---|---:|---:|---:|---:|
| All, booked ages 1–4 | 43,550 | 479,050 | 145,063 | 2 |
| All, hypothetical age 6 | 9,374 | 103,114 | 22,853 | 1 |
| Follow-ups, booked ages 1–4 | 1,690 | 18,590 | 4,810 | 0 |
| Follow-ups, hypothetical age 6 | 421 | 4,631 | 872 | 0 |

Of the 421 follow-up contacts at week six, 107 were first hearings, 280 had a clock dating back to launch and 34 had an intermediate clock. The launch-age repeats received no lift. The 107 first hearings had 746 positive station scores and seven placements in both versions. Across all acts the two booked changes were a new Light slot and a Light-to-Mid move. The deferred change was a Light slot for a territory first heard the preceding week. The table counts only targets, without scoring displaced rivals.

## Why the effect is small

The age factor can rise from .3 to 1 at six, unless a momentum or position floor has already narrowed the difference. That factor acts on a campaign share already reduced by the label's commitments. [Radio heat](../Systems/ChartSimulator.cs) weights push by .4, then applies genre acceptance, radio fatigue and smoothing. [Station ranking](../Systems/Radio/StationNetwork.Playlist.cs) uses only half the heat in a multiplier beginning at one. The replay replaces that multiplier at the target, preserving the separate fit audition and its two-week eligibility. The station never gains an extra audition solely because a record is new locally.

Before testing allocation, define an actual visit, its cost and the opportunity it displaces. Record station consideration and rejection separately from airplay. Moving this tiny score increment alone has little evidence behind it. Do not infer that a promoter securing a first audition would have the same effect.

## Verification

Both 105-week runs matched p30g-live across 17 standard streams plus station seats, slate, roster, programme resources and company accounts. The 1,470 regional closes reconciled. The [scorer](promotion30_local_age.py) independently reconstructs the first contact from earlier service and unmodified playlists, checks the hold floors and rejects any mismatch in booked reference tiers. Scores are restored before the original meeting is committed. No shadow result reaches the next week.

Use a fresh tag for reruns and supply the matching six-week control titles. Checkpointing is disabled for this transient audit.

```powershell
./SimTools/RunPromotion30.ps1 -RunTag p30m -Arm localAge
python SimTools/promotion30_local_age.py --tag p30m-localAge --control p30g-live
```
