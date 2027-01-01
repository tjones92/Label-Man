# Task time audit (2026-12-29)

**Applied 2026-12-29.** The "Now" column is what the game charges; "Before" is what it charged. Where a
range is proposed for a visit, it is usually the middle (operator 45 min, venue 60, shop 20, restock 15), 15% of
visits run short and 20% run long. The times are judgement calls, not researched figures.

In-town travel is billed separately on the map (`PlayerDesk.TownTravel.cs`), so these times are for the business
itself, not getting there. Without a car on the bus, `ErrandTransit` still adds 30 minutes and a fare.

## Cause

Most out-of-office actions were charged through `Require(int hours)` / `Spend(int hours)`, so nothing on that path could cost
less than an hour. `StopVisitHours` then rolled it: 15% one hour less (floor 1), 20% one hour more.
Shop, venue: 1-2h. Operator: 1-3h. The telephone, legal, catalog and studio paths already use minutes and read well.

## Shop and station counters (the complaint)

| Action | Before | Now |
|---|---|---|
| Play an acetate, pitch, consign at a shop | 1-2h | 15-30 min |
| Restock and settle at a shop | 1-2h | 15-20 min |
| Same, at an operator | 1-3h | 30-60 min |
| Meet the clerk | 1h | 15 min |
| Collect a balance / pick up a return | 1h | 10 min |
| Drop a copy at a station | 1h | 20 min |
| Leave it with the receptionist | 15 min | 5 min |
| Wait for the jock | 3h | 90 min |
| Deliver an acetate to a station | 1h | 20 min |
| Ask what's on the survey | 30 min | 10 min |
| Ask a shop for its report | 30 min | 10 min |
| Buy a window card | 60 min | 15 min |
| Work the table at a hall | 1-2h | keep (it is an evening's selling) |

## Talk and paperwork

| Action | Before | Now |
|---|---|---|
| Ring a master or placement buyer | 1h | 15 min |
| Post a tape to a buyer | 1h | 20 min |
| Call on a buyer | 2h | 1h |
| Sign a master deal | 1h | 30 min |
| Say one thing about a tour offer, ask route or date, bring them home | 1h | 10 min |
| Help with a tour, arrange for a date, ship ahead | 1h | 20 min |
| Hard-road calls (six verbs) | 1h | 15 min |
| Submit to a review desk / buy a trade ad | 1h | 20 min |
| Book the release date | 2h | 20 min |
| Put a brief to a writer (both commission verbs) | 2h | 45 min |
| Contract writers / license a song | 1h | 20 min |
| Hand a carton to the runner, or take it back | 2h | 15 min |
| Send cartons with the act | 2h | 30 min |
| Brief the promo man | 2h | 45 min |
| Ask the plant for credit | 3h | 30 min |
| Handshake hold ("give me a week") | 2h | 30 min |
| Contract round: offer, hold firm, renew | 2h | 45 min |
| Easy signing | 2h | 45 min |
| Book a rehearsal week / set session work | 1h | 10 min |
| Ask a booker for a night / for table rights / book the road | 1h | 15-20 min |
| Offer a demo | 1h | 30 min |
| Hear a member out / mediate | 1h / 2h | 30 min / 1h |
| Backstage, visiting bill, borrow a player, meet a road person | 1h | 20-30 min |
| Sign management / veto a tour | 1h | 20 min |
| Read the Germain ledger / the cheque stub | 1h | 15 min |

## Longer business

| Action | Before | Now |
|---|---|---|
| One-stop warehouse visit or carton sale | 2h | 45 min |
| Pitch a wholesale house (includes the trip) | 4h | 2h |
| Pursue a distribution deal | 6h | 3h |
| Second look at an act | 2h | 1h |

## Left alone

Catching a set (2h), writing session (4h; band writing 3h), teaching a cover (2h), record hop (6h), in-store appearance
(6h), studio work, demo production (3h), family visit (2h), manager sit-down (1h), backer and lien sittings (2h), buying a
car (2h), opening a late-sixties desk or programme (2h), driving between towns, and everything already in minutes
(Rolodex and phone calls, legal, catalog, studio).

Not re-priced, still whole hours: cutting an acetate (1h), arranging a source introduction (2h), the one-hour asks in
industry calls and scene information, band-room option costs beyond those listed (one is 6h), media pitches (1h), and
Winters' secretary routes (1h / 3h).

## Record shop owner's reply

Before, the reply was part of the result sentence in the desk's toast (3.5 s for a result, 6 s for a refusal) and no
screen read the saved copy. Now:

- The shop page shows it beside the owner's portrait ("THE OWNER SAID · TODAY", or the date), until something new is said.
- Acetate pitches and plain pass reasons are saved too. An acetate yes has its own short lines (`acetate_hold` in
  `Data/record_shop_lines.json`).
- On that page the toast drops the quote, the clerk's standing speech and any referral already listed below.

## Balance

Each account is still once a day, but many more accounts fit in a day. The effect on sales is unmeasured.
