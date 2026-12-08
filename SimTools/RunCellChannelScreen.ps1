# Cell-exposure channel screen (StationTrackRecordDesign.md, slices 6-7): peer talk, jukeboxes, night pass, TV, on top of music hours
# at L .067, no currency. Control: followup-cell-music-hours-067-requests-{1001,2002}. Arm 'off' reruns the control's
# flags under the new build: its records.csv.gz must match the control byte for byte. Arm 'talklike' is talk with
# --cell-buzz-liking=LIKECAP (buzz entry follows the record's regional response).
param(
    [int[]]$Seeds = @(1001, 2002),
    [ValidateSet('off', 'talk', 'talklike', 'juke', 'night', 'tv')][string[]]$Arms = @('talk', 'juke'),
    [string]$TalkR0 = '.5',
    [string]$LikeCap = '1.5',
    [int]$Weeks = 105,
    [string]$TagSuffix = '',
    [string]$Godot = (Join-Path $PSScriptRoot '../SimLogs/followup-godot/Godot_v4.7-stable_mono_win64_console.exe')
)
$ErrorActionPreference = 'Stop'
$common = @(
    '--observe-artist-recognition', '--fan-attachment-rung-response',
    '--fan-attachment-stranger-familiarity=.90', '--fan-attachment-stranger-half-saturation=.10',
    '--skip-telemetry=artist-fanbase-weekly,release-slate,single-capital-risk,media-demand,audience-ledger-cohorts',
    '--cell-exposure=.067', '--cell-age-split', '--cell-music-hours'
)
$armFlags = @{ off = @(); talk = @("--cell-peer-talk=$TalkR0"); talklike = @("--cell-peer-talk=$TalkR0", "--cell-buzz-liking=$LikeCap"); juke = @('--cell-jukebox'); night = @('--cell-night'); tv = @('--cell-tv') }
$godotPath = (Resolve-Path -LiteralPath $Godot).Path
foreach ($arm in $Arms) {
    $tag = if ($arm -eq 'talk') { 'followup-cell-mh067-talk' + ($TalkR0 -replace '[^0-9]', '') }
        elseif ($arm -eq 'talklike') { 'followup-cell-mh067-talk' + ($TalkR0 -replace '[^0-9]', '') + '-like' + ($LikeCap -replace '[^0-9]', '') }
        else { "followup-cell-mh067-$arm" }
    $tag += $TagSuffix
    & "$PSScriptRoot/RunFanAttachmentScreen.ps1" -RunTag $tag -Godot $godotPath `
        -Weeks $Weeks -Seeds $Seeds -Arms requests -GatekeeperAudit -Extra ($common + $armFlags[$arm])
}
