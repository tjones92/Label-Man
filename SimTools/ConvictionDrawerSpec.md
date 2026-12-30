# The Conviction Drawer

Design specification · Era 1 (1960–1962)  
Numerical thresholds and pacing are playtest defaults.

The founder keeps index cards in the office desk. A card turns a real event into a belief about the music business. You mull it over, hold it for a situational gain and cost, and read the trade paper each quarter to see whether the market agrees. A card can be useful for years and then become a liability. Two slots at founding make each commitment a choice. A new slot opens on January 1 of 1962, 1964, and 1966, for a maximum of five.

The drawer belongs to the player’s label. It reads the same market the AI plays in and applies its effects at player-facing decisions. Offers, mulling, and verdicts are deterministic. Existing choices can still carry their usual risks.

## 1. Earning a conviction

- **National hits earn the heavy hitters.** Keep Top 40 or better for cards that materially change production, radio, or signing. Repeated hits can earn a card built around an entire way of running the label.
- **Regional and Hot 100 milestones earn narrower convictions.** A local breakthrough or a chart debut is a real achievement for a small label. The offer should name the record, market, and action that earned it.
- **Some lessons come from a hard choice or a loss.** Turning down a promising guitar band can offer a belief about guitar bands. **This Time For Sure** takes three consecutive flops. The card gives a struggling player another way to work with the next release.
- **Offers are earned in play.** The sponsor introduces the card at the event or in the next office report. The drawer keeps the offers for later adoption, including when all slots are full. Each offer has one stable ID and remembers its source event. A matching archetype may get a softer documented threshold while the card remains earnable by any founder.

### Wurlitzer Democracy

A player-owned **R&B, Soul, Country, or Blues single** appears on the printed Regional Action chart during a jukebox-led run. Keep those four genres for the prototype. Doo-wop is a plausible extension if playtesting shows it has the same operator-led sales pattern. Use an explicit genre list so the offer has a clear identity.

Check the charting region over the chart week and up to three preceding settled weeks. Prototype with a majority of regional chart-eligible units attributable to actual jukebox operator sales and a majority of the radio-plus-jukebox media contribution coming from jukeboxes. Require at least 20 operator copies sold and a nonzero media sample. Save enough channel attribution to reproduce the result across a reload. Copies delivered or consigned become evidence when sold. Use the breakout model’s existing weighted media contributions for that second test. Regional Action ranks units sold, and the separate media reading shows which channel helped the record break out. If either majority is unreachable in normal play, inspect real runs and tune the test while keeping both kinds of evidence. [Regional Action chart](../Systems/TradeCharts.cs#L127) · [Regional breakout media input](../Systems/ChartManager.cs#L2769) · [Sales booking](../Systems/PlayerDesk.cs#L5139)

- **Legwork:** Complete an operator visit or conversation about a placement, reorder, or route report. The desk can name the place and record in the mulling tally.
- **Gain and cost:** Operator relationships improve faster. Daytime pop radio rapport improves more slowly. Both matter while working the same single.
- **Quarterly evidence:** Compare units per stocked copy-week at operators and shops in the markets the label worked. Start with a minimum of 100 stocked copy-weeks per channel. Prototype with vindication at a ratio of at least 1.25 and contradiction at 0.80 or below. The grounded counter uses the published comparison to ask for a better placement or an earlier reorder.

### This Time For Sure

Offer after the player’s **third consecutive flopped single**. As a playtest definition, resolve each original single after eight settled chart weeks. A flop has reached neither the Hot 100 nor `LocalTraction` in any region by then. Count outcomes in street-date order. A successful single breaks the streak. Each release contributes one outcome, including a single whose flip side takes off. A late sleeper can still succeed in the market after the offer records what the founder knew at the time. [Regional breakout stages](../Data/RegionalRecordData.cs#L5)

- **Legwork:** Commit to a low-cost studio plan or a lean pressing on the next release. Each qualifying job counts once.
- **Gain and cost:** Shorter release prep paired with less precise Ear reads on the records prepared that way. The cheap-and-fast approach helps get another record out while making the next bet harder to judge.
- **Quarterly evidence:** A qualifying lean single reaching the Top 40 vindicates the card. Two more consecutive resolved flops after adoption contradict it. Use Unproven while new releases are still awaiting evidence. A fresh contradicted result takes precedence if both happen in a quarter. The counter gives the player a case for a quicker turnaround in a pressing conversation.

## 2. Mulling, holding, and renouncing

| State | What happens |
|---|---|
| **Offered** | An earned card lands face down on the desk. Turning it over reveals it once; after that it waits loose beside the drawer without occupying a slot. Dragging it into a free slot (or pressing the slot) adopts it. |
| **Mulling** | The card occupies a slot and its sponsor is preoccupied. The sponsor’s unsolicited reads pause. Ordinary dialogue, necessary information, and the card’s own daydream lines stay available. **Pull from drawer** returns the card to the offers, resets its progress, and frees the voice and slot. |
| **Held** | The card applies its stated gain and cost. Quarterly verdicts adjust them and govern the associated counter. The card starts Unproven. |
| **Renouncing** | Effects and the counter end immediately. The card keeps its slot while the founder clears it. Completion frees the slot, leaves a permanent scar, and starts a one-year cooldown. A new qualifying event after cooldown can offer the same card again. |

### Pacing to prototype

**Start at 24 mulling points and a 14-calendar-day minimum.** A founder who does relevant work should usually finish in two to three in-game weeks. Advancing by days alone takes 24 days. That lets a card affect the current selling campaign while giving the sponsor’s absence and the choice of slot time to matter. Tune against the number of meaningful decisions and real play time in those weeks as well as the two-to-three-year era length.

- **Ordinary day close and calendar skips:** Every elapsed in-game day adds at least one point per mulling card. Credit each day once. Manual day close and calendar skip use the same accounting.
- **Desk waits:** While any card is mulling, the office buttons read **MULL OVER 1h**, **MULL OVER 3h**, and **MULL OVER UNTIL EVENING**. They follow the existing wait controls and still stop for interruptions. Credit one point per actual hour spent waiting at the desk, up to three idle points per card per day including the day-close minimum. Six minutes before a phone call earns six minutes toward the next point. Surface at most one short sponsor daydream per day per card. [Office wait behavior](../Systems/PlayerDesk.Callers.cs#L49)
- **Related legwork:** A completed action named on the card gives +3 points, or +4 for an unusually consequential action such as committing money to the next pressing. Start with one qualifying legwork bonus per card per day. An operator conversation can advance Wurlitzer Democracy while a paid studio session can advance Cut It Hot, Cut It Mono. Other work leaves the card on its ordinary daily pace.
- **Parallel progress:** Cards progress independently. When several cards have the same sponsor, the preoccupied state ends when the last of those cards finishes or is pulled. If a card reaches its point target early, the tally also shows the first day it can become Held.
- **Clearing:** Prototype with six clearing points and a three-day minimum. Clearing uses the same idle accounting as mulling and has no legwork bonus. The scar begins when the slot frees. Its first use should be dialogue about a specific decision or relationship.

## 3. Effects, instincts, and the quarterly paper

**Ship the drawer without instinct-score modifiers.** December instinct spending is the only source of permanent instinct gains. Convictions affect scoped decisions directly, such as the precision of a regional read, the rapport from a pitch, or the terms an operator considers. An unprompted voice line can still be silenced while mulling. Keep founding scores, December purchases, Gold Record eligibility, and voice tier unlocks independent of the drawer.

If a later playtest shows a card needs to change how the founder thinks, try a paired, situation-specific improvement and penalty in the same decision. For example, the Ear can read a vocal group more clearly while the Street overrates the room’s enthusiasm during that audition. Apply those as local read adjustments. This preserves the value of a December point across many different situations.

### Quarterly verdicts

- At quarter close, build a saved reading from settled weeks. Assign each weekly snapshot to its quarter by settlement date. Finalize the old quarter before adding the first week of the new one. Score once even when a skip crosses the boundary. Score cards Held as of the end of the quarter. A card can use an earlier market-wide observation for context, while tests of the player’s conduct use evidence since adoption.
- Each card defines a metric, populations or markets, a time window, minimum evidence, and thresholds for both directions. A thin sample or a value between the thresholds is **Unproven**. Save the verdict and its supporting measurement. Print a plain-language result in the quarterly trade column and on the card, including what the sample covered.
- **Vindicated:** The gain strengthens and a relevant bluff becomes a grounded counter. **Unproven:** The standard gain and cost apply, with a labelled bluff where the scene supports it. **Contradicted:** The gain remains, the cost deepens, and the counter is withdrawn. A voice cites the latest evidence when it matters. Prior verdict stamps remain on the card.
- Prototype with the affected gain or cost 50% farther from its neutral value. A gain that reduces prep time to ×0.80 would reduce it to ×0.70 when vindicated. Clamp effects to their channel’s existing bounds. Use one gain, one cost, and one counter per card in the first pass. Define a combined cap before adding cards that affect the same decision.
- A grounded counter supplies an argument. The other person can still push back, and normal deal constraints apply. Keep the argument as narrow as the actual reading.

### Guitar Bands Are on the Way Out

After the founder passes on a genuinely hyped guitar act, the Suit offers the card. The founder reads traditional and teen pop deals more clearly and reads guitar-band deals more poorly. Count occupied weekly Hot 100 slots by authored guitar and beat-rock genre tags across the quarter. For a first pass, use **under 15%** for Vindicated, **over 30%** for Contradicted, and require at least eight populated weekly issues. Check that the measure moves across actual seeded runs before finalizing the bands. The calendar supplies the quarter and the market supplies the verdict.

> 11% of Hot 100 slots this quarter went to guitar groups.

That receipt can ground a bounded offer such as “The trades have guitar groups in one slot out of nine. I’m offering a regional deal.” If the share later surges, the Suit has a reason to bring up the old claim and the founder has a reason to decide whether to live with it. [Weekly Hot 100](../Systems/TradeCharts.cs#L69)

## 4. Era 1 catalog

The sixteen titles and stable IDs below carry forward the handoff. Entries marked **Prototype** have more detailed rules above. Other entries are content briefs. Before adding one to the game, assign its exact legwork events, effect values, counter scene, and evidence minimums. Where the sim cannot yet track a condition such as runtime, mono format, or a lyrical theme, confirm the necessary data or choose a supported measure before authoring the effect.

### The Ear

| Conviction | Offer and related legwork | Situational gain and cost | Verdict tracks |
|---|---|---|---|
| **Cut It Hot, Cut It Mono** `cut_it_hot_cut_it_mono` | Top 40 with a tight studio take and no payola. Cut demos or book studio time. | Tighter single takes, higher studio bills. | The performance of polished singles relative to rougher sides or album-oriented releases where format is observable. |
| **Three Minutes or You’re Boring Me** `three_minutes_or_boring` | Two short, high-hook non-novelty Top 40 singles. Edit a single or pitch a Top 40 DJ. | Stronger rotation for compact singles, lower studio morale on long-form material. | Short, hook-led singles versus long cuts on Top 40 radio. |
| **The Martini Standard** `martini_standard` | A skilled vocal group or crooner earns a regional chart placing or a national Top 100 entry. Scout singers or book vocal rehearsals. | Clearer vocal craft reads on polished singers, worse reads on rough voices. | Harmony and crooner share versus raw vocal styles. |
| **Real Folk Don’t Need an Amp** `real_folk_no_amp` | Scout an acoustic act in a coffeehouse, college room, or similar venue and take it to a regional chart. Scout related rooms. | Clearer acoustic-act reads, colder Top 40 pop pitches. | Acoustic share in the label’s worked regions versus electric competitors. |

### The Street

| Conviction | Offer and related legwork | Situational gain and cost | Verdict tracks |
|---|---|---|---|
| **The Allowance Economy** `allowance_economy` | A Teen Pop single makes the national Top 100. Work teen clubs, shops, or stations. | Warmer youth-act approaches, cooler album-minded approaches. | Youth-oriented share of Hot 100 slots versus adult or album-oriented genres. |
| **The Room Never Lies** `room_never_lies` | A live-scouted local breakout reaches a regional Top 10. Attend local sets. | Clearer live-room reads, less accurate studio-dependent reads. | Chart conversion for qualifying live breakouts versus studio-led releases. |
| **Trunk-to-Turntable** `trunk_to_turntable` | Reach Top 10 at home or in two neighboring regions before the national Top 40. Work regional shops, distributors, or stations. | Warmer regional distribution terms, costlier national blitzes. | The rate at which regional climbers cross into the Hot 100. |
| **Wurlitzer Democracy** `wurlitzer_democracy` **(Prototype)** | A jukebox-led regional chart placing in R&B, Soul, Country, or Blues. Work with jukebox operators. | Better operator rapport, colder daytime radio pitches. | Operator versus shop turnover per stocked copy-week. |

### The Suit

| Conviction | Offer and related legwork | Situational gain and cost | Verdict tracks |
|---|---|---|---|
| **Guitar Bands Are on the Way Out** `guitar_bands_on_way_out` **(Prototype)** | Pass on a high-hype guitar act. Review pop prospects or close a pop deal. | Clearer traditional or Teen Pop deal reads, poorer guitar-act deal reads. | Guitar and beat-rock share of weekly Hot 100 slots. |
| **Blood in the Grooves** `blood_in_the_grooves` | A melodramatic Teen Pop ballad reaches Top 40. Commission or pitch that material. | Stronger hype for those ballads, higher risk of radio pushback. | Chart presence and station bans on the label’s qualifying singles. |
| **Singers Are Painted Microphones** `singers_painted_microphones` | Three Top 40 hits with staff-written songs. Hire writers or commission material. | Better staff-writer hiring terms, reduced interest from acts that insist on writing. | Staff-written versus artist-written Top 40 share. |
| **Singles Pay the Rent** `singles_pay_the_rent` | Three consecutive profitable singles without an LP, or decline a concrete LP request. Press 45s or plan a singles follow-up. | Cheaper singles pressing, weaker LP terms. | The singles and LP revenue mix in the relevant market. |

### The Fixer

| Conviction | Offer and related legwork | Situational gain and cost | Verdict tracks |
|---|---|---|---|
| **This Time For Sure** `this_time_for_sure` **(Prototype)** | Three consecutive flops. Commit to lean studio work or pressing. | Faster release prep, less precise Ear reads on those releases. | A lean Top 40 success versus two further flops. |
| **Pay-Ooh-La** `pay_ooh_la` | Use payola after an in-game warning. Resolve a relevant station or DJ deal. | More leverage from that deal, greater scandal exposure. | Chart results for pushed singles and any recorded scandal. |
| **Two Steps to Gold** `two_steps_to_gold` | A novelty dance single makes the Top 40. Pitch the dance record or book a related appearance. | Better novelty promotion for modest acts, faster decay. | Novelty dance Top 40 presence, with a two-quarter drought for contradiction. |
| **Ink Outlasts Flesh** `ink_outlasts_flesh` | Win publishing an act asked to keep, or collect $50 in outside cover royalties. Negotiate publishing or pitch a catalog song. | Stronger publishing terms, colder interest from established acts. | Publishing’s share of label income and documented disputes or walkouts. |

## 5. The office drawer

- **Entry and close:** Click the brass pull in the 3D office. The wood drawer slides up over a dimmed office. Click the pull, click outside, or press `Esc` to return. A small card corner marks a new offer, finished mull, or changed verdict. The morning paper carries the actual evidence.
- **Card bay:** Display two or three slots side by side and fan four or five. A card lifts on hover or focus. Every card and empty slot stays reachable by pointer and keyboard. Empty slots show **+ ADD CONVICTION** only when a loose card can fill them. Loose cards pile beside the drawer; clicking one further back brings it to the front. Otherwise the space reads **EMPTY SLOT** with an indication that offers come from play.
- **Card face:** Use a reusable Godot `Control` scene with a separate illustration texture, live text, sponsor badge, and visible gain and cost. Mulling gets a pencil tally in **points** and names the preoccupied voice. Held gets the full-color art. Verdicts appear as readable stamps. Clearing gets its own progress slip. Each state is identifiable by text and layout as well as color.
- **Card detail:** Click or select a card to open its quote, current gain and cost, the activity that advances it, verdict history with measurements, and any scene counter or backlash. **Pull from drawer** is available while mulling. **Renounce** explains the clearing stretch, scar, and year of cooldown before committing.
- **Scars and props:** The label notepad uses the founder’s actual label name. A crumpled pile opens a list of renounced cards, dates, cooldowns, and scar notes. Cap the visible pile and show a count for the rest. Keep decorative props clear of card hitboxes and text.

## 6. Implementation and verification

| Phase | Deliverable | Verify |
|---|---|---|
| **1. Drawer and evidence** | Player-only offers, slots, mulling, renouncing, saves, weekly evidence, and quarterly close. | Real events only, normal wait interruptions, daily caps and card-specific legwork, all slot unlocks, same results across equivalent normal and skipped days, quarter boundaries, and save/load at every lifecycle state. An empty drawer leaves the game’s outputs unchanged. |
| **2. Three playable cards** | Wurlitzer Democracy, This Time For Sure, and Guitar Bands Are on the Way Out. Each goes from a live offer through a real scene and renunciation. | Check that operator sales and regional chart receipts agree, that successes break a flop streak, and that the guitar verdict can move both ways. Verify each card’s gain, cost, counter, and scar. Compare seeded AI-only runs with and without the drawer. |
| **3. Office presentation** | Wire the drawer overlay, card inspector, attention cues, mulling captions and log, and trade-paper receipts. | Play the full loop through the office. Check the label name, two to five slots, overlapping hitboxes, keyboard access, empty picker, scar pile, and evidence displayed after reload. |
| **4. Expand the catalog** | Add the other thirteen Era 1 cards after playtesting the first three. Treat instinct rebalance, Gold Record feats, and fuller voice tiers as separate work. | Compare reachability across cities, strong runs and struggling runs. Tune over a spread of seeds, years, and player play styles. Confirm real-world minutes to hold a card and check that useful legwork feels better than waiting repeatedly. |

Save stable card IDs, source events and offer dates, active states and start dates, progress and the current day’s accounting, held dates, verdicts and their evidence, quarter accumulators and settlement markers, release outcomes used for offers, and dated scars and cooldowns. Older saves open with an empty drawer, keep their existing instincts, and accumulate drawer evidence from subsequent play.

## Playtest decisions to revisit

- **Wurlitzer reachability.** Can a founder achieve a jukebox-led regional placing by working operators in an ordinary start? Check several markets before broadening the genre list or lowering the gate.
- **Offer timing.** Does the first hard-earned card land while the player still remembers the single or decision that inspired it? Compare early regional and Hot 100 offers with national-hit rewards and the three-flop recovery path.
- **Strongest trade-off.** When the quarter contradicts a card, do players sometimes keep it because its original gain still serves the label? If everyone discards it immediately, revisit the cost before adding more effects.

This spec incorporates *InstinctsAndConvictionsHandoff.md*, *Conviction Drawer UI.md*, and the subsequent design discussion. The [earlier drawer design](ConvictionDrawerDesign.md) provides background on market readings and player-facing scene integration.
