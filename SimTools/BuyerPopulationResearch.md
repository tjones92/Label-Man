# Buyer population research: who the 1960 buying public was

Started 2026-12-02. Status: research notes, a data sheet (`Data/BuyerPopulation1960.csv`) and, since 2026-12-02, the
IPUMS cell table `Data/BuyerPopulationCells1960.csv` (§9). Nothing in the game reads any of them yet.

## 1. Purpose

The buying public is faceless today: seven regions with macro keys (population, `youthPercentage`, `blackPopulation`,
`urbanization`, income, `churchNetworkStrength`, insularity) and eleven taste segments. The plan, agreed 2026-12-02:

- **One demographic system.** Buckets of buyers carry core attributes. The existing keys are fitted from those
  buckets, so the sim never has two demographic systems disagreeing.
- **First,** weight the buckets so they reproduce today's keys and segment capacities exactly (every reader
  unchanged). **Later,** flip it: the keys are computed from the population.
- **Fan cells** (`BandFameRedesignDirective.md` §3.1) take their birth cohorts from the same data. A buyer panel
  (directive §10) would sample these buckets.

This note records what the sources can and cannot support, attribute by attribute.

## 2. Headline findings

1. **The joint distribution exists as real microdata.** The IPUMS USA 1960 1% sample is about 1.8 million census
   person records. Each carries state, urban/rural, age, sex, race, birthplace, mother's and father's birthplace,
   years of schooling and income. That gives every combination of those attributes from real people, instead of
   multiplying national shares together and guessing the correlations. It is the single most valuable source here.
   It needs a free IPUMS account, which the author has to register.
2. **Religion was never asked by the census.** The only federal figures are from the March 1957 Current Population
   Survey. Its published table crosses religion with color, sex and urban/rural, but not region (Statistical
   Abstract 1959, No. 48, now in the sheet). Religion has to be imputed onto the population (§6.2).
3. **Census "foreign stock" covers only the first two generations.** A 1960 Italian-American teenager in New Jersey
   was often third generation: grandparents arrived 1900-1914, parents were born in the US. The census files that
   teen as "native of native parentage", and their heritage is invisible. This needs a backcast (§6.1).
4. **The baby boom reaches the Youth segment inside the game's decade.** The people aged 15-19 in 1965 are the 1960
   10-14 band (16.8M), and in 1970 the 1960 5-9 band (18.7M). Those are +27% and +40% on 1960's 13.3M 15-19s,
   ignoring the small mortality of those ages. Everyone who becomes a teenage buyer before 1970 is already counted in
   the 1960 census, so no births-by-year data is needed for the decade.
5. **Teenagers bought about half of pop singles, not 90%.** The 1958 NYU-Billboard dealer-diary study: buyers through
   age 18 bought 54% of pop singles, the remaining 46% were over 18, and about an eighth of the total over 30
   (Billboard, 1958-09-22, p. 4, "Who Buys Singles? Plenty Adult $$$"; verified in the issue). It varied widely by
   record: teens bought up to three-quarters of "Endless Sleep" or "Jennie Lee", while over-18s were the majority for
   "Twilight Time" or "He's Got the Whole World in His Hands". This is the first target for an age-to-buying curve.
6. **Spanish-surname families were mostly not immigrants.** 54.8% of the 3,464,999 white persons of Spanish surname in
   the five southwestern states were natives of native parentage, and 15.4% were foreign-born (PC(2)-1B Table 1). By
   sim region: southwest 1.88M, west coast 1.43M, rockies 0.16M.

## 3. Attributes and their sources

| Attribute | Source | Coverage | Status |
|---|---|---|---|
| Birth cohort (age) | 1960 Census PC(S1)-28 Table 161 | national, 5-year bands, by color | **in sheet, verified** |
| Age by state/region | IPUMS 1960 1%; or Census Vol. I state reports | state | **built from IPUMS (§9)** |
| Sex | Table 161 (national); IPUMS | national / state | national in source, not yet in sheet |
| Race | Gibson & Jung (already in `CensusPopulation`); IPUMS | state | Black share in code; joint needs IPUMS |
| National origin, 1st-2nd generation | PC(S1)-28 Table 162 (national); IPUMS BPL/MBPL/FBPL | national / state | **national in sheet**; state needs IPUMS |
| Heritage, 3rd generation | IPUMS 1980 sample ANCESTRY backcast (§6.1) | birth state x birth year | **built (§9.2)** |
| Hispanic origin | Census PC(2)-1B Table 1; IPUMS 1960 `SPANNAME`; Puerto Rican tables for New York | five states + NY | **state totals in sheet, verified** |
| Religion | CPS March 1957 (Stat. Abstract 1959 No. 48: by color, sex, urban/rural); NCC *Churches and Church Membership by County, 1952* (ICPSR 14) | national joint; county | **No. 48 in sheet, verified**; county file needs ICPSR login |
| Urban/rural | IPUMS; Census Vol. I | state | **built from IPUMS (§9)** |
| Income, schooling | IPUMS | state | **built from IPUMS (§9)** |
| Record buying by age | NYU-Billboard 1958 study | pop singles, national | **verified in the issue** |

## 4. What is in the data sheet now

`Data/BuyerPopulation1960.csv`, in long format: `table, key, subkey, value, unit, source, status, note`. Every row
names its source and how far it is verified.

- **`age_by_color`:** all 18 age bands x all/white/nonwhite, with birth years. Transcribed from a 300 dpi render of
  the scan; every band's white + nonwhite equals its total, and every column sums to the table's own total
  (179,325,653; 158,837,679; 20,487,974).
- **`foreign_stock_by_origin`:** 41 countries x total/white/nonwhite, each with a proposed heritage group.
  1st-2nd generation shares of the 1960 population by proposed group:

  | Group | Persons | % of population |
  |---|---|---|
  | German, Austrian, Swiss, Dutch | 6.11M | 3.4 |
  | Polish and other Central/Eastern European | 5.61M | 3.1 |
  | Italian | 4.54M | 2.5 |
  | Canadian | 3.18M | 1.8 |
  | British | 2.63M | 1.5 |
  | Scandinavian and Finnish | 2.47M | 1.4 |
  | U.S.S.R. | 2.29M | 1.3 |
  | Irish | 2.03M | 1.1 |
  | Mexican | 1.74M | 1.0 |

  All foreign stock: 34.05M, 19.0% of the population. Not every country row is transcribed (the sheet says
  "selected rows"). The author approved these groups on 2026-12-02. The U.S.S.R. stock is largely the
  1880-1914 Jewish immigration. That is a known historical pattern, but the religion split for it is an imputation
  to check.
- **`religion_1957_14plus`:** Statistical Abstract 1959 No. 48, persons 14+, by religion (Protestant split into
  Baptist, Lutheran, Methodist, Presbyterian, other) x white/nonwhite x sex, and x urban/rural. Every column sums to
  its total. National: Protestant 66.2%, Catholic 25.7%, Jewish 3.2%, other 1.3%, none 2.7%, not reported 0.9%.

  | | Protestant | Catholic | Jewish | None |
  |---|---|---|---|---|
  | Urban | 58.6 | 31.7 | 4.9 | 2.3 |
  | Rural | 79.5 | 15.1 | 0.3 | 3.4 |
  | Nonwhite | 87.5 | 6.5 | 0.1 | 3.5 |

  79% of Catholics and 96% of Jews were urban. The table has no region; the only regional figure found is 8.5% Jewish
  in the Northeast (JTA's report of P-20 No. 79).
- **`religion_1952_region`:** the NCC 1952 study by state (ARDA `CMS52ST`, free; the ICPSR copy of the same data
  needs paid membership), summed into the sim's seven regions. Each religion's regional index is the region's share
  of that religion's members divided by its share of population:

  | Region | Catholic | Jewish | Baptist | Methodist | Lutheran | LDS |
  |---|---|---|---|---|---|---|
  | eastcoast | 1.46 | 2.22 | 0.37 | 0.82 | 0.79 | 0.05 |
  | greatlakes | 1.07 | 0.59 | 0.53 | 0.96 | 1.53 | 0.15 |
  | greatplains | 0.84 | 0.28 | 0.69 | 1.27 | 3.02 | 0.46 |
  | deepsouth | 0.25 | 0.17 | 2.78 | 1.47 | 0.17 | 0.05 |
  | southwest | 0.89 | 0.17 | 2.52 | 1.34 | 0.38 | 0.70 |
  | rockies | 0.70 | 0.17 | 0.25 | 0.65 | 0.74 | 27.9 |
  | westcoast | 0.95 | 0.90 | 0.33 | 0.42 | 0.54 | 1.79 |

  **Use the indexes, not the levels.** The bodies counted differently: Catholics counted every baptized person, many
  Protestant bodies only adult communicants. The study also omits the large historically Black denominations
  (National Baptist, AME), so it describes white religion only; nonwhite religion comes from No. 48. A consistency
  check: Jewish members are 7.6% of the eastcoast population against the CPS's 8.5% for the Northeast.
- **`spanish_surname_1960`:** PC(2)-1B Table 1 by state: total, native parentage, foreign or mixed parentage,
  foreign-born, urban. The rows sum to each state and to 3,464,999.
- **`youth_singles_share_1958`:** 54% (see §2).

## 5. The microdata route

**Extract to request** (IPUMS USA, sample `us1960a`, the 1% sample):

- *geography and weight:* `STATEFIP`, `URBAN`, `METRO` if present, `PERWT`;
- *person:* `AGE`, `BIRTHYR`, `SEX`, `RACE`;
- *origin and schooling:* `BPL`, `MBPL`, `FBPL`, `NATIVITY`, `SPANNAME` (Spanish surname), `EDUC`;
- *income:* `INCTOT`, `FAMINC` or the 1960 equivalents;
- *household links:* `RELATE`, `MOMLOC`, `POPLOC`, so a teenager can be linked to their parents' origin.

Check the 1960 universe of each variable on its IPUMS page. For example, `FBPL` covers natives only.

**Licensing.** IPUMS USA terms forbid redistributing the data without permission. Publication subsets are allowed
for journal requirements, and IPUMS considers other requests, commercial ones included (ipums@umn.edu). The game
would ship only derived cell tables (weighted counts per bucket), never person records. That is probably fine, but
a commercial game should ask IPUMS before shipping and cite the data as the terms require.

**What it gives.** Weighted counts for every region x cohort x sex x race x origin x urban x income x schooling
combination that real people occupy. That also answers the bucket-count question, and so the panel ratio, from data
rather than guesswork.

## 6. Gaps and proposed methods

### 6.1 Third-generation heritage

Census foreign stock stops at the second generation. **Proposed backcast:** the 1980 census asked everyone their
ancestry (IPUMS 1980 5% sample, `ANCESTR1`/`ANCESTR2`). People born 1940-1960 are 20-40 in 1980, and their *state of
birth* is recorded. Ancestry by birth state x birth year gives the heritage mix of each 1960 cohort, third
generation included. Its weaknesses:

- self-report drifts: "American" answers, and mixed ancestry picking one side;
- people living in 1960 outside their birth state. Table 271 shows 66.5% of the 1960 population lived in their state
  of birth, and more of the young (88% of under-5s, Table 161);
- 1960-80 mortality. It is small for these ages, but it is not zero.

**Alternative:** impute from the parents' generation in IPUMS 1940 (foreign stock by state for people who became
parents of 1940-55 births). Both should be compared before choosing.

### 6.2 Religion

Impute per bucket: P(religion | region, race, origin, urban). Three sources pin it down:

- **CPS 1957 by color, sex and urban/rural** (in the sheet). The report's regional table was not reprinted in the
  Statistical Abstract. It may be in P-20 No. 79 itself or in the Mueller and Lane *JSSR* article, "Tabulations from
  the 1957 Current Population Survey on Religion";
- **NCC 1952 regional indexes** (in the sheet): each religion's regional distribution among white buyers, scaled so
  the national totals and urban/rural split match No. 48;
- **origin priors** (Italian, Irish, Polish and Mexican mostly Catholic; a large Jewish share in the U.S.S.R. stock;
  Black Americans mostly Protestant), fitted so the totals match the two sources above.

The priors are the authored part, and the fit to the marginals is what keeps them honest.

### 6.3 Hispanic origin

Spanish-surname counts for the five southwestern states (PC(2)-1B, in the sheet; per person through IPUMS
`SPANNAME`) and Puerto Rican counts for New York (1960 subject report on Puerto Ricans) cover nearly all of it.
Mexican foreign stock (1.74M) is only half the Spanish-surname count (3.46M), because Tejano and Hispano families go
back generations: 54.8% were natives of native parentage, 87% in New Mexico. Use the surname count, not foreign
stock.

### 6.4 How much each age bought

One national figure so far (§2.5). More to look for: Eugene Gilbert's youth surveys, *Seventeen* reader surveys, and
Billboard and Cash Box market studies. The LP market skewed older; this needs its own figure.

## 7. Needed from the author

1. **An IPUMS USA account** (registering 2026-12-02). Request the §5 extract with `SPANNAME` added, and a 1980 5%
   extract with `ANCESTR1`, `ANCESTR2`, `BPL`, `BIRTHYR`, `PERWT` for §6.1. The optional full-count (1850-1950) terms
   are not needed: the 1940 and 1950 samples cover the §6.1 alternative.
2. Done 2026-12-02: Statistical Abstract 1959 No. 48, PC(2)-1B Table 1, the Billboard issue and the NCC 1952 state
   file (ARDA `CMS52ST`), all in the sheet. The author approved the heritage groups. ICPSR's copy of the 1952 data
   needs paid membership; ARDA hosts the same study free.

## 8. Build order

1. This note and the data sheet. Done.
2. IPUMS extracts, then a cell table (region x cohort x sex x race x origin x urban). **Done 2026-12-02 (§9)**; it
   reproduces the `CensusPopulation` totals without fitting. Fitting to today's region keys is still to do (§9.7).
3. Religion and third-generation heritage imputed onto the cells (§6.1-6.2). **Done 2026-12-02 (§9.3-9.4).**
4. Band fame Phase 1 takes its cohorts from the cell table.
5. Observe-only buyer panel sampled from the cells.

## 9. The cell table (built 2026-12-02)

`Data/BuyerPopulationCells1960.csv` holds weighted counts of the 1960 public in the 48 states and DC, keyed region
(7) x birth cohort (10) x sex x race (white, black, other) x heritage (16) x urban/rural. There are 9,399 rows and
178,453,859 persons. Each row also carries:
- shares: heritage measured rather than backcast, Spanish surname, group quarters, school enrolment (ages 5-24),
  high school and any college (ages 25+), family-income bands, and nine religion shares;
- mean personal income (ages 14+) and mean family income;
- `effective_records` (persons / 20), the 5% sample support behind the row.

The file holds aggregated counts only, never person records. The build scripts are in `SimTools/BuyerPopulationBuild/`
(§9.8). The IPUMS data stays outside the repo.

### 9.1 Inputs as received

- `usa_00001.csv` (10,765,494 records) holds both 1960 samples. `SAMPLE` 196002 is the **5%** sample (8,965,606
  records, all weighted 20, 179,312,120 persons) and 196001 is the **1%** sample (1,799,888 records, 179,300,472). As
  expected, `URBAN` and `STRATA` are empty in the 5%. The 5% has `MBPL`/`FBPL` for everyone. In the 1% they cover
  natives only.
- `usa_00002.csv` is the **whole** 1980 5% sample (11,343,120 records), not only people born 1930-60. It has
  `STATEFIP`, `BIRTHYR`, `BPL` and `ANCESTR1/2` (+D), but no `SEX`, `RACE` or `HISPAN`. The backcast does not need
  them (§9.2).
- No codebooks came with the files. The codes used were read from the IPUMS variable pages (codes tabs): `BPL`,
  `ANCESTR1`, `NATIVITY`, `EDUC`, `URBAN`, `SPANNAME`, `METRO`, and `INCTOT` (N/A 9999999, unknown 9999998; 1960
  top code $25,000).
- One IPUMS quirk: Puerto Rico births are `NATIVITY` 5 (foreign-born) in IPUMS. The 1960 census counted them as
  natives, so they are kept out of the foreign-stock comparison.

### 9.2 Derived attributes

- **Region:** `STATEFIP` to state name to `Data/Map/UsStates.json`. Alaska and Hawaii (858,240 persons) are left out.
- **Cohort:** `BIRTHYR` in five-year bands, 1956-60, 1951-55, ... 1916-20, then 1915 and older (band fame directive
  §3.1). The 1956-60 band is ages 0-4 in April 1960.
- **Heritage, in order of evidence.** Shares of persons:
  1. Own birthplace if foreign or outlying (6.0%).
  2. Otherwise the father's foreign birthplace, else the mother's (Table 162 convention; 13.8%).
  3. Otherwise a **linked parent's** origin through `POPLOC` (then `MOMLOC`) in the same household, so a child of a
     second-generation parent gets the grandparents' country. This is *measured* third generation (9.6%, mostly
     children and teenagers).
  4. Otherwise Spanish surname (`SPANNAME` = 2) means `mexican`, which covers Tejano and Hispano families. Otherwise
     race sets the group: Black means `african_american`, American Indian means `american_indian`, Chinese, Japanese or
     other Asian means `asian` (11.2% in all).
  5. Everyone left is a white or other-race native of native parentage: **1980 backcast** (59.4%).
- **Groups.** Countries map to the approved groups as in the sheet's `foreign_stock_by_origin` notes. There are four
  additions:
  - `other_foreign`: the Middle East, Africa, Oceania and "abroad, n.s.";
  - `african_american` and `american_indian`, set by race (step 4);
  - `old_stock`: natives with no identifiable foreign heritage.

  Central and South America are filed with `caribbean_latin`.
- **Backcast (§6.1).** It uses 1980 US-born persons by *birth state* x birth band (1900-04 ... 1956-60; before 1900
  pooled). It is keyed on the 1960 person's own birthplace (`BPL`), not where they lived. That removes the
  interstate-migration weakness listed in §6.1.
  - A second ancestry counts half.
  - "American", state names, "White", mixtures, uncodable and not reported are the residual. So are the Afro-American
    and American Indian answers, because the file has no race variable.
  - A cell with under 300 records backs off to the birth region.
  - For each birth state x band: the expected count of every group among the US-born is the 1980 share times the 1960
    US-born count. Natives already assigned by steps 2-4 are subtracted, the backcast pool is spread over the positive
    remainders, and whatever the pool has left over is `old_stock`.
  - **Refile (decided 2026-12-02).** A 1980 English, German or Irish answer from a native of native parentage is
    mostly colonial-era stock. The backcast part of those three groups is refiled to `old_stock` except where 1960
    still held a distinct ethnic community:
    - `british`: always refiled (late British arrivals were few and assimilated within a generation);
    - `irish`: refiled if born in the Census South or Missouri (Scots-Irish), or living rural; urban natives born
      elsewhere stay `irish`;
    - `german_central`: refiled if born in the South outside Texas (Shenandoah and Piedmont colonial Germans) or
      living in rural Pennsylvania (Pennsylvania Dutch); Texas, the Midwest and the Plains stay `german_central`.

    Refiled: british 35.0M, irish 9.7M, german_central 5.1M. Rows keep `heritage_measured_share`, so refiled persons
    still count as backcast, not measured. Birth state decides the region rule; 1960 residence decides rural.
- **Urban.**
  1. Fit P(urban | state, METRO, race, age band, foreign stock) on the 1% (backoff to state x METRO, then state).
  2. Apply it to the 5%, rake each state x race to the 1%'s urban share, then shift each state to its exact 1960
     census urban share (Census Bureau, *Urban and Rural Population: 1900 to 1990*, Table 1, Oct. 1995; the UNT
     archived copy of `census.gov/population/censusdata/urpop0090.txt`).

  Some states have no donor:
  - the 1% gives no `URBAN` for DE, NV, ND, RI, UT, VT and WY;
  - for **Maryland** it gives only the rural part (the 1% hides MD's urban geography), so MD is treated as having
    no donor.

  These states take the pooled regional model on the 5%'s own METRO codes, then the census shift. Before the shift
  the model was within 1 point of the census for most donor states. It was off by 31 points in ND, 12 in UT, 8 in RI
  and 5-7 in DE, NV, VT and MD, which is why the shift is applied everywhere.

  **METRO alone is not close enough.** On the 1% itself, METRO-only predictions score a weighted Brier of 0.139
  against 0.110 for state x METRO and 0.108 for the full model. Outside metro areas the 1% is 48% urban (small
  towns). METRO is also coded differently in the two samples: "central city" is 28.8M persons in the 1% and 12.1M in
  the 5%. So a model fitted on the 1% cannot be applied to the 5% without the rakes.
- **Schooling and income:** `EDUC` 6+ is high school, 7+ any college (ages 25+). `SCHOOL` = 2 is enrolled.
  `INCTOT` covers persons 14+. `FTOTINC` is binned at $3,000, $6,000 and $10,000.

### 9.3 Validation

| Check | Result |
|---|---|
| Age bands x color vs Table 161 (50 states) | all bands within 1.2% (0-4 +0.97%, 15-19 -0.62%, 85+ -1.16%); one sub-band past 2%: nonwhite 85+, -2.2%. Total 179,312,120 vs 179,325,653 |
| Region totals vs `CensusPopulation.Census1960` | all within 0.2% (southwest 14.17M vs 14.2M, westcoast 20.34M vs 20.3M) |
| Black share vs `CensusBlackShare1960` | exact to 3 decimals in every region; 48 states + DC 18,863,000 vs Gibson & Jung 18,860,117 |
| Foreign stock by group vs Table 162 | british +0.1%, irish -0.1%, german_central -0.2%, scandinavian +0.4%, polish_slavic -0.1%, russian_ussr -0.2%, italian -0.2%, canadian +0.4%, mexican +0.9%, asian +2.2%, other_european +4.7% |
| Foreign stock total excl. Puerto Rico | 34.56M vs 34.05M (+1.5%; IPUMS also counts outlying areas, Central/South America, "abroad, n.s.") |
| `caribbean_latin` | +166%, but not comparable: the sheet has only Cuba and the West Indies, while the group also holds Central and South America |
| White Spanish surname vs PC(2)-1B Table 1 | five states 3,476,800 vs 3,464,999 (+0.3%); states within 2.5%; native parentage -1 to -4%, foreign-born +5 to +11% (CA, CO, NM, TX) |
| Spanish surname urban share | southwest 0.756 vs 0.752, westcoast 0.863 vs 0.854, rockies 0.731 vs 0.687 (Colorado; all races vs white) |
| Urban share, 48 states + DC | 0.699 (census 69.9%, 50 states); every state exact by construction |

Puerto Rican birth or parentage is 889,360 persons, in `caribbean_latin`.

### 9.4 Religion (§6.2), as built

The nine categories are Baptist, Methodist, Lutheran, Presbyterian, other Protestant, Catholic, Jewish, other religion
and none. Each cell's mix is fitted on its persons 14+, and the same mix is applied to the cell's children. The fit
runs from the authored origin priors (in `finalize.py`), multiplied for white cells by the region's NCC index. Iterative
proportional fitting (300 rounds) then matches:
1. No. 48, color x sex x religion. "Not reported" is dropped and the shares are applied to the 1960 counts;
2. No. 48, urban and rural, for Protestant (denominations scaled together), Catholic, Jewish, other and none;
3. for white persons, region x religion. Each region's NCC index times its white 14+ population is scaled to the
   national white totals.

**The index changed from §4.** §4 divides each body's regional share by the region's share of *population*. That folds
each region's churched rate into every index: the West was thinly churched, so every religion there read below 1, and
the fit put westcoast whites at 1.24x the national Catholic share against an index of 0.95. The build divides by the
region's share of *church members* instead, so the index measures each region's religious mix. For example, the Deep
South Baptist index is 3.51 and the westcoast Catholic index 1.24. LDS is counted inside other Protestant (an
assumption; open issue 3).

Result:
- **No. 48 margins.** Nonwhite and urban/rural are within 0.6 points. White Catholic is 30.0% against 28.1%, white
  Jewish 4.2% against 3.6%, and white Baptist 14.0% against 15.2%. The national white mix is held at No. 48 in step 3,
  so these gaps come from the urban margin pulling the other way: the public is more urban in 1960 than in the 1957
  survey.
- **Regional indexes.** The implied indexes are within about 0.1 of NCC in the north and west. The Deep South and
  the Rockies are pulled toward 1 (Deep South Baptist 3.25 against 3.51; Rockies other Protestant 2.80 against 3.38).
- **Jewish share.** Eastcoast Jewish is 7.9% of persons 14+. The CPS 1957 gives 8.5% for the Northeast, and
  eastcoast also holds MD, DE, DC, VA and WV.

Religion by heritage after the refile (% of persons 14+): italian 91% Catholic; polish_slavic 75% Catholic and 14%
Jewish; russian_ussr 79% Jewish; irish 82% Catholic (63% before the refile); mexican 84% Catholic; german_central 62%
Protestant and 31% Catholic; british 87% Protestant; old_stock 92% Protestant and 29% Baptist; african_american 93%
Protestant. The margins in the table above are unchanged by the refile to 0.1 point.

### 9.5 Occupied cells and the panel ratio

- **Occupancy.** 9,108 of 13,440 possible cells are non-empty. Many are slivers made by the fractional urban and
  backcast splits:
  - 7,254 have at least one record's worth of support, 5,038 at least ten, and 2,607 at least 4,000 persons;
  - the 2,607 big cells hold 98.0% of persons;
  - sizes at the 10th, 25th, 50th, 75th, 90th and 99th percentiles are 6; 25; 404; 5,993; 37,350 and 324,576
    persons.
- **A flat ratio does not fit.** 1:250 over every cell gives 717k agents. A 16-agent floor on every cell lifts most
  of them, so the panel grows to 804k (1:222) and most of the agents represent almost nobody.
- **Recommendation: 1:250 with a floor of 16 agents, applied to cells of at least 4,000 persons.**
  1. The 2,607 cells at or over the bar take max(round(persons / 250), 16) agents each.
  2. Smaller cells pool across heritage within region x cohort x sex x race x urban (255 pools).
  3. Pools still under the bar pool again by region x cohort x race x urban (301 pools, the smallest 84 persons).

  That gives **715,500 agents, effectively 1:249**. The floor lifts 194 units. A bar of 2,000 (720k agents, 1,069
  lifted) or 8,000 (715k) changes little. The teen cohorts (born 1941-50) have 1,792 rows, 538 of them over the bar.

### 9.6 Findings worth a decision

1. **Resolved 2026-12-02: backcast British, German and Irish split by region (§9.2 Refile).** Before it, most white
   natives of native parentage backcast to `british` (38.8M), `german_central` (33.4M) and `irish` (19.6M), with
   `old_stock` only 18.9M, because by 1980 most colonial-era families named an English, German or Irish ancestor
   and Southern Scots-Irish often answered "Irish". After it: `old_stock` 68.7M, `german_central` 28.2M, `irish`
   9.9M, `british` 3.8M (foreign stock and linked third generation only).
2. `mexican` is 4.13M against 1.74M Mexican foreign stock, because it includes Spanish-surname natives of native
   parentage (§6.3). That is the intended reading.

### 9.7 Open issues

1. **Fit to today's region keys:** compared 2026-12-02 (§9.9). Decision per key still owed.
2. **Backcast weaknesses** that remain:
   - 1960-80 mortality and drift in self-report;
   - foreign-born parents of the backcast pool are invisible;
   - nonwhite 1980 respondents sit in the residual, which can only lower `old_stock`.

   The §6.1 alternative (1940 parents) was not built.
3. **Religion:**
   - LDS is filed under other Protestant, with no separate LDS share (Utah needs one if the game ever reads it);
   - "other religion" and "none" carry no regional index;
   - the origin priors are authored. Only the margins in §9.4 constrain them.
4. **Sample noise.** Rows with `effective_records` under about 50 are not reliable on their own. Use them pooled
   (§9.5).
5. **Licensing.** The table is a derived aggregate. Before a commercial release, ask IPUMS (ipums@umn.edu) to confirm
   that shipping it is fine (§5).
6. **Sheet fix.** The seven `religion_1952_region` `population_1950` rows had an unquoted comma ("within 4,516 of") in
   the status field, so the sheet could not be parsed as CSV. The field is now quoted, with no value changed.

### 9.8 Rebuilding

Scripts are in `SimTools/BuyerPopulationBuild/`; run them with `py -I` and a scratch folder outside the repo.
1. `to_parquet.py IN.csv OUT.parquet` for each extract, writing `p1960.parquet` and `p1980.parquet` in the scratch
   folder.
2. Copy `urban1960.json` and `fips.json` into the scratch folder.
3. Run `build.py SCRATCH REPO`, then `validate.py SCRATCH REPO`, then `finalize.py SCRATCH REPO`.

Each run writes `*_report.txt` to the scratch folder. A full run takes about 10 minutes and fits in under 1 GB of free
RAM.

**Citation (IPUMS terms).** Steven Ruggles, Sarah Flood, Matthew Sobek, Daniel Backman, Grace Cooper, Julia A. Rivera
Drew, Stephanie Richards, Renae Rogers, Jonathan Schroeder and Kari C.W. Williams. *IPUMS USA: Version 16.0*
[dataset]. Minneapolis, MN: IPUMS, 2025. https://doi.org/10.18128/D010.V16.0. Check the version against the extract's
download page before release.

## Sources

- 1960 Census of Population, Supplementary Reports PC(S1)-28, *Birthplace and Country of Origin: 1960* (Dec 1962),
  Tables 161, 162, 271: https://www.census.gov/library/publications/1962/dec/population-pc-s1-28.html
- IPUMS USA terms: https://usa.ipums.org/usa/terms.shtml; sample descriptions: https://usa.ipums.org/usa/sampdesc.shtml
- 1960 1% sample size (about 1.8M persons): https://ghdx.healthdata.org/print/43264
- Pew, *A brief history of religion and the U.S. census* (2010):
  https://www.pewresearch.org/religion/2010/01/26/a-brief-history-of-religion-and-the-u-s-census/
- JTA (1958) on the CPS religion report, regional Jewish figures:
  https://jta.org/archive/96-percent-of-u-s-jews-live-in-urban-areas-census-bureau-reports
- Churches and Church Membership in the United States, 1952 (States), ARDA `CMS52ST`:
  https://www.thearda.com/data-archive?fid=CMS52ST (same study as ICPSR 14)
- PC(2)-1B, Spanish surname: https://census.gov/library/publications/1965/dec/population-pc-2-1b.html; PC(S1)-55:
  https://census.gov/library/publications/1968/dec/population-pc-s1-55.html
- Statistical Abstract of the United States 1959, Part 2, No. 48 (p. 46):
  https://www2.census.gov/library/publications/1959/compendia/statab/80ed/1959-02.pdf
- PC(2)-1B Detailed Tables 1-11:
  https://www2.census.gov/library/publications/decennial/1960/population-volume-2/41927938v2p1a-1ech04.pdf
- IPUMS USA (Ruggles et al., Version 16.0, https://doi.org/10.18128/D010.V16.0): 1960 5% and 1% samples, 1980 5%
  sample. Variable codes from https://usa.ipums.org/usa-action/variables/ (BPL, ANCESTR1, NATIVITY, EDUC, URBAN,
  SPANNAME, METRO, INCTOT)
- Census Bureau, *Urban and Rural Population: 1900 to 1990*, Table 1 (Oct. 1995), archived copy:
  https://webarchive.library.unt.edu/eot2008/20090115175853/http://www.census.gov/population/censusdata/urpop0090.txt
- Billboard, 1958-09-22, p. 4 (NYU-Billboard retail study):
  https://www.worldradiohistory.com/Archive-All-Music/Billboard/50s/1958/Billboard%201958-09-22.pdf

### 9.9 Region keys against the table (2026-12-02, comparison only, no code changed)

Authored values are the `MarketRegion` sub-resources in `chart_manager.tscn`. `population` and `blackPopulation` are
already replaced by census values in the game profile (`--census-population`, `--census-black-share`), and the table
matches those (§9.3). The other keys have never been checked. "Level-kept" rescales the table's regional shape so
the population-weighted national mean equals the authored one, so a switch moves regions against each other but not
the national level.

| Region | urbanization authored / table | averageIncome authored / table family income (level-kept) | youthPercentage authored / ages 5-24 (level-kept) | churchNetworkStrength authored / Baptist+Methodist (level-kept to 0.25) |
|---|---|---|---|---|
| eastcoast | 0.70 / 0.768 | 1.15 / 1.089 (1.129) | 0.32 / 0.319 (0.336) | 0.25 / 0.161 |
| greatlakes | 0.76 / 0.708 | 1.08 / 1.066 (1.105) | 0.35 / 0.338 (0.356) | 0.25 / 0.197 |
| greatplains | 0.56 / 0.588 | 0.98 / 0.919 (0.952) | 0.35 / 0.339 (0.357) | 0.25 / 0.197 |
| deepsouth | 0.48 / 0.533 | 0.78 / 0.747 (0.774) | 0.40 / 0.371 (0.391) | 0.25 / 0.547 |
| southwest | 0.62 / 0.724 | 0.90 / 0.885 (0.917) | 0.41 / 0.363 (0.382) | 0.25 / 0.396 |
| rockies | 0.58 / 0.653 | 0.95 / 1.006 (1.043) | 0.39 / 0.366 (0.386) | 0.25 / 0.089 |
| westcoast | 0.82 / 0.817 | 1.18 / 1.143 (1.185) | 0.38 / 0.335 (0.353) | 0.25 / 0.129 |

- **urbanization** (table = 1960 census by construction). Off by up to 10 points: southwest -10.4, rockies -7.3,
  eastcoast -6.8 too rural; greatlakes +5.2 too urban. Read by the CountryWestern and JazzHiFiClassical segment
  shares, `GetBuyingPopulationPercentage` and the retail envelope.
- **averageIncome.** The shape is right (correlation 0.96 with family income, 0.93 with income of persons 14+), but
  the authored national mean is 1.036, not 1. Level-kept, the misses are rockies -0.09 (authored too poor),
  greatplains +0.03, eastcoast +0.02; the rest within 0.03. Read by AdultMOR share, album purchase willingness,
  rack/budget-LP pools and the buying-population share.
- **youthPercentage.** The key has no stated age range. Its level (national 0.358) sits between ages 5-24 (0.340)
  and under 20 (0.377); every age definition correlates 0.82-0.89 with it. The authored spread is 1.7x the census
  spread (0.09 against 0.05). Level-kept on ages 5-24, westcoast is 0.03 too young and southwest 0.03 too young;
  eastcoast is 0.02 too old. Read by the Youth and FamilyChildrens segment shares, album affinity and willingness, the
  retail envelope and the buying-population share.
- **churchNetworkStrength** is not authored: every region uses the 0.25 default. Read by the GospelChurch segment
  share, the Gospel acceptance factor and player stops. The table has membership by denomination, not attendance or
  network strength. Two candidate proxies, level-kept to 0.25: Baptist+Methodist share (above), or Black Protestant
  share (eastcoast 0.21, greatlakes 0.19, greatplains 0.09, deepsouth 0.63, southwest 0.24, rockies 0.03, westcoast
  0.11). Either makes the Deep South two to three times the default and the Rockies and West Coast a third to a half.
- **collegeCount is inert.** Its only reader is the CollegeFolk segment share, `0.02 + clamp(collegesPerMillion / 25,
  0, 0.12)`, which saturates at 3 colleges per million. Every region is authored at 7-11 per million, so every region
  sits on the 0.12 cap and the count changes nothing. See "College count" below.

**College count (researched 2026-12-02).** Source: *Statistical Abstract of the United States: 1961*, No. 168,
"Institutions of Higher Education: Number, Faculty, and Enrollment, by States": 1958 (Office of Education, *Biennial
Survey of Education*; resident degree-credit enrolment, first term 1957-58), read from the census.gov scan
(`1961-03.pdf`, page 127). 1,922 institutions in the 48 states and DC (1,934 with Alaska, Hawaii and the service
academies); the Digest of Education Statistics gives 2,004 for 1959-60. The IPUMS 1960 5% gives the students
themselves: persons 16+ enrolled with at least 12 grades completed, counted where they lived in April 1960 (2.92M).

| Region | Institutions 1958 | collegeCount authored (after census scale) | Institutions per M | Students per 1,000, No. 168 (all resident) | Students per 1,000, IPUMS 1960 | Enrolled share of ages 18-24, IPUMS |
|---|---|---|---|---|---|---|
| eastcoast | 604 | 480 (504) | 11.0 | 16.2 | 16.6 | 15.0% |
| greatlakes | 366 | 260 (283) | 9.3 | 15.2 | 15.4 | 14.1% |
| greatplains | 247 | 160 (159) | 16.0 | 17.6 | 17.6 | 16.7% |
| deepsouth | 310 | 130 (259) | 10.4 | 12.2 | 12.9 | 10.9% |
| southwest | 146 | 110 (110) | 10.3 | 17.9 | 16.4 | 13.5% |
| rockies | 52 | 50 (50) | 11.3 | 19.6 | 21.7 | 18.0% |
| westcoast | 197 | 170 (170) | 9.7 | 20.9 | 20.5 | 16.3% |

- The two student measures agree region by region (within 2 per 1,000 everywhere), so the IPUMS table is a sound
  source for a college audience.
- The authored counts total 1,535 after the census scale against 1,922 real. Great Plains (Iowa, Missouri, Kansas
  church colleges) and the Great Lakes are a third short.
- **Institutions are a poor proxy for a college audience.** Per million they are flat (9-11 everywhere but the Plains),
  while students per 1,000 run from 12 in the Deep South to 21 on the West Coast: California's colleges were big
  public campuses and junior colleges, the South's small ones.
- **Built under `--census-region-keys` (2026-12-02):** the CollegeFolk term becomes `0.02 + 0.12 x students per
  1,000 / 16.36` (IPUMS students, national 16.36), so the population-weighted national term stays at the 0.14 every
  region had on the saturated count. Raw terms before the segment shares are normalised: rockies 0.180, westcoast
  0.170, greatplains 0.149, eastcoast 0.142, southwest 0.141, greatlakes 0.133, deepsouth 0.115 (all 0.140 before).
  `collegeCount` itself is unchanged and still read with the switch off.

`CensusPopulation.ApplyCore` sets `EconomicScale` so the census-sized national buying population equals the one the
authored populations and authored keys give. Readers that use the keys directly (segment shares, album willingness
and affinity, the retail envelope, rack and budget-LP pools) are not held by the scale; the level-kept values keep
their national move small. Any switch needs a decade A/B at the end of the audit; none was run.

**Built: `--census-region-keys`** (opt-in, not in the game profile; requires `--census-population`). Sets the four
level-kept values above and the college students per 1,000 (College count, below) in `CensusPopulation.ApplyCore`, after the authored buying population is measured, so
`EconomicScale` holds the national buying population exactly and only its regional split moves (urbanization, income
and youth); church strength is not part of the buying population. Checked in `RetailPurchaseEnvelopeChecks`.

**104-week screen (2026-12-02, seed 1001).** `crk104-ctl-1001` against `crk104-on-1001`: both on the game profile with
`--act-decides --solo-gate-headliner --opening-leaving-clause --spotlight-tenure-exempt`; the arm adds `--census-region-keys`.
- The national retail envelope is identical (263,883,152 in both), so `EconomicScale` holds the buying population exactly.
  Total units -0.25%.
- Regional split of units: eastcoast +0.7 points, rockies and southwest +0.2 each, greatlakes -0.5, westcoast -0.6. This
  is the direction of the urbanization and income moves.
- Genre shares moved by up to 1.7 points (traditional-pop +1.7, soul -1.2, folk +1.0, teen-pop +1.0). Gospel fell from
  1.8% to 0.9% in every region, the Deep South included, where church strength more than doubled. Gospel acceptance is
  flat in both arms, so the gap comes from charting records: the control had a #2 gospel record and seven more in the
  Top 20, while the arm's best peaked at #26. That is one hit cluster in one seed. It needs a second seed before it is
  read as an effect of the church key.
- Not adopted. No second seed has been run, and the decade A/B waits for the end of the branch.
