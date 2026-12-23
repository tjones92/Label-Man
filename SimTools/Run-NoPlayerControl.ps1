# Staffing directive, required check 7 (first half): a world with no player label must come out the same as it did before
# the office work. Runs the headless audit on a baseline commit and on the current folder, same seed and flags, and
# compares every file they write. Byte-identical output over the run means the same random draws in the same order: one
# extra draw anywhere would change everything after it.
#
#   .\SimTools\Run-NoPlayerControl.ps1                  # baseline: cab2026, office steps A and B
#   .\SimTools\Run-NoPlayerControl.ps1 -Weeks 104
#
# cab2026 covers steps C to E and the royalty work. Steps A and B were committed together with a rework of the opening
# charts, so a comparison against the commit before them (a7248e8) differs for that reason and proves nothing either way.
param(
	[string]$Baseline = "cab2026",
	[int]$Weeks = 52,
	[int]$Seed = 1001,
	[string]$Godot = "C:\Users\grohl\Downloads\Godot_v4.7-stable_mono_win64\Godot_v4.7-stable_mono_win64\Godot_v4.7-stable_mono_win64_console.exe",
	# A short path: the project's deepest files run past Windows' limit under a long one.
	[string]$Work = (Join-Path $env:TEMP "lm-noplayer"),
	# Keep the baseline copy afterwards, to run again without rebuilding it.
	[switch]$Keep
)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$tree = Join-Path $Work $Baseline
$run = "noplayer-$Seed-$Weeks"

if (-not (Test-Path (Join-Path $tree "project.godot"))) {
	New-Item -ItemType Directory -Force $Work | Out-Null
	git -C $root -c core.longpaths=true worktree add --detach $tree $Baseline
	if ($LASTEXITCODE -ne 0) { throw "could not check out $Baseline" }
	# The imported art and fonts; the compiled code is rebuilt from the baseline's own source.
	robocopy (Join-Path $root ".godot") (Join-Path $tree ".godot") /E /XD mono /NFL /NDL /NJH /NJS /NP | Out-Null
	if ($LASTEXITCODE -ge 8) { throw "could not copy the import cache" }
}

function Invoke-Audit($path, $name) {
	Write-Host "building $name"
	dotnet build (Join-Path $path "Label Man.sln") -c Debug --nologo -v q | Out-Null
	if ($LASTEXITCODE -ne 0) { throw "the $name build failed" }
	Get-ChildItem (Join-Path $path "SimLogs") -Filter "$run-*" -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force
	Write-Host "running $name for $Weeks weeks"
	$log = Join-Path $Work "$name.log"
	$arguments = "--headless --path `"$path`" res://SimTools/ChartAuditRunner.tscn -- --weeks=$Weeks --seed=$Seed " +
		"--enable-genre-market-v2 --enable-artist-population-lifecycle --default-simulation-profile --lean-probe --run=$run"
	# Redirected to files, never a pipe: a full pipe stalls a headless run.
	$process = Start-Process $Godot -ArgumentList $arguments -PassThru -NoNewWindow -RedirectStandardOutput $log -RedirectStandardError "$log.err"
	$null = $process.Handle
	$process.WaitForExit()
	if ($process.ExitCode -ne 0) { throw "the $name run exited $($process.ExitCode); see $log" }
}

Invoke-Audit $tree "baseline"
Invoke-Audit $root "current"

function Get-Outputs($path) {
	$logs = Join-Path $path "SimLogs"
	$map = @{}
	Get-ChildItem $logs -Recurse -File | Where-Object { $_.FullName.Substring($logs.Length + 1).StartsWith("$run-") } |
		ForEach-Object { $map[$_.FullName.Substring($logs.Length + 1)] = (Get-FileHash $_.FullName).Hash }
	return $map
}
$before = Get-Outputs $tree
$after = Get-Outputs $root
$names = @($before.Keys) + @($after.Keys) | Sort-Object -Unique
$differ = @($names | Where-Object { $before[$_] -ne $after[$_] })

if (-not $Keep) {
	cmd /c "rd /s /q `"\\?\$tree`""
	git -C $root worktree prune
}

Write-Host "$($names.Count) files compared against $Baseline, $($differ.Count) differ"
foreach ($name in $differ) {
	$note = if (-not $before.ContainsKey($name)) { "only now" } elseif (-not $after.ContainsKey($name)) { "only before" } else { "changed" }
	Write-Host "  $note  $name"
}
if ($names.Count -eq 0) { throw "no output files were written" }
if ($differ.Count -gt 0) { Write-Host "NO_PLAYER_CONTROL_FAIL"; exit 1 }
Write-Host "NO_PLAYER_CONTROL_PASS weeks=$Weeks seed=$Seed baseline=$Baseline"
