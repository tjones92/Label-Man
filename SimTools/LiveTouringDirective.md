# Live touring and the making of musicians: design directive

Status: 2026-12-23, design settled with the author's rulings (§10). **Phase 1 is built** (`--musician-work`,
`--ai-live-growth`, and `--ai-line-up-tightness` on in the game profile; see §11).
Phases 2-8 are built and on in the game profile (`--rehearsal-room`, `--writer-growth`, `--real-tours`, `--live-fans`,
`--support-slots`, `--work-the-tour`, `--hard-road`, `--shows-in-town`, `--late-sixties`, and `--ai-touring`; see §12-§21). Evidence is in
[TouringResearch.md](TouringResearch.md). Numbers marked *(proposed)* are starting points for playtest, not history.

## 1. The idea

**The road is the act's living, not yours. You own the record, and they own the night.**

An agent finds the dates. The manager wants the money. The band wants to eat, then sleep, then be famous. You want them in
the studio by the ninth, or in Cleveland while the record is breaking. You can argue, pay, prepare and trade favours. Until
late in the decade you can't command.

Underneath sits a slower story: **who are these people becoming?** The four kids from the bar may be the best rhythm section
in the country by 1968. They may also be hoarse, broke and not speaking. The same two hundred nights can do either.

The four rules:

1. **Every night is real.** A town, a room, a crowd, a fee, a set. Effects come from nights played, never from "on tour".
2. **The kind of work matters.** Six months in one club and six months of package shows build different bands.
3. **You hear it, you don't read it.** No skill numbers, no ceilings, no bars.
4. **Touring multiplies a record. It doesn't replace one.** No stock in the shops means no sale the next morning.

## 2. What the game does now

There is more here than expected, and one real fault.

**Already good, keep it.** Musicians have separate voices and hands, hidden ceilings, a rate of development, ages,
fatigue, road years, habits, marriages and grudges. Growth from hours is live. Rooms have dated bills, bookers, crowds and
pay. Managers and agencies have names. Gig money belongs to the band.

**What's missing**

- A tour is a button for a fixed four weeks, whoever the act is and whoever manages them. It has no towns, dates, agent, money or crowd (`PlayerDesk.BandRoom.cs`, `BookRoad`).
  It adds road load and a little momentum. **Ruled:** the length should come from the act's manager (§4.1).
- Nothing ever improves stage presence, studio craft, sight-reading or diction.
- Growth lands once a year, in January. The player can't see a cause. **Ruled:** it must happen all year, when the
  work is done (§3.2).
- "Band tightness" only measures how similar the members' skills are (`SimulatedArtist.RecalculateStats`). A band together
  six years and one formed last Tuesday can score the same.
- Rehearsal is a flat 150 hours a year for everyone. There is no rust.

**The fault: signing a club band stunts it.** Weighted practice hours a year, from the formulas in
`MemberGrowthService.Hours` and `PlayerRoadLoadFor`:

| The act | Hours that teach |
|---|---:|
| Unsigned, working its local clubs | 952 |
| Signed to the player, 40 weeks of residency, four releases | 534 |
| Signed to the player, four releases, nothing booked | 183 |

A signed act's club nights are all counted at the lower "road" rate, and single dated nights it plays aren't credited beyond
that allowance. So the "rough act from a bar" learns fastest if you leave it in the bar. Phase 1 fixes this.

**Is the rough-to-star story possible at all?** Yes, and rarely, which is right. I ran the shipped ceiling and growth
formulas for people starting at a rough .40, with ordinary signed work for nine years:

| Age in 1960 | Has much more in them (over .25) | Reaches a strong .65 by 1969 |
|---:|---:|---:|
| 17 | 25% | 13% |
| 20 | 19% | 8% |
| 24 | 9% | 1% |
| 28 | 2% | 0% |

This is a quick estimate of the two formulas, not a game run. It leaves out the yearly step that re-centres everyone on the
population average, so the shipped odds for recorded skill are a little lower. **I would not raise the ceilings.** The missing parts are a say in it, a way to notice, and
growth in things besides notes.

**The very top is too crowded, and mostly born there.** The same formulas, for newly made musicians of every age:

| | How many |
|---|---:|
| Arrive already at .90 or better | 1 in 43 |
| Arrive at exactly the maximum, 1.0 | 1 in 180 |
| Have a ceiling of .90 or better | 1 in 25 |
| Arrive below .90 and grow past it by 1969, on ordinary signed work | 1 in 220 |

A James Jamerson should not be one in 180, and shouldn't walk in finished. The skill draw is a wide bell curve cut off at
1.0, so everyone past the end lands on the same maximum. §3.8 proposes the fix. Like the table above, this is formula
arithmetic, not a count from a running world.

## 3. The musicians

### 3.1 What a person has

Extend the existing person. Don't add a second set of stats.

| Quality | Today | Change |
|---|---|---|
| Playing | `instrumentalSkill`, grows | Grows by the kind of work |
| Voice | `vocalPower`, `vocalControl`, grow | The same, plus wear (§3.5) |
| Stagecraft | `stagePresence`, frozen | Gains a hidden ceiling. Grows in front of people |
| Studio craft | `studioEfficiency`, frozen | Gains a hidden ceiling. Grows on sessions |
| Reading | `sightReading`, frozen | Grows with lessons, session work, and pit or theatre bands |
| Writing | `creativity`, only declines | Writers already have a finite stock of songs (`WriterSongStock`, on in the shipped game). Their craft doesn't grow yet: §3.9 |
| Range | `musicalVersatility`, frozen | Widens slowly by playing unfamiliar material. Smallest effect here |

New ceilings use keyed draws, so nobody else's dice move. Old saves get theirs from the person's id on first load. Ego,
loyalty, temper and the rest stay as they are: they decide who survives the work.

### 3.2 What each kind of work teaches

Learning credit for one hour *(proposed; 1.0 = an hour of a long club set)*:

| Work | Playing | Voice | Stagecraft | Studio | Reading | Tires you |
|---|---:|---:|---:|---:|---:|---|
| Long club sets, same room | 1.0 | 1.0 | .8 | 0 | 0 | Steadily |
| Theatre week, several shows a day | .5 | .5 | 1.0 | 0 | .3 | Heavily |
| One-nighters, a full set | .7 | .7 | 1.0 | 0 | 0 | Mostly the driving |
| Package slot, 10-15 minutes | .4 | .4 | 1.0 | 0 | 0 | The bus, not the stage |
| Screaming arena | .1 | .1 | .5 | 0 | 0 | Badly |
| Rehearsal with a purpose | .6 | .5 | .2 | .1 | .1 | A little |
| Practising alone | .5 | .3 | 0 | 0 | .2 | Hardly |
| Recording their own record | .45 | .45 | 0 | 1.0 | .2 | A little |
| Session work for others | .6 | - | 0 | 1.0 | .8 | A little |

The hours do most of the work. Two package slots are under half an hour of playing. A club night can be four.

- **Same songs, less learned** (author's ruling; built with real tours, which give every night a setlist). Judged song by
  song, from three facts: how new the song is to the set, how many times the act has played it live, and how recently it
  was last on the setlist. A fresh song teaches most. One played every night teaches less and less. One revived after
  four years is being relearned, and is not the same as one played for four years straight. The unbooked working week
  has no setlist yet, so that needs an answer too.
- **Tired people learn less.** At real exhaustion the night still pays, and teaches almost nothing.
- **Company helps.** Playing beside people better than you lifts learning a little. So does an attentive producer.
- **Youth helps, as now.** Hours don't erase age or hidden limits. A diligent average player becomes a solid one.
- **Totals can't be gamed.** Credit is worked out per person per day and added up. The same calendar must give the same
  result however the game divides time.

**Growth lands when the work is done** (author's ruling). A rehearsal, a club night, a session or a lesson adds its hours that
day, and the person's skills are worked out again then. Each addition is tiny, so it shows up as "tighter than last month",
never as a pop-up. Every hour keeps its cause, so a report can truthfully say what helped. Days without work add nothing,
and rust (§3.3) runs on the same daily clock.

**AI musicians grow live too** (author's request, and practical). They have no dated work, so each week adds one week's share
of their estimated year: road, clubs, sessions, rehearsal. The game already visits every eligible act weekly for band
strain and builds the same trailing-year picture, so the extra work is small arithmetic. Three conditions:

- The January pass must then **skip** those hours, or they count twice.
- January also re-centres everyone on the population average. That correction moves to the weekly step, or New Year's Day
  would still jump.
- AI acts' records would now change through the year, so chart results shift. It gets its own switch and a 104-week paired
  test, with run time measured. A steady year must end with the same skills as today.

Only growth goes live for AI acts. Rust stays with the player's acts.

### 3.3 Sharp and rusty

Separate **what someone knows** from **what shape they're in**. Rust never lowers learned skill. It lowers tonight.

- Two weeks off does nothing. It may help.
- After about a month, timing and stamina slip. After six months anyone can hear it.
- Beginners rust more. *(Proposed)* A year away costs a green player up to .20 of performance, a seasoned one .05.
- It comes back quickly. *(Proposed)* Twenty hours of proper practice restores about four fifths.
- Practice alone keeps the hands. Only audiences keep stage nerves away, and only the band keeps the band tight.
- The army, jail, injury and a long studio-only spell all use this same rule.

So a break is a real choice, and a comeback needs a warm-up date. Bangor before New York.

### 3.4 Tightness belongs to this line-up

Add **time played together**, held for each pair of members.

- An hour on stage or in rehearsal together adds to every pair present. **Tight takes a long apprenticeship** (author's
  ruling). 250 shared hours is a band that holds together and probably puts on a good show. It is not the Beatles after
  their German residencies. *(Proposed)* 250 hours is about a quarter of the way, 1,000 about 70%, 2,000 about 90%.
- It fades slowly when they don't play, and returns quickly.
- Replace one of four members and half the pairs start again. Replace the drummer and it is heard more *(proposed)*.
- It isn't friendship. A band can loathe each other and be tight as a fist. Friendship stays in the existing relations.
- Singing groups get tight harmonies the same way. They also need rehearsal with whichever band backs them.

It replaces the skill-similarity term in live performance. It also saves studio hours: a tight band gets the take sooner. For AI acts, start with a
yearly estimate from tenure and road load. That replacement touches every act in the world, so it ships behind its own
switch and needs a paired test.

### 3.5 Wearing out

Keep the game's fatigue and give it a finer clock for player acts.

- **Tired** comes from miles, nights without a bed, shows per day and days without a break. A rest day helps, home helps
  more. Road years make recovery slower, as now.
- **Voice** gets its own wear. Long sets, loud rooms and colds raise it. Days of silence lower it. Singing through a warning
  can leave a permanent scar on control. Technique and lessons protect. Warnings always come first.
- **Home** suffers from absence. The existing marriage, affair and strain systems take the real days away.
- **Writing** slows with exhaustion, but not to zero. A writer who gets a quiet hour on the bus sometimes comes home with
  the song about it. That is a real song in the writer's stock, not a bonus card.

**Sharpening and burning out share the same calendar.** The first months of steady club work are mostly gain. The turn comes
when rest disappears, sets stop changing, and debts or tempers rise. No date on the calendar says when.

### 3.6 The fog

Nobody at a label in 1960 had a number. You have ears, gossip and memory.

| How you find out | What you get |
|---|---|
| Hear them live, then again months later | "Last spring he counted everyone in out loud. Tonight nobody looked at him." |
| In the studio | How many takes, and who caused the retakes |
| A producer or bandleader you trust | A plain opinion, coloured by who they are and what they know |
| The road manager's letter | Fights, colds, encores, who's drinking |
| A club booker | "They used to clear my room. Now I want them Fridays." |
| Trade notices | Praise or a shrug. Often about the headliner |
| The musician | What they think. Proud players and frightened ones are both wrong |

- **Compare two real hearings only.** A change is reported if you were there for both, or trust someone who was. A small
  change is honestly "about the same".
- **Potential is always a guess.** "He's nineteen and he hasn't found the top of it" can be wrong. Never say a ceiling was
  reached. Say he's been about this good for two years.
- **Different listeners catch different things.** The Ear hears timing and pitch. The Street hears a crowd turn. The Fixer
  hears trouble. The Suit sees the ledger. Conflicting reports stand side by side.
- **Words must be true to state.** If the note says the drummer rushes, he does. If a listener is wrong, it's their opinion,
  signed with their name.
- The fog has to be on the page. Tooltips, sort orders and debug-like fractions must not leak the answer.

This reuses the current performance snapshot and its keyed listener error (`ScenePerformanceService`,
`ScoutingPerception`). Looking twice at the same night never improves the reading.

### 3.7 What you can do about it

- **Pay for a room.** Set a rehearsal week's purpose: the new songs, tighten the set, harmonies, break in the new bass
  player, or get ready for the studio.
- **Ask for a residency.** The best school, and the dullest billing.
- **Get them session work.** Studio craft and reading, wages, and the risk that somebody notices how good she is.
- **Pay a teacher.** Voice, reading, movement. Some will be insulted.
- **Pair them.** An older bandleader, a better opener, a producer with patience.
- **Send them home.** Costs momentum, and may save the act.
- **Leave them alone.** Often right. Trust matters: pushing a proud guitarist into lessons costs something.

Members can refuse. A player who practises on their own does so because of who they are, not because you clicked it.

### 3.8 The great ones

**Agreed by the author: rarer.** The exact odds are for tuning. Three levels, kept apart:

| Level | How rare *(proposed)* | How it shows |
|---|---|---|
| Good professional | Common, and made by work | Reliable, hired again |
| First-rate | About 1 in 100 | Other musicians ask who that was |
| Once in a generation | About 1 in 1,000 or rarer | Other players change how they play |

- **Nobody arrives finished.** Pull the starting skill of most gifted young people down to good, and leave the distance
  above them as unfilled ceiling. The top is reached by work, and many who could reach it never do.
- **The top is not only cleaner playing.** Jamerson, Hendrix and Coltrane mattered for what they invented. Give the rare few
  one hidden gift, **a voice of their own**, that opens with hours, unfamiliar music and strong company. Without the
  work it stays closed.
- **They may look ordinary, or wrong.** Early reports can say "plays too much" or "won't stick to the part". Good ears
  disagree about them. The great sideman may sit at the back of someone else's band.
- **They cost something.** Others want them, they outgrow the act, and genius grants no protection from exhaustion or
  habits.
- **You may never get one.** Most labels didn't. Losing one you failed to recognise is a good story.

This changes the starting skill of musicians across the whole world, and record quality reads that skill. So it gets its own
switch, a count of real people in a running world first, then a 104-week paired test. It must not ride along silently with
Phase 1.

### 3.9 Writers who get better

**Today, writing more does not make anyone better.** A writer's talent is fixed when they are created and slips a little
after 32. Writing more only means more chances that one song turns out well.

**Agreed by the author.** The model is Lennon and McCartney, from "Love Me Do" to "A Day in the Life". Give writers the same
shape as players: craft now, a hidden ceiling, and work that closes the gap.

- **Finished songs teach**, mostly the early ones. The tenth teaches more than the hundredth.
- **Hearing it back teaches more.** A song played to a crowd or cut in the studio is worth more than one left in a drawer.
- **Company teaches.** A stronger co-writer, a demanding producer, a publisher who sends it back, and learning good covers.
- **A partner can teach most of all.** Two gifted writers who trade songs, compete and finish each other's work climb faster
  than either alone. The game already tracks writing partnerships and rivalry. When the rivalry sours, so does the lesson.
- **The road feeds it, then starves it.** Early touring brings crowds, other acts and hours in a van with a partner. Endless
  touring leaves no time. "A Day in the Life" was made months after the Beatles stopped touring. Coming off the road can be
  the making of a writer, and the end of the band's live income.
- **Rushing doesn't.** Songs forced for a deadline fill slots and teach little.
- **Craft is not inspiration.** A better writer misses less and writes better on average. Great songs stay lucky and scarce, and
  the best writers still run dry.
- **Most writers stay modest.** High ceilings are rare, by the same rule as great players.

The risk is known: earlier runs of the song stock had too many strong originals, which kept groups on the charts too long. So
growth must be paid for by lower starting craft, not added on top. Its own switch, after Phase 1's players work, judged on
self-written hits and one-hit groups.

## 4. The tour

### 4.1 Offers come from people

An act gets road offers through whoever represents them: a DJ or club owner early, a regional booker next, an agency once
there is a reason. The manager can turn down work or take bad work for a quick cheque.

**How long they stay out is the manager's call** (author's ruling). There is no standard tour. It can be a weekend, a
theatre week, three weeks of one-nighters or a whole summer on a package bus. The offer sets the outer limits, then the
manager decides how much to accept, extend or cut:

**The job doesn't decide the person** (author's ruling). A father can be a mother hen or a tyrant: Murry Wilson was a parent, and
nobody's idea of a protective one. Today a manager has only a type and a bargaining style. Each gets a stable personality of
several separate qualities:

| Quality | Low | High |
|---|---|---|
| Hunger for money | Lets a good offer go | Takes every date that pays |
| Care for the act | Doesn't see who is ill | Sends them home, sometimes too soon |
| Need for control | Lets the band choose | Rules, curfews, shouting at sessions, fights with you |
| Long view | Cash this month | Turns down money to build a town or make a record |
| Know-how | Bad routes, bad promoters, gaps | Tight routes and money collected |
| Nerve | Folds to agents and to you | Bluffs, holds out, walks away |

- **Their job only shifts the odds and the contacts.** A deejay still books inside his station's reach, a club booker near his
  rooms. How hard they push is personality.
- **Combinations make people.** A hungry, controlling father who cares little for rest keeps his sons out all summer and
  rows with the producer. A caring father with no know-how sends them on a kind, badly routed trip.
- **They change a little.** Success feeds control and hunger. A collapse on the road can teach care, or not.
- **Members react as themselves.** A proud or grown-up band sacks a domineering manager, even a parent. The Beach Boys did.
- **You learn them by dealing with them:** what they turn down, how they talk about the sick drummer, what others say. No
  personality sheet.

The decision for each offer weighs those qualities against money owed, exhaustion, a hot record, the members' wishes and how
they feel about you. You can ask for shorter or longer, and the manager answers as themselves.

| Offer | Years | What it's really for |
|---|---|---|
| Hops, teen clubs, taverns, armories, frat parties | All | Food money, first crowds |
| Club residency | All | Getting good |
| Regional one-nighters | All | Following a regional record |
| R&B theatre week and circuit | All, fading late | Tough crowds, DJs, reputation |
| Country package, barn dance and fairs | All | Radio listeners, families, steady seasons |
| Teen package tour | To about 1967 | Being seen in forty towns for twelve minutes |
| Support slot | All, larger late | Borrowing someone else's crowd |
| College dates | All, growing | Folk, jazz, soul, later rock |
| Ballroom weekend | From about 1966 | Building a town by coming back |
| Hall or arena as headliner | Few, mostly late | Payday |

An offer states the dates and towns, billing, set length, fee or share, who backs the act, travel, and who is promoting. The
player sees what a period letter or phone call would say. The promoter's honesty is gossip until tested.

**Why offers appear:** the act's record is moving in those regions, it drew well before, the agent needs a name to fill the
bill, or somebody owes somebody. No offer is made from a hidden "tour level".

### 4.2 Your conversation

For each offer that affects you, take one action, or none:

- **Leave it with them.** The default. The manager decides from money, fatigue, trust and ambition.
- **Ask for changes.** Bring it through Cleveland, leave the 9th free, drop the third week. An agent grants what routing and
  favours allow. A demand costs more than a request.
- **Hold them for the studio.** Easier with a signed commitment, a fair advance or trust. Without those, they may go anyway.
- **Help pay.** §4.5.
- **Object.** Normally that is only an opinion. A real veto takes extraordinary leverage, and using it
  costs trust. See §4.9.
- **Bring an offer yourself.** A DJ's hop, a favour from a booker, a support slot at home. You are asking as a friend, not
  as an agent.

A label staff member can carry this out later, within authority limits already used by the staffing system.

**The hot-single squeeze.** When a record jumps, higher offers arrive in the same week that you most need a follow-up. The
agent is right that the price may never be this high again. You are right that there is no next price without a next record.
Recording in a town on the route is one way out, with a strange room and a tired singer.

### 4.3 Dates and routing

Each tour becomes ordinary dated appearances: town, venue, day, hour, set and status. Use real road miles. Travel takes
hours before it takes health. One body can't be in two places, whether for a studio date, TV taping, court date or another
gig.

- A long drive after midnight trades a hotel for a day. Bad routing is visible on the map before departure.
- Bookings keep the act out of its hometown. Rooms, sessions, meetings and relocations must all read the same diary.
- Small tours can be run entirely from a letter and a calendar. Nobody should click through forty nights.

**During a tour the player gets at most a weekly road letter, plus calls that need an answer.** The full date list is there
for people who enjoy it.

### 4.4 A night, and the money

Crowd size comes from the bill, local record awareness, past nights in this town, DJ support, ticket price, weather in broad
terms, venue size and competition. Package crowds belong to the bill, and an opener borrows them. The act's performance
comes from learned skill, sharpness, tightness, fatigue, voice, the set and the room.

**Starting fee bands, per act** *(proposed, anchored where marked)*:

| | 1960 | 1965 | 1969 |
|---|---:|---:|---:|
| Unknown, one night locally | $40-100 | $50-150 (one 1964 cheque: $70) | $75-250 |
| Regional hit, one night | $100-250 | $200-600 | $400-1,250 |
| Number one, one night | $300-600 (agent's recollection for 1959: $350) | $750-2,500 | $3,500-10,000 |
| Lower-billed package act, a week | $400-600 (weak source) | $500-900 | rare |
| Rock headliner, one night | - | exceptional | $10,000-35,000; a few $50,000 |

These prices follow what an act draws and the market of that year. The number one alone doesn't set them.

**A week on a 1961 package, four members, illustration only:** $600 in. $60 to the agent, $90 to the manager, $84 on two
shared rooms, $84 on food, $22 on strings, cleaning and phone. That leaves $260, or **$65 each**, before anyone's rent at
home. The label receives nothing. That is why they answer when the agent calls.

- The fee pays the act, through the existing wealth system. The label's existing 10% on a residency it booked itself stays.
- A late or short promoter is a settlement fact: who owed what, what was paid, who will vouch for them now.
- A tour can lose money for the act and still be useful to you. Then expect to be asked for help.

### 4.5 What it does for a record

**A concert is small. The day around it is bigger.** Two thousand people is not many beside a city's record buyers. Most of
the value is the DJ's hour before the show, the poster, the store window, and the reason everyone has to play the record
this week.

For each date, only these facts produce effects:

1. **Heard them:** the people in the room, how much of the set they saw, and how good it was.
2. **Heard about them:** visit to a station, an ad, a poster, a hop, a local write-up.
3. **Could buy it:** copies in the town's shops *that week*.
4. **Came back:** those who saw them before. This is how a town becomes a stronghold.

| Your lever | What it does | The catch |
|---|---|---|
| Ship ahead | Turns interest into sales | Unsold stock comes back |
| Send the promo man | Station visit, record in the DJ's hands | He isn't in another city |
| Offer a DJ the act | A free hop or interview earns goodwill | It's another hour for a tired act. Trading appearances for play can cross the payola line |
| Buy tickets for a contest | Names the act on air | Cash now |
| Pay for a poster and ads | Helps the turnout | Promoters may take the money and paste three |
| Front travel, clothes or a van | Makes a tour possible | §4.6 |
| Record the show | A live tape or LP | Needs a crew, consent, and a good night |

Report it as a town-by-town ledger, not a score: "Cleveland: 1,900 in, WHK played it twice, 40 copies in town, gone by
noon." Then the player can do better next time.

Direct effects should pass through people reached and existing regional awareness, radio and stock. No national bonus, no
sales multiplier, and no second count of the same listeners as fans, viewers and hop crowds.

### 4.6 Who pays for support

- **Promotion:** you buy ads, tickets or a promo trip. Yours to lose. Common all decade.
- **A favour or loan to the act:** gas, uniforms, amplifiers. Written down or not. An unwritten loan may be a gift.
- **Recoupable tour support:** charged to royalties only if the contract says so. **Uncommon early, more normal late.** The
  research found no period proof for early use, so the dates are a design choice.

Never charge a cost to the artist silently. The existing royalty account and legal department both need the paper.

### 4.7 The South, and who could sleep where

This belongs in the game because it shaped who could work, for how much, and at what risk. It must be honest without
becoming a hazard deck.

- Black and mixed acts use a real network of theatres, clubs, rooming houses, drivers and promoters. **It is an
  achievement with allies and good nights**, not only a list of dangers.
- Seating, lodging and policing are facts about a place and date. They come before the decision, so an act can refuse, insist
  on a contract term or travel differently.
- The act decides what it will endure. The label can back a refusal and carry the cost, or pressure them and be remembered.
- The July 1964 law changes the legal facts. Practice changes later and unevenly.
- Never grant the player a bonus for sending people into harm. No invented slurs or spectacle. Violence is rare, serious and
  never a punchline.

Existing region integration values and Chitlin' Circuit markers can inform this. They need review town by town before they
decide any person's treatment.

### 4.8 Era change

Nothing flips on New Year's Day.

- Packages thin out as acts can draw alone and tastes split. The last ones hang on.
- **Regional promoters rise** from about 1966: named invented people with a room, taste, a temper and a memory. Treat an act
  well in their town and it can return as headliner. Burn one and that city cools.
- FM and albums let a band without a hit single work steadily.
- Fees, crew, amplifiers and expectations grow. Twelve minutes becomes an hour, which punishes a thin act and rewards one
  that learned its trade.

### 4.9 Can you forbid a tour?

**It happened, but through control of the act's life, not through an ordinary record contract.**

- **Phil Spector and the Ronettes, 1966.** Spector ran their label and produced them. He kept Ronnie Bennett off the
  Beatles' American tour, and her cousin Elaine sang in her place. The tour went ahead without its star. He was also her
  partner and controlling, so this is a warning and not a model of normal business.
- **Motown** managed its own acts, so it could decide where they went as their manager.
- I found no ordinary label using a recording contract to stop a tour, and no court order doing it. Period cases I found
  were about recordings. That is an absence of evidence from a short search, not proof.

**Rule** (author's ruling). You ask, pay or complain. **Forbidding a tour outright needs extraordinary legal leverage**, such as
having put the group together yourself:

- **You formed the act**, own its name and employ its members. The manufactured group. You can say no, or send other
  singers out under the name.
- **You manage the act** under a signed contract (§6). Strong, and open to challenge.
- **A studio-dates clause** in a record contract is not a veto. It protects days already booked, and nothing else.

An ordinary record contract never gives a veto, whatever you pay for it. Using real leverage still costs trust. Members may
walk, and then you own a name with nobody in it. You always keep the studio date, the money and the promotion as leverage.

## 5. When the tour comes to your town

A show passing through your home city is an event you can work, even with nobody on it.

- **Get your act on the bill.** Ask the promoter or DJ. A local opener may get little money, a cold crowd and a real chance.
  Follow the headliner's audience, not their fame.
- **Compete.** A big show takes dates and spending from similar rooms that night. It can also send people home wanting more
  of that music. Both are local and temporary, and need separate evidence.
- **Go backstage.** Through a person you know, not a menu. Hear who's unhappy, whose contract is ending, who has a master
  nobody will release in your region.
- **Tamper, or don't.** Talking to a signed act carries the existing legal and reputation risk.
- **Borrow a player.** A visiting musician may sit in at a club or do a quiet session. Contracts, union and fatigue apply.
- **Get to know the road.** The bus driver, the agent's assistant, the bandleader who wants off the road.

Acts must actually be there. `SceneRelationship.TouringGuest` already exists, but only test scenes use it: the game never sends anyone as one.

## 6. Building your own machine

The Motown idea is a **late, expensive business**, not a skill unlock. You need several acts a promoter wants, someone who
knows the work, and money to wait.

- **Management desk.** You guide the act's career and share its income. You also sit on both sides of the royalty argument.
- **Booking desk.** Sells dates and answers to local licence and union rules. Outside agents may stop taking your calls.
- **Preparation.** Rehearsal, movement, clothes, musical director. Good for some acts and suffocating for others.
- **Your own revue.** Bus, band, insurance, wages, promoters. New acts ride on stars. The stars notice.

Taking commission, recouping support and controlling royalties from the same person creates a paper trail. Outside advice
gets more likely, and so does a lawsuit. **A revue may still hire an outside agent.** Motown did.

Impostor groups and disputed names belong here too, through the legal department.

## 7. How it fits together

One owner for each fact.

| Fact | Owner | Work needed |
|---|---|---|
| Skills, ceilings, growth | `Musician`, `MemberAxesService`, `MemberGrowthService` | New axes, work ledger, player cadence |
| Sharpness, voice wear | `Musician` | New sparse state |
| Tightness | Line-up pairs | New state. Keep apart from `MemberRelation` strain |
| Fatigue and personal life | `BandLifeService` | Read real load once per person and day |
| Dates in rooms | `LocalSceneRoomService` | Reuse for club nights |
| Halls, theatres, packages, routes | **New touring service** | Reads the same act diary |
| Agent and manager offers | `ManagerIdentity` | Give agencies books, reach and memory |
| Records in town | `RegionalRecordData`, station and fanbase services | Send people and events, never a direct chart boost |
| Money and paper | Artist wealth, royalty and legal services | Settlement and support terms |
| Road letters | Office mail and staff | Facts from the dates |

- Keep the current week button until dated tours are ready, then convert any unfinished weeks in old saves into plainly
  labelled legacy bookings. Don't invent past dates.
- Player and AI rules must reach the same totals for the same work. Player acts are detailed first because AI acts have no
  dates.
- Lasting fans from live dates use the media following (§14). Purchase-based returning buyers for the player come from
  store and trunk sales (`--player-fanbase`), separate from live work. Don't bolt on another follower count.
- All new chance uses stable keys. A switched-off feature must leave AI-only runs byte-identical.

## 8. Build order

Each phase works on its own and has its own switch.

| Phase | What the player gets |
|---|---|
| **1. Musicians at work** | The signing fault fixed. Live growth for everyone, with the AI half on its own switch. Growth through the year by kind of work. Stagecraft and studio craft. Sharpness, tightness, first before-and-after hearings |
| **2. The rehearsal room** | Writers who improve, on their own switch. Purposeful rehearsal, teachers, session work, voice wear, rest and comebacks |
| **3. Real tours** | Offers, agents, towns, dates, settlement, road letters. The four-week button goes, and managers set the length |
| **4. Working the tour** | Stock, DJs, promo man, contests, support, town ledger, studio conflict |
| **5. The hard road** | Circuits, segregation, bad promoters, safety and refusal. Period review before release |
| **6. Shows in your town** | Visiting acts, support slots, backstage, sit-ins |
| **7. The late sixties** | Regional promoters, strongholds, ballrooms, larger crews, in-house management and revue |
| **8. The rest of the industry** | AI acts use the same outcomes through a cheap estimate. Paired decade test at the end |

Start with Phase 1. It fixes a live fault, needs no tour screen, and gives every later phase something to change.

## 9. How we'll know it works

**Short checks**

- The same person, calendar and seed give the same growth daily, weekly or after save and load.
- A signed and an unsigned act with identical nights learn the same.
- Hours never count twice between dates, sessions and the January pass.
- A rehearsal changes the act that day. New Year's Day changes nothing on its own.
- Two parents with different personalities answer the same offer differently, for reasons the player can hear.
- A gifted writing pair who keep working finish the decade clearly better, and different, than they began. Most writers don't.
- An AI act with a steady year ends December with the same skills whether growth ran weekly or once.
- Sixty club nights teach more playing than sixty package nights. The package teaches more stagecraft per minute.
- Three weeks off beats no rest for an exhausted act. Six months off is audible. Twenty hours of practice mostly repairs it.
- A line-up change lowers tightness by the pairs it breaks. Returning to an old line-up is quicker than starting new.
- Nobody passes a ceiling. Most rough acts don't become stars. Neglect and good care give clearly different bands.
- No exact skill, potential, fatigue or tightness appears anywhere in the player's screens.
- No person is in two places. A cancelled night teaches, pays and promotes nothing.
- A show with no stock sells no copies that day. A sold-out show doesn't move distant cities.
- The label's cash changes only through its own spending and agreed terms.

**Longer checks, only at the end of a phase that changes AI acts**

- 104-week paired runs first. Watch roster survival, act quality, breakups, live income, chart shares and new-hit counts.
- One paired decade at the end of Phase 8, against the usual controls.

**Playtest questions**

- Could you tell a band had improved before the game told you?
- Did you ever agree to a tour you hated, for a good reason?
- Did you ever refuse good money because someone needed to go home?
- Did a tour make fewer than about one demand a week?

## 10. The author's decisions

**Decided, 2026-12-23**

- Tour length depends on what the act's manager wants. No fixed four weeks. The manager's own personality decides, not their
  job or relation to the act.
- Growth happens all year, whenever the work that causes it is done, for AI musicians as well.
- Truly great players are rare: the Jamersons, Hendrixes and Coltranes. Rarer than today (§3.8).
- Forbidding a tour takes extraordinary legal leverage, such as having formed the group (§4.9).
- Rust touches the player's acts only. AI acts wait for Phase 8.
- Segregation: plain facts and the act's own choices, no slurs or graphic scenes. Revisit in the later historical realism
  audit.
- Invented people, agencies and promoters.

- Songwriters improve through writing (§3.9), starting lower to make room. Lennon and McCartney are the model, and as rare as
  the other greats.

**Nothing is left open** for the first phases. Odds and rates are for tuning.

## 11. Phase 1 as built (2026-12-23)

Code: `Systems/MusicianWorkService.cs` (rates, rust, tightness), `Systems/PlayerDesk.MusicianWork.cs` (the daily pass,
hearing comparisons), `MemberGrowthService` (weekly AI shares, craft growth). Checks: `SimTools/MusicianWorkChecks.tscn`.

Differences from the design above:

- Not built: "same songs, less learned" (§3.2, waits for setlists) and reading growth (with Phase 2's teachers and
  session work).
- Tiredness reads the existing yearly fatigue level. **The daily tiredness clock is owed in Phase 2** (author's ruling).
- A signed act with nothing booked keeps the local rooms it had unsigned. A residency is 23 hours a week, a tour week 12.
- Time together is seeded from tenure at about 20 working hours a week. The pair constant was raised from 250 to 800
  hours after the run below, so its tightness column is from the old setting.

104 weeks, seed 1001, AI-only. With both AI switches off, all 142 output files match the code before this phase.

| | control | weekly growth | tenure tightness |
|---|---:|---:|---:|
| Rock slots, year-end Hot 100, 1960 / 1961 | 26 / 24 | 18 / 16 | 25 / 22 |
| Major family chart share, 1961 | .395 | .395 | .434 |
| Album units, 1960 (millions) | 53.8 | 51.9 | 52.6 |
| Run time, seconds (shared machine) | 630 | 711 | 473 |

One seed can't separate the Rock drop from reshuffled dice. Run more seeds before either switch goes on. Roster survival
and live income were not measured (`--calibration` drops those files).

## 12. Phase 2 as built (2026-12-23)

Code: `Systems/RehearsalRoomRules.cs` (tiredness, voice, seriousness, reading), `Systems/PlayerDesk.RehearsalRoom.cs`
(what you can pay for), `WriterSongStock` and `MemberGrowthService` (writers who improve). The buttons are on the act's
card in the Band Room. Checks: `SimTools/MusicianWorkChecks.tscn`.

| Switch | Default game | What it does |
|---|---|---|
| `--rehearsal-room` | on | Daily tiredness, voice wear and colds, rehearsal weeks, teachers, session work, send home. Player acts only |
| `--writer-growth` | on | Finished and recorded songs raise a writer's craft toward a hidden ceiling, for every writer |

- **Seriousness varies by band.** Ambition and reliability set how much a band rehearses unasked: from about .4 to 1.3
  times the usual. It also sets the time played together that an act arrives with.
- A rehearsal week is five evenings at five times the hired-evening fee. A teacher is an eight-week course ($48, scaled
  to the town) for voice, reading or movement. A proud player may refuse.
- Session work needs technical skill .55 and reading .35. It takes two dates a week and teaches studio craft and reading.
  The pay is the player's.
- Reading now improves (lessons, sessions, a little in the studio), toward its own hidden ceiling.
- Writers' growth is counted against the average writer's (author's ruling: make the others weaker). Every week the
  average growth, weighted by how much each one writes, is taken off every writer, so a writer who learns less than the
  rest ends up weaker than they would have been.

Since added: loud rooms (clubs and roadhouses wear a voice faster) and three ways of hearing about an act: what the
takes showed, a hired producer's opinion, and what a booker says about how the act does in the room. They are listed
on the act's card under "What you've heard".

Not built: "same songs, less learned"; pairing a player with a mentor; teaching by producers, publishers or learning
covers; road managers' letters, trade notices and listeners who differ by instinct (§3.6). A writer's *reach* moved to
`ArtistDevelopmentDirective.md`.

104 weeks, seed 1001, AI-only. With default switches all 142 output files match the run from Phase 1. With
`--writer-growth` (one seed):

| Songs finished on the writers' clock, 1960 / 1961 | control | first try (January average) | weekly average |
|---|---:|---:|---:|
| Mean craft | .338 / .348 | .341 / .364 | .337 / .351 |
| Mean hook | .419 / .429 | .421 / .448 | .417 / .434 |

The switch is still off. Self-written hits and one-hit groups have not been judged, nor anything past two years.

**Watch in the end-of-directive 1965 run** (author): how song quality grows. So far it is only 1960 and 1961 from one
seed. Compare mean and top-end hook by year with and without `--writer-growth`.


## 13. Phase 3 as built (2026-12-23)

Code: `Systems/TourRules.cs` (fees, temperament, routing, how a worn song teaches), `Systems/PlayerDesk.Tours.cs` (offers,
answers, dates, money, letters). Switch `--real-tours`, on in the default game, player acts only. The four-week button is
hidden with it on; a road booking already made in an old save runs out as before.

- **Offers** come from the label's records (chart run, regional awareness) and nights already played in a town. Kinds:
  hops, one-nighters, theatre week, teen package (to 1967), country package, college dates.
- **The manager** has six hidden qualities and answers four days later. The player has one say: keep it short, take more,
  stay and record, or object. Once booked, the player can ask them to come home. No veto.
- **Each date** has a town, a fee, a crowd and a set. The act is paid; agent 10%, manager 15%, rooms, food and gas come
  out. A dishonest promoter pays half, and is named the next time. The label earns and spends nothing.
- **Same songs, less learned** is built for tour sets (plays, recency, revival after a long gap). The working week at home
  still has no set list.
- **A letter home** each week and at the end: crowds, short pay, money per head, who is tired or hoarse.
- An act on the road can't rehearse, record, take a booker's night or play home rooms.
- A British act tours British towns only.

Not built: the player bringing offers beyond the existing booker pitch; help paying; support slots; asking for a different
route or a free date; recording on the road; a veto for acts the label formed (§4.9); managers changing over time; lasting
fans from live dates. Stock, DJs and the rest of §4.5 are Phase 4. Fees, crowd shares and odds are untuned.

## 14. Lasting fans from live dates, as built (2026-12-23)

Author's rulings: no flat cut of the crowd. Rooms draw from the demographic cells by kind of venue, hour and season; new
fans depend on how good the night was and how many there didn't already know the act. Followers in a town turn out and
bring friends. Records still matter, but steady work softens the cost of having none out.

Code: `Systems/LiveAudience.cs` (rules), `Systems/PlayerDesk.LiveFans.cs`. Switch `--live-fans`, on in the default game,
player acts only. It adds to the existing media following; there is no second follower count.

- **Who is there.** Census cells weighted by the venue's age pull, the hour, school term or summer, and town or country.
  Their tastes set how well the act suits them.
- **Who is won.** Performance quality, set length, package billing, and fit. The town has a going-out circuit (2% of the
  metro, at least 1,500); those who have seen the act are mostly used up, and come back over about 18 months.
- **Turnout.** A tenth of the followers in reach of a town (more with a hot record), each bringing .6 friends.
- **Silence.** Recent new fans cut the no-record-in-a-year loss by up to 70%.
- **Told in words** in road letters and by home bookers.

Town populations are approximate 1960 metro figures written from memory; check them. All rates are untuned.

Limits: followings exist only for American regions, so a British act wins none. A test tour of 13 one-nighters by an
unknown band won about 80 followers, too few yet to open a launch book (100 copies asked).

**Still to build** (author): a different route or free date, helping pay, support slots, recording on the road (with
Phase 4). Forming an act, and so the veto over one, is for the distant future.

## 15. Route, free date and road money, as built (2026-12-23)

Code: `Systems/PlayerDesk.TourAsks.cs`, part of `--real-tours`.

- **Bring it through** a town within 300 road miles of the route. If granted it replaces the date that costs least extra
  driving. Not for packages or a theatre week. Counts as your say.
- **Leave a date free.** If granted the date is dropped. They only get home that day if a date on either side is within
  250 miles; otherwise it is a night off on the road, and the answer says so. Counts as your say.
- **Pay their way** (rooms, food, gas for the dates left), as a gift or a loan, on an offer or a booked tour. It does not
  use up your say. A promise on an offer is paid only if they go, and makes the manager keener. A gift adds a little
  trust. A loan is repaid from half of what later dates clear. Money not spent comes back.

Not built: charging support to royalties (needs a contract clause), help with a van or equipment, demands as distinct from
requests (§4.2), and collecting a road loan from an act that has left the label.

## 16. Support slots, as built (2026-12-23)

Code: `Systems/PlayerDesk.Tours.cs` (the offer and the night), `Systems/TourRules.cs`, `Systems/LiveAudience.cs`. Switch
`--support-slots`, on in the default game, player acts only.

- **The headliner is a real act.** AI acts have no dates, so the offer takes one with a record in this week's Top 40,
  from the same country, in the same family of music where one is charting (anybody charting otherwise). Picked by the
  offer's own key.
- **The offer** is one to four nights (six from 1966), 20 minutes, within a short drive or in the region where the act
  is moving. The opener gets 40% of what a night would pay them alone, and pays their own rooms and gas. The route goes
  with the bill; a free date can still be asked for.
- **The house is theirs.** 1,200 seats, 2,500 for a Top Ten headliner, more late in the decade. How full it is depends
  on their record's place, not on the opener. The opener's followers still turn out on top.
- **Borrowed crowd.** Who is in the room follows the headliner's audience; how many are won depends on how much those
  people like the opener's own music. A lower-billed set wins 60% of what the same set would win on top of the bill.

Not built: asking for a support slot yourself (with Phase 6), the headliner actually moving on (their dates are not
simulated, so their record can cool before the night), and a package of several acts. Sizes, fees and shares are untuned.

## 17. Phase 4 as built (2026-12-23)

Code: `Systems/PlayerDesk.WorkTheTour.cs`; the controls are on the act's booking order in the Band Room, under the tour.
Switch `--work-the-tour`, on in the default game, player acts only. Checks: `SimTools/MusicianWorkChecks.tscn`.

Each lever is arranged for one date of a booked tour, costs an hour of yours, and takes effect on the night.

| Lever | Cost | What happens |
|---|---:|---|
| Posters and an ad | $20 | A bigger house (+8 points of capacity) and a little awareness. A promoter who isn't honest may paste three |
| Contest tickets | $30 | The town's station says their name: awareness, +5 points on the house |
| Promo man | $45, $20 with a road representative | A promo copy put in the jock's hands. One town a day |
| Interview | none | If the jock has room: rapport, the record serviced, a little advocacy. An extra hour for the act |
| Free hop | none | The same, stronger. More tiring, wears the voice, and after the hearings the station may call it a trade |
| Ship ahead | freight | 25-250 copies on consignment to up to three shops. Unsold copies come back after four weeks, at your freight |

- **The morning after.** Some of the room goes looking for the single (the label's newest, under thirty weeks old). The
  town's shops sell them what they have, and no more. Those sales use up the same counter interest as ordinary sales, so
  the same buyers are not counted twice.
- **Awareness** rises a little in the region from the night itself, by how many came and how good it was.
- **The ledger.** One line a town: how many came, what was arranged and how it went, whether the station plays the
  record, copies in town and how many sold. It stays on the act's file after they're home.
- **A signed studio day** (a producer's date) is kept: the offer says so, and the dates give way, with the day before
  if the drive home is too long. The room bookings you make yourself are on the day, so there is nothing to clash.
- **Recording on the road.** Be in the town the act is in and its rooms open to you. On a show night the date must be
  done by 6 p.m. The session costs the act sleep and voice on top of the road.

Not built: recording the show itself (a live tape or LP), royalty-recoupable tour support (needs a contract clause),
help with a van or equipment, a staff member arranging these for you, and the weekly letter repeating the ledger.
Costs, turnout and buying rates are untuned. The tour screen has been looked at in one screenshot, not played. That look
showed the text lines on the booking order (tour, ledger and rehearsal room) were white on cream; they are in ink now.

## 18. Phase 5 as built (2026-12-25)

Code: `Systems/HardRoadRules.cs` (town-by-town facts, July 2, 1964 legal shift, Black circuit hubs and rooming houses,
ally promoters, sober trouble wording), `Systems/PlayerDesk.HardRoad.cs` (promoter reputation and debt, backing refusal,
integrated-room contract clause, circuit driver, pressuring a date, refusing a bad promoter, chasing payment).
Switch `--hard-road`, on in the default game, player acts only. Controls are on the act's tour order in the Band Room.
Checks: `SimTools/MusicianWorkChecks.tscn`.

- **Who rides the circuit.** Existing acts do not persist `bandEthnicity`, so Phase 5 derives `ActRoadGroup`
  (`General`, `Black`, `Mixed`) deterministically from `primaryGenre` and `artistId` (aligned with `ActNaming`).
- **Town-by-town facts (period review).** All US towns in `ScenePlaceRegistry` (50 places: 31 major cities, 16
  satellites, 3 road places) were reviewed for seating, lodging, policing, invented Black-circuit rooms, and friendly
  rooming houses. July 2, 1964 changes the legal fact; practice shifts unevenly across 1965–1968. All invented rooms,
  rooming houses and promoters remain marked for the later historical realism audit (§10).
- **Pre-decision honesty and zero danger bonus.** Seating, lodging, policing and promoter history appear in the offer
  letter and on the booking order before departure. Playing a segregated room or tight town gives **no** extra fee,
  crowd, awareness, or momentum. Welcoming Black-circuit hub nights do provide warmer houses, honest ally pay, and
  friendly rooming houses ($2/head vs $3/head).
- **Act choices and label choices.** Black and mixed acts can push back on segregated dates on their own. The label can
  **back their refusal** (drops segregated dates, covers cancellation costs on booked tours, raises trust), ask for an
  **integrated-room clause** (more accepted after July 1964), arrange a **circuit driver and rooming houses** (cuts
  overnight-drive wear and trouble risk), or **pressure** a date (costs trust immediately, remembered, zero bonus, and
  a proud act can still walk).
- **Bad promoters and disputes.** `PromoterRecord` (saved in `BandRoomSaveData.Promoters`, keeping `ShortedBy` synced)
  tracks bookings, short pays, defaults (door skipped out), debt owed, and circuit allies. Known bad promoters can be
  refused before departure, and owed money can be chased with `PressPromoter`.
- **Rare, sober trouble.** Zero on safe routes/integrated rooms; low probability under watchful/tight policing, reduced
  further by rooming houses, hubs, and a circuit driver. Plain factual copy only — no slurs, no graphic scenes, no
  punchlines.

Not built: cross-act word-of-mouth promoter blacklists across AI labels, union/AFM permit stops, and the later full
historical realism audit of every town's dates and names (§10). `Musician.ethnicity` is now persisted from
`ArtistManager.GenerateMusician` (zero RNG changes) and read directly by `HardRoadRules.GroupOf` to detect Black, mixed,
and non-Black line-ups (falling back to genre+id for legacy saves where all active members are null).

## 19. Phase 6 as built (2026-12-25)

Code: `Systems/PlayerDesk.ShowsInTown.cs`, saved in `BandRoomSaveData` (`TownShows`, `RoadContacts`, `TownCompetitions`).
Switch `--shows-in-town`, on in the default game, player acts only. Shown under **Shows in town** on the Band Room card.
Checks: `SimTools/MusicianWorkChecks.tscn`.

- **Real touring guests.** Each week real AI acts charting outside the player's city are scheduled through town and
  recorded via `LocalScenePersistenceService.RecordGuestPresence(..., SceneRelationship.TouringGuest, ...)`.
- **Get on the bill.** Ask the promoter to add a roster act to open. Acceptance follows the headliner's audience fit
  (genre family, road contacts, momentum), never just their fame; pays a modest local opener fee, credits
  `WorkKind.OneNighter`, and wins followers via `PlayToCrowd` when `--live-fans` is on.
- **Compete (separate facts).** A big visiting show pulls crowd from similar local rooms while in town (`Drain`) and
  leaves a temporary local `Afterglow` for the following week (`AfterglowDays = 7`).
- **Go backstage.** Never a free menu: requires a real connection (`RoadContact`, local DJ with rapport ≥ .25, or a
  home room booker where a roster act has played). Reads real state — unhappy members, contracts nearing renewal, or
  sides held back in the region.
- **Tamper, or don't.** Backstage pitches to signed acts risk their label finding out (opening a real
  `MatterKind.TwoContracts` legal matter) or, if quiet, build regard with the members.
- **Borrow a player.** A visiting musician can sit in at a club or book a quiet session (`SessionPlayerBooking`).
  Contracts (signed fee premium), union permit fee ($15), and visitor fatigue all apply.
- **Get to know the road.** Meet a bus driver, agent's assistant, or bandleader who wants off the road (`RoadContact`),
  persisted across saves to open backstage doors and help land future bills.

Not built: feeding `TownCompetitionEffect` directly into AI room attendance (kept local/player-side to leave AI-only runs
byte-identical until Phase 8), and multi-city touring itineraries for AI headliners.

## 20. Phase 7 as built (2026-12-25)

Code: `Systems/LateSixtiesRules.cs`, `Systems/PlayerDesk.LateSixties.cs`, saved in `BandRoomSaveData` (`Strongholds`,
`RegionalPromoters`, `Machine`). Switch `--late-sixties`, on in the default game, player acts only. Controls under
**The house machine** on the Band Room card. Checks: `SimTools/MusicianWorkChecks.tscn`.

- **Smooth era change (§4.8).** `EraProgress` ramps smoothly from mid-1964 through 1969 (zero New Year's Day jump):
  packages thin gradually, `TourKind.BallroomWeekend` appears from late 1965, set lengths grow toward an hour (punishing
  thin acts), crew/amp costs grow per date, and album acts can draw offers without a hit single.
- **Regional promoters & strongholds.** Named invented promoters with room, taste, temper and memory
  (`RegionalPromoterStanding`). Good nights build `TownStronghold` standing (3 = friendly town, 6 = stronghold) and
  goodwill; burning a promoter cools that city.
- **Your own machine (§6) & tour veto (§4.9).**
  - **Management desk** ($2,500, 3+ active acts): 15% commission and real `VetoTour` leverage (at a trust cost), while
    sitting on both sides of royalties periodically triggers real `MatterKind.Audit` legal demands.
  - **Booking desk** ($3,000, 3+ acts): lowers agent cut to 4% (`InHouseAgentShare`) and introduces `AgencyFrost`
    cooling outside offers.
  - **Preparation program** ($1,500 + $45/wk): Motown ITMI-style polish — helps receptive acts grow stagecraft/tightness;
    proud acts (`ego > .65`) lose trust.
  - **Own revue** ($4,000 + $120/wk, 4+ acts): bus, insurance and wages; openers ride on the star (trust strain); may
    still use an outside agent.
  - **Impostor groups**: hot acts occasionally spawn a `MatterKind.RivalUnit` legal matter.

Not built: manufactured groups formed from scratch by the label (deferred from §4.9), and AI labels operating their own
in-house machines (waits for Phase 8).

## 21. Phase 8 as built (2026-12-25)

Code: `Systems/AiTouringService.cs`, wired into `BandLifeService.OnWeek` behind `--ai-touring` (`BandLife.AiTouring`).
On in `SimulationArguments.cs` (alongside `--ai-live-growth`, `--ai-line-up-tightness`, and `--writer-growth`). Checks: `SimTools/MusicianWorkChecks.tscn` (`AiTouringChecks`).

- **Weekly outcome estimate (`AiTouringService.EstimateWeek`).** Reuses the trailing-year `roadLoad` already built
  by `BandLifeService.OnWeek`. Bookings use keyed draws and leave the shared random stream untouched.
  - Fee bands via `TourRules.NightFee(heat, year)` (1960 / 1965 / 1969).
  - Late-sixties crew costs via `LateSixtiesRules.CrewCostPerDate` and `TourKind.BallroomWeekend` from 1966 for charting acts.
  - Circuit rooming-house lodging rate (`HardRoadRules.RoomingHousePerHead`) for Black/mixed acts pre-1966; no danger bonuses.
  - Stores each member's net road pay in `roadPayThisYear`. January replaces estimated club pay with that amount, keeps dated earnings and clears the balance.
  - Bounded regional awareness lift (`<= 0.012`/week) only when the act has an active record inside 30 weeks (touring multiplies a record, never replaces one).
- **AI rust & recovery (§10).** `IdleRoadLoad` matches `MinTouringRoadLoad` (`0.15`). Unsigned, non-seeking ("held") AI acts
  sit at `BandLifeService`'s `0.08` floor with no live hours; when they also have no active releases, they are idle and
  accumulate rust via `MusicianWorkService.EndDay`. Signed acts, seeking acts, and acts with active releases stay working.

### Paired decade test (not yet run — run when the machine is free)

Compare baseline vs AI touring (and combined AI live growth + tightness + touring) on two seeds (e.g. `1001`, `2002`)
watching roster survival, act quality, breakups, live income, chart shares, and new-hit counts:

- Control: `--default-simulation-profile --seed=1001` (with `--ai-touring` off)
- Treatment A: `--default-simulation-profile --ai-touring --seed=1001`
- Treatment B: `--default-simulation-profile --ai-live-growth --ai-line-up-tightness --ai-touring --seed=1001`

Also watch `--writer-growth` mean and top-end hook by year as noted in §12.

### Earlier title-paths runs with `--ai-touring`, 2026-12-25 (seeds 1001, 2002, no paired controls)

These observations come from `tour10-1001` and `tour10-2002` on the merged game before the booking and fee changes below.

- Road pay now waits for the January pass and replaces the assumed club nights; it had been paid on top of them.
- **Not ready for default: top road pay is far too high.** At the end of 1969, last year's live pay per person was $113-128k at the
  99th percentile, about $800k at the 99.9th and $1.2-1.3M at most. `HeatOf` gives any act that ever had a top-ten hit the top fee for
  life, and `EstimateWeek` books a signed act for at least 1.5 nights a week, all 52 weeks. Heat should fade with time since the last hit.
- 1960-62 totals against six earlier runs without touring: breakups, departures, studio-only exits and ultimatums are inside their range.
  New substance users are above it (92 and 82 against 63-72), which fits the extra money.
- Rust did not reach AI acts while `IdleRoadLoad` was `0.05`; raised to `MinTouringRoadLoad` (`0.15`) so held acts at `0.08` with no releases accumulate rust.

### Booking and fees, 2026-12-25 (after the two decades above)

- **Bookings replace load.** `AiTouringService.Book` decides each week: a tour, a summer package, weekends near home or nothing. It reads the
  act's draw, a record just out, the season, the genre, the members' ages and the manager's hunger and care. Road load only says whether
  the act works at all. Nothing here is a sourced nightly count; the shapes follow [TouringResearch.md](TouringResearch.md) §3-§4.
- **No hit is for life.** `TourRules.Draw` (0 to 3) takes the larger of current buzz (hit clocks halving every 39 weeks, or a record on the
  chart) and renown (recognition, which fades), plus a little of the other. Player offers use the same rule.
