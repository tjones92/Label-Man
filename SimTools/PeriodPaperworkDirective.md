# Period Paperwork Directive

Status: **steps 0-4 built** (2026-12-22). Player side only. World events (election, JFK, March on
Washington, Beatles) belong to the events expansion and are left out on purpose.

## Goal

Running a small label in 1960 meant paper and waiting: a sample disc in the mail, a check that hadn't come, a form the
union wanted. Each addition below is a physical object that arrives, asks for one decision, and costs something if
ignored.

Rules for all of them:

1. **Nothing tells you what you weren't there to hear.** A missed call leaves no note. Letters do arrive.
2. **The desk shows what the label knows, not what the simulation knows.**
3. **One object, one decision.** If the right answer is always the same, it is a carbon in the file, not a form.
4. **AI worlds stay byte-identical.** Draws are keyed (`MixedUnit` / `OfficeUnit`), never `GameRandom` or `GD.Rand*`.
5. Numbers marked *(authored)* are game choices with no source behind them.

## Build order

| Step | What | Size |
|---|---|---|
| 0 | Renewal carries the unrecouped balance | one line plus the terms text |
| 1 | Missed plant call, then the test pressing | medium |
| 2 | Morning mail and checks | large; changes early cash timing |
| 3 | Distribution renewal papers | medium; fixes a confirmed bug |
| 4 | Union session contract | medium; adds leader and overtime pay |

---

## 0. Renewal carries the balance (built)

`FinalizeRenewal` adds the new advance to whatever the act still owed instead of replacing it. The renewal table says so
before you sign ("The old contract still shows $340 to recoup..."), and the ledger gives both figures.

## 1a. The missed plant call (built)

`Systems/PlayerDesk.PlantDates.cs`. The penalty stays and nobody leaves a note. What changed is what the desk shows:

- A missed call moves the real date (`PressOrder.Arrives`) and records the slip as untold (`SlipDays`). Everything the
  player reads uses `ShownArrives`, the date the plant quoted.
- On that morning the ledger says "The boxes were due today. Nothing came.", the run reads LATE, and a release date can't
  be set until you know more. If you are out of town, the note waits for the first morning you are home.
- **RING THE PLANT** (Catalog card): five minutes, a toll on the next bill, a free line, weekdays 9 to 5. It gives the real
  date and why it moved.
- You also learn it from a secretary's plant call, a rush order, or Floria's man. Hearing the foreman out and not ringing
  back counts as being told.
- A missed printer's proof call works the same way. A proof you received and didn't return still says what it cost.

## 1b. The test pressing (built)

The plant plates the lacquer, pulls a few samples and mails you one before running the job.

- **When:** first runs only, two business days after `PlatingComplete`, inside the existing queue time. If the queue is
  too short for that, there is no sample and no hidden fault.
- **Listening:** ten minutes at the office. The text describes what you hear and never names the cause.
- **Answering:** pass it, ring and reject it (toll), or mail it back free and lose the two days the slip takes.
- **No answer by the last weekday before `QueueComplete`:** the plant presses it as it is.

| What you hear | Cause | Odds | Sent back | Pressed anyway |
|---|---|---|---|---|
| Sounds like the tape | nothing wrong | 80% | wastes 3 days | fine |
| Long notes waver | hole off centre | 8% | 3 days, free | 5% bad copies |
| Crackle in the same places | bad stamper | 8% | 5 days, free | 10% bad copies |
| Spitting "s", breakup near the end | the lacquer | 4% | 8-12 days and $38 | 8% bad copies |

All odds, delays and shares are *(authored)*.

Bad copies surface as shops on the trunk route sell the record: customers bring some back, the shop swaps them off the
shelf, and those copies are never paid for. The first shop to see it writes once.

Not built, or different from the first design:

- **Crossed labels** (the wrong song on the A side) is left out. It needs the whole run to be sold backwards.
- **Coverage:** copies sold to one-stops, off the counter or at hops don't bring bad ones back.

## 2. Morning mail and checks in it (built)

`Systems/PlayerDesk.Mail.cs`, `UI/PlayerDeskPanel.Mail.cs`. The 4% daily wire is gone.

1. On the 1st, each account's balance is closed onto a statement (`PlayerStop.StatementDue`).
2. Between the 8th and the 12th it mails a check for that amount. It takes one mail day in town and two or three from
   anywhere else, with no delivery on Sunday. About 15% skip the month, and anything under $2 waits for the next statement.
3. The check is paper until it is banked: 20 minutes plus the usual bus or fare, Monday to Friday, 9 AM to 3 PM.
4. The money counts the next business day. About 3% come back five business days later marked NOT SUFFICIENT FUNDS. You
   can try the bank once more (40% bounce again) or put the money back on that shop's account.

A secretary opens the mail and banks the checks on any banking day she works, whether or not you are in town. Without
one it piles up while you are on the road. Collecting in person still pays on the spot.

The tray also holds the test pressing and the answers to tapes you posted (`MasterDeals`, `SongPlacement`). The cash
card lists checks to bank, money at the bank, and statements still to be paid. All dates and rates are *(authored)*.

Opened letters are typed on the sender's letterhead (`ReadLetter`); checks are drawn as checks (`UI/MailedCheckSlip.cs`).

**Opening cash, old wire against checks** (`OpeningCashLockRunner`, 180 days, Detroit, `--sell=working`; 1001 and 2002
eager, 5005 and 6006 frugal). Lowest cash, wire / checks: 1001 -$69 / -$57; 2002 -$40 / -$47; 5005 $69 / $67; 6006
$115 / $105. Day 120 cash is $4 to $14 lower with checks. Seed 2002 closed on day 152 in both arms. Seeds 3003 and 4004
never released a single and show nothing. The bot collects from its home shops in person every few days, so it mails
few checks (0 to 4 bank trips) and no check bounced: this does not test a label with many far accounts.

**Businesses pay by check too** (`PayByCheck`):

- **Wholesale houses and one-stops on terms** mail a check when the invoice falls due (two or three days, one in town). A short
  payment shows when the envelope is opened, not before. Released returns reserves and recovered deductions come the same way.
  A one-stop's first carton is still cash on delivery.
- **Master and song advances** are a check handed over if you sign in the buyer's town, and mailed otherwise. One handed
  over on the road travels with you until you are home.
- **Quarterly statements** are a letter with the check in the same post. On a lease, the act's share goes out when that
  check counts.
- These never bounce; a house's unreliability is already its short payment. Shops' checks still can.
- The weekly books count a check in the week the bank does, shops' included.

**What the wait costs** (`MailChecks`, a staged hit: 23 houses each owing $400 a week for 12 weeks, banked as soon as each check
comes). The money counts 4 to 5 days after the due date, and at most $8,315 was on paper at once. The opening-cash bot is
unchanged day by day in all four seeds, because it never has a wholesale invoice fall due: it says nothing about this.

**Posted answers stay sealed.** Until you open the letter, neither an offer nor a pass shows under Books, on the regional
breakout page or on the cash card, and the offer can't be signed. The morning alert says only that there is a letter. The
21 days run from the day it arrives, and an offer that lapses unread does so silently.

Not built, or left as it was:

- The performing-rights statement, carrier refunds and booking commissions still go straight to the bank.
- `--checks=off` on `OpeningCashLockRunner` keeps the old wire for comparison.

## 3. Distribution renewal papers and the distributor's money (built)

`Systems/PlayerDesk.DistributionPapers.cs`, `Systems/CompetitorManager.PlayerDistribution.cs`,
`UI/PlayerDeskPanel.DistributionPapers.cs`, `SimTools/DistributionPapersChecks`. AI labels' deals still go through
`ResolveDistributionDeal` as before; the player's label no longer does.

**The letter.** Four weeks before the term ends, new paper is mailed. It stays sealed until its letter is opened.

- The terms are the ones an AI label would renew on: the same, or, for a label that leans on the distributor (dependency at
  `dealDependencyHigh` or more), 5 points more to them and 7% less reach.
- **SIGN THE NEW PAPER** (15 minutes, at the office). The old terms run to the last day.
- **ASK FOR THE OLD TERMS** (one 10-minute call, with a toll). A Top 40 record in the last year always gets them; otherwise
  the odds are 35%.
- There is no button for letting it run out: you just don't sign. The deal ends the day after the last day, half the borrowed
  reach stays, and spare cash goes back against any unearned advance. A letter never opened ends the same way.
- A label that has outgrown P&D deals gets a letter saying there will be no new paper.
- **From 1966**, where an AI label could have been absorbed, the letter also offers to buy the label. The price is 90% of the
  valuation Floria's buyer uses, limited to what the distributor can spare. Selling asks first, pays off any lien and ends
  the run. The renewal is offered beside it, so refusing to sell doesn't cost the deal.

**The money.** The distributor's share of each week's sales goes onto an account instead of into the bank. On the 1st it sends
a statement (copies, sales, its share, what it held against the advance) with a check in the same post. The advance on
signing is a check too, handed over if you are in their town. The amounts are unchanged; only the day they count moves. If
the distributor goes under, the account is still paid in full, as a failed wholesale house's invoices are.

The notice, the monthly settlement, the odds and the price are *(authored)*.

**The masters clause** (`Systems/PlayerDesk.DistributionMasters.cs`). When an offer says they take the masters, it covers the
record that earned the offer and everything released while the agreement runs. During the term you sell those records as
before but can't lease or sell their masters, and they don't count toward what a buyer would pay for the label. Renewing
carries the clause on. When the agreement runs out, the distributor owns them: it buys the copies you have left at cost,
and pays the act from then on. Older records and masters you never released stay yours. A distributor that goes under takes
nothing. The coverage, the price for the copies and that last rule are *(authored)*. AI labels are unchanged: for them the
clause is still only a label.

## 4. The union session contract

At the end of any date with hired players, the leader puts a form on the piano: who played, the hours, the titles, the
scale. You sign it, and a copy goes to the local.

- **On contract:** each hired player gets scale or their usual fee, whichever is higher; the leader gets double. Going
  past three hours costs overtime.
- **Cash, no paper:** today's price. The local may hear of it, more likely when the record sells *(authored)*. Then it
  bills you the difference, and union players won't take your dates until you pay.
- First version covers hired players only, not a signed band playing on its own record.

This changes prices a little. Players good enough to hire read at 0.55 or better, so `SessionPlayerFee` already charges
about $48–75, close to the AI side's `ScalePerSession1960 = 50`. The scale floor rarely bites; the leader's double and
the overtime are the real new cost, and so the real temptation to skip the paper. Backing singers cost $10–40, but they
came under a different union (unchecked), so leave them off this form.

**Built** (`Systems/PlayerDesk.SessionContract.cs`, `UI/PlayerDeskPanel.SessionContract.cs`, checks in
`SimTools/SessionContractChecks.tscn`). How it works, with the choices the design left open:

- The form comes up when a date is printed or abandoned. It lists members' replacements, house players and horns. The
  leader is whoever was there longest, then the best reader; a player hired alone is the leader. Arrangers and producers
  are left off as well as backing singers.
- Fees are still paid when the players are hired, so signing costs the difference, and it goes on the masters' cost. A
  driven-in player's travel doesn't count toward scale. The booking page shows the most that signing could add.
- A call is three hours. Overtime is time and a half by the half hour, never more than the price of a second call. Each
  day of a lockout is its own call. Players' time starts when they arrive and stops before the final playback. *(authored)*
- A form not signed by the end of that day, or before you leave town, stays unsigned.
- The local's weekly chance of hearing of an unsigned date is 0.2%, plus 1.2% times the square root of thousands sold, up
  to 25%, from two weeks after the date until a year after. A date that is never released comes out about one time in
  ten; a hit nearly always does. *(authored)*
- The bill comes as a letter. From the day it arrives, no replacement, house player or horn will come, anywhere, until
  the local has your check. A room that insists on its house band is shut to you. A player already booked still comes.

## 5. Faults fixed alongside the paperwork

Found by the period audit, all player only (`SimTools/AuditBugChecks`):

- **A signed date keeps its leader.** Hiring a producer no longer cancels a date the arranger signed for. It still falls
  through if that person has left.
- **The runner's carton goes with the master.** The buyer pays for the copies he is carrying, and he stops selling them.
  You can also take a carton back, for the same time it takes to hand one over. A road route for a record you no longer own ends.
- **Packing is time at the desk**, so a call that rings meanwhile is answered. The walk to the depot is still time away.
- **Dead stock travels** (`Systems/PlayerDesk.Returns.cs`). Sent for from the office, it leaves the shop on its next working day
  at your expense and is stock again when it arrives. One-stop returns work the same way. Picked up in person, it comes back
  with you. One copy in twenty is scuffed, with a keyed draw for the fraction, so one copy is no longer always lost. Who pays
  the freight is *(authored)*.

---

## What the sources support

- **Test pressings.** Lacquer to master to mother to stamper, with samples from an early stamper, often marked by hand,
  and the lacquer number cut by the engineer: [Secrets of the dead-wax](https://pspatialaudio.com/deadwax.htm),
  [record production](https://en.wikipedia.org/wiki/Production_of_phonograph_records). Producers could reject one:
  [Rolling Stone](https://www.rollingstone.com/music/music-news/mud-on-the-tracks-defective-records-40273/3/) (later
  than the 1960s). *Not found:* how a small 1960 label's plant handled approval, or its turnaround.
- **Session scale.** $56 for three hours in December 1963, with the union asking $61:
  [Billboard, 21 Dec 1963](https://www.worldradiohistory.com/Archive-All-Music/Billboard/60s/1963/Billboard%201963-12-21.pdf)
  (from a search summary; the PDF was too large to open). That fits the game's derived $50 for 1960. *Not found:* the
  1960 rate, the leader's double or overtime terms.
- **Off the books.** Some Muscle Shoals players signed for three hours when sessions ran longer:
  [Southern Cultures](https://www.southerncultures.org/article/helping-pave-the-road-to-fame/).
- **Slow money.** Distributors taking records 90 days before paying:
  [history-of-rock.com](https://history-of-rock.com/independent.htm) (a general overview). A hit could break a label
  that wasn't paid in time: [Spontaneous Lunacy](https://www.spontaneouslunacy.net/sonny-thompson-late-freight-miracle-128/)
  (about 1948). *Not found:* a monthly statement cycle for small shops, or bounced-check rates.
- **Banks.** The Federal Reserve credited checks within two business days at most:
  [hearing volume quoting a 1965 document](https://www.govinfo.gov/content/pkg/CHRG-89hhrg54508/pdf/CHRG-89hhrg54508.pdf).
- **Mail.** Homes went to one delivery a day in 1950; business districts kept more:
  [USPS](https://about.usps.com/who/profile/history/pdf/deliveries-per-day.pdf). Sources disagree on how many, so the
  design uses one.

## Held for later

- **Court approval for minors.** California had it from 1927
  ([Warner Bros. v. Brodel](https://caselaw.findlaw.com/court/ca-court-of-appeal/1794087.html)); New York from 1961,
  capped at three years ([Bright Tunes v. Lee](https://www.leagle.com/decision/19646443misc2d21159), the Chiffons'
  case). It fits after the Sunday dinner with the parents: a New York contract with a 17-year-old could be walked away
  from until the law changes, and a court visit fixes it afterwards. The rule in other states is unchecked.
- **Telegrams.** The minimum became 15 words, $1.60 New York to San Francisco:
  [Time](https://content.time.com/time/subscriber/article/0,33009,815375,00.html). Good for reaching a plant or a DJ
  when nobody answers the phone.
- **Excise return.** The player never pays the 10% record excise. How often a small maker filed in 1960 is unconfirmed.
- Payola papers, founding errands, holidays and weather, and lodging on the road in the segregated South.

## Checks to write

- A missed plant call: every screen still shows the quoted date, and the owner's call reveals the true one.
- Test pressing: each fault, both answers, silence, a window too short, and a save made mid-window.
- Checks: totals conserved across statement, mail, deposit and bounce; nothing paid twice when you collect in person.
- Distribution: no player deal renews or absorbs without a signature; AI results byte-identical with a player present.
- Session contract: scale floor, overtime, and the off-the-books bill.
