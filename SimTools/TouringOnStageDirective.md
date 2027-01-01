# Touring acts on real stages

Status: **all six slices are built and on by default since 2027-01-01** (turn off with `--no-touring-on-stage`). Results are in §9.1 to §9.7. Known names outgrow our clubs by 1965 (§9.7); the answer is bigger venues, with the British Invasion expansion (§10); where names play was re-done from research on 2027-01-01 (§2.6).
Written 2026-12-31 against `ca6b2ed`. All six decisions are answered (§10).
Companions: [LiveTouringDirective.md](LiveTouringDirective.md), [TouringResearch.md](TouringResearch.md),
[TownSupplyAudit.md](TownSupplyAudit.md), [RegionalSceneDirective.md](RegionalSceneDirective.md).

*(proposed)* marks a starting number I chose. *(judgement)* marks a claim about the period that I could not source.

## The short version

AI acts already have road weeks, and they're paid for them. But no road week names a town, and the act stays bookable at home
while it's "away". Thin towns go short of music that touring acts would have brought them.

The plan:

1. **A road diary.** When a manager books a tour, the game writes down where the act is each night. Everything else reads that.
2. **Towns are chosen the way an agent would**: who has work for this music, how far it is, how many days the drive costs. No town
   gets a quota.
3. **Most road nights stay out of sight.** AI managers book about 5,800 road nights a fortnight. The 31 towns' rooms hold about
   2,400 sets in all. A visitor enters a room we simulate when nobody local can play its music, or when its name is worth the
   fee, with a local act opening. The rest are armories, theatres and small towns we don't draw, paid as now.
4. **An act on the road isn't at home.** About 1 set in 7 is played today by an act that should be away.
5. **One night, one fee.**

An offline trial of the routing rule filled about 215 of the 259 sets a fortnight that nobody local can fill, including 94 of 100
jazz sets. Seattle got 11.1 of the 11.5 jazz sets it lacks and Salt Lake City 11.2 of 11.9. It's a trial on audit
tables, not the game (§2.5).

## 1. What exists now

### 1.1 The road

| What | Where | What it does |
|---|---|---|
| Booking | `Systems/AiTouringService.cs:44` `Book` | For each four-week block, one draw decides home or away from the act's draw, a recent release, season, genre, its manager and its age. Away weeks are 3 to 6 nights. |
| Pay | `AiTouringService.cs:79` `EstimateWeek` | Fee, less agent and manager, beds, food, gas at a flat 140 miles a night (`:25`) and crew. |
| Result | `AiTouringService.cs:124` `OnActWeek` | Holds the pay in `roadPayThisYear` (`:140`) and lifts a current record's awareness **in the act's home region** (`:144`–`148`). |
| January | `Systems/MemberWealthService.cs:88`–`91` | Road pay replaces the club nights the year would have assumed. Real room fees are added on top. |
| Who tours | `Systems/BandLifeService.cs:730` `RoadLoad` | Signed acts and unsigned acts looking for a deal. Held acts sit below the touring floor. |

Nothing above names a town. `Systems/LocalSceneRoomService.Rotation.cs:154` says so itself: "Touring itself isn't modelled."

### 1.2 The rooms

- Bills are drawn for this week and next (`Systems/LocalSceneRoomService.cs:98`–`117`), from the town's own acts
  (`:175` `MembersForRoom`).
- A regular closes. Every other slot draws its kind of music by the room's shares, then takes that music's next act. **If nobody
  local plays it, the slot goes to the next music drawn** (`Rotation.cs:71` `ByProgramme`). That is how a Salt Lake City jazz
  night turns into rock.
- The check for "is this act in town?" (`LocalSceneRoomService.cs:85` `CanAppear`, and `:654` on the night) asks about the road
  only for the player's acts. An AI act plays its residency while its manager has it three states away.

### 1.3 The start that was made

`SceneRelationship.TouringGuest` rows can put an act in another town (`Systems/LocalScenePersistenceService.cs:85`
`RecordGuestPresence`). They won't carry this feature:

- They're by the **week**, and an act can be away in only one town a week (`:94`–`95`). A one-nighter tour needs five or six.
- They're kept forever, and `Present` (`:103`) reads through all of them for every act. Hundreds of old stops each would slow every calendar.

### 1.4 A fault in "Shows in town"

`--shows-in-town` is on by default. Once a week it may pick a Top 60 act based elsewhere and bring it to the player's town
(`Systems/PlayerDesk.ShowsInTown.cs:86`–`143`). Three things are wrong:

- It never asks whether the act's manager has it on the road that week.
- It books the visit for dates whose bills are already drawn: the calendar runs first (`Systems/TimeManager.cs:163`, then `:165`),
  and the act arrives within days. **So the visitor never appears on a room's bill.** Any home sets it had that week are cancelled.
- It ignores a refusal from `RecordGuestPresence` (`:142`). The card can announce a visit the world didn't record.

The diary fixes all three.

### 1.5 How big the job is

From the existing audit tables (two worlds for road nights, seven for unfilled sets, opening weeks):

| Per fortnight, 31 towns | |
|---|---|
| Road nights booked | about 5,820 |
| of which by acts nobody has heard of (draw under .5) | about 4,700 |
| Performance sets in the rooms | about 2,420 |
| Sets played by an act that would be on the road | 311 to 335 |
| Sets nobody local can fill | 259 |

| Music | Sets nobody can fill | Road nights booked |
|---|---|---|
| Jazz | 100 | 211 |
| Country | 36 | 149 |
| Blues | 36 | 201 |
| R&B | 22 | 1,324 |
| Gospel | 13 | 65 |
| Tex-Mex | 12 | 11 |

The other 40 or so are small gaps in other music.

## 2. From a road week to a route

### 2.1 What the period shows

I worked out the miles myself: straight line plus 20%.

| Tour | Pattern | Miles between nights |
|---|---|---|
| Johnny Cash show with Patsy Cline, 21–28 Jan 1962: Kansas City, Sioux City, Sioux Falls, Lincoln, Omaha, Joplin, Wichita, Des Moines [1] | Eight towns in eight nights | 60 to 400, middle 230 |
| The same, 15–21 Jun 1962: Hollywood, Phoenix, Tucson, Douglas, Safford, El Paso, Albuquerque [1] | Seven in seven | 125 to 430 |
| Winter Dance Party, 23 Jan–2 Feb 1959, upper Midwest [2] | Eleven in eleven, by bus in the cold | 40 to 395, middle 300 |
| Stan Kenton's band, summer 1962 [3] | Close to seven nights a week for nine months | 300 overnight; a singer recalls 400 |
| Biggest Show of Stars, Feb–Mar 1957 (Fats Domino, LaVern Baker, Chuck Berry and others) [4] | Nightly in the East and South; **a day or more off for each long jump** | Omaha 25 Feb, **Salt Lake City 27 Feb** (about 1,000); Spokane 3 Mar (660); then Tacoma, Portland, Seattle |
| Miles Davis, summer 1962 [5] | **Long stands, long jumps** | Los Angeles 1–10 Jun, San Francisco 12 Jun–1 Jul, **Seattle 4–10 Jul** (about 820) |

Three facts for the design:

1. **Nights in a row stay within about 400 miles.** A longer jump costs days with no pay.
2. **How long an act stays depends on its music.** One-nighters for country shows, R&B revues and teen packages. A week or more for jazz.
3. **That is how the far towns got their music.** A Seattle jazz writer says long distances between jobs kept names away in the
   1950s, and that one club, the Penthouse (opened January 1962), made the difference [6]. Seattle did have some earlier:
   Pete's Poop Deck, opened 1957, booked Ahmad Jamal and Horace Silver beside local players [7].

### 2.2 How long an act stays

| Music | Stay *(proposed)* | Why |
|---|---|---|
| Jazz | The room's open nights for one week, sometimes two | Davis in 1962: 12 nights at the Sutherland in Chicago, 7 in Seattle, 4 in Detroit, 7 and then 13 in New York, 20 in San Francisco [5] |
| Folk | One to two weeks | Dylan: two-week stands at Gerde's, 1961 [8]. The Exodus in Denver was a stop for folk singers between Chicago and the West Coast [9] |
| R&B, blues | One night, sometimes two; a theatre week for a name | Bobby Bland, 300 one-nighters a year [10]. Motown's first tour: a week at the Howard, ten days at the Apollo [11] |
| Country | One night, now and then two or three | Cline: two nights each in Omaha and Wichita in April 1961, three at a Denver club in May 1962 [1] |
| Teen pop, rock, vocal groups | One night; packages move every night | [2], [4] |
| Gospel | One night, weekends | *(judgement)* |
| Tex-Mex, Latin | Weekend dances | The 1950s dance-hall circuit ran through New Mexico, Arizona and California [12]; the length is *(judgement)* |
| Standards, easy listening | One to two weeks | *(judgement)* |

Dylan's April 1961 stand was as the opener for John Lee Hooker [8]. Little-known acts did get these jobs.

### 2.3 The rule

When an act's away block opens, its manager routes it once, for the whole block:

1. Start at home with the block's nights, as `Book` already decides them.
2. For each town, ask: does a room there have work for this music, how many nights, and how far is it?
3. Score it: **nights of work, divided by nights plus days lost driving.** The first 500 miles are free; each further 500 costs a
   day *(proposed: fits every jump in §2.1)*.
4. Pick with a weighted keyed draw, so the best town is likely but not certain.
5. Go on from there. The last stop must leave time to get home.
6. When no town has work within reach, the remaining nights are "elsewhere": paid, out of sight.

Two rules came from reading the first real routes, which had an act shuttling between Billings and Salt Lake City for a month and another
driving 2,000 miles to play one night:

- **A town once a tour.** The next act along gets its other nights.
- **Never more unpaid days on a drive than nights at the end of it.** Still no limit on miles: a jazz act will cross the country for a
  week's work, and nobody will for one night.

What changes the pick:

- **The manager.** `TourRules.Route` (`Systems/TourRules.cs:121`) already has a manager who knows the road take the nearest town next, and a
  poor one take dates as the calls came. Use the same split. A poor manager zigzags and loses nights to it.
- **The act's draw.** A known act gets halls in named towns as well as rooms (§2.4).
- **Season.** Already in `Book`: full in summer, thin in January and December.
- **Hard facts of the road.** For Black and mixed acts, `Systems/HardRoadRules.cs` already knows which towns had beds, which rooms were
  segregated, and where the police leaned on visiting cars. AI acts use only its flat rooming-house price, never the towns. I'd let it add cost, never a ban:
  the Biggest Show played Salt Lake City in 1957 with a Black bill [4], and our table has no bed there until 1964. See §10, decision 5.

**Start tours on different weeks.** Today every act's four-week block turns over in the same week (`AiTouringService.cs:49`, `week / 4`). Once towns
are named, the whole country would change places on the same day. Each act gets its own keyed start week.

**Fix the block once.** `Book` re-reads the act's draw each week, so an act can flip home mid-tour. The diary settles it at the start.

### 2.4 Three kinds of night

| Night | Town named? | On a bill? | Who |
|---|---|---|---|
| **Room** | Yes | Yes | Anyone a room has work for, and names a room can afford (§3) |
| **Hall** (theatre, auditorium, ballroom) | Yes | No, but "Shows in town" can use it | Known acts and packages |
| **Elsewhere** | No | No | Everyone else: most road nights, perhaps nine in ten *(estimate)* |

Halls matter because a hit act wouldn't play a 120-seat club. Its nights still need a town, so the player can find it and its
fans can hear it.

### 2.5 "Who has work?"

Each room counts the slots where it drew a music and **no local could play it**. Managers route on the last four weeks of
those counts.

One trap: a slot a visitor filled must still count as work. Otherwise a town that gets visitors looks full, next month they skip
it, and it swings from full to empty. So the count is "no local could", not "nobody did".

**Offline trial** (`SimLogs/touring-on-stage-2026-12-31/route3.py`, built from the audit tables):

| Rule | Filled, of 259 | Jazz, of 100 | Seattle jazz, of 11.5 |
|---|---|---|---|
| One-nighters, 350 miles at most | 74 | 24 | 0.1 |
| One-nighters, 500 miles at most | 127 | 52 | 0.1 |
| One-nighters, long jumps cost days | 203 | 89 | 10.0 |
| **Stays by music, long jumps cost days** | **214** | **94** | **11.1** |
| The same in January | 203 | 86 | 7.2 |

**Allowing the long jump is what reaches the Northwest.** A hard limit on miles would leave it empty for good. Stays by
music add a little more and match the record.

What the trial leaves out: which nights rooms open, the trip home, residents competing for slots, and the holes touring opens at
home. Treat 214 as a ceiling. Tex-Mex stays short (4 of 12) because there are too few acts. That's for your later idea of
new acts forming where stages are open.

### 2.6 How many acts toured, and where (added 2027-01-01)

No count of touring acts from the period was found. What follows is a few hard numbers and a lot of extrapolation, kept apart.

**Found.**

| What | Number |
|---|---|
| Jim Denny Bureau, Nashville, by 1961 | [Over 3,300 personal appearances](https://www.ajlambert.com/denny/stry_jrd.pdf), *Billboard*'s estimate, quoted second-hand. Whether that is one year isn't stated |
| Opry artists booked by WSM about 1950 | [About 100](https://nodepression.org/changing-tradition-a-history-of-grand-ole-opry-general-managers/) |
| Johnny Cash | [133 dates listed in 1960, 74 in 1961](https://johnny-cash-infocenter.com/music/shows/), Canada and Germany included |
| Patsy Cline | [30, 46 and 67 appearances found for 1960 to 1962](https://patsyclinediscography.com/patsy-cline-timeline.php); the page says it isn't complete |
| B.B. King | [343 one-nighters in 1956; 275 a year on average](https://www.songhall.org/awards/winner/BB_King) |
| Biggest Show of Stars, February 1960 | [38 dates in five weeks, 10 or 11 acts](https://history-of-rock.com/events_of_1960.htm); 12 named that autumn |
| Visiting jazz acts in one *Down Beat* issue, July 1959 | [About 13 in New York, 13 in Chicago, 2 in San Francisco](https://archive.org/stream/sim_down-beat_1959-07-09_26_14/sim_down-beat_1959-07-09_26_14_djvu.txt), from a machine summary, not read in full |
| National acts on record in Minneapolis and St. Paul | [16 engagements in 1960](https://twincitiesmusichighlights.net/?p=10594), [9 in 1961](https://twincitiesmusichighlights.net/event/events-1961/), [21 in 1962](https://twincitiesmusichighlights.net/?p=10616) |

**Where name acts played.** One-night dates in the United States that fell in one of the game's 31 towns:

| Itinerary | In our towns |
|---|---|
| Johnny Cash, 1960 and 1961 | 22 of 91 (24%); 13 of 58 (22%) |
| Patsy Cline, 1960, 1961, 1962 | 4 of 29 (14%); 9 of 41 (22%); 13 of 60 (22%) |
| [Ike and Tina Turner](https://en.wikipedia.org/wiki/List_of_Ike_%26_Tina_Turner_live_performances), 1960 to 1962, theatre weeks apart | 20 of 65 (31%) |
| Biggest Show of Stars, both 1960 legs | 13 of 38 (34%) |

The rest were places like Scottsbluff, Great Bend, Beckley and Lubbock. **The game had it the other way round: 78% of a name's nights were in the 31 towns.**

**The hotspots were stands.** A [1960 day-by-day diary](https://history-of-rock.com/events_of_1960.htm) has 320 engagements outside New York, 184 of them longer than a night. Most: Philadelphia 31, Chicago 24,
Los Angeles and Hollywood 15, Las Vegas 13, Pittsburgh 13, Atlantic City 12, Washington 11, Miami and Miami Beach 8. About half the stands with a known length ran a week. One-night dates
hardly followed size: across the itineraries above Dallas had 10, Omaha 8, Salt Lake City, San Antonio, Kansas City and Phoenix 6 each, and Chicago none.

**Filled in** *(judgement)*.

| Kind of act | Names touring in a year | Dates each | Dates |
|---|---|---|---|
| Country | 110 | 85 | 9,400 |
| R&B, blues, doo-wop, soul | 75 | 160 | 12,000 |
| Pop, rock, teen | 70 | 80 | 5,600 |
| Nightclub singers and big bands | 60 | 130 | 7,800 |
| Jazz | 45 | 120 | 5,400 |
| Folk, comedy, gospel, the rest | 40 | 90 | 3,600 |
| **All** | **400** (say 300 to 500) | | **44,000** (say 35,000 to 50,000) |

Country starts from the Denny figure: 3,300 dates is about 39 acts at 85 dates each, and I took that as a third of the trade. The others are scaled from the acts above by how
long hits lasted and how each music worked.

*A mid-sized town.* The Minneapolis list caught one of the three or four dates I knew from the acts' own itineraries (Cash twice in 1960, perhaps two shows in one day, and once in 1961; Cline in 1962).
At that rate 16 on record means about 50 to 65 in the year, **roughly one show a week**. That's a thin base: it could be half that or double.

*Towns with no record.* Omaha, Kansas City, Dallas, San Antonio and Salt Lake City should run near Minneapolis, on the strength of their one-nighters. Billings had three known dates from two acts in three years, so perhaps one or
two shows a month. New York, Philadelphia and Chicago should lead by far, mostly on stands.

**What changed in the game.**

- **Small towns between cities.** After each city a name plays a run of one-night towns the game doesn't draw. The share in a city follows the table above: country .2, R&B, rock and pop .32, packages .34; folk .4, jazz and nightclub singers .5 and gospel .25 are judgement.
  Those nights cover ground, so an act can work its way to Dallas or Miami. They were always paid; only the place is new.
- **A hall needs a bigger name.** Only an act with about the pull of a record on the Hot 100 carries an auditorium alone. Smaller names top the bill in clubs. Judgement.
- **Stands.** Theatre weeks and nightclub stands go where the diary found them. New York and the towns it didn't cover are judgement. A nightclub act asks our own clubs first.
- **One-night halls ignore size**, and a longer drive counts against a hall less than it did.
- **A package is one bus.** Up to ten acts share one route and one bill, and "Shows in town" lists it once, under its biggest name.

**Stands, in proportion.** The first version gave nearly every stand to New York, Philadelphia and Chicago, because it took the best of luck times weight, and the biggest weight
nearly always won. Now a town's share of the stands follows its share of the work in the table, less where an act can't get there and back in time.

**Miami's season.** The [1960](https://history-of-rock.com/events_of_1960.htm), [1961](https://history-of-rock.com/events_of_1961.htm) and [1962](https://history-of-rock.com/daily_events_1962.htm)
diaries have 16 dated engagements in and around Miami, and 15 fall between December and April. (Three of them, in December 1960 and 1961, were read only in summary.) The town keeps its share of the year's stands; they now come in those months.

**Flying.** Much of the diary's Los Angeles and Miami work was stands by acts based in the East. Driving costs them up to five days each way, so in the game they never went. An act with a stand of five
nights or more, over a day's drive away, can now fly out and back to where its tour left off. Every member pays a fare at [6.1 cents a mile](https://www.bts.gov/archive/publications/national_transportation_statistics/2000/3-16), the 1960
average; New York to Los Angeles was [$152 coach in 1961](https://dailypassport.com/what-flying-really-cost-1950s-1960s/), the same rate. It flies only if the fares come to a quarter of the stand's fee or less *(judgement)*, so a singer flies and a five-piece band drives.

**Los Angeles was overcounted above.** Seven of its 12 one-night dates are Johnny Cash's, and he lived there then. That leaves five.

**Result.** Name shows a week, a package counted once, over the whole year. "Before" is from five weeks of tours in December, the only record those runs kept:

| | Seed 1001 before | now | of them stands | Seed 2002 before | now | of them stands |
|---|---|---|---|---|---|---|
| Philadelphia | 36.4 | 11.9 | 2.9 | 42.6 | 12.8 | 3.4 |
| Chicago | 42.0 | 11.8 | 2.2 | 46.6 | 12.2 | 2.7 |
| New York | 37.2 | 10.5 | 2.5 | 37.0 | 11.0 | 3.0 |
| Detroit | 40.8 | 10.5 | 0.8 | 47.8 | 10.4 | 1.2 |
| Cincinnati | 38.2 | 6.4 | 0.2 | 38.4 | 6.7 | 0.2 |
| Los Angeles | 7.0 | 4.6 | 1.2 | 6.4 | 3.8 | 1.4 |
| Kansas City | 26.8 | 4.5 | 0.2 | 34.0 | 4.0 | 0.2 |
| Omaha | 15.2 | 3.4 | 0 | 20.4 | 3.2 | 0.1 |
| Minneapolis | 21.8 | 3.2 | 0.5 | 27.0 | 3.1 | 0.7 |
| Dallas | 15.2 | 2.1 | 0.6 | 16.0 | 2.2 | 0.6 |
| Billings | 2.2 | 1.0 | 0 | 1.8 | 1.0 | 0 |
| Miami | 1.0 | 0.8 | 0.6 | 1.2 | 0.9 | 0.8 |

- Miami has 37 of its 44 shows between December and April on one seed, and 39 of 48 on the other.
- Names spend 26 to 28% of their nights in our towns, from 78%. Of their one-night dates it is 15 to 16%, under the 20 to 35% of the real itineraries.
- Names top the bill on 1,932 and 1,949 nights a year in our own rooms, from 1,663 and 1,800, nearly all with a local under them.
- Empty sets 435 to 441 and 504 to 497. Live pay +0.5% and +0.7%.
- With the switch off the game is byte-identical (148 files, two seeds). The touring check passes on four seeds, the player check in Chicago, Omaha, Miami and Los Angeles, and the founding and room checks pass.

**Album sales: chance.** An earlier comparison showed them up about 3% with the new routes. The run it was measured against had the lowest sales of ten on one seed and the second lowest on the other.
On six seeds, a year with touring on against off gives -0.5%, give or take 1.5, with single seeds from -5.0% to +4.5%. That test was on the version before stands were shared out. The final version was run on two
seeds and came out 4.8% and 3.6% lower than touring off: inside that spread, but both the same way, so look again when touring is tuned (slice 6).

**Still off.**

- **Minneapolis and Omaha are about three times the rough guess above.** That guess rests on three or four dates, so I didn't tune to it.
- **One-night dates in our towns are too few**, as noted.
- **Las Vegas and Atlantic City**, both hotspots, aren't towns in the game.

## 3. Getting on the bill

**The stand is agreed before the bill is drawn.** A visitor holds one slot a night, in one room, for its stay. This is
how player bookings already work (`Systems/LocalSceneRoomService.Bookings.cs`), so there's a pattern to follow.

- **A name headlines and locals open.** See below. A visitor nobody has heard of takes an ordinary slot, and the regular still closes.
- **The visitor's slot counts toward the room's share of that music.** The night's other slots skip it, so a week of visiting
  jazz doesn't turn a mixed club into a jazz club.
- **Visitors never become regulars.** `Rotation.cs:212` already needs a resident.
- **Solo singers get the local house band**, as now. In the early 1950s the Black Hawk's house group backed
  visiting soloists [13].
- **Backing players must be in town.** `Systems/SceneHouseBandService.cs:49` `Players` doesn't check. It needs the
  diary, or a guitarist in Omaha will back a singer in Detroit.

### Headliners and local openers

A visitor gets into a room in one of two ways:

1. **Nobody local plays the music.** Any visitor can take that slot, known or not.
2. **It's a name.** A known act (draw .75 or more *(proposed)*) can take the closing slot in any room that plays its music, even
   where locals could fill it.

The period has both halves of the second. A local band, the Del-Ricos, opened the Winter Dance Party in St. Paul [2]. Dylan, then a
Village regular, opened for John Lee Hooker [8]. Pete's Poop Deck in Seattle used visiting and local players [7].

How a name's night runs:

- **The visitor closes. The room's regular moves down and opens.** If the room has no regular that night, the opener is drawn from locals who suit
  the headliner's music.
- **At least one local is always on the bill.** In a three-set room, one other local loses the night. In a two-set listening room, the
  regular keeps its place, so only the second local does.
- **Opening is worth something.** The opener plays to the crowd the name brought. Crowds, followers and recognition already come
  from who was in the room, so nothing extra is invented.

**What keeps names from flooding the clubs is the fee.** A room takes a name only if the door it expects, with the name on the bill,
would cover that act's fee. A 120-seat club can't pay a Top Ten act's night, so that act plays a hall. There's no cap on visitors per
town. How often a room can afford one is unmeasured, so slice 2 reports it first.

### While the act is away

- Its home slots go to the next act in line, by today's rules. In big towns locals fill them. In thin towns some become work for visitors.
- **A residency is kept, not lost.** The engagement stands (91 days at most) and the act picks it up on return. Another regular closes meanwhile.
- It can't take a session, a meeting, a demo date or a walk-in at home.

**These two halves must arrive together.** Taking acts off the home stage without sending visitors would make thin towns
worse.

## 4. Opening day

The first fortnight is drawn at world creation, so without a rule January 1960 opens with no visitors and they trickle in.

**Proposal: open with tours already under way.** Before the first bills are drawn, book the blocks that began up to three weeks before 1 January. On
day one some acts are mid-route, some are due home, some leave next week. `LocalSceneRoomService.Prewarm` (`…Prewarm.cs:13`) already plays a year of
past bills to give acts room history, and its slots give the first "who has work?" counts.

- Nothing in the past is paid, and no past visit earns anything.
- January is a quiet month (`Book` cuts it to .65), so the opening has fewer visitors than June.
- `RebookOpeningForPlayer` (`LocalSceneRoomService.cs:121`) redraws the fortnight when the player's label is founded. The diary must survive that and be read again.

## 5. Money, wear, growth and name

### One night, one fee

Today a real room fee is added beside road pay. If a visitor's set paid both, every stage night would pay twice.

- **On a visible stage, the road fee is the pay.** The set credits no room fee to the act. House players who back it are
  still paid by the room.
- **Weeks at home have the same overlap today.** "Local dates" weeks pay an assumed two nights even when the act also played real
  home sets. With the switch on, real sets count first and only the nights left over are assumed.
- **Real miles replace the flat 140** on named stops. The tours in §2.1 averaged roughly 220 to 350.
- **Driving days earn nothing**, and still cost food and beds.

A check on size: the game's fee for an unknown act in 1960 is $40 to $100 a night, so $200 to $500 for a five-night stand. A Denver
folk club paid the Smothers Brothers $200 a week, by a local history [9]. The Black Hawk's pay for jazz acts rose from under $300
to over $3,000 a week during the 1950s [14]. That sits well together.

### Wear and growth

No change. AI acts grow, and wear on each other, by how hard they work in a year (`roadLoad`), not by dated sets. Sending the
same nights to named towns must not count them again.

### Name and followers

- **Live followers need no change.** A set already wins them in the region of the room it's played in (`LocalSceneRoomService.cs:632`), so visitors start to
  build a following where they play.
- **Record awareness is in the wrong place.** Touring lifts a record only at home. With towns named, the lift should go where the act played,
  split by nights, same weekly cap. This touches the charts, so I'd build and measure it on its own. See §10, decision 4.

## 6. What the player sees

**On the bill.** A visitor is marked: *"Chicago trio, through Saturday."* The room and the booker can mention them too.

**"Shows in town" tells the truth.** It reads the diary for known acts with a hall or room night here. No invented visits. The card, the opening
slot, backstage, tampering, borrowing a player and road contacts all keep working on the same `TownShow`. Some weeks nobody comes. That's right for Billings, and rarer
in Chicago.

**Opening for a visitor.** Two routes: the hall show as now, and a slot under a visitor in a real room, asked for through the booker.

**Scouting.**

- An unsigned visitor can be heard, met and pitched like a local, **until it leaves**. *"They go on to Denver Sunday."*
- Signed visitors stay off the scouting list, as signed locals do now (`UI/PlayerDeskPanel.SceneRooms.cs:231`).
- A visitor won't walk into your office. Walk-ins are residents only (`Systems/PlayerDesk.FieldStaff.cs:726`).
- **A local act may be gone when you look for it.** *"Out on the road until the 14th."* The card box should say so, so the player isn't left guessing.
- Sign an act mid-tour and it finishes the stand it's on. The later stops are dropped.

**Rival labels get the same chance.** `Systems/SceneRecruitmentService.cs:39` already lets a label sign a dated guest in its own town. Today that
reads guest rows, so it must be pointed at the diary. This will change who signs whom. See §10, decision 2.

## 7. Under the hood

**The diary.** One entry per act on tour: first day, last day, nights, and a list of stops (town, room or hall, first night, last night). "Elsewhere"
is a count, not a list. A finished tour is deleted once its last week is paid, so the list never grows with the years.

**One question, one answer.** Everything that asks "is this act in town?" today uses `Present` plus `AvailableAt`. A single check by **day** joins them:
where is this act tonight? Readers to change:

| Reader | Where |
|---|---|
| Room bills, and the night itself | `LocalSceneRoomService.cs:85`, `:175`, `:654` |
| House bands | `SceneHouseBandService.cs:49` |
| Talking in a room | `LocalSceneRoomService.Conversations.cs:95`, `:157` |
| Demo jobs | `PlayerDesk.Demos.cs:229` |
| Scouting, meetings, listeners | `PlayerDesk.ScoutingBusiness.cs:26`, `PlayerDesk.ScoutingMeetings.cs:21`, `PlayerDesk.ScoutingListeners.cs:69` |
| Session work | `SessionEmploymentService.cs:206`, `:221`, `:236` |
| Walk-ins and field staff | `PlayerDesk.FieldStaff.cs:726` |
| AI signings | `SceneRecruitmentService.cs:31` |
| Label-funded moves | `SceneEcosystemService.cs:101` (a tour shouldn't block a move for good; it waits for the act to come home) |

**Order of work.** The route for a week must exist before that week's bills, which are drawn a week ahead. So planning runs inside the calendar step,
just before it draws a new week, and the weekly pay pass reads the diary rather than rolling `Book` again.

**When things go wrong.** A band that breaks up, loses a member or is dropped mid-tour: the remaining stops are struck out, and a bill already drawn
loses that set on the night, as now.

**Random draws.** All keyed by act, block and stop. The shared random stream isn't touched, and with the switch off nothing is drawn. With it on, the game will still
drift from its control, because different acts play, earn and sign.

**Saves.** A new list, empty on old saves. An old save starts touring from its next block, with no invented past. With the switch off, a saved diary is kept and ignored.

**Speed.** *(estimate, not measured)* Perhaps 225 tours planned a week, each looking at 31 towns a few times from a ready-made distance table.
The cost to watch is the "where tonight?" check, asked thousands of times per calendar. It needs an index by act, not a search.

## 8. Testing and what to watch

**Checks** (new scene, `TouringOnStageChecks`):

- Switch off: a short run is byte-identical to one from before the change.
- Nobody is in two towns on one night, backing players included.
- No stretch covers more miles than its free days allow.
- Every road night is paid once. Totals match the fee table.
- Save and load mid-tour gives the same next four weeks.
- An act away loses no residency it would otherwise have kept.

**Short paired runs first:**

1. Opening fortnight, eight seeds, all 31 towns. Minutes.
2. 13 weeks, two seeds, switch on against off.
3. 52 weeks, two seeds.

Anything longer waits for your yes (§10, decision 6). No decade run and no 1965 rollover check is planned here.

| Watch | Hope | Stop and look if *(proposed)* |
|---|---|---|
| Unfilled sets, thin towns | Down by half or more | Any thin town gets worse |
| Each room's mix of music | Close to its programme | Off by more than 3 points |
| Resident acts' sets | Down by nights away, and a little under visiting names | Acts that never tour lose more than 10% *(a guess until slice 2 reports)* |
| Nights a name headlines | More in big towns, with a local on every bill | Any bill with no local where one could play |
| Live income per act | About flat | Moves more than 5% |
| Visitors per town | Uneven, and for a reason you can read | The biggest towns take nearly all of them |
| Charts by genre, Big-5 share | Within seed noise | Outside it on both seeds |
| Unsigned acts signed by AI labels away from home | Up a little | Local signings fall by more than 10% |
| Good unsigned acts a player can hear in ten days | Same or better in thin towns | Worse anywhere |
| Run time | Under 3% more | Over 5% |

Two seeds can't settle chart shares. Earlier work here found Top 10 shares need about eight. The 52-week runs are for
spotting something broken, not for fine tuning.

## 9. Build order

One switch throughout. Each slice is checked before the next.

| Slice | What | Seen in the game? |
|---|---|---|
| 0 | Rooms count work no local can do. Report only. | No |
| 1 | The diary: start weeks, routes, save and load. Pay reads it. Acts don't move yet. | No |
| 2 | Away means away. Visitors take open slots, names headline with a local opening. One fee a night. House bands check who's in town. | Yes: bills change |
| 3 | Opening day with tours under way. | Yes: day one |
| 4 | The player's side: bill lines, "Shows in town" from the diary, scouting visitors, "out on the road until". | Yes |
| 5 | Awareness where the act played. Measured alone. | Charts |
| 6 | Tuning, then your decision on turning it on. | |

Slice 2 is the big one and the first worth playing. Road costs for Black and mixed acts go into slice 1.

**Room left for your two later ideas.** The slice 0 counts are what "new acts forming where stages are open" would read. Visitors
fill what a room asks for, so correcting a room's settings (jazz in Salt Lake City, Portland and Seattle; Latin and Tex-Mex in
Denver) changes the routes with no new code. Until then, expect those three towns to draw a lot of touring jazz.

### 9.1 Slices 0 and 1, as built

Code: `Systems/LocalSceneRoomService.Road.cs` (the count, the routes, the diary), `Systems/AiTouringService.cs` (pay), with the saved lists in
`Data/LocalSceneRooms.cs`. Checks: `SimTools/TouringOnStageChecks.cs`, run with `--touring-on-stage-check`.

**Switch off: nothing changes.** 13 weeks on seeds 1001 and 2002 gave 148 output files each, byte-identical to the code before this work.
The existing musician-work, room, rotation and prewarm checks pass.

**The opening fortnight, eight seeds** (1001 to 8008):

| | Across the seeds |
|---|---|
| Acts on tour in a week, or about to leave | 687 to 745 |
| Nights planned in the 31 towns' rooms | 140 to 185, for 174 to 217 sets nobody local can play (82% overall) |
| Jazz | 559 nights for 641 sets |
| Nights in named halls | 783 to 895 |
| Nights elsewhere | about 3,700 |
| Middle drive between named stops | 368 to 389 miles; about a quarter over 500, 2 to 3% over 1,000 |

The 82% compares totals. Some towns are planned a few nights over and others under, so the sets filled in slice 2 will be fewer. Salt Lake City
and Seattle swing widely from seed to seed (Seattle 1 of 3 on one, 22 for 15 on another). Tex-Mex stays nearly empty: 8 nights for 74 sets
on the seven seeds that needed any.

**A year's live pay, two seeds.** It falls by 6.9% and 6.6%, past the 5% mark in §8, so I traced it:

| | Seed 1001 | Seed 2002 |
|---|---|---|
| Home dates a room had already paid for, no longer paid twice | -4.0 points | -4.4 points |
| Tours and packages: real miles, unpaid driving days, 1 to 2% fewer nights | -2.9 points | -2.2 points |
| Road nights, packages left out | -0.9% | -1.1% |

The first line is the double pay §5 set out to end. The second is the cost of real drives: about 200 miles a night, where the old rule assumed
140. I'd keep both. Black acts' road pay fell about as much as white acts'. Mixed acts' fell 6% and 21%, but there are only about 90 of them.

**Sales and charts.** Singles sold are the same to within 0.001%, albums within 2%. Genre shares moved up to 2.3 points, mostly in opposite directions on
the two seeds, which looks like ordinary noise. The top four firms' chart share fell on both (21.0 to 19.7%, 23.9 to 20.5%). Two seeds
can't settle that; slice 2's runs should watch it.

**Differences from the plan above.** Pay for home dates a real room already covered came forward from slice 2. An act whose music no room
here plays (classical, comedy) still tours, by halls and small places only.

**Not done.** The 52-week runs predate the removal of some temporary measuring lines; the 13-week runs and every check were repeated on the
final code. Run time wasn't measured. No 104-week, decade or 1965 run was made.

### 9.2 Slice 2, as built

Touring acts now leave home and appear on bills, still behind `--touring-on-stage` and off by default. Code: mostly `Systems/LocalSceneRoomService.Road.cs`;
one test, `InTown`, answers "is this act in town that day?" for bills, meetings, demos, sessions, scouting and house bands.

**Switch off: nothing changes.** 13 weeks on two seeds: 148 files each, byte-identical to the code before this work.

**A year, two seeds** (1001 / 2002):

| Watch (§8) | Result | Verdict |
|---|---|---|
| Visitors' sets | 6,675 / 6,570, about a tenth of all sets, in all 31 towns; most in Omaha, Albuquerque, Phoenix, Salt Lake City | Good |
| Nights a name headlines | 1,742 / 1,731, mostly big-city clubs. All but one on each seed had a local on the bill (those two not traced) | Good |
| Empty sets, all towns | 604 to 513 / 851 to 565 | Better, but short of the "half" hoped for |
| Empty sets, thin towns | Seed 1001: San Antonio 228 to 107, but Omaha 24 to 55 and Billings 15 to 45. Seed 2002: both improve, Portland 15 to 34 | **Missed:** some thin towns get worse |
| Mix of music | Jazz in clubs up 6.0 / 8.3 points, past the 3-point mark | Explained below |
| Live pay against slice 1 | -0.6% / +0.1% | Good |
| Live pay against the switch off | -7.4% / -6.5%; most of it is slice 1's | As in §9.1 |
| Sets by local acts | Down 10% / 9% in all, acts on tour included | Expected: that's the nights away |
| Labels signing acts | 510 to 483 / 519 to 528; by a label in the act's home town 313 to 287 / 312 to 305; acts from thin towns 20 to 23 / 16 to 23 | Within the mark |
| Singles and albums sold | Singles the same, albums +1.0% / +0.4% | Good |
| Top four firms' chart share | 21.0 to 20.3% / 23.9 to 21.0% | Down on both again, as in slice 1. Unsettled |
| Run time | +2% | Good |

**The extra jazz is the clubs getting what they ask for.** It comes in towns with little or no jazz of their own: Minneapolis clubs go from none to 27%,
Portland from 4% to 33%. Across eight openings, rooms sit closer to their own programme with visitors than without (on average 24% off
programme becomes 22%). If that's too much jazz for those towns, the thing to change is the club's programme.

**Why some thin towns get worse.** Their own acts go on the road, and visitors are routed by the last four weeks' gaps, so a town that was full
last month isn't on anyone's route yet. The gaps are small: about 2% of a year's sets. No town quota was added to hide them.

**The opening fortnight, eight seeds:** 133 to 173 visitors' sets, 10 to 28 of them names. Every planned room night was played. Sets by acts that never
tour go up 6 to 11%, because they take the places of acts away.

**Choices I made that the plan left open**
- *The fee test counts the bar.* A room's night is its door, less the local acts' share, plus about 50 cents a head cleared on drinks. That's my
  estimate. On the door alone fewer clubs could pay a name; I didn't measure how many.
- *A name's set uses up the night's call for that music*, so a jazz headliner doesn't bring a second jazz act by default.
- *A name fills more of the room* than a local would, by the same crowd rule its tour dates use.
- *An act you sign mid-tour comes home.* Any bill already drawn with it loses that set. (Changed in slice 4: it finishes its stand first, §9.4.)

**Not done.**
- Nobody has played it. The game's bills don't yet say who is visiting: that's slice 4.
- Not measured: acts that never tour over a full year, and good unsigned acts a player can hear in ten days.
- The scene-dynamics check fails, and fails the same way on the code before this work.
- No 104-week, decade or 1965 run was made.

### 9.3 Slice 3, as built

Tours were already under way on 1 January after slice 1, but the first week was short: about 62 visitors' sets, then about 100 a week from there on.

**The cause.** All four groups of tours under way were booked in one go against the same month of gaps. The earliest group took most of the work, in
days that were already past.

**The fix.** The game already plays out a year of past bills so acts arrive with room history. Acts now tour through its last 12 weeks, so
1 January falls in the middle of a settled road. Nothing before the start is paid, and a past visit earns no standing. Acts on
the road miss those home nights, so the history they arrive with is about 2% lighter in all.

| First weeks, same world standing still | Before | After |
|---|---|---|
| Seed 1001, visitors' sets in weeks 1 to 4 | 63, 110, 123, 123 | 122, 113, 111, 117 |
| Seed 2002 | 61, 88, 89, 86 | 95, 96, 82, 72 |

**The opening fortnight, eight seeds:** 191 to 286 visitors' sets (133 to 173 before), 10 to 28 of them names. Empty sets in all towns are down on every seed.
Every planned night was played. Single towns can still be a set or two worse: Billings on one seed, Omaha on three, Phoenix and Denver on one each.

**Founding a label.** The fortnight is drawn again when you open your doors. On four seeds every planned visit came through onto the new bills, the tours
didn't change, and nothing is drawn again once a night has been played. With a label in Omaha, 7 to 13 visiting acts play town in the first ten days.
A new check covers this: `--touring-founding-check`, run with `--touring-on-stage`.

**A year, two seeds (1001 / 2002), on against off.** Close to slice 2, as expected: visitors 6,590 / 6,653 sets, empty sets 604 to 501 / 851 to 524, live pay
-7.2% / -6.6%. Omaha (24 to 64) and Billings (15 to 37) on seed 1001, and Portland (15 to 38) on 2002, are still worse. Albums sold moved +1.2% / -5.4%, where
slice 2 had +1.0% / +0.4%. The top four firms' chart share went 21.0 to 19.0% / 23.9 to 24.1%; it no longer falls on both seeds, which suggests noise.
On seed 2002, four nights with a name had no local play; on 1001, one did. Not traced.

**Switch off:** byte-identical again, 148 files on each of two seeds.

**One older check changed.** The room check followed up the first act it heard, assuming a regular. That can now be a visitor playing one night, so it picks an unsigned act
with another date in the same town. It passes with the switch off, and on for three seeds.

**Not done.** Nobody has played it. No 104-week, decade or 1965 run was made.

### 9.4 Slice 4, as built

- **Bills and posters say who's visiting.** *"From San Antonio, last night here tonight, then on to Billings."* It shows under the act's name in the listings and on the night's page,
  when you hear the set, and in a booker's answer about its next date. Posters add *"from Atlanta"*, except on today's row, where there's no space.
- **Word of an act that's away.** Its card, the offer notes, "next set" answers and the phone all say so: *"Out on the road until Friday, Jan 15."*
  An act away in another town doesn't pick up.
- **"Shows in town" is the diary.** Every known act with a hall here, or the top of a room's bill, in the next week. Nobody is invented. You can't go backstage
  or meet the road crew before the act arrives. A weekly paper names up to five and counts the rest. The list for an act starts with its own kind of music.
- **Opening for a visitor.** A hall show works as before. A room's bill is made up a week ahead, so that button sends you to the booker, and the
  booker's list of free nights marks the ones with a name coming.
- **Signing an act mid-tour.** It plays out the stand it's on, to the end of the week it has been paid for, then goes home. Later sets already posted are struck off.

**Checked.** A new check, `--touring-player-check`, compares what the player is told with the diary for 15 days. It passes in Chicago, Omaha, New York and Portland, a
different seed each. Only the Omaha run found an act to sign in the middle of a stand. With the switch off the game is byte-identical (148 files, two
seeds). With it on and no player, a year on seed 1001 is unchanged by this slice. The listings, poster, card and band room were looked at on screen in Omaha.

**Too many names.** Showing the diary makes a fault from slice 1 visible. In the week of 16 January, known acts due in town:

| | New York | Chicago | Detroit | Cincinnati | Omaha | Billings | Miami |
|---|---|---|---|---|---|---|---|
| Seed 1001 | 32 | 28 | 34 | 13 | 12 | 0 | 0 |
| Seed 2002 | 26 | 25 | 20 | 33 | 11 | 3 | 0 |

About a third are on package tours. A package was one bus and one bill, but each of its acts is routed and listed alone. The rest play halls by themselves, and
a dozen a week is more than I'd expect Omaha to have had *(judgement)*. Two likely causes: packages that don't travel together, and a bar for "known" that lets in too
many acts. Neither is changed here. *(Fixed since: see §2.6.)*

**Not done.** Nobody has played it. Booking your own act under a visitor was not tested from start to finish.
`--scouting-meeting-check` fails, with the same error on untouched `ca6b2ed`.

### 9.5 Slice 5, as built

A tour makes the act's current record a little better known each week. All of that used to land in the act's home region. Now it lands where the week was played, split by nights, with the same
weekly total and the same cap.

- Nights in small towns the game doesn't name are shared evenly among the places the act was travelling between *(judgement)*.
- An act that flew out for a stand lifts the region it flew to. The small towns stay with the car.
- A week at home, or a tour with no named stop, lifts home as before.
- It is part of `--touring-on-stage`. `--touring-lift-at-home` puts the lift back at home, for measuring. With it, a 13-week run is byte-identical to the build before this slice.

**Measured alone: a year, eight seeds.**

| | At home | Where played | Difference |
|---|---|---|---|
| Lift landing in the home region | 100% | 78% | |
| Touring records' sales in the home region (six seeds) | 30.1% | 29.3% | -0.8 points, give or take 0.2, and down on all six |
| Singles sold | 125.0M | 125.0M | none |
| Albums sold | 55.8M | 56.5M | +0.8M, give or take 0.5 |
| Top four firms' chart share | 20.5% | 21.3% | +0.9 points, give or take 0.7 |
| Acts on the Hot 100 | 466 | 471 | +6, give or take 6 |
| Live pay | $29.9M | $29.9M | none |

Records sell a little more away from home, and nothing else moves beyond noise. No genre's share of the year-end chart moved by more than twice its error.

**One thing seen, not changed.** When an act has several records out, the lift goes to the oldest one under 30 weeks old, not the newest. It did before, too.

### 9.6 Slice 6, as built: the watch list

Six one-year seeds (1001, 2002, 3003, 6006, 7007, 8008), touring on against off. Three faults were found and fixed first.

**What was wrong**

- **Overseas acts drove round America.** A British act counted as 500 miles from every American town, so one could drive to a single night in Portland. Now an act that lives overseas works its own country.
  If it's a name here, it flies to New York, pays the crossing and tours from there. Work permits and the unions' one-for-one swaps aren't modelled.
- **Small names got no city work.** They were too dear for a club and too small for a hall, so in folk, gospel, country and classical they had almost none. They now take open club slots like anyone else.
- **Openings were counted by town, not by room.** A coffeehouse's open jazz was being played at the club down the street. The club ended up with too much jazz and the coffeehouse stayed dark. Openings are now kept by room.

**The list**

| Watch | Result | Verdict |
|---|---|---|
| Unfilled sets, thin towns | Down 45% (19 to 66% by seed); all towns down 33% | Just short of half. A few towns are worse on some seeds, most in Salt Lake City (18 to 30 sets a year) |
| Each room's mix of music | Club jazz up 2 to 6 points, now at what the clubs ask for: Omaha 15% (asks 15), Phoenix 17 (15), Albuquerque 10 (10), Denver 30 (30), Minneapolis 26 (25) | Good: it was under before |
| Acts that never tour | 44% more time on stage, in place of acts away. Resident acts as a whole play 9.5% fewer sets | Good |
| Nights a name headlines | About 1,900 a year, all but 0 to 6 with a local on the bill | Good |
| Live income | Down 6.6% | Over the 5% mark, and left alone. About 4 points is home dates no longer paid twice (§5). The rest is mostly real drives |
| Visitors by town | The busiest three towns have about a quarter of them | Good |
| Charts by genre, Big-5 share | No steady change. Teen pop is up 2.0 points, give or take 0.8, which is about what 17 genres would throw up by chance | Within noise |
| Signed by a label in the act's home town | No change (+0.2%, give or take 2.7) | Good |
| Unsigned acts to hear in ten days | Up 14% in thin towns, 5% overall. A few big towns lose 3 or 4 acts on some seeds | Good |
| Albums, singles | -1.9%, give or take 1.7; none | Within noise |

**The opening, eight seeds:** 96 to 148 visitors' sets in the first week, 6 to 16 of them names. First-week empty sets are down on every seed. A later week can still be worse than without touring: 17 empty against 11 in one week on seed 5005, nearly all in Billings.
Billings stays the thinnest town: 14 empty sets in the first week on one seed, 13 without touring.

**Hall acts' one-night dates, checked again.** The 15 to 16% in §2.6 mixed small names with big ones. Acts big enough for halls play 26% of their one-nighters in our towns, and packages 29%.
Both sit inside the 14 to 34% of the real tours.

**Checks.** The touring check passes on all eight seeds, as do the player, founding, room, rotation, opening-history, teen-hop, arguments and musician-work checks. Switch off: byte-identical, 148 files on each of two seeds.

### 9.7 The decade, 1960 to 1969

One seed (1001), touring on against off, every week of ten years. One seed only shows big changes: a genre can move 4 to 6 points in a year, and album sales about 5%, by chance.

**One fault: known names leave our rooms.** Your decision (§10, 7): leave the club prices alone and give the names bigger venues later.

| | 1960 | 1961 | 1962 | 1963 | 1964 | 1965 | 1966 | 1967 | 1968 | 1969 |
|---|---|---|---|---|---|---|---|---|---|---|
| Nights a name headlines | 1,956 | 960 | 200 | 64 | 10 | 0 | 0 | 0 | 0 | 0 |
| All visitors' sets | 6,794 | 3,962 | 2,848 | 2,237 | 1,894 | 1,835 | 1,888 | 1,834 | 1,709 | 1,967 |
| Empty sets, off | 466 | 387 | 395 | 435 | 455 | 538 | 506 | 567 | 586 | 709 |
| Empty sets, on | 349 | 435 | 371 | 462 | 471 | 470 | 514 | 531 | 602 | 608 |

- **Why the names go.** A room books a name only if the door and bar would cover the fee (§3). Fees follow the researched bands, so a charting act goes from $175 to $350 a night in 1960 to $1,200 to $3,500 in 1969.
  A club's door only follows general prices, $1.00 to $1.25. By 1964 almost no fee fits. Names still tour, but only in halls and theatres. Some of that drift is real. None at all is wrong. One-year runs couldn't show it.
- **Why the other visitors thin out.** This part is the design working. They take the slots no local can fill, and local talent grows: about 105 such slots a week at the start, 32 at the end.
- **What a fix in the clubs would take (not being done).** A dearer ticket on a name's night. The few prices I found, all from search summaries and not pages I could open: $1.25 for a local band's dance (1961), $2.00 to $2.50 at a Kansas City ballroom (1965), $3.00 to $3.50 for a
  touring rock act (late 1960s). So about double by 1965 and nearly triple by 1969. Worked out on paper, that lets a club pay the smallest names 20% of the time in 1964 and 13% in 1965, against 1% and none now, but still next to none from 1967.
  Names on a week's stand also took less per night than for a single date, which the game doesn't allow for. That probably matters more late in the decade. Both would change what the player pays and sees at the door.

**Empty sets.** Down 25% in 1960, then no steady difference: 5% fewer over the decade. Over ten years Albuquerque (325 to 181), San Antonio (312 to 215) and Billings (219 to 153) gain most. Salt Lake City (188 to 241), Kansas City (132 to 173) and Phoenix (142 to 174) get worse.

**Everything else**

| Watch | Result | Verdict |
|---|---|---|
| Singles, albums | Singles the same; albums 1.0% down over the decade, between -5.1% and +1.3% by year | Within noise |
| Charts by genre | No genre moves more than 1.5 points on average. Largest single year: surf rock up 5 points in 1964. Teen pop is 0.7 down, so the rise in §9.6 was chance | Within noise |
| Big-5 share of the chart | Up 0.4 points on average; top four labels up 1.4, mixed by year | Within noise |
| Labels charting | About 3 fewer a year, of about 230 | Within noise |
| Live income | Down 5.6% | As in §9.6, just over the 5% mark |
| Each room's mix of music | Within 2 points in every kind of room | Good |
| Acts that never tour | Time on stage level to 2% up to 1967, 7% and 12% up in 1968 and 1969. The 44% in 1960 isn't comparable: this counts acts that never toured in ten years | Good |
| Run time | 0.4% longer | Good |

## 10. Your decisions (answered 2026-12-31)

**1. Can a visitor take a slot a local could have filled?**
- **Yes.** Your call, over my first suggestion: touring acts headlined and local acts opened for them. The rule is in §3.

**2. Can unsigned visitors be signed away from home, by you and by rival labels?**
- **Yes, both. Agreed.** It gives a player in Billings or Omaha somebody new to hear, and it's an existing rule for rivals. They keep their home town.
- The risk is acts from thin towns being signed by big-town labels while passing through. §8 watches it.

**3. Should tours already be under way on 1 January 1960?**
- **Yes. Agreed.** Otherwise the opening fortnight, the part every player sees, is the one with no visitors.

**4. Should touring lift a record where the act played, not at home?**
- **Yes, as its own slice, measured alone. Agreed.** It's what touring was for. It will move regional sales and maybe the charts.

**5. Should the hard facts of the road shape AI tours by Black and mixed acts, as they do the player's?**
- **Yes, as cost and lost rest, never as a ban. Agreed.** A town with no bed means driving on through the night, so a manager needs a better reason to go.


**6. How much testing?**
- **Eight openings, then 13 and 52 weeks on two seeds. Agreed.** If those look right, I'd ask again before a 104-week pair. That's the point where money and
  signings have had time to settle.

**7. Should touring be on by default, with names leaving the clubs after 1961?** (answered 2027-01-01)
- **Yes, on.** Club prices stay as they are. The answer is proper venues beyond what the game has now: large theatres and eventually stadiums. They come with the British Invasion expansion.
- What that work inherits: names already tour theatres and halls in the diary, with a town and a date, but no room you can walk into. §9.7 has the fees and the few ticket prices found.

**Checks with touring on by default (2027-01-01):** the touring, player, founding, room, rotation, teen-hop, scene, signing and arguments checks pass. The rotation check was corrected: a name brings its own crowd, and an act on tour has left its day job.
Run `--touring-on-stage-check` and the opening-history check with `--no-touring-on-stage`. Eight other checks fail the same way on `ca6b2ed`, before any of this: local-scene-persistence, and scouting business, offer-planning, credible-offers, terms, hired-listener, listener and experience.

## 11. What I couldn't find

These stay judgement unless something better turns up:

- How far ahead club dates were booked, and the union's rules on driving distance.
- Nights and sets per week in ordinary clubs outside the big cities.
- What a resident band was paid, or whether it was laid off, when a visitor came.
- Gospel and Tex-Mex routes night by night.
- Touring jazz in Salt Lake City, Omaha, Billings or Albuquerque around 1960. I have country and package dates there, no jazz clubs.
- What little-known acts earned on the road. Nearly every record kept is of names.

Most sources below are fan-built lists and local histories, drawn from ads and press of the time. They're good for dates and towns, weaker
for money.

## Sources

I opened each of these pages.

1. Patsy Cline timeline, compiled by fans from press and listings: https://patsyclinediscography.com/patsy-cline-timeline.php
2. Winter Dance Party dates: https://twincitiesmusichighlights.net/concerts/winter-dance-party/
3. *Time*, 27 July 1962, on Stan Kenton: https://time.com/archive/6623647/music-the-hit-and-run/
4. Biggest Show of Stars, spring 1957, a later blog: https://rnrhistorian.blogspot.com/2016/03/biggest-show-of-stars-of-1957-spring.html
5. Miles Davis itinerary, 1961–62: https://www.plosin.com/milesAhead/Sessions.aspx?s=610519
6. Miles Davis in Seattle: https://seattlejazzbeat.substack.com/p/seattle-jazz-beat-a-weekly-look-at-94f
7. Seattle jazz venues: https://www.historylink.org/file/22930
8. Bob Dylan, 1961: https://bobserve.com/olof/61.htm
9. Walt Conley and the Denver folk clubs: https://washingtonstreetmedia.com/2016/09/29/walt-conley-the-founding-father-of-the-denver-folk-scene/
10. Bobby Bland: https://www.encyclopedia.com/people/literature-and-arts/music-popular-and-jazz-biographies/bobby-blue-bland
11. Motown in 1962: https://www.adampwhite.com/westgrandblog/timeline-1962
12. Narciso Martínez: https://en.wikipedia.org/wiki/Narciso_Mart%C3%ADnez
13. Richard Wyands: https://en.wikipedia.org/wiki/Richard_Wyands
14. *Time*, 3 August 1959, on the Black Hawk: https://time.com/archive/6888648/nightclubs-success-in-a-sewer/
