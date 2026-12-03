# Band breakup expansion: design handoff

Status: brief, 2026-12-02; revised the same day after an outside review (Gemini), checked against the code. To be
expanded with the author before anything is built. Branch `band-breakup-expansion`.
Builds on `BandMemberSimulationDirective.md` (the band-life simulation) and `GroupSplitsAndTeamsDirective.md` (§2.2–2.4
continuous band life, §5.2–5.4 results).

## 0. Where band life stands

**Built:**
- **People and their relations.** Members are people with split axes, wealth, fatigue, identity and growth. Pairs
  carry strain (six causes) and rivalry. The act has morale and a lineup constitution (`Band`, `LeaderAndSidemen`,
  `NameOwned`, `Duo`, `Solo`; `BandLifeService.ConstitutionOf`).
- **One way out at a time.** Strain climbs Brewing → Ultimatum → departure. The AI concedes or pays at Ultimatum; the
  player answers in the Band Room. Life exits cover death, the draft, jail, injury, breakdown, church, session work,
  day jobs, family and school.
- **The band already fires people.** A Reliability or Outsider departure where the leaver is not the complainer is
  `DepartureKind.Fired` (or `WalkedOut` for a short-fused user); the player can fire from the Band Room. Spotlight
  strain never ends in a firing; the leaver quits or goes solo.
- **Who a departure ends the act for already depends on the constitution** (`WouldDissolve`): a name-owned act never
  dissolves, a leader-and-sidemen act ends only when the leader goes, a band ends when the leaver held over half the
  voice weight. Sidemen have edges with the leader only.
- **What a departure leads to.** Replacement from the person pool, a solo spin-out, the leaving-member option,
  recombination of pooled people (25% of the servo's group vacancies), and voice change.
- **Clocks.** `--continuous-band-life`, `--weekly-life-exits` and the player's daily pass mean events land on any week
  (any day for the player). `--sustained-hit-solvent` holds hit groups together at the historical rate.

**What the strain inputs read today.** `CreditAndMoney` reads the writer-credit share gap (scaled by the act's units)
plus the members' wealth gap. It does **not** read `unrecoupedAdvance`, though the field exists. Direction reads the
members' traits, identity distance and project friction; it does not read the market.

**The gap.** A band ends only as a side effect, in one of two ways that don't talk to each other:
- **Band life.** The act dissolves when a departure leaves too few members, or folds instead of replacing someone.
- **The population lifecycle.** `ArtistManager.ApplyTerminalExit` marks a group `Disbanded`. It fires only on an act
  that had a contract, has sat unowned past the inactivity horizon, has earned a terminal exit and has nothing live. It
  already calls `BandLifeService.OnLifecycleTerminalExit`, which logs a `quiet-dissolution` and sends members with a
  career left to the pool. In story terms it is already "dropped and never re-signed"; it just doesn't say so.

Nobody decides to break up. The press never covers a split. Nothing happens after an act ends. Between departures, a
band's life is quiet except for marriages, children and affairs.

## 1. Milestone A: the act decides

### 1.1 Before anything: lock the base

1. Run the solo spin-out check (§1.8 of the brief). At `--sustained-hit-solvent=.5`, solo spin-outs fall (7→3, 9→3).
   Check that rate against `Data/LineupReferenceSet.csv`. If it is low, exempt a solo-viable lead's Spotlight edge from
   the extra solvent.
   *Done 2026-12-02 (156 wk, seed 1001; spin-outs from groups first charting 1960-61; ref 3 of 16 within 1960-62, 4 of
   16 counting Len Barry in 1963):* `--spotlight-tenure-exempt` alone moves little (2/58 to 2/62); the binding gate was
   IsSoloViable's 50% spotlight share. `--solo-gate-headliner[=.10]` lets a member whose own recognition reaches the
   median solo Top 40 act's pass without the share (any Beatle, Jagger): 7/65 alone, 9/68 with `--act-decides`, 14/73
   with exemption + act-decides (19%, on the reference). `--solo-gate-share=.40` adds 10/73 but lifts the 1961 cohort's
   tension change by year+1 to 38% (ref 23%); not needed. Spin-outs mostly replace acrimony exits (18→14 Acrimony,
   3→7 SoloCareer). Open: of 40+ spin-outs across arms, one solo act charted (#23): the leaver re-enters the market as
   an unknown unsigned act, not on the group's label (Dion stayed on Laurie, Ben E. King on Atco). Cause: the 1960
   opening roster never got the leaving-member clause (`RosterManager.InitialSignArtist`); `--opening-leaving-clause`
   fixes it (option exercised 6/6, 16/16; every solo act signs and releases), but the solo acts still start with ~1.5% of
   the parent's following (median 4k vs 259k) and only 1 reaches the Top 40. Fame lives on the act, not the people:
   redesign in `SimTools/BandFameRedesignDirective.md`. Second seed owed.
2. If the author agrees (§6 q5), make the bundle (continuous band life, weekly life exits, sustained-hit solvent .5)
   the default and freeze a baseline. Breakups are then measured against one base, not a flag matrix.

### 1.2 One decision, shaped by who holds the act

A group-level decision, distinct from one member leaving. Inputs:
- morale;
- how many pairs sit at Brewing or above (a band where everyone is unhappy, not one feud);
- the year's flops, and commercial viability: no label, no advances, no live record;
- unrecouped debt while the act works: touring and charting with nothing coming back on the statement (a new reader
  on `unrecoupedAdvance`; today it feeds no strain);
- members' outside options (solo viability, session skill, wealth).

**The constitution decides who can end it**, extending what `WouldDissolve` already does for departures:
- **Band** (co-founders): ends when most of the members are unhappy, or a founding pair that holds the voice fractures.
- **LeaderAndSidemen**: the leader ends it, or it ends when the leader leaves. A sidemen revolt does not end the act; the
  leader fires and replaces them.
- **NameOwned**: the members never vote it out. They quit or are fired one by one, and the act ends only when the owner
  decides the name is spent (a commercial verdict, not a mood).
- **Duo**: unchanged; a departure is the end.

Outcomes: **split** (the act ends; members go to the pool or solo), **hiatus** (§1.4), **carry on**, and the two
middle cases below.

### 1.3 Between one exit and the end

- **The band fires a member over the spotlight.** Today a firing is Reliability or Outsider only. A lead whose
  spotlight share alienates the rest (David Ruffin) should be fireable by the others, with the core kept intact.
- **The faction walks out together.** Two or three members with low strain between them and high strain with the rest
  leave as a unit and form a new act at once (the Byrds → the Flying Burrito Brothers; Buffalo Springfield → Poco). Today
  they scatter to the pool and only meet again by recombination's chance. The new act carries "formerly of" (§2).

### 1.4 Hiatus, only if it earns its rules

`ArtistLifecycleStatus.Inactive` is the lifecycle's "exit not yet earned", not a band that stopped working. A hiatus is
worth a state only with rules a split plus reunion doesn't have:
- members stay under contract and out of the pool (an approved solo single or side project is allowed);
- the label keeps selling the catalogue and the vault (RCA with Elvis) and pays no road upkeep;
- a return hazard, and a fade-to-split hazard: past 18–24 months without a return, it becomes a split.

Without those three, cut it (§6 q1).

### 1.5 One writer for the end

Every whole-act end goes through one call that names a cause the sim holds: `feud` (the act decided), `called it a
day` (the act decided it had flopped), `voice lost` (a departure), `folded` (no replacement), `owner retired the name`.
One telemetry stream, and a commercial fade reads differently from a feud.

**The lifecycle's group exit becomes the band calling it a day** (author, 2026-12-02). Today `ApplyTerminalExit` ends a
group on a condition: a past contract, 78 weeks unsigned, a terminal exit earned (reservoir spells or an old lead),
nothing live. Instead, commercial failure feeds the band decision (§1.2), and the members decide they are flops:
- **Inputs:** flops, being dropped, weeks without a deal, money (wealth, unrecouped debt), and each member's outside
  pull (age, family, a day job, session work, school). The member-level life exits for those already exist; this
  is the act-level version, where they all give up at once.
- **It can fire while signed.** A band can quit after two flops with a year left on the contract, not only after 78
  weeks unsigned. The label then owes the teardown (§1.6).
- **Some bands keep at it.** High ambition and loyalty, low outside pull: the bar band that plays on for years. This
  is why it has to be a decision, not a timer.
- **A backstop** so nothing lingers forever: the members' age and life exits, or a long ceiling. Check how many acts
  would otherwise never end.
- **Solo acts keep the lifecycle's `Retired` exit** until a solo version of this decision exists.
- **The population moves.** The terminal exit is part of the calibrated supply: the reservoir, spell counts and the
  formation servo all read it. The servo refills vacancies, so the total should hold, but the mix (age, genre, ever
  charted) will shift. Short runs first, then the decade A/B at the end.

### 1.6 The day it ends

A checklist for the split or hiatus week, decided before building:
- **Booked dates:** cancelled with promoter goodwill and penalties, or played out as a contractual farewell.
- **A record in progress:** scrapped, finished with session players, or forced to completion.
- **Finished masters in the vault:** releasable as a last record (the pending-album posthumous path already exists).
- **The last record and the rush hits package:** a breaking act can owe a final single or album; the label can rush a
  greatest hits. A public split should lift interest in it briefly, which needs a demand writer and a measure (it is a
  temptation for a mercenary player, not a free bump).

### 1.7 A label push toward solo

`GroupSplitsAndTeamsDirective` §2.3 item 3. A label or Svengali converts a high-spotlight lead's Ultimatum into a solo
exit on its own initiative (Lymon, Maestro).

### 1.8 The Band Room scene and the press

- **The group-level scene.** "We've talked. We're done." The player's verbs each write the sim:
  - **broker a hiatus** (if hiatus is a state);
  - **buy time:** money, off the road, or a solo single for the lead. The solo single is a gamble: a flop humbles the
    lead and cools the edge; a hit raises solo viability and brings the exit forward;
  - **let them split.**
  - "Keep the name and replace everyone" (Treadwell, 1958) waits for the legal division: it needs a name-ownership
    term (`LegalDivisionExpansionHandoff.md` §1). The audience side stays here when it comes: the penalty scales by act
    type and era (a vocal group's fans took a new lineup, barely; a self-contained 1967 band's would not).
- **The player hears the period way:** a call, a visit, or the trade press first if they weren't paying attention.
  Player-facing events use `OnPlayerDay`.
- **The press obituary.** Trade-press and fan-press items when an act splits, naming the cause from §1.5.

### 1.9 Market-driven Direction

The British Invasion (1964) and the album turn (1967) split bands down the middle: members chasing the new sound
against members or a label holding to the old formula. A new Direction term: the act's genre losing share while the
label holds it to conservative singles. A candidate only; it needs an A/B, because Direction is calibrated.

### 1.10 Measures for Milestone A

- The first-lineup-change rates by year after the hit (§1 of `GroupSplitsAndTeamsDirective`): 20% / 13% in the hit
  year, 46% / 23% by the next.
- **Whole-act ends as survival, not a tally.** A raw count of splits by 1970 mixes 1960 hitmakers (ten years exposed)
  with 1969 ones (one). Score survival by years since the first Top 40 (0, 1, 2, 5), split by vocal group, band and
  duo. `LineupReferenceSet.csv` already holds `type`, `firstTop40Year`, `split` and `splitYear`; roughly 13 of 51
  bands, 8 of 30 vocal groups and 4 of 9 duos split by 1970. Hiatus, name fights and reunions need new columns.
- Group share of Top 10 slot-weeks per year; solo spin-out rate; the dissolution week profile (no walls).
- The end-cause mix from §1.5.

## 2. Milestone B: after the end

- **Money after the split.** Royalties on the catalogue keep reaching the members, and an unrecouped balance stays on
  the label's books instead of vanishing. Suits and cross-collateralisation are parked in the legal handoff.
- **"Formerly of".** A member's next act or solo record carries some of the old act's recognition. Spin-outs already
  seed it; recombined acts, pool returns and walked-out factions (§1.3) do not.
- **Two kinds of reunion.** Both need the people alive and in the pool.
  - **Reformation** (1–2 years after the end): failed solo bets and money. Common in the late sixties.
  - **Revival** (5+ years): nostalgia, a package tour or TV spot (Nader's 1969 revival shows). Only 1950s and early
    1960s acts can reach it by 1970.
  - The player can reunite an act they never signed, if the members are free of contracts. Who can block it over the
    name is a legal question.
- **Parked for the legal division** (`LegalDivisionExpansionHandoff.md`): name ownership, name disputes, ghost touring
  units, rival recording lineups, a label issuing records under a gone act's name, legal freezes, split lawsuits and
  cross-collateralisation through the leaving-member clause.

## 3. Milestone C: small events

Each needs a writer (a hazard on state the sim holds), a reader (it moves strain, morale, fatigue, money or audience),
and a voice. They have two jobs: variety, and **telegraphing** the breakup, so the Band Room scene follows a visible run
of trouble (separate sessions, a no-show, a quit-and-return) rather than an ambush.

**Balance.** Nearly every candidate below adds strain or costs money. Added to a calibrated sim, a dozen small negatives
ratchet the breakup rate up. Pair them with bonding events that cool strain or lift morale:
- a session that catches fire;
- a rough gig the band pulls off together;
- two rivals co-writing a strong song;
- the band closing ranks against a hostile paper or promoter.

| Event | Reads | Writes | Order |
|---|---|---|---|
| Fight at a session or rehearsal | Direction or Reliability strain, project friction | a strain spike; a session overrun (studio cost) | first |
| A member quits and comes back within weeks | temperament, loyalty, a Brewing stage | morale; a cooled edge, or a real exit next time | first |
| A rival label tries to poach a member | personal recognition, solo viability | a pull toward the solo gate; an offer the player can counter | first |
| A royalty statement comes in short | the royalty lag, label payment behaviour, `unrecoupedAdvance` | Credit strain in its statement week | first |
| A wedding or birth in the press | marriage and children (built) | teen-audience fan cooling (tests the fanbase design) | first |
| A side project or a guest spot | creativity, ambition, session skill | Direction strain, or a release valve; the member's own recognition | first |
| A member writes for another act | writer credit, the publishing book | money; Credit strain if the band is passed over | first |
| A no-show at a date | reliability, substance, fatigue | promoter goodwill, money, Reliability strain | second |
| A new member is frozen out | joined-year, outsider | Outsider strain; the hire's loyalty | second |
| A hometown show | home region, a recent hit | local awareness, morale | second |
| A fan incident or a minor scandal | fame, substance | a `MediaControversy` (see below) | second |
| Laryngitis or a short illness | road load, age | a lead out for weeks; dates cancelled | defer |
| The van, the gear, the road | road load, region | a cash hit, fatigue, a story | defer: a cash tax until the road is a loop |

**Scandal writes the media system, not `Record.controversy`.** That field is still cosmetic, but public controversy is
already live as `MediaControversy`: it raises recognition, splits the following (the young stay, adults leave) and,
under `--media-demand-controversy`, asks less of the act's booked record. A scandal event writes one of those.

**Two tiers.**
1. **Background:** in the act's history, the weekly digest or the trade press. No interruption.
2. **Interrupting:** a call, a visit or a note in the door, through the existing callers (`PlayerDesk.Callers`).
   Budgeted per player, not per act: a label with eighteen acts must not get eighteen times the calls. Priority to
   high-value acts, real decisions (a poach, a royalty fight) and imminent breakups.

**Measures.** Background events per act-year, by kind and sign; interrupting events per player-month. Kill any event
that moves the calibrated economy without a story behind it.

## 4. Open for the author

The reviewer's suggested answer follows each question; none is decided.

1. **Is hiatus a real state, or does a split followed by a reunion cover it?** Suggested: a state only with the three
   rules in §1.4.
2. ~~How deep should name disputes and ghost lineups go?~~ Moved to the legal division handoff.
3. **Should a reunion be available to the player for acts they never signed?** Suggested: yes, if the members are
   free of contracts; name claims wait for the legal division.
4. **Which small events matter most, and how many per act-year?** Suggested: the "first" rows in §3; 3–5 background
   events per act-year, mixed in sign; 1–2 interruptions per player-month across the roster.
5. **Should the bundle become the default before this expansion?** Suggested: yes, after the solo spin-out check.
6. ~~Does the "dropped, never re-signed" end keep its trigger?~~ Decided: no. It becomes the band calling it a day
   (§1.5).
