# Top 10 climbs and dealer sell-through

The archived climb is led by cleared sales. Removing the overlapping reporter-discovery input moved measured purchase intent by very little. Using later sell-through changed many dealer order estimates, but the opening shelves already held enough stock in almost every region where the change would add copies.

## Top 10 trace

The samples are the two archived F3 Option A worlds and the two recent F4 controls, all 105 weeks. Prior Top 40 counts are measured at the recording's first Hot 100 debut. The trace starts one week before its first Top 40 and follows it through its first peak in a 12-week window. Off-chart weeks leave gaps in the trace. The sample excludes opening chart titles and entrants without a full window. A direct Top 10 debut at the first Top 40 has no climb in this window.

Matching used the same release age and number of covered regions, entry ranks within two slots, and dates within 13 weeks. Pairs started outside the Top 10. A zero-prior control served once per comparison within a world. Only 55 of 174 eligible two-to-three-prior entrants found a match across the four worlds. Within those pairs, 17 known-act records and 27 zero-prior records reached the Top 10. The matched subset shows no excess for known acts, and the unmatched entrants still limit the inference.

| World | Two-to-three-prior Top 10 climbs | Sales was the largest source of closing the gap one week before crossing | Median change in sales points one week before | Median change in airplay points one week before |
| --- | ---: | ---: | ---: | ---: |
| Option A 1001 | 23 | 21 | +13,615 | +3,930 |
| Option A 2002 | 25 | 19 | +13,139 | +3,307 |
| Live F4 control 1001 | 23 | 17 | +15,385 | +3,813 |
| Live F4 control 2002 | 18 | 14 | +13,686 | +4,677 |

Sales was the largest source in 71 of 89 climbs one week before crossing and 65 of 89 on the crossing week. Airplay contributed more points on the crossing week than a week earlier in all four worlds. The output separates the sampled sales and airplay point changes from movement in the published #10 record's score. The published #10 score is a comparison point because chart inertia can change the final ranking. The replay reconstructed logged sampled scores within 0.18 point after CSV rounding. [Chart scoring](../Systems/ChartSimulator.cs) · [Settlement and ranking order](../Systems/ChartManager.cs)

### Fixed-input test of overlapping radio discovery

The prior playlist enters the awareness calculation through the Hot 100 reporter signal and again through listener contact. Both read the same rotations with different format weights. The replay back-calculated the effective reporter signal from the archived discovery odds, then removed the reporter-rotation increment from discovery only. It retained the same baseline awareness, chart and momentum signals, listener and peer contact, and intrinsic conversion. The test screened ages 1–14, checked the implied signal range, and verified the no-airplay intercept on zero-listener rows.

Among two-to-three-prior climbers, the replay could price the week before crossing for 53 of 89 records and the crossing week for 40 of 89. The median reduction in contact-stage purchase intent was **0.049–0.056%** one week before crossing and **0.025–0.044%** on the crossing week across the four worlds. The largest measured reduction one week before crossing was **0.20%**. These are fixed-input intent changes. Regional capacity, fan purchases and finite-market clearing were outside that replay, so the test does not assign revised chart positions.

The same-week sequence of cleared sales feeding station picks, followed by airplay points, is a separate mechanism. The records also read earlier chart or local standings for awareness and retail exposure. This trace leaves the relative size of those contributions unresolved. Pricing the rank-based awareness floor separately would require floorless awareness and the effective rank used by each region. [Radio discovery and contact](../Systems/LocalRadioConsumptionProbe.cs) · [Discovery, awareness and shelf exposure](../Systems/ChartSimulator.cs)

## Dealer sell-through replay

The comparison holds the release slate, the observed regional opening stock and week-one demand fixed. It reprices the optional dealer multiplier in three cases. The existing rule uses opening-week evidence and requires its clock age to be at least one. The clock-only case admits the latest completed chart week. New releases in the capture were written at chart clock `launch week − 1`, so the immediately preceding completed week can have age zero. The final case uses the latest positive-stock observation during release ages one through six. All variants keep the formula's hurdle, cap, decay, 52-week expiry and same-week pooling. Only weeks completed before the launch supply evidence. [Dealer rule](../Systems/FameGatekeepers.cs) · [Advance order stock](../Systems/CompetitorManager.cs)

| World | Follow-up launch regions, at least one prior Top 40 | Regions with a higher order vs. the opening-only rule | Regions with a lower order | Ceiling on extra copies that could meet opening intent |
| --- | ---: | ---: | ---: | ---: |
| Option A 1001 | 8,113 | 370 | 1,795 | 12 |
| Option A 2002 | 8,652 | 415 | 1,798 | 4 |
| Live F4 control 1001 | 8,393 | 300 | 4,261 | 1 |
| Live F4 control 2002 | 8,785 | 369 | 4,527 | 89 |

In the narrower third-hit cohort, there were 216 follow-up releases across the four worlds. The weekly-evidence rule raised 46 regional orders and lowered 908. **None of the higher orders met stock-limited week-one intent in that cohort.** The clock-only change moved three follow-up regional orders across the four worlds.

The archive supplies stock at the start of demand, after any launch allocation steps. Multiplying that stock gives an order sensitivity, with final launch noise, allocation, and shelf floors held at their observed levels. The extra-copies ceiling requires serviceable demand to reach the observed stock and deducts stock already supplied by the reference order. In the broader follow-up group, only the 89 copies in live seed 2002 also had no observed purse rationing for their record-regions. These are ceilings for the frozen launch inputs. Added orders can still compete for buyers or shelf space in a live run. [Regional stock and clearing](../Systems/ChartManager.cs)

## Reproduction

```powershell
$runs = foreach ($seed in 1001,2002) {
    "f3-stranger-familiarity-v1-attachment-$seed"
    "followup-airplay-live-v1-control-requests-$seed"
}
python SimTools/replay_followup_bottlenecks.py @runs --output-dir SimLogs/followup-bottleneck-audit
```

The output includes the week-by-week climb traces, matched pairs, and regional dealer order comparisons for each world. The audit used the completed archives and made no changes to the calibrated policies.
