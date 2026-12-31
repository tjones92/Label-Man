# Decade runtime on seed 2002

**The optimized build completed all 522 weeks in 28 minutes 9 seconds** (`d30-final-2002`). The process took 1,689.42 seconds, including 1,669.0 seconds in the audit loop. This leaves 110.58 seconds of headroom on the test machine. Treat this as one measured run. Machine load and garbage collection can affect repeat times.

The engineering target is a 522-week run in 1,800 seconds including startup and shutdown. The simulation uses the default economy, the live touring switches and the same `--lean-probe` output as `live-touring-decade-2002`. The default profile enables genre market v2 and artist population lifecycle. The runs here use four server GC heaps from `AuditGcEnvironment.ps1`. No weeks, stations, artists or random draws are sampled away.

Across the decade, 40,194 playlist meetings considered 51,946,048 candidates and scored 24,282,266. The run made 309,779 album track attempts and processed 6,162,025 touring act-weeks.

## Reproduce

Build Debug with optimizations enabled, as in the project file. Give each run a new name. The benchmark wrapper adds the seed, profiler, genre market and population flags. Use `-Detailed` to keep it from adding calibration mode.

```powershell
dotnet build 'Label Man.sln' --no-restore
$flags = @(
    '--default-simulation-profile', '--lean-probe', '--musician-work',
    '--rehearsal-room', '--real-tours', '--live-fans', '--support-slots',
    '--work-the-tour', '--hard-road', '--shows-in-town', '--late-sixties',
    '--ai-live-growth', '--ai-line-up-tightness', '--ai-touring',
    '--writer-growth', '--log-band-life-members', '--small-label-finance'
)
./SimTools/RunSimulationBenchmark.ps1 -Run decade-repeat -Seed 2002 -Weeks 522 -Detailed -ExtraArgs $flags
```

## What changed

* Programme searches use masks of catalogue positions and an ordered list of owner-only positions. Each candidate still passes the live rights, cash and placement checks. The release slate indexes outstanding genre briefs and booked suppliers.
* Radio stations reuse the same genre taste and chart guard within a meeting. Listener affinity reuses the daypart mix for each regional table and youth share within a month.
* Title generation caches eligible templates, slot membership and mood weights. Weighted draws still subtract in catalogue order. A nested title request gets its own working state.
* Room scheduling groups pooled players once a week. Release planning, touring and live sales read each artist's records in catalogue order. Transfers, retirements and restores invalidate the groups.
* Record clubs reuse the same label groups for both allocation and artist shares. The fanbase audit sums each region once, preserving segment order for the overall total.

## First-year comparison

The control is the merge of PR 29 (`205c7b6`). The first 52 weeks of `d30-before` and `d30-final-2002` used the same settings. Times in seconds include child phases, so the rows overlap.

| Area | Control | Optimized |
| --- | ---: | ---: |
| Audit loop | 107.58 | 89.21 |
| Competitor week | 36.54 | 25.88 |
| Programme material search | 7.13 | 3.08 |
| Programme pool filter | 1.19 | 0.23 |
| Professional visibility | 0.64 | 0.14 |
| Album track titles | 3.19 | 1.66 |
| Playlists | 17.69 | 14.02 |
| Weekly audit capture | 5.66 | 5.20 |

The work counters agree, including 5,410,713 radio candidates, 2,197,027 scored candidates and 27,474 album track attempts. Allocations fell from 15,070 to 13,735 MB. These are cumulative allocations. Heap size at a single reporting boundary varies with the timing of garbage collection.

## Replay checks

Use identical run lengths and settings. The comparison checks filenames, file contents and every report window, including the last two weeks. It ignores timing, memory use and collection counts.

```powershell
python SimTools/compare_simulation_benchmarks.py SimLogs/BEFORE SimLogs/AFTER --check-work --output SimLogs/comparison.json
```

For the intermediate checkpoint test, run 54 weeks with `--checkpoint-world=<unique-name> --checkpoint-weeks=53` added to the flags.

* `d30-reference` and the first optimization pass, `d30-replay`, matched byte for byte on all 143 non-timing CSV and JSONL files. The separate 52-week pair `d30-before` and `d30-wave2` also matched.
* The week 53 checkpoints differed in the survey error table. `SurveyPanelPersistence.CaptureContinuation` enumerates weak keys, including retired records awaiting collection. The control saved 1,981 entries and the replay saved 1,592. Both had the same 1,383 entries for the 3,577 records in the world. All common values matched. Restore reads only those saved records. The bytes before and after that table matched, including random state.
* The initial optimization pass took 33 minutes 3 seconds (`d30-decade-2002`). A short CPU trace during 1966 helped locate repeated work. The final run used no attached tracer and reproduced all 142 non-timing CSVs and the response audition JSONL byte for byte. Work counters matched across all 11 windows.
* The naming harness passed 20,850 assertions. The headless runner passed musician work (216 checks), scene rooms (83), record clubs (42), genre anchors (25), programme material (31) and the professional writing market suite.

The earlier `live-touring-decade-2002` profile measured 74.70 minutes in the loop on `5cf15a9`, before the merged speedups. Its album chart already differs from `205c7b6` in week one. It provided the workload settings and evidence of late-decade growth.
