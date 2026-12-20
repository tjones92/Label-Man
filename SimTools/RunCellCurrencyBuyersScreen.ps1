# Currency re-screen on top of music hours (StationTrackRecordDesign.md, "Per-cell exposure, slice 5").
# Control: followup-cell-music-hours-067-requests-{1001,2002}. Arms: + currency 1,.3,3 by persons; + by buyers.
param(
    [int[]]$Seeds = @(1001, 2002),
    [ValidateSet('persons', 'buyers')][string[]]$Arms = @('persons', 'buyers'),
    [string]$Currency = '1,.3,3',
    [string]$Godot = (Join-Path $PSScriptRoot '../SimLogs/followup-godot/Godot_v4.7-stable_mono_win64_console.exe')
)
$ErrorActionPreference = 'Stop'
$common = @(
    '--observe-artist-recognition', '--fan-attachment-rung-response',
    '--fan-attachment-stranger-familiarity=.90', '--fan-attachment-stranger-half-saturation=.10',
    '--skip-telemetry=artist-fanbase-weekly,release-slate,single-capital-risk,media-demand,audience-ledger-cohorts',
    '--cell-exposure=.067', '--cell-age-split', '--cell-music-hours', "--cell-currency=$Currency"
)
$godotPath = (Resolve-Path -LiteralPath $Godot).Path
$tag = 'followup-cell-mh067-cur' + ($Currency -replace '[^0-9]', '')
foreach ($arm in $Arms) {
    $extra = $common + $(if ($arm -eq 'buyers') { @('--cell-currency-buyers') } else { @() })
    & "$PSScriptRoot/RunFanAttachmentScreen.ps1" -RunTag "$tag-$arm" -Godot $godotPath `
        -Weeks 105 -Seeds $Seeds -Arms requests -GatekeeperAudit -Extra $extra
}
