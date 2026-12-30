# All Told

## Procedural conversation in Label Man

**Design proposal · DJ calls first** &nbsp; / &nbsp; [Play the two-call reading](AllTold.html) &nbsp; / &nbsp; [Runtime contract](#runtime-contract) &nbsp; / &nbsp; [The writing room](#the-writing-room) &nbsp; / &nbsp; [Beyond radio](#beyond-radio) &nbsp; / &nbsp; [Build order](#build-order)

The best review of this system would be somebody on a forum asking how to get Len back on the phone. Somebody else replies, *Who the hell is Len?*

For who picks up, why you'd call without a single and what a refusal closes, see [Who gave you this number?](RadioTelephoneDesign.md). Its access rules apply to the proposed telephone redesign. The matched gameplay checks below isolate the earlier writing pass.

Imagine Len as an ordinary generated disc jockey. His name, station and record below are examples. No writer gets to put his ID in a condition. The reading is a standalone script with fixed outcomes. The system described here is proposed work.

### Week 18 · The record has sold 312 copies

> **YOU** &nbsp; Have you got a pencil?
>
> **LEN** &nbsp; Have you got a figure?
>
> **THE SUIT** &nbsp; Three hundred and twelve. Say it without the word “only.”
>
> **YOU** &nbsp; Three hundred and twelve. All told.
>
> **LEN** &nbsp; I'd love to have a station in All Told.
>
> He tries it out.
>
> **LEN** &nbsp; Good evening, All Told.
>
> **LEN** &nbsp; All right, I'll put it on. Give the mayor my best.

*Len puts “Borrowed Car” into light rotation. You just staked your word on what it sells in the next four weeks.*

### Week 22 · The record has sold 329 copies

> **LEN** &nbsp; What's the population?
>
> **THE SUIT** &nbsp; You can give him the big number a second time. He'll do the subtraction.
>
> **YOU** &nbsp; Seventeen more, Len.
>
> For once you get to hear a radio man take a whole breath.
>
> **LEN** &nbsp; I had a little thing worked out in case you gave me the grand total.
>
> **YOU** &nbsp; Let's hear it.
>
> **LEN** &nbsp; No, it was mean.

*He won't take another record on your word. You can still offer to buy time.*

### Same call · Change one decision

Before giving him the figure, ask **“Would you play it if you were the only one listening?”**

> **LEN** &nbsp; I have a station like that. It's in my car.
>
> **YOU** &nbsp; Does it play my record?
>
> **LEN** &nbsp; I'd go round the block to hear the end.
>
> **THE EAR** &nbsp; There. Hang up. You've got what you called for.
>
> **YOU** &nbsp; We sold three hundred and twelve. Everywhere put together.
>
> **LEN** &nbsp; I'll put it on. If anybody asks, it was the three hundred and twelve.

Same argument. Same roll. Same seventeen sales. Four weeks later, you have a different question available.

> **YOU** &nbsp; Would you still go round the block?
>
> **LEN** &nbsp; Yes.
>
> **LEN** &nbsp; I wish you'd called just to ask me that.

The player's choice was whether to risk learning that **a man can still love your record after he's stopped trusting you**. The market supplies the ending. The conversation supplies something you can lose besides money.

---

## The bet

Give every ordinary contact three rights. **They may want something from the player. They may dispute what the player thinks just happened. They may bring it up first next time.** Even a one-line refusal can exercise all three.

Take the ambition of *Disco Elysium* seriously at the level of play. Your own faculties can make you ridiculous. An apparently sensible question can be indecent. Failure can take you somewhere worth going. The particular pleasure available to Label Man is that a man can make a joke in April and the entire record business spends May writing the punchline.

The unit we pay writers for is **an exchange with a future**. A whole exchange fits on an index card. It contains a pressure, a question, several ways to answer it, and what those answers license someone to say later. We compose at the level of intentions and replies. A writer owns the timing inside the exchange, including where to stop.

The long game is ten years of acquaintance. On call one, I learn how this person makes a decision. By call five, I know which question they're about to ask. By call twelve, they know which part of my answer to distrust. When the station changes hands or the jock loses the chair, I should feel the cost of having to explain myself from the beginning.

## Why the calls go thin

The existing [DJ directive](RolodexDJDirective.md) has the right foundation. A line reveals a fact, expresses a motive or performs an action. The current implementation has much richer facts than its speakers get to use.

| What the player hears | What the code does today | First change |
|---|---|---|
| “That dance record joke again.” | [RolodexFragments.Pick](../Systems/RolodexScene.cs) has 19 openings. On a cold, unserviced first call to a Tastemaker with no advocacy, the novelty-record crack wins outright on specificity. Adding ten general greetings wouldn't help. | Let a question, a returning obligation or the player's own first line replace the greeting. Track recent jokes across the whole desk. |
| “Here come the four reports.” | [OpenBeats and PassiveReads](../Systems/PlayerDesk.Rolodex.cs) front-load the available voices, then explain the situation. Many variants are stable by DJ and slot. | Let a voice interrupt at the decision its evidence illuminates. Let the other three keep quiet. |
| “I know what happens after I click.” | [ChooseApproach and PlayCounter](../Systems/PlayerDesk.RolodexVerbs.cs) give a negotiated ask one objection and one counter. The player's pitch is often summarized. A later pass can get a count in parentheses. | Preserve the counter and its cost. Put actual words in the player's mouth. Allow a question back, and let the answer change the remainder of the exchange. |
| “He doesn't seem to know his own job.” | The last resort in `PickObjection` rolls between full playlist and unknown act. The seven generic success fragments are picked before the personal pitch splits into direct spin or advocacy. A night shift can promise midnight on a meeting-only win. | Separate mechanical routing from speakable evidence. Write the answer against the actual result. |
| “I thought we settled this.” | [RolodexEntry](../Systems/RolodexEntry.cs) persists passes, debts, appointments and pending records. Settlement removes the pending row. A log string can outlive the structured reason. | Preserve one small, typed account of what was said and how it came out. Never parse the log. |

There are 27 pushback lines across ten objections. A third way to say “no local audience” buys seconds. Having to decide whether to give this particular man a number he can check buys a relationship.

## The playable grammar

### 1. Decide who needs whom today

At connection, look for unfinished business between these people. At each new ask, look again for the selected subject. Choose **one** matter that can change this exchange. A greeting can be the entire scene if the player gets what they needed.

| Shape | When it earns the floor | Example first beat | Where control goes |
|---|---|---|---|
| Straight business | Familiar voice, no material change | “Same side?” | Approaches immediately. A blocked pitch carries the existing reason. |
| He called you | A real mailed-record response | “Who do I tell them you are?” | Keep the incoming reason. Let the player choose how to pitch. |
| A correction | A failed promise or settled stake is ours to answer for | “What's the population?” | Answer, avoid it, or go straight to business. The settlement already stands. |
| A private opinion | He likes a side he cannot put straight on | “You want my answer or the station's?” | Take the optional question or use a counter now. |
| A reversal | The exact side he passed on has new evidence | “You're trying me again. What have you got?” | Player supplies the change. No clairvoyant sales figure. |
| A favor | A real debt is spendable | “Are you calling me up to be nice, or is this it?” | Cash it, make an ordinary ask, or leave it standing. |
| Two people being polite | No pressing, no release, or no leverage | “How do you spell the label?” | Follow the courtesy, acetate or departure path. No obligatory negotiation. |

These are alternatives. If the return concerns a mailing and a debt is due, keep the mailing first and hold the debt for the next eligible opening. A hard restriction always remains visible beside the affected action, even if it loses the opening. A missed connection gets useful shift or callback information and no invented dialogue with the DJ.

### 2. Give the player a question worth asking

In addition to the real options, sometimes offer **one turn off the business at hand**. It can test a motive, invite honesty, answer a memory or sit through a silence. It occupies one slot per connection, including “keep talking” and record changes. Pick the question at the moment the player can use it. No submenu of lore.

* **Ask for his own opinion.** The player gets the difference between taste and authority, at the cost of leaving the salesman's joke undiscovered. The next line can distinguish being liked from getting played.
* **Let him finish.** On a returning pass, a Regional jock can say “I was going to ask who else had it.” The verified survey, if available, now answers a question he actually asked. If the player has no proof, the lie still carries its warning.
* **Give him the smaller number.** After settlement the player can volunteer the increment, quote the cumulative figure with its scope, or decline to discuss it. He can hear evasion in a perfectly true answer. He cannot charge a second penalty for the same flop.

This is a choice about intimacy and disclosure. The small print says *Ask privately · no added time · replaces the other aside*. The fiction remembers the response and can open a later line unavailable on the other path. Never attach an invisible persuasion bonus. A player who cuts straight to business has every legal economic action. If the aside never changes a subsequent reply, question or disclosure, cut it.

An aside can contain one compact back-and-forth, with the player's words visible in the option. Don't silently author a second decision for them. At the return, “Seventeen more, Len” can lead to a short **Hear the joke / Go to business** closure. It cannot open a second topic. Give the other person the power to leave a question unanswered.

### 3. Answer the sentence the player actually said

Keep the subject, the claim and the intent of the last spoken move. First choose what the reply *does* to that move. Then choose the wording. A result supplies the boundary, seldom the entire answer.

| Player move | The DJ can do this | An earned reply on a pass |
|---|---|---|
| Cite cumulative sales | Grant the figure, dispute its relevance | “Now, if I could get all three hundred and twelve of them to move here.” |
| Cite a real trade pick | Transfer the risk back | “When they start signing the log, they can pick the records.” |
| Concede rough production | Accept the admission, refuse the inference | “Well, I'm glad we got to hear the same record.” |
| Offer a false survey and get caught | Ask for the one detail the player can't supply | “Give me the call letters.” *You let the line sit.* “That's what I thought.” |
| Withdraw after asking his opinion | Protect the distinction | “You can call and ask me that again.” |

Keep an unanswered question in the live scene until answered, deliberately dodged, withdrawn or interrupted. A reply to a claim about sales must take up the figure, its scope, the speaker's credibility or the refusal to answer. It cannot jump to a canned joke about production. An outcome that lacks a matching reply can always use the plain factual result.

### 4. Let the player become somebody

Save the last few things this person has heard the player **do**, including the times they could have pressed and didn't. Two distinct resolved asks where you led with a trade pick can license “Who's writing your copy this week?” A third encounter where you concede instead lets them notice the break. “Oh. That's *you* talking.” Consume that recognition once. Two clicks on the same ask count once. If the pattern has aged out, let it go.

The player can cultivate a different self with each person. A DJ who caught me lying knows that. My drummer doesn't. If I get a name through an introduction, the new contact knows who sent me only when the introduction supplies that provenance. Reputation travels by an actual event or stays put.

## Casting a generated person

Use [Deejay](../Systems/Radio/Deejay.cs) for the person, the station for the limits of the job and the history for the kind of relationship. Pick a stable **way of speaking** within the archetype using a keyed choice on speaker ID. Store the selected delivery ID at first contact. It governs turn-taking, what someone avoids saying, and where they put the knife. It has no effects on taste, greed, station rules or dice.

| DJ | Needs to protect | How they handle a weak local case | What changes with closeness |
|---|---|---|---|
| Personality | Command of the conversation | Makes an audience out of you. “Good evening, All Told.” | Drops the announcing voice before saying something that costs them. |
| Tastemaker | The right to have heard it first | Withholds the compliment. “You didn't call to ask me how many it sold.” | Admits what they liked even on a pass. |
| Company Man | A decision they can defend | Rehearses your case in the third person. “He says three hundred. They're going to ask me where.” | Tells you which part they couldn't defend. |
| Hustler | A fair return as they understand it | Lets you improve the offer. “That's your end.” | Names the price early, including when it's too hot to talk money. |
| Regional | The dignity of knowing this place | Narrows the map. “How many could walk here?” | Risks being first to admit the town is changing, if it is. |

**Cast against the obvious reading.** A greedy jock can hear beautifully. A loyal one can refuse you in six words. A Company Man at a truly autonomous station can tell you “I suppose that makes me the man upstairs.” Role suggests a pressure. Live evidence decides whether it applies.

Give each pilot archetype two distinguishable speakers. Len performs. Another Personality, Ray, tries to make *you* perform. He feeds you the opening words of an advertisement and waits. Same traits, same proof, same direct add.

> **RAY** &nbsp; Ladies and gentlemen, by popular demand in—
>
> **YOU** &nbsp; Three hundred and twelve copies, all told.
>
> **RAY** &nbsp; See, I leave you a place to put the name of a town and you put a number in it.
>
> **RAY** &nbsp; I'll play it. Leave the introduction to me.

Use period objects as things people do business with. A log has a signature. A label has room for very few names. A sheet can change who controls a man's show. When autonomy crosses the direct-spin boundary, a formerly independent DJ who **actually put your previous side on** can say “Last time I told you yes. This time I can tell you I'll ask.” That is how the player hears an era end.

No spelling accents for class, region or race. Never infer sexuality, biography, hardship or family from a portrait or name. If a shop's access rule is the reason for a refusal, identify the gatekeeper's exclusion. Don't turn it into a claim that the audience dislikes the music. Keep authored people, holder revelations, deaths and other protected scenes under their own direction.

## Four people in your head

Follow the temperaments in [Inner Life §5](LabelManInnerLifeDirective.md#5-the-voices). Each voice wants the player to do something. Its strongest temptation is often a professionally excellent way to behave badly.

| Voice | Evidence it owns | Temptation | A line with work to do |
|---|---|---|---|
| Ear | A strong hook under a cheap cut | Take private admiration as payment | “He likes it. You could stop here and have had a very good day.” |
| Street | Low acceptance, positive momentum | Mistake the first stir for a crowd | “Listen to him say ‘yet.’” *Only after an actual ‘yet’.* |
| Suit | Total units versus units since the stake | Win by choosing the denominator | “He's asked you two questions. Fortunately they sound exactly alike.” |
| Fixer | An unspent favor and a narrowing opportunity | Spend a friendship to avoid a small embarrassment | “He's about to do it for free. Keep your hand off the favor.” *An inference, never a promise.* |

Normal budget is zero or one interruption. Permit a second when two available voices recommend incompatible **available** actions. Place them at the fork. On a favorite side with an outstanding debt, the Ear wants a personal pitch, the Fixer wants to collect. If the player spends the favor and never asks for an opinion, the Ear can get the last word. *“Well. We'll never know if he liked it.”* Only if the record hasn't already received a verdict.

Keep effective scores, fatigue, preoccupation, conviction status and existing bluff gates with their owners. An instinct can misread a motive in its established uncertainty band. It cannot misstate cost, invent a checkable fact or change a bluff into an honest option. A silent voice stays out of the transcript. Keep material already earned through the old passive reads available on demand under **What you noticed**, with the same visibility checks. Opening that fold is a pure read.

## How to get that scene without scripting Len

### What each party knows

The desk makes a small immutable snapshot from [BuildCallContext](../Systems/PlayerDesk.Rolodex.cs), current legal options, relevant events and the last turn. Pass values and IDs, never mutable station or record references, to the dialogue selector. Each piece of evidence has a subject, source, time, scope and permitted speakers.

| Evidence | Who may use it | What it cannot prove |
|---|---|---|
| 312 cumulative copies with a weak current week | Player and eligible Suit. DJ can repeat the total once told. | Local sales, a request, a chart position, or declining lifetime sales |
| A serviced release | Station and player know a copy was sent | That this person listened. Use an established listen or let them hear the side in the exchange. |
| Low autonomy and high listening score | Station authority is real. Liking it is a personal judgment after hearing it. | A specific angry manager, an actual memo, a booked hour |
| Callback from a mailed side | The caller knows which side and why they rang | A pitch was won, a spin took place |
| “It's moving elsewhere” without proof | Player may say it only via the marked bluff | A fact other people can repeat as verified, even if the bluff lands |
| An expired appointment | Both parties know the missed arrangement | Why it was missed or that a different employee waited |
| Four-week sales settlement | The desk owns the dated delta. The DJ can react to how the stake worked out. | Exact private units before disclosure, or evidence the station caused those sales |

Keep **facts, claims, interpretations and stage directions** separate. A person can joke, rehearse an imaginary station ID, take a breath or evade an embarrassing question. Those are acts performed *now*. A fictional caller requesting the record last night would create evidence about the market. Reject it. Write around absent detail. A rough recording doesn't identify a bad drummer.

### One fixture, traced

1. A serviced A-side called “Borrowed Car” fits the format and isn't on the playlist. Len is a Personality with a performer's delivery. A prior acetate listen got a favorable verdict on this same recording. Capture that verdict at `ResolveAcetatePlay` for the pilot. The current `acetatesPlayed` list alone only proves he heard it. Autonomy is **0.50**, suspicion low, no debt, burn or active advocacy. Greed is low. Production is above the roughness gate, regional acceptance adequate, recognition established. Current sales support is 0.25. This yields `NoSalesSupport`.
2. The player selects a personal pitch. Effective Suit 5 can honestly cite 312 units. Ear 4 can appreciate a private verdict. Cash below $150, no trade pick, no applicable conviction, Street below 3 and no out-of-region proof leave the numbers, a marked survey bluff, pressing and withdrawal. The proposed personal question sits beside them. The reading starts here.
3. Saying the number directly can set up the imaginary town. Asking for his opinion first establishes the car instead. Both honest paths dispatch `SuitNumbers` **once**. At 312, its existing addition is `0.16 + min(0.14, 312 / 4000) = 0.238`. The aside adds zero. The fixture holds the pitch roll at a win. A real pass still needs a reply to the claim.
4. The station adds it in light rotation. The desk grants two weeks of advocacy, updates rapport and stakes the record at 312. Only the confirmed add licenses “I'll put it on.” Neither the good ear nor a night shift warrants “tonight at midnight.”
5. Four chart weeks later, [ProcessRecordMemories](../Systems/PlayerDesk.RolodexVerbs.cs) measures copies since the stake. Below 40 burns the professional channel, 40–299 is neutral, 300 or more earns a favor. Observe its result once, separately from rotation changes in `ProcessAdvocacyOutcomes`. A hit can vindicate the pitch even if this station never played it.
6. At the next reachable conversation **after** settlement, the old joke is available if it was actually spoken. No new incoming call is scheduled. “Seventeen more” refers to the settlement window. If another month went by, change the question to “How many did we pick up that first month?” or retire it. The pitch lock remains even after a gracious answer.

| Change only this input | Consequence for the writing |
|---|---|
| 612 total at settlement | **YOU** “Population six hundred and twelve.” **LEN** “Good Lord. We're going to need a second stoplight.” The favor is available until spent. |
| 421 total | **LEN** “Still a pretty small town.” No favor, no burn. Leave room for the new business. |
| Same flop, player quotes 329 | **LEN** “Seventeen. See, if I do it, it sounds worse.” He can subtract because he heard both totals. |
| He passed at 312 | No four-week stake. A later 329 alone doesn't reopen a fresh phone pass. At 468 the 50% increase qualifies. “What have you got this time?” No callback to an imaginary town that never aired in the conversation. |
| He caught the survey lie | No sales joke and no ordinary pitch settlement. Preserve the caught-bluff consequence. Next time, “Start with the call letters.” |
| A new lead DJ answers | No town, no car, no first-person grudge. Station facts can survive a change of chair. |

**Now let the job change underneath him.** In [StationNetwork](../Systems/Radio/StationNetwork.cs), normal generation starts at 0.50 or 0.85 with ±0.05 variation. The Boss conversion drops autonomy to 0.10 and turns a Personality into a Company Man. Keep his delivery recognizable by preserving his original speaking habits across that change. Update his incentives immediately. On a later serviced side, `ManagerHeat` now outranks weak sales. Give him a legal counter such as a real trade pick. On a win he can say “I'd like to put it on. They let me put it on the table.” Show three weeks of advocacy and leave airplay undecided. Don't force the sales exchange through the new gates. At a generated station, a test fixture in the apparent 0.40–0.45 gap between manager pressure and direct spins would miss this whole problem.

### Ordinary days have to work too

**First contact, no product.** A short introduction earns its one existing benefit. Save the label name as known through the existing flag. A later acetate reaction can make the first exchange worth remembering.

> **YOU** &nbsp; I wanted you to know the name before I ask you for anything.
>
> **DJ** &nbsp; Say it again the way I'd say it on the air.
>
> **YOU** &nbsp; Candlewick Records.
>
> **DJ** &nbsp; Candlewick. Easy enough.

On a later favorable acetate listen, put the name at the *end* of the sentence. “That one's on Candlewick.” If the format excludes it, “I can say the name all right. I can't play that here.” Hearing the acetate earns no service, advocacy or airplay. An introduction alone doesn't license the pronunciation callback.

**A promise, in person.** When the real offer to bring a copy is available, let a DJ say “Bring it yourself. I want to see how big a hit you think it is when you have to carry it.” A kept appointment needs only “Heavy?” On expiry, “You know what's funny? I could have had it through the mail.” Use the actual appointment consumption or expiry event. A casual promise to send a copy doesn't create one.

**Nothing new.** The day after an ordinary pass, same side, no change. “You got something else?” One sentence. Leave the old pass reason on the disabled pitch and let the player switch sides or end the conversation. The silence here is what makes the uninvited question in week 22 feel different.

### What the twelfth call sounds like

Use a small sequence as a regression test for the whole design. Start with a DJ who regularly lets the player finish a sales pitch. Over time, remove more of the pitch.

| Encounter | What has happened | What survives on the page |
|---|---|---|
| 1 | First introduction | “Say it again the way I'd say it on the air.” |
| 3 | A second genuine trade pick is quoted | “Which column?” *You tell him.* “I hate that paper.” |
| 5 | Two different records pitched on the authority of the trades. This time the player asks for a personal judgment. | “Oh. You're asking *me*.” |
| 8 | The DJ took a chance, the record moved and the favor is still live | “Before you start, I remember.” |
| 9 | The player used the favor on another artist | “We're square.” |
| 12 | The station converted. The player cites the same paper on a new side. The DJ now has to make the case at a meeting. | **DJ** “Which column?” **YOU** “I thought you hated that paper.” **DJ** “I do. I need to be able to point at something.” |

For the last exchange, require an active pick, the earlier question and a recorded dismissal of the trades. If the dismissal never happened, offer “What do you need it for?” instead. If there was no pick, let the DJ ask what else there is to show. If the station never converted, the whole exchange stays in the drawer. A repeat earns its place when the player understands why the same words mean something different.

## Runtime contract

### Keep the owners small

The proposal adds a pure planner, authored exchanges and compact conversational history. It needs no network, model inference, per-week scan of idle contacts or simulated private life. A procedural NPC gets authored attention because the game recognizes their situation.

| Owner | Responsibility |
|---|---|
| [PlayerDesk](../Systems/PlayerDesk.RolodexVerbs.cs) and each scene's existing service | Legal verbs, payloads, gate reasons, bluff truth, time, money, roll, writes and settlement. Publish a typed account of what happened after commit. |
| Proposed conversation planner | Read an immutable snapshot, filter, choose an exchange and realize complete lines and choice labels. Return IDs and reasons alongside text. Pure and deterministic. |
| [RolodexCall](../Systems/RolodexCall.cs) | Keep the active ask, last move, unresolved question, optional turn used, chosen lines and call-local exclusions. Append to the existing transcript once. |
| [RolodexEntrySaveData](../Systems/RolodexEntry.cs) and player desk save | Personal history on the contact, shared exposure history on the desk. Persist on committed events, never panel reads. |
| [PlayerDeskPanel](../UI/PlayerDeskPanel.cs) | Render the existing transcript and options, including accessible small print, focus and scroll position. Dispatch an option ID. No line selection or writes on redraw. |

Keep `CallStage` intact. A question is a small pending exchange under Open or Pushback. A response after resolution may close that exchange before continuing. Existing Band Room and other consumers of the stage enum stay independent.

```text
connect or accept incoming → capture reason → commit opening once → Open
Open → approach → immediate result OR mechanical objection → Pushback
Open or Pushback → optional exchange → same stage, same pending ask, aside used
Pushback → back off → Open                 preserves words already spoken
Pushback → valid counter → desk resolves → render actual result → Resolved
Resolved → continue → rebuild facts → Open                    no second hello
any legal departure → close live scene                         no free resolution
later domain event → update corresponding memory               no popup required
```

Refresh options against the live owner before accepting a click. Bind each command to connection, ask revision, subject, side and option ID. Reject stale or duplicate commands before spending time, changing the transcript or taking a draw. Switching records invalidates subject-specific offers and unresolved questions. Allow it at Open, otherwise withdraw the ask first. Preserve medium and consumed asides across `SetCallRecord` and `ContinueCall`. If a DJ disappears, handle the interruption through the desk. No synthesized consent.

Return a result containing the **effective** action, check outcome, actually applied effects, relevant durations, subject and reason. `lastSucceeded` alone is insufficient. A counter can turn a pitch into an ad buy or payola, a winning roll can meet insufficient cash, and a successful acetate action can get a cold artistic verdict. Only report a new add when [PlayerSpinNow](../Systems/Radio/StationNetwork.cs) confirms one. Check current rotation before claiming it was already on. A flip has its own key and never promises plug-side demand.

Preserve the original objection and its counter set in the first pass. If the random catch-all says `PlaylistFull` without capacity evidence, ask “What do I take off for it?” If a recognized act draws `UnknownArtist`, ask “What's the case for this one?” Separate the fallback route in the debug trace. Don't secretly rebalance the negotiation to solve a writing problem.

### The memory budget

| Lifetime | Proposed storage | Retirement |
|---|---|---|
| Live connection | Spoken moves, claims with scope, selected subject, turn budget, revision, exposed IDs | Discard with today's live call. Never regenerate spoken text. |
| Outstanding commitment | Optional stable link and motif ID on the existing pending pitch or appointment. Include a unique sequence for multiple stakes on the same side. | Its owner settles, keeps, supersedes or expires it. No second timer. |
| Personal history | Last 8 significant episodes per player and speaker, including up to 2 reserved for recent unacknowledged settlements. Record event ID, week, station, subject and side, move, disclosed value and scope, result, motif, acknowledgment. | Prefer evicting acknowledged routine events. Age out routine references after 12 weeks and significant returns after 26. If full, drop the oldest unreserved recollection. Never evict gameplay debt. |
| Wording history | Last 16 exposures per speaker and 48 across the desk, plus a small set of once-per-career set pieces | Rings roll forward on newly delivered dialogue. Once-only IDs are bounded by the authored catalog. |

Numbers here are starting budgets. Keep the semantic history independent of line IDs. A settlement is something that happened. A joke is one optional way to address it. The history cannot grant or clear a burn, favor, spin, appointment or relationship point. Enforce identity on both speaker and station for private station business. Use stable person IDs elsewhere. Missing subject, changed speaker or retired content ID falls back to safe current business.

Append the seed of a motif only after both halves actually landed. An offered line, an unanswered phone, previewing a card or switching records before delivery establishes nothing. A spoken lie records *claimed*, a caught lie *caught*. If a person heard a lie and the desk never detects it, they don't know. On a later appearance mark a return acknowledged when the player answers, explicitly defers or leaves. No demand to exhaust dialogue before hanging up.

Old saves load empty exposure and episode lists. Honor existing obligations as recorded. Don't reconstruct jokes from log prose or infer who made a promise from a station balance. Observe settlement even when the player never calls back. Keep display strings localizable and references to deleted records safe. Add round trips to the existing conversion in both directions.

### Selection and repetition

1. **Hard filter.** Index by scene, moment and intended move. Require subject, side, medium, era, fact scope, speaker knowledge, legal option or committed result, voice availability and all text bindings. Unknown predicates fail closed. A callback needs a real prior exchange and a changed circumstance or an explicit player request.
2. **Choose the business.** Honor mandatory authored interruptions and the incoming reason. Then prefer an outstanding question, a newly settled personal stake, evidence that changes an earlier answer, a tension between two live facts, finally straight business. Tie by exact subject, newest event, stable ID. Save unused candidates for later only while still true.
3. **Choose a delivery.** Exclude any already used line in this call. Cool exact lines for eight connected calls with this speaker, distinctive images and joke families for twelve desk encounters, and identical discretionary sequences for the next two encounters with that speaker. A deliberate return has its own ID and requires the seed. Reserve the imaginary town for one pair per career. Count the premise even when the wording differs.
4. **Rank what survives.** Pilot scoring gives 4 for answering the last move directly, 3 for the person's delivery, 2 for a relevant relationship change and 1 for a fresh form. Break ties by highest [Phrase.Unit](../Systems/Naming/Descriptors/Phrase.cs) over stable scene key plus candidate ID. Sort ties ordinally. Do not count tags. A broad, good answer can beat an overused specific one.
5. **Run out gracefully.** Drop the optional flourish, allow a different delivery in the same voice, then use a concise literal acknowledgment or omit an optional beat. Essential costs, restrictions and outcomes have plain, repeatable copy. Never relax truth, ownership, medium or bluff labels. Track exhaustion even when the fallback reads well.

Key each event by saved career identity, speaker, committed connection ordinal, ask ordinal, subject, side, moment and content revision. Repainting, reading a disabled option and toggling records cannot advance the ordinal. Commit exposure with transcript append, never candidate enumeration. A full candidate trace belongs in developer tools only.

**Simulation randomness needs an explicit migration.** Today's fragment tie breaks call [GameRandom](../Systems/PcgRandom.cs), and `Resolve` rolls for an exit. Removing those draws can move the very pitch being described. First run the planner beside the unchanged path. For a matched pilot, let the existing path consume its original draws in their original positions and replace only the presentation, including handling suppressed exits. Freeze the legacy pools during comparison. New choices, previews and writing use zero global draws. Remove legacy presentation draws only at an explicit simulation version boundary with fresh baselines. Don't promise identical old seed trajectories across that cut.

## The writing room

Use the precedent of [SceneDialogue](../Systems/SceneDialogue.cs) and [radio courtesy lines](../Data/radio_courtesy_lines.json). Add a separate, validated exchange format. Keep the existing slot reader available for simple descriptions. A proposed `Data/radio_exchange_lines.json` fits the current [export filter](../export_presets.cfg). Check a packaged build as well as the editor.

A writer starts with a question on paper. *What number is this person hoping I won't ask for?* Write the dry pass first. Then a reluctant yes, a way out with dignity, one extravagant possibility and the one future sentence that makes it worthwhile. Here is a proposed excerpt for a post-result exchange. Code binds the values, validates the move and commits the memory. The file has no executable predicates or write access.

```json
{
  "id": "radio.sales.town.add.v1",
  "moment": "after_result",
  "delivery": "performs",
  "requires": [
    "subject.serviced_a", "move.suit_numbers_honest",
    "move.wording.all_told", "result.added_to_rotation",
    "units.small_town_range", "speaker.can_address_audience"
  ],
  "family": "imaginary_town",
  "allowance": "once_per_career",
  "lines": [
    ["dj", "I'd love to have a station in All Told."],
    ["direction", "He tries it out."],
    ["dj", "Good evening, All Told."],
    ["dj", "All right, I'll put it on. Give the mayor my best."]
  ],
  "remember": "town",
  "returns": ["town.grew", "town.held", "town.stalled"]
}
```

The chosen counter must work on its own if this result never comes. Give “all told” a plain pass and an ordinary yes. Only the performed station ID plants the town. Use a pilot range of 201–999 for the setup. A later growth joke requires a credible new size. A translator may replace the entire linked premise. If the locale lacks a complete set, choose the plain family before displaying the option.

**Writer's preview.** Pick a contact, repeat the same ask twelve times, advance or freeze the world, change just one fact and pin two transcripts side by side. Show suppressed material and why. For example, *midnight promise rejected · meeting only*, *round the block rejected · listen unconfirmed*, *town rejected · player never said all told*. One click should find the nearest reachable setup for a line. Flag unreachable content instead of weighting it higher.

Lint duplicate IDs, unrecognized predicates, missing tokens, mismatched sides, absent return targets, duplicate premise families, impossible conjunctions, missing plain replies and choices with no resolver. Validate spoken dependencies across the entire exchange. Human review still owns comedy, period diction, implication and the unwanted promise hiding inside a clever line.

**Pace.** Fit a routine call in the current paper transcript. Target 45 spoken words before a consequential choice, under 90 for a routine exchange and up to 180 for an earned return. No typewriter delay. Pin new speech and the next choice together. Keep plain text for speaker, voice, bluff, availability, time and cash. Let a returning player collapse prior asks. Keep existing odds legible as pre-counter odds and explicitly surface a forced no-spin result on an unserviced ask. Don't show a persuasion percentage as a chance of airplay.

## Beyond radio

Share the questions *who knows this, who wants what, what did we just say, what actually changed?* Let each place keep its own rhythm, history owner and decisions.

### The record shop · The person who has to look at unsold stock

[CounterPassReason](../Systems/PlayerDesk.RecordShops.cs) can distinguish fit, access and airplay. With a prior airplay objection and a newly confirmed local spin, allow the player to cite the station. Make the clerk answer it even when the next live shop decision still refuses the order.

> **YOU** &nbsp; You said come back when it's on the radio.
>
> **CLERK** &nbsp; I did.
>
> **YOU** &nbsp; Well, it's on the radio.
>
> **CLERK** &nbsp; Sure. They can play it once and take it off. Where do I put it?

That last line needs a real customer-fit refusal. If the clerk takes stock, try “You got me. Put 'em here.” Let the existing order supply the quantity. Confirm the clerk actually invited a return before quoting them. A station's advocacy never supplies a spin. A refusal based on access gets its own direct treatment.

### The Band Room · Whose name fits on a label

Take a real [song request](../Systems/PlayerDesk.BandRoom.cs) from a member with no credited originals. Use the member's [existing voice](../Systems/BandRoomScene.cs).

> **MEMBER** &nbsp; Do you have to buy your own record to see the other side of the label?
>
> **YOU** &nbsp; You want a song on it.
>
> **MEMBER** &nbsp; I want to turn it over and find me.

On granting the request, keep the actual terms of `GiveThemASong`. If the member later earns a flip credit, let the next encounter open with **“I keep turning it over.”** If it's on the plug side, **“Didn't even have to turn it over.”** If the credit hasn't landed, the promise alone earns neither line. A declined request can recur as a new grievance only if the Band Room creates one.

### The Talk · Someone else knows you lied

[The Talk](../Systems/PlayerDesk.TheTalk.cs) already has a powerful precedent in [delayed bluff discovery](SigningExperienceAudit.md#follow-up-a-bluff-that-lands-2026-11-29). Respect the existing confrontation, saved discovery result and single regard charge. Let the original claimant answer in front of a different spokesperson only if that person is actually present and entitled to know. Give the holdout their own words. Never add a second revelation check.

> **HOLDOUT** &nbsp; Tell it to me again.
>
> **THE FIXER** &nbsp; He wants the second version. That's the one you have to keep straight.

**One record, three points of view** is the expansion test. A station adds it, a shop still passes, a member finally gets a credit. Let all three be right. Start from the same record ID and three independent events. Nobody needs access to anybody else's private conversation.

## Build order

| Cut | Deliverable | Advance when |
|---|---|---|
| 0 · Listen | Record the current eligible pools and real transcript sequences. Gather first calls, rapid desk runs, long relationships, holds, visits, missed connections and returns. | We can replay the same decisions and identify a repeated premise even when its wording changes. |
| 1 · Make the yes mean yes | Observe typed results. Replace unsafe greetings, fallback objections, successes and exits. Add a pure selection trace, exposure history and live-call tests. | Replaying identical commands under the compatibility path leaves all game writes and global draw positions unchanged. No meeting win claims a spin. |
| 2 · Earn a second call | Build the two-call sample generically, including withdrawal, caught bluff, ordinary pass, all three settlements, missing history and a second delivery. Test save/load across the gap. | A player can explain what the DJ remembers, how he learned it and what changed because they asked a different question. |
| 3 · Survive a working month | Cover every objection and every approach with safe basic replies. Add distinctive work for the most frequent situations, both media, incoming mailings, courtesy and flip pitches. | Ordinary calls are quicker to read and an entire desk run survives the tests below. |
| 4 · Leave the station | Adapt one shop refusal, one Band Room request and one Talk confrontation. | The three-point-of-view test works without a shared relationship meter, private knowledge leak or duplicated effect. |

**Pilot writing budget.** Commission ten delivery sketches, twelve reusable exchange premises and six linked returns first. Give every premise a trigger, contrary case, truthful plain version, pass, interruption and retirement condition where applicable. Start with weak sales, rough production, missing service, a returned pass, a favor and the difference between liking and authority. Spend the next writing day on whichever encounter produces the most repeated *premises per hour* in the census. Don't multiply variant counts across all combinations.

### How we find out if it's good

All figures below are proposed targets. The fragment inventory is a source count. No playtest outcomes are claimed.

| Test | Procedure | Proposed bar |
|---|---|---|
| Truth and cost | Force boundary cases at 39/40/299/300 units, autonomy 0.399/0.40/0.449/0.45, service, side, proof, stale options, partial burns, changed DJ, missing records and conviction states. | Zero unauthorized claims, duplicate effects, unmarked bluffs, inaccessible exits or changes to legal economic choices. |
| Replay | Paired action traces on 20 seeds. Repeat previews, redraw, switch sides, continue, reload between calls, cross a week and compare with the compatibility path. | Identical gameplay state and random cursor for identical commands. New prose and extra inspection never change either. |
| Fatigue | Run 100 careers of 30 connected calls. Include ten calls to one person and a run of cold calls to the same archetype. Also report smaller buckets by objection, week and role. | Zero unearned recurring set pieces. Under 5% repeats of optional lines within eight calls. Under 10% exhausted required reply pools. Report omissions and plain fallbacks so silence can't win. |
| Rhythm | Compare ordered speaker, intent and move sequences, stripping proper names. Count consecutive repeats for varied eligible situations separately from identical forced refusals. | Halve repeated discretionary sequences against baseline. No increase in median clicks to complete routine business. |
| Ear test | Give 12 readers shuffled, name-stripped samples from two people of the same archetype. Match a later call to its speaker. Repeat with no catchphrases. | At least 9 of 12 identify the speaker. If they cite only a repeated phrase, rewrite the speaker. |
| Consequence test | After a blind old/new desk run ask what was promised, what actually happened, who owes whom, and whom they'd call with bad news. Repeat a day later. | At least 10 of 12 distinguish advocacy from airplay. At least 8 recall an unscripted person and a specific moment without seeing a card. Collect the actual retellings. |

Review the dullest twenty consecutive calls in every milestone. Read them aloud with the names covered. Cut any line that would be equally good from everyone, that explains a joke the player already got, or that puts the writer's cleverness ahead of the person's need.

**The last test** is a call the player has no business making. The side flopped. There is no favor to collect. They're down to the last useful minutes of the day. They pick up the receiver because they want to know whether he'd still go round the block.
