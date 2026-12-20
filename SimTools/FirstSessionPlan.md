# From the signing meeting to a first session

Design for a separate experiment. None of this changes the debut-clock arm.

## The decision at the table

Before offering an advance, the A&R desk should be able to answer three questions. What did we hear? Who is taking it into the studio? Which piece of work will move to make room?

The plan is internal. A **funded session** is an explicit promise with a deadline, a protected production budget and a particular place on the calendar. A **release** still depends on the master, launch economics, rights, pressing and promotion. A label can keep the promise and shelve the record. An unkept promise belongs on the label's record with the artist. It should never count as a flop for the artist.

This distinction follows the [period evidence](FirstSigningResearch.md). The deadlines below are game experiments. There is no historical target percentage for the share of signings that must debut.

| Why sign? | Evidence available at the meeting | Next decision |
|---|---|---|
| Test a particular song | Heard a recordable song, recent live demand or credible local response | Put the song in the first suitable single session. Reconsider urgency if the local response fades. |
| Develop a performer | Promising audition, material still weak | Assign a repertoire search and a dated review. Offer a guaranteed session only if the act has a viable fallback and a bookable date. |
| Build an LP | Repertoire depth, audience and expected LP receipts justify the cost | Reserve real album work. Track any advance single under the same project. Avoid a compulsory preliminary single. |
| Acquire a finished record | A master and evidence from the seller | Use the existing master acquisition and distribution decision. Buying a tape cannot fulfill a new recording promise. |

Start with the existing ArtistRepertoire department as the responsible desk, or the founder at a small firm. Retain a named scout or producer when the game actually supplies one. Use the company's existing staffing effects on capacity. Adding a second employee multiplier or assigning an automatic junior-producer penalty would double-count or invent constraints. An individual producer could later influence what the desk hears, the act's confidence in an offer and the material it finds.

## What the existing calendar can support

The [calendar analysis](first_session_capacity.py) gives each baseline mid-tier first signing in weeks 1–80 one turn, in signing order with artist ID as the tie breaker. Use each original single slot once, within the same label. The hypothetical session is one week before the original issue date, at least one week after signing, and the slot must have been planned with at least two weeks of lead. Prefer the act's own slot within that window. The two calendars are independent replays.

| Session deadline | Slots planned in signing week or later | Also allow earlier plans | Of the latter, original winner was the signing |
|---|---:|---:|---:|
| 8 elapsed weeks | 71 + 70 = 141 of 240 | 107 + 103 = 210 of 240 | 17 |
| 13 elapsed weeks | 98 + 98 = 196 of 240 | 114 + 113 = 227 of 240 | 38 |

This is a pressure test, not a prediction of sessions kept. It can see future plans, includes work a live desk would have to protect, treats same-week plans as available, and does not re-run cash or song decisions. It omits unfilled draws and alternative LP work. Across the two seeds 193 of the 210 eight-week matches would change the original winner. The exercise is deliberately demanding because it gives every signing a single session.

After freezing the matches, look up the actual issue and chart history of each affected slot. Of the 193 changed assignments, 171 dates produced a single for another act in the baseline, including 27 Top 40 titles (12 and 15 by seed). Those records might move to another date or get replaced by equally good projects. They are examples of work at risk, not a forecast of 27 lost hits. That distinction is why a live test needs to follow both artists.

**What could the desk see that Friday?** A separate conservative check sees 230 of 240 signings with at least one original slot dated two to nine weeks ahead and already planned by the signing close. Exclude dates with any subsequent action through that close, any material search (even a declined search), and any other winner with a career hit or missing roster evidence. Assign each surviving date once in signing order. Only 33 and 27 signings match, all by replacing someone else. These 60 are candidates for review, not 60 affordable offers. This narrower calculation cannot see unfilled slots, new draws after the close, or all within-week conflicts. Its lifetime hit exclusion is intentionally stricter than protecting due follow-ups. It screens untouched assignments only. A compatible session already underway for the newcomer should be handled separately.

The main reason short deadlines are costly is structural. [PlanProgramme](../Systems/CompetitorManager.ReleaseProgramme.cs) normally fills an eight-week horizon. A new plan made today ordinarily records seven weeks from now. A firm without a draw this week or next will often need to move work already on the books to promise eight weeks. At mid-tier labels the planned slots themselves are the work budget. The preparation and issue passes do not ration a second time. Appending a new slate item for every signing would create free capacity.

**Recommendation.** Give every first signing a plan. Offer the existing player-length 56-day guarantee selectively, only when the label can identify both cash and work. Where that fails, give the act an internal review date and explicitly record why there was no guarantee. Compare a 13-week internal planning window separately. Avoid silently extending a contractual deadline.

## How one deal would work

Suppose a mid-tier label signs a group in week 20. The scout heard a promising song at a club. The desk finds a week-26 single slot with an unstarted project, no commissioned song and no protected follow-up. The incumbent's projected value is lower than the group's using the same imperfect evidence. The desk proposes recording in week 25. An advance of $1,000 and a $2,000 session quote need $3,000 of headroom above existing reserves. Only the advance leaves cash at signing.

The song is ready in week 25. At an illustrative actual cost of $2,030 the firm must find another $30 before booking. Once it pays, it consumes that work once, records the master, and closes the promise. If the launch budget is unavailable in week 26, the master waits. The label may still decline the record on review. The artist received a session, the former slot holder lost an opportunity, and the company still spent $2,030. There is no automatic pressing or campaign. A recut needs another real slot and another payment.

The example uses the [mid-tier base price](../Data/AILabel.cs). Observed median production on issued standalone NewSigning singles was $2,003.78 in each baseline seed (294 and 425 records). Those records are a price check, not evidence that every planned session is profitable.

## Booking and accounting rules

1. **Quote without mutation.** At [daily nomination](../Systems/RosterManager.cs) use the artist and material as perceived today. Estimate the session using the normal seasonal production cost. Show the pending deal, including the advance, against the signing reserve and the programme reserve separately. Both tests must pass. They overlap, so do not sum the two reserves. No offer reserves cash or a date until accepted.
2. **Identify work.** Prefer an existing compatible project for that act. Otherwise use an unassigned dated draw already in the budget or compare with a movable ordinary project using the same expected contribution, material read, urgency and uncertainty for both acts. Prefer the least valuable displaced project that can meet the deadline. Break ties by date and stable slot ID. No future chart result, hidden realized quality or extra random draw enters the bid. Log the runner-up even when the ordinary winner holds.
3. **Protect prior work.** Exclude paid masters, sessions in preparation, purchased or commissioned songs, delivery projects, financed or due hit follow-ups, active commitments, and work with a conflicting rights or artist clock. Recheck the reverse direction in [breakout planning](../Systems/CompetitorManager.BreakoutPlanning.cs) so a later hit cannot quietly take a promised date. A swap must preserve the original slot ID, format, intended week and expiry. Clear artist-specific review data, refresh the artist index, and send the displaced act back to ordinary consideration with its real wait intact.
4. **Commit atomically.** At offer acceptance recheck ownership, availability, affordability and the slot. A rival offer or a lost collision must leave no hold. If a guaranteed offer no longer fits, renegotiate or withdraw before signing. Never downgrade an accepted promise in place. An unsigned prospect cannot have a production expense. Record the advance once, then one hold on the winning slate item. Include it in [ProgrammeCashReserved](../Systems/CompetitorManager.ReleaseProgramme.cs) and exclude that same hold when repricing its own work.
5. **Separate studio funding from launch funding.** Today ReserveSlate requires positive marketing, and PrepareSlateMasterCore tests release profit before a master exists. A priority bump alone can therefore fail a funded session. For guaranteed work, use the normal [material review](../Systems/CompetitorManager.ProjectJudgement.cs), repertoire rights and available songs. Evaluate the risk before promising. Allow a paid session without a campaign only on this path. If the preferred song falls through, try the agreed viable alternative. Never invent a song or use a pending delivery early.
6. **Pay exactly once.** Requote before booking. A hold is not an expense. On a successful session use the existing production charge, weekly counters, material consumption and prepared master. Replace the hold with paid production and preserve it through postponement, sale or shelving. No refund for a disappointing result. Issue inherits the paid cost once, and its approval compares expected future receipts against remaining avoidable costs. Report all-in profitability separately. Requotes, cancellation and the generic rescheduler must not silently release a live promise's hold.
7. **Resolve explicitly.** Match the [player promise](../Systems/PlayerDesk.ContractCommitments.cs) at the booked-and-paid milestone. Count actual master completion separately if those events ever split. Resolve fulfilled, missed or excused with a date and reason. A failed label funding decision is a miss. An act's documented refusal or loss of rights can end the obligation explicitly. A missed date remains a miss even after late work. A breakup, transfer or term expiry closes the old obligation exactly once. No automatic transfer to another owner. Keep the player renewal remedy and AI bargaining changes outside the scheduling test.

## Persistence and the next experiments

Save the label, artist, stable deal ID, signing day, purpose and evidence, responsible desk, promised terms, quoted and held amounts, slot, displaced assignment, next review, deadline, master, paid cost, outcome and reason. A same-label renewal can retain contract sequence. Use a durable deal ID, or include the term's net start and an ordinal in a new key. Keep separate histories for paid sessions, accepted sides, single issues, LP issues and actual promotion. A rejected master cannot reset the issue clock or satisfy a singles-release count.

| Arm | Change | What would settle the question? |
|---|---|---|
| Observe | Log both formats, proposed plans, binding constraints and incumbents. Preserve the current offer and calendar. | Identical RNG witnesses, releases and finances. Confirm how many slots are actually movable. |
| Scheduling only | After normal signing, offer first single work at the next real draw for eligible mid-tier prospects. Keep all ordinary funding gates. | Does access improve before any special underwriting? Who loses work? |
| Funded session | Use the same assignment rule, signings and eligibility policy. Protect feasible production funds and separate launch approval. | Do more acts get paid sessions and releasable masters? Measure sunk cost, missed dates and displacement. |
| Intake and negotiation | Let a feasible guarantee influence the offer and artist's choice. Defer or pass on an unaffordable deal. | Count first releases per prospect as well as per signed act. Check vacancy spells and rival wins. |

Use the same chosen clock policy in every comparison. Report by seed and tier, follow for 8, 13, 26 and 52 weeks and retain early departures. Include the displaced artist's next session and issue, hit follow-up gaps, total work, LP substitution, cash defaults, label net and production write-offs. Before a long run, test simultaneous offers for one date, last-day payment, material failure, loaded overdue obligations, a protected breakout, cancellation after payment and save/resume on each side of a booking. Never use a retrospective calendar match as a live decision.

To reproduce the calendar comparison after generating the [access files](Promotion30Expiry.md), run
`python SimTools/first_session_capacity.py --arm p30a-meeting`. The CSV in SimLogs identifies each signing, slot, original winner and issued record. The same command accepts the debut arm after scoring it.
