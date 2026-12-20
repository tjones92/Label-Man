# Compare the archived stature-fanbase settings with the experimental baseline. -P55 selects its predecessor.
# -All includes unchanged profile keys. Pipe to Export-Csv for a portable inventory.
param([switch]$All, [switch]$P55)
$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw -LiteralPath "$PSScriptRoot/../Systems/SimulationArguments.cs"
function Get-ActFlagKey([string]$Value) {
    ($Value -split '=', 2)[0] -creplace '^--no-', '--'
}
function Read-ActProfileLayer([string]$Name) {
    $block = [regex]::Match($source, "(?s)string\[\] $Name\s*=\s*\{(.*?)\};")
    if (!$block.Success) { throw "Missing profile layer $Name" }
    foreach ($line in ($block.Groups[1].Value -split '\r?\n')) {
        $entry = ($line -split '//', 2)[0].Trim()
        if (!$entry) { continue }
        if ($entry -cnotmatch '^"(--[^"]+)",?$') { throw "Unexpected entry in $Name : $entry" }
        $Matches[1]
    }
}
# Mirror SimulationArguments.Key and the stature overlay. Check the profile counts
# against SimulationArgumentsChecks so changes to the source layout fail visibly.
$defaults = @{}
foreach ($layer in 'PreviousProfile','BranchAdditions','StatureFanbaseAdditions') {
    $seen = @{}
    foreach ($value in Read-ActProfileLayer $layer) {
        $key = Get-ActFlagKey $value
        $seen.Add($key, $true)
        if ($layer -eq 'StatureFanbaseAdditions') { $defaults[$key] = $value }
        else { $defaults.Add($key, $value) }
    }
    $expected = @{ PreviousProfile=58; BranchAdditions=216; StatureFanbaseAdditions=317 }
    if ($defaults.Count -ne $expected[$layer]) { throw "Recheck $layer against SimulationArgumentsChecks.cs" }
}
$launch = if ($P55) {
    & "$PSScriptRoot/RunPromotion30.ps1" -ArgumentsOnly -RunTag p55a45cs15ppd72 -Arm live -Weeks 105 -Seeds 5707 `
        -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA -CappedCampaignForecast -SingleForecastExcess `
        -CellCurrencyShift 1.5 -CellCurrencyShiftCap -NamedAppealActShare .45 -NamedAppealEarAct -WomQualityOnce -PostPeakDemandDecay .72
} else {
    & "$PSScriptRoot/RunActExperiments.ps1" -ArgumentsOnly -Seeds 5707
}
$divider = [array]::IndexOf($launch.Arguments, '--')
if ($divider -lt 0) { throw 'Missing Godot argument separator' }
$explicit = @{}
foreach ($value in ($launch.Arguments | Select-Object -Skip ($divider + 1))) {
    $explicit.Add((Get-ActFlagKey $value), $value)
}
if (!$explicit.ContainsKey('--stature-fanbase-v1-profile')) { throw 'Candidate no longer inherits stature-fanbase-v1' }
foreach ($key in (@($defaults.Keys) + @($explicit.Keys) | Sort-Object -Unique)) {
    $state = if (!$explicit.ContainsKey($key)) { 'Inherited' }
        elseif (!$defaults.ContainsKey($key)) { 'Added' }
        elseif ($defaults[$key] -ceq $explicit[$key]) { 'Repeated' }
        else { 'Overridden' }
    if (!$All -and $state -eq 'Inherited') { continue }
    [pscustomobject]@{
        Key = $key
        Status = $state
        Ordinary = $defaults[$key]
        Candidate = if ($state -eq 'Inherited') { $defaults[$key] } else { $explicit[$key] }
    }
}
