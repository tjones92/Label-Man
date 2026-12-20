# How close were rep auditions to regular rotation?

**Most were far below the station's cutoff.** The median record that earned an extra week scored 5.26% of the minimum needed for regular rotation. Forty of 51 were below 10%. None was within 10% of the cutoff. The strongest miss reached 80.94% in the final week, too late to observe another decision.

## What was measured

I reran the six 52-week [response-strength worlds](Promotion30ResponseStrength.md) with an opt-in audit. At each review the [meeting replay](../Systems/Radio/PlaylistMeeting.cs) changes only the candidate's regular score. It finds the lowest representable score that earns a graduated seat after all competing bids, protected slots and late re-add challenges. The original score is restored before the live meeting proceeds. A score of 100% just qualifies. This is a ratio of programming scores, not the probability of success or the percentage of sales needed.

All 76 reviews reproduced the actual decision. Three of 70 redirected wins graduated immediately, at 100.3%, 103.4% and 253.8% of the cutoff. Another 51 won a request extension. The remaining 16 dropped, with a median score of 3.85%. Six held-back wins dropped as well. The audit covers visit wins with a next meeting, not all station auditions.

## What the second week bought

| Score at review relative to minimum | Extensions | Next active meetings | Graduations | Displaced records without another reporter that week | No reporter through +4 |
|---|---:|---:|---:|---:|---:|
| Below 25% | 45 | 42 | 0 | 12 | 7/42 |
| 25% to under 50% | 3 | 3 | 1 | 0 | 0/3 |
| 50% to under 75% | 2 | 2 | 1 | 0 | 0/2 |
| 75% to under 100% | 1 | 0 | — | 0 | — |

Two extensions were in the last week. Two more records retired at the decision close. This leaves 47 active follow-up meetings, compared with 49 observable outcomes if retirements count as failures. Among the 47, 34 improved relative to the next meeting's competition. The median rose from 5.26% to 8.74%, with 36 still below one quarter. Both the record's own score and the competing field can change.

| Graduate | Initial fraction | Following fraction | Local sales rank |
|---|---:|---:|---:|
| Seed 5101, gen_6234 | 31.1% | 108.5% | 98 to 73 |
| Seed 5404, gen_7483 | 53.9% | 119.2% | 45 to 37 |

A strict near-miss rule at 75% would have rejected both. The 25% grouping is exploratory. Only five active follow-ups were above that mark. The lower group had median local rank 136 versus 62 in the higher group, despite higher median expected requests (58.9 versus 44.6). [Regular scoring](../Systems/Radio/StationNetwork.Playlist.cs) rewards regional sales support alongside the programmer's taste, format fit, incumbent advantage and other factors. Request support competes for a discretionary seat separately.

Every extension displaced one other title. In the lower group 16 of 42 displaced titles returned to the station within four weeks, compared with two of five in the higher group. The lower group also contained five first Top 40 entries among 36 previously uncharted-in-the-Top-40 winners with complete follow-up, and three among 42 displaced records. Missing local rotation does not rule out national success. These are observed outcomes, not a forecast of a world with fewer extensions.

## Why two extensions coincided with retirement

| Seed, week, record | National units from release through review | Expected requests | Score relative to cutoff | Displaced record |
|---|---|---:|---:|---|
| 5505, week 8, gen_1176 | 21, 35, 42, 37, 41 | 23.0 | 3.25% | gen_1740 |
| 5606, week 51, gen_7356 | 7, 14, 20, 28, 49 | 77.5 | 5.74% | gen_8646 |

1. [ChartManager](../Systems/ChartManager.cs) settles sales before the playlist meeting. Both age-five records had a Light audition in week four and passed the station's local listener check. Neither needed national sales of 50 to compete for a request seat.
2. The new playlists feed regional updates and audience exposure before chart placement and relevance clocks are finalized. Weekly settlement follows. A logged seat can therefore affect that close.
3. The catalogue then removes eligible records. Both singles had never charted, had no outstanding physical order protecting them, and had five consecutive weeks under 50 national units. Reaching 50 resets the sales clock. A radio threshold for previously charted records does not protect never-charted singles.
4. [Station cleanup](../Systems/Radio/StationNetwork.Reputation.cs) removes the title from the playlist without refilling its slot. These were genuine meeting wins, but neither survived to the next demand cycle. The displaced records still had three and 14 other reporter placements respectively. The first returned to the original station the next week. The second did not, with only one further week observable.

This timing extends beyond rep visits. Of 761,914 ranked placements, 2,328 (0.31%, covering 1,239 records) coincided with retirement, as did 18 of 18,527 research trials and two of 731 request continuations. These counts include multiple stations per record. No ordinary fit or name trial retired at its meeting close.

## Next experiment

Test a minimum of 25% of the station-specific cutoff in addition to listener support, keeping the same two slots and competitive bids. Use fresh seeds. The historical screen would retain six of 51 extensions, including both graduates and neither immediate retirement. The screen cannot predict later changes in competition. Track first hearings, graduation, national chart entries and displaced records. For retirement, distinguish meeting wins from seats still active after settlement. Do not use final chart outcomes to decide the earlier playlist.

## Verification and reproduction

The new logs matched the previous decompressed seat, visit, review, listener-request, retirement and weekly totals files byte for byte in every seed. The playlist test suite checks the exact boundary, restoration, re-add challenges and rejection handling. The build passed with an existing member-hiding warning in HolderMoveChecks.cs.

~~~powershell
dotnet build "Label Man.sln" --no-restore
dotnet run --no-restore --project SimTools/PlaylistMeetingTests/PlaylistMeetingTests.csproj
./SimTools/RunPromotion30.ps1 -RunTag p33 -Arm live -Weeks 52 -Seeds 5101,5202,5303,5404,5505,5606 -GroupVariance .50 -Visits all -VisitRequests -VisitMargins
python SimTools/promotion30_rotation_margins.py
~~~

The runner refuses existing run names. With the completed p33 logs, p32 archives and p32-strength-events.csv in SimLogs, run just the final command. It writes p33-rotation-margins.csv and p33-same-close-retirements.csv. A missing next threshold indicates no follow-up review, including retirement or the end of observation.
