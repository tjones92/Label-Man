# Playtest brief: can a new player score a hit?

Hand everything below the line to the tester. The notes at the end are for us, not them.

---

You are playing **Label Man**, a game about running a small American record label from January 1, 1960. We want to
know whether someone who has never seen it can find the way to a hit record, and how hard that feels.

## The one rule

**Play only from what is on the screen.** Don't open the game's folder, source code, design notes, save files or logs, and
don't look up guides. If you can't work out what to do next, that is a finding. Write it down, then try whatever seems
sensible.

Also:

- Don't reload to undo a bad result. Play on with what happened. Reload only after a crash, and note it.
- Start a **new game** each time. Don't load, overwrite or delete any save that was already there. If the game asks you to
  save over an existing one, pick a new name or an empty slot.
- Stay inside the game window.

## Three games

Pick **The Ex-Musician** as your founder every time, so that the town is the only planned difference.

| Order | Home town | Play until |
| --- | --- | --- |
| 1 | Memphis | June 30, 1960, or the label closes |
| 2 | Billings | June 30, 1960, or the label closes |
| 3 | Detroit | June 30, 1960, or the label closes |

If you run short of time, finish fewer games rather than stopping several halfway.

Try to win: find an act, make a record, and get it as far up the charts as you can. Spend, borrow, travel and take risks
as you think a sensible label owner would. Use what you learned in one game in the next.

## What to write down

**Once per game**

- Date of the first signing, first recording session, first release and first sale.
- For each record: the act, both titles, what it cost to record and press, copies pressed, copies sold.
- For each record: every station you know played it, every chart it appeared on, and its best position on each.
- How the game ended: the date, your cash, and the reason the label closed if it did.

**At the end of every in-game week** (one row)

`game, date, cash, copies sold so far, copies left, stations playing it, best chart position, what you spent the week on`

Write "not shown" if the game doesn't tell you a number. Don't estimate it.

**Whenever it happens**

- You didn't know what to do next. What were you trying to do, and what did you try?
- A button did nothing, or refused you without a reason you understood.
- You had days with nothing worth doing. How many?
- You sold out and couldn't afford more copies, or ran short of cash for any other reason.
- Something felt like luck, felt unfair, or felt too easy.

Take a screenshot at the first release, at the first airplay or chart appearance, at each record's best position, and at
the end.

## At the end of each game

Answer in a sentence or two each:

1. Did you have a hit? Say what you counted as a hit.
2. What do you think decided how well your records did?
3. Did you see a way to push a record harder that you couldn't afford or couldn't reach? What was it?
4. When a record failed, did you know why?
5. How hard was it, from 1 (a hit felt automatic) to 5 (a hit felt impossible)?

After all three, say how the towns differed, and list the three changes that would have helped you most.
Keep what you saw apart from what you guess is happening underneath.

---

## Notes for us

- **The build matters.** `build/windows-x86_64/Label Man v0.45.exe` dates from December 4, 2026, so it is missing
  everything since. Export a fresh one once the UI fixes land, and record its commit next to the results.
- **Back up the saves first.** Autosave rolls over three shared slots in `%APPDATA%\Godot\app_userdata\Label Man\saves`,
  so a playtest on this machine will replace the current autosaves.
- **Why these towns.** Memphis is the expected easier start and Billings the expected hard one. In the October bot runs,
  early closures came mostly from New York, Los Angeles and Detroit, which makes Detroit the middle case. These are
  expectations. The tester isn't told them.
- **Why June 30.** It matches the bots' 26-week run, and the May and June 1 bills are where bot labels closed.
- **Each game is a different world.** An ordinary new game has no fixed seed, so three games show whether the route can be
  found. They can't measure the odds. The bot runs do that.
- **Collect afterwards:** the matching files in `%APPDATA%\Godot\app_userdata\Label Man\first-session`. They hold every
  button press up to the first record.
