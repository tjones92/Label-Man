# Follow-up airplay replay results

Weekly chart recognition is opt-in with `--weekly-chart-recognition` when artist recognition is observing. It accrues completed Top 10 weeks separately from the chart momentum counter, counts each breakout region once, and keeps the raw credit already paid on the recording. An older save can recover its surviving chart and regional observations. The exit latch identifies records that already received the legacy award. The exact history of previously lost Top 10 weeks and past regional breakouts is unavailable in those saves.

Station memory is opt-in with `--fame-station-memory=half-life-weeks,half-strength-spins` alongside F4 name trials. One High week supplies 1 spin unit, Mid supplies 0.5, and Light supplies 0.2. The half-strength parameter is the amount of decayed play that closes half of the unfamiliar share. Completed rotations remain in station save state, and the title under audition is excluded. Both experiments preserve the default control. The archive comparisons held F3 and the recorded same-song bid multipliers fixed.

## Recognition before launch

| Option A seed | Follow-up launches | Launches during the third hit’s first run | Mean upper bound from the third hit’s observed chart evidence |
| --- | ---: | ---: | ---: |
| 1001 | 52 | 20 | 2.06 percentage points of public recognition |
| 2002 | 52 | 19 | 2.03 percentage points of public recognition |

The launch CSV gives a row for all 52 follow-ups per seed. It compares the focal hit’s legacy raw payment, which is zero before exit, with weekly raw credit using chart weeks through the week before launch. Concurrent breakout counts give a range for the number of distinct regions in those weeks. The stock ceiling assumes the deposits encounter the observed remaining recognition headroom and ignores intervening attenuation. It covers the focal hit’s observed chart weeks only.

The archives lack chart-exit settlement inputs, a complete timeline of other recognition changes, and the launch-time regional audience cells needed to reproduce the F4 probability after a public recognition change. The stock ceiling cannot substitute for that probability. The four-way seat replay supports corrected regional probabilities when supplied. This archive run compares the F4 control with station memory alone.

## Station first plays

The original 546 request-selected meetings for seed 1001 reproduced every seat, source, trial start, and rejection. The replay repriced positive historical name bids on the current F4 rule before applying the station-memory alternatives.

| Seed | Half-life | Half-strength | Priced seats gained / lost | Added titles with observed response | Newly recognized zero bids | Maximum additional unpriced seats |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1001 | 4 weeks | 3 spins | 0 / 0 | 0 / 0 | 801 | 398 |
| 1001 | 16 weeks | 3 spins | 1 / 1 | 0 / 1 | 1,966 | 520 |
| 1001 | 16 weeks | 1 spin | 3 / 3 | 1 / 3 | 3,771 | 554 |
| 2002 | | | Meeting capture unavailable | | | |

Each priced gain was a first observed play at its station. The 16-week, 3-spin setting added `gen_10495` in place of `gen_10602` at `rockies-stn-00` in week 62. The 16-week, 1-spin setting also added `gen_4270` in place of `gen_4219` at `deepsouth-stn-09` in week 23 and `gen_10150` in place of `gen_9335` at `southwest-stn-06` in week 61. The archive shows regional listener-panel evidence for `gen_10150`, and the station retained it in week 62. The other added records lack observed response for the counterfactual spin. The three added titles came from acts with one, one, and two earlier observed Top 40s, respectively, in the order listed.

The unpriced seat ceilings assign hypothetical bids ahead of priced contenders. The archive lacks the input multipliers and some eligibility details needed to resolve those contests. The selected meetings and the missing bids leave the full-market changes, competing-version mix, retention rate and career outcomes unverified. No memory parameters were adopted as defaults.

## Top 10 conversion

The trace follows each observed first Top 40 entrant through its first peak and gives weekly cleared sales, available stock, regional observation coverage, panel share, radio heat and the same week’s #10 cutoff. Matching used the same release age and covered-region count, ranks within two places, and entry dates within 13 weeks. Each control was used once per comparison.

| Seed | Prior observed Top 40s | Matched entrants | Top 10 among matched entrants | Top 10 among zero-prior matches |
| --- | ---: | ---: | ---: | ---: |
| 1001 | 1 | 35 of 105 | 14 | 17 |
| 1001 | 2–3 | 23 of 58 | 5 | 8 |
| 2002 | 1 | 31 of 93 | 10 | 15 |
| 2002 | 2–3 | 13 of 49 | 4 | 6 |

The matched subsets do not show the unadjusted conversion advantage and omit most entrants in each group. The timing trace provides inputs for investigating specific moves. It has not isolated a duplicated sales or radio contribution.

## Reproduce from the existing archives

```powershell
foreach ($seed in 1001,2002) {
    python SimTools/followup_chart_replay.py "SimLogs/f3-stranger-familiarity-v1-attachment-$seed" "SimLogs/followup-airplay-$seed"
}
$run = 'SimLogs/f3-f4-audit-fixes-v2-requests-1001'
dotnet run --project SimTools/PlaylistMeetingTests -- "$run-station-decisions.jsonl.gz" --followup-airplay $run 1001 "SimLogs/followup-airplay-station-screen-1001.jsonl"
```

An optional final argument accepts a gzip CSV of corrected launch probabilities with `recordId,region,knowsShare` columns. Supply the control share for unchanged rows so they remain distinguishable from missing observations.

## Full meeting capture

`--followup-airplay-capture` records every station meeting, both audition bids for records within the name-trial window, the ordered public recognition deposits and retention factors, and the regional launch cells that determine the programmer’s chance of recognizing the act. The captured bids include the same-song discount and preserve the launch and format eligibility of the actual meeting. The recorder follows the exit-time control. It records weekly credit as a parallel calculation and leaves the captured world’s purchases and playlists on the control.

The exact replay validates the control’s recognition stock, regional probability, audition prices, seats, sources, trial starts, and rejections before comparing policies. The weekly branch starts from the recognition already present when the capture opens, so opening careers are inherited from the control. The replay uses actual preceding rotations for each station, with half-lives of 4 and 16 weeks and half-strength doses of 1 and 3 spin units. It lists each changed seat, the competing priced bids, previously observed station coverage, and the additional seats that station memory changes after weekly recognition has been applied.

### Results for 105 weeks per seed

The control reproduced all 16,170 meetings and 1,054,954 paired audition bids. The captures supplied every preceding station meeting and the credited act for every rotation. Each cell below counts first plays gained and lost versus the exit-time F4 control, where a first play is the first observed spin of a recording at that station.

| Policy | Seed 1001 gained / lost | Seed 2002 gained / lost |
| --- | ---: | ---: |
| Weekly recognition | 83 / 43 | 43 / 32 |
| Station memory, 4 weeks and 3 spins | 819 / 453 | 785 / 466 |
| Both, 4 weeks and 3 spins | 876 / 489 | 816 / 482 |
| Station memory, 16 weeks and 3 spins | 1,545 / 875 | 1,452 / 892 |
| Both, 16 weeks and 3 spins | 1,572 / 889 | 1,458 / 893 |
| Station memory, 16 weeks and 1 spin | 2,138 / 1,205 | 1,917 / 1,189 |
| Both, 16 weeks and 1 spin | 2,145 / 1,208 | 1,920 / 1,191 |

With the 4-week setting on top of weekly recognition, station memory gained 807 seats and removed 523 in seed 1001, and gained 781 and removed 520 in seed 2002. Those removals include repeat spins. They are paired comparisons with weekly recognition alone and include 72 and 49 seat changes, respectively, that neither policy made independently.

Against F4, the combined 4-week setting awarded first plays to 365 unique titles at 58 stations in seed 1001 and 344 titles at 62 stations in seed 2002. Acts with earlier observed Top 40 hits accounted for 707 and 701 gains. Acts with zero earlier observed hits accounted for 169 and 115. Existing same-song discounts applied to 66 and 47 gains. The median added recording had aired at zero other panel stations before the meeting, and 51 and 41 gains went to recordings already played by at least ten stations.

| Seed | Launches measured | Recognition higher / unchanged / lower | Mean change |
| --- | ---: | ---: | ---: |
| 1001 | 8,818 | 1,215 / 6,662 / 941 | +0.162 percentage points |
| 2002 | 8,960 | 1,260 / 6,768 / 932 | +0.167 percentage points |

Changes within 0.00001 percentage points count as unchanged. The weekly rule gives active records earlier deposits and replaces the old exit payment, so the realized launch stock can move in either direction.

The F4 control retained 338 of 999 first plays with measured next-week request response in seed 1001, and 350 of 1,061 in seed 2002. Under the combined 4-week setting, 244 displaced first plays in seed 1001 and 233 in seed 2002 had measured response. Of these, 70 and 75 were retained in the control. Every newly added spin lacks a factual listener-response observation. That gap leaves the retention benefit and subsequent chart effects unknown. Both features remain opt-in. The 4-week, 3-spin setting provides a smaller intervention for a future live comparison.

### Reproduce the full capture

```powershell
$optionA = @(
    '--followup-airplay-capture', '--observe-artist-recognition',
    '--fan-attachment-rung-response',
    '--fan-attachment-stranger-familiarity=.90',
    '--fan-attachment-stranger-half-saturation=.10'
)
./SimTools/RunFanAttachmentScreen.ps1 -RunTag followup-airplay-capture-v1 -Weeks 105 -Seeds 1001,2002 -Arms requests -Extra $optionA
foreach ($seed in 1001,2002) {
    $run = "SimLogs/followup-airplay-capture-v1-requests-$seed"
    dotnet run --project SimTools/PlaylistMeetingTests -- "$run-station-decisions.jsonl.gz" --followup-airplay-exact $run $seed "$run-four-way-replay.jsonl"
}
```

## Live experiment

The live experiment runs F4 control, weekly recognition, 4-week station memory with a half-strength dose of 3 spins, and both together for 105 weeks on seeds 1001 and 2002. It uses the same F3 Option A parameters, .8 same-song discount, and listener-request settings as the full capture. In these runs, changed airplay can influence actual sales, listener requests, later playlists, and charts. The live controls reproduced the chart history, station seats, request evidence, and single releases from the corresponding instrumented captures byte for byte after decompression.

The scorer follows releases from weeks 53–79 for their first 26 weeks. It groups each release by the act’s earlier observed Top 40s in its own run. Early first plays are first station spins at release age one or two. Next-week retention comes from the following station playlist, and request evidence is available for name trials. Chart rates and cleared sales use the same 26-week window in each arm. The live comparison uses release cohorts because the policy can change which singles are issued.

### Live outcomes

All eight runs completed 105 weeks. Requests were observed at the following meeting for every name trial in the table. The final week is excluded from the retention counts.

| Policy | All early station first plays | All early first plays retained | Name trials | Name trials with enough requests | Name trials retained |
| --- | ---: | ---: | ---: | ---: | ---: |
| F4 control | 37,978 | 27,849 | 2,060 | 642 | 688 (33.4%) |
| Weekly recognition | 37,321 | 27,187 | 2,149 | 576 | 613 (28.5%) |
| Station memory | 38,038 | 27,161 | 2,893 | 676 | 775 (26.8%) |
| Both | 38,260 | 27,351 | 3,117 | 750 | 833 (26.7%) |

The combined policy generated 1,057 additional name trials and 145 additional retained name trials across the two worlds. The total of retained first plays across all seat sources fell by 498. Among releases by acts with two or three earlier observed Top 40s, the combined policy increased retained name trials from 77 to 98 and request-supported name trials from 75 to 93.

| Policy | Hot 100, two or three prior Top 40s | Top 40 | Top 10 | Fourth Top 40 within 26 weeks of third |
| --- | ---: | ---: | ---: | ---: |
| F4 control | 144 / 189 (76.2%) | 36 / 189 (19.0%) | 19 / 189 (10.1%) | 21 / 51 |
| Weekly recognition | 156 / 198 (78.8%) | 42 / 198 (21.2%) | 21 / 198 (10.6%) | 14 / 41 |
| Station memory | 118 / 174 (67.8%) | 29 / 174 (16.7%) | 16 / 174 (9.2%) | 13 / 36 |
| Both | 138 / 195 (70.8%) | 29 / 195 (14.9%) | 16 / 195 (8.2%) | 11 / 42 |

| Seed | F4 control Top 40 / median sales | Weekly recognition | Station memory | Both |
| --- | ---: | ---: | ---: | ---: |
| 1001 | 18 / 86 · 12,791 | 25 / 101 · 16,156 | 15 / 95 · 13,338 | 17 / 105 · 10,389 |
| 2002 | 18 / 103 · 11,629 | 17 / 97 · 14,812 | 14 / 79 · 11,869 | 12 / 90 · 12,045 |

Sales are median cleared units over the first 26 weeks. Weekly recognition increased the median in both seeds. The combined policy lowered the Top 40 rate in both seeds, and the median sales moved in opposite directions. The 52-week composition-repeat measure registered repeat Hot 100 charting for 40 of 444 eligible songs in the control, 46 of 427 with weekly recognition, 41 of 427 with station memory, and 48 of 435 with both. Both features remain opt-in. Weekly recognition alone warrants further testing given the higher median sales, modest pooled Top 40 improvement, and fewer acts reaching a fourth hit.

### Reproduce the live experiment

```powershell
$godot = (Resolve-Path 'SimLogs/followup-godot/Godot_v4.7-stable_mono_win64_console.exe').Path
$common = @(
    '--observe-artist-recognition', '--fan-attachment-rung-response',
    '--fan-attachment-stranger-familiarity=.90',
    '--fan-attachment-stranger-half-saturation=.10'
)
$arms = [ordered]@{
    control = @()
    weekly = @('--weekly-chart-recognition')
    station = @('--fame-station-memory=4,3')
    both = @('--weekly-chart-recognition', '--fame-station-memory=4,3')
}
$runs = foreach ($arm in $arms.Keys) {
    ./SimTools/RunFanAttachmentScreen.ps1 -RunTag "followup-airplay-live-v1-$arm" -Weeks 105 -Seeds 1001,2002 -Arms requests -GatekeeperAudit -Godot $godot -Extra ($common + $arms[$arm]) | Out-Host
    foreach ($seed in 1001,2002) { "followup-airplay-live-v1-$arm-requests-$seed" }
}
python SimTools/score_followup_airplay_live.py @runs --output-prefix SimLogs/followup-airplay-live-v1
```
