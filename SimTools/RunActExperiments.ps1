param(
    [string]$Tag = 'act55base',
    [ValidateRange(1,520)]
    [int]$Weeks = 105,
    [ValidateCount(1,3)]
    [int[]]$Seeds = @(5707,5101),
    [ValidateSet('control','weekly','realism','craft','roll','both','combined')]
    [string[]]$Experiments = @('combined'),
    [switch]$GenreAnchor,
    [switch]$History,
    [switch]$Collaborators,
    [switch]$Expectations,
    [switch]$Arcs,
    [switch]$Persona,
    [switch]$OrderProjects,
    [switch]$LpIdentity,
    [switch]$ArgumentsOnly
)
$ErrorActionPreference = 'Stop'
# One batch per arm. Each seed starts an independent headless process.
foreach ($arm in $Experiments) {
    & "$PSScriptRoot/RunPromotion30.ps1" -RunTag "$Tag-$arm" -Arm live -Weeks $Weeks -Seeds $Seeds `
        -History:$History -Collaborators:$Collaborators -Expectations:$Expectations -Arcs:$Arcs -Persona:$Persona -GenreAnchor:$GenreAnchor -OrderProjects:$OrderProjects -LpIdentity:$LpIdentity `
        -GroupVariance .50 -Visits all -VisitRequests -VisitMargins -ComboA -CappedCampaignForecast -SingleForecastExcess `
        -CellCurrencyShift 1.5 -CellCurrencyShiftCap -NamedAppealActShare .45 -NamedAppealEarAct -WomQualityOnce `
        -PostPeakDemandDecay .72 -ActExperiment $arm -ArgumentsOnly:$ArgumentsOnly
    foreach ($seed in $Seeds) {
        $log = "$PSScriptRoot/../SimLogs/$Tag-$arm-live-requests-$seed-errors.log"
        if (!$ArgumentsOnly -and (Get-Item -LiteralPath $log).Length) { throw "Inspect $log" }
    }
}
