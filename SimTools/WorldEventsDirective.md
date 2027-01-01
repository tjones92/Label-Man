# World Events Directive: sketch

Status: **sketch, 2026-12-23, revised 2026-12-26 with design-review updates (§1–§10).** Numbers and lines of dialogue are proposals. Dates marked † still need a
source check before they ship.

## 1. The idea

A Paradox pop-up stops the world, explains itself and offers two buttons with modifiers on them. This game already has a
desk, a phone that rings once, a door people knock on, a morning paper, a mailbox and four voices. So:

> **An event is a day the world changes. Someone you know brings it to you, and you answer with things you can already do.**

Four rules follow:

1. **It arrives through somebody.** A jock, a shopkeeper, the holder, a drafted drummer's mother. No narrator.
2. **The best choices are verbs, not buttons.** Hold the release, call the station, cut the song, cancel the date, drive home. The event
   opens a window; ignoring it is also an answer. Use a written choice only when someone is standing there waiting for one.
3. **No printed modifiers.** The voices argue about what it means, and can be wrong. Facts on the page must be true in the sim.
4. **It leaves a mark.** Whoever brought it remembers what you did, and it can come back at a December sitting or in the 1970 epilogue.

### Dated or triggered

| Kind | Fires on | Can the player change it? | Examples |
|---|---|---|---|
| **Dated** | The calendar | No. Only their own part in it | Kennedy, King, the draft, the FCC rule, the Moon |
| **Triggered** | Something the sim really did, naming the record, act or label that did it | **Yes, as far as the music business could have** | The British, buyouts, covers, Sunday-night television |

A triggered event may never happen in a run. That's the point. History can lean on the odds; it can't write the result.

## 2. Four sizes

| Size | What it is | Stops a skip? | Example |
|---|---|---|---|
| **Headline** | A line in the paper, or talk at a counter | No | Maris hits 61 |
| **Visit** | One short scene, at most one decision | Yes, if you're there to get it | An act's draft notice |
| **Situation** | Weeks or months in which some verbs work differently, with a clear end | At the start and the end | The R&B chart disappears |
| **Set piece** | A day that takes over the desk. Four or five in the decade | Always | 22 November 1963 |

Set pieces stay special only if they are rare: Kennedy, April 1968, the Moon, and the British arrival **if it comes**.

## 3. What the sim already does

Several of these events already have effects, applied as smooth yearly curves that nobody mentions to the player. **The event should be
the visible face of the curve, not a second bonus on top of it.**

| Subject | In the code now | Gap |
|---|---|---|
| Payola | `RadioEra.RegulatoryHeat`: .90 through 1960, easing to .55 by 1965. Ledger, scandals, exposure | The September 1960 law changes nothing on its day |
| Civil rights | `MarketRegion.IntegrationProgressCurve`, sampled on 1 January | The big step (.16 to .38) lands in January 1964, **six months before the Act** |
| Draft | `DraftInductions.csv`; weekly draws under continuous band life; a drafted-member band-room scene | The 1965 rate applies from January, though the calls rose that summer. `DeathChannel.Service` is wired behind opt-in `--enable-service-deaths` (keyed per-term draws covering both annual and weekly return modes) |
| FM | `RadioEra.FmViability`: zero until January 1967, then a ramp | Nobody announces it |
| Kennedy's funeral | `PeriodHolidays.Mourning` closes the trade on 25 November 1963, with a note the day before | Nothing on the 22nd; radio plays on as normal |
| Rolling Stone | An outlet from 9 November 1967, with growing authority | No arrival |
| Record excise tax | `ExciseRepealDate` (22 June 1965) is already live on the player side (`$0.98 → $0.94` list price in `PlayerDesk.cs` and 10% factory-proxy accrual stop in `PlayerDesk.LegalTaxes.cs`) plus `RecordExciseCost` behind a flag for corporate accounts | Nobody announces it |
| British acts | Acts in British genres, on a **dated** wave: genre acceptance .05 (1960) to .95 (1964), and `GetBritishBridgeWeight` jumps from .03 to 3.5 in 1964 | The wave comes whatever anyone does. Nobody can fight it until that changes (§4) |
| Buyouts | `AbsorbLabel`: from 1966, a charted client that leans heavily on its Major distributor is absorbed at renewal (75% chance, at most 40 a decade). Raises `OnDistributionDealEvent` | Emergent already, but nobody hears of it. The player's label is exempt from it, but can be sold today three ways: the distributor's renewal paper (`SellLabelToDistributor`), Floria's forced purchase, and a rival bid at Floria's sitting |
| R&B chart | I found no R&B chart in the code | **It has to exist before it can be taken away** |

## 4. Your list, worked through

### Payola, 1960: a situation, and the first one every player meets
Start it in **February**, not September. The House hearings run through the spring, so the law is the end of the story.
- **Spring.** Jocks get nervous. One asks you to stop by instead of phoning. One asks what your books say about him.
- **The decision: your own paper trail.** If you've paid, do you keep paying, stop (he remembers), or tidy the ledger?
  If you haven't, this is the natural offer of the *Never Pay a Jock* conviction.
- **13 September.** Undisclosed payola becomes a federal misdemeanour. Heat (`RadioEra.RegulatoryHeat`) needn't rise; the **consequence** of a bust (`PayolaLedger`'s `ScandalSeverity` / penalty floor) should. Gate it behind a world-layer switch if it also alters AI label busts.
- **Conviction hook.** Offering *Never Pay a Jock* needs a non-single evidence hook in `PlayerDesk.Convictions.cs` (clean payola history rather than a released-single `ConvictionTrial`).
- **Afterwards.** The money moves to independent promoters, whose path the ledger already has.
- With Jack Germain as holder it's personal: he's the man it already happened to.

### Kennedy elected, 8 November 1960: a visit
Small on purpose. Someone offers you a bet on the result. Its real job is to plant 1963: **your holder hangs a portrait.** (Gene Floria
hangs Nixon's, and by January it's Kennedy's.)

### 22 November 1963: set piece
It was a Friday, which is chart day here.
- **Friday 22 November.** The radio on the desk breaks off, and **your holder has the dark comedic scene on the 22nd itself** (weeping for an audience, hanging on what happened, proving exactly who they are):

| Holder | The performance |
|---|---|
| Dee-Dee Sawyer | Closed the room for four nights and means it, then itemises the four nights |
| Walter Kubiak | "The Star-Spangled Banner" on every jukebox he owns, still a dime a play |
| Clyde Winters | Has already written the memorial song. Needs you to cut it by Thursday |
| Gene Floria | A black-bordered card from the head office. Your sitting date is typed inside |
| Jack Germain | Weeps magnificently, in his broadcast voice. Asks how it sounded |

  All five end the same way: *the meeting stands. He would have wanted it.*
- **Saturday 23 November: the bad idea.** The day after, the Suit pitches the memorial record (*"we got something here"*). One 99-cent album was reported to have sold four million in six days; the Ear is disgusted. Done well it can simply pay, and even be loved. Done badly it raises an **outcry** (below). Rush acetates make it possible to beat the normal pressing lead time (§6)—and rushing directly feeds Outcry.
- **To the funeral on Monday 25 November.** Many Top 40 stations went to solemn music; some, mostly where he was disliked, didn't. A record
  released that week is lost in the silence. Hold it, or let it go out?

#### Outcry: one shared judgement
Used for memorial records, topical records, protest songs, remarks to reporters and scandals.

1. **Was it done badly?** Rushed within days, a poor recording, an act with no business singing it, a loud sleeve, profit kept quiet or bragged about. If none
   of these hold, there is no outcry.
2. **Who minds?** Judged by group, never as one number, on the cells the sim already uses: region, birth cohort, sex, race, town or country, plus the imputed **religion shares** carried from `Data/BuyerPopulationCells1960.csv` into runtime `DemographicCells`. Each event needs a small table of how much each group cares. For Kennedy, that means finding his approval by region, race and religion.
3. **What do they already think of you?** Your home city, renown, old bans and busts, whether you've done this before. A known hustler is expected to do
   it; a respected gospel label is not forgiven.
4. **Where does it land?** Only through things that exist: shops in that region return stock, jocks stop taking your calls, an act's
   mother has heard, a ban like the ones in `LegalScandal`. One region can be furious while another reorders.

### The R&B chart vanishes, 30 November 1963 to 30 January 1965: a situation
Billboard never explained it. It is the most distinctive event on your list, because it takes away **information**.
- **Before it's worth building:** an R&B page in the trade paper, which the player uses.
- **Then** one week the page isn't there. Nobody tells you why. Your R&B record may be selling and you can no longer point at a number, so the
  proof you'd show to distributors, bookers or the holder is gone.
- **What you can do:** Cash Box kept a chart; Black-owned shops and R&B jocks know what's moving; so do your own reorders. The Street becomes
  the instinct that counts.

### The British: triggered, and it can be fought
Belongs to the Invasion expansion. Every beat below fires because it happened, and carries the real title and act.

| Beat | Trigger (thresholds provisional) | Who hears it |
|---|---|---|
| "**[Title]** tops the American chart. They're from *where*?" | First No. 1 by a British act (`OnRecordHitNumberOne`) | Ear |
| A small label got **[title]** for next to nothing | A US label licenses a British master a Major passed on | Suit |
| **[Act]**'s cover of a British hit | A US act really cuts one. The line depends on whether it beat the original | Ear or Street |
| The noise over there | An act in the British pool passes a high home standing with no US release | Fixer |
| **Sunday night** | A British act with real hype is really booked on a network show | Everyone |
| The arrival (set piece) | British records hold a set share of the Top 40 for several weeks | Everyone |
| The tide goes out | That share falls back and stays down | Everyone, with who did it |

- **The tells are the instinct game.** Two or three picked up offer a conviction (*"something's coming over the water"*), backed by a non-single evidence hook in `PlayerDesk.Convictions.cs`.
- **The December 1963 sitting is conditional.** The holder only warns you if the British pool really holds something. The *fact* in the warning is
  true; the holder's conclusion can still be wrong, and in a run where you win, it will be.
- **A Beatles-scale act is not guaranteed.** Three shapes of run, none of them scripted:
  1. *A phenomenon*: one act breaks everything open. Rare.
  2. *A wave without a face*: several good British acts, a bad couple of years.
  3. *A foothold*: a few hits, and it passes.
  Sunday night fits the shape. Without a phenomenon it's just a British act on television, or that Sunday goes to someone else. It could be yours.

**What must change first.** Today the wave is a date. The curves should become a *lean*: they raise how many British acts are ready and how
curious American ears are, while acceptance rises and falls with **how British records actually do**. Hits open doors for the next one; flops close them.
Then beating them is ordinary play with compounding results, and needs no "resist the Invasion" button.
- **Anti-weakness / stability guard.** A pure result-driven feedback loop risks either runaway snowballs or runs where early RNG misses kill the Invasion outright. Keep soft floor/ceiling clamps and decay on the lean, and validate with a multi-seed headless check so the Invasion isn't **too weak** and all three shapes (*phenomenon / wave without a face / foothold*) occur at healthy frequencies.
- **Player records feed the same metric:** licensing a British act and hitting No. 1 yourself can *cause* the Invasion.

**How you'd fight:**
- Take the slots: strong records out in the weeks theirs land, so their early hits fall short.
- Take the Sunday: get your act the booking, or book it opposite.
- Take the acts: license the best one, so the Invasion pays you.
- Take the song: cut it first with someone better.
- Take the sound: a loud young American band that kids will scream at.
- Hold the jocks: the ones who trust you play yours first.

**What winning looks like:** a smaller, shorter wave, with your act at the front of 1964. Britain still has bands and some still sell.
The holder has to eat his words at the next sitting, and the epilogue says so.

### The Civil Rights Act, 2 July 1964: a situation, told through the road and the shops
- **Before (1960-64)** the player should meet the thing it ends: a hall with a rope down the middle, a motel that won't take the band, a shop
  that won't stock the record. This is the "hard road" phase of the touring directive (`Systems/HardRoadRules.cs`, already drafted on `misc-qol-improvements` with `CivilRightsActDate = (1964, 7, 2)` and per-town `PlaceRoadFacts`), and the event should consume that data rather than duplicate it.
- **The decision comes from the act:** they won't play the roped hall. Back them and lose the date, or lean on them?
- **After**, some doors open at once, some only on paper. The drummer still phones ahead.
- Plain facts, no slurs, and Black characters act for themselves instead of waiting on your choice.

### FM, 1964 to 1967: headlines, then a visit
The FCC adopted the rule on 1 July 1964 and delayed it repeatedly; full force came around 1 January 1967. That suits the game: **three years of
"the FM thing is off again"**, then a late-night jock with four empty hours asks what else is on the LP.

### Vietnam and the draft, 1965 to 1969: a situation that lands on people
The mechanic exists. The event gives it a face and some notice.
- **26 August 1965:** Johnson ends the exemption for childless married men at midnight. Your bass player turns up at 5 p.m. with a girl and no ring.
  Best single scene on the list: funny, frightening, over by midnight. Sitters-in, a ride, a witness, or nothing.
- **The notice:** cut everything you can before he goes, find a replacement, hold his chair. The Fixer knows a doctor; that has a price.
- **Some don't come home.** New: a *service* death channel (rates below). It arrives as a visit, from whoever in the band got the call. There may be
  tape of him on the shelf, and the Suit will point out what it's now worth.
- **1 December 1969:** the lottery. The whole band round one television, weeks before the reckoning.
- Songs: `SongContentTags` already marks anti-war lyrics, and bans already exist.

**Deaths in service.** Chance that a man inducted in a given year dies over his whole term:

| Inducted | Inductions (our data) | Deaths assigned | Chance |
|---|---|---|---|
| 1960-63 | 82,000-119,000 a year | a handful | ~0 |
| 1964 | 112,386 | 325 | 0.3% |
| 1965 | 230,991 | 1,256 | 0.5% |
| 1966 | 382,010 | 2,688 | 0.7% |
| 1967 | 228,263 | 4,289 | **1.9%** |
| 1968 | 296,406 | 4,352 | 1.5% |
| 1969 | 283,586 | 2,724 | 1.0% |

- *Method:* total US deaths by year (National Archives), times the draftees' share of all deaths (17,671 of 58,220, or 30%), split evenly between men
  inducted that year and the year before. The Archives page gives no draftee deaths by year, so the flat 30% is an assumption; it probably runs
  high for the early years and low for the late ones.
- Those who die at all: about 1 in 100. **Most runs will never show the player one**, and it shouldn't be boosted to be seen.
- What the player will see more of is men who come home changed. That needs its own source before any rate is set.
- A man who died after 1 January 1970 is still in uniform when the game ends. The epilogue can say so.
- Roll it with keyed draws spread over the term, not on the day he leaves. AI acts use the same rule, so it's a world-layer switch (`--enable-service-deaths`, §7). Handles both annual (`ReturnDraftees`) and weekly (`--weekly-life-exits`) return modes, running before `ReturnAway` so a dead draftee is never returned to the lineup.

### Rolling Stone, 9 November 1967: a visit
A kid on the phone wants an interview and has never heard of your hit. For the first time somebody asks about the *album*.

### 1968: several days, not one
"The Year of Upheaval" is a chapter heading. The events are separate, and a run should feel them pile up:
- **4 April, King is killed: set piece.** The holders show exactly who they are: Kubiak rings round to ask which of his jukeboxes burned.
  Black radio carries the night. Shops and distributors burn in some cities; your stops there may be
  closed, your act may be booked that evening. Afterwards some of your acts and jocks want to know what you intend to change.
- **5-6 June, Robert Kennedy.** Quiet. A repeat of a silence you recognise.
- **28 August, Chicago.** Stations get nervous about political records.
- January's Tet offensive and the election can stay headlines.

### Apollo 11, 20 July 1969: set piece, and nothing goes wrong
A Sunday night. Nobody wants anything from you. You choose where you watch it: the bar, the band's house, the office, or with the holder.
Whoever is still around after nine years is there. The last gentle scene before the reckoning.

## 5. What's missing

**I'd call these crucial:**

| Date | Event | Why |
|---|---|---|
| Oct 1962 | Cuban Missile Crisis | A week when nobody plans past Friday: orders stop, bookings go quiet, then everyone goes dancing |
| Aug-Sep 1963 | The March on Washington; the Birmingham church bombing | The road to the Act, and a wave of songs. Without it the Act arrives from nowhere |
| When it happens | A British act on Sunday-night television | The arrival itself, if there is one (§4) |
| Aug 1965, July 1967 | Watts; Newark and Detroit | If you live in Detroit, this happens **to your street**: a home-city set piece |
| May 1965 on | Boss Radio in Los Angeles | Playlists tighten. Conversions are already simulated and never explained |
| June 1965 | Record excise tax repealed | A rare gift. Cut the price or keep it? |
| Jun 1967, Aug 1969, Dec 1969 | Monterey, Woodstock, Altamont | An act may be asked. The first pays in contracts, the second in mud, the third is the hangover |
| When it happens | Majors buying independents | Already emergent in the sim; needs a voice (below) |

### Buyouts: triggered
**In the world.** Hangs on the absorption event the sim already raises. AI labels can't be bought before 1966, as now, so the Majors can't swallow the
field early; the 75% chance and the cap of 40 a decade stay.
- **The first one** is a paper headline with the real names: *[Major] takes [label]*. If you knew the man who ran it, he phones.
- **Several within a year** make it a situation. Your distributor's rep is vague about next year. An act asks if you're selling.

#### The suitor: being bought is something you dodge
Author, 2026-12-23: **the Label Man never sells.** Selling ends the game, so it's never offered as a choice. What's left is a contest with somebody
who won't take no for an answer, open in any year of the decade. There is one suitor at a time, a real Major with the cash, drawn by real success.

| Stage | What happens | What you can do |
|---|---|---|
| **Noticed** | A hit or a breakout. Somebody from New York is asking about you | Hear about it early (Street), or don't |
| **Dinner** | A good restaurant, his treat. He never says "buy" before the coffee | Go, or stall. Go, and find out what he really needs |
| **The turn** | He wants the label. You want his trucks | **Talk him down from a sale to support** (a named check: Fixer, Suit or Ear, by the angle you take) |
| **Squeeze** | You've said no too often, or he needs you too much | Answer each move as it comes |
| **Cools off** | You're too dear, he bought somebody else, or he lost his job | Until the next one |

- **Support is what you're really there for:** a distribution deal, an advance, a leased master. All exist already.
- **Support is also the trap.** Every record his trucks carry makes you lean on him, and that dependency is what the sim's Majors look for before
  absorbing anybody. His paper may take the masters when it ends. The best dinner you ever had can be the one that gets you.
- **The squeeze uses only moves the sim can really make.** Harder terms at renewal; courting your act as the contract runs out
  (`RivalCourtship`); offering for one master with the act attached. One new one worth building: **he goes to see your holder about
  buying the paper.** Then it's his lawyer at the December sitting. Before building it, pin down how it interacts with `IrsTaxLienActive`, `PartnerDeadlockActive`, and each of the five holders' temperaments (e.g., Floria welcomes the bid; Kubiak or Germain plays both sides).
- **How you lose.** Never by a "you were bought" roll. You lose the act, the masters or the distribution, and the lien or the bank finishes it.
- **How you dodge.** Keep two distributors keen. Renew acts early. Don't pledge masters. Let him think you're about to flop. Introduce him to a rival who
  *would* sell; the rival's phone call afterwards is yours to live with.

**What this changes in the code:**
- `SellLabelToDistributor` and its button go. The distributor's offer to buy stays in the letter, as the suitor's opening move.
- The rival bid at Floria's sitting stops being a sale. A second Major at the table becomes leverage: support that helps you meet the bar.
- *Staying (author, 2026-12-23):* Floria's forced purchase (it's a way to lose, not a choice), and a sale as one ending at the 1970 reckoning, when the game
  is over anyway.

#### Buying smaller labels (post-Invasion)
Not in the code. Explicitly scoped **after** the British Invasion expansion—for a player with a lot of money and a name, late in a good run.
- **What it takes.** Standing (a founder has to have heard of you), and cash for the price *and* his debts, with enough left to run on. No bank will
  lend for it. The lien is still there, and the holder will ask where the money came from.
- **Who sells.** Real small labels in the sim: short of cash, worn out, or one hit old. An AI Major can be after the same one.
- **It's the same dinner, and now you're paying.** You use the lines that were used on you. The founder can say no, and you can squeeze him. The voices notice.
- **What you get.** Masters, publishing, contracts and stock, plus whatever he forgot to mention. Acts each decide whether to come, and some signed
  with *him*.
- **What it costs later.** The lien covers everything the label *will* own, so the holder now has a claim on that too. A bigger label also
  brings a bigger suitor.
- **First version:** fold the label into yours (`TransferRecordToLabel` moves records already; contracts and publishing need the same). Leaving it
  running under its own name is a second step, since the AI would be spending your money.
- **Guard:** one purchase at a time with a long digestion. Only the player's own world changes; AI runs stay byte-identical.

**Worth having:** the end of mono LPs (1968), Ford's 8-track (autumn 1965†), the 1966 "bigger than Jesus" bans (a pattern for *any* act
that talks to a reporter), Dylan going electric (25 July 1965).

## 6. Small things

### Pop culture: one mechanic pays for all of it
**The topical record.** Any big headline can make a writer say "there's a song in that". You have about two weeks. It sells fast and dies fast, a
rival may beat you to it, and the Ear never forgives you. It's true to the period, and it makes every bit of colour playable.
Because ordinary pressing in-game takes longer than two weeks, topical and memorial records need a **rush acetate / expedited cut** path (historically cutting reference acetates/dubs directly to local radio within days, or paying rush plant rates)—which conveniently feeds Outcry's *"rushed within days / poor recording"* check.

Candidates: the Twist reaches the grown-ups (1961-62), Maris's 61st (1 Oct 1961), Glenn's orbit (20 Feb 1962), Telstar (10 July 1962), Marilyn
Monroe's death (5 Aug 1962), the Surgeon General on smoking (11 Jan 1964, read out in an office full of smoke), Clay beats Liston (25 Feb 1964),
the World's Fair (22 Apr 1964), *Batman* (12 Jan 1966), the first Super Bowl (15 Jan 1967).

### The period gets in your way
Real, dated, local, and usually comic: the New York newspaper strike (8 Dec 1962 to spring 1963, no ads or reviews), ZIP codes (1 July 1963),
the Northeast blackout (9 Nov 1965, with you mid-session), the airline strike (8 July to 19 Aug 1966, mid-tour), the Chicago blizzard (26 Jan 1967),
and the new clad coins of 1965, which Kubiak takes as a personal attack.

### Personal events: a deck, gated on true facts
Not random misfortune. Each card needs a true cause, a person, something to do, and a memory. For example:

- A shopkeeper has been playing your B-side by mistake, and it's selling.
- The act's mother phones about the money.
- Two of your acts turn up in the same dress.
- A high-school paper wants an interview, and asks better questions than the trades.
- A man in another state is "your" band tonight.
- The pressing plant mislabelled 300 copies. Somebody likes them.
- A jock has a daughter getting married, and needs a band by Saturday.
- Your ex-act's new single is good. They send you a copy.
- A stranger returns something you lost on New Year's Eve.

**Where to spend them:** a busy scripted player had about 59 empty days in the first 182, mostly in the selling months after the first release.
Weight the deck there.

**Pacing (proposed):** at most one stop a week from the deck; none in the first week or within three days of a set piece or a sitting; no
card twice in a run.

## 7. How it would be built

- **`Data/WorldEvents.cs`:** one table of dated events (id, date or window, size, who brings it, conditions, tells). Conditions read real
  state: home city, holder, roster, records in release.
- **`Systems/PlayerDesk.WorldEvents.cs`:** delivery through `FlagSkipStop`, the phone, the door, the paper and the mail. The save holds what was seen,
  answered and heard. Fixed dates are derived from the calendar, not stored.
- **Triggers** listen to what exists: `OnRecordHitNumberOne`, `OnRecordEnteredChart`, `OnDistributionDealEvent` (Absorb), cover credits
  (`isCover`, `originalRecordId`), and media bookings. Each fires once, stores the ids that tripped it, and fills its text from them.
- **Presentation / diegetic affordances:** big historic events arrive in the **daily newspaper**, with a **slip of paper paperclipped to it** offering the relevant existing verbs to take (no printed modifiers). Smaller events arrive as **notecards**.
- **Skip-stop priority arbiter:** `SetPiece` suppresses/defers lower-priority stops until the next day; `Visit` defers by 1 day rather than stacking or getting buried behind operational stops; `Headline` never stops a skip. Existing dawn prompts in `PlayerDesk.LabelLifecycle.cs` (`Hit boom`, `Partner deadlock`, `Doctor's orders`, `Song-shark`) share or migrate onto this arbiter so two systems don't compete on the same morning.
- **`ScheduledEvent`** stays strictly as the skip-stop / calendar envelope (its unused `NewsBreak` kind fits). Narrative state, sender, template tokens, and seen/answered history live in `PlayerDesk.WorldEvents.cs`.
- **Convictions:** add a non-single evidence hook in `PlayerDesk.Convictions.cs` so clean-payola and British-share tells can offer, vindicate, or contradict a card without forcing a released-single `ConvictionTrial`.
- **Determinism:** the deck uses `OfficeUnit`-keyed draws, never the shared stream. Tells use the existing instincts, with 2d6 checks only at named moments.
- **Two layers, kept apart:**
  1. *Player layer:* scenes, choices, closures at your own stops. AI worlds stay byte-identical. Most of this document.
  2. *World layer:* solemn radio in November 1963, moving the 1964 integration step to July, the 1965 draft step to late summer, deaths in service. These change every
     label, so each gets its own opt-in switch and its own A/B. For the curves, re-time and hold the yearly total; don't add to it.

## 8. Order

| Phase | Content | Needs |
|---|---|---|
| **E0** | The table, headlines, delivery, save, checks | Nothing |
| **E1** | **1960:** payola from hearings to law, the election bet, the portrait | E0 |
| **E2** | **November 1963**, with five holder scenes | E0, E1's portrait |
| **E3** | The deck (start with a **5-card slice** right after E1 to validate pacing, then expand to ~20 cards) and the topical record (with rush acetate) | E0 |
| **E4** | The draft: notice, midnight wedding, deaths in service (`--enable-service-deaths`), lottery | E0 |
| **E5** | The R&B page, then its disappearance | A new trade-paper page |
| **E6** | 1964-69: the Act, the cities, 1968, FM, Rolling Stone, festivals, buyouts, the Moon | Touring phase 5 (`HardRoadRules.cs`) for the Act |
| **Buyouts** | The suitor (dinner, support, squeeze); buying small labels stays **post-Invasion** | E0 |
| **With the Invasion** | Triggers, the holder's warning, Sunday night, the fight | The Invasion expansion, with the wave made responsive |

E1 comes first because every run passes through 1960, while few test runs will reach 1963. A 5-card slice of E3 right after E1 tests pacing against the ~59 empty days in the first 182 days before investing in Nov 1963's five custom holder scenes.

**Minimum slice to unblock the British Invasion expansion:** E0 (table + trigger bus + priority arbiter + save) + the non-single Conviction evidence hook + the de-dated British lean with anti-weakness clamps. The Invasion does not need to wait on E1–E6.

## 9. Author's answers (2026-12-23)

1. **Names.** Public history and outlets are real, musicians invented. Events use the sim's own acts, titles and labels wherever they can.
2. **Changing history.** Only as far as the music industry could have. A very skilled player may blunt the British Invasion or the late-decade
   buyouts. Both are triggered by the sim, though history may give them a push. A Beatles-level act need not appear.
3. **Tone: as dark as Disco Elysium.** The holders are pastiches of the decade's worst businessmen, and the Label Man isn't having a good time.
   Working rule:
   - The holders can be monstrous about *anything*, King and the draft included. The joke is always on them.
   - The victims are people, never the punchline.
   - The Label Man isn't clean either: the ugly option is offered, it often pays, and nobody stops him. The voices are the ones who have to live there.
   - The touring directive's rule (no slurs, no graphic scenes) stands unless changed.
4. **Drafted members can die**, at rates from the historical figures (§4).
5. **A memorial record** costs you only if it's done badly, judged by group, by where you're based and by how the label is seen (*Outcry*, §4).

## 10. Sources and checks

- Payola law: [Public Law 86-752, 13 Sept 1960](https://www.govinfo.gov/content/pkg/STATUTE-74/pdf/STATUTE-74-Pg889.pdf). Penalties not yet read from the statute.
- R&B chart gap: [Billboard R&B number ones of 1963](https://en.wikipedia.com/wiki/List_of_Hot_R%26B_Singles_number_ones_of_1963),
  [uDiscover on its return](https://www.udiscovermusic.com/stories/temptations-top-returning-billboard-rb-chart/). Last chart 23 Nov 1963; back 30 Jan 1965.
- FM rule: [Wikipedia](https://en.wikipedia.org/wiki/FM_Non-Duplication_Rule), [1966 trade news](https://mcrfb.com/?p=42401). Sources disagree on
  the first effective date (October or December 1965); the 1966 item gives 1 January 1967.
- Marriage order: [History.com](https://www.history.com/articles/vietnam-war-draft-avoiding),
  [UNO exhibit](https://unodigitalhumanitiesprojects.omeka.net/exhibits/show/vietnam-draft-1964-1973/1965).
- Deaths in service: [National Archives casualty statistics](https://www.archives.gov/research/vietnam-war/casualty-statistics) (by year; 17,671 Selective
  Service of 58,220). Inductions: `Data/DraftInductions.csv`.
- November 1963 radio: [reactions to the assassination](https://en.wikipedia.com/wiki/Reaction_to_the_assassination_of_John_F._Kennedy).
  Memorial album: [History.com](https://www.history.com/this-day-in-history/jfk-memorial-album-sets-record-for-sales).
- Excise repeal: [Public Law 89-44, 21 June 1965](https://www.govinfo.gov/content/pkg/STATUTE-79/pdf/STATUTE-79-Pg136.pdf).
- **All other dates are from memory.** Check each one when its event is built.
