# Blockbuster soundtracks: how long they last and when they arrive

Code: `Systems/SoundtrackBlockbusters.cs`. **On by default since 2026-12-24** (the Screen 2
candidate); `--soundtrack-blockbuster-pace=0.3` joined it on 2026-12-25, before any long run. Controls are in `SimulationArguments.cs`. Checks: `--gamey-audit-switches-check` on
`SimTools/SaveLoadRoundTripRunner.tscn` (run it without the game profile).

Author's requirement (2026-12-24): soundtracks generated in the game must be able to have a *Sound of Music*-like impact.

## Billboard (weekly charts, 17 Aug 1963 on)

*The Sound of Music* film album: 198 chart weeks to the end of 1968, 109 in the top 10, 2 at No. 1. *Doctor Zhivago* 146 / 71 / 1.
*Mary Poppins* 114 / 48 / 14. Soundtrack and cast share of top-50 places: 7% (late 1964), 13%, 7%, 10% (1965-67).
Author's earlier figures: *West Side Story* 54 weeks at No. 1.

## What was wrong

1. Rack demand had no time decay, and `--soundtrack-hit-tail` renews the audience about as fast as it is spent. Seed 2002's
   opening soundtrack sold 24-32k a week on racks for 3.5 years while stores fell from 21k to 2.5k: 98 of 182 weeks at No. 1.
2. A 3.5% chance per soundtrack spent the cap of three by the end of 1961 in all five runs checked.
3. Of 13 charted blockbusters, the 7 with appeal of 0.83 or less, or stalled below the top 20, peaked at #22-38.
4. The renewal starts only at a top-20 peak, so a blockbuster that stalls at #22 never recovers.
5. Opening soundtracks started with half of one store audience sold and no rack sales, whatever their age, while their renewal
   counts every week since release. A three-year-old LP sold like a new one.

## Screen 1: fade + appeal 0.86 (182 weeks)

| | default 1001 / 2002 | fade 1001 / 2002 |
|---|---:|---:|
| Weeks at No. 1, longest-reigning soundtrack | 40 / 63 | 41 / 45 |
| Soundtracks' share of top-10 places, 1962 | 47 / 32% | 29 / 21% |

Two of six blockbusters still stalled at #22 and #27 (cause 4).

## Rejected: 16 opening evergreen act LPs with renewal

`--opening-evergreen-lps=16 --rack-proven-catalogue=50:5 --lp-hit-life-renewal=0.015 --lp-hit-life-renewal-peak=5` (seed 2002):
act LPs 40+ weeks took 36% of top-50 places (target 7-12%), the pre-1960 ones only about 2%.

## Screen 2: candidate (182 weeks; seeds 1001 / 2002)

    --rack-soundtrack-fade --soundtrack-blockbuster-appeal=0.86 --soundtrack-blockbuster-renews
    --opening-soundtrack-spent=0.2 --rack-proven-catalogue=50:1

| | old default | candidate | same, no proven rack slots | Billboard |
|---|---:|---:|---:|---:|
| Weeks at No. 1, longest soundtrack | 40 / 63 | 27 / 28 | 20 / 20 | 54 (West Side Story) |
| Act LPs 40+ weeks, % of top 50, weeks 131-182 | 1.7 / 2.3 | 5.7 / 8.7 | 0.9 / 1.6 | 7-12 (1964-67) |
| Median top-50 weeks, No. 1 act LPs | 46 / 40 | 36 / 46 | 32 / 35 | 45 |
| Median top-50 weeks, No. 2-5 act LPs | 27 / 30 | 26 / 27 | 28 / 27 | 28 |
| 1960 act LPs selling 1M+ in their first year | 5 / 5 | 2 / 2 | 4 / 3 | - |
| Soundtracks, % of top-50 places in 1960 | 14 / 18 | 5 / 9 | 5 / 8 | about 16 (year-end) |
| Soundtracks, % of top-50 places in 1962 | 22 / 19 | 12 / 18 | 7 / 13 | about 22 (year-end) |
| LPs sold 1961, M | 61.9 / 61.2 | 63.6 / 62.5 | 63.4 / 61.5 | - |

All 11 blockbusters in these four runs charted; 10 reached the top 2, the other (#6) was 15 weeks old at the end. Four old
enough have 101-118 weeks in the top 10.

Rejected: `--opening-soundtrack-spent=0.4` (soundtracks 4-7% of 1960 places); `--rack-proven-catalogue=50:5` (act LPs 40+ weeks
17-23%, No. 2-5 LPs 35-41 weeks).

Open: too few soundtracks in 1960; act LPs from before 1960 are missing; nothing run past mid-1963. The cap of three a decade is
still spent early (by early 1962 in the seed 2002 runs), so a 1965 blockbuster needs `--soundtrack-blockbuster-pace`, not run yet.

## 2026-12-31: opening share 0.05 and a faster blockbuster fade (on by default)

    --opening-soundtrack-spent=0.05 --soundtrack-blockbuster-fade=0.9955

Control: `--opening-soundtrack-spent=0.2 --soundtrack-blockbuster-fade=0`.

**Opening share.** 12 weeks of 1960, seeds 1001 / 3003, soundtracks' share of LP chart places: 9 / 7% at 0.2, 12 / 12% at 0.1,
14 / 18% at 0.05 (Billboard about 16).

**Fade.** Every blockbuster draws a box office of 0.82 or more, so the old 0.994-0.9975 range always gave a half-life of four to five
years. The audience also renews faster than it is spent and the rack pool grows about 78% from 1960 to 1963, so rack sales never fell.

| 182 weeks, opening share 0.05 | 1001, old fade | 1001, 0.9955 | 3003, old fade |
|---|---:|---:|---:|
| Opening blockbuster, weeks in the top 10 (Sound of Music 109) | 178 | 109 | 180 |
| Its weeks at No. 1 | 23 | 19 | 35 |
| Soundtracks, % of LP chart places, 1960 / 1962 | 14 / 11 | 14 / 17 | 17 / 12 |
| LPs sold, M | 211.7 | 214.5 | - |

Open: seed 3003 has not been run with the faster fade (a static estimate gave 97 weeks in the top 10 and none at No. 1). Whether a
blockbuster released during the game can still match The Sound of Music is not checked. Runs: `mrgos05L-*`, `mrgbf9955L-1001`.
