# Weekly recognition and group writing on p55

Five 105-week simulations at `34fc446`. The paired controls use the published `p55a45cs15ppd72` settings. Both seeds test the same four changes together. Seed 5707 also tests weekly recognition alone. No separate writer-only runs were made. Results describe these worlds and cannot isolate the three writer components or their interaction with recognition.

## Why the fourth-hit rate moved

The game already credits an act on entry, Top 40, Top 10 and number one through the once-per-record checks in [ArtistManager](../Systems/ArtistManager.cs#L192). [Weekly recognition](../Systems/ArtistRecognitionService.cs#L145) moves the additional credit for chart duration, Top 10 weeks and regional breadth into the run. It tracks cumulative evidence and pays newly earned increments. An earlier increment can influence a new release before the previous single exits. It also starts decaying sooner. There is no fourth-hit term in this calculation.

On 5707 the fourth-hit rate within 26 weeks of the third fell from **33/47 (70.2%)** to **27/45 (60.0%)** with weekly recognition alone. Split the eligible artists by ID and stage name within the seed.

| Acts qualifying by week 79 | p55 | Weekly only |
|---|---:|---:|
| Eligible in both runs | 18/24 | 18/24 |
| Eligible only in the indicated run | 15/23 | 9/21 |
| Issued another single within 26 weeks | 47/47 | 45/45 |
| Had a fresh Hot 100 debut within 26 weeks | 47/47 | 43/45 |

Among the 24 shared acts, 15 converted in both, three in neither and three switched each way. Their follow-up singles increased from 49 to 56. Mean delay to the first fell from 7.71 to 6.96 weeks. Average campaign impact rounded to 0.457 in both, and effective recognition rose from 0.468 to 0.477. These means weight each artist equally.

The six-hit gap comes entirely from the different sets of qualifiers. Acts exclusive to the weekly sample had lower average follow-up recognition (0.358 vs 0.399) and starting awareness (0.252 vs 0.303), despite slightly higher campaign impact (0.416 vs 0.399). The runs produced different records and competitors. Matching on who reached three hits selects on an outcome of the simulation, so this is descriptive evidence. It cannot establish what would have happened to the identical fourth record under different timing.

**Design decision.** Keep live recognition in the artist design. Let a label see what a record has earned as of the decision week. Separate an observed milestone from estimates of lasting demand. Do not compensate for this sample with a fourth-hit bonus or backdate a chart outcome to a session already completed.

## Combined results

The combined arm adds `--weekly-chart-recognition`, `--group-writer-realism`, `--group-writer-craft` and `--group-writer-roll`. No roster weights or decay rates were changed.

| Seed and arm | Top 40 titles | Acts with ≥2 / 3 / 4 / 5 / 6 hits | Fourth within 26 weeks | Follow-up Top 40 | Median units | Pretax | Inventory write-offs |
|---|---:|---|---:|---:|---:|---:|---:|
| 5707 p55 | 593 | 121 / 64 / 43 / 31 / 22 | 33/47 | 41/130 | 45,981 | $166.79M | $3.86M |
| 5707 weekly | 584 | 115 / 61 / 40 / 24 / 16 | 27/45 | 20/108 | 32,736 | $167.64M | $3.90M |
| 5707 combined | 605 | 117 / 69 / 44 / 28 / 21 | 32/55 | 55/137 | 60,644 | $158.18M | $3.95M |
| 5101 p55 | 598 | 120 / 69 / 34 / 19 / 15 | 22/48 | 32/126 | 40,536 | $159.79M | $3.80M |
| 5101 combined | 594 | 121 / 55 / 40 / 27 / 16 | 29/45 | 36/120 | 46,524 | $157.99M | $4.08M |

- **Two different denominators.** Fourth-hit conversion follows acts whose third record first reached Top 40 in weeks 2–79. Any fourth record reaching it in the next 26 weeks counts, including one already released. Follow-up conversion and median cleared units follow singles issued in weeks 53–79 with two or three earlier Top 40s, over the first 26 weeks from launch. Career counts include the opening chart. Thus an act can earn a fourth hit without issuing a new single after the third.
- **Fewer grounds for a fourth-hit concern than the weekly-only comparison suggests.** The paired total moved from 55/95 (57.9%) to 61/100 (61.0%). The signs differed by seed. Even the common qualifying acts moved in opposite directions (12/13 to 9/13 on 5707 and 3/9 to 8/9 on 5101). The follow-up release rate of reaching Top 40 rose in both seeds, from 73/256 (28.5%) to 91/257 (35.4%) pooled.
- **Industry trade-off.** Major share of Top 40 titles was 20.9% vs 20.6% using initial label tier, with three missing tier mappings in each pooled arm. Average industry pretax earnings fell $5.21M per world (3.2%), with a loss on each seed. Average inventory write-offs rose $0.18M. Those write-offs alone cannot explain the earnings gap.

## Who supplies the next song?

| Vocal-group measure | 5707 p55 | 5707 weekly | 5707 combined | 5101 p55 | 5101 combined |
|---|---:|---:|---:|---:|---:|
| Self-written singles | 372/1,286 | 374/1,257 | 150/1,158 | 357/1,228 | 170/1,103 |
| Mean self-written composition hook | .810 | .810 | .714 | .815 | .720 |
| Mean professional composition hook | .780 | .793 | .756 | .769 | .731 |
| Mean routine material assessment | .693 | .689 | .606 | .682 | .601 |
| Reviews held for stronger material | 1,792/3,977 | 1,684/3,945 | 771/2,954 | 1,614/3,807 | 956/3,063 |
| Singles reaching Top 40 | 79/1,286 | 75/1,257 | 58/1,158 | 78/1,228 | 36/1,103 |

The writer changes tie craft to the actual people writing and remove the automatic advantage of choosing the most creative member. In the combined runs, vocal groups drew less on their own material (29.0% to 14.2%) and more on professional songs (24.5% to 31.5%). Their Top 40 conversion fell from 6.2% to 4.2%. The lower routine assessment and fewer holds (43.8% to 28.7%) suggest that weaker in-house writing may also make labels accept weaker outside pitches. Check that decision directly before treating the size of the reduction as a historical target.

Using the youth-group definition from [the writing audit](audit_artist_songwriting.py), youth groups supplied 80/416 (19.2%) of launched Top 10 records in control and 59/423 (13.9%) with the bundle. The [1960–61 reference](WriterSongStockDirective.md#L845) is 17.1%. Repeat Top 10 acts among these groups barely changed proportionally (19/55 vs 13/37). A smaller presence on the chart does not by itself solve the repeat-hit question.

**Recommendation.** Retain the combined arm as a comparison for artist development. Keep weekly timing as a design requirement. Before adopting the writer settings as defaults, inspect the minimum acceptable quality of outside songs for a strong interpreter with a weak writing bench. A singer's ability to sell a song and the quality of the best song in the drawer are different facts. Keep agency with the label and the performer when a strong pitch is worth waiting for.

## Scope and reproduction

Vocal-group material and conversion use launches through week 79 and a 26-week chart window. Reviews count decisions across the run, including repeated reviews of a project. The broader youth-group share uses all issued singles observed through week 105. Type assignments use opening facts, population events and lineup credits. Untyped acts are excluded from group counts (198–278 untyped releases per world, zero to three Top 10s). All five runs completed with empty error logs, complete Hot 100 positions and zero reported settlement or inventory discrepancies in 735 region-weeks each. The 5707 control reproduced the archived records, launch quality, song material, monthly accounts and clock files byte for byte after decompression.

Use a fresh tag for a rerun. The first two commands reproduce the five worlds in batches of at most two. The scorer writes both world results and artist-level follow-up details.

```powershell
./SimTools/RunActExperiments.ps1 -Tag repeat55 -Experiments control,combined
./SimTools/RunActExperiments.ps1 -Tag repeat55 -Experiments weekly -Seeds 5707
$runs = (./SimTools/RunActExperiments.ps1 -ArgumentsOnly -Tag repeat55 -Experiments control,combined).Name + 'repeat55-weekly-live-requests-5707'
python SimTools/score_act_experiments.py @runs --output SimLogs/repeat55-results.csv
```
