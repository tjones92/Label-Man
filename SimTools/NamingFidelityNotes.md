# Naming fidelity (branch `naming-fidelity`, off `media-atmosphere`)

User-facing pass on procedurally generated act and label names. Goal: names that read as
1960s-plausible and are **true of the act they name**.

## What was wrong (measured)

From `SimLogs/branch-end-decade-market-1001-musician-recognition.csv` and `-label-directory.csv`
(seed 1001 decade, media-atmosphere):

| Failure | Count |
|---|---|
| Band names containing a first name that names **nobody in the band** | 1,304 of 1,343 (97%) |
| Bands carrying a Roman/number disambiguator ("... II", "(12)") | 340 (11% of bands) |
| Duplicate act names | 291 |
| Labels with a Roman suffix ("Capitol Records III") | 46 |
| Procedural labels wearing a real company name (RCA, Columbia, Parlophone, Starday, HMV...) | 40+ |
| "The the ..." (lexicon entry "the Ozarks" in a "The %noun% Players" frame) | 8 |

Root causes:

1. **Names were drawn blind.** `ArtistManager.GenerateArtist` builds the lineup first, then asked the
   namer for a name without passing it. Every `%firstName%` slot drew a random lexicon name; every
   "Trio", "Brothers", "and His Orchestra" was unchecked. Solo acts skipped the namer entirely
   (`stageName = members[0].FullName`), so the nickname/honorific strategies never ran in game.
2. **Label grammar hard-coded real companies** (`(Columbia|Capitol|RCA|Decca|Mercury) Records`,
   `(Stax|Volt|Chess|Duke|Ace)`, `(Starday|Monument|...)`): five-way alternations exhaust after a
   handful of labels, so the uniqueness loop fell to Roman numerals. Runtime births
   (`LabelGenerator`) drew from a separate prefix list that was also mostly real labels.
3. **Thin people pools.** 96 generic surnames for ~4,800 musicians; the country and Italian lists
   were mostly real stars (Cash, Cline, Twitty, Darin, Avalon); the black first-name list contained
   stage nicknames (Muddy, Pinetop, Reverend, Sonny Boy, Howlin') that became legal names
   ("Reverend Hunter" on bass).
4. **Real acts in the band grammar**: The Who/Move/Cream, The Association/Turtles, 1910 Fruitgum
   Company, The Weavers/Highwaymen, Muddy/Howlin', Maytals/Wailers; group-noun pools also contain
   famous act names (Supremes, Drifters, Miracles).

## Design

* **`Systems/Naming/Core/Lineup.cs`** (Godot-free). `NamingContext.Lineup` carries the act's real
  members, front person first. With a lineup:
  * every person slot (`%firstName#k%`, `%lastName#k%`, grammar `{firstName}` / `{lastName}`) binds
    to member *k* instead of the lexicon;
  * a vocal-group head count (`The %number% ...`, `{writtenNumber}`) is the lineup size, and the new
    `%ensemble%` / `%countWord%` pseudo-slots give Duo/Trio/Quartet... / Two/Three/Four...;
  * `%kinGroup%` only offers Brothers/Sisters/Family to a family act of the right sex;
  * **cast claims** are inferred from each template's literal text (no per-template authoring):
    Duo/Trio/Quartet... fix the size, "The Five ..." fixes the size, Brothers/Boys/Sisters/Girls fix
    the sex, Brothers/Sisters/Family/Twins require kin, "and His/Her" fixes the leader's sex,
    "X and the Ys" (band) needs at least three, a persons-only billing ("X & Y") caps the size at the
    persons named. A template (or a grammar rule, or a `(a|b)` option) whose claim is false of the
    lineup is not eligible. An explicit `"cast"` object in templates.json can add to the inference.
  * a final safety net (`ActNaming`'s Accept) re-checks the finished name, so a claim carried by a
    drawn word ("Quintet" from an ensemble-noun pool) is caught too.
  * no lineup (NameLab tuner, legacy callers) = the old blind behaviour, unchanged.
* **`Systems/Naming/ActNaming.cs`** (Godot-free) holds the act/label/person naming *policy*
  (routing, demographics, family acts, uniqueness, reserved names). `NameGenerator` delegates to it
  and the census harness runs the same class, so the census measures the game's code.
* **Family acts**: `ActNaming.RollFamily` makes ~3-22% of multi-member acts (genre-dependent; country,
  gospel and folk highest, sibling duos ×1.6) kin — members take the front person's surname, copied
  back onto the `Musician`s — and only those acts can be billed "The Hart Brothers".
* **Two-person billing**: duos route 60% to the new `bandName.duo` set (Sam & Dave / Mickey & Sylvia /
  The Everly Brothers shapes).
* **Uniqueness**: exact act names are unique across all genres (they were per-genre); a taken name
  tries billing variants ("Dale and the Rockets", "Dale Hart and the Rockets"; solos get a middle
  initial) before Roman numerals. Loaded worlds reserve their existing act and label names.
* **Labels**: new `label.*` grammar (plus gospel/country/teen/folk/jazz voices) over
  `Data/Naming/lexicon.labels.json` (≈400 period words + founders'-blend syllables, "Kay-Dee
  Records"); `{founder}` / `{hq}` slots so a runtime-founded label can be "Pruitt Records" after its
  founder. Collisions are on the *core* word (Records/Sound/Recording Co. stripped), and
  `Data/Naming/reserved.json` blocks ~230 real labels and ~300 famous acts of the period; the
  historical label templates are reserved at world build.
* **`ActNamePolish`**: collapses doubled articles; act and label names only.

## Calibration note — this branch is a one-time re-baseline, not inert

* Album titles and label names moved off the song-title stream (`_rng`) onto their own streams
  (`_albumRng`, `_labelRng`). Album templates embed the act's name and the post-processor draws per
  word, so renaming acts used to change how many draws album titles took and therefore every track
  title hashed into hook/production/danceability after it. That coupling is gone.
* **But act, member and label names are still a simulation input**: the label release programme keys
  its rolls on a semantic identity built from names (`LabelReleaseProgramme.LabelIdentity`:
  `labelName|founderName|...`; `ProgrammeClock.Identity`: `stageName|homeRegion|member FullNames`).
  That is deliberate (ids are sequence counters, see `keyed-rng-ids-are-sequence-counters`), and
  it means any naming change reshuffles programme rolls the way a seed change does. Treat a decade
  A/B of this branch as a re-baseline (like V3.1), not as a measured effect.

## Verification

* `SimTools/NamingCensus` — `dotnet build -c Release` there, then run the exe (copy it out of the
  repo dir if AppControl blocks it) with `LABELMAN_NAMING_DIR=<repo>/Data/Naming`, args
  `acts labels seed [--samples]`. Seeds 1001 and 2002, 7,000 acts / 1,100 labels:

  | | before (decade logs) | after (census) |
  |---|---|---|
  | names naming a non-member | 97% | 2.7-2.9%, all legitimate stage forms (Jerry→Gerald, "Sister Mable Scott", "Little Dee Dee and the Dukes") — the detector counts diminutives/honorifics |
  | false head-count / Brothers-Sisters words | (unmeasured, common) | 0 / 0 |
  | doubled article | 8 | 0 |
  | Roman/number suffix (acts / labels) | 340 / 46 | 0 / 0 |
  | exact duplicate act names | 291 | 0 |
  | labels reusing a historical name | 40+ | 0 |

* `SimTools/NamingCoreTests` — 11 new lineup-binding assertions pass (159/161; the 2 failures,
  Blues/BritishBlues nickname inheritance, fail identically on the base commit).

## Not done

* Lineup churn: when a named front person leaves, the act keeps the name (historically normal;
  a rename event is a possible follow-up).
* `GenerateMembers` has no `ArtistType.Trio` case, so a Trio-typed act has no members and is named
  blind (pre-existing).

# Song and album titles: census + grammar layer (2026-11-04)

Second pass, on titles. Audit evidence (seed-2002 decade, 4,235 records): only 2,598 distinct titles,
"I Miss You" x22; title shapes far from the real chart; word-salad from slot filling that knew a word's
mood and topic but not how it can be used.

## What was built

* **`Systems/Naming/TitleNaming.cs`** (Godot-free): song/catalog/keyed/album title policy moved out of
  `NameGenerator` (which now delegates), so the census runs the game's own code path.
* **`SimTools/TitleCensus`**: `songs albums seed [--legacy] [--samples] [--templates] [--no-world]`.
  Genre mix of the seed-2002 decade run; reports reuse, title shape against the real 1960-64 Hot 100
  (`SimLogs/historical-hot100-1960-64`, found by walking up from the binary), twelve grammar lints with
  examples, real hit titles reproduced, album-title space per genre, and (`--templates`) every template
  that fails >20% of fills. `--legacy` switches off everything below and is the baseline. Output also goes
  to `SimLogs/title-census-{legacy|current}-{seed}.txt`.
* **Grammar layer, `Systems/Naming/Core/Selection.cs` + `Data/Naming/features.json`**: grammatical features
  per word as `g*` tags (person-object verbs, abstract / mass / proper / adverbial / exclamation / gerund /
  plural / path nouns; "the X" words and bare place names tagged automatically). `TemplateEngine.Fill`
  checks each song/album slot against the text around it (like the act-name cast claims, inferred from
  the template's literal text, no per-template authoring) and redraws a word that does not fit (8 tries,
  then the attempt fails; a final whole-title pass catches constraint rerolls):
  * an object pronoun after a verb needs a person-object verb ("You Sing Me" no, "You Hold Me" yes);
  * "the" never precedes a proper name, adverb, exclamation or gerund ("Down the Tijuana", "the Always");
  * a spatial "the" (down/under/beyond/beside/on...) rejects an abstract object ("Mercy Down the
    Redemption"), and "down/up/along the" needs a path ("Down the Highway", not "Down the Vacation");
  * an abstract noun is not placed beside/under/on something ("Honor Beside the Barn");
  * a bare preposition before a singular count noun is refused ("Songs of Shack", "Live at Alley");
  * a word followed by more capitalised noun phrase is a modifier and skips the article rules
    ("at the Newport Jazz Festival");
  * no plural for already-plural, mass, abstract, proper or "the X" words ("Blue Jeanses", "Sweetnesses").
* **Post-processing**: -ing is only dropped where it is a suffix ("Sprin'", "Thin'" gone); "?" only on a
  question; no "!"/"?" on titles built around a bound name (act, lead single). `TitlePolish`: doubled
  articles collapse; the verb after a plural act agrees ("The Calloways Sing"), with "Their"/"the" to
  match; an act's article is lower case mid-title ("Here's the Dean Brothers").
* **World-wide soft uniqueness**: `NameEngine.UniqueOptions.SoftBucket` — a song title already used by any
  act is avoided for the first 24 of 30 draws (exact uniqueness stays per act / per catalog genre).
* **Real titles**: 17 verbatim hit titles removed from the pools (It's My Party, Runaround Sue, Peggy Sue,
  Be My Baby, Puppy Love, 634-5789, the Motown clauses...), and `reserved.json` gains a 226-title `songs`
  list that `TitleNaming` rejects (letters-only match, with or without a parenthetical). Ordinary phrases
  many records shared ("I Love You", "Maybe", a bare first name) are deliberately not reserved.
* Authoring bug fixed in passing: `alb_rnr_party` had a word bound of [7,8] on a five-word pattern (never fired).

## Result (TitleCensus, 4,300 songs / 1,500 albums)

| | legacy (1001) | current 1001 / 2002 / 3003 |
|---|---|---|
| distinct song titles | 56.1% | 96.9% / 98.0% / 97.0% |
| songs sharing a title | 56.8% (worst x27) | 5.5% / 3.8% / 5.4% (worst x4-7) |
| grammar lint hits per 1,000 titles | 110.2 | 0.9 / 1.0 / 0.9 |
| real 1960-64 hit titles reproduced | 4.6% (Runaround Sue x10, It's My Party x7...) | 0.7% (generic phrases only) |
| album shapes (act + single masked) | 30.7% | 33-36% |

`NamingCoreTests`: 18 new title-selection assertions pass (177/179; the same 2 pre-existing failures).
`NamingCensus` (acts) is essentially unchanged: non-member names 2.7% -> 2.4%, Roman suffixes 2 -> 4 of 7,000
(act draws reshuffle because -ing dropping changed for every name).

## What this did NOT fix — the template stage (addressed in the next section)

* **Title shape.** World uniqueness exposes that the pronoun frames ("I %verb% You", "You %verb% Me",
  "Don't %verb% Me") are a few dozen titles carrying ~13% of the song weight: once spent, draws fall to the
  big-space "Adjective Noun" templates. Two-capitalised-word titles go 24% -> 31% (Hot 100: 17%);
  parentheticals stay ~0.5% (8.8%), questions ~0.5% (4.2%), five+ words ~11% (26.7%). Proof it is space,
  not selection: `--no-world` restores the pronoun share to 12.7% along with x25 repeats.
* **Albums** are still ~35% distinct shapes; a fifth are named after the single and a fifth self-titled,
  and the genre sets have 2-4 templates. "Live at %noun%" can still draw "Downtown"/"Asphalt".
* **Thin genre sets** (folk, psych, surf, gospel, latin, hardRock: 2-3 song templates) and semantic oddities
  the rules do not see ("Odyssey Under the Ranch", "Strip Spring", "My Maybe").

## Calibration

A one-time re-baseline, like the act-name pass: every title changes, and titles feed
`GetDeterministicTrackTraits` (hook / production / danceability) and so which album tracks become singles.
Not verified in a Godot run; the census runs the same `TitleNaming` class the adapter calls, and the game
project builds.

# Title templates: shape, albums, thin genres (2026-11-04, third pass)

The grammar layer could not fix shape because the problem was space: single-slot frames ("I %verb% You")
are a few dozen titles, so world uniqueness spends them and the draws fall to "Adjective Noun". This pass
rewrites the template stage instead.

## What was built

* **Shared sets + `include`** (`ConstraintTemplateLoader`): `{ "include": "songTitle._loveClauses", "scale": 0.15 }`
  splices scaled copies of a shared set (named `kind._name`, never routed to directly) into a genre set.
  `ConstraintTemplate.Scaled` clones; ids are shared, so the satisfiability cache is too.
* **`songTitle._loveClauses`** (34 templates) over new parts of speech (`clHead`, `clVerb`, `clTail`, `clLead`
  in `lexicon.ontology.json`, kept off `verb`/`noun` so phrasal verbs never reach the grammar or old filters):
  head x verb x object x tail, so the space is thousands ("I Won't Give Up on You (Even Though I Want To)",
  "Will You Love Me When I'm Old", "Why Can't I Get Over You", "Sherry (Don't Leave Me Now)"). Heads and verbs come in
  classes that read together (wanting / longing / refusing / leaving / getting over; you-subject; imperative;
  don't; questions). Tails carry perspective tags (`clMeOk`, `clMeOnly`, `clImpOk`), so "...If You Let Me" never
  follows a "Me" object and "Not in a Million Years" never follows "Don't". About 17% of clause draws are
  parenthetical, as on the real chart. It replaces the single-slot pronoun frames in soul, trad pop, R&R, country,
  doo-wop, teen pop, blues, vocal jazz and British, at 0.1-0.25 scale.
* **`songTitle._extras`**: one-word titles (adjective / noun / adverb pools), name or word plus subtitle
  ("Tina (One More Kiss)", "Tonight (I Need You)"), "Love Is ...". Most real parentheticals are of this
  kind, not clause tails: on the 1960-64 chart, clause titles are 15.6% of titles but only 2.6 points of the 8.8% parentheticals.
* **The early-60s title-name pool had 6 names** (Johnny, Susie, Donna, Diana, Sherry, Bobby), which is why "Donna x5" and
  "Bobby x4" led the repeat list; it now has ~80. The country names lost their 1970s hit titles (Jolene, Delta Dawn, Fancy).
* **Thin genres rewritten from the period's own shapes**, each on its own pools:
  folk ("The Ballad of Nancy Riley", "The Emigrant's Daughter", "On the Banks of the Sweetwater", "Farewell to
  Galway", "Talkin' Picket Line Blues", "If I Had a Banjo"); gospel ("Precious Lord, Don't Pass Me By",
  "Some Glad Morning I'll Wear a Crown", "A Table in My Father's House", "Martha, Don't You Worry", "The Glory
  Chariot"); surf ("Huntington Pier Stomp", "Shoot the Curl"-type, "Surfer Ronnie", "Roadster Rumble", one-word
  instrumentals); psych ("Tangerine Kite", "Plastic Piper", "Juniper Lane", "See Rosemary Grow", "Voyage to the
  Edge of the Mind", "Ten Thousand Light Years Away", "Free Your Mind (Into the Light)"); latin, added because
  BossaNova outweighs psych and surf in the decade mix ("Carnival in Bahia", "Acapulco Cha-Cha", glossed titles
  "Corazón Loco (Crazy Heart)"). The old noun-connector-noun frames ("Odyssey Under the Ranch") are gone from these sets.
* **Albums**: shared `_lpOther` ("<single> and Other Golden Hits", "The Great Ballads of <act>"), `_lpDance`
  ("Mashed Potato Party", "Do the Watusi with <act>"), `_lpMood` ("Holiday in Lisbon", "Songs for Swingin' Lovers",
  "Midnight Moods"), included per genre; new album sets for folk, gospel, surf, psych and latin (BossaNova /
  LatinPop / TexMex had fallen to the generic set). Self-titled template weights halved. The genre-blind
  `albumFormat` grammar path drops from 12% to 7% of albums (TitleSelection on) and loses its objectless frames
  ("X Celebrates", "X Goes") and "X Rocks" for any genre.
* **Fixes found on the way**: the `address` love filter only ever matched "you / the one I love / my baby /
  everybody" ("Kiss Me, Everybody", "My You Won't Come Home"); address slots now use a `vocative` tag, and
  `possessed` keeps "My My Love" out. Parentheticals are title-cased as their own title. No "!" on a question
  (the roll is still made). "Elmer 'n' Ray Sing" (the `'n'` plural test could never match: no `\b` before an
  apostrophe). "and Other" is never "'n' Other". "Get Up Up, Bobby"; "My Heart Is Give Outing".
* `reserved.json` +24 titles the new frames can reach ("Love Me Tender", "Do You Love Me", "Love Is Strange",
  "Itchycoo Park", "See Emily Play", "I'll Fly Away", "Peace in the Valley", "Blame It on the Bossa Nova"...);
  bare first names stay unreserved, as before.
* Census: `--routing` (set per genre), `--dump` (all titles to `SimLogs/title-census-{songs,albums}-<seed>.tsv`),
  and an album split by build (bare single / bare act / act or single in a frame / free). The masked count folds
  every self-titled LP into one shape, so on its own it understates the shelf. The lint accepts words a set's
  own pool writes with "the" ("the Tennessee") and dance names ("Do the Cha-Cha").

## Result (TitleCensus, seeds 1001 / 2002 / 3003)

| | Hot 100 1960-64 | before (1001) | now |
|---|---|---|---|
| parenthetical | 8.8% | 0.4% | 7.4 / 7.9 / 8.1% |
| question opener | 4.2% | 0.5% | 3.7 / 3.6 / 3.4% |
| contains "love" | 9.1% | 3.9% | 7.3 / 7.3 / 7.9% |
| you/your | 13.3% | 4.2% | 14.7 / 15.0 / 14.8% |
| I-opener | 6.7% | 2.1% | 6.4 / 6.1 / 6.5% |
| one word | 9.6% | 2.7% | 7.1 / 7.0 / 6.9% |
| five+ words | 26.7% | 11.0% | 26.7 / 26.5 / 26.1% |
| two capitalised words | 17.2% | 32.4% | 19.1 / 18.4 / 19.1% |
| "blues" | 0.6% | 1.7% | 1.4 / 1.5 / 1.7% |
| distinct song titles | | 96.9% | 100.0% (0-0.1% share a title) |
| album shapes, masked | | 34.0% | 49.9 / 47.9 / 46.9% |
| album named after single / self-titled | | 20.2 / 17.1% | 17.7-20.4 / 11.9-12.5% |
| lint per 1,000 | | 0.9 | 1.2 / 0.7 / 0.9 |
| real hit titles reproduced | | 0.7% | 1.0-1.1% (one-word generics: Forever, Maybe, Tonight) |

`NamingCoreTests` 184/186 (7 new: include splicing and scaling, parenthetical casing, no "!" on questions,
`'n'` plurals; the same 2 pre-existing Blues nickname failures). `NamingCensus` acts unchanged (2.4% non-member,
0-4 Roman suffixes, 0 false claims). The game project builds. `--legacy` lint is now 76.7, not 110.2, because the
legacy switch turns off code, not data, and the data changed.

## Still open

* One-word titles stop at ~7% (9.6%): the pools (~300 words with names) run out under world uniqueness, as
  the pronoun frames used to. "Blues" is ~1.5% because RnB routes to the blues set.
* ~~FolkRock shares the revival folk set; HardRock, reggae, sunshine, bubblegum, garage are 2-6 templates~~ — done, next section.
* Older single-pool oddities remain where nothing replaced them ("Lotuses on the Work", "Vibraphone in Speedoo").
* Calibration: another re-baseline. Titles feed track traits, so every A/B against earlier runs is a seed change.

# Late-decade genre sets: FolkRock, HardRock, sunshine, bubblegum, garage, Caribbean (2026-11-04, fourth pass)

The last thin sets, rewritten the same way as folk/psych/surf: period shapes over their own parts of speech
(129 new pools in `lexicon.ontology.json`, prefixes `fr` `hr` `sn` `bg` `gr` `rg`), so nothing leaks into other sets.

| set | routes | before | now | shapes |
|---|---|---|---|---|
| `songTitle.folkRock` (new) | FolkRock | shared revival folk | 15 + clauses/extras | "Eve of Destruction", "Universal Soldier", "California Dreamin'", "Like a Rolling Stone", "It Ain't Me, Babe", "Summer in the City", "Elusive Butterfly", "Standin' in the Rain", the imperative, the plain line |
| `albumTitle.folkRock` (new) | FolkRock | revival folk | 11 | "Wednesday Morning, 3 A.M.", "Parsley, Sage..." lists, "Songs from Big Sur", one-word LPs |
| `songTitle.hardRock` | HardRock, ProtoMetal | 2 | 14 + | "Born to Be Wild", "Black Magic Woman", "Bad Moon Rising", "Crosstown Traffic", "Dazed and Confused", "Good Times, Bad Times", "Kick Out the Jams", "Spirit in the Sky", "I'm a Man", one-word riff titles |
| `albumTitle.hardRock` (new) | HardRock, ProtoMetal | generic `albumTitle` | 9 | "Wheels of Fire", "Cheap Thrills", "Are You Experienced", "Heavy", "Live at the Fillmore" |
| `songTitle.sunshine` | SunshinePop, BaroquePop, PopRock | 2 | 12 + | "Windy", "Walk Away Renée", "Pretty Ballerina", "Kites Are Fun", "Pleasant Valley Sunday", "Incense and Peppermints", "Groovin'", "Sunshine Girl", "A Beautiful Morning", the invitation |
| `albumTitle.sunshine` | same | 2 | 10 + mood/other | "The Magic Garden", "Pisces, Aquarius, Capricorn...", "Along Comes ...", one-word LPs |
| `songTitle.bubblegum` | Bubblegum | 3 | 17 + | "Sugar, Sugar", "Yummy Yummy Yummy", "Goody Goody Gumdrops", "Simon Says", "1, 2, 3, Red Light", "Gimme Gimme Good Lovin'", "Sugar and Spice", "Bubble Gum Music", "Down at Lulu's" |
| `songTitle.garage` | GarageRock | 6 | 12 + | "96 Tears", "Psychotic Reaction", "Liar, Liar", the taunt, "Pushin' Too Hard", "Hey Little Girl", "Mr. Pharmacist", "The Witch" |
| `songTitle.reggae` | Ska, Rocksteady, Reggae | 2 | 17 + | "Train to Skaville", "Shanty Town", "Tougher Than Tough", "Rudy, a Message to You", "Oh Carolina", "Rivers of Babylon", "Return of Django" (1966+), "Rock Steady ..." (1966+), "Johnny Too Bad", "Dancing Mood" |
| `albumTitle.reggae` (new) | same | generic | 9 | "Ska Authentic", "Reggae ..." (1968+), "Battle of the ...", "Tougher Than Tough" |

Garage and bubblegum albums grew from 2-4 to 7-8 templates. The old generic adjective-noun frames stay at low weight;
the noun-connector-noun frames ("Sheriff Beside the Wanderer", "Queen in the Cowgirl") are gone from these sets.
`reserved.json` +170 real titles the new frames can reach (both "-in'" and "-ing" spellings, since the match is letters-only);
`features.json` tags "war" abstract ("Rumors of War", and no more "Under the War").

`TitleCensus --genres A,B,...` measures only the named genres, equally weighted: these sets are ~2% of the decade mix,
too small to see there.

## Result

Focused census (`--genres FolkRock,HardRock,ProtoMetal,SunshinePop,BaroquePop,Bubblegum,GarageRock,Ska,Rocksteady,Reggae`,
2,400 songs / 1,200 albums, seed 1001), committed data vs now:

| | Hot 100 1960-64 | before | now |
|---|---|---|---|
| two capitalised words | 17.2% | 45.3% | 17.2% |
| parenthetical | 8.8% | 0.1% | 6.1% |
| five+ words | 26.7% | 5.8% | 21.8% |
| you/your | 13.3% | 2.5% | 15.6% |
| lint per 1,000 | | 0.6 | 0.0 |
| album shapes / free albums distinct | | 49.6% / 92.9% | 44.9% / 77.4% |

The album "distinct" figures fall because the new sets use a few fixed-phrase pools ("Funhouse", "Weathervane").
The old numbers came from free adjective+noun draws ("Cerulean Eclipse") that were unique but read as random.
Decade mix, seeds 1001/2002/3003: shape metrics within ±0.5 pt of the third pass, songs still 100% distinct,
no template fails >20% of fills, lint 0.7 / 0.7 / 1.7 (3003's hits are in older shared frames, reshuffled). `NamingCoreTests`
184/186 (the same 2 pre-existing failures). Game project builds.

## Still open

* ~~"!" endings ~15% in these genres~~ — fixed, next section.
* British (6 templates incl. includes), protoPunk (4) and funk (5) song sets are still thin; band-name sets for folk (2),
  reggae/bubblegum/sunshine (2) were out of scope.
* Calibration: another re-baseline for these genres' track traits.

# Exclamation marks (2026-11-04)

`PostProcessor.Punctuation` added "!" with chance `(punctuationIntensity - 0.6) x 1.2`: 30-42% of titles in the
loudest voices (HardRock 0.85, GarageRock 0.9, Bubblegum 0.95) and none at all below 0.6. Real rates are low:
0.4% of 1960-64 Hot 100 titles end in "!", 1% of the 1965-69 sample (2 of 99: "Help!", "Stop! In the Name of
Love"), and the loud genres' hits mostly did without ("96 Tears", "Yummy Yummy Yummy", "Sugar, Sugar").

Now `(intensity - 0.4) x 0.06` with TitleSelection on (legacy keeps the old rule): rock 'n' roll / teen pop 1.2%,
soul 0.6%, bubblegum 3.3%, crooners and country 0. The roll still depends only on the genre, never on the wording,
but genres between 0.4 and 0.6 now draw it, so their title streams reshuffle (part of the same re-baseline).

| ends "!" | Hot 100 | before | now |
|---|---|---|---|
| decade mix 1001 / 2002 / 3003 | 0.4% | ~0.9-1.2% (all from loud genres) | 0.4 / 0.2 / 0.5% |
| late-decade genres (focused census) | | 14.5% | 1.8% |

The census now reports "ends !" on its own row. "?" is unchanged and stays low (0.1-0.3% vs 0.63%): it only
lands on question titles in voices above 0.4.

# Audit pass: "?", band names, one-word and "blues" titles, labels (2026-11-04)

## "?" on questions

On the 1960-64 chart 14% of question titles carry "?" in every genre ("Are You Lonesome To-night?", "What Kind of
Fool Am I?"). The legacy rule allowed it only above 0.4 intensity, at 0-16%. Now `0.08 + 0.12 x intensity` (10% at
0.2, 19% at 0.9), still only on a question. Decade mix "?" endings go from ~0.1-0.3% to ~0.6-0.7% (chart 0.63%).

## Late-decade band names

The NamingCensus samples showed the thin band sets (2-6 generic adjective+noun templates) were the weakest names
left: "Fight Haze", "Lipstick Wind" (hard rock), "The Luminescent Illusion" (psych), "The Angelic Satellites" (sunshine),
"The Sad Trio" / "The Rain Three" (the folk trio grammar's `{adjective:universal} Trio` / `{noun:universal} Three`).
Rewritten from period shapes over 54 new `bn*` pools:

| set | shapes |
|---|---|
| `bandName.folk` / `folkTrio` / `folkDuo` (template sets now override the grammar) | "The Kingston Trio", "The Highwaymen", "The Rooftop Singers", "The New Christy Minstrels", "Peter, Paul and Mary", "Ian & Sylvia", kin billing |
| `bandName.folkRock` (new) | "The Byrds" (misspelt bird), "Buffalo Springfield", "The Leaves", "Fairport Convention", "We Five" |
| `bandName.hardRock` | "Iron Butterfly" / "Blue Cheer" heavy-light pair, "Cream" / "Mountain" / "Steppenwolf", "The Amboy Dukes", "MC5", "Grand Funk Railroad", "Sir Lord Baltimore", "The Jeff Beck Group" |
| `bandName.psych` | "Strawberry Alarm Clock", "Country Joe and the Fish", "Love", "The Mothers of Invention" |
| `bandName.sunshine` | "The Yellow Balloon", "The Association", "Spanky and Our Gang", "The 5th Dimension", "Sagittarius" |
| `bandName.bubblegum` | "The 1910 Fruitgum Company", "The Ohio Express", "The Lemon Pipers", "The Music Explosion" |
| `bandName.reggae` | "The Clarendonians" / "The Heptones", "The Paragons", "The Righteous Flames", "Desmond Dekker and the Aces" |
| `bandName.garage` | "The Remains", "The Shadows of Knight", "Sam the Sham and the Pharaohs", "Count Five", "The Music Machine" |

Person slots bind to members as before; counts come from `%countWord%` / `%ensemble%`; leader titles are gender-neutral
(Country Joe, Captain, Professor). Folk-rock trios no longer route to the folk trio set. `reserved.json` +113 acts (the
real names each shape could reach, including backing bands: Aces, Pharaohs, Holding Company).
NamingCensus seeds 1001 / 2002: false head-count / kin claims 0 / 0, duplicates 0, non-member names 2.4 / 2.7%
(stage diminutives, unchanged). Samples: "The Topanga Convention", "Frozen Lullaby", "The Toledo Wardens", "Mesa",
"Cinnamon Barometer", "Electric Duane and the Glee Club", "The Tulsa Express", "The 1898 Jellybean Company".

## Titles: one-word, "blues", R&B

* **Instrumental one-word pool** (`instOne`, 70 place and mood words, none a period hit: "Marrakesh", "Portofino",
  "Moonmist", "Barcarolle") in easy listening, jazz and crooner pop, which had 1.6-6% one-word titles.
  Decade one-word 6.3-7.0% -> 7.3-8.0% (chart 9.6%).
* **R&B** routed to the blues set (every 20th R&B title had "Blues"). New `songTitle.rnB` = soul x1 + blues x0.55
  ("Shop Around", "Hit the Road Jack" read as both). Jazz "Blues" frames and folk's talking blues halved.
  Decade "blues" 1.3-1.6% -> 1.1-1.2% (chart 0.6%; jazz and blues records are off-chart, so the game's rate is plausible).
* **Nested includes**: the loader now resolves `include` depth-first, so a set can include a set that has includes
  (`songTitle.rnB` -> soul -> `_loveClauses`) whatever the file order; cycles terminate. No existing set nested, so
  earlier output is unchanged. Reserved +26 songs (W.C. Handy blues, instrumental standards: "Exodus", "Moonglow").

## Labels

"Voice of Sanctified Records" (an adjective after "Voice of") now draws a noun list; the major-label
"Dominion-Meadowlark Records" hyphen join becomes "{corporate} Artists Records" ("United Artists" shape).

## Tests

`NamingCoreTests` 189/189: three new include tests (nesting, scale product, cycle), and the two long-failing
Blues nickname tests fixed. They hard-coded 0.9, but BluesRoot was deliberately lowered to 0.45, so they now test
the inheritance instead of the number. TitleCensus decade 1001/2002/3003: lint 1.0 / 0.5 / 0.5, no template fails >20%.

## Still open

* One-word titles 7.3-8.0% vs 9.6%.
* ~~British (6), protoPunk (4), funk (5) song sets~~ and ~~`bandName.garageEarly`~~ — done, next section; gospel / girl-group / teen-pop / surf / latin band sets (3 each)
  are serviceable but small.
* Calibration: names and titles are simulation inputs (programme identity, track traits), so this pass re-baselines too.

# British, proto-punk, funk titles; early garage band names (2026-11-04)

The last thin sets named in the audit pass. Same method as the fourth pass: period shapes over their own pools
(61 new pools in `lexicon.ontology.json`, prefixes `bt` `pk` `fn` `bnGe`; `fk` was already folk's), the old
generic frames kept at low weight.

| set | routes | before | now | shapes |
|---|---|---|---|---|
| `songTitle.british` | BritishBeat, BritishPop, BritishInvasion | 4 + extras/clauses | 15 + extras/clauses | "She Loves You" third-person lines, "Bits and Pieces" pairs ("Buttons and Bells", "Teacups and Lollipops"), "Waterloo Sunset" place titles ("Mersey Bridge", "Boxing Day Rain"), "Last Bus to Southend", "Mrs. Higgins" / "Auntie Huxtable", "A Well Respected Man", "Happy Jack" ("Clever Sid"), "Pictures of Lily" ("Dreams of Rosie"), "Saturday Again", "I'm Into Something Good", plain beat lines ("Leave It Out", "Can't Stop Thinking") |
| `songTitle.protoPunk` | ProtoPunk | 4 | 16 + extras | "I Wanna Be Your Dog" ("I Wanna Live Fast"), "No Fun" ("No Good", "Dead End"), "Venus in Furs" ("Saint in Rubber"), "White Light/White Heat" (same-colour echo), "Sister Ray" (gendered kin + name: "Auntie Sue", "Big Jack"), "Waiting for the Landlord", "Down on the Strip", "Ann Arbor Is Calling", "All Yesterday's Strangers", "Rocket Reducer No. 62" |
| `songTitle.funk` | Funk | 5 | 17 + extras/clauses | "Cissy Strut" ("Possum Shuffle"), "Funky Broadway" ("Funky Sidewalk"), "Mother Popcorn" ("Brother Neckbone"), "I Got You (I Feel Good)" ("Hit It (All Night Long)"), "Cold Sweat" / "Soul Finger" ("Brand New Pocket"), "Time Is Tight" ("The Rent Is Hard"), "It's Your Thing", "Say It Loud"-type message lines, "Ain't It Funky Now", "Do the Pigfoot", one-word ("Pepperpot"), "Part 1" kept |
| `bandName.garageEarly` | GarageRock before 1966 | 2 (animals/birds) | 12 | "The Kingsmen" ("The Viceroys", "The Courtiers"), "The Trashmen" ("The Hatchetmen"), "The Rockin' Ramrods" ("The Fabulous Valiants"), "Paul Revere and the Raiders" ("Dion and the Bandits", "Robin Strong and the Deputies"), "The Bobby Fuller Four" (head count from the lineup), "The Sir Douglas Quintet", car / space-age plurals ("The Corvairs", "The Jetliners"), "The Amarillo Rogues", noise agents ("The Howlers"), animals at low weight |

Person slots bind to members as before (the leader's diminutive is allowed: "Petey 'n' the Torches"); the count and
ensemble words come from the lineup with a cast size of 3-7 / 3-6. A drafted "Skip and the Buccaneers" nickname frame
was dropped: the nickname named nobody in the band. `reserved.json` +101 songs (the real titles each frame was modelled
on and its near neighbours: "Chelsea Morning", "Ups and Downs", "Soul Shake", "Get On Up"...) and +8 acts; the pools
leave out real acts already reserved (Monarchs, Regents, Rivieras, Skyliners, Cuff Links) and generic backing words are
deliberately not reserved, because a reserved act also blocks "X and the <act>".

`NamingCensus` gains `--genres A,B`, `--years 1962-1965` and `--sample-count N` for focused runs, like TitleCensus.

## Result

TitleCensus, `--genres BritishBeat,BritishPop,BritishInvasion,ProtoPunk,Funk`, 2,400 songs, seeds 1001 / 2002:

| | Hot 100 1960-64 | before | now |
|---|---|---|---|
| two capitalised words | 17.2% | 32.7 / 31.1% | 19.9 / 19.5% |
| five+ words | 26.7% | 20.2 / 21.6% | 23.8 / 24.8% |
| one word | 9.6% | 9.6 / 10.0% | 8.3 / 9.1% |
| parenthetical | 8.8% | 12.2 / 13.3% | 12.2 / 11.9% |
| you/your | 13.3% | 17.3 / 17.4% | 19.0 / 18.9% |
| I-opener | 6.7% | 7.2 / 7.5% | 8.7 / 9.4% |
| lint per 1,000 | | 2.1 / 1.4 | 0.7 / 0.0 |

You/your and I-openers run above the chart here because the beat-group voice keeps a larger share of love clauses
(0.18) than the decade mix. Decade mix, seeds 1001/2002/3003: every shape row within ±1 pt of the previous pass, songs
100% distinct, no template fails >20% of fills, lint 1.2 / 1.6 / 0.9. The lint hits are false positives in older shared
frames ("in the Middle of the Night", "Wake Up the Town"), reshuffled, not in the new sets.

NamingCensus, GarageRock 1962-65, 1,500 acts: the one non-member hit is "Larry and the Hustlers" for Lawrence (a
diminutive the detector does not know); head-count / kin claims 0 / 0, duplicates 0. Decade seeds 1001 / 2002:
non-member 2.5 / 2.4% (stage diminutives, as before), Roman suffixes 0 / 2, false claims 0. `NamingCoreTests` 189/189.
Game project builds.

## Still open

* One-word titles in the decade mix 7.9-8.1% (chart 9.6%).
* Gospel / girl-group / teen-pop / surf / latin band sets (3 templates each) and folk-rock / reggae / sunshine
  albums are serviceable but small; British, funk and proto-punk albums still use the generic and shared sets.
* Calibration: another re-baseline for these genres' track traits and programme identities.

# Descriptive lines: fact-gated wording (2026-11-05)

Playtest 2026-11-04: impression lines repeated word-for-word across acts ("Confident and convincing singing · room
limits detail"). Same problem in the chart/record/act/label trade-paper blurbs and the Rolodex reads: one fixed line per
band, so the world read flat. Some blurb lines also invented states ("Banned in several Southern states", "the
industry is watching", "Steady performance across all regions" on a record no region knew).

**Rule.** Every phrase names a state the simulation holds, or it is not offered. Wording is an `(when, text)` pool
(`Systems/Naming/Descriptors/Phrase.cs`); a pool whose facts are all false says nothing. Two phrases may describe the
same state in different words. Picks are a pure hash of the subject (act + observation, record + week, label, DJ),
so a card reads the same when reopened and nothing draws from a game stream.

* **Scouting impressions** (`ScoutingImpressionPhrases`, facts from `PlayerDesk.ImpressionFactsFor`). Each axis is a
  head (impression strength) plus at most one observed clause: the lead singer by first name (only when exactly one
  lead vocalist was on stage), backing voices, parts on stage, no drummer, players sitting in, originals / covers
  counted from the set, the set's genre span, partial coverage, who stayed, calls for songs, arrivals, a thin crowd.
  "Best / weak spot" heads only when that axis clearly leads or trails the others. "Room limits detail" is replaced by
  the room's own blind spot in a few words (tooltip keeps `SceneRoomCharacter.Masks`); the coffeehouse "band drive"
  note is not shown for a solo act. Full notes, the evidence summary and rehearsal/demo notes use the same reads.
* **Trade press** (`TradePressPhrases`, facts gathered by `JournalisticDescriptor`). A record blurb is the position
  line plus up to three families: chart run, hook / danceability, sound (production trait + master production
  style), shape (form, meter, vocal approach, lyric mode, instrumental, duration from master taxonomy), origin (cover
  of whose record, standard, traditional, self-written, named writers), title content tags (`SongContentTags`),
  buzz (radio heat, word of mouth, regional breakouts), store sales week on week, Grammy. Removed: the controversy
  pool (cosmetic field; the claims were invented). Act files add lineup, formed year, founders / departures, label,
  chart weeks; label files use tier instead of `budgetLevel`, plus founding, roster and hits. Regional hint is empty
  when no region knows the record. Movement lines can name the places moved.
* **Rolodex passive reads**: same gates, two or three wordings each, keyed on the DJ.
* Side fixes: `DescribeLabel` drew from the global `GameRandom` stream every time a label file opened (UI-only caller,
  so no sim effect in audits, but it moved the player's world). Dead `GetSalesCommentary` / `GetContextCommentary` /
  `GetQuickSummary` / `GetGenreDescription` (global-stream draws, no callers) removed.

**Census** (`SimTools/DescriptorCensus`, 4,000 synthetic subjects each, every gate checked; exits 1 on a violation):

| scouting axis | old distinct | new distinct | old P(two acts same line) | new |
|---|---|---|---|---|
| Vocals | 8 | 489 | 18.5% | 1.4% |
| Playing | 12 | 1,633 | 12.6% | 0.6% |
| Material | 6 | 1,622 | 18.4% | 0.3% |
| Stage presence | 6 | 536 | 21.2% | 0.7% |

Two acts sharing at least one identical impression line: 52.7% → 3.2%. Record blurbs: 550 distinct body sentences
(was 24 + 4), the commonest appears in 6.6% of blurbs, blurbs with no body sentence 11.5% → 0%. All gates held.

Real-save probe (Autosave 1, Feb 1960, temporary headless driver) caught what the census could not: a crash on covers
with no original-artist id; placeholder writer credits ("A Staff Writer song.", now dropped, publisher named
instead); LPs described as Hot 100 records and given song-level lines (an LP now reads against the LP chart and gets
only run / sound / buzz / sales / awards); "A classic AABA song" on most records (AABA is the catalogue default, so it
is not mentioned); region prepositions ("in the Rockies", "on the West Coast"); "a Easy Listening streak"; the
full-notes coffeehouse "band drive" caveat on a solo act.

# Playtest fixes (2026-11-05)

* **Formed year vs founders.** Opening-world acts are dated 0-5 years before 1960, but `GenerateMembers` stamped every
  founder with 1960. `ArtistManager.AlignFoundersWithFormation` sets founders to the formed year at generation and on
  load (repairs old saves). Draws nothing, but `joinedYear` feeds band-life tenure (pair strain, growth, contact
  edges), so AI worlds shift slightly: needs a short paired run before the next decade A/B.
  An act that formed in 1956 and first recorded in late 1959 is left alone: years of gigging before a first record
  is period-normal.
* **Presence.** You are in one venue at a time (`PlayerDesk.ScoutingPresence`). GO HERE walks across town (20 min);
  hearing or waiting for a set walks you there (the walk comes out of a wait, and a set you'd miss on arrival refuses
  before spending anything); driving to another town or a new day puts you nowhere. Introductions, booker questions,
  tips and booker number requests need you at that venue.
* **Numbers.** Ask a member after a set (85%) or a booker who has had the act play (35% + 10% per bill you've heard
  there, cap 85%); keyed per season, a no stands until the season ends. With a number you can ring the act from
  anywhere, 9:00-21:00, when they aren't on stage: arrange a return meeting / rehearsal / demo or ask about past
  label decisions. Phone meetings use their own source id, so they don't consume the heard set's post-set invitation.
  Terms were never presence-gated (the card's TALK TO THEM); the "catch their next set to talk terms" news now says so.
* **Minutes, not hours.** Booker question 10 min, tip 15, past label decisions 20, number 5 (act) / 10 (booker), call
  10. Arranged meetings keep their real length.

# Every title path through the engine (2026-12-24)

Audit on a real playthrough's autosave (18 Feb 1960). The title census only ran `SongTitle`, which most songs don't use:

* **Publishing offices** (`WriteOfficeSong`, the `AddedOffices` loop) joined random halves of real hits ("Rock Around" +
  "the Clock"): 1,168 songs, 434 distinct titles, 67 of them real hits word for word, plus "Get a On", "Sea of Night Away".
* **Writers' books and opening histories** used `KeyedSongTitle`, which checked neither duplicates nor real hits: 43% of
  3,588 book songs shared a title ("Angel" x14); a replica reached 66% at 40,000 songs, with 1.2% real hits.

What changed:

* `ClaimSongTitle` (stored songs): still keyed, so it moves no title stream, but it tries up to 24 variants of the key,
  refuses real hits, and is checked against and recorded in the world's used titles. Book songs, office songs, opening
  histories and the native repertoire use it. A song dropped from a full book gives its title back.
* `KeyedSongTitle` (a scene act's unrecorded song, recomputed on every read) stays pure and now refuses real hits. It can
  still repeat across acts, because it records nothing.
* The spliced banks are gone. Office songs still spend the two draws they took, so their traits are unchanged.
* **World limit:** a one-word title may belong to three songs, a longer one to one, and an act never repeats its own. With no
  repeats at all, one-word titles nearly vanished. 14% of real 1960-64 entries share a title; the runtime path now gives 13.5%.
* Ordinary saves don't store used titles, so a load rebuilds them from the world's songs, counting each song id once.
* Data: "owNoun" and "words" were listed as words, so a song could be called "OwNoun". "One Steps to..." is "One Step to...".
* `TitleCensus` reports every path by default (`--books N`), and how title shapes drift as titles run out.

Like every title change this re-baselines the sim (titles feed track traits).

## What the real Hot 100 says, by year (3,434 title/act entries, 1960-64)

| % of titles | 1960 | 1961 | 1962 | 1963 | 1964 |
|---|---|---|---|---|---|
| mean words | 3.38 | 3.42 | 3.68 | 3.52 | 3.79 |
| one word | 12.2 | 13.5 | 8.5 | 9.4 | 8.8 |
| you/your | 12.2 | 11.7 | 12.8 | 11.9 | 17.8 |
| opens with I | 4.3 | 7.0 | 6.9 | 6.0 | 9.3 |
| "baby" | 1.6 | 2.9 | 3.1 | 3.9 | 4.0 |
| dance words | 2.5 | 3.0 | 7.5 | 3.6 | 2.1 |
| theme/from | 1.7 | 1.0 | 0.9 | 0.6 | 0.4 |
| night/moon/dream/star | 4.6 | 6.2 | 4.2 | 2.4 | 2.4 |

* Overused by the generator (real % vs game %): romance 0.0/1.0, after 0.1/1.6, sweetheart 0.1/1.3, darling 0.1/1.1,
  luck 0.1/1.1, at 0.6/2.3, down 0.7/2.1, precious 0.0/0.6.
* Missing or rare: be 2.0/0.5, what 1.7/0.4, good 1.1/0.2, lonely 0.9/0.2, cry 0.9/0.2, you're 0.9/0.2, world 0.8/0.0, him
  0.5/0.0, happy 0.5/0.0, he's 0.4/0.0, big 0.6/0.1, "(Part 1)" 1.3/0.0. "he's" and "cried" are in no naming file.
* The generator writes to "you" and rarely about "he", "she" or the singer's own state.
* No full chart is held for 1965-69, only top tens for 1968-69 and year-end lists.

### Engine checks on the final title paths

A world resumed from its week-4 checkpoint matched the straight run in 71 week-stamped output files (58,296 rows). The files
that differed are ones a resumed run does not rebuild in full (yearly and career ledgers); every title compared across the two
runs was the same. Save/load round trip and `--writer-song-stock-check` pass. The desk check passes on seeds 2002 and 3003;
on 1001 no unsigned act has two flagged writers, so its fixture cannot be set up.

### The realism scorecard (`SimTools/title_realism.py`)

`TitleCensus 0 0 <seed> --by-year 1500 --out <dir>` writes 1,500 songs and 500 albums per year, 1960-69, in history's genre
mix for that year. `title_realism.py` compares them with a weekly chart file: title shapes by year, over- and underused words,
drift, and a classifier told to pick out the generated title (0.50 = cannot tell). Baseline before any tuning, songs 1960-64,
seeds 1001 / 2002:

| | 1960 | 1961 | 1962 | 1963 | 1964 |
|---|---|---|---|---|---|
| Classifier | .738 / .746 | .766 / .797 | .781 / .778 | .801 / .795 | .811 / .804 |
| Real against real | .42 | .46 | .51 | .48 | .49 |

Largest faults: a gerund or noun forced onto a place ("Holding in the Hollow"); almost no he/she/him/her (0.1% against 2-4%)
or we/us; "is/are/be" at half the real rate; no "(Part 1)" or "Theme from"; few numbers; "love" fading when history's grew;
"a" rare and "the", "me", "in" too common. One-word titles fall from 20% to 4% because the one-word pool runs dry in the test.

**All ten years.** Chart files: `SimLogs/Research/billboard-utdata/` (utdata/rwd-billboard-data, MIT, downloaded 2026-12-24).
Hot 100: every week of 1960-69 has 100 rows, and 99.8% of 1960-64 positions match the local billboard.com copy. Albums begin
15 April 1967; records already charting then are dated from their weeks on the chart, and those from before 1967 are left out.

| Classifier, seeds 1001 / 2002 | 1960 | 1961 | 1962 | 1963 | 1964 | 1965 | 1966 | 1967 | 1968 | 1969 |
|---|---|---|---|---|---|---|---|---|---|---|
| Songs | .71/.71 | .78/.80 | .80/.77 | .80/.80 | .83/.80 | .78/.79 | .83/.79 | .79/.80 | .80/.80 | .77/.81 |
| Albums | | | | | | | | .78/.79 | .79/.81 | .80/.80 |

Real against real runs .45-.54 for both. The score rises from 1960 to 1961-64 and is then flat, within about .04 seed noise.

Album faults, 1967-69: "X and Other <adjective> <noun>" 5-7% against under 1%; "Do the <dance>" and other dance words 3-5%
against 0.1-0.4%; "Sings", "Songs", "with", "Blues Band" too common; one-word titles 2-3% against 8-15% and rising; no
"Vol. 2"; "Greatest Hits" about two thirds as common as it should be; named for the act 10-12% against 4-7%. Small defect: "An Evening With"
and "An Evening with" are both produced. The 1967-69 album figures say nothing about 1960-66.

## Everyday songs, tuned to the chart by year (2026-12-24)

**Cause.** The pools of full-sentence titles were tiny (soul 8, doo-wop 8). Once they ran out, nearly everything fell back on
the "I ... You / ... Me" clause module, so "you" and "me" took over later in the decade and "love", "is" and one-word titles fell.

**What changed**
- `lexicon.songs.json`: about 2,670 phrase parts that agree with each other, used by four shared modules in `templates.json`:
  `songTitle._everyday` (he/she/we, is/are/be, love, numbers, your/his/her, if you...), `._dances`, `._soulSides` ("(Part 1)")
  and `._themes` ("Theme from ..."). Each genre set includes them at its own share.
- `"years": {"1960": 1, "1966": 0.4}` on a pattern, an include or a word group makes it rise and fall by year (`YearCurve`).
  Word pools are now cached by year; before, the first year drawn in an epoch set the era weights for the whole epoch.
- Dropped the soul patterns that put any gerund in any place ("Holding in the Hollow"); cut the weight of "X of Y" patterns.
- "An" before a vowel; no "?" on a clause ("What a Night", "When You Smile"); "'n'" is rare in song titles.
- `reserved.chart.json`: every Hot 100 title of 1958-69 with three or more words (4,525) is blocked. Shorter ones may recur.

**Result** (full chart, mean of ten yearly classifier scores, seed 1001): .79 before, .67 after (.67 on seed 2002). Yearly
shape checks off: 5-12 of 23 before, 0-3 after. Tuned on one fixed half of the chart (`--part tune`); on the half never used
for tuning (`--part hold`): .74 before, .64 / .63 after. Scores are comparable only at the same history size: a bigger sample
trains a sharper classifier. The final scores include the block list, which costs a little realism.

**Still off:** he/she about twice the real rate before 1963; "and" half the real rate; dance titles still 2% in 1969 against
0.4%; one-word titles 17% falling to 4% against a steadier 8-13%, because that pool still thins late in the decade.

**In the game:** the 8-week game-profile run (seed 1001) finished without errors; the writers' book check (45) and the 3-week
save/load round trip pass. The desk check passes with the game profile on seed 5005; on 1001, 2002, 3003, 4004, 6006 and 7007
its world has no unsigned act with two flagged writers, so its fixture cannot be built. The old title data gives the same
result on all seven seeds. Without the profile it passes on 2002 and 3003 (the runs quoted earlier in this file left it out).

## Album titles, tuned to the LP chart by year (2026-12-24)

**Data.** `album_chart_csv.py` turns the Kaggle Billboard 200 file into the weekly CSV the scorecard reads: 17 Aug 1963 to 1969,
2,943 albums, casts, soundtracks and various-artists LPs left out. Earlier weeks in that file are one chart copied 32 times.
It agrees with the utdata file on 99-100 of the top 100 wherever both exist. No licence is stated, so it is only measured
against: nothing from it is in `Data/`. 1960-62 has no weekly source; those years follow the 1963 mix and the title curves.
The scorecard now masks the act's name in album titles ("Zact"), so it judges the wording, not whose name it is.

**What was wrong.** The act's name was in 35-46% of titles (real 25-31%), "...and Other..." in 4-8% (real 0-2%), "Sings/Plays"
and "Songs/Music" at 2-4 times the real rate, one-word titles at 2-5% (real 4-18%), and no "Vol. 2". The generator did not know
what the record was: a hits package could be "Sings Lullabies" and a studio debut "Greatest Hits" or "Live at ...".

**What changed**
- `AlbumFacts`: the title is told whether the LP is a studio set, live or a hits package (`Album.albumFormat`) and how many
  LPs the act has out. Packages use `albumTitle._package`, live LPs mostly `._live`; a pattern can carry `"needs"`: "debut",
  "earlier", "second" or "singer". A package whose name the act has already used becomes ", Vol. 2".
- Shared sets `albumTitle._lead/_frames/_words/_phrases/_late/_programs` (words in `lexicon.albums.json`), at each genre's
  own share with year curves. "!" ends about 10% of titles to 1966 and 2-3% by 1969.
- A title track drops its part number and usually its parenthetical; half of those over five words are not used.
- Dances wait for their year in album and song titles (no "Do the Freddie" in 1960). An act's name is quoted whole.
- Soundtrack and cast LPs are named for a film or show ("Night Train to Istanbul", "The Mayor of Mulberry Street"); score cuts
  are named cues, and other cuts are songs with names of their own instead of "(cue 6)" and "(song 10)".
- `reserved.chart.json` also blocks 511 charted LP titles of 1967-69 (three or more words, from the utdata file).

**Result** (mean of the seven yearly classifier scores, seeds 1001 / 2002)

| | before | after |
|---|---|---|
| tuning half | .691 / .686 | .606 / .595 |
| held-back half | .688 / .671 | .627 / .608 |
| all, seed 1001 | .713 | .650 |

Yearly shape checks off, whole chart: 5-9 of 33 before, 0-4 after.
In the game: a 12-week game-profile run, save/load, the writers' book check and `--folk-easy-check` pass (that check called a promo
method with an old argument list; fixed). All 30 packages that charted in the 12 weeks were titled as packages.

The census assumes 10% packages and 6% live LPs, near the real chart. The game's own mix is a matter for the sim, not the titles.

## People (2026-12-24)

**What was wrong.** Members had about 234 first names and 300 surnames per genre, and "Fabian", "Dion" and "Duane" were the
commonest names in every white genre. Latin, Tex-Mex, bossa nova, ska and reggae acts were all named like white Americans.
Bookers, dealers, promoters, producers, applicants, TV hosts and managers' relatives each had their own list of 8 to 46 names.

**What changed**
- One pool for everybody: `lexicon.people.json` (104 groups, 10,220 words) plus the lists in `lexicon.json`. `firstName` is
  people born about 1930-50, `elderName` people grown by 1960, `lastName` by background.
- `PeopleNames` draws a family background first, then both names from it. 22 backgrounds; the shares by genre, trade, city and
  region are in `people.mix.json`. **The shares are judgement, not a fitted data set.**
- An act usually shares a background. `Musician.background` is saved, and the portrait's complexion follows it.
- `People` (Godot side) names keyed people: they draw on no stream. A woman in a trade always has a name no man has, because the
  game reads her sex off it.
- Stage names ("Dion", "Champion Jack", "Skeeter") are tagged `billing` and only reach act names.
- `reserved.json` has 449 real people nobody can be named after.
- Family acts need members of one background; the odds were raised to hold their rate (382 in 7,000 acts, 360 before).

**Result** (`NamingCensus --people`, 4,000 members per genre)

| | first names | surnames | full name repeated |
|---|---|---|---|
| before | ~234 | 279-331 | 3-8.5% |
| most genres now | 660-890 | 1,180-2,100 | 0.1-2.2% |
| soul, R&B, blues, Motown now | 460-550 | 680-850 | 3.3-3.7% |
| ska, reggae, bossa nova now | 290-545 | 167-732 | 8-10% |

**Old saves.** Stored names (members, managers, staff, contacts already met) stay. Names worked out on reading (bookers, dealers,
promoters, producers, studio owners, press) change, and a member with no stored background gets one guessed from the name, so some
faces change complexion.

## Group names by genre (2026-12-24)

**What was wrong.** Cowboy names in R&B (15%), rock & roll (16%), Motown, funk and soul; about half of Latin groups billed as one
man; "The Four Starlight"; blues-rock, prog, country rock, British blues, pop rock, baroque pop and proto-punk borrowing another
genre's names; 10-15 different last words per 240 groups in blues, gospel and teen pop; 34 real charted acts minted.

**What changed**
- `lexicon.bands.json`: 125 group-name pools, 2,600 words, written from the author's per-genre lists. The `bandName.*` sets for 31
  genres are new; folk, folk rock, psychedelic, garage, bubblegum, sunshine and hard rock keep their sets with additions.
- Own sets for R&B, funk, blues rock, British blues, country rock, roots rock, pop rock, baroque pop, prog, proto-punk,
  traditional pop, Latin pop, boogaloo, Tex-Mex and bossa nova. R&B and prog no longer redirect.
- British beat and pop have the Pacemakers / Dreamers / Hermits shapes; rock & roll keeps the Comets / Rebels ones. The
  `alliterate` constraint makes "Alan's Aces".
- `bandName._girls` (-ettes, -elles, fabrics, flowers) needs an all-woman line-up.
- "'n'" and dropped g's no longer happen to act names by chance; the word pools say where they belong.
- `reserved.chart.json` blocks every act on the Hot 100 of 1958-69 and its backing group; `reserved.json` has 250 more that never charted.
- Solo singers with a double first name ("Bobby Joe Gage") could be named `soloAct.default.realName`: the pattern allowed two words.

**Result** (`NamingCensus`, about 300 groups a genre)

| | before | after |
|---|---|---|
| western words in R&B / rock & roll / Motown | 15 / 16 / 9% | 0 |
| Latin groups billed as one person | 45-53% | 0 |
| real charted acts, backing groups | 34, 181 | 0, 0 |
| different last words, blues / gospel / teen pop | 13 / 10 / 15 | 50 / 50 / 84 |

**Second pass, from the author's lists for the other genres**
- Pools grew to 176 and 5,650 words. Small pools were why plain names were rare: each used or reserved word forced a redraw, and
  the redraws drifted to "X and the Ys". Plain "The Ys" is now 34% of groups (Hot 100 1960-63: 39%; first pass: 15%), and
  "X and the Ys" 20% (real 27%). The census mix has more country, jazz and gospel than the singles chart.
- Country backing bands are puns on the leader's name (`BandPun`, slot `%leaderPun%`): Tom Jennings & the Tomaroos.
- White gospel groups draw `bandName.southernGospel` (The Ozark Boys, The Happy Stokes Family), by the leader's background.
- Kin acts can be a plural surname ("The Lowries"). Duos whose names alliterate are usually billed that way.
- Pop Rock leans to the late-60s soft side (Neil Diamond, Three Dog Night), as the game defines the genre.

## Who is in a group (2026-12-24)

**What was wrong.** Every band in a genre had one fixed line-up: jazz six, soul and country five, most rock four, folk three;
Classical bands had a lead singer, guitar, bass and drums. Vocal groups rolled 3-6 evenly. Each singer's sex was rolled alone, so
about half of vocal groups were mixed; a quarter of duos were two women. Surf, psychedelic and hard rock singers were always men.

**What changed** (`Systems/GroupComposition.cs`, Godot-free, used by the game and the census)
- 3 to 9 weighted line-ups per genre; vocal-group sizes, mixed groups, all-woman groups (gospel, traditional pop, country) and duo
  pairings by genre; how often a woman fronts or plays. **The shares are judgement from well-known acts, not a fitted count.**
- The singer of a guitarless trio plays guitar (piano in jazz) as a second part.
- The population stream still draws the old fixed line-up. Seats beyond it are drawn privately (`mus_x5_000123`), and players a
  group does not carry are dropped, so no other act moves. The manager's sex is now keyed too: it was a stream draw made only for
  acts with a manager, which depends on the line-up's quality. That reshuffles the population once against older runs. `--fixed-group-line-ups` is the same-seed comparator.
- Checks: `TestGroupComposition` in NamingCoreTests; `SimTools/GroupLineUpChecks.tscn` for the game's own population.
- Act type by genre (solo, duo, group, band) was already fitted to the year-end charts (`PeriodArtistTypeMix`) and is unchanged.

Not measured: the effect on the charts. A group's musicianship and stage scores are averages, so smaller bands vary more and
bigger ones less. Saved worlds keep the line-ups they have.

## When girl groups arrive (2026-12-24)

Girl groups' share of singles entering the Hot 100, by a list of known acts: 1.4% in 1960, 2.9, 3.4, 6.6 (1963), 6.3, 4.2, 3.0, 2.2,
2.1, 1.9 (1969). By weekly places: 0.8% in 1960, 3.8, 4.2, 7.2, 6.6, 4.8, 3.0, 2.3, 2.0, 2.0.

With one rate through 1965 the sim had 3.5-3.8% of weekly places in 1960, a year early. Replaying the rates over five runs without
girl groups (acts' Hot 100 records by when the act was formed or signed) showed the share would then stay flat, about 2.4% every year.
Acts signed at the opening hold nearly all of the 1960 chart and most of 1961; acts unsigned at the opening arrive from 1961.

So `AllWomanGroupShare` is x0.35 for acts signed at the opening, x1.5 for the unsigned and those formed in 1960, x1.8 for 1961-64,
then x1.1, x0.75 and x0.5. The replay gives about 0.9, 1.5, 2.5, 2.9% for 1960-63, and it reads about a third low against the measured 1960.

Measured, one seed (`girltime-1001-209`, 209 weeks): 2.1, 2.4, 3.1, 5.1% of acts' Hot 100 records in 1960-63, from 7, 10, 12 and 23
acts. History (new entries): 1.4, 2.9, 3.4, 6.6%. All vocal groups held 10.5-14.8%. Not run: other seeds, and 1964 on. Of groups formed
in 1962, 84% are all women in Teen Pop, 60% in Soul and 47% in R&B, which is about as far as the rate can go.
`act-release-years` now ends with `artistType,allWomanGroup`, so any run can report this.

### Rates cut to moderate ones, and acts and labels taken off fixed dates (later on 2026-12-24)

The multipliers above made 84% of 1962's Teen Pop groups all women, so they were replaced. `AllWomanGroupShare` now peaks at .50 Teen Pop,
.42 Soul, .38 R&B and .12 Doo-Wop (1961-63), x.25 for acts signed at the opening, x.8 for the reserve, x.75 for 1960, then x.8, x.6, x.4 from
1964. These still exceed the shares among first-time charting groups. One seed cannot compare rates (4 and 18 girl-group hits in 1963 at the
same rates): use `girl_group_projection.py`, which weights every vocal group's results by its all-woman chance.

`--period-type-mix-act-basis` put vocal groups at 24-26% of 1960-62 records, because it also changed the opening rosters.
`--period-type-mix-later-acts` changes only the acts after them.

Three worlds (`nat-1001`, `nat-2002`, `nat-3003`, 209 weeks) with `--personal-search-clocks --unsigned-acts-quit --weekly-contract-ends
--seasonal-formation --seasonal-signing --label-own-calendars --varied-single-gap --period-type-mix-later-acts`; share of Hot 100 records:

| | 1960 | 1961 | 1962 | 1963 |
|---|---|---|---|---|
| Vocal groups | 13.3% | 15.5% | 18.2% | 18.4% |
| Real | 12.9% | 19.7% | 15.9% | 21.0% |
| Girl groups, own hits | 0.6% | 1.1% | 2.3% | 3.7% |
| Girl groups, projected | 1.0% | 1.6% | 2.6% | 3.2% |
| Real | 1.4% | 2.9% | 3.4% | 6.6% |

Against `vg-pat-1001` (label calendars and single gap off): busiest week of tier changes 58 -> 7-9; firings on days 1-7 35% -> 23-24%;
solo acts quitting around New Year 2.7x -> 1.4-1.5x; follow-ups at exactly six weeks 12.8% -> out of the top six gaps; singles -1.9% to +0.9%.
Dormant labels still closed on the 1st in those three; since fixed (`natd-1001`, 78 weeks: acts dropped on the 1st 41 -> 13).

Open: 1960 has about 260 first signings against 900 in 1961. Rosters open full, and most opening acts start their contract with a clean record,
so firings run 3, 2, 23, 52 a quarter in 1960 and about 200 from 1961. Not run: 1964 on.

## Opening acts start partway through their deal (2026-12-25, `--opening-contract-history`, on by default; control `--no-opening-contract-history`)

Cause of the slow 1960: every opening act opened with no singles and no flops on its contract, so no first-contract act
could reach the drop bar (four completed runs, four straight flops) for most of the year. `Systems/OpeningContractHistory.cs`
gives each rival label's unproven opening act (first rung, no Top 40, no stamped opening career) the singles its deal's
age implies, at about the game's own rate for new signings (one every 20-44 weeks, about one in eight charting). Nobody
opens more than three flops deep: a fourth would have ended the deal, so it placed low instead. All draws are keyed.
Checks: `SimTools/OpeningContractHistoryChecks.tscn` (14). About 2,500 acts a seed: 38% open with no flop in a row,
37% one, 15% two, 9% three.

209 weeks, seeds 1001 / 2002 / 3003, control `nat-*` against `och-*`:

| Performance firings | 1960 Q1 | Q2 | Q3 | Q4 | 1961 (year) |
|---|---|---|---|---|---|
| Control | 3 / 6 / 7 | 2 / 3 / 0 | 23 / 12 / 19 | 52 / 63 / 63 | 853 / 840 / 874 |
| Switch on | 20 / 19 / 24 | 54 / 50 / 54 | 99 / 106 / 113 | 145 / 144 / 162 | 894 / 982 / 977 |

| First signings | 1960 Q1 | Q2 | Q3 | Q4 | 1961 (year) |
|---|---|---|---|---|---|
| Control | 29 / 39 / 37 | 39 / 44 / 39 | 85 / 56 / 87 | 107 / 101 / 103 | 906 / 917 / 923 |
| Switch on | 30 / 35 / 39 | 62 / 60 / 64 | 131 / 107 / 129 | 150 / 158 / 158 | 1025 / 1111 / 1075 |

No January wave (1-4 firings that month, as before). 1962-63 match the control. Over 1960: contract-end drops of opening
acts fall from 175-185 to 121-131 and re-signings rise from 87-107 to 127-148; breakups +2 to +12; signed acts about
1% lower; vocal groups' share of 1960 Hot 100 records 11-13% against 11-15%. Labels active, singles released, Hot 100
share by label tier and hits by opening acts are within the spread between seeds. Not run: 1964 on.

Still slow in the first half of 1960: an act has to release a single and see its run end before it can be let go, and a
new signing releases about 1.6 singles a year. Closing that would take unresolved pre-1960 singles in the opening
catalogue for these acts.
