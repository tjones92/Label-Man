# Follow-up airplay and historical chart rates

**First, credit sustained public exposure as it occurs.** Replay follow-up launches with recognition earned through the previous completed week. Then measure what an individual station’s prior play adds to that corrected public recognition. Use archived replays only, with F3 at Option A and current F4 recognition as the control.

## Historical follow-up gap

Among acts earning their third Top 40 in weeks 2–79, 53 of 56 simulated acts issued another single in the next 26 weeks. They issued 104 singles. Only 53 of those singles entered the Hot 100 within the act’s follow-up window. History lacks a complete release census, but both charts show what happened to the act next.

| Within 26 weeks after the third hit | History | Option A seed 1001 | Option A seed 2002 |
| --- | ---: | ---: | ---: |
| Acts with a new Hot 100 debut | 39/44 | 18/30 | 19/26 |
| Acts reaching a fourth Top 40 | 27/44 | 7/30 | 11/26 |
| Total new Hot 100 debuts | 94 | 28 | 28 |

Use these as career outcomes. A new chart debut can belong to a single issued before the third hit. The 22–26% Top 40-per-release figure proposed for acts with two or three priors is a hypothesis. The available historical release census cannot establish that rate.

## 1. Credit recognition while the hit is still playing

Chart entry, Top 40, Top 10 and number one already earn milestone credit when reached. Additional credit for chart duration, Top 10 duration and regional breadth currently arrives at first chart exit. Of the 104 new singles above, **20/52 in seed 1001 and 19/52 in seed 2002** launched while the third hit was still on its first uninterrupted Hot 100 run. For those 39 launches, some evidence was already public but its recognition payment was pending. The count establishes timing exposure. The size of the recognition and airplay effects requires replay. [Recognition formula](../Systems/ArtistRecognitionService.cs) · [Milestone and exit handlers](../Systems/ArtistManager.cs) · [Archive method](ArtistMemoryAudit.md)

1. At weekly settlement, compute the cumulative raw sustain and breadth credit earned under the existing formula, including its eligibility, format scale and component caps. Deposit only the newly earned increment through the existing recognition and member-sharing logic. Another completed week at number five earns another chart week and Top 10 week up to their caps. Count each qualifying region once. Preserve immediate milestone credit.
2. Persist per-record credited progress and the settlement week. At exit reconcile outstanding earned credit once. Repeated settlement, retirement, re-entry and save/restore must preserve prior payments. For older saves distinguish active runs awaiting their original exit payment from already settled runs. Check both against uninterrupted playback. Retain a record’s credited progress on re-entry.
3. Replay the existing exit schedule first. Then replay incremental credit in calendar order, including other deposits and decay. Check raw credits against the original caps and report realized stock separately: diminishing returns and decay make deposit timing matter. At each follow-up launch, capture recognition through the preceding completed week and recompute the regional recognition read by F4. Record per-seed launch deltas, including zeros and missing observations. Never use the eventual peak, final breadth or future chart weeks.

## 2. Give the programmer a memory

The existing station artist-loyalty dictionary has a reader in ordinary candidacy. The audit found no production writer, and the F4 fit audition uses a different scoring path. Implement the local-play read at the name-trial decision. Writing to ordinary loyalty alone would miss that decision. [Station runtime](../Systems/Radio/StationRuntime.cs) · [Fit audition](../Systems/Radio/StationNetwork.Playlist.cs)

1. Build a history of completed rotations keyed by station, credited act and recording. Start with the station’s own playlists. Weight play by the existing spin tiers and discount older weeks. Repeated rotation should provide more evidence than a single light audition. Exclude the candidate recording itself so it cannot earn a second trial from its first spin.
2. Compute recognition at the start of the meeting. As an initial replay model, let prior play raise the existing regional recognition probability through the remaining unfamiliar share: `p = regionalRecognition + (1 − regionalRecognition) × localMemory`. Use a bounded, increasing function of decayed prior spins for `localMemory`. Zero prior play must reproduce the control exactly. Treat the decay time and the amount of play needed for recognition as experiment parameters. Report sensitivity across short and long memories before choosing defaults.
3. Pass that probability through the existing station–act draw in `FameGatekeepers.NameTrial` and `PlaylistMeeting.KnowsAct`. Keep the ordinary audition score, launch window, competing-version discount, availability rules and seat budget fixed. A recognized act can earn a hearing. Subsequent rotation uses the new recording’s own evidence. Chart history, future peaks and national fit have no role in the memory calculation.
4. Settle each completed station-week once. Replaying a settlement must preserve the same memory. Reuse the station save and restore path if the implementation stores accumulated play. An older save with no such history starts from regional recognition alone. Verify uninterrupted and restored decisions on identical meeting inputs.

The live decision enters through [StationNetwork.Playlist.cs](../Systems/Radio/StationNetwork.Playlist.cs), [FameGatekeepers.cs](../Systems/FameGatekeepers.cs) and [PlaylistMeeting.cs](../Systems/Radio/PlaylistMeeting.cs). The [same-song settlement](../Systems/Radio/StationNetwork.SameSong.cs) illustrates how to read completed airplay. Its regional format totals represent a different audience from an individual station’s playlist.

## 3. Replay the decision before tuning

- Reproduce the archived seats, sources and rejections using the archived rule. Compare four cases on identical eligible titles, station draws and seat budgets: current F4, weekly recognition alone, station memory alone, and both together. Identify seats changed by either mechanism independently and those that change only in combination. The comparison of both against weekly recognition alone measures the additional effect of personal station experience. Reconstruct prior rotations only from weeks preceding each meeting. A missing playlist week is unknown evidence.
- For each changed seat, record station, week, act, title, prior local play, both recognition probabilities, competing bids, and the displaced recording or previously empty slot. Report unique titles and stations as well as seat counts. Break out first plays for follow-ups, debuts by acts with zero prior hits and competing versions of the same song.
- Score next-week retention where the archive contains actual listener response to the aired title. Mark newly awarded spins with no observed response as unobserved. Historical zero bids can lack the components needed to price them. Report coverage and bounds for these cases. The latest available 546-meeting capture is selected for listener requests and cannot stand in for all station meetings.
- A credible result gives additional follow-ups first plays at stations with relevant prior experience, respects capacity and reproduces the control for stations with no prior play. If the extra seats concentrate on already widely played titles, inspect their competitors and the memory weights before adoption. Fixed meetings establish seat effects. Career rates require downstream chart feedback and remain unverified under the replay-only scope.

## 4. Trace excess Top 10 conversion independently

For chart entries with two or three priors, Option A converts 39.1% to Top 40 against 38.5% in the 1961–64 historical chart. Of those Top 40s, 50.0% reach Top 10 against 34.6% historically. With one prior the latter comparison is 55.7% versus 30.1%. Zero-prior acts provide a control at 38.3% versus 44.3%.

Start at each recording’s first Top 40 week. Match on entry rank, weeks since release and available regional coverage. Trace cleared sales, airplay, retail exposure and chart points in time order through peak. Compare the same week’s #10 cutoff and show whether a gain precedes or follows each chart move. If one observation independently boosts multiple terms for the same economic reason, replay removal of that one contribution with other inputs fixed. A normal sequence of airplay, purchases and subsequent retail orders is economically meaningful. Correlation alone does not establish double counting.

## Other places a successful record leaves evidence

- **Dealers.** Optional F4 advance orders use the latest observed opening week for the act and region. A sleeper’s later sell-through never reaches that calculation, and a later opening replaces the earlier one. Separately replay orders using completed weekly sales and available stock. Report where a changed order could serve unmet demand. Follow-ups missing the deadline already had enough stock for a median 97.8% of opening intent. [Dealer observation and pricing](../Systems/FameGatekeepers.cs)
- **Listeners.** Cleared regional purchases recruit fans who carry into the next eligible AI single. Sound continuity reads current artist genre tags. A repeat of a successful crossover can therefore receive partial credit. Among singles repeating the project genre of a hit that first reached the Top 40 in the previous 26 weeks, only 10/607 and 9/602 differed from the act’s current primary genre. Secondary tags and legacy mapping can narrow that group further. Keep F3 fixed in the recognition replay. [Fan recruitment](../Systems/ArtistFanbase.cs) · [Sound continuity](../Systems/FanAttachment.cs)
- **Labels.** The 52-week hot-act window runs from the Top 40 milestone. Continuing weeks in the Top 40 do not refresh it. In this 26-week cohort, 53/56 acts already issued a follow-up. Examine longer gaps separately before adjusting release cadence or financing. [Hot-act clock](../Systems/HitActCadence.cs)

## Decision record

Deliver a per-seed table of first plays gained and lost, the recordings displaced, retention coverage and the Top 10 trace. State which effects were observed, which depend on missing historical bids, and which require future world-level validation. Keep local cover competition and F3 purchase behavior fixed throughout this comparison. Use the existing 52-week repeat-composition measure to monitor cover outcomes when comparable chart histories are available.

The source cohorts, denominators and archive limitations are in the [F3/F4 chart economics audit](F3F4ChartEconomicsAudit.md).
