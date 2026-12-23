# Period fit: five proposals

**Built December 23, 2026**, on `codex/player-staffing`. "What was built" lists where the build differs from the proposals below, which are
kept as they were written, for their sources.

These are items 5 to 9 of "Things that don't fit the period" from the 1960s
authenticity audit; items 1 to 4 are fixed on the same branch. Line numbers are as of that branch.
Numbers marked *(authored)* are invented for play. "Not found" means a web search did not settle it. The sources were read
as search extracts, not as full scanned pages, so open the page before quoting one in the game.

**Suggested order:** 9 (a bug), 5 (a small display change), 8 (one number, wide effect), 7 (new behavior), 6 (mostly leave alone).

| # | Item | Verdict | Changes AI worlds? |
|---|---|---|---|
| 5 | Gold at 500,000 | Wrong for the period: a gold single was 1,000,000 | No |
| 6 | Flat prices | Right for the 45 to 1968; wrong for the mono LP after June 1967 | Not if only the player's side and the paper change |
| 7 | No holidays | A real gap | No |
| 8 | 64 mph | Too fast; about 50 fits | No |
| 9 | Studio trips quoted as drives | Confirmed bug | No |

---

## 5. Gold records at 500,000 copies

**What the code does.** Three displays use 500,000 as gold, for singles and LPs alike. Nothing in the simulation reads it.
- `UI/PaintedGoldRecord.cs:13`, `GoldUnits = 500_000`: the framed disc on the office wall, and its announcement.
- `UI/ChartDetailPanel.cs`, `RefreshStamps`: "Gold record" at 500,000 and "Million seller" at 1,000,000.
- `UI/ChartDetailPanel.cs`, `GetSalesTierDescription` and `SalesStanding`: "Gold Record territory" and "Gold record."

The Gold Record *feats* in `Systems/PlayerDesk.InstinctFeats.cs` are a character reward and do not use sales.

**What history supports.**
- The RIAA began its award in March 1958. A gold **single** meant one million copies; 500,000 applies only from 1989.
  ([RIAA certification](https://en.wikipedia.org/wiki/RIAA_certification), [RIAA history](https://www.riaa.com/?p=432))
- A gold **LP** meant $1 million in sales, not a number of copies. Most accounts say at the manufacturer's wholesale price,
  taken as about a third of list. One source says retail.
- A claim had to be audited. Small independents mostly stayed out: they had trouble getting paid by distributors and did not
  want their books examined. Motown gave out its own uncertified gold records.
  ([West Grand Blog](https://www.adampwhite.com/westgrandblog/gold-plat))
- **Not found:** an RIAA document from the time giving the exact LP formula. Some modern pages wrongly give 500,000 for 1958.

**Recommended change.**
1. Singles: gold at 1,000,000. Drop the separate "Million seller" stamp, because it would mean the same thing.
2. LPs: gold at $1,000,000, counting a third of list per copy. That is about 754,000 copies at $3.98, or 602,000 at $4.98.
3. The player's disc is the label's own presentation, not an RIAA award. The plaque says "PRESENTED BY [LABEL]".
4. Below a million, the player's card says "Half a million sold", with no award.

**What else it affects.** The wall disc becomes much rarer; many good games will never see one. A save with a record between
500,000 and a million loses its disc on loading. The first look after loading never announces (`hasBaseline`), so there is no false notice.

**How to test.** Extend `PeriodFitChecks`: a single at 999,999 and at 1,000,000, and an LP on each side of its line. Load a save
with a 600,000 seller and confirm no disc and no announcement.

---

## 6. Flat prices across the decade

**What the code does.**
- A 45 lists at $0.98, sells to dealers at $0.63 and to jukebox operators at $0.58 all decade (`Systems/PlayerDesk.cs:5504-5506`).
- AI labels use the same 45 price. An LP lists at $3.98 mono and $4.98 stereo, and every LP is stereo from 1968
  (`Systems/EconomyAuditC.cs:26-55`).
- The newspaper prints $3.98 and $4.98 in every year (`UI/PaperExtras.cs`, `Prices`). Its stamps, gas, bread and coffee do rise.
- AI staff wages rise 3% a year (`Systems/LabelCorporateModel.cs:112`), and the legal minimum wage steps up on dated days
  (`Systems/PlayerDesk.OfficeStaff.cs:314`). The player's motel stays $9 (`Systems/PlayerDesk.cs:960`).

**What history supports.**
- **A flat 45 is right.** One price history gives $0.98 for the whole of 1958-1968.
  ([Rather Rare Records](https://www.ratherrarerecords.com/retail-price/)) Shops often sold below list.
- **The mono LP rose $1 in June 1967.** Columbia, Epic and Okeh raised mono to the stereo price from June 5, and RCA and Capitol
  did the same. ([Record World, June 3, 1967](https://www.worldradiohistory.com/Archive-All-Music/Record-World/60s/67/RW-1967-06-03-A.pdf),
  [June 10](https://www.worldradiohistory.com/Archive-All-Music/Record-World/60s/67/RW-1967-06-10.pdf),
  [Billboard, Dec 30, 1967](https://www.worldradiohistory.com/Archive-All-Music/Billboard/60s/1967/Billboard%201967-12-30.pdf))
- **Something moved in 1969.** Billboard for January 25, 1969 mentions a new suggested list for singles from February 1, tied to
  RCA's stereo singles. **Not found:** the new price; the scanned text is garbled.
- **Not found:** dated figures for motel rooms, studio hours or pressing. General prices rose roughly a quarter from 1960 to 1969,
  from memory and not checked here.

**Recommended change.** Do not add general inflation. Make only the documented change:
1. The paper prints one LP price, $4.98, from June 1967.
2. Leave the 45 alone until someone reads the January 25 and February 1, 1969 issues.
3. Later and separately, consider a slow rise in the player's motel, studio and pressing costs *(authored)*. A flat 98¢ record
   against rising costs is a true squeeze of the decade, but it is a balance change.

**What else it affects.** Step 1 is display only. Moving the AI's LP price date from January 1968 to June 1967 would change AI
income, so it needs its own switch and a paired run. Step 3 changes how hard the late decade is.

**How to test.** Step 1: check `PaperExtras.Prices` on May 31 and June 5, 1967. Step 3: the opening-cash runner plus one played year
late in the decade.

---

## 7. No holidays

**What the code does.** Only weekends exist. Banks close Saturday and Sunday, and mail skips Sunday
(`Systems/PlayerDesk.Mail.cs:81-83`). Plants and distributors answer the phone on weekdays (`PlayerDesk.PlantDates.cs:51`,
`PlayerDesk.DistributionPapers.cs:135`). The label's own counter closes on Sunday (`PlayerDesk.Catalog.cs:194`). So the bank is open and
the plant answers on Thanksgiving and on a weekday Christmas. Christmas *buying* is already present as monthly
curves (`Systems/MarketSeasonality.cs:15-20`), and television has school holidays (`Systems/Media/BroadcastExposure.cs:70`).

**What history supports.**
- Before 1971 the holidays kept fixed dates: Washington's Birthday was February 22, Memorial (Decoration) Day May 30 and
  Veterans Day November 11. ([Uniform Monday Holiday Act](https://en.wikipedia.org/wiki/Uniform_Monday_Holiday_Act))
  With New Year's Day, July 4, Labor Day, Thanksgiving and Christmas, that makes eight. Columbus Day and Martin Luther King Day
  were not yet federal holidays.
- Federal holidays affect mail and bank business.
  ([Congressional Research Service](https://www.everycrsreport.com/reports/98-301.html))
- November 25, 1963 was a national day of mourning. In Spokane nearly all downtown shops closed, and there was no regular mail.
  ([Spokesman-Review](https://www.spokesman.com/stories/1963/nov/24/most-retailers-and-public-services-close-monday))
- **Not found:** which ordinary shops closed on each holiday in 1960, or what pressing plants did. It varied by town and state.

**Recommended change.** One small table, `PeriodHolidays.On(date)`, read only by the player's desk:

| Days | Bank and mail | Plant, distributors, label offices | Shops |
|---|---|---|---|
| New Year's, July 4, Labor Day, Thanksgiving, Christmas, Memorial Day | Closed | Closed | Closed *(authored)* |
| Washington's Birthday, Veterans Day | Closed | Open *(authored)* | Open |
| November 25, 1963 | Closed | Closed | Closed |

A holiday on a Sunday is kept on Monday. Clubs stay open. The desk calendar prints the day's name in red, as calendars did. No reminders
and no new appointments: the player reads the calendar. The day of mourning is not shown ahead of time, and is announced only
in the paper of November 23 or 24.

**What else it affects.** Check clearing, mail, due dates and staff shifts all count days with their own weekend tests, about fifteen
places. Move them to one shared `BusinessDay(day)` first, with no change in behavior. A letter or check already in the mail in an old
save could arrive a day later. AI labels and weekly charts are untouched.

**How to test.** A date table for 1960-1969, including Sunday cases such as July 4, 1965 and December 25, 1960. Bank a check on
Wednesday, November 23, 1960 and confirm it clears a day later than now. Run the Mail, Plant Dates, Phone, Office Staff and save checks.

---

## 8. Driving at 64 mph

**What the code does.** `DriveMph = 64` (`Systems/PlayerDesk.cs:140`, used at `:4681`). The used car does 58, the cab 60 and the bus
42 including stops (`Systems/PlayerDesk.Transport.cs:31-34`). Miles are straight-line distance times 1.17
(`Systems/DistanceModel.cs:112`). There is no change over the decade.

**What history supports.**
- The Bureau of Public Roads drove a passenger car on 14 matched routes in summer 1959. It averaged **48-50 mph on two- and four-lane
  rural roads** and about 60 on divided, controlled-access toll roads.
  ([*Public Roads*, June 1961](https://rosap.ntl.bts.gov/view/dot/59602/dot_59602_DS1.pdf))
- About half the planned Interstate system was open by the end of 1965 or 1966.
  ([FHWA density map page](https://www.fhwa.dot.gov/interstate/densitymap.cfm))
- **Not found:** a reliable figure for Interstate miles open in 1960 (sources conflict), or a national 1960 average for all cars.

So 64 mph is faster than the test car managed even on the toll roads.

**Recommended change.** One table by year for the old and new car: 50 mph for 1960-63, 53 for 1964-66 and 56 for 1967-69. The first
figure is sourced; the later two are *(authored)*. Used car: 4 mph less. Cab: the same as the car. Bus: leave at 42.

**What else it affects.** This is the widest of the five. Measured over the game's 460 one-way legs between towns in reach:

| | 64 mph now | 50 mph |
|---|---|---|
| Legs of 6 hours or less (same-day studio limit) | 86 | 56 |
| Legs of 12 hours or less (fits one day) | 238 | 156 |
| Detroit-Chicago | 4h | 6h |
| New York-Boston | 3h | 4h |
| Los Angeles-San Francisco | 6h | 8h |

- Some out-of-town studios move from a day trip to an overnight, and some drop off the list
  (`Systems/PlayerDesk.StudioAccess.cs:58-64`).
- The distribution man's routes get shorter (`Systems/PlayerDesk.FieldStaff.cs:345`).
- The bus stops looking so poor beside the car, which softens losing the car to the lien.
- `Travel` refuses any car trip that does not fit the day, the trip home included. At 50 mph more towns are over 12 hours from home, so a
  player that far out must hop through a nearer town. Better to let a long drive break at a motel. **Settle this before changing the number.**

**A related fault, not on the list.** Distances cross water: Detroit-Cleveland comes out near 101 miles, straight over Lake Erie. By
road it is about 170 (from memory). A short table of corrected pairs would fix it and matters as much as the speed on those legs.

**How to test.** Known drive times for ten pairs. For every home town: at least one out-of-town studio, one overnight room and two
neighboring towns within a day. Then the Transport, Studio Access, Studio Rooms, Office Field and Opening Cash scenes.

---

## 9. Studio trips quoted as car drives without a car

**Confirmed.**
- `StudioOffer` always quotes the old car: `DriveQuote(Label.homeCityId, shape.CityId)` (`Systems/PlayerDesk.StudioAccess.cs:139`). So
  does the list of rooms (`:58-64`).
- `Travel` uses whatever the player really has: `TravelQuote(CurrentCityId, dest.cityId, mode)` (`Systems/PlayerDesk.cs:4722`).

Checked in a running game: from Detroit with no car and the bus as the way out, the booking sheet and the trip disagree.

| Room in | Quoted | What `Travel` charges |
|---|---|---|
| Chicago | 4h, $6 | 8h, $7 |
| New York | 9h, $11 | 14h, $14 |
| Philadelphia | 8h, $10 | 13h, $13 |

The faults that follow (read from the code; each booking path was not played through):

1. **Wasted trips.** Booking checks that the quoted drive plus the session fits the day (`Systems/PlayerDesk.Studio.cs:120`), then travels
   (`:160`), then sets up. After the longer bus ride, setup may not fit: the call returns "Setup no longer fits today" with the fare
   spent and the player in the wrong town.
2. **The wrong hours are checked** for the act, the house band and the backing singers, because the start time moves.
3. **The log is false.** It says "Drove 4h... ($6 gas)" (`Studio.cs:194`, `Systems/PlayerDesk.StudioTrips.cs:72, 100`).
4. **A cab is offered trips it will refuse.** The 75-mile limit appears only after the player commits.
5. **The band rides free.** One fare is charged, however many people travel.
6. **A used car is also misquoted**, since it is slower and dearer than the old one.

**What history supports.** Bands without a car did go by bus, each with a ticket. A 1958 California scale for Greyhound ran from 2.8¢ a
mile on short trips to 1.6¢ on trips over 400 miles, so the game's 2.5¢ is fair.
([California PUC filing](https://files.cpuc.ca.gov/LegacyCPUCDecisionsAndResolutions/Decisions/Decisions_D57801_to_D73750/D58183_19590324_A40057.pdf))
**Not found:** a contract or union rule on who paid a new act's fare to a session. The game already has the label pay the band's
motel, so the label paying fares is consistent *(authored)*.

**Recommended change.**
1. One method, `StudioTravelQuote(cityId, people)`, returns the mode, hours, cost and any refusal. `StudioOffer`, the room list, the booking
   check and `Travel` all use it, so the quote is always what gets charged.
2. Fares:
   - **Car:** gas only, as now. The band rides along or follows in its own car.
   - **Bus:** one ticket each for the player and every active member. Four members and the player to Chicago is $35, not $7.
   - **Cab:** one fare for up to four passengers, two cabs above that *(authored)*. Refused rooms are shown as out of a cab's range.
3. The label pays the fares, as a travel cost like the band's motel. It is not charged against the act.
4. The way home: the band's return tickets are bought with the outbound ones, so the quote shows the full cost. The player pays their own
   way home as now.
5. A bus trip too long for a same-day session becomes an overnight, through the trip system that exists. Wording follows the mode: "Took the bus
   to Chicago with the band (8h, $35 in fares)".
6. If the act owns a car or has a manager who drives, it could take itself. Leave that for later.

**What else it affects.** Fewer rooms are in reach without a car, and out-of-town sessions cost more: a real price for losing the car,
and a harder one. The trip record saves its hours and cost, and loading rejects a trip over 12 hours
(`StudioTrips.cs:108`), so keep the offered bus trips within 12 or raise that limit with care. Cash planning and
completion warnings read `offer.Gas` and will follow. Players who still have the old car see no change.

**How to test.** For each mode, book a same-day session and an overnight, and check that hours, fares and log match the quote to the
cent. Sweep start times on the bus and confirm no booking ever fails after the fare is paid. Check acts of one, four and six. Save and
load in the middle of a trip. Then the Studio Access, Studio Rooms, Transport and save scenes.

---

## What was built

- **9, studio trips.** As proposed. `QuoteStudioTravel` (`Systems/PlayerDesk.StudioTrips.cs`) is the one quote. The band's bus tickets are returns,
  so a group of four and the player cost $63 to Chicago, plus the player's own $7 home. Checks: `StudioTripChecks`.
- **5, gold.** As proposed (`UI/GoldRecordAward.cs`). The plaque names the label; the count is in the tooltip.
- **8, driving.** 50, 53 and 56 mph; the used car 4 less; the cab the same. A drive too long for one day now stops at a motel and arrives the next
  day, up to 24 hours at the wheel. Before, such a drive was refused while the bus could make it. Six Detroit legs go round Lake Erie
  (`PlayerDesk.RoadMiles`, approximate). The AI labels keep the map's own distances.
- **7, holidays.** `Data/PeriodHolidays.cs` and `Systems/PlayerDesk.Calendar.cs`. Staff are paid for holidays but don't work them. The label's own counter
  closes. **Other people's shops do not:** they can already be worked on a Sunday, so closing them only on holidays would be odd. Shop hours,
  Sundays included, are a separate job. The funeral of November 25, 1963 is announced in the paper of November 24.
- **6, prices.** The price board only, from June 5, 1967.
