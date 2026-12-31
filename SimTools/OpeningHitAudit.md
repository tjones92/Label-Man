# Opening hit audit: can a player score a hit?

2026-12-24. Branch `claude/opening-hit-audit`. Bots, not people: each run is one opening (182 days unless said) played through
the public desk verbs on `--default-simulation-profile`. Bot: ex-musician, choosy signer, wholesale lines, mailings, jock calls,
trades, promo man, factoring. Raw output is in `SimLogs/` (not committed).

## Answer

- **Before this branch: no.** 0 singles charted in 45 openings, including 13 where the bot was handed a strong record
  (hook .85, production .60). Rivals' unknown acts on small labels chart about 1 strong single in 10.
- **Cause: a rule, not bad luck.** Every rival single draws a public reception (`SingleCommercialFit`); about 15% connect. Player
  singles were excluded and got a flat average for good, so a strong one sold 5,000-7,000 copies nearly every time: too
  few to break a region, too many to flop.
- **With the player on the rivals' rules** (`--player-record-reception`): yes with a strong record. 2 of 20 strong openings charted; with act
  recognition and the new DJ pitches on as well, 7 of 20 (three Top 40, best #9). 0 of 16 ordinary openings charted either way.

## Player against rivals

Tags are the `SimLogs/oh-TAG-*` runs. "Strong" = planted hook .85 / production .60. The rival rows are unknown acts on small labels.

| Tag | Build | Strong: charted | Ordinary: charted | Ordinary: closed in 182 days |
|---|---|--:|--:|--:|
| m, p | average reception | 0 of 13 | 0 of 16 | 5 of 16 |
| h | `--player-record-reception` | 2 of 20 | 0 of 16 | 9 of 16 |
| a | + `--player-act-recognition` + new DJ pitches | 7 of 20 | 0 of 16 | 8 of 16 |
| e, any | + hustling bot (`--hustle --demos=work`), `--no-home-first` | 6 of 8 | 0 of 16 | 4 of 16 |
| e, home | same, home-first selling on | 6 of 8 | 0 of 16 | 4 of 16 |

(Tag e reuses 8 chosen strong seeds, so its 6 of 8 is not a rate to compare with 7 of 20.)

Rivals over the same half year (tag e, releases in the first 14 weeks):

| Hook | n | Regional Top 30 | Hot 100 | Regional Top 30 but not Hot 100 |
|---|--:|--:|--:|--:|
| under .50 | 1,565 | 0.4% | 1.0% | 0.0% |
| .50-.65 | 4,428 | 2.5% | 3.5% | 0.4% |
| .65-.80 | 5,880 | 7.5% | 10.3% | 0.8% |
| .80-.90 | 2,026 | 9.6% | 15.0% | 0.4% |

**So the game has almost no regional-only hits, for anyone.** A Regional Top 30 (`TradeCharts.BuildRegional`, seven big regions) is harder to reach than the
Hot 100. The breakout stage (`BreakoutMarkets`) is a different, easier measure: 36% of rivals' .65-.80 singles reach it. Small rivals have wholesale
lines in 1 region at release for 98% of singles; the player's bot usually places all 6 within weeks.

Yardstick for all labels in 1960: 574 new Hot 100 entries after 15 January (recovered charts) from roughly 5,800-6,700 singles
issued (`Big5VolumeAndPremiumHandoff.md`), so about 1 in 10 charted, 1 in 25 made the Top 40 and 1 in 70 the Top 10.

## By city (ordinary first records, 4 worlds each)

Average reception (`m`), new wholesale pitch: closed / median copies: Billings 1 / 956, Detroit 2 / 314, Memphis 0 / 937,
New York 2 / 2,540.
Rivals' reception (`h`), 4 worlds each: Billings 2 / 223, Detroit 2 / 349, Memphis 2 / 215, New York 3 / 1,039.
Four worlds a city can't rank the cities. Billings is hard but open: seed 1001 has 4 acts in town, 2 of them unsigned, against 14 in
the next smallest city (Albuquerque); every Billings run released a record, and one sold 12,335 copies. The way through is to sign the local act or drive to
Salt Lake City or Denver.

## What sinks an opening

- **One flop.** Every closure is a label that put out one single (or none), sold little, and had no other income for three months. On the
  rivals' reception 9 of 16 ordinary openings closed within six months, against 5 of 16 on the flat average. The bot takes no other work,
  so a person should do better; this is the number to watch.
- **Slow money.** Wholesale houses pay in 12-18 weeks, so a record that sells still leaves the label broke until about day 125. Selling the invoices
  (70-85 cents on the dollar, same day) is what keeps it alive, and nothing in the game points a new player to it.

## Changes on this branch

| Change | State |
|---|---|
| Cold wholesale pitch rests on the single, the act and the label's name (`PlayerDesk.LinePitch.cs`) | On. `--flat-cold-line-pitch` = the old 40% roll |
| DJ pitches and drop-offs weigh act fame and label name; the song counts for more (`SongPitch`) | On |
| Home first: a wholesale house away from home holds back until the record sells nearer home, charts, or the label or act has a name (`LineHold`) | On. `--no-home-first` = off. Too gentle: ordinary records place next-door lines at day 65 instead of 44, strong ones barely slow |
| Copies bought from the player's shops and tables in a town help with that town's DJs (`TownSales01`) and the home house (`CopiesBoughtIn`). Shop sales themselves are unchanged | On, same switch for the DJ part |
| Player singles draw a public reception; the house carrying the line supplies its local DJs (`CopyAge`) | `--player-record-reception`, on by default since 2026-12-24 (`TownHitsDesign.md`) |
| Player acts are known, liked and remembered: DJs, buyers, requests, airplay into sales, fading hit heat | `--player-act-recognition`, off, needs the one above |

An act that wants a promise about distribution (`ContractCounter.PromiseDistribution`, 56 days) is harder to satisfy under the new wholesale
pitch, because a weak record may get no line at all.

## Follow-ups to a hit

Tag a, `fameoff` / `fameon`: the same strong single by an act as famous as a middling Top 10 act, 8 worlds, 126 days, recognition off / on.
Charted 3 / 4, Top 40 0 / 1 (#22). Copies in the four worlds where the public liked it: 4,876-23,212 off, 58,473-229,489 on. In the other four,
fame barely helped (1,924-4,792 off, 1,998-5,300 on). Rivals' similar songs by acts with one past Top 40: 47% chart, 21% Top 40.

## Not covered

- Nobody has looked at the changed wholesale screen or the call's new line on screen.
- No Top 40 or Top 10 claim: too few openings for events this rare.
- The bot doesn't use every income a player has (backers, selling masters). With paid demos and a leaner second single, 5 of the 12 survivors in tag e
  (home) still ended slightly in the red. Demos bring in about $17 a month: most acts on the bills can't afford one.
- Which of recognition and the DJ pitches made strong records stronger: that comparison (tag d) was stopped after 3 runs.
- Rivals' results with the switches off are the same by reading the code (every new branch asks for a player record first), not by a byte comparison.

## Open: regional hits

The author wants the life cycle of an early-1960s independent hit researched, and the rarity of regional hits audited, before anything is built. The proposal on
the table is a player-only Top 40 survey for each town, built from its DJs' playlists and its shops' sales, that distant houses ask to see and that brings faster
payment and master-lease offers. Not approved, not built. The author wants trunk selling to stay small: a first 45 may only sell to ten kids at the local shop, one flop must not
be certain death, and a first regional hit a disc or two later should feel earned.
