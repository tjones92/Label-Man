# Conviction drawer: initial playtest baseline

2026-11-28. Built Debug with `dotnet build 'Label Man.csproj' --no-restore -c Debug` (zero warnings or errors), then ran `SimTools/ConvictionDrawerChecks.tscn` headlessly with seeds 1001, 1002 and 1003. All three runs exited successfully with `CONVICTION_DRAWER_CHECKS_PASS`. The sandboxed Godot process crashed on startup; the runs were executed outside the sandbox.

This is a fixture-driven first pass, not a human playthrough or a reachability study. It stages a nearly perfect Soul master and 500 copies in Detroit, services an operator every three days, injects the guitar act's audience observation, and directly seeds some card states and verdict evidence. It does not establish ordinary acquisition costs, cross-city reachability, real-world time, player understanding, or whether the trade-offs are attractive.

| Seed | Wurlitzer offer evidence | Guitar reading at fixture end |
|---|---|---|
| 1001 | 13 operator copies in four settled weeks; 60% jukebox media | Unproven: one populated issue |
| 1002 | 15 operator copies in two settled weeks; displayed 50% jukebox media | Contradicted: 155/1,100 slots, 11 issues |
| 1003 | 14 operator copies in two settled weeks; displayed 52% jukebox media | Contradicted: 138/1,100 slots, 11 issues |

All three Wurlitzer offers came from Regional Action's Counter Sales list. In seed 1002 the displayed percentage rounded to 50%, although the qualifying test uses the unrounded values and requires a strict majority. The receipt now says "just over 50%" for narrow majorities. These baseline logs predate that correction: `SimLogs/conviction-playtest-1001.log` through `1003.log`.

The fixture also exercised mulling, idle caps, pull, held effects, verdict history and serialization, clearing and scars, parallel slots, office opening and closing, a plant counter, and the actual offer after a passed-on guitar prospect. The flop and quarterly threshold examples include constructed evidence; passing them does not demonstrate that three ordinary releases naturally generate the offer. The office checks are automated and headless, so they do not establish visual quality or usability.

Current implementation differs from the spec's initial playtest defaults: Wurlitzer requires 12 operator sales rather than 20, and the guitar thresholds are below 8% and above 12%, rather than below 15% and above 30%. Source comments attribute these to earlier seeded observations. These results do not justify further tuning: the route is deliberately favorable and both measured guitar quarters are contradicted. Before expanding the catalog, play a normal founding-to-release loop in multiple cities, record actual offer timing and player decisions, observe both sides of the guitar verdict over complete quarters, and measure real time and the legwork/wait trade-off. Verify the three-flop offer and recovery path with actual releases.

## Era 1 catalog playtest

After all 16 cards were implemented, the opening probe started fresh labels through normal desk actions with both the genre market and artist population lifecycle enabled. It collected offer receipts, adoption and held dates, time spent waiting at the desk, regional settlement and quarterly guitar-market evidence. The baseline used real acts, paid sessions, plant orders and retail inventory. The probe's choice of whom to sign and how to work each release was scripted.

| City and seed | Opening policy | Result |
|---|---|---|
| Detroit, 1001 | Ex-Musician, frugal, operators only. Paired legwork and wait runs. | Both exhausted the probe's 30 scouting attempts without a signing. |
| Memphis, 1002 | Ex-Musician, discerning, operators only. | Lowell Glover's “Marcie (Be Mine Tonight)” shipped February 14. Operators sold six copies in total against Wurlitzer's 12-copy minimum in a four-week window. The single reached the flop check's market threshold. |
| Nashville, 1003 | Pawn-Shop Owner, frugal, home shops and operators, staggered sessions. | Janet Peoples's “Reckless (I Need You)” shipped January 22 and settled as a flop. The initial policy cut only one usable side at the next session and stalled before its second release. |
| New York, 1004 | Trade Insider, discerning, working sales route. | The probe exhausted its scouting attempts without a signing. |

None of the initial openings received an offer. All four distinct seeds had 13 settled Hot 100 issues in the first quarter. Guitar shares ranged from 167 of 1,300 slots in Detroit to 216 of 1,300 in New York, above the card's contradiction threshold in each run. The Nashville rerun's second quarter was unproven at 120 of 1,300 slots. These are market readings. A founder must earn and hold the guitar card for a verdict stamp to appear in the drawer.

The Nashville rerun used normal cover rehearsals when the act had fewer than two usable songs. Three released singles settled as consecutive flops. “Achin' Blues” triggered **This Time For Sure** on May 27. The probe adopted it May 28 and held it June 21 after 24 in-game days with no credited desk waits or related legwork. The fourth single, “(Come On) Want Me All Over Again,” shipped July 26 and was recorded as a lean trial. Its eight-week result was still pending at the end of the August run. This verifies that the offer and lean follow-up can happen in an ordinary start. The run did not establish commercial recovery.

The catalog regression scene passed on seeds 1001, 1002 and 1003. The Debug build passed with one existing `HolderMoveChecks.Name` member-hiding warning.

The archived outputs are local `SimLogs/era1-*-opening.json` files. For example, after building Debug, run the following from the repository root with the Godot Mono console executable. Use a fresh `--run` name for each replay.

```powershell
& $godot --headless --path . SimTools/OpeningCashLockRunner.tscn -- --enable-genre-market-v2 --enable-artist-population-lifecycle --seed=1002 --town=memphis --archetype=ExMusician --policy=discerning --sell=operators --days=120 --conviction=legwork --run=era1-memphis-replay
& $godot --headless --path . SimTools/OpeningCashLockRunner.tscn -- --enable-genre-market-v2 --enable-artist-population-lifecycle --seed=1003 --town=nashville --archetype=PawnShopOwner --policy=frugal --sell=home --days=235 --sessions=4 --sequence=staggered --conviction=recovery --run=era1-nashville-replay
```

Human playtesting can follow a release from the studio to the operator, continue past scouting and signing setbacks, and time the first offer and mulling in the office. The automated runs leave real-world pacing, player choices, and the appeal of holding a contradicted card open.
