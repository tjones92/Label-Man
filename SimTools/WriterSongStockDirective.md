# Writer song stock: songs belong to writers, and writers run dry

Directive, 2026-12-01. Branch `player-experience` (uncommitted working tree on top of `a48f7f4`). Builds on
`SimTools/ArtistSongwritingHandoff.md` (Astra's investigation: read it first) and `SimTools/AstraGroupFandomHandoff.md`.
Recount script: `SimTools/audit_artist_songwriting.py`.

## 1. The problem and the author's decisions

A playtest found opening youth groups charting far longer than 1950s groups did. Fan-side fixes were tried and
rejected:

- **Group fans were not less loyal as such** (author). The Four Seasons, Beach Boys, Supremes and Beatles brought back
  bigger crowds than solo stars. `--group-fandom-decay` (Systems/GroupFandomDecay.cs) stays opt-in as a diagnostic.
  On seed 1001 it cut the groups' 1960 launch momentum (0.56 → 0.42) but left their 1961 Top 10 run intact. Never adopt it.
- **The cause is supply.** In the sim a strong writer produces near-identical .93–.97-hook originals indefinitely, and a
  deadline can conjure one on demand. Historically, most groups' self-written hit was a one-off: their best song, often
  polished for years, with nothing as good behind it.

Author decisions:
1. The mechanism is **per writer, not per act type**. No group penalty. Strong solo writers (Anka, Orbison, Sedaka,
   Shannon) and the rare strong group writer (Smokey Robinson, Curtis Mayfield, Bob Gaudio, Brian Wilson) must still sustain.
2. Songs belong to **writers (people)**, so the coming group-breakup mechanic can let a departing member take their
   unrecorded songs and future output. That mechanic is out of scope here, but the data model must support it.
3. Closures and outcomes are earned. No taxes or hand-tuned handicaps.
4. Start with **short runs**. Use 104 weeks as the default A/B horizon, and run a decade A/B only at audit end.

## 2. Historical targets

Writer credits come from the author's hand tally (Claude, 2026-12-01) over every Top 10 entry in
`SimLogs/historical-hot100-1960-64/hot100_weekly.csv`. About ten credits were web spot-checked. A co-write with a
producer or label owner counts as self-written when a performing member is credited. A song by the label owner or
producer alone counts as outside. Duos, folk trios, orchestras and solo singers billed "with" a backing group are
excluded from groups. These are working benchmarks, not a published series. Section 9 lists every record.

| Youth-group Top 10s | 1960–61 | 1962–63 | 1960–63 |
|---|---|---|---|
| Hits | 35 | 53 | 88 |
| Self-written | 15 (43%) | 15 (28%) | 30 (34%) |
| New song from outside writers | 9 | 33 | 42 |
| Cover, standard or traditional | 11 | 5 | 16 |
| Self-written hits by acts with only one career Top 10 | **10 of 15** | 4 of 15 | 14 of 30 |
| Groups with ≥2 self-written Top 10s in the period | 1 (Midnighters, 2) | 2 (4 Seasons 3, Beach Boys 3) | |

Solo acts, 1960–61: 150 Top 10s, **40 self-written (27%)**. **19 of the 40 came from 7 repeat self-writers**
(Anka 4, Orbison 4, Sedaka 3, Robbins 2, Cramer 2, Shannon 2, U.S. Bonds 2). Solo self-writing is concentrated in
repeat acts. Group self-writing in 1960–61 was mostly one-offs. By 1962–63 a few sustained group writers appear before
the Beatles (4 Seasons, Beach Boys, Miracles, Impressions), alongside a professional girl-group and Brill Building wave.

Sim, from Astra's recount of `gfd104-on-1001`, `ast104-grp-1001` and `ast104-grp-1002` (104 weeks):

| | History 1960–61 | Sim (three worlds) |
|---|---|---|
| Youth-group Top 10s self-written | 43% | 19%, 29%, 32% |
| …of those, by acts with one Top 10 in the period | 10 of 15 | 3/17, 6/25, 9/20 |
| Groups with ≥2 own Top 10s / most by one group | 1 / 2 | 4/5, 6/4, 3/3 |
| Solos with ≥2 own Top 10s / most by one solo | 7 / 4 | 7/5, 5/7, 3/3 |
| Solo Top 10s self-written | 27% | 38%, 32%, 20% |
| Opening youth-group stars, own / all Top 10s | (n/a) | 10/13, 9/13, 7/11 |

Read: **group self-written hits are too few overall, and they go to the wrong acts.** Solo concentration is
roughly right. The target is to move group self-written hits from repeat hitmakers to one-off acts without suppressing
originals. A blanket cut would make the share column worse.

Caveats: 35 and 53 records are small samples. The sim's "one Top 10 in 104 weeks" is looser than a whole career with
one Top 10. Sim act type is unknown for ~900 records a world (Astra's bounds are in the handoff, §"How widespread").

## 3. What the sim does now (verified)

See the handoff, §"Why the AI can do this", for full references. The load-bearing points:

1. **No spread.** `BuildArtistWritten` ([SongMaterialSelectionService.cs:231](../Systems/SongMaterialSelectionService.cs)):
   noise is `(StableUnit − .5) × .10`, i.e. ±.05. Composition hook = `.85 × (craft + noise) + .15 × performance` under
   `--artist-written-hook-scale`. A .95-craft writer centres on .935 every time. Issued originals 1st → 4th:
   .772 → .764 (77 acts).
2. **Group craft is inflated by max-of-members.** `ArtistWriterCraft` = `.6 × songwritingAbility + .4 × max(member
   creativity)` over **every** member, including inactive or departed ones ([:585](../Systems/SongMaterialSelectionService.cs)).
   A 3–6 member group draws its best creativity from 3–6 rolls. Opening star selection weights writing at 35% of base
   quality, so it picks those groups.
3. **Songs on demand.** A deadline can choose `record-own-session`
   ([CompetitorManager.ProjectJudgement.cs:73](../Systems/CompetitorManager.ProjectJudgement.cs)). This forces an
   artist original straight from `BuildArtistWritten`, with no shortlist song needed, and bypasses
   `--self-writing-craft-gate`. In the main world it produced 28 of 52 own Top 10s; the shortlist produced 23.
4. **The AI shortlist has no shared stock.** `AiRepertoireService` seeds and refreshes own candidates from the same craft
   equation, with no per-writer depletion. The cap of 8 limits what is visible at once, not career output.
5. **The player's song loses its identity.** A scouted live original or a desk draft is re-minted at print
   (`song_orig_<recordId>`) with a fresh hook from act craft. The player cannot sign an act for *that* song.
   "Write a New Song" costs 4 desk hours, has no cooldown and draws hook `.70 × ability + U(−.18, +.28)`.
6. **Construct-before-choose.** The weighted chooser builds an artist original *before* knowing which source wins, and
   `CompositionCatalogService.CreateArtistOriginal` registers it. Debiting stock there would spend songs the label passed
   over. Album tracks can run through a synthetic record whose default format is Single.

## 4. Design

One switch: `--writer-song-stock` (control `--no-writer-song-stock`). It is off by default until adopted. With it off,
runs must be **byte-identical** to the current build (hash the economy CSVs, per memory "probe run byte comparison").

### 4.1 A song is a real composition from the moment it is written
- A written song is a `SongComposition` with fixed traits (composition quality, hook, lyric, originality, danceability
  where used), a `writtenDay`, and **writer person IDs** (`Musician.personId`; solo acts use the lead's person). It is not
  re-minted at recording.
- Its state is `Unrecorded` (in someone's book), `Recorded(recordId)` (first master) or `Shelved` (rejected/withdrawn).
  Count a composition **once** across formats. LP-to-single promotion reuses the existing master and spends nothing new.
- The AI shortlist, the player's live set and desk songbook, scouting reads and signing all carry the **same song ID**.
  A player who hears a standout original can sign the act and cut that original.

### 4.2 Each writer has a book and a writing clock
Per writer (person), saved state:
- `book`: unrecorded song IDs this person wrote or co-wrote. A co-written song sits in each co-writer's book, and
  recording it removes it from all.
- `nextSongDay` / writing clock: when the next finished song arrives.

A **new song** is one draw:
`hook = clamp(craftHook + N(0, σ_song))`, where `craftHook` is the current composition-hook formula without its noise
term, and other traits draw with correlated noise. Start with **σ_song = 0.10**. Calibrate against §2, not against hooks.
All draws are stable keyed hashes (`StableUnit` style) on (personId, song ordinal). **No GD.Rand**: see memory
"one conversion reshuffles the RNG stream".

Arithmetic to sanity-check the starting values (normal draws):
- Modest writer, craftHook .60, σ .10. One new song tops .90 with p ≈ .001. The **best of 20 drafts** tops .90 with
  p ≈ .03 and averages ≈ .79. This is the one-song act.
- Strong writer, craftHook .85. About 31% of new songs top .90, so they sustain and still miss.

**Writing rate:** start with 8 finished songs a year per active writer, ±50% keyed per person. Scale it up modestly with
`songwritingAbility` (a professional habit) but **not** with hook. Writers away from writing (drafted, jailed, injured)
do not write. A co-writing pair produces at the pair's combined rate with team craft
(`TeamWritingService`). Do not double-count.

### 4.3 The opening book: best of years of drafts
When a writer first enters the world, or is generated pre-signing, simulate `k = writingYears × rate` drafts and keep the
**top B as the book** (start with B = 4). Discard the rest as never-finished material. `writingYears` comes from age and
formation year (cap 5). This is where a modest writer's single excellent song comes from: selection over many tries, not
a bonus.

**Opening careers (pre-1960 histories):** each pre-1960 self-written public release consumes the **best** remaining book
song, recorded. A 1957 group that has had three self-written hits enters 1960 with its top three songs spent. Replays and
the prewarm must use the same keyed draws so that switch-on worlds stay deterministic.

### 4.4 Act writer craft reads the act's actual writers
Replace max-of-all-members with the craft of the **active, credited writers**. Use flagged primary writers if any.
Otherwise use the single most creative **active** member, at the existing 80% discount. Departed, inactive, drafted or
dead members contribute nothing. This also removes the max-of-N inflation for groups. Check opening star selection: if it
depends on the old value, report the shift.

### 4.5 The AI uses the book, not a formula
- **Shortlist own candidates** are the act's writers' book songs (best first), not fresh `BuildArtistWritten` draws. Fix
  construct-before-choose: candidates reference existing book songs, and nothing is debited until a record is committed
  (`CommitPreparedPick` or equivalent).
- **`record-own-session`** may record only (a) the best book song or (b) a song whose writing clock completes before the
  session date. If neither exists, the project falls back in order: an available outside song (existing material search),
  wait (hold), or miss the slot. Log each outcome as `own-session-empty` with the fallback taken.
- The project-review benchmark for "this act's routine original" reads the **actual best book song**, not the craft
  expectation.
- `--self-writing-craft-gate` stays as is. Report whether it still binds.
- **LP tracks** draw from the book too, after the single slots. Filler may take weaker book songs or outside songs, as
  today.

### 4.6 The player uses the same book
- Scouted live originals become book songs with their real traits. Signing transfers them with their writers.
- **Write a New Song** advances the chosen writer's clock. A finished song arrives when the clock allows, not per 4-hour
  press. Desk hours remain the player's cost. Show "nothing new yet" honestly.
- Band Room member sessions write as the selected pair, using the same draw and pair rate. Commissions and licensed
  professional songs are unchanged.
- At print, `ResolveMaterial` uses the song's stored traits. The take still applies performance.

### 4.7 Save/load
Add the book and writing clock to the person or writer store, and the song state to `SongComposition`. Bump the save
version. Old saves load with books rebuilt from §4.3 (keyed, deterministic) and no songs marked spent except those
already recorded. Extend `SaveLoadRoundTripRunner` coverage.

## 5. Pitfalls (from the investigation)
- Construct-before-choose (§3.6). Never debit in the chooser.
- Album calls on a synthetic Single-format record. Key "is this an LP track" off the call path, not `record.format`.
- One composition, one spend, across single, LP, promotion and reissue.
- The forced own-session path returns **before** the weighted gate. It needs its own handling.
- Player desk drafts already mark "recorded", and live originals are matched "cut" by title. Replace the title match with
  song ID.
- Flag off ⇒ byte-identical. Flag on ⇒ deterministic across save/load and across RNG consumers (keyed draws only).

## 6. Build phases
1. **Song identity** (§4.1, §4.6 print path) behind the switch. Check: a scouted original's ID and hook survive
   hearing → signing → printing → save/load → LP promotion, for a solo, a two-member pair and a member + pro commission.
2. **Writers, books, clocks, opening book** (§4.2, §4.3, §4.4, §4.7). Check: keyed determinism; a co-written song leaves
   every book once; inactive members contribute nothing.
3. **AI consumption** (§4.5): shortlist, own-session fallback, review benchmark, LP draw. Check: the own-session-empty
   ledger and missed-slot counts.
4. **Player writing clock** (§4.6 remainder). UI-check through the temp driver scene (memory "UI verification").

## 7. Measurement
Two paired 104-week worlds, seeds 1001 and 1002, `--default-simulation-profile`, switch on vs `--no-writer-song-stock`.
Name runs `wss104-{on,ctl}-{seed}`. Run two at a time; this machine handles it. Score with an extended
`SimTools/audit_artist_songwriting.py`:
- Youth-group Top 10s self-written (target near 43% for 1960–61) and the share of those by one-hit acts (target near
  two-thirds). Groups with ≥2 own Top 10s should fall toward 1 per world.
- Solo concentration should **hold**: ~27% self-written, with repeat self-writers taking about half.
- Opening youth-group stars' own Top 10s and their 1960 vs 1961 Top 10 weeks.
- First / fourth / eighth **issued and drafted** hooks by act, and the hook of the single after an act's first own Top 10.
- `own-session-empty` count and fallback mix, missed release slots, total singles issued, outside-song licensing volume
  (watch the professional writing market's supply: memory "pro singles supply-bound").
- First-hit opportunities: unique acts reaching their first Top 40. A change that just suppresses originals can improve
  streaks while worsening the source mix.
- Overall source mix vs the 1960 owner targets (self ~22% of all singles, staff 30, standards 20, recent-hit covers 18,
  traditional 10).

Report the two seeds separately. The seed-to-seed spread in these counts is large (§2 table), so do not tune to one seed.

## 8. Out of scope / next
- **Group breakup mechanic** (next directive). BandLifeService already fires departures, replacements, the draft and
  dissolutions. The breakup work will decide what a departure takes: the voice, the writer's book and future output.
  §4.2 and §4.4 are its prerequisites.
- Decade A/B: only at audit end.
- Fan-side group decay: rejected (§1).

## 9. Appendix: historical tally
S = self-written (a member credited), O = outside writers' new song, C = cover / standard / traditional.
`1x` = the act's only career Top 10.

**1960–61 youth groups (35).** Dion & the Belmonts "Where or When" C · Platters "Harbor Lights" C · Little Dippers
"Forever" O · Bill Black's Combo "White Silver Sands" C · Hollywood Argyles "Alley-Oop" O · Fendermen "Mule Skinner
Blues" C · Safaris "Image of a Girl" S 1x · Ventures "Walk—Don't Run" C · Midnighters "Finger Poppin' Time" S ·
Ivy Three "Yogi" S 1x · Drifters "Save the Last Dance for Me" O · Midnighters "Let's Go, Let's Go, Let's Go" S ·
Zodiacs "Stay" S 1x · Rosie & the Originals "Angel Baby" S 1x · Shirelles "Will You Love Me Tomorrow" O · Miracles
"Shop Around" S · Capris "There's a Moon Out Tonight" S 1x · Shirelles "Dedicated to the One I Love" C ·
String-A-Longs "Wheels" S 1x · Marcels "Blue Moon" C · Shep & the Limelites "Daddy's Home" S 1x · Shirelles "Mama
Said" O · Fleetwoods "Tragedy" C · Pips "Every Beat of My Heart" C · Little Caesar & the Romans "Those Oldies but
Goodies" O · Mar-Keys "Last Night" S 1x · Jive Five "My True Story" S 1x · Dreamlovers "When We Get Married" S 1x ·
Dovells "Bristol Stomp" O · Paris Sisters "I Love How You Love Me" O · Marvelettes "Please Mr. Postman" S · Marcels
"Heartaches" C · G-Clefs "I Understand" C · Tokens "The Lion Sleeps Tonight" O · Joey Dee & the Starliters "Peppermint
Twist" S.

**1962–63 youth groups (53).** Shirelles "Baby It's You" O · Sensations "Let Me In" S 1x · Checkmates "Percolator" O ·
Joey Dee "Shout" C · Shirelles "Soldier Boy" O · Jay & the Americans "She Cried" O · Marvelettes "Playboy" S · Orlons
"The Wah-Watusi" O · 4 Seasons "Sherry" S · Booker T. & the MG's "Green Onions" S · Duprees "You Belong to Me" C ·
Contours "Do You Love Me" O · Crystals "He's a Rebel" O · 4 Seasons "Big Girls Don't Cry" S · Orlons "Don't Hang Up" O ·
Tornados "Telstar" O · Bob B. Soxx "Zip-a-Dee-Doo-Dah" C · Exciters "Tell Him" O · Drifters "Up on the Roof" O ·
4 Seasons "Walk Like a Man" S · Cascades "Rhythm of the Rain" S 1x · Miracles "You've Really Got a Hold on Me" S ·
Rebels "Wild Weekend" O · Ruby & the Romantics "Our Day Will Come" O · Chiffons "He's So Fine" O · Orlons "South Street"
O · Chantays "Pipeline" S 1x · Cookies "Don't Say Nothin' Bad" O · Drifters "On Broadway" O · Beach Boys "Surfin'
U.S.A." S (melody later credited to Chuck Berry) · Shirelles "Foolish Little Girl" O · Crystals "Da Doo Ron Ron" O ·
Dovells "You Can't Sit Down" O · Chiffons "One Fine Day" O · Essex "Easier Said Than Done" O (written by Marine friends,
not members) · Tymes "So Much in Love" S · Surfaris "Wipe Out" S 1x · Angels "My Boyfriend's Back" O · Randy & the
Rainbows "Denise" O · Martha & the Vandellas "Heat Wave" O · Beach Boys "Surfer Girl" S · Crystals "Then He Kissed Me" O
· Jaynetts "Sally, Go 'Round the Roses" O · Garnet Mimms & the Enchanters "Cry Baby" O · Miracles "Mickey's Monkey" O ·
Ronettes "Be My Baby" O · Tymes "Wonderful! Wonderful!" C · Fireballs "Sugar Shack" O · Impressions "It's All Right" S ·
Dixiebelles "(Down at) Papa Joe's" O · Beach Boys "Be True to Your School" S · Kingsmen "Louie Louie" C · Murmaids
"Popsicles and Icicles" O.

**1960–61 solo self-written Top 10s (40 of 150).** Anka ×4, Orbison ×4 (with Joe Melson), Sedaka ×3 (with Greenfield),
Robbins ×2, Floyd Cramer ×2, Del Shannon ×2, U.S. Bonds ×2 (Gary Anderson co-writes), and one each for Jimmy Jones,
Jack Scott, Johnny Horton, Paul Evans, Brook Benton, Sam Cooke, Joe Jones, Johnny Tillotson, Jerry Butler, Ben E. King,
Carla Thomas, Linda Scott, Dee Clark, Chris Kenner, Curtis Lee, Barry Mann, Dion, Jimmy Dean, Lee Dorsey, Sandy Nelson
and Ron Holden.

Spot-check sources: [Capris](https://en.wikipedia.org/wiki/The_Capris) ·
[Dreamlovers](https://en.wikipedia.org/wiki/The_Dreamlovers) · [Safaris](https://en.wikipedia.org/wiki/Image_of_a_Girl)
· [Essex](https://en.wikipedia.org/wiki/Easier_Said_Than_Done) · [Tymes](https://en.wikipedia.org/wiki/So_Much_in_Love)
· [Sensations](https://en.wikipedia.org/wiki/Let_Me_In_(The_Sensations_song)) ·
[Linda Scott](https://en.wikipedia.org/wiki/Don%27t_Bet_Money_Honey) ·
[Paul Evans](https://www.songfacts.com/facts/paul-evans/happy-go-lucky-me) ·
[Brill Building](https://en.wikipedia.org/wiki/Brill_Building) · [Nick Santo on the Capris](https://electricearl.com/dws/capris.html)

## 10. Results (2026-12-01, side session)

All four phases are built behind `--writer-song-stock` / `--no-writer-song-stock`, off by default and **not adopted**.
Code: `Systems/WriterSongStock.cs` (books, clocks, keyed draws, opening book, holds, save block v38),
`Systems/PlayerDesk.WriterSongStock.cs` (player hooks), plus call sites in the material chooser, `AiRepertoireService`, the
own-session path (`CompetitorManager.OwnSessionMaterial`), the commit points (`ChartManager.ReleaseRecord`, slate
preparation, the player's print), opening careers and the save. Checks: `SimTools/WriterSongStockChecks.cs`.

**How a song is spent.** Choosers only preview a book song: an unregistered composition with the book traits. The chosen one is
registered, credited to its writers and *held* for its master. It is spent when that master is committed: issued
(`ReleaseRecord`), paid for at slate preparation, or printed by the player. A hold whose master never issues returns to the
book at week end, and a master cut with other material (a player placement) releases its hold. LP-to-single promotion
reuses the composition and spends nothing. An LP record's *own* material stamp keeps the legacy mint; its track slots
read the book (keyed off the call path via `ChoosingAlbumFiller`, not the synthetic record's format).

### Checks
- **Flag off is byte-identical.** I built the pre-change sources (my edits reversed) and ran 26 weeks of
  `--default-simulation-profile` on seed 1001 with that DLL swapped in, against the new build with the switch off.
  `wss26-pre-1001` and `wss26-off-1001` match on **137/137 CSVs**. The final build (defaults below, switch not named) re-ran as `wss26-off2-1001`: also 137/137.
- `--writer-song-stock-check` (45 checks) covers:
  - identity from hearing through signing, printing, save/load and LP promotion, for a solo and a two-writer pair;
  - a member's book is untouched by a professional commission;
  - keyed determinism, including the opening-career replay;
  - a co-written song leaves both books, once;
  - departed, inactive and drafted members contribute nothing;
  - a preview registers and spends nothing, and a dropped hold returns its song;
  - save v38, and switch-off legacy craft;
  - no GameRandom draws anywhere.
- `--writer-song-stock-desk-check` (10 checks) uses the real autoload desk:
  - the songbook lists every unspent book song once;
  - Write a New Song banks work and says "Nothing new yet" (no song per press);
  - a Band Room pair writes a co-written book song;
  - the studio prints the stored composition, and the cut leaves the songbook.

  This is an API-level check. I did **not** take temp-driver-scene screenshots.
- `--simulation-arguments-check` and `--opening-following-check` pass.
- The 12-week switch-on save/load round trip passes (344 MB world). Run it alone: two Godots at once OOM'd the world
  JSON on this machine.
- **Opening star selection does not shift.** It reads `CalculateBaseQuality` (songwritingAbility), not the §4.4 craft.
  The 75 `OPENING_CAREER` lines are identical on and off on both seeds.

### The A/B (104 weeks, `--default-simulation-profile`, seeds separately)
The table is in `SimLogs/wss104-scores.txt`; recount it with
`python -I SimTools/audit_artist_songwriting.py --wss <runs>`. There are three switch-on parameter sets:
- `onr8`: the directive's start values. Rate 8/yr, B = 4, LPs may take the best songs.
- `on`: rate 4, B = 4, LPs leave each act's best 2 songs for singles.
- `onb1`: rate 4, B = 1, LP reserve 2. These are now the code defaults.

| seed 1001 | ctl | onr8 | on | onb1 | history 1960–61 |
|---|---|---|---|---|---|
| Youth-group Top 10s / own share | 85 / .29 | 98 / .36 | 108 / .41 | 102 / .35 | 35 / .43 |
| Own youth Top 10s by one-hit acts | .24 | .23 | .43 | .42 | .67 |
| Groups ≥2 own Top 10s / most | 6 / 4 | 10 / 6 | 7 / 5 | 6 / 4 | 1 / 2 |
| Solo own share / repeat writers' share | .32 / .75 | .38 / .70 | .36 / .68 | .30 / .59 | .27 / .48 |
| Solos ≥2 own Top 10s / most | 5 / 7 | 10 / 3 | 7 / 6 | 6 / 4 | 7 / 4 |
| Issued own hook, 1st / 4th | .65 / .79 | .79 / .87 | .78 / .85 | .77 / .84 | |
| Own singles / outside pro singles | 1772 / 2787 | 1984 / 2450 | 2244 / 2434 | 1989 / 2500 | |
| Own-session reviews / own-session-empty | 664 / 0 | 1167 / 5 | 1124 / 0 | 1043 / 9 | |
| Single slots missed (window expired) | 1662 | 1742 | 1774 | 1693 | |
| Acts with a Top 40 launch | 260 | 275 | 280 | 268 | |

| seed 1002 | ctl | onr8 | on | onb1 | history |
|---|---|---|---|---|---|
| Youth-group Top 10s / own share | 63 / .32 | 108 / .37 | 117 / .39 | 120 / .26 | 35 / .43 |
| Own youth Top 10s by one-hit acts | .45 | .43 | .17 | .45 | .67 |
| Groups ≥2 own Top 10s / most | 3 / 3 | 7 / 4 | 12 / 5 | 6 / 3 | 1 / 2 |
| Solo own share / repeat writers' share | .19 / .44 | .40 / .59 | .41 / .74 | .35 / .55 | .27 / .48 |
| Issued own hook, 1st / 4th | .65 / .79 | .78 / .86 | .77 / .85 | .78 / .83 | |
| Own singles / outside pro singles | 1781 / 2559 | 2028 / 2293 | 2225 / 2159 | 1977 / 2327 | |
| Own-session reviews / own-session-empty | 708 / 0 | 1153 / 4 | 1014 / 0 | 1015 / 9 | |
| Single slots missed | 1694 | 1890 | 1935 | 1793 | |

The 1960 source mix (self/pro/std/hit/trad) moves from .21/.29/.13/.31/.06 to .23/.28/.12/.32/.05 under `onb1`. The 1960
target is .22/.30/.20/.18/.10; the standards and recent-hit miss predates this switch.

### What moved, what did not
- **The start values made originals better, not scarcer (`onr8`).**
  - A writer's book refilled faster than the act released (8 songs/yr; 54k written, 18.6k shelved by the cap).
  - The label always took the best of a deep pool, so issued own hooks rose .65 → .79.
  - The routine-original benchmark now reads that best song, so own-session reviews rose 664 → 1,167.
  - Repeat groups rose 6 → 10 and 3 → 7. Strong writers (the Six Drovers' writer sits near 1.0 hook) were never short.
  - LPs took 15.6k book songs against 2.1k for singles, and took the *best*.
- **Parameters I changed, and why:**
  - **Rate 8 → 4.** It shrinks the pool a label picks from between releases.
  - **LP reserve 2.** This is §4.5's "after the single slots": LP track slots skip the act's best two book songs.
  - **B 4 → 1.** 56% of 1960–61 own launches came from opening books. With B = 4, every writer entered 1960 with four
    best-of-k songs, so modest writers had several strong originals rather than one. B = 1 is the directive's one-song
    act.

  σ = 0.10 is unchanged. All three are overridable (`--writer-song-stock-rate=`, `-lp-reserve=`, `-opening-book=`,
  `-sigma=`). I also added two parameters: a book cap of 12 per writer (the weakest unrecorded song is set aside) and a
  co-write share of .35.
- **`onb1` is the most even across seeds.** Against control:
  - Own youth Top 10s by one-hit acts rise .24 → .42 on seed 1001 and hold at .45 on seed 1002.
  - Repeat groups 6 → 6 and 3 → 6; most by one group 4 → 4 and 3 → 3.
  - Solo concentration moves toward history: the repeat writers' share goes .75 → .59 and .44 → .55 (target .48).
  - Volume holds: singles issued, missed slots +31 and +99, acts with a Top 40 launch +8 and +23.
  - Outside professional singles fall about 10%, which eases the supply-bound pro market.
- **What did not move:**
  - Repeat youth groups stay at about 6 per world (history 1).
  - Youth own share is up on 1001 and down on 1002 (.35 / .26, target .43).
  - Youth-group Top 10 counts rise in every switch-on world (85 → 102, 63 → 120). Better originals put more group records
    in the Top 10, so the shares sit on a larger base.
  - The groups that still repeat are strong flagged writers. At σ .10 they rarely miss, as §1 intends for real
    sustained group writers. The fix's reach is limited by how many youth groups the population gives a creativity-.9+
    writer, which this switch does not change.
  - On seed 1002 `onb1`, the opening youth-group stars scored only 3 Top 10s (control 11). That is one world; treat it as
    variance until a third seed says otherwise.
- **own-session-empty is rare (≤ 9 a world)** and almost always falls back to an outside song. Even at 4 songs a year a
  writer nearly always has *something* finished; the book limits quality, not availability.
- **The craft gate binds on a smaller share of originals.** It applies to the shortlist and the weighted chooser at the
  §4.4 craft. The forced own-session path still returns before it, as before the switch, and that path grew under the
  switch: 561 → 847 own-session launches on seed 1001, 593 → 840 on 1002, carrying 39 of 70 and 39 of 73 own Top 10s.

### Open for the author
1. **Should the craft gate apply to own sessions?** One option: when the gate would hand a weak writer's slot to outside
   material, treat the own session as empty and take the §4.5 fallback. Not done; it is a design call.
   - **Follow-up, 2026-12-01.** The author chose the review-side form: `--self-writing-craft-gate-routine` (opt-in, not in
     the profile) multiplies the project review's routine-original read by the gate multiplier
     (`SelfWritingCraftGate.RoutineRead`, `CompetitorManager.ReviewProgrammeProject`).
   - In the `onb1` worlds, own-session and shortlist ("pool") own launches have the **same** writer mix and hooks at every
     craft band. Writers with a mean clock hook under .55 made 238 own-session and 319 pool launches on seed 1001, for 2
     and 3 Top 10s. The forced path is not worse than the shortlist; the gate thins both and walls off neither.
   - 26-week screen, seed 1001, writer-song-stock on (`swg26-{on,rt}-1001`):

     | | on | rt |
     |---|---|---|
     | Own-session reviews | 304 | 195 |
     | Holds | 2,064 | 1,577 |
     | Singles | 2,291 | 2,345 |
     | Missed slots | 366 | 344 |
     | Own launches | 581 | 567 |
     | Own launches, hook < .65 | 128 | 123 |
     | Top 10s | 49 | 52 |

     Weak originals still come through the shortlist. No 104-week run yet.
   - **Repeat youth groups are a volume problem, not a writer one.** In `onb1` youth groups take 46% and 50% of Top 10
     launches (control 37%; history 1960–61 about 16%: 35 of about 224). Solos take 40% and 34% (history about 67%).
     Per Top 10 act, youth groups repeat no more often than solos: 18 of 67 and 26 of 66 youth groups had two or more Top
     10s, against 18 of 52 and 11 of 51 solos.
     - Most repeat youth Top 10s use outside or reused material: own 21 / outside 20 / reused 6 on seed 1001, and
       own 17 / outside 37 / reused 20 on seed 1002.
     - Youth groups get about a third of all single launches (2,878 and 3,027). Their hit rate per launch is
       .033 and .038, against .027 and .026 for solos.
     - The population is 58% groups: the opening pool and runtime formation are each 40% Band and 18% VocalGroup
       (`ArtistManager.GenerateInitialArtists`, `ChooseRuntimeArtistType`).
     - Next lead: why groups reach a third of launches (population, signing, label preference), before any 104-week run.
   - **History by act type, 1960–63 Hot 100** (`SimLogs/historical-hot100-1960-64/hot100_weekly.csv`, 2,706 entries,
     974 acts).
     - Classification: name rules plus hand overrides. Classify scripts in the session scratchpad:
       `classify.py`, `classify2.py`.
     - Duos, orchestras and novelty acts are separate.
     - Leader-billed "X and the Ys" count as groups. A solo star billed "with" a backing group counts as solo.
     - Folk trios, adult pop groups and jazz combos are adult groups.
     - It reproduces the §2 tally: 37 youth-group Top 10s in 1960–61 against 35.

     | 1960–61 | Hot 100 entries | Top 10s | Top 10 / entry | Top 10 acts with ≥2 |
     |---|---|---|---|---|
     | Solo | 66.5% | 72.7% | .172 | 36 of 90 |
     | Youth group | 21.8% | 17.1% | .124 | 3 of 32 |
     | Adult group | 3.1% | 2.8% | | 0 of 6 |
     | Duo | 4.0% | 5.6% | | 3 of 4 |
     | Orchestra / novelty | 4.6% | 1.9% | | |

     - **1962–63:** youth groups 24.6% of entries and 26.3% of Top 10s, with 9 of 41 Top 10 acts repeating. Solos 64.3%
       and 62.7%.
     - **Entries per charting act, 1960–63:** solo 3.35, youth group 2.10.
     - No published solo/group series for these years turned up. Billboard and Datawrapper start in the 1990s or count
       only #1s.
   - **Sim funnel** (`onb1`, seeds 1001 / 1002):

     | | Hot 100 share | Top 10 share | Top 10 / Hot 100 | Repeat rate |
     |---|---|---|---|---|
     | Solo | 38% / 34% | 40% / 34% | .18 | .35 / .22 |
     | Youth group | 40% / 42% | 46% / 50% | .20 / .22 | .27 / .39 |
     | Adult group | 17% / 20% | 11% / 15% | | |

     - 90% of launches come from the **opening pool**, not later formation. On seed 1001, the pool's acts by class are
       2,224 solo, 1,982 youth group, 1,502 adult group and 302 duo.
     - Labels release from each class about equally:
       - share of pool acts that launch: 44% solo, 47% youth group, 42% adult group;
       - launches per act: 2.7 in every class;
       - in-run signing rates: 17–23% in every class.
     - So neither signing nor label preference tilts toward groups. The tilt comes from the population mix
       (`ArtistManager.GenerateInitialArtists`: 25/12/40/18/5) and from groups converting at least as well as solos.
       Historically, youth groups converted worse (.124 vs .172) and rarely repeated in 1960–61.
   - **Decade type mix: `--period-artist-type-mix`** (`Systems/PeriodArtistTypeMix.cs`, opt-in, not in the profile).
     - Source: Billboard year-end Hot 100s. 1960–64 are ranked from the weekly charts by points; 1965–69 come from the
       Wikipedia year-end lists. The two blank 1968 artists were filled: "Think" is Aretha Franklin, "Never Give You Up"
       is Jerry Butler.
     - Each act is typed as solo male (M), solo female (F), duo (D), vocal group (VG) or band (B). Orchestras are folded
       into B; they are 1–3% a year.
     - For 1960–61, year-end shares sit close to all-entries shares: solos 71% vs 67%, groups 21% vs 25%.

     | Chart year | M | F | D | VG | B |
     |---|---|---|---|---|---|
     | 1960 | .59 | .12 | .07 | .13 | .09 |
     | 1961 | .56 | .15 | .04 | .19 | .06 |
     | 1962 | .56 | .17 | .04 | .16 | .07 |
     | 1963 | .41 | .12 | .06 | .30 | .11 |
     | 1964 | .27 | .12 | .06 | .23 | .32 |
     | 1965 | .24 | .11 | .07 | .12 | .46 |
     | 1966 | .28 | .07 | .05 | .14 | .46 |
     | 1967 | .22 | .12 | .06 | .14 | .46 |
     | 1968 | .22 | .08 | .08 | .12 | .50 |
     | 1969 | .32 | .03 | .01 | .15 | .50 |

     - The switch uses these shares smoothed over three years.
       - Runtime formation in year Y reads chart year Y+1, because an act charts about a year after forming.
       - The opening pool reads 1960 (.575/.135/.055/.16/.075).
       - The fixed split it replaces is .25/.12/.05/.18/.40.
     - Draw counts are unchanged: formation still makes one roll, and the pool still makes one act per slot.
     - Type and genre are still drawn independently, so a British Invasion act can form as a solo. That is a known gap.
     - Player local prospects (`PlayerDesk.GenerateLocalProspect`) still pick a type uniformly.
   - **Orchestras: `--period-orchestras`** (companion; needs `--period-artist-type-mix`; 2026-12-01).
     - `ArtistType.Orchestra` is appended to the enum, so saved ordinals keep their meaning.
     - Lineup: one male bandleader-arranger (`GenerateOrchestra`). He writes and plays, does not sing, and has
       `instrumentalPerformance` set. The orchestra is hired, so it is not in the lineup and cannot break up.
       `IsGroupAct` is false, so he retires rather than disbands; he is not a youth group and not a band.
     - Shares are split out of the B column. Measured from the Hot 100 point share of orchestra-billed acts
       (Mancini, Faith, Kaempfert, Welk, Vaughn, Costa, Rose, Caiola): about 3% in 1960–61, 2% in 1962, 1% in 1964.
       1965–69 are extrapolated: .008 → .004.
     - Genres: Easy Listening, Traditional Pop, Jazz, Latin Pop, Bossa Nova, Classical. The in-genre share is
       q = O / F, where F is those genres' share of formation, so the population total is O and the genre mix
       is unchanged.
       - Runtime: genre first, then one type roll; below q it is an orchestra.
       - Opening pool: exact type counts. Orchestra slots draw only orchestral genres; every other slot draws
         them at (1 − q).
     - Naming: `soloAct.orchestra` ("X and His Orchestra" / "The X Y Orchestra" / "X and His Strings").
     - The keyed Easy Listening and Jazz instrumental relabels skip orchestras.
     - Off: byte-identical to the mix switch alone. Checked: `ptm26-on2-1001` (rebuilt, orchestras not named)
       matches `ptm26-on-1001` on 138/138 files. Flags: `--default-simulation-profile --writer-song-stock
       --period-artist-type-mix`, 26 weeks, seed 1001.
     - On (`ptm26-orch-1001`): runtime formation made 27 orchestras of 1,100 (2.5% vs target 2.7%), all in
       orchestral genres (Classical 10, Jazz 9, Traditional Pop 9, Easy Listening 8, Latin Pop 2). Population B
       fell .074 → .043. They are 4.8% of `lineup-credits` because every leader writes.
   - **Type by genre family, year-end Hot 100s** (`SimLogs/historical-yearend-1960-69/ye_families.py`, writes
     `ye_family_typed.csv`; 1,001 entries, 557 acts, tagged by hand at the record that charted).
     - Pop is split, because its genres split on type: ADULT = Traditional Pop / Easy Listening; YOUTH = Teen,
       British, Sunshine, Bubblegum, Pop Rock. RS includes doo-wop, gospel and blues.
     - P(type | family), share of entries:

       | Family | Period | M | F | D | VG | B | O | n |
       |---|---|---|---|---|---|---|---|---|
       | RS | 1960–62 | .54 | .08 | .00 | .36 | .02 | | 90 |
       | | 1963–65 | .28 | .10 | .07 | .53 | .03 | | 72 |
       | | 1966–69 | .42 | .07 | .09 | .31 | .11 | | 105 |
       | YOUTH | 1960–62 | .64 | .11 | .11 | .12 | .02 | | 83 |
       | | 1963–65 | .24 | .20 | .14 | .24 | .17 | | 86 |
       | | 1966–69 | .18 | .10 | .04 | .08 | .60 | | 137 |
       | ROCK | 1960–62 | .75 | .00 | .00 | .03 | .22 | | 36 |
       | | 1963–65 | .20 | .00 | .00 | .00 | .80 | | 76 |
       | | 1966–69 | .10 | .00 | .00 | .00 | .90 | | 97 |
       | ADULT | 1960–62 | .48 | .25 | .08 | .02 | .02 | .15 | 52 |
       | | 1963–65 | .65 | .18 | .00 | .00 | .02 | .15 | 40 |
       | | 1966–69 | .43 | .20 | .03 | .20 | .00 | .13 | 30 |
       | CTRY | 1960–69 | .54 | .42 | .00 | .02 | .02 | | 50 |
       | FOLK | 1960–69 | .29 | .03 | .11 | .40 | .17 | | 35 |

       Jazz (6), Latin (3) and novelty (3) are too thin to read.
     - The sim under the mix switch has no such structure: every family is about .55 M / .14 F / .05 D / .18 VG /
       .07 B (`ptm26-on2-1001` population). Rock forms 49% solo male and 7% bands, against 75% and 22% on the
       1960–62 chart. Adult forms 14% vocal groups against 2%.
     - Caveats:
       - These are chart entries, not formations. Within a family, types chart at about equal rates (wss104
         funnel), so they stand in for formation shares.
       - Late YOUTH bands are mostly bubblegum, sunshine and pop-rock acts (Monkees, Turtles, Archies). In the
         sim those genres only emerge in 1965–67, so YOUTH before then is Teen Pop.
       - The sim's family shares differ too (YOUTH 6.5% of the 1960 population vs 28% of entries). That is a
         genre-mix question, separate from type.
   - **Family type mix: `--period-family-type-mix`** (needs `--period-artist-type-mix`; turns orchestras on).
     - The table above becomes an affinity row per genre, interpolated between periods centred on chart years 1961,
       1964 and 1967.5.
       - Each non-orchestra entry gets a +.02 floor.
       - The orchestra column is non-zero only in orchestral genres. Adult uses its own value; thin orchestral
         genres use .15.
       - Jazz, Latin, Classical, Caribbean and novelty take a neutral row.
     - Each draw solves per-type multipliers by iterative proportional fitting (60 rounds), so the population total
       of each type still equals the year's chart mix (net of orchestras), and the split across genres follows the
       table.
     - Draw counts are unchanged:
       - Runtime: genre first, then one roll over P(type | genre), solved against that draw's own supply weights.
       - Opening pool: exact type counts. Each slot's one genre roll is weighted w_g × P(type | g), which keeps the
         genre mix exact. Vocal groups read the general table on the legacy path too.
     - `--period-type-mix-check` (run through `SaveLoadRoundTripRunner.tscn` with both switches) passes 114 checks:
       raked totals within .002 of target in 1960/63/66/69, structure kept (rock bands, doo-wop vocal groups,
       adult few bands), orchestras only in orchestral genres, opening genre shares kept.
       - On a 1960-like synthetic pool, rock forms .10 / .52 / .94 / .95 bands in 1960 / 63 / 66 / 69; adult
         .02 / .03 / .11 / .09.
       - Adult forms some bands late, against 0 on the chart. The year's band total (.45–.49) exceeds what the
         sim's rock and youth genres can carry, so it spills into other families. The fix for that is the genre
         mix, not this table.
     - 26 weeks, seed 1001: mix-only rerun `ptm26-on3-1001` = `ptm26-on-1001` on 138/138 files.
       `ptm26-fam-1001` population (P(type | family), mostly the 1960 opening pool):

       | Family | M | F | D | VG | B | O | 1960–62 chart |
       |---|---|---|---|---|---|---|---|
       | RS | .61 | .08 | .01 | .28 | .02 | | .54 / .08 / .00 / .36 / .02 |
       | Adult | .57 | .21 | .07 | .02 | .00 | .13 | .48 / .25 / .08 / .02 / .02 / .15 |
       | Country | .59 | .37 | .00 | .02 | .02 | | .54 / .42 / 0 / .02 / .02 |
       | Rock | .82 | .01 | .03 | .04 | .11 | | .75 / 0 / 0 / .03 / .22 |
       | Youth | .76 | .06 | .08 | .08 | .01 | | .64 / .11 / .11 / .12 / .02 |
       | Folk | .35 | .05 | .10 | .40 | .10 | | (decade) .29 / .03 / .11 / .40 / .17 |
       | Other (neutral) | .34 | .15 | .14 | .20 | .11 | .07 | — |

       Totals: .557 M / .140 F / .054 D / .169 VG / .047 B / .033 O. Rock bands sit at half the chart share: the
       1960 band total (.045) is small and the solo-male rows absorb much of it. The neutral families take the
       types the others shed (duos and bands). Charting rate per act is flat by type (Band .25, VG .24, solo
       .21–.25, orchestra .28).
     - **104-week A/B** (`ptm104-{ctl,fam}-{1001,1002}`; all four with `--default-simulation-profile
       --writer-song-stock --period-artist-type-mix`; fam adds `--period-family-type-mix`). Scorer:
       `SimLogs/historical-yearend-1960-69/type_ab.py`. Classes follow the earlier funnel: youth group = Band, VG
       or Trio in a teen-fit genre, which includes R&B, soul and doo-wop.

       | Top 10 share | ctl 1001 | fam 1001 | ctl 1002 | fam 1002 | 1960–61 history |
       |---|---|---|---|---|---|
       | Solo | .671 | .696 | .689 | .731 | .727 |
       | Youth group | .199 | .196 | .183 | .189 | .171 |
       | Adult group | .083 | .056 | .100 | .038 | .028 |
       | Duo | .037 | .037 | .027 | .019 | .056 |
       | Orchestra | — | .014 | — | .024 | .019 (with novelty) |
       | Youth-group repeat rate (acts with ≥2 Top 10s) | .48 | .24 | .54 | .30 | 3 of 32 |

       - The family structure now shows on the chart. Hot 100 entries, fam 1001 / 1002 against 1960–62:
         - R&B / soul vocal groups: .29 / .33 against .36 (ctl .15 / .18).
         - Rock bands .17 / .14 against .22; rock solo male .70 / .80 against .75 (ctl .08 / .06 bands).
         - Adult vocal groups .07 / .04 against .02 (ctl .28 / .22); adult orchestras .10 / .15 against .15.
         - Country solo female .41 / .34 against .42.
       - Volume is flat: launches 8,507 / 8,500 ctl against 8,666 / 8,522 fam; Top 10s 216 / 219 against 214 / 212.
       - The youth-group Top 10 share does not move (it was the risk). Repeats halve, though youth-group Top 10
         acts number only 21–24 a run.
       - Adult groups fall to the history level. Solo rises to it on seed 1002.
       - Two seeds only: Top 10 class shares need about 8 seeds to separate from reshuffle noise
         (memory: three-seed paired SE understates). Not adopted.
   - **Follow-up (2026-12-01): rock band share and thin-genre rows. Built under `--period-family-type-mix`; not adopted.**
     - Built: floor .005, folk rows by period, genre rows for the nine thin genres (`PeriodArtistTypeMix.GenreAffinity`).
       `--period-type-mix-check` passes 125 checks. 104-week runs `ptm104-genre-{1001,1002}`, same flags as `ptm104-fam`.
       Scores: `SimLogs/ptm104-genre-type-ab.txt`.
     - Structure, Hot 100 entries, genre 1001 / 1002 (fam; 1960–62 chart): rock bands .18 / .21 (.17 / .14; .22); R&B
       vocal groups .38 / .36 (.29 / .33; .36); adult vocal groups .02 / .02 (.07 / .04; .02); folk vocal groups .67 / .67
       (.61 / .47; .57). Country solo female .30 / .64 (target .42) is noisy.
     - Class shares move toward youth groups. Population .109 / .108 → .152 / .145, as bands and vocal groups leave
       the neutral rows for rock and R&B. Hot 100 share .152 / .165 → .189 / .195 (1960–61 history .218), Top 10 share
       .196 / .189 → .253 / .227 (history .171). Adult groups' Top 10 share .056 / .038 → .014 / .047 (history .028).
       Volume is flat (Top 10s 217 / 211).
     - **The youth-group excess is now conversion, not population.** Youth groups reach the Hot 100 at about the
       historical share, but go Hot 100 → Top 10 at .234 / .201 against solos' .172 / .171. History has youth groups
       *below* solos (.124 vs .172). The family mix also misses: the sim's Hot 100 is ROCK .18 / YOUTH .15 against
       history's .12 / .28 (1960–62 year-end entries).
     - A band follow-up lead was checked and rejected: Rock & Roll bands' follow-up Top 40 edge over solos is one act
       per world (`SimLogs/ptm104-band-followup-trace.txt`).
     - Rock diagnosis: a Python copy of the adjustment is in the session scratchpad (`rake.py`); it gives rock 10%
       bands in 1960. The sim's 1960 pool is 17.6% Rock & Roll, against 12% of chart entries, so rock at the .22
       chart rate would use nearly the whole .045 band total. These three fixes reach .18 with exact raking:
       - floor .02 → .005;
       - thin genres off the even row;
       - folk rows by period (1960–62 none of the bands: .29/.03/.11/.57/0; 1963–65 .31/0/0/.46/.23;
         1966–69 .32/.05/.21/.26/.16).
       Soft raking (multipliers ^.5) reaches .20 but overshoots B and VG by about .005 each.
     - Off-chart type mixes for thin genres (web census, Wikipedia; read by fetch agents, partly from page
       summaries). Shares are M / F / D / VG / B / O:
       - Jazz, Grammy jazz nominees 1959–70 (185): .70 / .01 / .12 / 0 / .11 / .05. Leaders billed by name are M,
         big-band leaders included; Basie, Ellington and Herman would read as O.
       - Classical, Grammy classical album 1962–70 (42; opera casts counted as O): .14 / .05 / .02 / 0 / 0 / .79.
       - Comedy, Grammy comedy 1959–70 (64): .73 / .02 / .23 / 0 / 0 / 0, plus one revue cast.
       - Children's, Grammy children's 1959–70 (62; 6 casts): .63 / .15 / .05 / .08 / 0 / 0, plus casts .10.
       - Blues, Wikipedia Chicago and electric blues lists (424, modern-biased): .90 / .08 / .005 / 0 / .02 / 0.
       - Latin, Fania roster and boogaloo page (137): .74 / .01 / .01 / 0 / .08 / .15. Many of the M entries were
         bandleaders, so the true O share is higher.
     - Done (see the follow-up above): the genre rows, floor .005 and folk rows are built, the check passes, and
       104-week runs replaced the planned 26-week screen. Next lead: why youth groups convert Hot 100 → Top 10 better
       than solos (Hot 100 hooks .81 vs .79), and the ROCK/YOUTH family mix.
   - **Conversion trace (2026-12-01, `ptm104-genre`, launches by week 91; `SimLogs/ptm104-youth-conversion-trace.txt`,
     script `tmp/ptm104-youth-conversion.py`).**
     - The class-level gap is genre composition. Against **teen-genre** solos, youth groups go Hot 100 → Top 10 at
       .247 / .209 against .204 / .206. Matched on seed × genre × hook it is .225 against .202. Every type converts
       better in teen genres than in adult ones, and youth groups are all teen by definition.
     - Some edge remains at Major and MidTier labels (.36 vs .22–.28; 149 youth Hot 100 records), but not at the
       smaller tiers.
     - The hook edge is **vocal groups only**. Teen-genre launch hooks: VocalGroup .765 (composition .782), Band
       .722, solos .714–.720. Within a songwriting-ability band, vocal group hooks sit within .01–.03 of solos'.
     - The cause is act `songwritingAbility`, which feeds performance hook (`.55 × songwriting + .35 × baseQuality`)
       and base quality. Vocal groups average .61 against .42 for solos (`musician-recognition`, charted acts, 33%
       coverage). It is max-of-members twice:
       - `GenerateVocalGroup` flags the **most creative** of 3–6 members as the writer, 30% of the time, at no discount;
       - otherwise `RecalculateStats` uses max creativity × .8 over all active members.
       Bands flag the lead (70%) or a lead guitarist, so they land near solos (.51). §4.4 removed max-of-N from
       writer-book craft but not from this act stat, which also drives opening star selection.
     - Historically youth groups converted *worse* than solos (.124 vs .172). Nothing in the sim makes a group convert
       worse; the sim's teen genres simply convert at about .21 for every type.
   - **`--lead-singer-writing-fallback`** (`Systems/LeadSingerWritingFallback.cs`, opt-in, not in the profile;
     2026-12-01). In `RecalculateStats`, an act with no flagged writer takes `songwritingAbility` from its first lead
     vocalist (creativity × .8), not from the best active member. It reads no RNG.
     - Off is byte-identical: `lsw26-off-1001` matches `ptm26-genre-1001` on 137/137 CSVs.
     - 104 weeks, `lsw104-on-{1001,1002}`, same flags as `ptm104-genre` plus the switch. Scores:
       `SimLogs/lsw104-type-ab.txt`, `SimLogs/lsw104-youth-conversion-trace.txt`.

       | | genre 1001 | lsw 1001 | genre 1002 | lsw 1002 | 1960–61 history |
       |---|---|---|---|---|---|
       | Youth-group Top 10 share | .253 | .148 | .227 | .212 | .171 |
       | Youth-group Hot 100 share | .189 | .156 | .195 | .180 | .218 |
       | Youth-group Top 10 / Hot 100 | .234 | .160 | .201 | .211 | .124 |
       | Solo Top 10 share | .691 | .790 | .687 | .733 | .727 |
       | Youth-group repeat rate | .30 | .33 | .32 | .48 | 3 of 32 |

     - Opening star selection shifts: 52 of 75 `OPENING_CAREER` lines change on seed 1001, and youth-group opening
       careers fall from 7 to 4. Much of seed 1001's drop may be that reshuffle; seed 1002 moves little.
     - **The vocal-group hook edge barely moves.** Teen-genre launch hooks are .765 → .760 / .757 for vocal groups,
       against .711–.715 for solo males.
       - Unflagged vocal groups' launches fall .758 → .742.
       - Flagged groups, whose writer is their most creative member by construction, sit at .81 and now take 43% of
         vocal-group launches, up from 34%.
       - Own-song hooks *rise* (.800 → .807). Under `--writer-song-stock`, `CreditedWriters` still falls back to the
         most creative available member, so book songs keep the max-of-N.
     - **Superseded by `--group-writer-realism`** (`Systems/GroupWriterRealism.cs`, opt-in), which keeps the lead-singer
       fallback and adds:
       - a vocal group that has a writer (the same 30% roll) makes its most creative member the writer 85% of the
         time; otherwise another member, keyed, and the passed-over member starts with .15 credit-and-money strain;
       - an away voice (drafted, jailed, injured), who stays on the roll while the act waits, writes nothing until
         home. Away sidemen already leave the lineup and rejoin.
       Off is byte-identical (`gwr26-off-1001` = `ptm26-genre-1001`, 137/137). 104 weeks, `gwr104-on-{1001,1002}`
       (`SimLogs/gwr104-type-ab.txt`):

       | Youth groups | genre 1001 | gwr 1001 | genre 1002 | gwr 1002 | 1960–61 history |
       |---|---|---|---|---|---|
       | Top 10 share | .253 | .113 | .227 | .177 | .171 |
       | Hot 100 share | .189 | .142 | .195 | .169 | .218 |
       | Top 10 / Hot 100 | .234 | .145 | .201 | .183 | .124 |
       | Repeat rate | .30 | .09 | .32 | .35 | 3 of 32 |

       Opening careers: 42 of 75 change on seed 1001; youth-group opening careers 7 → 6. The seeds bracket history.
     - **`--group-writer-craft`** (needs `--group-writer-realism`; opt-in, 2026-12-01):
       - act writer craft is the credited writers' own craft, with no .6 blend of the act score;
       - with no flagged writer, the writer book is the lead singer's (×.8), not the most creative member's;
       - record originality and polar interpretive reach read ½ lead + ½ member mean instead of the best member.
       52-week A/B against the base switch, `gw{r,c}52-on-{1001,1002}` (`SimLogs/gwc52-type-ab.txt`; scorer now accepts
       any run length). Teen-genre launches by week 39:

       | | gwr 1001 | gwc 1001 | gwr 1002 | gwc 1002 |
       |---|---|---|---|---|
       | Youth-group Top 10 share | .097 | .140 | .117 | .196 |
       | Youth-group Top 10s | 10 | 15 | 13 | 21 |

       | Seeds pooled | gwr | gwc |
       |---|---|---|
       | Vocal-group own-song hook / composition | .783 / .806 | .755 / .771 |
       | Own-song share of vocal-group launches | .307 | .222 |
       | Vocal-group Top 10s, own / outside / re-cut | 4 / 4 / 6 | 14 / 7 / 8 |

       Solo own-song share is .204 under gwr and .211 under gwc.

       - The mechanism takes: vocal groups' own songs are weaker and fewer.
       - Their Top 10s still rise. The own-song hits come from many acts, one each, at hooks .83–.99 (12 acts for 14
         hits). That is the historical one-off pattern: a lead singer's single best-of-years song.
       - Counts are 10–29 records a world, below the 8-seed threshold for Top 10 shares. Not adopted.
     - **Outside-song edge traced (2026-12-01): it is the act's own writer, not its type.** Teen-genre
       `ExternalProfessional` launches, composition hook (scratchpad scripts `vgout*.py`; the earlier .777 / .756 figure
       could not be reproduced and was likely a narrower cut).
       - The edge is one seed. Vocal groups against solos: seed 1001 .774 / .770 (gwr104), .756 / .771 (gwc52); seed 1002
         .766 / .741 (gwr104), .758 / .749 (gwc52). Vocal groups sit near .765 on both seeds; seed 1002's solos are low.
       - Outside quality rises with the act's own writer: .749 for acts whose book songs average under .50 hook, .79 above
         .60 (gwr104, both seeds; vocal groups and solos within .015 in every band). Under gwr, vocal groups' book hook
         averages .56–.57 against .42 for solos.
       - Holding writer band × label tier fixed, the vocal-group gap is .001 / .003 (gwr104), −.008 / .003 (gwc52),
         .011 / .013 (gwr52). That is within one standard error (about .012).
       - Mechanism: a project records reviewed material only if its read clears the act's own routine original
         (`WorthRecording` against `RoutineProjectRead`, which under the stock switch reads the best book song). A
         stronger writer raises the bar an outside song must clear. Under gwr the vocal-group routine read is .66–.67
         against .63 for solos, and vocal groups hold for stronger material on 39% of reviews against 29–31%. Under gwc
         (lead-singer craft) the routine reads are equal (.62 / .62, .60 / .62), as are the hold shares, and the outside
         gap closes (pooled .757 / .760).
       - So the edge is a reflection of the max-of-N writer, not a separate supply bias. Nothing to fix on the outside
         side; it follows whatever the act-level writer roll decides.
     - **Writer roll: `--group-writer-roll`** (needs `--group-writer-realism`; opt-in, not in the profile; 2026-12-01).
       - A vocal group that has a writer (the same 30% roll) takes it from a member drawn by a keyed unit over the
         lineup in personId order, without regard to creativity, so the writer's talent is one draw, as a solo's is.
         A passed-over member with creativity ≥ .55 who out-writes the chosen one starts with the part-2 strain (.15
         credit-and-money). Code: `GroupWriterRealism.FlagVocalGroupWriter`. Reads no generation-stream RNG.
       - Off is byte-identical: `gwc52-off2-1001` (new build, switch not named) = `gwc52-on-1001` on 137/137 CSVs.
       - 52 weeks, `gwo52-on-{1001,1002}` against `gwc52-on-*`; all with `--default-simulation-profile
         --writer-song-stock --period-artist-type-mix --period-family-type-mix --group-writer-realism
         --group-writer-craft`. Scores: `SimLogs/gwo52-roll-ab.txt` (scratchpad `roll_ab.py`; teen-genre launches by
         week 39) and `SimLogs/gwo52-type-ab.txt`.

         | | gwc 1001 | roll 1001 | gwc 1002 | roll 1002 | 1960–61 history |
         |---|---|---|---|---|---|
         | Vocal-group writer creativity (charted acts) | .70 | .53 | .74 | .66 | |
         | Solo writer creativity (charted acts) | .46 | .45 | .46 | .44 | |
         | Vocal-group own-song share / own hook | .30 / .76 | .18 / .72 | .30 / .78 | .26 / .68 | |
         | Vocal-group outside hook | .764 | .745 | .777 | .752 | |
         | Vocal-group routine read / hold share | .62 / .32 | .56 / .16 | .60 / .27 | .55 / .22 | |
         | Vocal-group Top 10s, own / outside / reused | 9 / 3 / 0 | 1 / 0 / 0 | 5 / 3 / 8 | 2 / 4 / 2 | |
         | Youth-group Top 10 share | .140 | .030 | .196 | .141 | .171 |
         | Youth-group Top 10 / Hot 100 | .185 | .051 | .210 | .154 | .124 |
         | Youth-group repeat rate | .30 | .00 | .11 | .08 | 3 of 32 |
         | Solo Top 10 / Hot 100 | .247 | .248 | .203 | .201 | .172 |
         | All Top 10 launches | 107 | 101 | 107 | 99 | |

       - The mechanism takes. Charted vocal groups' writers fall toward solos' (they stay above, since charting
         selects for writing). Own songs get fewer and weaker. The routine bar drops, and vocal groups' outside hook
         falls with it, as the outside-song trace predicted. Solos do not move.
       - Youth groups now convert Hot 100 → Top 10 below solos on both seeds, as history has it. Seed 1002 lands near
         history. Seed 1001 overshoots: 3 youth-group Top 10s, 1 by a vocal group.
       - (Corrected) `lineup-annual.csv` writes a row only when a calendar year closes, so 52-week runs leave it empty;
         the "0 strain departures" read was that, not the mechanic. 104-week runs show it live: `gwr104-on-1001` 1960 has
         27 strain departures among 146 charted group acts (17 credit-and-money). The passed-over strain is unmeasured.
       - Youth-group Top 10s are 3–21 a world, far below the 8-seed threshold for Top 10 shares. Not adopted.
       - **Five seeds (1001–1005), paired, 52 weeks** (`gw{c,o}52-on-100{1..5}`; both score files cover all ten runs).
         Delta is roll − gwc; SE is across the five seed pairs.

         | | gwc | roll | delta (SE) | seeds negative | 1960–61 history |
         |---|---|---|---|---|---|
         | Youth-group Top 10 / Hot 100 | .190 | .139 | −.051 (.023) | 5 / 5 | .124 |
         | Solo Top 10 / Hot 100 | .182 | .183 | +.001 (.003) | 2 / 5 | .172 |
         | Youth-group Top 10 share | .146 | .106 | −.040 (.020) | 4 / 5 | .171 |
         | Youth-group Hot 100 share | .128 | .122 | −.006 (.010) | 3 / 5 | .218 |
         | Vocal-group own-song share | .285 | .195 | −.090 (.014) | 5 / 5 | |
         | Vocal-group own hook | .772 | .702 | −.070 (.010) | 5 / 5 | |
         | Vocal-group routine read | .622 | .571 | −.050 (.006) | 5 / 5 | |
         | Vocal-group outside hook | .766 | .759 | −.007 (.007) | 3 / 5 | |
         | All Top 10 launches | 106.8 | 105.0 | −1.8 (2.6) | 3 / 5 | |

         - The writer-side effects are clean on every seed. The conversion result holds: youth groups go Hot 100 →
           Top 10 at .139 against solos' .183 (ratio .76; history .72; control 1.04). Seed 1001 is the extreme
           (−.134); without it the delta is −.031.
         - The Top 10 *share* falls further below history (.106 against .171), but the control was already low (.146).
           The gap is entry, not conversion: youth groups take .12–.13 of Hot 100 entries against .218 historically,
           and the switch leaves that alone.
         - Youth-group repeat rate does not improve: 11 of 64 Top 10 acts (.17) under gwc, 9 of 47 (.19) under the
           roll; history 3 of 32 (.09).
         - "Vocal-group writer creativity (charted)" is too thin to read per seed (seed 1004 roll: .21 on a handful
           of acts).
         - Strain departures: not measurable in 52-week runs (see the correction above).
   - **Youth-group Hot 100 entry trace (2026-12-01): the population is short of groups because the type mix was
     calibrated to year-end shares.** Scratchpad `entry.py` (launches by week 52, so ≈ chart year 1960).
     - Correction to the shares above: about 23% of launching acts have no type in the telemetry (in neither the
       population events nor lineup credits) and were scored "unknown". Imputed by name ("The …", "… and the …" →
       group; "… & …" → duo; else solo; checked against typed acts), youth groups take .149 of gwc52 Hot 100 entries,
       not .128. The tables above use the unimputed figures.
     - Funnel, gwc52 seeds 1001–1005, imputed, against 1960 (`hot100_weekly.csv`, entries by first chart year):

       | | Sim youth groups | Sim solos | History youth groups | History solos |
       |---|---|---|---|---|
       | Population share | .142 | .711 | | |
       | Launching-act share | .160 | .709 | | |
       | Launching acts that chart | .165 | .173 | | |
       | Charting-act share | .157 | .735 | .233 | .620 |
       | Entries per charting act | 1.54 | 1.67 | 1.58 | 2.14 |
       | Hot 100 entry share | .149 | .750 | .190 | .685 |

       Youth groups chart at the solo rate and as often per act as history. The whole entry gap is how many youth
       groups there are.
     - Across the switch series (52 weeks, imputed), youth-group entry share is .187 for `ptm104-genre`, .148 for
       `gwr104`, .163 for gwc (seeds 1001–1002) and .150 for the roll (five seeds). Before the writer switches, youth
       groups charted at .221 of launching acts against .173 for solos. That max-of-N edge held entry near history;
       removing it exposed the population shortfall.
     - **Cause: `PeriodArtistTypeMix` is calibrated to year-end Hot 100 shares**, which weight repeat hitmakers.
       Groups were one-off chart acts, so they are a larger share of charting acts than of year-end entries:

       | Groups (youth + adult) | 1960 | 1961 | 1962 | 1963 |
       |---|---|---|---|---|
       | Year-end share (the mix's source) | .19 | .22 | .21 | .39 |
       | All Hot 100 entries | .220 | .278 | .261 | .319 |
       | Charting acts, each counted once | .262 | .332 | .306 | .354 |

       Solos run the other way: .71 / .71 / .73 / .53 year-end against .62 / .58 / .60 / .57 of charting acts.
       Orchestras are .069 of 1960 charting acts against the mix's .030.
     - The sim's per-act charting rate is flat by type, so its population mix should match charting-act shares, not
       year-end shares. Expected effect: youth-group entry share rises toward .22. At the roll's conversion (youth .139
       against .17 overall), the Top 10 share would land near .18, against history's .171.
     - Weekly charts exist only for 1960–64; 1965–69 would need year-end shares scaled by the 1960–64 ratio, or
       another source.
   - **`--period-type-mix-act-basis`** (needs `--period-artist-type-mix`; opt-in, not in the profile; 2026-12-01).
     - `PeriodArtistTypeMix.ActKeyframes` replaces the year-end keyframes. For 1960–64 it counts distinct acts by the year
       of their first new Hot 100 entry, split within class (M:F, VG:B) by the year-end typing. For 1965–69 it scales the
       year-end class shares by the mean 1960–64 ratio of act share to year-end share (solo 1.03, duo .93, group 1.31,
       orchestra 2.25). The same three-year smoothing applies. Derivation: `SimLogs/historical-yearend-1960-69/act_basis.py`.
       1960 targets: solo .601, groups .298, orchestras .060 (year-end basis .710 / .205 / .030).
     - `--period-type-mix-check` passes 129 checks with the switch off and on (four new target checks).
     - Off is byte-identical: `gwo52-off3-1001` = `gwo52-on-1001`, 137/137 CSVs.
     - Scorer: `audit_artist_songwriting.load_world` now warns, rather than asserts, on a census launch with no
       attribution row. `gen_4768` in `gwa52-on-1004` was issued by a path with no release-strategy row; that gap
       predates this switch.
     - 52 weeks, seeds 1001–1005, `gwa52-on-*` (gwo flags + the switch) against `gwo52-on-*`. Scratchpad `entry.py`,
       untyped acts imputed by name. Scores: `SimLogs/gwa52-entry.txt`, `gwo52-entry.txt`, `gwa52-type-ab.txt`,
       `gwa52-roll-ab.txt`.

       | Five-seed means | roll | roll + act basis | 1960 history |
       |---|---|---|---|
       | Youth-group population share | .140 | .211 | |
       | Youth-group charting-act share | .162 | .227 | .233 |
       | Youth-group Hot 100 entry share | .150 | .209 | .190 (1960–61 .220) |
       | Youth-group Top 10 / Hot 100 | .134 | .183 | .124 (1960–61) |
       | Solo Top 10 / Hot 100 | .175 | .164 | .172 (1960–61) |
       | Youth-group Top 10 share | .125 | .235 | .171 (1960–61) |
       | Solo Top 10 share | .798 | .666 | .727 (1960–61) |
       | Orchestra entry / Top 10 share | .027 / .011 | .060 / .053 | .042 / about .02 |
       | Youth-group Top 10 acts with ≥2 | 9 of 47 | 19 of 72 | 3 of 32 (1960–61) |
       | All Top 10 launches | 105.0 | 104.6 | |

       - **Entry is fixed.** Youth groups reach the historical charting-act and entry shares on every seed (.184–.235
         entry).
       - **The Top 10 share overshoots**, because youth groups no longer convert below solos. Per seed their Top 10 /
         Hot 100 moves +.174, +.028, −.065, +.078, +.007 (mean +.044); seed 1001 is again the extreme. By type
         (typed acts only, five seeds pooled), vocal groups convert at .171 (roll .149), level with solos' .170. Bands
         convert at .30 (roll .13), but on only 70 Hot 100 entries. The act basis has fewer bands (1960 net band
         share .025 against .045), and those that chart carry 40% own songs at .807 hook. Bands were never under the
         writer roll: they flag the lead (70%) or a lead guitarist.
       - Orchestras overshoot entry and Top 10. The 2.25 act ratio lifts them to .06 of the population, and they
         convert at .145.
       - Repeat youth-group hitmakers rise with the count (19 of 72, .26; history .09).
       - Not adopted. The earlier projection (Top 10 share near .18) assumed the roll's conversion gap would hold; it
         did not.
     - **Conversion trace (2026-12-01): the overshoot is follow-ups after a first hit, on outside songs.** Pooled
       launches, five seeds per arm, untyped acts imputed (scratchpad `conv_build.py` → `conv.pkl`). "Teen solos" are
       solos in teen-fit genres, the like-for-like comparison, since every youth group is teen-genre.

       | Hot 100 → Top 10 | roll: youth / teen solos | roll + act basis: youth / teen solos |
       |---|---|---|
       | Entries before the act's first Top 10 | .138 / .179 (412 / 1,164) | .156 / .181 (558 / 1,002) |
       | Follow-ups after a Top 10 | .136 / .271 (66 / 317) | .316 / .237 (114 / 291) |

       - First entries: youth groups still convert below teen solos in both arms. Matched on genre × hook band, all
         entries, the gap is −.035 (roll) and +.014 (act basis).
       - Youth Top 10s rise 66 → 123. Entry growth alone (×1.41) predicts 93. First entries give 57 → 87; follow-ups
         give 9 → 36. Repeat youth hitmakers go from 9 acts with 18 Top 10s to 26 with 62. Only 19 of the 62 use the
         act's own songs, and 13 of the 26 acts are at MidTier labels.
       - At MidTier and Major labels, youth conversion goes .160 → .298 (teen solos .243 → .256) and youth Top 10s rise
         on every seed (3→14, 6→12, 2→7, 0→9, 9→15). Youth records there carry under half the solos' recognition (.13
         against .30) yet convert at the solo rate per hook band.
       - Follow-ups lean on outside songs: of youth follow-ups after a Top 10, 101 outside, 61 reused, 31 own. Their
         outside songs are strong (composition .809 against .787 for teen solos' follow-ups; roll .771). All youth
         outside launches sit at .758–.760 in both arms, so the follow-up premium is selection: hit acts at bigger
         labels get the better outside songs.
       - The roll's weak youth follow-up rate (.136) rests on 66 entries and 9 Top 10s, and seed 1001 had only 3 youth
         Top 10s. Nothing in code treats a group's follow-up differently from a solo's: `HitActCadence`,
         `ProgrammeFollowUpScheduling`, `CompetitorManager.MaterialSearch`, `AiRepertoireService` and the project
         review have no act-type logic. So the act-basis rate (.316, near solos) is the expected behaviour and the
         roll's was most likely noise.
       - Bands are not the driver: 70 Hot 100 entries, 21 Top 10s from 10 acts, two of them opening
         EstablishedHitmakers (one with 5 Top 10s).
       - **What this means.** Once a youth group has a hit, the sim gives it a solo's follow-up career on outside
         songs. Historically group follow-ups were weak: 3 of 32 youth-group Top 10 acts repeated in 1960–61, against
         36 of 90 solos, and charting groups averaged 1.58 entries against 2.14. The writer roll closed the own-song
         repeat path. The remaining group repeat path is outside material after a hit, and no mechanism makes it weaker
         for a group than for a solo.
     - The same max-of-N survives in three places the switch does not touch:
       1. `GenerateVocalGroup` flags the most creative member as writer (30% of groups);
       2. `WriterSongStock.CreditedWriters` falls back to the most creative available member (§4.4 chose this);
       3. the legacy `ArtistWriterCraft` `best` term (switch-off path) is the max over all members.
2. **Accept `onb1` as the screened candidate, or screen further?** Natural next screens are σ, or a cost on the
   own-session benchmark. Nothing here is adopted into the game profile.
3. **The group concentration that remains is a writer-population question** (how many youth groups get a strong flagged
   writer), not a song-supply one.
