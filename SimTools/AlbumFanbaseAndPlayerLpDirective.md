# Albums: a public that remembers, and LPs you build yourself

Status: 2026-12-24. Research and design only. Nothing here is built, and no simulation was run for it.
Statements about the code come from reading it. Measured numbers are quoted from earlier repo documents. Numbers marked
*(proposed)* are starting points to screen, not history. Author rulings so far: both the player's and the AI's LPs get a
track listing (§5). Open questions are in §12.

## 1. The idea

**A 45 is a song somebody wanted. An LP is an act somebody trusts.**

The singles work gave each act a public: people in real places and age groups, who come back after a good record and drift off
after a bad one. An LP costs four times as much, so that public should matter more there. Today it hardly exists, and the
player can't make an LP at all.

Five rules:

1. **One act, one public.** The people who buy the LP are the same people who bought the 45. No second fan pool.
2. **The format changes who buys.** Rock and roll's youngest buyers bought 45s. Adults and serious listeners bought LPs.
3. **An LP is judged as an LP.** One hit and eleven fillers sells once, and the buyer remembers.
4. **The player and the AI use the same rules** for appeal, buyers, memory and cost.
5. **You can always read the back of the sleeve**, yours or a rival's.

## 2. "Albums have no fanbase": what is true today

Mostly true. LPs do have two partial stand-ins, and they matter because a new system laid on top would count the same people twice.

| | Singles | LPs |
|---|---|---|
| Returning buyers by region and age (`ArtistFanbase`) | Yes, AI and player | **None.** The gate is `format == Single` |
| Buying teaches the public (recruit, retain, disappoint) | Yes | **No** |
| Knows / likes / fan / die-hard (`FanAttachment`, `AudienceLedger`) | Yes, AI only for the lower rungs | **No** |
| Age, sex and place response (`DemographicCells`, `CellExposure*`) | Yes | **No.** LP demand is region × genre |
| Memory of what the act sounds like (`ActExpectations`) | Catalogue and regional listeners | Catalogue only. LP buyers teach nothing |
| Media followers' launch orders (`MediaFollowerDemand`) | Yes | **Yes**, over three weeks |
| Recent singles buyers lift the LP (`--act-lp-audience=0.5`) | n/a | **Yes**, youth-weighted, no ages, LP buyers excluded |

The two stand-ins have known faults:

- **The ages are backwards.** At 1964 clearing rates, a young follower was about twice as likely to end up with the LP as with the 45
  (7.1% against 3.7%, `FanbaseEfficacyEvidence.md`). Period buyers of rock and roll did the opposite (§3).
- **The buying stops dead.** Follower orders clear 50/30/20 over three weeks, then end. Youth hit LPs then chart for a median
  of 3 weeks, because followers are 78-92% of their launch sales.
- **Neither one learns from the LP itself.** A great album and a cheap cash-in leave the act's public nearly the same.

## 3. What the period says

### 3.1 The best source: Columbia's own buyer survey, fall 1961

[NORC Report 85](https://www.norc.org/content/dam/norc-org/pdfs/NORCRpt_85.pdf) (Ann Brunswick, June 1962) interviewed a national
urban sample of people who had bought a record in the past year, for Columbia Records. I read the summary and the main buying,
influence and equipment chapters from the scan, not all 133 pages. The repo hadn't used it before.

**Who bought any record in the past year (Table 1)**

| Age | 12-15 | 16-18 | 19-22 | 23-34 | 35-44 | 45+ |
|---|---:|---:|---:|---:|---:|---:|
| Bought one | 36% | 47% | 32% | 31% | 20% | 11% |

**What each taste group bought in three months, mostly July-September 1961 (Table 7, records per buyer)**

| | All | Pop | Rock and roll | Pop + rock | Broadway | Jazz | Country | Religious | Classical | Folk |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| LPs | 2.64 | 3.25 | **0.54** | 2.00 | 3.46 | 3.32 | 1.35 | 2.75 | 4.03 | 2.72 |
| Singles | 1.77 | 0.76 | **3.28** | 2.98 | 0.30 | 1.89 | 3.15 | 1.67 | 0.15 | 1.36 |

Weighting the groups by their size (my arithmetic), the two rock groups bought about **46% of the singles and 17% of the LPs**.

Other findings that shape the design:

- **Most people wait.** 55% usually wait before buying a record they want, mostly for money. Only about a third of the rock,
  pop + rock, religious and folk groups go out soon. The three-week cliff in §2 is wrong for exactly these buyers.
- **An act's reputation sells to some tastes more than others.** Ever bought on reputation: classical 78%, pop 68%, folk 68%,
  jazz 63%, country 57%, pop + rock 51%, rock 43%. The report says the rock group follows the style more than the performer.
- **Hit lists work the other way round:** rock 47%, pop + rock 48%, pop 15%, classical 12%.
- **How they heard it:** radio 78%, someone in the family wanted it 69%, a friend's house 54%. 60% listened in the shop first.
- **The cover sold very little:** 7% had ever bought a record because they liked it.
- **Hits were the smaller part.** Non-hit LPs outsold hit LPs about 3.5 to 1 (2.05 against 0.59 per buyer).
- **Stereo:** a third of buyers owned a stereo player, but only a fifth of the rock group.
- **Price:** 37% of LP buyers usually paid $3.01-4.00. 17% usually paid $2 or less.

Limits: urban homes only, self-reported, one summer, and no table of LPs by **age**. The report warns that rock buyers
probably under-reported. Its LP-to-singles ratio shouldn't be used as a national unit ratio. Some groups are small (rock 73, folk 44).
I found no source giving LP purchases by age for 1958-65, so an LP age curve must be fitted and labelled as such.

### 3.2 How LPs were made and what they earned

- **The hit came first.** Collecting singles with new material was a normal route. An album planned around an advance single was the
  exception in the early sixties (`AlbumReleasePracticeResearch.md`).
- **It could be quick.** The first Beatles LP was both sides of two singles plus ten songs
  [cut mostly in one day](https://www.udiscovermusic.com/stories/history-one-day-beatles-record-please-please-me) in February 1963. That's a famous case, not an average.
- **Four songs in three hours** was the working norm on union dates, by one player's
  [recollection](https://www.hamilton.edu/documents/Episode17Transcript.pdf). I didn't find the contract text.
- **Sides had shapes.** *Going to a Go-Go* (1965) puts
  [four hit singles in a row](https://bestclassicbands.com/smokey-robinson-miracles-going-to-a-go-go-album-review-8-20-24/) at the top of side one. This is an example, not evidence that order sold copies.
- **Most lost money.** The 1965 RIAA survey of 1,603 popular LPs: 48.8% sold under 4,000, 61.7% under 8,000, 61% lost money, breakeven 7,800,
  about 0.4% reached a million (`RIAA-1965-LP-sales-research-notes.md`).
- **Per copy, same survey:** the company took in $1.818. It paid $0.45 to manufacture, $0.24 in song royalties and $0.15 to the artist.

Not found: a sourced early-sixties jacket cost for a small label, its minimum jacket run, or a safe playing time per side.

## 4. Part A: the act's public learns to buy LPs

### 4.1 One public, three kinds of buyer

`ArtistFanbase` already holds returning buyers by region, taste segment and birth cohort. Split each cell's heads into three groups that
don't overlap:

- buys the act's **45s only**
- buys the act's **LPs only**
- buys **both**

The total is still "fans", under the same 20% cap, so nobody is counted twice and `AudienceLedger`'s nested
knows / likes / fan / die-hard counts keep working. Old saves load every existing fan as 45s-only.

Movement is by purchase. A 45s-only fan who buys the LP becomes "both". A stranger who starts with the LP becomes LP-only, which is how
jazz, folk and adult pop acts can have a real public without a hit single.

### 4.2 Who answers an LP

For each cell, the chance of buying this LP is the product of:

1. **Relationship.** Both > LP-only > 45s-only > likes > knows. Weighted by taste, since reputation matters most in classical, pop and folk
   and least in rock (§3.1).
2. **Age.** A new LP curve, separate from the singles curve. Fit it so the taste groups land near Table 7, and mark it *fitted*. By 1967 it should
   lean younger. The rate of that shift needs its own source.
3. **The record.** Existing LP appeal from `AlbumModel`. No second appeal score.
4. **What they already own.** A fan who has the 45s gets less from a hits package. A casual buyer gets more.
   This must share its input with `HitPackageDemand`, which already rewards hits.
5. **Hearing it.** The cell's existing "knows" exposure. A radio hit carries the LP's name with it. Singles airplay isn't LP airplay before FM.

**When they buy.** Replace the three-week cliff with a wait that depends on age and income: adults mostly in the first month, teens
spread over about a season *(proposed: half by week 4 for adults, week 7 for teens)*. The total is unchanged. Only the timing moves.

### 4.3 What an LP teaches them

- **A strong LP** (good on average, not just at its peak) recruits and keeps LP buyers. Use the stored `bodyOfWork` and track mean.
- **A hit with filler** still sells to strangers, but its buyers cool on the act's *next LP*. They can stay loyal to its 45s.
- **A hits package** recruits newcomers and teaches almost nothing about where the act is going.
- **A live LP** counts for the kind of act that is good live. Tie to the touring work, not to a generic bonus.
- **A change of sound** is remembered through `ActExpectations`: LP buyers join the regional listener record, weighted by copies.
- **Crossing over.** A new LP fan hears the next 45 as someone who knows the act, not as a guaranteed singles buyer.

Disappointment is per format, and recovery uses the same half-life as singles (104 weeks) until evidence says otherwise.

### 4.4 Replace, don't stack

When the new switch is on, for LPs only:

| Existing piece | What happens |
|---|---|
| Follower LP launch orders | Off. A media follower with no purchase history counts as "likes", then buys through §4.2 |
| `--act-lp-audience` and its net credit | Off. It estimated the 45s-only group, which now exists |
| `--act-lp-audience-net-credit`'s guard | Keep the principle: an LP bought by singles fans mustn't also give full career credit for new reach |
| `HitPackageDemand` | Keep for casual buyers. Remove its fan part |
| `AlbumSimulator` awareness and conversion | Keep, as the casual lane only |

**Fan purchases displace casual LP purchases** through the existing `ConserveAlbumIntent`. This matters because the LP purse
limits only 19-42% of region-weeks (Phase 4 notes), so unconserved fan demand would simply enlarge the LP market.

### 4.5 The AI

- AI acts use exactly the same three groups and the same learning.
- An AI label may forecast from what it could know: its own sales by region, returns, how the last LP held up. Never from the hidden fan table.
- Two existing traps: the debut LP forecast runs about three times too low, and the profit gate decides how many LPs Majors issue.
  If forecasts change in the same step as demand, we won't know which moved the chart. So demand first, forecasts later.

### 4.6 What the player sees

Words, tied to real counts, in the same voices as today:

- The dealer: "They keep asking if she's got a long-player."
- After a weak LP: "Two of them brought it back. They still play the 45."
- On the act's page, a line on who buys them: "Mostly kids, mostly 45s, strongest around Detroit."

No bars, no percentages, no "LP fans: 4,210".

## 5. The back of the sleeve: track listings for everyone

**Ruled: needed for both player and AI LPs. No UI shows LP tracks today.** The act's page lists an LP's writers, but not its songs.

This comes first in the build order. It's small, it stands alone, and it makes the rest visible.

**Where it opens.** One shared widget, reached from the LP chart's detail panel (`ChartDetailPanel`), the act's
discography (`ArtistDetailPanel`), and the player's own catalogue. The LP builder (§6) reuses it as its working sheet.

**What it shows.** Only what a jacket or a shop would tell you:

> **SIDE ONE**
> 1. Title (writers) 2:21 · *the single, No. 7 last spring*
> 2. Title (writers) 2:40
>
> **SIDE TWO** …
>
> Label · mono or stereo · produced by … · hits collection / recorded live, where true

No quality scores, for rivals or for you. A rival's LP shows nothing until it's out. A cover can be credited to its writers, and the act that had
the hit is named only if the game holds that fact. Clicking a track that was a single opens that single.

**What the data needs**

| Need | Today | Change |
|---|---|---|
| Titles, writers, song and master ids, single link, peak | On `AlbumTrack` | None |
| Running order | Missing. Tracks sit in two lists: reused singles, then new cuts | Add an order and a side to each track |
| Time per song | Missing. Only a total for the LP | Reused masters use their own time where known. Others share the LP's total by a keyed draw |
| Order after a promo single is lifted | The track is moved between lists and rebuilt as a new object | Copy its order, side and time across |
| Old LPs after they leave the market | `ActRelease` keeps master ids, not titles | Save a compact listing: title, writers, side, time, single link |
| Soundtracks and cast albums | Created with no tracks at all | Show the film or show instead. See §12 |
| LPs from before January 1960 | Only a title and chart line | "Track listing not on file" |

**AI running order.** A plain rule: hits early on side one, a strong cut to open side two, a slower or longer one to close. Keyed on the album id, so it draws
nothing from the shared random stream. Existing saves can work out their order on load by the same rule. Order and times are display facts
here and must not change a sale.

## 6. Part B: the player builds an LP

### 6.1 What stops it today

There is no path at all. Every master prints as a single. Releasing a 45 takes both masters off the shelf, and the B-side's full record
is dropped. Pressing, trunk sales, shops, jukeboxes and prices all assume a 45. If an LP did reach the settlement, it would book the full
$3.98 list price as income, cost nothing to press and pay no song royalties.

### 6.2 The tape vault

The first job is a **vault**: every finished master you own, kept for good, with its song, act, session, time, writers, producer points and
where it has been issued. Releasing a 45 marks both sides as issued. It no longer destroys them. The vault is also what a reissue, a licence deal and the legal
department's "use of a master" clause need.

Old saves rebuild what they can from released records and the B-side snapshot. A side that can't be rebuilt is listed as "tape lost"
and can't be used.

### 6.3 Making one, start to finish

1. **Open an album job** for an act. Give it a working title. No money is spent.
2. **Fill the sheet.** Drag in issued sides, shelf masters and blank lines for songs still to be cut. The sheet is the §5 listing.
3. **Cut what's missing.** Sessions already exist. Add a longer booking that suits album work: more songs, fewer takes each. The trade-off is the
   one the studio already has, so no new skill or bonus is needed.
4. **Set the sides.** Order the songs and split them. The sheet adds up each side's time.
5. **Dress it.** Title, front, back notes, mono or stereo.
6. **Press it, date it, ship it.** Same desk, plant and calendar as a 45, with LP prices, quantities and delays.
7. **Pick a plug cut, or don't.** Send one track to stations, or lift it as a 45. Never required.

It should be possible to abandon the job at any point and keep the tapes.

### 6.4 The kinds of LP

Not a menu of types with modifiers. The kind is read from what you put on it, using the AI's existing definitions
(`LpAssembly`: Ordinary, HitLed, GreatestHits).

| What you put in | What it is | The catch |
|---|---|---|
| Hit, its flip, eight new songs | The ordinary early-sixties LP | Fast and cheap. Filler is remembered |
| Mostly new songs | A studio LP | Sessions cost real money before a cent comes in |
| Three or more real hits, enough sides | A hits package | Almost free. You can do it once in a while, and fans already own it |
| Tape from a good night | A live LP | Needs the touring work's live recording, not built yet |

**Limits** *(proposed)*: 8 songs minimum, 14 maximum, one act per LP in the first version, no song twice. The AI cuts 9-13. The same reuse
limits and 104-week gap between hits packages apply to the player as a warning and a market result, not a locked button.

### 6.5 Does the order matter?

A little, honestly and for both sides:

- **The first cut on side one** is what a shop or a DJ tries first. 60% of buyers had listened in the shop. Its strength gives a small nudge to shop
  and station trial *(proposed: at most ±4% of casual demand)*.
- **Everything else is taste.** Voices, the producer and the act can have opinions. There is no hidden best order and no score.

If this is built, AI LPs get it in the same step, with its average effect set to zero. Otherwise the whole LP market shifts.

### 6.6 The jacket

7% of buyers had ever bought for the cover. So the jacket is mostly expression, cost and lead time, with a small effect in browsing shops. It uses
the existing `packaging` value. A cheap one-colour front with a stock back should be a respectable choice for a small label.

### 6.7 What the act thinks

- Cutting an LP is something most acts want. Being skipped, or being handed eleven covers, is something they remember.
- Creative control applies to songs, order and title through the existing refusal rules.
- Using old tapes may need consent, and producer points already split album money by track.
- **An LP must count toward the contract in a defined way.** Today's deals count single sides. See §12.

## 7. The money

One worked copy, using the 1965 survey and current AI plant costs:

| Per copy | |
|---|---:|
| Company receives (survey average) | $1.82 |
| Pressing | -$0.40 |
| Jacket *(assumed; the AI's cost runs up to $0.22)* | -$0.15 |
| Song royalties, 12 songs at 2¢ | -$0.24 |
| Artist, before recoupment (survey average) | -$0.15 |
| **Left for sessions, freight, returns, promotion and rent** | **$0.88** |

At $0.88, a $2,000 LP needs about **2,300 sold copies** just to cover its sessions. That's a real gamble for a small label and a
good reason to start with a hit and some shelf tape.

**Needed before any player LP can ship:**

- An LP price ladder: list $3.98 mono, $4.98 stereo, with distributor, dealer and one-stop prices to match. Copying the 45's
  ratios gives a dealer price near $2.56 *(proposed; needs a source)*.
- Income at the price actually charged, never list, in every channel: wholesale, trunk, counter and the act's gigs.
- Artist royalty on the contract's own basis.
- **Song royalties per track,** to each song's owner. Songs you control pay you. A cover on an LP is cheap to cut but not free.
- LP pressing, jacket, setup and freight. Minimum run 500, matching the AI plant.
- Returns. An LP coming back costs four times what a 45 does.
- Mono and stereo as **one title with two stocks**. Mono only is a fine first version. Stereo grows through the decade and is all that's left from 1968.

**Out of bounds for LPs:** jukebox operators, record hops and anything else that is truly about 45s. Trunk and shop sales are fine, in small numbers.

## 8. Saves, fairness and history

- New save fields: buyer kinds per fan cell, LP listener memory, vault, album jobs, LP stock and prices, running order, archived listings.
- Every behaviour has a switch, and off is byte-identical. Suggested names: `--lp-track-order`, `--lp-act-public`, `--player-lps`.
- All draws are keyed. No shared random draws.
- `AlbumModel` stays the only place an LP's appeal is worked out, for both sides.
- The player gets no free launch stock, reviews or awareness. The AI gets advance follower stock today. That advantage ends with §4.4.
- `--player-lps` can be on with `--lp-act-public` off, and the reverse. Neither half waits for the other.

## 9. Build order

| Phase | What | Player notices |
|---|---|---|
| **1. The back of the sleeve** | Order, sides, times, archive and the shared listing, for AI LPs first | Every LP on the chart can be opened and read |
| **2. The vault** | Issued sides kept, B-sides included, save rebuild | A shelf of everything they own |
| **3. LP money** | Prices, pressing, jackets, per-track royalties, returns. Checks only, nothing ships | Nothing yet |
| **4. The player's first LP** | Jobs, sheet, sessions, mono, press, ship, plug cut | They can make an LP |
| **5. The public, watching only** | Three buyer kinds recorded for player and AI, buying nothing extra | Nothing. We read the data |
| **6. The public buys** | §4.2-4.4, replacing the stand-ins, for AI and player together | LPs sell to people who know the act, and the next one depends on this one |
| **7. The AI learns from it** | Forecasts and LP planning read each label's own sales | Rivals make better choices about LPs |
| **8. Depth** | Hits packages for the player, lifted singles, stereo, opener effect, consent, live LPs when touring is ready | More kinds of LP |

Phases 1-4 are the player's half and don't touch the AI economy. Phases 5-7 do, and need the screens below. I'd build 1-4 first: they deliver what you
asked for soonest, and phase 6 can be judged against a player who has LPs to sell.

## 10. How we'll know it works

**Checks (fast, every phase)**

- Off is byte-identical. Save, load, and continue matches an unbroken run.
- Buyer kinds never overlap and never pass the cap. Fans displaced equal fan LP copies bought.
- Every LP has each track exactly once, in order, on a side, and the times add up to the total. Still true after a promo single is lifted.
- A 45's two sides survive release, are usable on an LP, and pay the right people.
- A 12-song LP books the price charged, twelve song royalties, pressing and jacket. The cash moves once.
- The same LP by a player act and an AI act has the same appeal, buyers and memory.

**Screens (phases 5-7).** Paired seeds, 104 weeks first. Top 10 shares need 8 seeds. The decade A/B waits until the branch ends.

| Measure | Target | Source |
|---|---|---|
| Rock and pop + rock tastes' share, 1961 | About 46% of singles, 17% of LPs. Read as a direction, ±10 points | NORC, my weighting |
| Teen follower: LP against 45 | The 45 is more likely, clearly | NORC. Today it's reversed |
| Popular LPs under 4,000 / 8,000 copies, 1965 | 48.8% / 61.7% | RIAA |
| Million-selling LPs, 1965 | About 0.4% | RIAA |
| Youth LPs in the 1960 / 1961 top 50 | 14 / 16 | Repo target |
| Median chart run, youth hit LPs | Clearly above today's 3 weeks | Timing change in §4.2 |
| Total LP units | Within 2% of control in phase 6 | Conservation |
| Big-5 Top 10 share, 1961 | Near 20.6%. The earlier audience trial pushed it to about 30% | Repo target |
| Second LP after a weak first | Sells less than after a strong first, to the same act's fans | The point of the feature |

**Stop and rethink if** total LP sales rise, if Majors gain Top 10 share, or if a hit single alone still decides the LP.

## 11. Main risks

1. **Counting people twice.** The biggest one. §4.4 exists for this.
2. **The rich get richer.** Album success feeding singles careers has caused trouble before. The credit guard stays.
3. **No age data for LPs.** The curve is fitted to taste groups. It could be wrong in ways the chart won't show.
4. **Saves grow.** Two more counts per fan cell, plus listings for every old LP. Measure late-decade save size and week time in phases 1 and 5.
5. **The hits package as free money.** Nearly no cost, for the player who has three hits. Fan ownership (§4.2) has to bite before phase 8 offers it.
6. **A long form.** Twelve songs could become twelve chores. The sheet should open already filled with a sensible suggestion the player can change.

## 12. Questions for the author

1. **Build order.** Player's LP first (phases 1-4), then the public? That's my recommendation.
2. **Contracts.** How should an LP count toward what an act owes? I'd count new songs only, so old singles can't pay off a deal twice.
3. **Various-artists LPs.** A label sampler or a package-show LP is period-true. In, later, or never? I'd say later.
4. **Soundtracks.** Leave them as "music from the film", or invent song titles for them? I'd leave them.
5. **Order effect.** Small nudge from the opening cut (§6.5), or no effect at all? I'd ship it with none and add the nudge in phase 8.
6. **Jacket art.** Painted fronts like the portraits, or typeset sleeves from a few period layouts? This sets most of the art cost.

## 13. Still to find out

- LP purchases by age. Billboard's early-sixties market-data issues and the articles cited in
  [Keightley 2004](https://doi.org/10.1177/0163443704042258) are the best leads.
- Distributor, dealer and one-stop LP prices around 1960-65.
- What a small label paid for 500-1,000 jackets, and how long they took.
- How long a side could run before the plant complained.
- The rest of NORC Report 85, especially the collections chapter (LPs against singles owned, by taste).
