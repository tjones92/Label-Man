# Regional scenes: making each town sound like itself in 1960

Status: 2026-12-31. Audit done; your four decisions are in §10. **On by default:** walk-ins, station towns, the opening market (§7, 4f), and
faults 1, 2, 3a (room programmes), 4a (community placement), the local type mix (4e, §12), teen hops (3b, §6), rooms that value a band of their own (§12), act backgrounds (§7), talent gathers (4b) and the launch signing ear (4c), both in §7. Numbers marked *(proposed)* are starting points to tune, not history.
Raw data and scripts: `SimLogs/detroit-bills-2026-12-30/` (not committed). Probe: `SimTools/DetroitBillsProbe.tscn`.
Companions: [LocalSceneHistoricalAtlas.md](LocalSceneHistoricalAtlas.md) (sources by city),
[LocalSceneCityPlacement.md](LocalSceneCityPlacement.md) (today's placement weights).

## 1. The short version

A player who scouts Baltimore, Dallas and Boston in January 1960 hears almost the same town three times. Any two towns
share a median 84% of their genre mix. Four faults cause it, to be fixed in this order:

| # | Fault | Fix |
|---|---|---|
| 1 | Bookers can't hear. A room's choice of act has no link to how good its music is. | Book on how the act will sound in that room. |
| 2 | Solo singers are graded on their own playing, even with the house band behind them. | The band on the stand supplies the playing. |
| 3 | Every town has the same six rooms, with the wrong music in some of them. | Give each town its own room programme. |
| 4 | Genres are spread by city size times a few boosts, and every town draws the same talent. | Place acts by who lives there plus what pulls musicians in. |

The audit also found three smaller regional faults that work against #4 (§7): an act's home region is a random roll, New
Orleans, Pittsburgh and Washington have no radio station, and Memphis and Atlanta have no R&B station.

## 2. How this was measured

Eight seeds (1001 to 8008), Detroit office, **with the game's own profile** (`--default-simulation-profile`), reading the 14
opening days of bills for all 31 towns. Nothing was played forward, so this describes the opening only.

**Correction.** The first Detroit audit (same day) ran without the game profile. Its broad findings held, but several figures
moved. Use these:

| | Without profile | Real game |
|---|---|---|
| Solo acts in the pool, all towns | 37% | **74%** |
| Solo acts in sets, all towns | 62% | **81%** |
| Detroit unsigned acts heard in 10 days | 19 | 19 |
| of those, Capable or better | 4.9 | **3.8** |
| Promising or better | 1.9 | **1.5** |
| Strong | 0.6 | **0.4** |
| Seed 6006, the "dud" (Capable+ / Promising+ / Strong) | 2 / 0 / 0 | **3 / 1 / 0** |

Detroit is an ordinary town: the average town gives 3.7, 1.7 and 0.6 in performance rooms. The thin starts come from the
four faults, not from bad luck in one seed.

The historical targets are of three kinds, and the doc says which:

- **Sourced**: a named institution or a published history.
- **Census-based**: the population and audience shares already in `RegionalGenreTaste.cs`. That file calls them authored
  approximations of 1960 census totals, and its country-listening shares a judgement.
- **Judgement**: mine. No source found counts working acts by city and genre in 1960.

## 3. What 1960 should feel like

The test for a player: **with the town name hidden, could you guess where you are from a week of bills?**

| Town | What you should notice first | Basis |
|---|---|---|
| Detroit | R&B and vocal groups in show bars, serious jazz, gospel, and country taverns for Southern auto workers | Sourced: [Flame Show Bar](https://historicdetroit.org/buildings/flame-show-bar), [jazz and blues](https://daily.redbullmusicacademy.com/2015/08/detroit-jazz-and-blues), [country](https://www.metrotimes.com/news/country-music-in-detroit-2163008/), [Mattie Moss Clark](https://en.wikipedia.org/wiki/Mattie_Moss_Clark) |
| Nashville | Country and its writers; a separate R&B world | Sourced: [Night Train to Nashville](https://countrymusichalloffame.org/night-train-to-nashville) |
| New Orleans | R&B, traditional jazz, brass | Sourced: [Preservation Hall](https://www.preservationhall.com/about/) for jazz; R&B judgement |
| Chicago | Electric blues, gospel, R&B; folk at the [Gate of Horn](https://www.wikiwand.com/en/Gate_of_Horn); country bars in [Uptown](https://en.wikipedia.org/wiki/History_of_the_Appalachian_people_in_Chicago) | Sourced |
| Memphis | Blues, R&B, gospel, rockabilly | Sourced: [Stax Museum](https://staxmuseum.org/stax-museums-electronic-press-kit/); rockabilly judgement |
| New York | Everything, led by jazz, folk, vocal groups, Latin and professional pop | Sourced for [folk](https://www.mcny.org/exhibition/folk-city); rest judgement |
| Los Angeles | Studio pop, R&B, jazz, country, Mexican American dance bands | Partly sourced: [Local 47](https://afm47.org/archives/livemusic.html), [East LA](https://eastlarevue.com/historic/) |
| Philadelphia | Teen idols, vocal groups, soul and gospel, jazz | Partly sourced: [soul](https://philadelphiaencyclopedia.org/essays/soul-music/) |
| Baltimore, Washington | R&B and vocal groups on the theatre circuit; bluegrass around Washington | Sourced: [Royal Theatre](https://baltimoreheritage.org/event/27746/), [DC bluegrass](https://dcbu.org/tomgray/) |
| Boston | Folk in Cambridge, jazz, college dances | Sourced: [Club 47](https://historycambridge.org/Folk%20Music/Folk%20Tour%20Club%2047.html) |
| San Antonio | Conjunto, orquesta, West Side R&B, country | Sourced: [conjunto](https://www.tshaonline.org/handbook/entries/texas-mexican-conjunto) |
| Houston, Dallas | Blues and gospel around Duke/Peacock; country; rockabilly | Sourced for [Houston](https://www.tshaonline.org/handbook/entries/blues) |
| Seattle, Portland | Dance bands playing R&B-derived rock | Sourced: [Spanish Castle](https://www.historylink.org/File/3826) |
| Cleveland, Pittsburgh | R&B and vocal groups, jazz, and polka | Sourced for [polka](https://case.edu/ech/articles/p/polkas) and [Crawford Grill](https://www.heinzhistorycenter.org/blog/western-pennsylvania-history-the-crawford-grill/) |
| Denver, Minneapolis, Salt Lake City | Dance bands, folk, country; few Black-music acts | Census-based and judgement |

Two limits from the period:

- **Audiences were often segregated**, by law in much of the South and by custom elsewhere
  ([Rolling Stone](https://au.rollingstone.com/music/music-features/the-rope-the-forgotten-history-of-segregated-rock-roll-concerts-23426/)).
  The game puts R&B, blues and white rock and roll on the same club bill in every town.
- **1960 is before the coffeehouse boom in most towns.** Detroit's [Chessmate](https://www.jonimitchell.com/library/view.cfm?id=4927)
  booked live acts only from 1963.

## 4. Fault 1: bookers can't hear

**What happens.** Across all towns, 58% of sets grade Weak and 11% Promising or better. The room's own residents sound no better
than its one-night acts (club .448 against .449).

**Why.** `BookingWeight` (`Systems/LocalSceneRoomService.Rotation.cs:35`) reads `livePerformance`: 60% stage presence, 40%
line-up tightness. No singing, playing or songs. Its correlation with the music the player grades is 0.00. Tightness also
returns a full 1 when there is nobody to be tight with (`MusicianWorkService.Mean`), so a solo act averages .74 against .65 for a
group. That lifts solo acts from 74% of the pool to 81% of the sets.

**Fix.**

1. One shared function, `ScenePerformanceService.ExpectedSound(act, room)`: the voice, playing and song score the act would
   give in that room, before the night's luck. It uses the same rule as the real set, including fault 2's backing.
2. Booking weight becomes `exp(3 × (sound − .45)) × (1 + 2 × reputation) × room history` *(proposed)*. Residents are chosen by the
   same weight. Stage presence stays in as a smaller term, because a room does pay for a show.
3. A solo act's tightness reads as neutral, not perfect. For AI acts that also changes `livePerformance` in touring and
   media appearances, so it needs its own switch.

**What to expect.** An offline redraw of the same eight worlds (`book.py`, which roughly reproduces today's figures):

| Booking rule | Weak sets | Detroit unsigned in 10 days: Capable+ / Promising+ / Strong |
|---|---|---|
| Today (redrawn) | 56% | 3.5 / 1.0 / 0.4 |
| Fault 2 fixed only | 38% | 4.5 / 2.4 / 1.3 |
| Both, strength 3 | 23% | 9.3 / 4.8 / 2.0 |
| Both, strength 7 | 16% | 11.0 / 6.5 / 3.1 |

Strength 3 is the most I would go. Past that, the clubs do the player's scouting. If 9 Capable acts in ten days is already too
generous, use 1.5 to 2 (not yet tested).

**Built, on by default since 2026-12-30. A/B at the end of §5.** `ScenePerformanceService.ExpectedSound` and `HeardWeight` in `LocalSceneRoomService.Rotation.cs`.
Strength is `LocalScenes.BookerEar`, **1**, not the 3 proposed above: in the real game 3 gave Detroit about five Strong unsigned acts in
ten days, because standing engagements and room history compound the preference. Stage presence is a factor of 1 to 1.5. The solo
tightness fix (step 3) is not needed for booking any more and is not built. Real opening bills, seeds 1001 / 2002 / 3003 / 6006:

| Rule | Weak sets, all towns | Detroit unsigned in 10 days: Capable+ / Promising+ / Strong |
|---|---|---|
| Before | 59% | 3.3 / 1.5 / 0.5 |
| House band heard only | 38% | 7.8 / 3.0 / 0.8 |
| Both, strength 1 (chosen) | 30% | 9.0 / 4.5 / 2.3 |
| Both, strength 2 | 26% | 10.8 / 6.3 / 3.3 |
| Both, strength 3 | 23% | 11.8 / 7.5 / 4.8 |

Counts cover every room in town, so a player hears only some of them. Probe: `SimLogs/detroit-bills-2026-12-30/f12.py`.

**Switch** `--booker-hears`. Bookings feed pay, room standing and a little public recognition, so it needs an AI A/B.

## 5. Fault 2: the singer blamed for the band

**What happens.** A solo singer's playing averages .34. 73% of solo sets in performance rooms have a house band whose players
average .79 on skill. The band changes nothing you hear.

**Why.** `ScenePerformanceService.Resolve` averages `instrumentalSkill` over the act's own people only. For a singer that number is
technical skill minus .15 (`MemberAxesService.cs:46`), a fair guess at how well a singer plays and the wrong thing to hear.

**Fix.**

1. When backers are on the stand, Execution is 75% the backers and 25% the act *(proposed)*. The redraw above used a flat .70 for
   the backers, below the measured .79, to allow for one rehearsal.
2. A solo singer with no house band (coffeehouse, community hall) keeps today's rule: there they really are the whole sound.
3. **Say whose playing it was.** Mark the snapshot as backed, so the Ear and the notebook say "the house band carried it". Otherwise
   the player signs a singer for a rhythm section that stays behind at the club. The signing read must not take credit for the
   backers.
4. Applies to the player's own acts too. Rust, tiredness and hoarseness still come off the act's own share.

**Built, on by default since 2026-12-30. A/B at the end of §5.** Backers' real playing counts 75% behind a singer and 50% when nobody in the act sings lead
(judgement). The snapshot carries `HouseBand`; the notebook, the index card and the Ear name the house band, and it is never the
Ear's reason to sign or pass. Rehearsals and demos have no house band and are unchanged.

**Switch** `--house-band-heard`. Execution also feeds how much of the crowd stays, so run it in the same A/B as fault 1.
**Build it in the same slice as fault 1**: with booking on sound alone, unbacked singers would lose work they should get.

**A/B for faults 1 and 2** (104 weeks, `stw-hb` against `stw-mkt`, seeds 1001 / 2002). Major-family chart share: 1960 42 to 47% and 34 to
39%; 1961 41 to 35% and 36 to 41%. First signings, second half of 1960: 185 to 202 and 173 to 205; 1961: 919 to 923 and 881 to 926.
1960 album units fall 2.0% and 2.6%. The 1960 moves agree in sign on both seeds, the 1961 share move does not. Two seeds: none of this is
established.

**Related, for you to decide (§10).** Only 4% of the opening pool are bands. The type mix follows the year-end Hot 100
(`PeriodArtistTypeMix.cs`), which suits a record chart and not a Saturday-night dance. 79% of rock and roll acts are solo.

## 6. Fault 3: the same six rooms everywhere

**What happens.** `SceneRoomCatalog.Build` gives all 31 towns one template. Only the names differ. Share of sets, all towns:

| Room | Now | Problem |
|---|---|---|
| Club | Rock and roll 43, R&B 25, soul 15, blues 9, doo-wop 8 | One bill mixes audiences that rarely shared a room |
| Supper club | Teen pop 36, trad pop 34, easy 18, jazz 13 | Teenagers' acts in a room that serves cocktails |
| Coffeehouse | Folk 58, jazz 42 | Same in Boston and Billings; too much for 1960 outside a few towns |
| Community hall | R&B 40, soul 24, folk 17, doo-wop 13, gospel 5 | The church and community room has almost no gospel |
| Roadhouse | Country 40, folk 35, blues 24 | Coffeehouse folk acts fill the honky-tonk |

In Detroit the roadhouse is 44% blues and 28% each country and folk, and nothing at all is gospel. **New York's 18 Latin acts a
seed play no performance room**, because only Miami and San Antonio have a room that admits Latin music. Only 2% of Latin acts
nationally, and 7% of gospel, get a night in a performance room in the two weeks.

**Why.** Rooms admit whole genre families, then draw from everyone admitted. The biggest pool wins, whatever the room is for.

**Fix, in two steps.**

*3a. A programme per room per town (data and one draw rule, no new rooms).* Each room gets genre weights, such as Detroit's
roadhouse at country 75, blues 20, folk 5. **Each slot picks its music first, then the act within it**, so a small pool still gets
its nights. If nobody suits, it falls to the next genre on the list. The six types get defaults, and towns override them:

| Room | Default for 1960 *(proposed)* | Main overrides |
|---|---|---|
| Club | R&B 50, soul 15, blues 15, doo-wop 10, jazz 10 | Mountain and plains West: rock and roll led. Chicago: blues 35. New Orleans: R&B 70. Cleveland and Pittsburgh: add jazz |
| Supper club | Trad pop 45, easy 25, jazz 30 | New Orleans: traditional jazz 60. Miami: Latin 20 |
| Coffeehouse | Jazz 55, folk 45 | Folk 75 or more in New York, Boston, San Francisco, Denver, Minneapolis; rising everywhere to 1963 |
| Community hall | Gospel 60, doo-wop 20, R&B 20 | San Antonio: Tex-Mex 70. Miami: Latin 60. New York and Los Angeles: Latin 40. Mountain and plains West: folk and country dances |
| Roadhouse | Country 80, blues 10, rock and roll 10 | Memphis: country 55, blues 25, rock and roll 20. Baltimore and Washington: bluegrass under country and folk |

*3b. One new kind of room: the teen hop* (school gym, armory, ballroom; Friday and Saturday from 7 PM). Rock and roll, teen pop and
doo-wop move there from the club and the supper club. This is the biggest gap: those three genres are 32% of all acts. In the
Northwest and Minneapolis it is the main room in town. It touches save data, the map, hours, hearing, pay and about 27 places that
name a room type, so it is its own slice.

**Built 2026-12-30 (3b), on by default since 2026-12-31: `--teen-hops`** (needs `--town-room-programmes`; check `--teen-hop-check`). One hop a town, 31 in all, Friday and
Saturday 7 to 10 PM, 200 places before the town's scale, 75 cents at the door. The hall gives up rock and roll, teen pop and half its doo-wop; the club two
thirds of its rock and roll. The supper club had none to give. Names, shares, size and price are judgement.

- Very loud, on a bad hall sound: the beat comes through, words do not. No bar, so no drink with the act after a set. Records can be sold there for a 15% cut.
- Old saves: nights already booked are played as booked, residents whose music the room dropped are let go, and hops appear as new weeks are booked. A save
  made with hops loads with the switch off.
- Openings, 4 seeds: every town's hop fills three sets a night. Rock and roll, teen pop and doo-wop go from 448 to 614 sets a fortnight, and 15% more acts
  work. Hop sets are 21% weak and 30% promising or better, between the club (15 / 35) and the hall. Weak sets overall -.2 +/- .3 points. The hall turns to
  gospel, country and vocal groups, and is a little weaker (54 to 57% weak).
- Off, the opening bills are byte for byte what they were.
- Two years, 4 seeds, `stw-hop` against `stw-lt` (a hops-off rerun of seed 1001 matched `stw-lt` on every table compared): most of the chart holds. No genre's
  slots moved clearly except gospel (1961 year-end slots 2.0 to .25; 1.75 +/- .6 fewer). Act types hold. Signings, units and 1961 major share (+2.6 +/- 3.8 points)
  show nothing repeatable.
- **The label drop is mostly the control** (2026-12-31, `hoplab.py`, `hopwhy.py`, `hopref.py`). Fewer labels chart in 1961 than in `stw-lt`, 251 to 235, but
  `stw-lt` stands above every earlier arm (hb 226, tr 234, cp 230, cn 233), and hops sit among them. Either `stw-lt` ran high by luck or the type mix lifts
  the count and hops take it back; these runs cannot tell. In each world about 88 labels drop off and 73 others come on, much as between any two
  arms: independents and boutiques with one or two records. Losses and gains look alike in size, quality and closures.
  The gospel drop goes the same way: only `stw-lt` had 2 year-end records, the rest 0 to .8. The top four's share is the highest of the six arms (19.5%
  against 15.5 to 18.8) but +2 +/- 2 on the four older ones. Type mix and hops together match the world before both. Turned on by the author.

Leave out polka: the game has no such genre. A line of flavour text in Cleveland, Chicago and Pittsburgh can carry it.

**Switches** `--town-room-programmes`, `--teen-hops`. Both change which AI acts work, so both need an A/B.

**Built 2026-12-30 (3a), on by default since that day: `--town-room-programmes`** (`Systems/SceneRoomProgrammes.cs`). One line of shares per town. A
resident still closes the night, but a resident's place is now a place for a kind of music, drawn from the shares. Every other
slot draws its music, then takes that music's next act. The poster's description is written from the shares. Later years scale each
share by how far that music's national audience has moved since 1960 (held between a third and three times). Relocation, label
funding, record tables and the booker's "we don't put that on" all ask the same question (`room.Plays`).

Two temporary choices until the teen hop exists: the community hall holds the record hop, and most clubs keep 5 to 25% rock and roll.

Opening two weeks, share of sets, seeds 1001, 2002, 3003 and 6006:

| Room | Before | Now |
|---|---|---|
| Club | Rock and roll 43, R&B 28, soul 13, blues 9, doo-wop 8 | R&B 42, rock and roll 19, jazz 13, blues 12, soul 9 |
| Supper club | Teen pop 37, trad pop 33, easy 17, jazz 13 | Trad pop 42, jazz 32, easy 25 |
| Coffeehouse | Folk 55, jazz 45 | Folk 53, jazz 46, and it now differs by town |
| Community hall | R&B 41, soul 21, folk 19, doo-wop 13, gospel 5 | Gospel 28, rock and roll 26, teen pop 15, doo-wop 12, R&B 6, Latin 5 |
| Roadhouse | Folk 39, country 38, blues 23 | Country 66, rock and roll 24, blues 5, folk 4 |

The bills are as good as before (31% weak sets against 30%; 26% Promising or better against 27%). **Cost:** teen pop loses its place in the supper club, so about a
third as many teen pop acts get a stage in the two weeks. That is what the teen hop is for.

*Where a town's own acts can't fill its programme it still shows.* Billings had one to three acts playing in the two weeks, so its rooms play
whatever they have. That is fault 4, not this one.

### What the towns had

Searched 2026-12-30. **No source gives a count of rooms, or of nights by music, for any town in 1960**, so every share is judgement. Most of this
comes from search summaries, not pages read in full. Black clubs, jazz rooms and folk clubs are well covered. Teen dances, gospel programmes, country bars and
supper clubs are thin almost everywhere, because fewer people wrote about them.

| Town | What sources show, around 1960 | Used for |
|---|---|---|
| New York | Gaslight (1958) and the Village; Birdland, Five Spot, Vanguard; Latin dancing at the Palladium and Hunts Point Palace | Coffeehouse folk 75; supper club jazz 50; hall Latin 40 |
| Boston | Club 47 (1958); Wally's; Totem Pole Ballroom and Arena hops | Coffeehouse folk 75; hall led by dances |
| Philadelphia | Uptown Theater, Pep's; Bandstand-era hops and rinks | Club jazz and soul 20 each; hall doo-wop and teen |
| Baltimore, Washington | [Bluegrass bars](https://www.baltimoremagazine.com/section/artsentertainment/history-rebirth-bluegrass-baltimore/) such as the 79 Club; Washington [a country capital of the East](https://nodepression.org/washington-dc-once-the-capital-of-bluegrass/); Bohemian Caverns, Howard, Royal | Roadhouse bluegrass 25; Washington club jazz 25 |
| Pittsburgh | Crawford Grill, Hurricane; Danceland (teens, polka, country, doo-wop) | Club jazz 25; hall doo-wop 35 |
| Chicago | South and West Side blues taverns; Gate of Horn; country bars on Madison, Clark and in Uptown | Club blues 35; coffeehouse folk 65 |
| Detroit | Flame Show Bar and John R; [country bars for southern migrants](https://metrotimes.com/news/an-excerpt-from-detroit-country-music-2145448) (about 25 in a 1973 report) | Roadhouse country 80 |
| Cleveland | Gleason's, Leo's; many polka halls and ethnic teen dances | Hall led by gospel and dances. No polka genre |
| Cincinnati | [Bluegrass centre of the industrial Ohio towns](https://muse.jhu.edu/book/82432); Babe Baker's jazz | Roadhouse bluegrass 20 |
| Minneapolis | Scholar coffeehouse; [Prom Ballroom mixing big bands and rock and roll](https://en.wikipedia.org/wiki/Prom_Ballroom); the Flame (country) | Hall rock and roll 50; coffeehouse folk 75 |
| St. Louis | [Gaslight Square](https://en.wikipedia.org/wiki/Gaslight_Square,_St._Louis); Club Imperial | Supper club jazz 45 |
| Kansas City | [Jazz in long decline, Orchid Room still going](https://theclio.com/entry/213537) | Club jazz 35, down from its fame |
| Omaha | [Dreamland](https://historyharvest.unl.edu/collections/show/2); [Peony Park radio dances](https://omahamagazine.com/articles/nostalgia-aint-what-it-used-to-be/) | Hall rock and roll 40, teen 30 |
| Nashville | [Jefferson Street clubs; Ryman; Printer's Alley](https://tennesseeencyclopedia.net/?p=1331) | Club R&B 60; roadhouse country 95 |
| Memphis | [Club Handy](https://en.wikipedia.org/wiki/Club_Handy) and Beale; all-night gospel sings | Club blues 35; hall gospel 75 |
| Atlanta | [Royal Peacock](https://www.atlantahistorycenter.com/blog/vanishing-black-atlanta-atlantas-club-beautiful-the-royal-peacock/) and Auburn Avenue; [gospel nights filling the auditorium](https://content.time.com/time/magazine/article/0,9171,936452,00.html) | Club R&B 60; hall gospel 75 |
| New Orleans | [Dew Drop Inn](https://www.wabe.org/?p=33463); traditional jazz halls. No 1960 folk room found | Club R&B 70; supper club jazz 65; coffeehouse jazz 70 |
| Miami | [Overtown's clubs](https://www.theblackarchives.org/collections/featured-collection/the-clyde-killens-papers-1930-1960/); Cuban exile supper clubs from the early 1960s | Club R&B 60; hall Latin 60 (perhaps a year or two early) |
| Dallas, Houston | Longhorn Ballroom, Big D Jamboree; Rubaiyat (1959); Dowling Street, Eldorado Ballroom | Club blues 30 to 35; Dallas coffeehouse folk 60, Houston 35 |
| San Antonio | Lerma's conjunto hall; Keyhole Club | Hall Tex-Mex 70 |
| Phoenix, Albuquerque | Calderon Ballroom; [Al Hurricane working both Chicano and country rooms](https://en.wikipedia.org/wiki/Al_Hurricane) | Hall Tex-Mex 40 to 45. Albuquerque is very thin |
| Denver, Salt Lake City, Billings | Rossonian, Exodus (1959); Terrace Ballroom; Billings supper clubs | Denver coffeehouse folk 80. Salt Lake City and Billings mostly judgement |
| Los Angeles | Ash Grove (1958); El Monte Legion Stadium; [Boyle Heights](https://scalar.usc.edu/hc/jewish-histories-boyle-heights/the-paramount-ballroom) and [East LA halls](https://lataco.com/east-la-latin-strip); Palomino | Hall Latin and Tex-Mex 40 together |
| San Francisco | Blackhawk, Bop City, hungry i; Oakland's Seventh Street; Sweet's Ballroom | Supper club jazz 55; hall Latin 25 |
| Seattle, Portland | [Teen dances at the Spanish Castle from 1959](https://www.pnwbands.com/spanishcastle.html), [Birdland](https://www.historylink.org/file/8415), [country dance halls](https://historylink.org/File/7441); Williams Avenue jazz | Hall rock and roll 55 to 60; Portland club jazz 35 |

### When the coffeehouses came

Added 2026-12-31, `--early-coffeehouses`. **On by default** since 2027-01-01 (author); turn it off with `--no-early-coffeehouses`. Every town had a folk coffeehouse open two nights a week from 1 January 1960. The record doesn't support that.
In towns that got theirs later, ours now opens **Saturdays only** until the year below, then Friday and Saturday. Before that year it stands for the odd
folk night in a college hall or back room. That reading is judgement.

| Town | What was found | Two nights from |
|---|---|---|
| Seattle | [Cafe Encore, 1958](https://historylink.org/file/22750); [The Door, 1959](https://pauldorpat.com/2023/04/20/seattle-now-then-the-door-1959) | 1960 |
| Philadelphia | [Gilded Cage, 1956](https://larbam.blogspot.com/2024/01/electric-factory-in-philadelphia-by.html) | 1960 |
| Pittsburgh | [Cappuccino, late 1959, and the Lamplight two months later](https://pittsburghquarterly.com/?p=30312) | 1960 |
| Washington | [Coffee 'n' Confusion, August 1959](https://www.stanleymeisler.com/article/letter-from-washington) | 1960 |
| St. Louis | [Laughing Buddha, late 1950s to early 1960s](https://restaurant-ingthroughhistory.com/2009/09/28/way-out-coffeehouses/), no exact date | 1960 |
| Salt Lake City | [The "Abyss"](https://folkworks.org/polly-stewart-salt-lake-folk-revival/), about 1957 to 1961, no exact date | 1960 |
| Phoenix | [A November 1960 article on its coffee houses](https://uamr.lib.arizona.edu/subject-headings/phoenix-restaurants-lunchrooms-etc) | 1960 |
| Houston | [The Jester, 1961 or 1962](https://artsandculture.google.com/story/MwVRNxQsnXtLWw); sources differ | 1961 |
| Cleveland | [La Cave, 1962](https://clevelandhistorical.org/items/show/1049) | 1962 |
| Portland | [Early 1960s](https://historycooperative.org/journal/music-on-the-cusp-from-folk-to-acid-rock-in-portland-coffeehouses-1967-1970/) | 1962 |
| Detroit | Chessmate, live acts from 1963 (§3) | 1963 |
| Kansas City | [Vanguard, 1963](https://kclibrary.org/blog/50-years-ago-cowtown-ballroom-ruled-era-kansas-city-kcq-turns-back-clock) | 1963 |
| New Orleans | [Quorum, 1963](https://en.wikipedia.org/wiki/The_Quorum_(coffee_house)) | 1963 |
| Albuquerque, Atlanta, Baltimore, Billings, Cincinnati, Memphis, Miami, Nashville, Omaha, San Antonio | Nothing found with an opening date | 1963, by judgement: folk reached network television with [Hootenanny that April](https://en.wikipedia.org/wiki/Hootenanny_(TV_series)) |

Towns not listed already had one by 1960 (table above). Not finding a coffeehouse isn't proof there was none: Baltimore is the likeliest to be wrong.
The dates are when a room opened, not how many nights it ran; no source gave nights.

**A year, empty sets, without and with the switch.** One run each, so single towns are rough.

| | Touring on, seed 1001 | Touring on, 2002 | Touring off, 1001 | Touring off, 2002 |
|---|---|---|---|---|
| All towns | 501 to 435 | 524 to 504 | 604 to 461 | 851 to 681 |
| Omaha | 64 to 43 | 36 to 30 | 24 to 24 | 105 to 63 |
| Billings | 37 to 33 | 33 to 31 | 15 to 15 | 105 to 53 |
| Portland | 19 to 18 | 38 to 20 | 15 to 15 | 15 to 14 |
| Worse | Phoenix 29 to 33 | Phoenix 77 to 89 | none by more than 1 | Salt Lake City 53 to 89 |

**It removes dates more than it fills them.** Coffeehouses open about 2,500 fewer sets a year. Omaha's went from 51 empty of 312 to 29 of 156 on seed 1001, and 26 of
312 to 22 of 156 on 2002, so a Saturday there is no easier to fill than before. What's left is a shortage of folk and jazz acts near those towns. Billings on seed 1001 is a
different gap: 23 of its 33 are country sets in the roadhouse.

**Side effects.** Folk's share of all sets falls 1.6 to 1.7 points and jazz's .9 to 1.4, as intended. Live pay moves by less than 1%. Single units are unchanged. Albums sold moved
-2.9% and +2.8% with touring on, +1.7% and +1.6% with it off. The top four firms' chart share moved both ways, which looks like noise. Switch off is byte-identical (148 files, two seeds).

**Not checked:** 1961 to 1963, when the second nights arrive. No 104-week or decade run.

### Segregated rooms

Shown only to a player standing in the room, on the venue page, until 2 July 1964. One line, no comment, and no effect on play
(`SceneRoomCharacter.SeparateSeatingSeen`).

- **Sourced:** Memphis, a [side entrance and balcony at Ellis Auditorium](https://en.wikipedia.org/wiki/Ellis_Auditorium). New Orleans, a [1956 state law requiring separate seating at
  entertainments](https://law.justia.com/cases/federal/district-courts/FSupp/219/204/1438422/), struck down in 1963. Atlanta and the South generally, [ropes, balconies and separate doors](https://au.rollingstone.com/music/music-features/the-rope-the-forgotten-history-of-segregated-rock-roll-concerts-23426/) at concerts.
- **Inferred, not sourced for a music room:** Nashville, Miami, Dallas and Houston. The wording of the signs is mine.
- **No sign:** San Antonio (its Keyhole Club was mixed), Baltimore, Washington, and every town outside the South. Los Angeles, Seattle and Minneapolis had real
  exclusions, but by door policy and licensing, with nothing on a wall to see.

## 7. Fault 4: every town drawn from the same bag

### What happens

| | Now | What the town's population suggests |
|---|---|---|
| Baltimore's pool in Black-music genres | 34%, **below** the national 38% | Well above: 22% of the metro area, against about 12% across these cities |
| Washington | 34% | Well above, 24% |
| Atlanta | 35% | Well above, 23% |
| Atlanta and Boston | 91% the same mix | The two should be far apart |
| Baltimore and Dallas | 89% the same | |
| Memphis and Detroit | 94% the same | |
| Nashville acts who aren't country | 65% of 510 | A small city with one dominant trade |

"Black-music genres" means R&B, soul, blues, gospel, doo-wop and jazz. It describes audiences and communities, not who may
play what.

### Why

`SceneCityPlacement.Weight` is **city opportunity × genre fit**.

- **Opportunity is one number for all genres.** Nashville gets 5.8% of the country's acts on 0.6% of the population of these
  cities, about nine times its size. Memphis gets nearly five times. The lift that should serve country and R&B also hands Nashville
  more teen pop acts than Baltimore, Washington and Pittsburgh put together, while Pittsburgh gets about a third of its size.
- **Fit is 1 unless someone wrote a boost.** Baltimore, Washington, Atlanta, Pittsburgh and Cleveland have none, so they get the
  national average.
- **Talent has one curve.** `GenerateMusician` rolls the same averages for every genre and town
  (`Systems/ArtistManager.cs`, technical .45, creativity .40, presence .42). Average sound is about .39 in nearly every town and
  genre; Classical is the exception. Chicago's blues acts average .373, against .377 for blues acts nationally.
- **Signed acts are no better than unsigned ones**: .391 and .391. A label deal tells the player nothing.

One independent check: of 301 American groups formed 1948 to 1961 with a listed starting place in MusicBrainz, 23% began in greater
New York, 14% in Los Angeles, 5% in Philadelphia, 5% in Detroit, 4% in Chicago, 3% in Memphis and 1% in Nashville. It covers groups
only, leans to the famous, and is partial (500 of 604 records before the service refused more). It still suggests that New York is a
bit low and Nashville far too high for groups. Nashville's strength was singers, writers and players.

### Fix

**4a. Placement from two parts** (`--community-placement`):

> weight(city, genre) = **community** (population^.85 × that audience's local share) + **pull** (a share of the nation's acts in that
> genre drawn by its studios, labels, clubs and publishers)

Community uses the shares already in `RegionalGenreTaste.cs`, so the town's musicians and its buyers finally agree. Pull is per genre,
so Nashville's pull brings country singers and not teen idols. Starting pulls *(judgement)*, as a percentage of the nation's acts
in each genre:

| Genre | Pulled to |
|---|---|
| Country | Nashville 24, Los Angeles 7, Dallas 3, Houston 3, Cincinnati 2, Washington 1.5, Memphis 1 |
| R&B | New Orleans 8, Detroit 5, Los Angeles 5, Memphis 4.5, Chicago 3, Houston 3, New York 2, Cincinnati 1.5, Nashville 1 |
| Soul | Detroit 7, Memphis 4.5, Chicago 4, Philadelphia 3, New Orleans 3, Atlanta 1.5 |
| Blues | Chicago 18, Memphis 9, Houston 5, St. Louis 4, Los Angeles 4, Detroit 3, Dallas 2 |
| Gospel | Chicago 10, Detroit 4, Philadelphia 3, Memphis 3, Los Angeles 3, and 2 each for Houston, Nashville, Atlanta, New Orleans |
| Jazz | New York 24, New Orleans 9, Los Angeles 7, Chicago 5, Philadelphia 5, Detroit 4, San Francisco 4, Kansas City 2, Pittsburgh 1.5 |
| Doo-wop | New York 13, Los Angeles 7, Philadelphia 6, Pittsburgh 3, Chicago 3, Baltimore 2, Detroit 2 |
| Teen pop | Philadelphia 9, Los Angeles 8, New York 6 |
| Trad pop, easy listening | Los Angeles 9 to 10, New York 9, Chicago 2 |
| Rock and roll | Los Angeles 5, Memphis 3.5, Dallas 2, Houston 1.5, 1 each for Phoenix, Albuquerque, New Orleans, Seattle |
| Folk | New York 16, Boston 7, San Francisco 6, Chicago 4, Los Angeles 4, Denver 2, Minneapolis 1, Philadelphia 1 |
| Latin, Tex-Mex | New York 12, Miami 10, Los Angeles 3; San Antonio 35, Houston 5, Dallas 2 |

What those numbers give (`proto.py`, applied to the same 6,857 acts, so national genre totals do not move):

| Town | Acts now | Acts after | Black-music genres now → after | Stands out for (national share) |
|---|---|---|---|---|
| New York | 1102 | 1027 | 35 → 35% | Jazz 9 (5), folk 10 (6), doo-wop 5 (4) |
| Los Angeles | 838 | 771 | 33 → 27% | Easy 7 (5), trad pop 14 (10), teen pop 15 (11) |
| Chicago | 675 | 639 | 46 → 49% | Blues 9 (4), gospel 3 (2), soul 12 (9) |
| Philadelphia | 352 | 470 | 41 → 41% | Teen pop 23 (11), doo-wop 6 (4), soul 13 (9) |
| Detroit | 496 | 439 | 56 → 56% | Soul 18 (9), R&B 23 (15) |
| New Orleans | 278 | 269 | 59 → 75% | R&B 42 (15), jazz 12 (5), soul 15 (9) |
| Memphis | 436 | 254 | 55 → 64% | Blues 11 (4), soul 18 (9), R&B 29 (15) |
| San Francisco | 237 | 245 | 31 → 31% | Folk 14 (6), jazz 7 (5) |
| Washington | 123 | 228 | 34 → 48% | Soul 14 (9), R&B 20 (15) |
| Houston | 179 | 221 | 42 → 49% | Blues 8 (4), country 12 (7), R&B 26 (15) |
| St. Louis | 122 | 198 | 37 → 40% | Blues 8 (4) |
| Baltimore | 84 | 189 | 34 → 49% | Doo-wop 7 (4), soul 14 (9), R&B 20 (15) |
| Boston | 180 | 182 | 34 → 11% | Folk 21 (6), rock and roll 23 (17) |
| Pittsburgh | 86 | 180 | 37 → 29% | Doo-wop 7 (4), rock and roll 22 (17) |
| Nashville | 510 | 179 | 23 → 20% | Country 66 (7) |
| Cleveland | 112 | 159 | 37 → 37% | Still close to the national mix |
| Dallas | 150 | 154 | 31 → 28% | Country 17 (7), rock and roll 28 (17) |
| Atlanta | 148 | 136 | 35 → 52% | Soul 20 (9), R&B 18 (15), gospel 4 (2) |
| Cincinnati | 90 | 125 | 37 → 39% | Country 13 (7), R&B 24 (15) |
| Minneapolis | 78 | 98 | 22 → 8% | Folk 11 (6), rock and roll 27 (17) |
| Seattle | 74 | 91 | 23 → 14% | Rock and roll 35 (17) |
| San Antonio | 104 | 74 | 30 → 19% | Tex-Mex 9 (0.2), Latin 9 (1) |

The typical town moves from 11% unlike the nation to 21%. The correlation between a town's Black population share and its Black-music share
rises from .72 to .91. The remaining nine towns are in the script's output.

**Known rough edges in this first cut:** New Orleans R&B at 42% and Albuquerque rock and roll at 49% are too much; Boston and
Pittsburgh lose too much R&B and jazz; Cleveland needs a character; country barely tracks its local audience better than today.
Tune to this rule: no genre above about 35% of a town, except country in Nashville.

**4b. Better acts gather where the music is** (`--talent-gathers`). Do not raise skill by town: that lifts the whole country and moves
the charts. Placement runs after an act's skills are rolled, so let stronger acts lean toward their genre's pull cities. The nation
keeps exactly the same acts and only their addresses change. Target: the leading town for a genre averages .03 to .05 above the
rest.

**Built and on by default 2026-12-31: `--talent-gathers=0.04`** (control: 0; `Systems/SceneTalentGathering.cs`, checked by `--local-type-mix-check`). Once an act's skills are rolled it may think
again about its town. Each town leans up or down in each music: strong acts leave the towns that lean down for the ones that lean up, and weak ones go the other way. The leans cancel out and the two
flows are equal, so towns keep their size, and the nation keeps the same acts. A town's lean is the square root of two things multiplied: its draw against the biggest draw, and how much of its scene was
drawn in. It is set per music so the biggest draw leads by .04. An act keeps the type and background rolled for its first town.

The first version (`--talent-gathers=0.8`, gone) counted only how much of a town's scene was drawn in. That rewarded importing musicians, not having a big scene: it left New York jazz
and New Orleans R&B behind and made Nashville the best R&B town. Washington now has draws of 1.5% in jazz and R&B *(judgement)*; it had none, and was the weakest of the bigger jazz towns.

| Lead over the other towns, eight opening worlds | First rule | Now |
|---|---|---|
| New York jazz | .015 | .033 |
| New Orleans R&B | .020 | .040 |
| Nashville country | .076 | .046 |
| San Antonio Tex-Mex | .094 | .035 |
| Los Angeles rock and roll | .017 | .041 |
| Memphis blues | .033 | .003 |
| Philadelphia doo-wop | .028 | .009 |
| Average of 23 pairs | .032 | .034 |

Second towns now lead by less where one town dominates. Washington jazz .443 to .509, R&B .488 to .509; Baltimore R&B .490 to .473.
Two years on four seeds (`stw-tg4`, 1001 / 3003 / 5005 / 7007, with 4c on) against neither piece (`stw-y63`, `stw-ctl4`): single units +.1 +/- .2 million, album units +6.4 +/- 3.4, Major share of the
Hot 100 +2.5 +/- .3 (of 15.9%), Major Top 10 +6.1 +/- 2.5 (of 17.9%), Independent Hot 100 -4.1 +/- .8 (of 45.0%), Independent Top 10 -10.9 +/- 2.3 (of 45.0%), labels alive 0 +/- 2. The typical MidTier's cash is
-$18,000 +/- 56,000, so the earlier two-seed warning does not hold. These runs came before the fix below.

**To the end of 1963** (2026-12-31, both pieces on, `stw-g63`, against neither, `stw-y63` on 1001 / 3003 and `stw-n63` on 5005 / 7007; `y4.py`, `maj.py`). Change in points, four-world mean:

| | 1960 | 1961 | 1962 | 1963 | All four |
|---|---|---|---|---|---|
| Independents, Top 10 (45.8 without) | -9.0 +/- 5.4 | -4.5 +/- 5.0 | +.7 +/- 6.4 | +6.4 +/- 1.4 | -1.6 +/- 2.7 |
| Majors, Top 10 (19.1 without) | +4.3 +/- 2.2 | +7.8 +/- 4.6 | +3.4 +/- 2.7 | +2.0 +/- 2.8 | +4.4 +/- 2.3 |
| Independents, Hot 100 (48.0 without) | -3.1 +/- 2.0 | -2.7 +/- 1.9 | -1.4 +/- 4.5 | -.2 +/- 3.1 | -1.9 +/- 2.4 |
| Majors, Hot 100 (17.5 without) | +1.7 +/- .5 | +2.7 +/- 1.9 | +3.5 +/- 1.9 | +3.1 +/- 2.6 | +2.8 +/- 1.4 |

The Independents' loss is an opening effect that fades. The Majors' gain is flat after 1961: it climbs in two worlds and vanishes in the other two. Single units and label numbers do not move.
The 1001 and 3003 controls were run before the Washington draws and the crossing-town fix. The decade run is still owed.

**Crossing town** (fixed 2026-12-31). When a room could not fill its bill, the remaining sets moved an hour earlier, which could take away the hour an act needs to come from its other room. They now
move only as far as that act's other set allows.

**4c. A label deal should mean something** (`--launch-signing-ear`). Opening rosters weigh quality at about the same size as a flat +.4
genre bonus, then draw from the top ten (`RosterManager.cs:384-416`). Give quality more weight. Target: signed acts average .04 to .06 above
unsigned, Majors above Independents. This moves talent onto rosters and will move the charts, so it goes **last**, alone.

**Built and on by default 2026-12-31: `--launch-signing-ear=1`** (control: 0) (`RosterManager.SceneInitialization.cs`, `SecondHearing`). More weight on quality did nothing: the opening draft has 3,000 acts
for about 2,930 places, so nearly everybody is signed whatever the labels think. The labels needed somebody to turn down. Now a label filling a place may also hear another act
of the same music, kind and part of the world from the 4,000 made after the draft, and keeps whichever sounds better to it. How many it hears is its scouting ability times
2.5 for a Major, 1.25 for a MidTier, 1 for an Independent and .8 below *(judgement)*. The draft itself is untouched, so every tier signs exactly as many acts, of the same
genres and types. Opening stars are not touched either. On its own: signed .556, unsigned .506; Majors .597, MidTiers .573, Independents .552, Small .542.

**A bigger unsigned pool: measured, not adopted** (2026-12-31; `--opening-pool=N` sets every act on opening day, signed or not; 7,000 without it). Opening on seeds 1001 to 4004, `pool.py`:

| Acts in the world | 7,000 | 10,000 | 14,000 |
|---|---|---|---|
| Signed average | .557 | .560 | .562 |
| Majors' average | .589 | .600 | .601 |
| Unsigned acts at .75 or better, whole country | 69 | 156 | 272 |
| Unsigned acts who play somewhere in the first two weeks | 18% | 13% | 10% |
| Set slots played by signed acts | 48% | 37% | 28% |
| Detroit's first ten days: Capable or better / Promising or better | 8.5 / 4.3 | 15.5 / 6.8 | 14.3 / 7.3 |

Signed acts hardly improve, because the ear hears a fixed number of acts however many there are. Two years at 10,000 (`stw-p10`, seeds 1001 and 3003, against `stw-both`): sales, genres, signings and label
numbers hold; tier shares move within noise. The pool grows by itself anyway: about 2,250 new acts form a year, so 4,000 unsigned becomes 8,400 by the end of 1961.

**4d. The other things a town hears.** Without these the new scenes sit under a radio dial that contradicts them.

- **Stations: built** (`--historical-station-towns`, `Systems/Radio/StationTowns.cs`). They used to be dealt out alphabetically, and the list
  ran out before New Orleans, Pittsburgh and Washington. Each region keeps its 11 reporters, now shared by how many AM stations each town
  had in 1960, counted from the station directory in the 1960 [Radio Annual](https://archive.org/details/radio00radi) (a scan, so right to
  within a station or two; New York 19 with Newark, Los Angeles 19, Chicago 17, Detroit 10, Billings 5). Specialist formats go to towns with the
  audience: R&B to Memphis, Baltimore and Detroit; country to Nashville and Kansas City; gospel to New Orleans and Houston, where it used
  to be Denver and Kansas City. Detroit goes from one station to three. A station never changes town, and older saves keep the towns
  they were played with. The same book lists Black-programmed stations in about 20 of our towns. We have three R&B reporters in the whole
  country, because the national format share allows 4%. Raising that is a separate question.
- **Walk-ins and the hired scout: built** (player only, no switch). They read `homeRegion`, a leftover random roll that matches an act's real base
  about 15% of the time, and drew only from acts formally looking for a deal: one act in the Great Lakes on opening day. Now a scout's
  night out finds unsigned acts in the office's own town, and callers are acts keen for a deal, 80% from the town *(judgement)* and the rest
  from the region. Hiring a free musician favours people who really live nearby.
- **Local taste** (`PlayerDesk.LocalAppeal.cs:47`) and act moves (`SceneDynamicsMobility.cs`) read the same placement table. After 4a, Fit
  must be redefined as local share over national share, or player taste lifts will jump.

**4e. The local mix is its own thing.** See §12.

**4f. Nobody was looking for a deal** (`--opening-market-mid-cycle`, built, on by default). An act looks for a label for 78 weeks, then rests
for 52. The 4,000 unsigned acts the game opens with all started at the beginning of a rest. So 6 acts in the country wanted a deal on
opening day, about 530 by April and 1,600 by October. Then nearly 4,000 started looking in the last week of December. The switch
starts them partway through the cycle, so about 2,400 are looking from the first day. The number of acts does not change.

### Outside this directive

**Act backgrounds** (`--act-backgrounds`, `Systems/ActBackgrounds.cs`, built and on by default 2026-12-31). The namer gave every rock and roll, folk, country,
teen pop and trad pop act a white background. Fats Domino, Chuck Berry, Odetta and Nat King Cole say otherwise. Now a keyed share is Black: rock and roll 25%, trad
pop 15%, teen pop and comedy 12%, folk 8%, easy listening 6%, country 1%, ska and reggae 95%. *(judgement, no count found)* The share follows the town, from
.15 to 2 times: rock and roll is 48% in Memphis, 9% in Seattle, 0 to 2% in Billings and Salt Lake City; 29% over the country. Names follow. No bill moves, but the road does
(`HardRoadRules`). R&B, blues, gospel, jazz and doo-wop keep the namer's own 80%. Line-ups are still one background each: no mixed groups.

## 8. Build order

| Slice | Contents | AI A/B |
|---|---|---|
| 0 | Walk-ins and the hired scout find real local acts. **Built** | No |
| 4 | Station towns and formats, moved up at your request. **Built, on by default since 2026-12-30** | Yes |
| 4f | Opening market mid-cycle. **Built, on by default since 2026-12-30** | Yes |
| 1 | Faults 1 and 2: `ExpectedSound`, booking, backing, "the house band carried it". **Built, on by default since 2026-12-30** | Yes, one run for both |
| 2 | Fault 3a: town room programmes, with signs on segregated rooms. **Built, on by default** | Yes |
| 3 | Fault 4a: community placement, with Fit redefined. **Built, on by default since 2026-12-30** | Yes, the big one |
| 3b | Fault 4e: the local type mix (§12). **Built, on by default since 2026-12-30** | Yes |
| 5 | Fault 3b: teen hops. **Built, on by default since 2026-12-31** | Yes |
| 6 | Fault 4b: talent gathers. **Built, on by default since 2026-12-31** | Yes |
| 7 | Fault 4c: launch signing ear. **Built, on by default since 2026-12-31** | Yes, alone |

This keeps your 1-4 order, with one exception: the teen hop waits until the placement it depends on is in.

**Result for slice 2 (3a)** (2026-12-30, 104 weeks, seeds 1001 / 2002 / 3003 / 4004, `stw-tr` against `stw-hb`). Change, programmes minus
control, with the standard error of the four-seed mean:

| | 1001 | 2002 | 3003 | 4004 | Mean |
|---|---|---|---|---|---|
| Rock and roll, 1961 year-end places | -8 | -6 | -2 | +2 | -3.5 +/- 2.2 |
| Rock and roll, 1960 | -2 | 0 | -4 | +6 | 0 |
| Traditional pop, 1961 | +4 | +3 | -4 | +5 | +2.0 +/- 2.0 |
| Major-family chart share 1960, points | -6.4 | +0.9 | -5.2 | -5.0 | -3.9 +/- 1.6 |
| Major-family chart share 1961, points | +6.8 | +2.9 | +3.8 | -6.2 | +1.8 +/- 2.8 |
| First signings, 1961 | +66 | +9 | +13 | +19 | +27 |

Seeds 3003 and 4004 were added because the first two both lost rock and roll in 1961. The new pair averages zero, so the loss is not
established, but a small one is not ruled out. Single units are unchanged; album units move -2% to +7%. The 1960 major share is the one to
watch. Nothing past 1961 was run.

**Result for slice 3 (4a)** (2026-12-30, 104 weeks, seeds 1001 / 2002 / 3003 / 4004, `stw-cp` against `stw-tr`; opening bills on 16 seeds,
`f4-on` against `f3-on`).

- Labels do not starve: empty rosters and open slots stay near nil in every town, and active labels end 513-584 against 518-531.
- Nashville's labels shrink: average roster 5.9 to 4.4 acts (-1.5 +/- .7), units 14.8M to 10.6M (-4.2 +/- 1.4). Memphis holds.
- Major-family chart share: 1960 +1.3 points, 1961 +3.7 +/- 5.1. No shift established.
- Nashville's weak sets rise by 9.7 +/- 2.3 points (24.8 to 34.5%), on both halves of the seeds. About half is thin choice: its rooms play
  jazz, folk, blues and soul, and the town now has two to five working acts in each. The rest is not explained.
- Dallas's weak sets looked 11 points worse on the first eight seeds and 2 better on the next eight: +4.4 +/- 2.7 over all sixteen, against
  +.2 predicted from its music and choice. Chance; nothing to fix.
- Do not judge one town on four seeds; its weak share moves by several points between draws. `label-scouting-vacancy-weekly` lists
  a label only once it has scouted, except when nobody scouts in week 1, so its 1960 averages are not comparable between runs.

**4a with a stronger Nashville** (same day; `stw-cn`, bills `f5-on`). The figures above are for the first pull table. Nashville's pulls were
then raised for its Jefferson Street and Excello side: R&B .7 to 2, soul 0 to 1.3, blues 0 to 1.5, gospel 2 to 4, jazz 0 to 1 *(judgement)*.
Against the old placement:

- Nashville has 211 acts (177 with the first table, 510 before). Weak sets 30.7% (34.5, 24.8); all towns 29.1%. Promising or strong 28.9% (26.3, 36.7).
- Memphis loses good nights in both versions: promising or strong 35.2 to 28.7% (-6.6 +/- 1.9).
- Labels do not starve. Nashville rosters -.9 +/- .5 acts, units -1.7M +/- 2.2M of 14.8M (first table -4.2 +/- 1.4). Memphis units +3.0 +/- 1.3.
- Charts: Major-family 1960 +5.4 +/- 2.2 points (first table +1.3), 1961 -.5 +/- 2.3. 1960 trad pop -4 +/- .7 places (first table -1.5),
  1961 R&B +3.3 +/- .5 (first table +1.3), 1961 album units -3.2%. About 35 rows were read, so some of these will be chance.
- Checks pass with the switch: placement 439, scene room 83, ecosystem 51, rotation, first week on 1001 / 3003 / 8008. Save/load ran on the first table.

**Result for slices 4 and 4f** (2026-12-30, 104 weeks, seeds 1001 and 2002, runs `stw-ctl`, `stw-twn`, `stw-mkt`; `mkt` has both switches).
1961 Major-family chart share: control 36 / 38%, stations 47 / 39%, both 41 / 36%. 1961 year-end slots in Black-music genres: control 51 / 32, stations
36 / 32, both 35 / 33. The seed 1001 moves do not repeat in 2002. Averaged over all 77 stations, the city taste for R&B, soul, blues and gospel is
the same before and after (1.082 for R&B both ways); country falls 2%. So no steady push was found, but two seeds cannot rule out a small one.
First signings are steady with a full opening market: 282 / 255 in 1960 under control, 266 / 250 with both.

**Result for slices 6 and 7** (2026-12-31, 104 weeks, seeds 1001 / 3003 / 5005 / 7007, `stw-tg8` and `stw-ear2`, each alone against `stw-y63` and `stw-ctl4`; `abmore.py`).
Change against control, with the standard error of the four-seed mean:

| | Control | 4b alone | 4c alone |
|---|---|---|---|
| Single units, two years, millions | 252.9 | 0.0 +/- .2 | +.3 +/- .3 |
| Album units, two years, millions | 111.5 | +.7 +/- 1.5 | +3.3 +/- 2.7 |
| Major share of the Hot 100, % | 15.9 | +1.4 +/- 1.0 | +2.4 +/- 1.1 |
| Major share of the Top 10, % | 17.9 | +4.9 +/- .7 | +3.8 +/- 3.9 |
| Independent share of the Top 10, % | 45.0 | -6.1 +/- 2.1 | -5.0 +/- 4.4 |
| Labels alive at week 104 | 648 | +4 +/- 1 | 0 +/- 2 |
| Records charted | 1,470 | -18 +/- 5 | +11 +/- 9 |
| Average quality of singles issued | .660 | 0 | +.004 |

No genre moves by more than 2 points in either. Country's +.9 +/- .2 under 4b is the clearest, and about 60 rows were read, so one or two will be chance. Top 10 shares need more seeds than this.

Both together (`stw-both`, seeds 1001 and 3003 only): single units -.4 +/- .3 million, album units +8.5 +/- 4.2, Major share of the Hot 100 +3.1 +/- .4, small labels' -2.5 +/- .2,
labels alive +1 +/- 1. **Watch the MidTiers' cash:** the typical one ends 1961 with $164,000 less of $384,000 on these two seeds. On four seeds each piece alone is
within noise ($36,000 +/- 46,000 and $60,000 +/- 40,000 less).

**A/B rules.** Each switch is off until tested, then joins the game profile. Run 104 weeks on two seeds first. Moving acts between towns
changes later random draws, so compare averages over several seeds and not one seed line by line. The decade run waits until the
end.

**Main risks.**

- **Local labels run short.** Nashville has 38 labels and drops from 510 acts to 179; Memphis has 25 and drops from 436 to 254. Labels
  recruit by distance. Watch signings, empty roster places and closures in both. If they starve, raise their pull before widening
  label reach.
- **National genre shares.** 4a keeps every genre's national count, but the chart can still move if a genre's acts end up far from the
  labels that want them.
- **Small towns.** Billings has 4 acts now and 9 after. It needs visitors more than a richer mix.

## 9. How we know it worked

Measured with the probe on the same eight seeds, game profile:

| Measure | Now | Target |
|---|---|---|
| Median overlap between two towns' genre mixes | 84% | 70 to 75% |
| Typical town's distance from the national mix | 11% | About 20% |
| Baltimore, Washington, Atlanta: Black-music genres | 34 to 35% | 45 to 52% |
| Weak sets, all towns | 58% | 25 to 40% |
| Correlation of booking with music | 0.00 | Clearly positive, below .6 |
| Detroit unsigned in ten days: Capable+ / Promising+ | 3.8 / 1.5 | 6 to 9 / 3 to 5, with at least one thin seed left in |
| Gospel share of community hall sets | 5% | 40% or more outside the exceptions |
| New York Latin acts with a performance night | 0% | Same as other genres |
| Towns with no station | 3 | 0 |

**Measured 2026-12-31** with everything above switched on (`targets.py fin`, 8 seeds): overlap 73%; distance 21%; Baltimore 46%, Washington 45%, Atlanta 50%; weak
sets 31%; gospel 41% of hall sets; no town without a station; New York Latin acts with a night 13% against 5% for all. Booking correlation was not remeasured.

**Detroit's ten days.** Hops had taken it to 11.9 Capable+ and 7.1 Promising+. A teen dance now books an act with a label four times as often
(`--hop-record-weight=4`: the disc jockey's guests had a record to push) and doesn't judge the music (`--hop-ear=0`). That gives 10.9 and 6.0, and 9.7 and 5.3 without the one rich
seed (6006, 19 and 11), about where it stood before hops (9.4 and 5.3). Still a little over the target. Stronger hop settings add nothing: what is left is the clubs. Turning every
booker's ear down to .4 only took off half an act, so it was left alone.

**The first blind test.** A week of bills from ten towns with the names removed (`blind.py`): ten of ten placed in each of two worlds, by Claude, who knew the design. A
cold scorer that has only read the other seven worlds' bills (`blindscore.py`) places 88% of the ten (chance 10%) and 67% of all 31 (chance 3%). It mixes up neighbours: Chicago
and Detroit, Cleveland and St. Louis, Philadelphia and Pittsburgh, Washington and Baltimore. The author then took it (2026-12-31, new seed 47291) and placed **4 of 10**: San Antonio, New York, Billings and Memphis. So a scorer telling towns apart does not mean a person can.

**`--town-centres-play-their-own`** (2026-12-31, on by default, `SceneRoomProgrammes.Centres`). New Orleans clubs book jazz 20 and R&B 55 (5 and 70); Nashville's clubs country 20 and R&B 45 (0 and
60), its listening room country 55 (25). Seven paired openings: New Orleans club jazz 2.9 to 14.8% (+11.9 +/- 2.2), Nashville country 16.1 to 27.9% of all sets (+11.8 +/- 1.2, first of 31). No other
town's bill moved. Off is byte for byte the same. No longer run and no second blind test yet.

**Audit of every town's shares** (same day, `audit.py`, `shortage.py`, `placewhy.py`). (1) `GiveToTheHop` scaled up what the teen dances left, so a small share became the night: Minneapolis's hall was
written gospel 10 and set to 50. Fixed by the switch below. (2) Rooms fill as set until a town wants about three sets a fortnight per resident act of that music; past that they fill 61%. About 83 acts in the
right towns would clear it, 48 of them jazz in 17 towns. Not fixed. (3) Shares to revisit: Los Angeles's listening room uses the default 30 jazz; Seattle's coffeehouse is set to lead with jazz; Miami's hall
is mostly Latin in January 1960.

**`--hall-keeps-dances`** (2026-12-31, on by default). The nights the teen dances leave stay dances, for grown-ups: standards, and half country in the plains, mountain and Northwest towns *(judgement)*. Seven
paired openings: standards 0 to 30% of hall sets, gospel 41 to 31% (-10.0 +/- 1.3; the target in §9 is 40), weak hall sets 59 to 56%. Phoenix's hall, dark nearly every week, now fills. 1% of sets in other
rooms change, as acts move. Off is byte for byte the same. Kansas City, Dallas and Cincinnati still can't fill their gospel, and Phoenix and Albuquerque have no Tex-Mex acts to speak of. No longer run yet.

**With 4b and 4c both on** (`both2`, 8 seeds): Detroit's ten days 8.9 Capable+ and 4.5 Promising+, inside the target for the first time (by seed 4 to 14 and 1 to 7), Strong
1.6 (2.5). 4b alone leaves them alone (10.9 and 5.9); the labels' better ears take the difference. Overlap 73%, distance 21%, weak sets 33%, gospel 40% of hall sets.

**Club hours.** The opening fortnight is booked before the player's label exists, so its clubs opened at five and all later ones at eight. Founding a label now books the
fortnight again at the later hours (`RebookOpeningForPlayer`); 96% of room nights keep the same acts. Worlds with no player are unchanged.

## 10. Decisions (author, 2026-12-30)

1. **The first ten days are as good as is realistic.** Not all flops, and not the Beatles on day one. Booking strength 2 to 3, no guaranteed find,
   a thin start still possible.
2. **Segregated rooms are shown where they existed, by what you see.** A sign over a side door, a rope down the middle of a dance floor, a balcony with
   its own stairs. Nobody explains it to a white label man, and there is no rule to operate. The Deep South and Texas (which towns are sourced: §6). Elsewhere,
   including Baltimore and Washington, it is custom that varies by room, so no sign unless a source supports one.
3. **The local mix is developed separately from the record charts** (§12).
4. **Nashville at about 180 acts is fine**, because it is realistic.
5. **Stations follow the real 1960 counts.** Built (§7, 4d).

## 11. What was not checked

- Bills after the opening two weeks, and scenes past 1963. The late-decade scenes need their own pass.
- The offline redraws leave out act availability and use a rough song score. Treat them as direction, not forecasts.
- Record shops, jukeboxes and press were not audited for regional character.
- Room programmes and pulls are judgement wherever §3 does not cite a source.

## 12. Who was playing locally before the garage boom

Asked for on 2026-12-30: work out where bands were before 1964, and give local scenes a mix of their own.

**Today.** Every act's type (solo, group, band) is rolled from the year's Hot 100, so the local pool is 74% solo and **4% bands**. The charts
were full of singers because records were made with studio musicians. A Friday night was not: someone had to play.

### What the sources show

No source found counts bands by city for 1958 to 1962. Several describe where they were thick on the ground:

| Area | What was there | Source |
|---|---|---|
| Seattle, Tacoma, Portland | The first dense teen band scene, from about 1957. Saxes, piano and guitar, then organ from 1962. Black and white bands shared a songbook. Halls, roller rinks, PTA hops | [Dave Lewis](https://www.historylink.org/file/8684), [garage rock origins](https://en.wikipedia.org/wiki/Garage_rock) |
| Minneapolis and the plains | A five-state ballroom circuit that booked local rock and roll bands | [Mike Glieden](https://www.minniepaulmusic.com/artists/k-to-n/mike-glieden-and-the-rhythm-kings/), [Winter Dance Party](https://www.mprnews.org/story/2009/01/28/winter_dance_party) |
| San Antonio, Houston, South Texas | About 50 named Mexican American groups in one partial list, over a longer period. Guitar, drums, one or two saxes, a singer | [Chicano soul in Texas](https://www.txst.edu/ctmh/publications/journal/issues/jtmh-vol-25/vol-25-chicano-soul.html) |
| Los Angeles | Teen instrumental bands by 1959, surf from 1961 | [Surf music](https://en.wikipedia.org/wiki/Surf_music) |
| Detroit | Loud instrumental combos, and country bands on long club contracts | [Metro Times](https://www.metrotimes.com/music-2/rock-n-roll-high-schools-2147479/), [Car City Country](https://carcitycountry.com/?p=3756) |
| The South | Black R&B bands hired for fraternity parties | [Ole Miss](https://news.olemiss.edu/?p=32425), [Athens](https://boomathens.com/white-fraternities-and-black-music-in-the-early-60s/) |
| New York, Philadelphia, Pittsburgh | Vocal groups lead what survives. Club bands existed, such as the Starliters in New Jersey | [Joey Dee](https://en.wikipedia.org/wiki/Joey_Dee_and_the_Starliters) |

One rough count agrees. Among American groups in MusicBrainz formed 1955 to 1962, with a home town and a style tag (90 groups), the Northwest has 8 bands
to 2 vocal groups. New York with New Jersey has a handful of bands to more than 20 vocal groups. Pittsburgh and Detroit have vocal groups
only. It counts groups that made records, so it undercounts dance bands everywhere, as Detroit shows.

### The design *(all shares are judgement, to tune)*

**1. Type comes from the genre and the town, not from the chart.** Shares of local unsigned acts, 1960:

| Genre | Band or combo | Solo | Vocal group | Duo |
|---|---|---|---|---|
| Rock and roll | 60 | 25 | 10 | 5 |
| R&B, soul | 35 | 40 | 22 | 3 |
| Blues | 45 | 50 | 0 | 5 |
| Jazz | 75 | 22 | 1 | 2 |
| Country | 45 | 43 | 2 | 10 |
| Folk | 20 | 55 | 10 | 15 |
| Doo-wop | 0 | 5 | 95 | 0 |
| Teen pop | 12 | 60 | 23 | 5 |
| Trad pop, easy listening | 35 | 57 | 4 | 4 |
| Gospel | 3 | 20 | 75 | 2 |
| Latin, Tex-Mex | 75 | 15 | 2 | 8 |

**2. The town tilts it.** Multiply the band share in rock and roll, R&B and teen pop, and rescale the rest: Seattle and Portland 1.4; Minneapolis, San Antonio 1.3;
Los Angeles, Dallas, Houston, Omaha, Denver, Salt Lake City 1.2; Detroit, Memphis, Atlanta, New Orleans 1.1; Boston, Baltimore, Washington .8; New
York, Philadelphia, Pittsburgh .6, with vocal groups taking the difference.

**3. It moves toward the garage years by itself.** Rock and roll's band share rises from 60 in 1960 to 85 by 1965. Surf lifts Los Angeles first, from 1961.

**4. The charts keep their own mix.** Labels sign from this pool, so more bands locally would put more bands on the charts. A label's interest in an act is
therefore weighted by chart share over local share for its type: in 1960 the bandleader's singer gets the contract, not the band.
That is also what happened. The current chart type mix stays the test, and it must not move.

**Cost to watch.** Bands have four or five people where a solo act has one. Going from 4% to about 35% bands adds several thousand musicians. Measure memory and
weekly time before adopting. **Switch** `--local-type-mix`, with its own A/B.

**Big towns book fewer bands** (2026-12-30, 12 opening seeds). Bands play 12 to 13% of sets in Detroit, Chicago, Nashville and New York, against 24 to 30% in
Minneapolis, Portland, Seattle and San Antonio. A band's sound is its members' average, so it is as good as a singer's but rarely the best in town (spread .088
against .112), and rooms take the best, regulars above all. Author's decision: leave booking alone until teen hops (3b) are in, then look again. If big towns
still look thin, try a room valuing a house combo as a regular.

*Looked again with hops on (4 seeds): no change. Bands play 16% of sets in Detroit, 17% in Memphis and 16% in New York (18% before); Seattle goes from 23 to 28%.*

**Built 2026-12-31, on by default: `--own-band-weight=1.8`.** A room that would otherwise hire a house band books an act that brings its own 1.8 times as often. One
fee, one rehearsed band. Before, a combo was judged on the average of everybody in it against singers judged with the house's good players behind them. Eight seeds: bands go
from 18 to 34% of sets, in line with their 36% of the acts. Detroit 14 to 36%, New York 14 to 35%, Chicago 14 to 32%, Seattle 28 to 40%; regulars 14 to 51%. At 2.5
they reach 40%, more than their share. Halls and coffeehouses don't hire bands, so nothing changes there.

**Built 2026-12-30 (4e), on by default since the same day: `--local-type-mix`** (`Systems/LocalTypeMix.cs`, check `--local-type-mix-check`). As designed above, with these points:

- Only acts outside the opening label rosters get a local type, by a keyed draw on their town and genre. The opening rosters are identical act for act.
- `SceneRecruitmentService.Slate` weights a label's attention by the type's chart share over its share of the town.
- A group of three or more goes full time when its leader and half its members would. It used to need everyone.

Openings, 4 seeds: bands 37% of unsigned acts (7%), 18% of sets (4%); signed acts play over half of all sets and are mostly singers. On weekends unsigned bands
play their share of the unsigned sets. Weak sets -2.3 +/- .4 points. 16,400 people in the world (12,100).

Two years, 4 seeds, `stw-lt` against `stw-cn`:

- Chart weeks by type hold: bands 6.9 to 6.7%, solo 72.6 to 73.3%, vocal groups 12.8 to 12.9%. Top 40 the same.
- Signings in 1961: bands 7.0 to 9.8% (+2.7 +/- .7). Nearly all rock and roll, where bands go from 18 to 30% of signings: singers do run short there. Its chart weeks
  have not moved by the end of 1961. Read again past 1962, below.
- **Read to the end of 1963 (2026-12-31, `stw-y63-1001/3003`, `y63.py`): bands don't crowd singers out.** Signings follow the real chart: in 1963 men 38%, women 15%, duos 5%,
  groups 25%, bands 16%, against 41 / 14 / 5 / 23 / 17 on Billboard. Rock and roll signings go from 22 to 52% bands. The charts lag: bands have 10% of 1963 chart weeks (17 real),
  groups 13% (23 real), men 56% (41 real). Not from this directive: two older runs without it have bands at 9 to 10%. About half of 1963's chart weeks still belong to acts
  signed before January 1960, mostly solo men (49 and 56%; 58 and 63% in the older runs). Bands and groups signed in 1961-62 chart about as often as singers do.
- Major-family 1960 share -6.7 +/- 2.0 points, back to the level before placement (.384, against .397 in `stw-tr`); 1961 -1.4 +/- 3.2. Label health unchanged.
- Checks pass with the switch: save/load 26 weeks, rotation, ecosystem 51, scene room 83, first week on 1001 / 3003 / 8008.
