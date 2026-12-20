param(
    [string]$RunTag = 'f3-attachment-v3',
    [int]$Weeks = 105,
    [int[]]$Seeds = @(1001, 2002),
    [ValidateSet('clock-off', 'attachment', 'gatekeepers', 'retire', 'radio', 'orders', 'requests')][string[]]$Arms = @('clock-off', 'attachment'),
    [string]$Godot = 'C:/Users/grohl/Downloads/Godot_v4.7-stable_mono_win64/Godot_v4.7-stable_mono_win64/Godot_v4.7-stable_mono_win64_console.exe',
    [ValidateRange(0.0, 1.0)][double]$DieHardShare = 0.20,
    [switch]$GatekeeperAudit,
    [switch]$RequestStationDecisions,
    [switch]$FollowupBalance,
    [string[]]$Extra = @(),
    [switch]$ArgumentsOnly
)
$ErrorActionPreference = 'Stop'
$screenRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$screenFlags = @('--headless', '--path', '.', 'SimTools/ChartAuditRunner.tscn', '--', "--weeks=$Weeks",
    '--enable-genre-market-v2', '--enable-artist-population-lifecycle', '--stature-fanbase-v1-profile',
    '--act-decides', '--solo-gate-headliner', '--spotlight-tenure-exempt', '--opening-leaving-clause',
    '--fame-claims', '--named-appeal', '--station-same-song-penalty=.8', '--single-fit-no-chart-clock',
    '--lean-probe', '--chart-history', '--fan-attachment-screen', '--gzip-telemetry')
if ($GatekeeperAudit) { $screenFlags += '--fame-gatekeeper-audit' }
if ($RequestStationDecisions) { $screenFlags += '--station-decisions=requests' }
if (!$ArgumentsOnly) {
    $env:LABELMAN_WORKSTATION_GC = '1'
    $env:DOTNET_gcServer = '0'
    $env:DOTNET_ROOT = 'C:/Program Files/dotnet'
    $env:DOTNET_ROOT_X64 = $env:DOTNET_ROOT
}
$screenOriginalAppData = $env:APPDATA
$screenDieHardShare = $DieHardShare.ToString([System.Globalization.CultureInfo]::InvariantCulture)
$screenRuns = try {
    foreach ($seed in $Seeds) {
        foreach ($arm in $Arms) {
            $name = "$RunTag-$arm-$seed"
            $log = Join-Path $screenRoot "SimLogs/$name.log"
            $armFlags = if ($arm -ne 'clock-off') { '--fan-attachment', "--fan-attachment-die-hard-share=$screenDieHardShare" }
            if ($FollowupBalance -and $arm -ne 'clock-off') {
                $armFlags += '--fan-attachment-rung-response', '--followup-balance'
            }
            if ($arm -eq 'gatekeepers') { $armFlags += '--fame-gatekeepers' }
            if ($arm -in @('retire', 'radio', 'orders')) { $armFlags += "--fame-gatekeepers=$arm" }
            if ($arm -eq 'requests') { $armFlags += '--fame-gatekeepers=radio', '--fame-listener-requests' }
            $launchArguments = $screenFlags + "--run=$name" + "--seed=$seed" + @($armFlags | Where-Object { $_ }) + $Extra
            if ($ArgumentsOnly) {
                [pscustomobject]@{ Name = $name; Arguments = $launchArguments }
                continue
            }
            if (Test-Path -LiteralPath $log) { throw "Run already exists. Choose another RunTag for $name." }
            $env:APPDATA = Join-Path $screenRoot "tmp/$name-userdata"
            New-Item -ItemType Directory -Force -Path $env:APPDATA | Out-Null
            $process = Start-Process -FilePath $Godot -ArgumentList $launchArguments `
                -WorkingDirectory $screenRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput $log `
                -RedirectStandardError (Join-Path $screenRoot "SimLogs/$name-errors.log")
            $null = $process.Handle
            Write-Host "Started $name (PID $($process.Id))"
            @{ Process = $process; Name = $name; Log = $log }
        }
    }
} finally {
    if (!$ArgumentsOnly) { $env:APPDATA = $screenOriginalAppData }
}
if ($ArgumentsOnly) { return $screenRuns }
foreach ($run in $screenRuns) {
    $run.Process.WaitForExit()
    if ($run.Process.ExitCode -ne 0 -or !(Select-String -LiteralPath $run.Log -SimpleMatch "CHART_AUDIT_COMPLETE run=$($run.Name) weeks=$Weeks" -Quiet)) {
        throw "$($run.Name) did not complete. Check its console and error logs."
    }
    Write-Host "Completed $($run.Name)"
}
