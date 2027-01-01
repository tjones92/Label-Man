# Encounters: extending the DJ dialogue to everyone else

Audit and proposal, 2026-12-29. Slices 0-4 are built; none has been played yet. It continues
[ProceduralConversationDesign.md](ProceduralConversationDesign.md) ("All Told"), which covers how a line gets chosen. This
document covers how a **situation** comes about.

## 1. Verdict

- **Keep the foundation.** Every DJ line is chosen from real sim state, the player's answers are gated on instinct and on
  truth, and a pitch comes back four weeks later as a debt or a grudge. That is worth copying to every NPC.
- **Don't copy the DJ call's shape.** It is a negotiation: ask, one objection, one answer, roll. Repeated across bookers,
  drummers and lawyers it would make everyone a sales call.
- **The missing piece is knowledge that travels.** No general record says who knows what, so the player can't learn
  something from one person and use it on another. That is what most of *Disco Elysium*'s dialogue options run on, and it can
  be generated here because the sim already holds the secrets.
- **Start in the Band Room, not with another caller.** Band members have the most state and the least conversation.

## 2. How the DJ system works now

| Layer | What it does | Where |
|---|---|---|
| Facts | One context per call: record, station, market, relationship | `BuildCallContext`, [PlayerDesk.Rolodex.cs](../Systems/PlayerDesk.Rolodex.cs) |
| Lines | 120 fragments chosen by condition, outcome, tier and repeat cooldown, with no shared RNG draws | [RolodexScene.cs](../Systems/RolodexScene.cs) |
| Argument | One objection from the worst true fact; counters gated on instinct and truth; labelled bluffs | [PlayerDesk.RolodexVerbs.cs](../Systems/PlayerDesk.RolodexVerbs.cs) |
| Memory | Up to 8 typed episodes per DJ, passes, debts, two kinds of burn | [RolodexEntry.cs](../Systems/RolodexEntry.cs) |
| Exchanges | 18 JSON scenes: 1 after a result, 14 openings, 3 private asides | [radio_exchange_lines.json](../Data/radio_exchange_lines.json) |

## 3. Defects found

**All five were fixed on 2026-12-29**, with checks in PhoneChecks and BandLifeChecks; the text below describes them as found.

Found by reading the code. For the first, I also replayed the selection rule against the shipped JSON. None has been
reproduced in a running game.

1. **A hit's payoff line is replaced by a generic one.** When a pitch sells 300+ copies the DJ owes you a favour. "I remember
   who put me onto it" and "Are you calling up to be nice, or is this the one?" then tie on requirement count, and the tie
   breaks alphabetically, so the favour line wins. The settlement is marked acknowledged, so the hit line never plays. The
   same tie lets "Funny putting a face to the telephone" replace the flop or neutral line on **any** lobby visit, not just the
   first, and lets the Boss Radio line do the same. Only the "All Told" variants escape, because they have two requirements.
   `SelectOpeningReturn`, [RadioExchangeCatalog.cs](../Systems/RadioExchangeCatalog.cs).
2. **A DJ can love a record he disliked, or never heard.** The private aside ("I'd go round the block to hear the end")
   accepts any acetate he has heard, including one he called worse than others. It also accepts a good hook plus good taste
   without checking that the station was sent the record. `likedOrAcetate`, `BuildExchangeSnapshot`.
3. **"Would you still go round the block?" can be about the wrong record.** It needs one earlier private opinion and one
   settled flop, and never checks that they concern the same record.
4. **A bandmate's credit line has no memory.** "Didn't even have to turn it over" plays at every visit where that member is
   credited on the act's latest record, whether or not they ever asked, including an ultimatum. `OpenVisit`,
   [PlayerDesk.BandRoom.cs](../Systems/PlayerDesk.BandRoom.cs).
5. **Looking away from someone's drug use is never remembered.** The choice saves a `substance|` entry that nothing reads.
   The matching affair entry does work: it costs 0.25 trust when it comes out.

## 4. Where it falls short of the goal

| What makes those scenes rich | Today |
|---|---|
| You learn something here and use it there | Mostly absent. The nearest cases are a booker's rival tip and a hidden affair |
| The other person wants something unrelated to you | DJs have traits but no private stake in the conversation |
| You choose what to talk about | DJ calls allow one objection, one counter and one aside |
| Your own head argues with you | All four voices report at the top of a DJ call, before there is a choice to argue about |
| Failing takes you somewhere | A failed pitch mostly ends in "He passed" |
| People sound different | Speaking habits touch 21 of 41 openings and none of the 79 lines after them |
| You speak | The main pitch is a summary: "You tell him about…" |

### The other NPCs

| NPC | State available | Conversation today | Fit |
|---|---|---|---|
| **Band members** | Ego, loyalty, temperament, money, fatigue, partner, strain and its cause, affairs, substance use | 67 fragments; only 2 of 31 verbs get any pushback; memory is mainly one trust number | **Best first pilot** |
| **Bookers** | Room draw over time, who played, who dropped out | One remark, open sets, rival tips | **Best source of knowledge** |
| **Unsigned acts** | Dated regard with causes, holdouts, bluffs found out later | Strong: The Talk already has delayed discovery and a second speaker | Add knowledge from elsewhere |
| **Managers** | Archetype, rapport ledger with causes | Openings and rapport lines; contract talks | Good, second wave |
| **Office staff** | Loyalty, strain, traits, arrears, what crossed their desk | Mostly notices and papers | Good: they see everything |
| **Shop owners** | Stock, balance, passes, burned hype | 35 one-line replies, no player line | Keep short; good witnesses |
| **Syndicate visitors** | Four real triggers, visible check | Three buttons in the Legal page | High stakes, needs a scene |
| **Lien holder's lawyer** | Ledger, standing, five authored holders | Authored sitting | Leave authored; let it read what you know |

Promoters, press contacts and producers were only skimmed, so they are not rated.

## 5. The proposal

### 5.1 A matter: something true that people would rather control

A **matter** is a live fact with a person inside it. It is read from the sim, never invented.

| Field | Example |
|---|---|
| Kind and source | Someone is using; `substanceLoad` 0.42 |
| Whose it is | The drummer |
| Who is hurt | The singer, whose strain cause is Reliability |
| Who could know | People with a real route to it: bandmates, a booker whose room they played, the engineer on the date |
| What each wants | Drummer: not to lose the chair. Singer: to stop carrying him. Booker: his room full |
| What ends it | Load falls, someone leaves, it comes out |

Starting kinds, all backed by existing state: someone using, a secret affair, credit withheld, a bluff not yet found out, a
rival circling, a promoter who shorts, a payment owed, a member about to walk.

### 5.2 Who knows

One small saved list: **person, matter, how they learned it, day, whether you know they know**. Store only what was told or
witnessed; work out the rest from roles. Rules:

- Nobody knows a thing without a route to it.
- A person can hold a wrong belief only if a real event misled them. The game marks it as a belief.
- Telling someone is an act with an author. If the drummer finds out, he can find out it was you.

### 5.3 Moves

Ten moves work with anyone. Each runs through a system that already owns the consequence.

**Ask · Tell what you know · Name your source · Press · Offer · Promise · Lie · Say nothing · Take a side · Leave**

A conversation holds two to four moves, fewer when the person is tired, cold or short-tempered. The limit is what makes
asking about one thing cost you another. No countdown is shown; the person says they have to go.

### 5.4 Shape of an encounter

1. **They open with their own business**, or with what you did last time.
2. **You choose topics.** They come from the matter, from your history, and from what other people told you.
3. **They deflect** if the topic is one they protect. What they avoid is itself information.
4. **A fork.** At most two voices speak, and only if they want different things. This is where a visible check belongs, using
   the existing 2d6 system, so learning a new fact can reopen a failed one.
5. **Both results lead somewhere.** Every failure must change who knows, what they want or what you may ask next.
6. **Someone else may hear about it**, by a real route, and open with it later.

### 5.5 One situation, traced

Sample dialogue. The names are placeholders; every fact comes from state the game holds.

*You ask the booker at the River Lantern how your act is going over. His room's figures have dropped since he last spoke.*

> **BOOKER** People used to stay for them. Lately they drift to the bar.
>
> **YOU** Since when?
>
> **BOOKER** Ask your drummer. He'll tell you the date, if he has it.

*You now know something, and you know who told you. Later the singer comes to the office about "reliability."*

> **SINGER** I'm not saying anything about anybody.
>
> **THE FIXER** Good. Say it for her. She'll owe you the sentence.
>
> **THE STREET** She came here to not say it. Let her not say it.

| You | What happens | Who speaks next |
|---|---|---|
| Say it for her | She drops the act; trust rises; she knows you were asking around | The drummer, if she tells him |
| Name the booker | She believes you at once | The booker, who trusted you with it |
| Say nothing | She leaves still carrying it; strain stays | Her, angrier, or the drummer first |
| Press, and fail | "You don't know. You're fishing." She now knows there's something to find | She asks the drummer herself |

Change one input and the scene changes. If the booker was never met, there is no topic. If the drummer's load is low, the
crowd left for another reason and the booker has no such line. If the drummer is the singer's husband, she isn't there to
complain; she wants to find out what you know. No writer scripted this band.

## 6. What writers still have to write

"Not scripted" can't mean "not written". The system arranges people, facts and moves; the sentences are authored.

- Write **per matter and per role** (owner, hurt party, witness), not per NPC type.
- Each needs a deflection, an admission, a denial, a reaction to being told, and a later callback.
- Speaking habit must affect refusals and admissions, not only greetings.
- If no good line fits, say less. A plain sentence beats a wrong one.
- Deaths, holder reveals and the lien stay authored.

## 7. Build order

| Slice | Work | Go on when |
|---|---|---|
| 0 (done) | Fix the five defects in §3 | Checks cover a hit with a favour standing, a second lobby visit, and mismatched records |
| 1 (done) | Move episodes, exposure history and exchange selection out of the DJ code into a shared core; radio and shops use it | Both behave as they did after slice 0, and existing saves load |
| 2 (built) | **Pilot: "someone is using"**, across one booker, the hurt bandmate and the drummer | You play it on three seeds and get three different stories |
| 3 (built) | Add affairs, withheld credit and undiscovered bluffs; add unsigned acts, managers and staff as knowers | A fact learned from one kind of NPC works on another |
| 4 (built) | Give syndicate visits a scene; let the lawyer's sitting read what you know | The stakes match the staging |

Slice 2 is the real test. If carrying one fact between three people isn't fun, more NPCs won't fix it.

### What was built (2026-12-29)

- **Slice 1:** `Systems/ExchangeCore.cs` holds loading, linting, token filling and the exposure ring; the radio and shop
  catalogs use it. DJ call episodes stayed in the DJ code: nobody else needs their fields, and the ledger below does that job.
- **Slice 2:** `Systems/Matters.cs` (the who-knows ledger and line picker), `Systems/PlayerDesk.Matters.cs` (the scenes),
  `Data/matter_lines.json` (the words). Seven moves rather than ten: ask, tell, name your source, press, say nothing, deny, go
  to them. The Band Room's own decisions (dry out, side with, look away) still end a visit.
- The booker speaks after three nights of watching the act, and only when you pitch him a night for it.
- **Checks:** `SimTools/MatterChecks.cs` (`--matter-check`). It prints the scenes it plays.

- **Slice 3, the matters:** `Systems/PlayerDesk.MatterKinds.cs`. The author chose to go on without a playtest.
  - **Affair:** a booker or the Street tells you. Tell the wronged one, go to the other one, or keep quiet. When it comes
    out, the wronged one asks whether you knew; a denial fails far more often if the other one knows you knew.
  - **Credit owed:** a promised song passed over, promised twice, or a writer left off a label you initialled. They learn
    from the record, or from whoever got the credit. A finished song's writers are fixed, so a promise is settled when the
    master is cut, and the studio list now names each song's writer.
  - **Bluff:** a story that got an act signed now surfaces in the Band Room too. A booker who has had the act in can warn you,
    and owning up first costs less. Nothing on screen gives away whether a story was going to be found out.
  - **Managers** (`Systems/PlayerDesk.MatterKnowers.cs`): an act's manager may tell you who is using or seeing whom, unless
    sore at you or talking about family. Ring them yourself and they take it to the member; if the wronged one is their
    family, it comes out. Giving their name away, sitting on what they told you, a credit you shorted or a story that came
    apart costs rapport, and they say so at the table. Coming to them earns some.
  - **Staff:** the front desk notices people in the office; your engineer, producer or arranger notices at a date they ran.
    A loyal front desk (7+) warns you a writer is asking about a credit; a careless one (4 or less) tells the writer. Name
    one of them as your source and they stop telling you things.
  - **Not built:** a bandmate hearing of an affair; asking a manager or staff what they know (they only volunteer it).
  - **Checks:** `SimTools/MatterKindChecks.cs` (`--matter-kinds-check`), `SimTools/MatterKnowerChecks.cs` (`--matter-knowers-check`).

- **Slice 4, the visitor:** `Systems/PlayerDesk.SyndicateScene.cs`, words in `Data/syndicate_lines.json`. The Legal page now has
  SEE HIM instead of three buttons. He says what truly brought him (`MobVisit.Cause`, new in the save) and whether the last man was
  paid. Two things can be said before he wants his answer: ask what he does, ask who sent him, tell him he's out of date (only when
  he is), haggle over cash (a Fixer check), or claim you've been to the District Attorney (a labelled lie). What was said moves the
  odds of refusing him and is saved, so coming back doesn't start over. Prices, endings and triggers are unchanged except that haggling can
  cut a cash price by 30%.
- **Slice 4, the lawyer:** `Systems/PlayerDesk.LienWord.cs`. The sitting stays authored. If you know of the syndicate, somebody
  using, or an affair, he asks once whether there's anything his client should hear. Tell him: standing +.05, and no
  WRITE IT ON that night. Say nothing's wrong: it costs .15 at a later sitting, but only if it came out (they left or were
  sent to dry out, the affair broke, a refusal got round town, you went to the District Attorney). He never reveals a thing you don't know.
  - **Checks:** `SimTools/VisitorSceneChecks.tscn`, `SimTools/VisitorSceneUiChecks.tscn` (screenshots when not headless).

### Rules to keep

Player-only, keyed draws, no shared RNG. Every line names real state. Bluffs are labelled. Checks only at named moments, and
none before the first record is out. No conversation is required to run the label.

### Tests

- **No leaks:** nobody speaks of a matter without a recorded route to it.
- **Failure moves:** every failed check changes knowledge, a want or the available topics.
- **Swap test:** change one trait or one fact; the available moves must change, not only the wording.
- **Retelling:** after an hour, can a player describe a person and what happened, without looking at a card?

## 8. Risks

- **Everyone becomes a gossip.** Cap it at one travelled fact per conversation, and require a route.
- **Too many scenes.** Matters should surface through visits and calls the game already makes, not new interruptions.
- **Tone.** Drug use, affairs and money troubles are now topics the player can wield. Keep the Band Room's existing plain
  register.
