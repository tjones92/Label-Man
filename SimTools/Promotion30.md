# Promotion 30 — AI label promotion and artist development

**Final design directive · read-only audit implemented.** Each week, decide
which record needs the next visit, which needs copies, and which can sell
without help. At the next roster review, ask what opportunity the label
actually gave the artist. Judge the policy by additional contribution and
sustainable careers under competition. Never target a chart position in code.

Keep the #30 retail plateau, 12-week major single gap and existing buyer
response. Leave Circle resilience, familiar trial and automatic climber
renewal off. Preserve the frozen benchmark below. All changes start as
independent opt-in experiments for AI singles. Keep player decisions, LP
rules and the shared station and retail constraints intact.

**First delivery** is a replayable, read-only meeting and artist opportunity
history. The first live allocation test moves one existing visit. Do not
bundle a change to demand, supply timing, contract policy or total staffing
with that test.

See [the read-only meeting report](Promotion30Baseline.md) for the
implementation, comparison, limitations and reproduction instructions.
The [six-week follow-up trace](Promotion30Six.md) separates first station placements,
repeat play and ordinary purchases under live memory.
The [local-age replay](Promotion30LocalAge.md) holds station meetings fixed.
The [commercial appeal study](Promotion30Appeal.md) independently tests how
much buyer response should be shared across audience groups.
The [radio targeting, standing, and ear study](Promotion30RadioPipeline.md)
documents the `-ComboA` experimental preset (`recent`, `volume-sqrt`,
`EarTaste`, `DjGenreAffinity`, `EarCarry`) and three-seed 105-week confirmation.

## What the label decides

At close of week T, seal one dated snapshot for all labels after the week's
chart, dealer activity and settlement are available. Include only reports
received by that close. Plan before discretionary spending for T+1. Honour
existing launch commitments and revalidate ownership and cash at execution.
New information can first affect the next meeting. Keep chart week,
programme week and actual service date explicit. Never let iteration order
give a label advance knowledge of a rival's decisions.

1. **Review every active single**, including routine issues, expired bookings,
   previously shelved sides and acquired masters. Include upcoming holds
   and other uses of the same staff and money. Screen first for stock,
   distributor access and format compatibility. A silent territory with no
   stock tells little about demand.
2. **Choose the bottleneck.** If an automatic reorder will arrive in time,
   wait. If reorders are going unfilled, compare replenishment with the
   sales likely lost before delivery. If stocked dealers sell and radio has
   barely sampled the record, try a visit. If both are strong, consider a
   neighbouring market or leave the record alone. Heavy play with weak
   sales warrants a pause only after adequate stocked exposure.
3. **Compare the whole slate.** Price each proposal against doing nothing
   beyond work already booked. Include the work displaced, even if it is
   another single by the same artist. Keep a small capped discovery budget
   inside existing resources. A first test buys information. Repeating it
   requires new evidence. Set a review date for every deferral.
4. **Execute once.** Replace the overlapping discretionary tranche or cut
   decision in the treatment. Never run both buyers for the same work.
   Route a visit into station consideration and a stock request through
   distribution. A refusal consumes only costs already incurred. Update
   the artist history when outcomes arrive, including failed attempts.

For example, a veteran's fourth week has broad rotation and ample stock.
A routine debut has two dealers reordering in one territory, empty shelves
there and no neighbouring adds. Check the incoming shipment first. With
copies due and the home stations still playing it, a rep can try one stocked
neighbour. With no shipment, solve supply first or pass. Record what the
veteran lost and whether either title sold more. Neither act earns a bonus.

## Mechanical corrections to test separately

### End paid work without erasing earned attention

[ProgrammePushFactor](../Systems/CompetitorManager.ReleaseProgramme.cs)
returns the booked share while active, zero after expiry and one for an
absent booking. [UpdateLabelPush](../Systems/ChartSimulator.cs) multiplies
this by the record campaign factor and age curve. Zero removes this push
input. Existing rotation, familiarity and accumulated heat have their own
dynamics. Simply restoring one could reward expiry on a partial booking
and resurrect old tranche lifts.

* For the expiry-only diagnostic, fade the last active share to zero over
  two further weeks (half, then zero). Freeze the pre-expiry intensity for
  this residual only. A new booking replaces the residual. Keep unbooked
  treatment and all other rules fixed. Report added push as well as cost.
* For the production candidate, distinguish ordinary service available to
  comparable routine and expired issues from incremental paid work.
  Calibrate ordinary service from actual routine activity by footprint,
  accounting for its staff cost. Apply paid lifts only to funded intervals.
  Require no upward jump at expiry with other inputs held fixed. Preserve
  earned station response. If ordinary service cannot be costed, use no
  additional visit and let existing station persistence carry the title.
* [ProcessRecordCampaigns](../Systems/CompetitorManager.cs) marks a cut
  with negative tranches and subsequently skips it. Make a pause reversible
  on a fresh unsolicited add, verified reorder or new distribution access.
  Preserve spend and tranche history. Never refresh limits by pausing,
  transferring or repeatedly reopening. Log booked weeks lost to late
  top-ups and any capacity actually released.

### Give a new territory a first hearing

Keep global release age for charts, demand ramp, retirement and national
momentum. Record the first delivered service or confirmed independent play
per side and region, whichever occurs first. Use elapsed calendar weeks
since that event for the local pitch taper only. No reset on a pause,
withdrawal, ownership change or renewed booking. Unknown opening histories
fall back to global age until reliable evidence exists.

National push feeds both radio and the early release ramp. Apply the
regional adjustment at the local station consideration step in the
[chart and radio pipeline](../Systems/ChartManager.cs). Replace the
corresponding paid radio influence there. Do not add a second national
push or reset listener fatigue. Test a week-six first visit against a
week-six repeat visit. Untargeted regions must have identical immediate
inputs. Later spillover needs an observable event.

### Work through existing supply and accounts

[RestockHotRecords](../Systems/ChartManager.cs) already reacts to local
conditions, backorders and internal demand. Show the label actual dealer
requests, fills, dated shipments, observed stockouts and sold copies.
Keep raw simulated demand and unmet buyer counts private. Distinguish a
dealer reorder from an algorithmic transfer or a distributor loading stock.
Treat stockout weeks as incomplete sales observations.

Use [PhysicalPressingInventory](../Systems/PhysicalPressingInventory.cs)
for the optional one-week plant delay and [AwayRestockLag](../Systems/AwayRestockLag.cs)
for eligible small-label routes. Test each alone before combining. Record
order, plant receipt, dispatch and first sellable week. Verify the actual
sales phase relative to delivery. Only press a shortfall after on-hand
and incoming units. No duplicate shipment while the same order is in
transit. Never create a second stock ledger or retroactively fill lost sales.

Use existing wholesale receivables, returns reserves, distribution terms
and plant bills where enabled. Report when the obligation arose, when
cash moved and who bears the loss. Reserve committed funds once. Do not
deduct a pressing cost or expected return already in unit margin twice.
Defer additional consignment terms, free copies and fixed return lags
until observed cash and write-off patterns justify them.

## Artist decisions that can distort the promotion result

### Correct renewal eligibility in its own change

[CareerState](../Data/SimulatedArtist.cs) lists Declining, Dropped,
Disbanded and Retired after Superstar. The first comparison in
[ShouldResignArtist](../Systems/RosterManager.cs) therefore accepts
Declining before its explicit refusal. In the two archived #30
`contract-expiry.csv.gz` files, filter to Declining and exclude bidder
outcomes. On seeds 1001 and 2002 the incumbent wanted 36/36 and 33/33,
renewed 31 and 30, and lacked funds for five and three. Of 25 with zero
logged contract Top 40s, 20 renewed. These are decisions, not distinct
artists. The logs cannot show how many would qualify under another rule.

Use explicit Star and Superstar membership, reject terminal or inactive
acts first and preserve the separate earned retention and affordability
checks. Test every state with and without earned protection. Audit the
same ordinal shortcut in [AILabel.GetMinimumReleaseCooldown](../Data/AILabel.cs)
on the legacy path separately. The active release programme has its own
spacing clock. Keep this correction isolated from promotion comparisons.

### Separate probation, contract terms and lifetime standing

The current contract hit and breakout counters in SimulatedArtist are
updated during pending evaluation. [HitActCadence.ShouldRenew](../Systems/HitActCadence.cs)
reads the hit counter. Same-label renewal resets release count and starts
a new net calculation, while [a new signing](../Systems/ArtistManager.cs)
also advances contract sequence and clears evaluation counters. A probation
hit can thus persist into later terms and a later hit can go uncounted by
this gate. Logged zero does not establish a hitless term.

Give each signed or renewed term a stable identifier. Keep probation
history separate. Attribute eligible releases and subsequent chart credit
once to their originating term, even after transfer. Maintain current
artist demand separately from ownership of the master and its receipts.
Test a hit after probation, two successive renewals, a former label's late
hit and a master sale while the artist stays. Preserve lifetime recognition.
Never let an old hit automatically satisfy a new obligation.

### Review the opportunity before penalizing the act

SimulatedArtist.CompleteChartRun increments lifetime flops for an uncharted
or worse-than-60 finish even with a regional breakout. A #41–60 finish
does not clear that streak. A Top 40 clears it. Probation can recognize
regional success. Career transitions and [ShouldDropArtist](../Data/AILabel.cs)
can still act on lifetime results. Repeated reviews can also reroll the
same run of misses. The final loyalty check in that method changes no
outcome. Review both career transitions and roster decisions together.

For each act, trace signing → eligible slate weeks → consideration →
material and session → issue or postponement → actual service and stocked
weeks → local response → contribution → option or departure. Include
acts never issued. Record who blocked a step and whether the label
fulfilled its commitments. Use the existing slate, material judgement
and scouting perceptions. Never import true talent or quality into the
meeting from audit fields.

* Preserve national results for history. For personnel decisions distinguish
  insufficient opportunity, a tested miss, a viable regional business and
  a wider breakthrough. Estimate adequate exposure from comparable stocked
  campaigns by territory and format. Freeze the definition before testing.
  A lack of reports stays unknown. A profitable local act can justify
  another local release without a national push.
* Review one outcome once per term and evidence revision. A monthly pass
  with unchanged evidence cannot reroll a firing. Financial distress,
  expiry and genuine new results remain separate decisions. Test an old
  miss completing after a newer hit. Resolve streaks in release order
  using known outcomes and keep unresolved titles visible.
* At slate planning compare a follow-up with continuing the current side.
  Account for overlapping audiences, scarce visits, usable material,
  contractual dates and other acts waiting. Reserve a feasible test or
  log the next review and displacement. Avoid indefinite shelving by
  reviewing unmet obligations at the last feasible preparation date.
  Allow a pass or nonrenewal when no viable plan exists. Attribute an
  unworked deal ending to opportunity or finance as appropriate.

## How labels can differ

Start with existing footprint, staff, distributor access, cash, scouting
accuracy and release commitments. Translate existing marketing work into a
finite calendar of visits before allowing reassignment. If there is no
observed visit ledger, define a common reference schedule for both arms,
verify parity against the original control and report the difference.
Monthly launch slots alone cannot establish equal weekly field effort.

After the core test, compare salaried coverage with short hired assignments.
Charge existing payroll once and charge contracted work only when booked.
Both compete for limited local availability and travel time. Test modest,
persistent differences in appetite for discovery, preference for reorders
versus adds and patience with established acts. Let finances and results
constrain them. Do not assign fixed success rates or permanent tier scripts.

Run the following later experiments individually, in order.

1. **Field reports.** Dated, incomplete reports with stable source-specific
   error. Reconcile them against subsequent fills and returns. Keep actual
   settlement exact. Use keyed draws independent of simulation RNG.
2. **Credibility.** Build on existing station rapport. Update confidence in
   a promoter's claims only after a verifiable prediction and adequate
   supply. Bound and decay it. Affects willingness to listen only.
3. **Trade and crossover.** Let lagged, published local results reach
   connected reporters and compatible formats. Count each source once.
   A specialist success can earn a pop audition. Measure incremental
   auditions beyond existing local sales, requests and national exposure.
4. **Flip sides.** Defer until two playable masters share a physical issue,
   inventory, accounting and contract delivery. Historical paired-title
   sensitivity alone supplies no playable B-side. Require independent
   play before switching service. Track both titles and one sale per copy.

## Meeting specification and acceptance tests

A period precedent for the distinction between local development and
national attention is Atlantic's sustained work in the South described in
[Billboard Music Week, December 18, 1961](https://www.worldradiohistory.com/Archive-All-Music/Billboard/60s/1961/Billboard%201961-12-18.pdf#page=7).
[Billboard, January 12, 1963](https://www.worldradiohistory.com/Archive-All-Music/Billboard/60s/1963/Billboard%201963-01-12.pdf#page=6)
describes coordinated bursts in selected markets involving distributors,
retailers and radio. A [June 20, 1964 field account](https://www.worldradiohistory.com/Archive-All-Music/Billboard/60s/1964/Billboard%201964-06-20i.pdf#page=25)
describes promoters reporting playlist decisions and circulating local
charts. These examples motivate the actions. They do not calibrate
week counts, budgets, or the effect of an individual call.

### Decisions and costs

At the weekly close, freeze the information a label could have received
from its field staff and distributors. Track it by title and region.
Use the preceding two reports for trends. Missing reports stay unknown.
Never give the AI access to latent taste draws, future charts, exact
unobserved buyer pools or rival internal budgets.

| Evidence available this week | Action to consider | What is paid for | What to check next |
|---|---|---|---|
| A compatible market has little play but dealers report early sales | Service a small set of suitable stations | Rep time, samples and travel | Auditions and actual adds |
| A few stations play the side, local stores reorder and stock is thin | Repress or replenish first | Pressing, shipping and distributor credit | Filled orders and returns |
| Airplay is growing and local buyers respond, but nearby markets have yet to try it | Take local reports to another distributor and similar stations | A regional visit and a small initial shipment | New markets trying the record and selling through |
| Orders continue after the release rush while stations are considering withdrawal | Defend the markets at risk | Follow-up calls and dealer support | Rotation retained and further reorders |
| Heavy play yields weak reorders with adequate stock | Release the team for another record | No new spend | Reopen if independent evidence appears |

Use last week's act and format history as a prior on likely response.
A proven act might earn an earlier hearing. A newcomer with convincing
local sales can displace it. Decay confidence in the prior as field
reports arrive. Neither artist class nor a national rank guarantees spend.

For each possible action estimate units with and without that work.
Use comparable past campaigns to forecast baseline sales. Estimate the
lift from randomized comparisons once available. Until then use explicit
conservative assumptions and report sensitivity to zero lift. Limit expected
sales by distribution and available stock. Multiply the difference by
net receipts per copy after royalties and variable costs. Deduct the
cost of the action and expected returns. Use conservative pooled priors
for sparse label histories. Keep a small, explicit discovery allowance
for uncertain first tests and log which decisions use it.

Compare positive proposals for all active sides and upcoming releases
together. Protect already committed dates and reserves. Allocate scarce
rep time and four-week campaign capacity separately. For a visit compare
expected incremental contribution per constrained visit. For stock-only
work compare net contribution per dollar committed. Compare feasible
bundles sharing cash on total incremental contribution over the same
four-week window, allowing for later returns. Reject double claims on
the same sales. Break ties by stable label, issue, region and action IDs.
Recheck each overlapping week after every choice.
Charge and book only the accepted work. An expiring campaign frees future
capacity. A second payment must buy a specific new service or interval.
Preserve history, ownership and outstanding commitments through save/load.
On transfer, follow TransferProgrammeCampaign. The buyer inherits no rep
time or paid lift. Settle the seller's obligations once and reprice any
new work against the buyer's capacity.

Deliver a pitch to an eligible station through the existing audition
and playlist process. A station can decline. A distributor can refuse
a shipment and stores can return stock. Do not award sales, chart
points, instant regional awareness or permanent radio heat for payment.
LocalPromotion already moves some regional demand. Track that separately
to avoid paying twice for the same regional effect.

### Verification and rollout

Start with a read-only weekly list of proposals before changing the AI.
Log the observed evidence, expected incremental units and margin, cash
and staff required, the winning alternative, the reason for a pass,
and the response one, two and four weeks later. Present a missed chance
to the player as a concrete tradeoff, for example a distributor asking
for a repress while both field reps are committed to another launch.

Key rows by run, label, artist, term, issue, side, territory, decision week
and alternative. Keep the report source and observation date. Join later
responses within that world only. Leave censored outcomes blank. Include
zero-spend passes and the counterfactual use of every displaced resource.

| Order | Comparison | Decision it answers |
|---|---|---|
| 0 | Frozen #30 vs logging only | Identical seeded outcomes, balances, random stream and save/resume results? |
| 1 | Separate expiry-only, local-age-only and restock-only arms vs unchanged policy | Which constraints bind before any new allocator? For local age, use the same reference visits in both arms. |
| 2 | One treated label vs its own control run with all rivals unchanged in policy | Does moving one marginal visit from a saturated market to a compatible, stocked, untried one pay after displacement? Rotate treated labels across tiers and footprints. |
| 3 | All labels using that same rule vs reference schedule | Does the gain survive competition for playlists, stores and staff? |
| 4 | Selected mechanics alone vs those mechanics plus the meeting | What does better allocation add once mechanical constraints change? |
| 5 | Renewal eligibility, term attribution and opportunity review each alone, then with the selected promotion policy | Which changes affect retention, follow-ups and label solvency? |

For stages 2–3 keep launch treatment, available visits, cash envelope,
restock rules and reporting fixed. Randomly hold back a keyed subset
of eligible moves within comparable label and market groups. Controls
retain the original visit. Assign before outcomes, keep a decision pair
together and count rejected pitches. Track both markets and the entire
label. Use independent seed-level comparisons for world effects. Report
spillovers onto rivals and changes in industry spend per additional sale.

**Acceptance.** Require deterministic replay, no hidden inputs, no
overbooking, reconciled inventory and cash, and no duplicate credit on
transfer or resume. Test partial and zero bookings, late cuts, a stockout
with an inbound shipment, a refused pitch and a follow-up competing with
its predecessor. Logging must leave the control unchanged.

Before confirmation runs, freeze assumptions and tolerances against
control variability. Extend beyond the two screening seeds and follow
multiple contract terms. Promote an allocation rule only if incremental
net contribution after displacement is reliably positive across held-out
worlds and the all-label test stays within those guardrails. Report
uncertainty by seed and tier. If inconclusive, keep the control.

Report first releases and first hits per signing, time eligible without
an issue, stocked tests per act, renewals and exits by reason, hit two to
three within 26 weeks, six-hit acts, #11–40 peaks and duration, Top 10
concentration, return losses, stockouts and cash failures. Show regional
and specialist acts separately. Keep the title benchmark and paired-side
sensitivity distinct. A better chart mix alone cannot pass the test.

## Benchmark evidence — where the control loses hits

Keep the #30 retail setting. The first decision worth improving comes before
a record is climbing from #60 to #41. Take the second-year Hot 100 debuts
from [the career audit](Career30.md) with two or more prior Top 40s and
watch their first 13 weeks. A climb needs a better position than the
preceding chart, consecutive chart weeks, and no earlier Top 40. Count a
climb through week 12 so there is at least one week to cross.

| Outcome | History weeks 1–105 | History weeks 106–210 | #30 pooled |
|---|---:|---:|---:|
| Multi-hit debuts | 192 | 188 | 275 |
| Climb to #41–60 before a hit | 105 (55%) | 121 (64%) | 107 (39%) |
| Top 40 among these climbers | 75/105 | 94/121 | 75/107 |
| Missed Top 40 without that climb | 63 | 56 | 157 |
| #11–40 peaks | 66 | 72 | 45 |
| Mean weeks inside Top 40 for those peaks | 4.18 | 5.13 | 4.91 |
| At least four weeks inside | 42/66 | 58/72 | 31/45 |

Only 32 of 189 simulated misses showed this signal in time. Even converting
every one to a middle hit without displacing anything would yield 77/275
(28%), below the historical 34–38%. The actual rule has a smaller window
because it also requires a lapsed booking, a free tranche and funds. A
record may also jump directly into the Top 40. The two historical periods
reset prior counts separately. The simulation includes opening inventory.
These are chart titles, with likely paired sides examined in the career audit.

## How support works today

1. PromotionCapacity routes selected major releases to a full launch or
   routine issue. The launch can change exposure, stock and marketing.
   There is no corresponding weekly staff competition for those plug slots.
2. LabelReleaseProgramme reserves campaign capacity in four-week blocks.
   A booked record's ProgrammePushFactor goes to zero on expiry. Unbooked
   records use a factor of one. A chart momentum floor cannot overcome
   zero because the factors multiply.
3. ProcessRecordCampaigns runs after releases. An eligible non-falling Top
   40 title can buy up to two extra tranches during ages 2–12, subject to
   the programme, cash and reserve checks. The existing tranche increases
   spend and intensity without extending the original end date. A record
   that has yet to chart can be cut from age six.
4. ChartSimulator.UpdateLabelPush also tapers the age factor from .9 at
   ages 2–3 to .6 at 4–5, .3 at 6–7 and .1 thereafter, subject to Top 20
   and momentum floors. Release ramp reaches full weight at age six.
   The direct commercial-fit push coefficient is zero in these runs.
   A late renewal mostly works through radio heat. StationNetwork uses
   heat alongside local sales, playlist fit, judgement, relationships,
   requests and fatigue. Money cannot guarantee an add.
5. LocalRadioConsumptionProbe uses the previous reporter panel for
   contact and accumulated listening for familiarity. The recorded
   listenerPanel is the reach- and spin-weighted reporter measure under
   these flags. It is neither a count of spins nor all listener exposure.

## What a promoter could see earlier

For this section use all simulated launches in weeks 2–79 with at least
two earlier Top 40s at launch, including uncharted titles. Follow them
for 26 weeks. Use only information available at each decision date.

**Breadth of play.** Define moderate national appeal as a logged song,
performance and record draw in [−0.5, +0.5]. This is an analysis stratum,
never an AI input. Of 161 such releases, 154 had yet to hit through week
five. Of those, 107 had reporter play in fewer than four of seven regions
in the week-six demand snapshot. None subsequently hit. Eight of 47
with wider play did. Only two of the 154 went from four or more regions
at age four to fewer than four at six. Most narrow records had never
spread. Median quality was .710 versus .768, so selection and demand
feedback prevent interpreting this as the causal effect of airplay.

**What to review.** At the end of age four, test whether at least three
regions have stock at the start of the week, prior reporter play, and
growing non-priority sales versus the preceding week. Use non-priority
sales here as a proxy for repeatable demand. They still include regular
fans. A production AI should use dealer reorders and local reports.
Compare this signal with a strict chart climb at the same date for the
363 releases still outside their first Top 40.

| At age four | Titles | Later Top 40 | Of which #11–40 | Peaked #41–60 |
|---|---:|---:|---:|---:|
| Both signals | 29 | 19 | 11 | 10 |
| Chart climb only | 28 | 8 | 6 | 20 |
| Regional signal only | 46 | 12 | 6 | 10 |
| Neither | 260 | 10 | 9 | 3 |

The regional signal flags 18/38 and 13/37 eventual hits across the two
seeds. Those hits happened under the existing policy. High likelihood
of a hit is different from high value for another dollar. A record with
strong momentum in every stocked territory may need very little extra
support. The thresholds here are exploratory and do not govern live play.

## Completed experiments

Both probes run separately under the experimental Circle configuration,
105 weeks with seeds 1001 and 2002. Both are opt-in. The regional
inventory, allocation and settlement checks passed. The worlds diverge
after a policy changes. Record IDs cannot be paired across them.

| Second-year multi-hit debuts | #30 control | Paid renewal | Familiar trial |
|---|---:|---:|---:|
| #11–40 peaks | 45/275 | 42/283 | 39/266 |
| Top 10 peaks | 41/275 | 38/283 | 39/266 |
| #11–40 after exactly two hits | 19/163 | 23/176 | 19/154 |
| #11–40 after four or more | 11/36 | 11/38 | 11/34 |
| Mean Top 40 weeks for #11–40 peaks | 4.91 | 5.19 | 5.21 |
| Total Top 40 weeks for all multi-hit entries | 604 | 588 | 575 |
| Conversion after a qualifying climb | 75/107 | 74/112 | 68/112 |

The middle counts on seed 1001 were 24, 25 and 26, against 21, 17
and 13 on 2002. Median or mean duration among hits is subject to selection.
Using the separate 26-week career measure, 44/153, 45/159 and 42/162
acts progressed from hit two to hit three. Average numbers of acts with
six hits were 3, 3.5 and 3. Two seeds do not resolve small differences.

**Renewal.** In ages 2–12 a strictly rising #41–60 single can renew its
expired booking with its current label. It must have a previous rank,
an available tranche and enough cash to protect three months of overhead
and the corporate reserve. Request half the artist's marketing budget.
Cap spend by free capacity across the next four weeks after existing
bookings and holds. Pass if less than half the request can be covered.
Charge the label, replace the expired booking for four weeks at the
paid share of its standard budget, and apply the existing tranche lift
and two-tranche cap. The half-request minimum is a test assumption.
The ordinary Top 40 rule continues, including during renewed bookings.

Across both worlds and all artists, 950 distinct singles received 1,322
reviews. Capacity blocked 727 and cash blocked 79. The other 516 payments
covered 502 singles and cost $144,494 in total. Reviews can repeat.
Each funded review reconciled to a positive payment in the campaign ledger.

In the multi-hit launch sample 80 of 387 releases came up for review.
Of 36 funded, 22 hit and 16 peaked at #11–40. Of 44 never funded,
25 hit and 17 peaked at #11–40. Both groups averaged about 3.8 Top
40 weeks per reviewed title. Twenty of the 22 funded hits arrived within
two weeks of payment. Many were already close. Award decisions depend
on the label's resources and are not randomized. The whole-world results
give no reason to adopt automatic extensions based on national rank.

**Familiar trial.** For buyers who know or like the act, halve the
logarithmic shortfall below the commercial-fit plateau at full sound
continuity. Fade the change to zero as continuity falls. Leave above-
plateau response and direct fan and stranger rules alone. This applies
to purchases, with later feedback into audience learning and requests.
The two familiar groups move together, so this test cannot isolate them.

Among moderate-appeal multi-hit launches, #11–40 peaks went from 12/161
to 18/167. Seed 1001 contributed eight in both cases and 2002 rose from
four to ten. Above +0.5 appeal they went from 36/130 to 20/116. Below
−0.5 the median fourth-week Like orders increased from 177 to 439, yet
neither arm produced any Top 40 hits from that band. These are orders
before clearing. Retain the control and separate the two buyer groups
if retesting. No independent station persistence rule was changed.

## Reproduction

Use the existing demand26-30 control and the PowerShell definitions of
`$extra` and `$screen` from [SingleDemandAge](SingleDemandAge.md). Use
unused tags for fresh runs. The scorer expects the names below.

```powershell
$common = $extra + '--chart-exposure-plateau-rank=30'
& ./SimTools/RunFanAttachmentScreen.ps1 @screen -RunTag career30-renew -Extra ($common + '--campaign-renew-climbers')
& ./SimTools/RunFanAttachmentScreen.ps1 @screen -RunTag career30-familiar -Extra ($common + '--cell-familiar-trial')
python SimTools/promotion30.py
python SimTools/test_career30_screen.py
```

The scorer creates promotion30-summary.csv, promotion30-reviews.csv and
promotion30-titles.csv in SimLogs. The titles file includes all launches
with two or more prior hits and the charted subset of other launches.
Later ages missing after retirement remain blank. The reviews file
includes every renewal decision, including opening stock and late weeks.
The age-four regional screen uses converting4 >= 3 and the chart screen
uses rank3 > rank4 with rank4 in [41, 60]. Both exclude records already
in the Top 40 through age four. The summary columns multiPre and multiPreWin
use the fixed 13-week benchmark. multiClimbs and multiCross are separate
eight-week forward measurements anchored on the first climb.
