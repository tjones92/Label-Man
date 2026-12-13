param([int[]]$Seeds = @(1001,2002,3003,4004), [ValidateRange(1,4)][int]$BatchSize = 2,
    [ValidateSet('sustain','calls','both','known','audit','rush','wave','circle','repeat','confirm')]
    [string[]]$Arms = @('sustain','calls','both','known'))
$ErrorActionPreference = 'Stop'
$logs = Join-Path $PSScriptRoot '../SimLogs'
foreach ($arm in $Arms) {
    $suffix = switch ($arm) { 'sustain' { 'sustain-fixed' } 'calls' { 'calls-retry' } default { $arm } }
    $pending = @()
    foreach ($seed in $Seeds) {
        $run = "followup-cell-mh067-demo-relationships-groups-enthusiasm-cutoff-v0.25-affinity-$suffix-requests-$seed"
        $log = Join-Path $logs "$run.log"
        if (!(Test-Path -LiteralPath $log)) { $pending += $seed; continue }
        if (!(Select-String -LiteralPath $log -SimpleMatch "CHART_AUDIT_COMPLETE run=$run weeks=105" -Quiet) -or
            (Get-Item -LiteralPath (Join-Path $logs "$run-errors.log")).Length) {
            throw "Check existing incomplete or failed run $run before resuming."
        }
    }
    for ($i = 0; $i -lt $pending.Count; $i += $BatchSize) {
        $batch = $pending[$i..([Math]::Min($pending.Count, $i + $BatchSize) - 1)]
        & "$PSScriptRoot/RunCellChannelScreen.ps1" -Arms demo -Seeds $batch -Weeks 105 -Relationships -GroupDraws `
            -GroupVariance .25 -Enthusiasm -RequestCutoff -ActAffinity -Fandom $arm
    }
}
