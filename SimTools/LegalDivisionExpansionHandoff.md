# Legal division expansion: design handoff

Status: holding list, opened 2026-12-02. Nothing here is designed. Each item is a legal decision some other expansion
reached and deferred because the sim has no legal plumbing yet: no contract term for it, no suit, no court, no
injunction. Add to this list whenever another handoff parks a legal question; design it all together when the legal
division expansion starts.

## 0. What exists today

- **Contract terms** (`ContractNegotiationDirective.md`): advance, royalty rate, recoupment, deliverables, term and
  renewal, a manager on the act.
- **The leaving-member clause** as a flag: `SimulatedArtist.contractLeavingMemberOption`. The AI label exercises it
  when a departing member clears the solo bar (`BandLifeService.TryAiLeavingMemberOption`); the player has a Band Room
  verb for it.
- **Name control** only as a lineup constitution: `LineupConstitution.NameOwned`, which `BandLifeService.ConstitutionOf`
  gives a vocal group with a Svengali manager. It means "the owner keeps the name when members leave". It is not a
  contract term, it is never held by a label or the player, and nothing can dispute it.
- **No suits, no legal fees, no injunctions, no courts.** Disputes end today in a departure, a concession or a payment.

## 1. Parked by the band breakup expansion (`BandBreakupExpansionHandoff.md`)

1. **Who owns the act's name.** A contract term (artist, manager, label, or shared) instead of a constitution. Every
   item below that names a name turns on it.
2. **"Keep the name and replace everyone."** The player's Treadwell verb (the Drifters, 1958). Gated by holding the
   name; the audience penalty by act type and era stays with band life.
3. **Name disputes.** Two lineups claim one name (the Platters' and the Drifters' rival units). Rival recording lineups
   as real acts, rare, for high-recognition acts with a contested name.
4. **Ghost touring units.** Unauthorised units under an ended act's name, taking live draw. The verb is to sue: fees,
   with the outcome turning on who holds the name.
5. **A label issuing records under the name after the act is gone.**
6. **Reunions of acts the player never signed:** who can stop them (whoever holds the name or the members' contracts).
7. **A legal freeze.** A dispute with a label or manager that stops an act recording for 12–24 months while momentum
   dies and members drift.
8. **Money after a split.** Lawsuits over the split; who keeps collecting the act's royalties.
9. **Cross-collateralisation through the leaving-member clause.** Carrying the old act's unrecouped balance onto the
   star's solo contract (which seeds `CreditAndMoney` resentment in the solo career). The player's choice: write it off,
   sue, or carry it over.

## 2. Already deferred elsewhere

From `ContractNegotiationDirective.md`, "Explicitly out of scope": contract buyouts, key-man clauses, minors and
disaffirmance, and cross-collateralisation as a revenue-model change (with a decade run behind it).

From `Promotion30Idle.md`, "Separate session plans from control of recordings" (added 2026-12-23):

- **Who controls each master** after the act leaves.
- **Whether releasing it needs consent**, without giving a former label new sessions.

The design sketch that takes these up is `LegalDepartmentDesign.md`.

## 3. Questions to start from

1. Is legal a staff department (a lawyer on retainer, like the deferred secretary) or a set of verbs on existing
   screens?
2. Do suits resolve as events (a filing, then a ruling weeks later), or as a single check at filing?
3. Which of §1 ships first? Name ownership (item 1) blocks items 2–6.
