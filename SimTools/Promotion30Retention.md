# What earns a second week on the radio?

In the six [visit worlds](Promotion30Visits.md), a rep could secure a fourth-week fit audition. The station then required the record to win regular rotation immediately. **None of the 178 redirected wins received the listener-request check available to name-based auditions.** All 13 repeats graduated, and 12 of those 13 still had a seat at the same station four weeks after the visit.

## Routes through the next meeting

Each row counts station-record weeks with an observable next meeting. Ordinary fit trials can appear at both ages. Age means weeks since release. The two visit arms are separate from ordinary trials.

| Audition | Seats | Regular rotation next week | Repeat fit trial | Request continuation | Total kept |
|---|---:|---:|---:|---:|---:|
| Fit, age 1 | 35,922 | 1,962 | 26,176 | 0 | 78.3% |
| Fit, age 2 | 35,011 | 2,123 | 0 | 0 | 6.1% |
| Name, ages 1–2 | 9,995 | 845 | 0 | 1,714 | 25.6% |
| Redirected visit, age 4 | 178 | 13 | 0 | 0 | 7.3% |
| Held-back visit, age 4 | 17 | 1 | 0 | 0 | 5.9% |

[PromotionVisits.Admit](../Systems/Radio/PromotionVisits.cs) opens the age gate for one meeting. [StationNetwork](../Systems/Radio/StationNetwork.Playlist.cs) ordinarily admits fit picks through age two in this profile. There is no guaranteed probation period. Only a prior name trial triggers [request evaluation](../Systems/FameGatekeepers.cs). [PlaylistMeeting](../Systems/Radio/PlaylistMeeting.cs) fills ranked places first, then offers supported continuations priority over fresh picks within two Light slots. The age-two fit group faces the same immediate graduation requirement as rep wins. Their similar rates are descriptive, since records and stations differ.

All 9,995 eligible name trials were checked. Replaying the same meetings without requests removed all 1,714 request continuations. Of 1,689 with another week observable, 263 (15.6%) then graduated. That later outcome is observational. Applying these rates to rep wins would assume comparable demand and recognition.

## What listeners could hear

The [weekly sequence](../Systems/ChartManager.cs) settles sales before playlists, so use the following close for the first demand report reflecting the audition. All redirected wins were Light. The regional contact estimate uses the [demand model](../Systems/LocalRadioConsumptionProbe.cs) formula 1 − exp(−3 × listenerPanel). It includes all local airplay. It cannot isolate the pitching station or measure enthusiasm directly.

| Redirected outcome | Review reports | Median contact share | Median local units | Sales rose since placement |
|---|---:|---:|---:|---:|
| Dropped | 162 | 10.7% | 277.5 | 130 |
| Graduated | 13 | 15.4% | 1,805 | 10 |

Three additional drops retired at the following close. All 175 reported records had positive pre-restock inventory. Dropped age-two fit trials had median contact of 9.2%. The evidence shows exposure and often rising sales, but cannot establish sufficient exposure or how many would have passed the request threshold. Ranked decisions combine regional sales support, fit, DJ judgment, incumbent preference and other factors. The archives lack individual losing scores. Retention by seed was 1/25, 3/42, 0/24, 6/30, 0/21 and 3/36 in ascending seed order.

## Next experiment

Both discretionary seats were occupied at every one of the 165 following meetings where a redirected win disappeared. First replay those meetings with a single request check for each new fit audition, using the previous station reach and actual regional enthusiasm. Keep ranked decisions, two Light slots and the existing request threshold fixed. Log unsupported bids, supported bids losing competition, incremental continuations and displaced titles. Test both ordinary and visit auditions separately to distinguish timing from preferential treatment. A subsequent live run should follow both winners and displaced records through graduation and sustained chart performance. No automatic extension or extra capacity.

## Reproduction

Run with Python, pandas and NumPy from the repository root against the six archived p31D runs (5101 through 5606 in steps of 101, 105 weeks each).

~~~text
python SimTools/promotion30_retention.py
python SimTools/promotion30_retention_exposure.py
~~~

The first script joins visits, seats, requests and field reports within each seed and writes SimLogs/p31D-retention.csv. The second joins demand and retirement records and writes SimLogs/p31D-exposure.csv. No gameplay settings change.
