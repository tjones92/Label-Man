# Preview the matched screen by default. Pass -Run to launch it.
param(
    [string]$RunTag = 'followup-recognition-familiarity-v1',
    [int[]]$Seeds = @(1001, 2002),
    [ValidateSet('control', 'weekly', 'slope', 'weekly-slope', 'cumulative', 'weekly-slope-covers')]
    [string[]]$Arms = @('control', 'weekly', 'slope', 'weekly-slope'),
    [ValidateRange(0.0001, 2.5)][double]$StrangerSlope = 1.125,
    [string]$Godot = (Join-Path $PSScriptRoot '../SimLogs/followup-godot/Godot_v4.7-stable_mono_win64_console.exe'),
    [switch]$Run
)

$ErrorActionPreference = 'Stop'
$weeks = 105
$slope = $StrangerSlope.ToString([System.Globalization.CultureInfo]::InvariantCulture)
$common = @(
    '--observe-artist-recognition', '--fan-attachment-rung-response',
    '--fan-attachment-stranger-familiarity=.90', '--fan-attachment-stranger-half-saturation=.10',
    '--skip-telemetry=artist-fanbase-weekly,release-slate,single-capital-risk,media-demand,audience-ledger-cohorts'
)
# The default profile already enables launch recognition. Weekly arms change when chart credit is paid.
$weeklyFlag = '--weekly-chart-recognition'
$slopeFlag = "--fan-attachment-stranger-slope=$slope"
$armFlags = @{
    control = @()
    weekly = @($weeklyFlag)
    slope = @($slopeFlag)
    'weekly-slope' = @($weeklyFlag, $slopeFlag)
    cumulative = @(
        $weeklyFlag, $slopeFlag,
        '--fan-attachment-peak-week', '--fan-attachment-regional-organic-clock',
        '--fame-clean-listener-requests', '--long-cover-memory', '--recent-cover-novelty'
    )
    'weekly-slope-covers' = @($weeklyFlag, $slopeFlag, '--long-cover-memory', '--recent-cover-novelty')
}

$runNames = foreach ($arm in $Arms) {
    foreach ($seed in $Seeds) { "$RunTag-$arm-requests-$seed" }
}
if (!$Run) {
    foreach ($arm in $Arms) {
        [pscustomobject]@{
            Arm = $arm
            RunTag = "$RunTag-$arm"
            Weeks = $weeks
            Seeds = $Seeds -join ', '
            ExtraFlags = ($common + $armFlags[$arm]) -join ' '
        }
    }
    return
}

$godotPath = (Resolve-Path -LiteralPath $Godot).Path
foreach ($arm in $Arms) {
    & "$PSScriptRoot/RunFanAttachmentScreen.ps1" -RunTag "$RunTag-$arm" -Godot $godotPath `
        -Weeks $weeks -Seeds $Seeds -Arms requests -GatekeeperAudit -Extra ($common + $armFlags[$arm])
}
Write-Host ('Score from the repository root with: python SimTools/score_followup_airplay_live.py ' +
    ($runNames -join ' ') + " --output-prefix SimLogs/$RunTag")
