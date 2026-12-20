# What survives from a hit to the next single

A good record can leave behind buyers, public recognition, career milestones and a label willing to issue a follow-up. The timing and location of that evidence matter. The clearest timing issue in the two Option A archives is that the next single can arrive while the previous hit is still earning recognition that the sim pays only on chart exit.

## Recognition arrives in two installments

Chart entry, Top 40, Top 10 and number one each pay once as the record reaches them. A separate payment for weeks charted, weeks in the Top 10 and regional breakouts waits until the first chart exit. Later re-entry cannot trigger a second settlement. A record with no national entry gets zero from this particular breadth calculation. Regional sales can still recruit fans. Public recognition itself decays slowly, with a half-life of about 277 weeks, and its deposits shrink as recognition rises. Raising its persistence would do little for a launch that happens before the deposit. [Milestone and exit handlers](../Systems/ArtistManager.cs) · [Recognition gains and decay](../Systems/ArtistRecognitionService.cs)

| Option A, 26 weeks after the act’s third hit | Seed 1001 | Seed 2002 |
| --- | ---: | ---: |
| Qualifying acts | 30 | 26 |
| New singles issued | 52 | 52 |
| Issued while the third hit was still in its first uninterrupted Hot 100 run | 20 | 19 |

For **39 of 104** releases, the third hit’s already-observed chart duration was unavailable through the run-completion payment. Some recognition from the hit had already arrived. The count measures exposure to the delay. It does not estimate extra chart entries.

To reproduce, read the two `f3-stranger-familiarity-v1-attachment-{seed}` archives in `SimLogs`. In `records.csv.gz`, retain positions 1–100, find the first Top 40 week per recording, and sort each act’s recordings by that week. Select acts whose third hit crossed in weeks 2–79. Neither seed had a tie at that crossing. Count the act’s issues in `single-launch-quality.csv.gz` from the following week through week +26. Trace the third recording from its first observed chart week to the first gap and count issues through its last consecutive chart week. Opening chart histories may be left-censored.

**First replay.** At each follow-up launch, compute the recognition attributable to chart weeks, Top 10 weeks and regional breadth observed through the preceding completed week. Reprice the launch with those increments credited as earned. Reconcile prior installments at exit, preserve the award caps, diminishing returns, decay and member shares, and include re-entries in the accounting. Report the change in recognition and first-play decisions, including zeros. Paying earlier can change the realized lifetime gain because other deposits and decay intervene.

## The dealer can miss a sleeper entirely

In the optional F4 orders path, regional clearing sends an observation only at release age one and only positive stock is recorded. The next observed opening week for that artist and region replaces the previous observation. Same-week observations pool. Thus a single that opens slowly and sells through in weeks three to six leaves the dealer’s next **advance order** with just the slow opening as evidence. Even that opening can be overwritten. The order scale uses positive excess over 20% sell-through, caps the uplift at 25% before decay and discards evidence older than 52 weeks. This finding concerns advance orders for another title, not reorders of the current title. [Clearing observation](../Systems/ChartManager.cs) · [Observation and order formula](../Systems/FameGatekeepers.cs) · [Initial regional stock](../Systems/CompetitorManager.cs)

Replay dealer evidence separately, comparing the stored opening to subsequent completed weeks of sales and available stock by artist and region. Count changed orders and how many additional copies could have served unmet demand. Stock was sufficient for a median 97.8% of opening intent among follow-ups missing their deadline in the earlier audit, so more copies alone are a weak general explanation. [Archived cohort comparison](F3F4ChartEconomicsAudit.md)

## Buyers remember the act more precisely than the model remembers its sound

The fanbase system recruits from cleared regional purchases, subtracts estimated returning buyers before recruitment, accounts for satisfaction and capacity, and carries the resulting regional and segment counts on the act. The next eligible AI single snapshots that audience at launch. Its own success can recruit people for the next single. F3’s sound-continuity score, however, compares the release’s genre tags with the artist’s current tags. It returns 1, 0.7 or 0.25. A second single in a successful crossover style can receive partial continuity even if the same listeners just bought the first one. [Fan recruitment and launch snapshot](../Systems/ArtistFanbase.cs) · [Continuity and capture](../Systems/FanAttachment.cs)

An archive screen found limited exposure to this specific issue. Join singles in `artist-project-identity.csv.gz` to their first Top 40 week in `records.csv.gz`. Count later singles by that act whose project genre matches a hit that first reached the Top 40 in the preceding 26 weeks. In seed 1001 only **10/607** such singles had a project genre different from their current artist genre. In seed 2002 it was **9/602**. These are raw primary project tags. Secondary tags and legacy mapping can soften or eliminate the penalty. This screen excludes uncharted regional successes and does not establish how many buyers returned. I would leave the F3 curve in place.

## A station has a field for artist loyalty

The station runtime already has a per-artist loyalty dictionary and a getter defaulting to zero. The ordinary candidacy formula reads it, but I found no production writer for the station dictionary. The fit audition used for the name trial takes a different scoring path. Populating the dictionary alone would therefore miss the intended trial and could change ordinary candidacy. The station can earn reputation for breaking a recording, while that reward changes the station’s reach. The current F4 name trial instead draws on the audience’s regional recognition snapshot. [Station state](../Systems/Radio/StationRuntime.cs) · [Candidacy and fit audition](../Systems/Radio/StationNetwork.Playlist.cs) · [Break credit](../Systems/Radio/StationNetwork.Reputation.cs)

Keep the local-play replay in the [implementation brief](FollowupAirplayImplementation.md). Compare it independently with the recognition-timing replay, then count how often both would award the same seat. A station that repeatedly played an earlier hit and a public that learned the act’s name can explain the same follow-up audition.

## The label’s clock has a different boundary

The Top 40 milestone starts a hot-act clock once per hit. Remaining at number five for another ten weeks does not refresh it. On paths using the 52-week hot window, eligibility expires 52 weeks after the milestone even if the hit continued selling long afterward. The follow-up finance path reads this clock for eligible labels and can factor receivables. It describes access to a slot and cash. In the archived third-hit cohort, 53 of 56 acts already issued a follow-up within 26 weeks, well inside that clock. I would investigate longer gaps separately before changing release cadence. [Milestone write](../Data/SimulatedArtist.cs) · [Clock and eligibility](../Systems/HitActCadence.cs) · [Follow-up finance](../Systems/CompetitorManager.HitFollowUpFinance.cs)

The counts above are retrospective reads of existing records. The F4 dealer and station findings describe their enabled paths. They do not attribute Option A outcomes to F4. No simulation or gameplay change was made for this audit.
