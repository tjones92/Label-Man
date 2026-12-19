# Does stronger listener response predict a lasting station placement?

**Keep the visit extension experimental.** In six 52-week simulations only two of 49 observable extensions graduated at the following meeting. Neither was among the 28 observable extensions with at least 50 expected requests. The two additional simulations produced no graduations in either group. There is too little evidence to set a new threshold or conclude that stronger response hurts a record.

## Test design

The [original four runs](Promotion30VisitRequests.md) provided 27 extensions. Two more runs (5505 and 5606) added 24. All used the same 50% audience variance, visit allocation, ordinary expansion, request test, two Light slots and competitive ranking. No new threshold affected play. The comparisons apply to supported records that actually needed and won an extension, excluding immediate regular placements.

[ListenerRequests](../Systems/FameGatekeepers.cs) models expected calls as 10% of the contacted audience times the regional enthusiasm rate. A separate random test determines whether enough actionable calls arrived. Expected calls are a model estimate, not a count of observed calls. Enthusiasm is a modeled regional response, not a station poll.

I rounded the original 27 medians (50.80 expected calls and 1.395% enthusiasm) to 50 and 1.4% before scoring the two additional runs. The primary outcome is graduation into regular rotation at that station one meeting later. Follow-up starts at the extension meeting. Only complete windows count. First Top 40 entry requires no Top 40 appearance through the meeting week.

| Signal among extensions | Graduated next meeting | Same station at +4 | First Top 40 in next four weeks |
|---|---:|---:|---:|
| Under 50 expected calls | 2/21 | 1/21 | 3/17 |
| At least 50 | 0/28 | 0/26 | 4/23 |
| Enthusiasm below 1.4% | 1/30 | 1/28 | 6/25 |
| At least 1.4% | 1/19 | 0/19 | 1/15 |

The two graduates had 30.36 and 39.12 expected calls. In the initial four runs graduation was 2/10 below 50 and 0/15 above or equal. In the two added runs it was 0/11 and 0/13. Without a graduate in the additional sample it cannot validate any ordering of winners. The first Top 40 rates by request volume were nearly identical (17.6% and 17.4%).

As a threshold-free check, in pairs of one graduate and one non-graduate, higher expected calls identified the graduate 33% of the time and higher enthusiasm 40%. Better review-week regional unit rank did so 77% of the time among records with field reports. Ties count half. This is descriptive with just two graduates. The station already uses local sales, so rank is not independent evidence of audience appeal. Two records retired on the extension close (5505 week 8 and 5606 week 51). Both count as non-graduations and lack field ranks. Excluding both still gives only 2/47 graduations.

## What the competing records lost

Replaying each meeting with just the new eligibility removed kept all other bids intact. Every extension displaced one distinct record (48 fit and three name auditions). Playlists matched the archived control until the first changed week in each seed, and its seat exchanges matched the replay. Later comparisons use only within-run observations.

| Strength of the winning bid | Displaced | No other reporter that week | No reporter from decision through +4 | Back at original station by +4 | First Top 40 by +4 |
|---|---:|---:|---:|---:|---:|
| Under 50 expected calls | 22 | 3 | 1/21 | 8/21 | 0/21 |
| At least 50 | 29 | 9 | 6/26 | 10/26 | 3/26 |
| Total | 51 | 12 | 7/47 | 18/47 | 3/47 |

The stronger bids accounted for six of the seven prolonged absences. The replay establishes the immediate loss of a place. It cannot tell us whether a displaced record would have earned more weeks or become a hit with that first play. Four exchanges lack a full four-week window.

## A separate check on name auditions

In the six archived 105-week p31D worlds, 1,689 name-based continuations had an observable next meeting. Above or at 1.4% enthusiasm, 130/564 graduated (23.0%), versus 133/1,125 (11.8%) below. The direction held in all six seeds and within four regional sales rank bands (1–50, 51–100, 101–200 and below 200). Expected calls ranked graduates correctly in 52% of pairs, enthusiasm in 65% and better regional unit rank in 71%. These earlier auditions have different selection and release ages. This pattern does not justify applying their threshold to rep visits.

The next useful comparison is a review of how close each supported record was to the ordinary rotation cutoff and whether it was still active when the extension started. Preserve capacity and measure the competing title's other outlets. Avoid giving the programmer access to future retirements or hidden audience ratings.

## Reproduction

With the original p32 and p31D archives in SimLogs, run the missing seeds once. The runner prevents overwriting completed runs.

~~~powershell
./SimTools/RunPromotion30.ps1 -RunTag p32 -Arm live -Weeks 52 -Seeds 5505,5606 -GroupVariance .50 -Visits all -VisitRequests
python SimTools/promotion30_response_strength.py
python -m unittest discover -s SimTools -p 'test_promotion30_response_strength.py'
~~~

The scorer uses p31D-retention.csv from promotion30_retention.py for the separate name comparison. In SimLogs, p32-strength-events.csv contains the 51 seat exchanges with record IDs, artist IDs and available titles. The win_ and lost_ columns track both records. Missing future weeks are censored. In p32-strength-summary.csv each outcome's N column gives the observed denominator. The two signal comparisons describe the same exchanges.
