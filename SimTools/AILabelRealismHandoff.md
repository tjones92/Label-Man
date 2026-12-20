# AI label handoff — what did we promise, and can we deliver it?

17 December 2026 · Research and offline replay only · No simulation changes

**Start with a joint review of open single and LP work, then check whether the label can still deliver on the proposed dates.** A major sometimes puts the artist's single on the market and still records a failed commitment. More often it has a plausible LP track and declines to commission a single. Those are different problems. Give A&R the choice to use the track, keep the separate session, or explicitly abandon the idea. Keep the option of making a bad bet.

Next, test a second chance for younger bids and a smaller premium for faded hits, separately. Longer term, make the label remember what it heard, paid for, tried and learned. A shoestring producer, a regional singles house and a national LP operation should make different decisions because of their obligations, experience, cash and access. Avoid prescribing a winning strategy by label name.

## Evidence and scope

I reviewed the working tree, including the current experimental files, and reanalysed the saved **p30g-live** requests runs, seeds 1001 and 2002, 105 weeks each. See [runner](RunPromotion30.ps1), [profile](../Systems/SimulationArguments.cs), [funded sessions](Promotion30Development.md) and [memory comparison](Promotion30Memory.md). Live here means the experimental combination of funded sessions, parallel LPs, memory and venue draw. These results do not describe every AI tier or default play. The profile already includes material search, project judgement, LP assembly, master deals, regional campaigns and renewal options. Some older [audit](LabelAISimulationAudit.md) findings predate those connections.

The prior experiments leave a real trade-off. With development alone, 112/147 major newcomers had any release by 26 weeks and 113 had a single by 52. With live memory those counts were 132/147 and 81. Among the same 925 opening mid-tier artist-label pairs, coverage rose from 575 to 615 while new Top 40 artists fell from 89 to 74. New signings differ across worlds. Parallel LPs and ranking changed together. **Run the existing parallel-only arm** before attributing either effect to one rule. Two seeds can expose mechanisms but cannot establish a commercial optimum or a historical target.

## 1. Let the two programmes negotiate over a real recording

Of 136 major first-year single plans in live, 52 delivered through the plan and 84 expired. I followed the 84 through the other programme. Count a release before expiry only when strictly earlier, and year one as weeks 0–51 from signing.

| Among expired major plans | 1001 | 2002 | Total |
|---|---:|---:|---:|
| Expired | 38 | 46 | 84 |
| LP actually out before expiry | 19 | 24 | 43 |
| LP out before expiry and no same-label single in year one | 11 | 17 | 28 |
| Same-label single out before expiry, all AlbumWithPromo | 3 | 1 | 4 |
| Any same-label single in year one | 17 | 10 | 27 |
| Paid session expense on expired plan | 6 | 1 | 7 |

The seven paid plans cost about $27,777 combined. Most expired plans tied up a desk or budget without paying for a session. Do not book the entire reserve as a loss. The earlier report's 54 LPs before close include successful plans too.

**The most useful decision to replay** is in [ResolveRecordedAlbumCampaign](../Systems/CompetitorManager.AlbumReleasePractice.cs). Between signing and expiry, 34 distinct LPs for these expired acts had a master ID but failed the advance commission roll. **33 had positive forecast incremental net** (13 and 20). Nine more decisions failed format or market eligibility. Four advances were approved and four singles appeared. The 33 are candidates for review, not 33 guaranteed singles. Forecasts can be wrong, the booking may still be unfunded at that moment, and a separate side may be better. Exclude SingleBeforeAlbum rows, which represent a different decision.

[DevelopmentBid](../Systems/CompetitorManager.Development.cs) allows an ordinary LP past a single plan. [HasConflictingIntention](../Systems/CompetitorManager.ReleaseProgramme.cs) checks the same format. ReviewSlate closes the matching slot. An LP advance uses the LP date, then AwaitProgrammeDelivery leaves the LP outstanding. A single clock update alone cannot resolve the separate commitment. [LP assembly](../Systems/CompetitorManager.LpAssembly.cs) already knows about controlled singles and shelved recordings. Use these paths in both directions.

1. **Observe first.** At LP track selection, log the other plan's ID, contract sequence, purpose, booking state, paid master, song, deadline and holds. Distinguish a promise to cut a session, a promise to issue a particular side and a general aim to launch the act. Only the last is freely substitutable. Trace approval through [actual issue](../Systems/CompetitorManager.cs), including refusal, failed funding and delayed or cancelled LPs.
2. **Reconcile actual delivery.** For an eligible launch aim, link the actual same-label single ID to the plan once. Record “fulfilled via LP” separately from “own session delivered”. Release unused holds and desk time, return a genuinely unused date to ordinary competition. Keep spent money sunk and preserve the paid alternate on the shelf where rights permit. A mere LP, an approved track or a failed pressing never counts. Avoid marking the outstanding LP delivered.
3. **Then test choice.** Before paying twice, compare the best heard LP side, independent session and deferral using remaining costs, radio suitability, spacing, material uncertainty, promotional room, LP delay and displaced work. Test letting a funded launch request trigger a hearing when the commission roll says no. Retain the format, consent, rights, stock, finance and contribution checks. Use one fixed read per unchanged master. A repeated review must not buy fresh rolls every week.
4. **Test the reverse route separately.** A breaking 45 can justify assembling an LP from controlled cuts. Count new sessions, usable sides, rights and time to shops. Allow the label to pass if the single has exhausted demand. Keep post-LP extraction distinct from a pre-LP advance.

Historical anchor — the [Marvelettes' 1961 LP](https://classic.motown.com/story/the-marvelettes-please-mr-postman/) drew on sessions across the year as the title single climbed. That supports flexible assembly, without establishing a universal LP-to-single conversion rate.

## 2. Quote the rights window before reserving work

I regrouped the [delivery audit](promotion30_memory.py) by recorded term minus intended issue week. These are major and mid-tier single choices intended through week 97, including ordinary roster bookings. The term is observed at the close of the selection week. A missing join has its own category.

| Time left at intended issue | Bookings | Issued | Cancelled for rights or artist unavailable |
|---|---:|---:|---:|
| Past term | 91 | 35 | 48 |
| On term date | 13 | 5 | 7 |
| 1–4 weeks | 63 | 32 | 25 |
| 5–8 weeks | 70 | 45 | 10 |
| More than 8 weeks | 3,231 | 2,032 | 57 |
| Missing term join | 7 | 0 | 7 |

**55/104** at or beyond expiry failed for the combined reason, but **40 issued**. Two issued early relative to the observed term, six on it and 32 later. Only 55 of all 154 such cancellations fall in that headline group. Even a perfectly implemented date veto would miss most cases and suppress good releases. The close cannot establish which rights the planner knew about, whether renewal occurred, or why a particular artist became unavailable.

- [CanProgrammeArtist and slate review](../Systems/CompetitorManager.ReleaseProgramme.cs) check current eligibility, clocks and later contract identity. [LabelMemoryRead](../Systems/CompetitorManager.Development.cs) stops adding retention urgency beyond the term, still allows equality and uses time since **either** format. An LP can quiet a single drought. Capture both clocks, term, option, remaining obligations, sequence and earliest feasible preparation, issue and delayed LP dates **at decision time**. Recheck on delay, payment, advance and delivery.
- [ProcessContractExpirations](../Systems/RosterManager.cs) uses term-only maturity with renewal live evidence, otherwise term or delivery. In these logs expiry rows were term or both. RecordArtistRelease passes both formats to RecordReleased, which increments contractReleases. The planner subtracts that from a singles obligation. Audit a single, LP alone, promo plus LP and reissue before relying on this field. Keep recorded, accepted and issued sides separate from contract-defined delivery. Preserve legacy saves and avoid silently changing the other maturity mode.
- First shadow the alternatives of moving into a feasible earlier opening, waiting for the existing renewal decision, keeping a bounded conditional hold, and passing. Charge displacement, lost preparation and scarce cash. A later test can authorize early negotiation at the actual advance with competing bids and artist refusal. Never read the future renewal result. Test expiry equality against actual tick order.
- Split cancellation telemetry into artist exit, ineligibility, same-label new deal, transfer, lost master control and missing data. Track artist services, authority to issue an existing master, distribution territory and publishing clearance separately. A renewal needs an explicit carry decision for old work. A departed artist cannot cut a new session by virtue of an old master. Do not assume every paid master remains exploitable.

The [Stax Museum's account of Atlantic](https://staxmuseum.org/1957-1968/) connects regional demand, master leasing, distribution access and eventual loss of control over recordings. This is a useful stress case for the existing pickup and transfer systems. A distribute-only deal, a master sale and signing the performer should have different downstream consequences.

## 3. Give younger viable commitments a second pass

In [Choose](../Systems/CompetitorManager.Development.cs), singles admit the oldest eligible signing cohort plus ordinary acts. LPs with a bid admit only the oldest cohort. In the published single replay, removing the age screen changed 259 winners. In 117 the older plan had won. In **142** an ordinary artist had won while a higher-scoring younger plan was excluded.

Keep the first pass, ordinary tie order, funded slot exclusions and due leader. When the winner has no bid, compare all remaining eligible bids against that winner at the same adjusted scores. Switch only on a strict improvement. Never dislodge an older plan that already won. A recut keeps its original age but still needs a fresh funded slot. Leave LP priority unchanged for this arm. Replay the 142 cases and inspect ties before claiming an exact match. Log eligible losses and subsequent issues per artist, including open work. Watch repeated displacement of ordinary winners as in the [priority trial](Promotion30Priority.md).

## 4. Cool the lifetime premium without erasing a career

Hits contribute up to one point, with Top 10s credited again. Removing the whole term moved 1,192/4,089 ordinary single choices. I replayed a narrower intervention using **previous weekly close** state and flops. Every candidate matched and the unmodified replay recovered every winner.

| Three or more recorded flops | Changed 1001 | Changed 2002 | New winners with development bids |
|---|---:|---:|---:|
| Halve hit bonus only in Established state | 1 | 0 | 0 |
| Halve hit bonus across career states | 72 | 84 | 13 |
| Remove hit bonus across career states | 96 | 112 | 15 |

**Use proven hit history to define the group.** [SimulatedArtist](../Data/SimulatedArtist.cs) can already demote Established to Declining after three flops. Among selected acts with positive hit credit and at least three flops, 192 selections were Declining and only two Established. The broader half-weight change mainly reshuffles ordinary acts. It is unlikely to solve debut access by itself.

The lifetime counter increments on no chart or a peak worse than 60 and resets on a Top 40. A 41–60 result can bridge misses. The deal streak treats chart or regional evidence differently. Test the existing counter first, then a literal consecutive completed-singles sequence with a clearly defined reset. Verify overlapping chart runs, old-label outcomes and regional wins. Change only the bonus, leave career transitions, renewal, follow-up protection and momentum intact. Compare comeback rates and profitable regional specialists alongside turnover.

## Where the simulation can gain more depth

These are design hypotheses for separate tests. The first column identifies the existing path to inspect. Each test should explain a label's decision using information it could have had that week.

| Decision and present limitation | Smallest useful experiment | Evidence of improvement or harm |
|---|---|---|
| **Sign or keep watching.** [Daily scouting](../Systems/RosterManager.cs) centres on operating vacancies. Development assigns a desk after signing. A vacant roster place says little about the next available session. | Let a full label spend limited scouting time following a prospect. At offer time quote the next staffed session, likely format, advance and cost of displacing existing work. Allow a rival to sign the act first. | Track offers withheld, poaching, time without a desk, unissued exits and market concentration. Check small labels can still discover acts. |
| **Develop a performer.** Classification uses hard genre and skill cutoffs. Four weeks of waiting alone supplies no specific intervention. Desks have capacity but little individual judgement beyond keyed error. | Give one desk a concrete choice of rehearsal, finding a song, pairing with a producer, or a cheap local test. Use existing staff time and musician availability. Reassess only after fresh evidence. | Record what changed between takes, paid failures, time to first useful session and desk backlogs. Reject free skill growth or an automatic Jazz LP. |
| **Choose sides and cultivate a sound.** [Material search](../Systems/CompetitorManager.MaterialSearch.cs) and [project review](../Systems/CompetitorManager.ProjectJudgement.cs) already compare heard material with an own-session fallback. Development approval compares one master with the act's base quality. | At a fixed meeting compare a small set of controlled masters for the same scarce push. Save who championed each side, writer and producer availability, publishing interest and disagreements. Let local requests or DJ play justify flipping a side where a real alternative exists. | Follow repeat collaborations, repertoire diversity, outside cuts, foregone publishing income and successful reversals. A label sound should be able to fade when people leave. |
| **Use evidence the label could hear.** The strongest live room can qualify from one night. In the prior replay all 27 decisive buzz choices used draw. | Compare a one-night spike with repeat paid attendance, room size, billing and independent reports. Limit visibility by scout, distributor or local contact. Test delayed evidence and allow conflicting reports. | Compare held-out local sales and repeat draw, geographic spread and discovery outside major cities. Avoid counting one audience as venue, orders and momentum three times. |
| **Choose the next territory.** The [promotion baseline](Promotion30Baseline.md) found 345/363 established follow-ups stocked across seven regions at age four. Airplay spread varied. That cohort says little about cash-poor independents. | Price one existing visit against waiting or sending copies. Use dealer reorders, local spins, requests, stock in transit and returns. Expand to an adjacent market or seek a national pickup only when the label can supply it. | Measure incremental receipts after returns, displaced campaigns, stockouts and expansion failures. Separate local R&B, country and pop channels and audit unequal access without assigning innate audience quality by identity. |
| **Value a whole campaign.** PlanProgramme clamps net divided by single production cost to ±1 even for LP comparisons. Promotion and preparation can stop a project after selection. | Log score saturation by format and tier, then compare remaining cash contribution per scarce input, including distributor payment lag, pressing exposure and rival projects. Allow a deliberate low-cost development loss. | Track profitable work crowded out, idle capacity, cash troughs, defaults and owner survival. Keep market ledger net separate from company cash and expenses. |
| **Learn from failure and renew.** Current renewal already reads career, live evidence and deal economics. A weak test and a well-supported failure can still look similar. | Present the renewal meeting with delivered opportunities, delayed releases, market coverage, promotion actually received and regional margin. Compare a priced short extension with release or rival offer. Let repeated broken commitments affect artist willingness. | Split exits after no session, no exposure, regional success and broad rejection. Check recoupment, next-label outcomes and whether incumbents hoard talent. |
| **Let independents bargain and specialize.** The first-session experiment covers majors and mid-tier firms. The profile already supports national pickups, distressed sales and distribution advances. | Follow one regional hit through self-financed repressing, licensing, a distribution advance or sale. Compare offered cash today with delayed uncertain receipts and surrendered rights. Permit buyers to pass under their own capacity constraints. | Follow master control, balances, artist movement, catalogue income and seller's next session. Check whether successful local firms can stay independent as well as sell. |

For an additional period comparison see [first-signing research](FirstSigningResearch.md), especially RCA's intake changes. Treat historical cases as evidence that a choice existed. Do not calibrate a population percentage from a successful label's memoir or a hit discography.

## Implementation and verification order

1. Freeze the current profile and reproduce the controls. Add read-only linked events keyed by seed, label, artist, deal sequence, plan, slot, project, master and issue. Keep signed tier and current tier. Record perceived alternatives, blockers, payments, deadlines and final disposition. Compare RNG witnesses and saves against control.
2. Run parallel-only versus development, then actual alternate-delivery accounting versus live. Separate a reporting correction from freeing capacity and from changing commission behaviour. Next test rights scheduling alone, then their interaction. Replay age and streak changes independently before live trials.
3. Add fixtures for expiry minus one, equality and plus one, a delayed paid master, same-label renewal, transfer, band dissolution, rejected promo, promo issued then LP cancelled, recut, two open singles, desk loss and checkpoint in each outstanding state. Assert one issue per record, one payment per charge, no leaked reserves, no duplicate obligation credit and no clock reset for an unissued side.
4. Keep existing staff, money, retail, demand and player logic fixed. Report by seed, tier, genre, region and signing cohort. Pair the opening roster. For changing signing cohorts include counts and exits. Track 13/26/52-week access, distinct singles, LPs, first follow-up, displaced acts, paid shelves, desk-weeks, cash and returns. Include unsuccessful and censored projects. Drop a change that merely relabels failure or shifts it to another cohort.
5. After these two diagnostic seeds, use fresh paired seeds and longer windows through the late 1960s. Inspect distributions of singles per LP, regional-to-national paths, time between hits, catalogue dependence and firm births, exits and concentration. Investigate identical behaviour across labels as seriously as runaway success. Do not tune to a particular company's chart share.

### Reproducing the additional calculations

Use [the memory report's run commands](Promotion30Memory.md#reproduction) with unused tags. The separate comparison is `./SimTools/RunPromotion30.ps1 -RunTag <fresh-tag> -Arm parallel`. All additional counts here use the existing files in SimLogs. No new world was simulated.

- **Rights** — group p30g-live-delivery.csv by expires minus intended, retaining blanks. Join Issued rows in each seed's p30-slate on label, artist and slot for actual dates. The [scorer](promotion30_memory.py) restricts the intended date and uses the same key.
- **Projects** — filter p30g-live-plans.csv to Major, ImmediateSingle or DevelopingPerformer, lastAction window-expired. Join the first window-expired week from p30-development by seed, label and artist. The [access fields](promotion30_expiry.py) single and lp are elapsed weeks. Add signed before comparing with expiry. Filter album-practice and single-launch-quality to the same artist and label from signed inclusive to expiry exclusive. Count unique albumId within seed for no-advance-commission. Use incrementalNet greater than zero. Do not count every practice row as an issue.
- **Meeting replay** — per seed, increment p30-roster.week by one and left join state and flops to p30-memory singles by week, label, artist. In [decisions](promotion30_memory.py), preserve allowed and rank order. Maximize total minus half of hits where flops ≥ 3, otherwise total. Repeat with the state restriction and with full subtraction. Compare artist with selected and count replacement bids where wait ≥ 0. These are fixed meetings with prior-close information. A changed winner would change later meetings in a live world.
