# Band breakup expansion: design handoff

Status: brief, 2026-12-02. To be expanded with the author before anything is built.
Builds on `BandMemberSimulationDirective.md` (the band-life simulation) and `GroupSplitsAndTeamsDirective.md` (§2.2–2.4
continuous band life, §5.2–5.4 results).

## 0. Where band life stands

**Built:**
- **People and their relations.** Members are people with split axes, wealth, fatigue, identity and growth. Pairs
  carry strain (six causes) and rivalry. The act has morale and a lineup constitution.
- **One way out at a time.** Strain climbs Brewing → Ultimatum → departure. The AI concedes or pays at Ultimatum; the
  player answers in the Band Room. Life exits cover death, the draft, jail, injury, breakdown, church, session work,
  day jobs, family and school.
- **What a departure leads to.** Replacement from the person pool, a solo spin-out, the leaving-member option,
  recombination of pooled people, and voice change (the audience notices a new lead).
- **Clocks.** `--continuous-band-life`, `--weekly-life-exits` and the player's daily pass mean events land on any week
  (any day for the player). `--sustained-hit-solvent` holds hit groups together at the historical rate.

**The gap.** A band ends only as a side effect, in one of two ways that don't talk to each other:
- **Band life.** The act dissolves when a departure leaves too few members, or folds instead of replacing someone.
- **The population lifecycle.** Its exits (`ArtistManager`) mark a group `Disbanded` on career evidence, with no member
  ever leaving.

Nobody decides to break up. The press never covers a split. Nothing happens after an act ends. Between departures, a
band's life is quiet except for marriages, children and affairs.

## 1. The core: breakups as events

1. **The act decides to end.** A group-level decision, distinct from one member leaving. Inputs:
   - morale;
   - how many pairs sit at Brewing or above (a band where everyone is unhappy, not one feud);
   - the year's flops;
   - members' outside options (solo viability, session skill, wealth).

   Outcomes: **split** (the act ends; members go to the pool or solo), **hiatus** (the act goes dormant, the members
   keep their contracts and can reform), or **carry on**.
2. **One end, two writers.** The lifecycle's `Disbanded` exit should go through the band's own decision (or at least
   name a cause the members hold), so a group that stops for lack of hits and a group that splits in a feud read
   differently.
3. **Hiatus as a state.** `ArtistLifecycleStatus.Inactive` is the lifecycle's "exit not yet earned", not a band that
   stopped working without ending. A hiatus needs:
   - a return hazard;
   - a label that keeps selling the catalogue meanwhile, as RCA did with Elvis.
4. **Who owns the name.** `LineupConstitution.NameOwned` decides it silently today. Expansion:
   - **Name disputes.** Two lineups claim one name (the Platters and the Drifters had rival touring units).
   - **A manager fires the whole group.** George Treadwell replaced the entire Drifters in 1958.
   - **A label issues records under the name after the act is gone.**
5. **A label push toward solo.** `GroupSplitsAndTeamsDirective` §2.3 item 3. A label or Svengali converts a
   high-spotlight lead's Ultimatum into a solo exit on its own initiative (Lymon, Maestro).
6. **The last record and the farewell.** A breaking act can owe a final single or album under contract, or the label
   can rush a "greatest hits" out of the vault. The catalogue outlives the act; today it just stops.
7. **Money after the split.** Who keeps collecting royalties, unrecouped advances, and lawsuits over the split.
   `CreditAndMoney` is already the main reason hit groups split; the money should not vanish when the act ends.
8. **The solo spin-out check owed.** At `--sustained-hit-solvent=.5`, solo spin-outs fall (7→3, 9→3). Check that rate
   against `Data/LineupReferenceSet.csv` before adopting the bundle. If it is low, exempt a solo-viable lead's Spotlight
   edge from the extra solvent.

## 2. After the end

- **Reunions.** A reunion hazard on ended acts. It rises with:
  - nostalgia (years since the peak);
  - the members' falling solo fortunes;
  - an offer (a TV spot, a package tour, a label wanting a comeback single).

  It needs the people to still be in the pool and alive.
- **Ghost lineups.** Unauthorised touring units under an old name. The audience reads them through recognition and
  voice change.
- **"Formerly of".** A member's next act or solo record carries some of the old act's recognition. Spin-outs already
  seed this; recombined acts and pool returns do not.
- **The press obituary for a band.** Trade-press and fan-press items when an act splits, with a cause the sim actually
  holds (descriptor text must name real state).

## 3. Small events for variety

Each needs a writer (a hazard on state the sim holds), a reader (it moves strain, morale, fatigue, money or audience),
and a voice (a Band Room visit, a call, a note in the door, or a trade-press item). Candidates, roughly in order of how
much they would move:

| Event | Reads | Writes |
|---|---|---|
| Fight at a session or rehearsal | Direction or Reliability strain, project friction | a strain spike; a session overrun (studio cost) |
| A no-show at a date | reliability, substance, fatigue | promoter goodwill, money, Reliability strain |
| A member quits and comes back within weeks | temperament, loyalty, a Brewing stage | morale; a cooled edge, or a real exit next time |
| Laryngitis or a short illness | road load, age | a lead out for weeks; dates cancelled |
| The van, the gear, the road | road load, region | a cash hit, fatigue, a story |
| A side project or a guest spot | creativity, ambition, session skill | Direction strain, or a release valve; the member's own recognition |
| A member writes for another act | writer credit, the publishing book | money; Credit strain if the band is passed over |
| A rival label tries to poach a member | personal recognition, solo viability | a pull toward the solo gate; an offer the player can counter |
| A hometown show | home region, a recent hit | local awareness, morale |
| A new member is frozen out | joined-year, outsider | Outsider strain; the hire's loyalty |
| A royalty statement comes in short | the royalty lag, label payment behaviour | Credit strain in its statement week |
| A wedding or birth in the press | marriage and children (built) | teen-audience fan cooling (tests the fanbase design) |
| A fan incident or a minor scandal | fame, substance | `Record.controversy` (still cosmetic) |

## 4. Player side

- **The Band Room gets the group-level scene.** "We've talked. We're done." The player can broker a hiatus, buy time
  (money, a solo single, off the road), let them split, or keep the name and replace everyone. Each verb writes the
  sim.
- **The player learns of a split the period way:** a call, a visit, or the trade press first if they weren't paying
  attention.
- **Daily timing holds:** player-facing events use `OnPlayerDay` so they never land on a fixed weekday.

## 5. Measures

- The first-lineup-change rates by year after the hit (§1 of `GroupSplitsAndTeamsDirective`): 20% / 13% in the hit
  year, 46% / 23% by the next.
- To build: a reference tally of **whole-act ends** (split, hiatus, name fight, reunion) for the same 82 groups by
  1970. The sim has no target for these yet.
- Group share of Top 10 slot-weeks per year; solo spin-out rate; the dissolution week profile (no walls).
- Small events: a count per act-year, by voice. Kill if they move the calibrated economy without a story behind it.

## 6. Open for the author

1. Is hiatus a real state, or does a split followed by a reunion cover it?
2. How deep should name disputes and ghost lineups go: prose only, or rival acts in the sim?
3. Should a reunion be available to the player for acts they never signed?
4. Which small events matter most for the feel of the game, and how many per act-year before they become noise?
5. Should the bundle (continuous band life, weekly life exits, sustained-hit solvent .5) become the game's default
   before this expansion, so the expansion builds on it?
