param(
    [Parameter(Mandatory)][string]$RunTag,
    [Parameter(Mandatory)][ValidateSet('control','meeting','expiry','debut','priority','protected','development','parallel','memory','live','localAge','groupTaste','link','hear','rights','idle','masters','penalty','retention','second','cool','combined','withoutRights')][string]$Arm,
    [int]$Weeks = 105,
    [int[]]$Seeds = @(1001,2002),
    [int]$CheckpointWeek,
    [string]$ResumeFrom,
    [string]$Godot,
    [ValidateRange(0.0,0.60)][double]$GroupVariance,
    [switch]$EvidenceSpread,
    [switch]$RepAudition,
    [switch]$StrongAffinity,
    [ValidatePattern('^(all|label_[0-9]+)$')][string]$Visits,
    [switch]$Reference,
    [switch]$VisitRequests,
    [switch]$VisitMargins,
    [switch]$VisitMechanisms,
    [ValidateSet('alpha','tie','recent','fit-reach')][string]$VisitTargeting,
    [ValidateSet('exp','power','volume-sqrt')][string]$StandingMode,
    [double]$RankScale,
    [double]$RankNoise,
    [switch]$EarTaste,
    [switch]$EarCarry,
    [switch]$DjGenreAffinity,
    [switch]$ComboA,
    [switch]$CappedCampaignForecast,
    [switch]$SingleForecastExcess,
    [switch]$VisitsWholeSlate,
    [switch]$VisitActPrior,
    [switch]$VisitsBestWeek,
    [switch]$RenewalDecliningFix,
    [switch]$LpPromoForecastExcess,
    [switch]$DropGuardInFlight,
    [double]$CellCurrencyShift,
    [switch]$CellCurrencyShiftCap,
    [int]$ChartExposureTailRank,
    [switch]$ChartExposureTailRenorm,
    [double]$ChartVisibilityExponent,
    [double]$NamedAppealActShare,
    [switch]$NamedAppealEarAct,
    [switch]$WomQualityOnce,
    [double]$PostPeakDemandDecay,
    [ValidateSet('control','weekly','realism','craft','roll','both','combined')]
    [string]$ActExperiment = 'control',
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
if (!$ArgumentsOnly -and !$PSBoundParameters.ContainsKey('Godot')) {
    $Godot = (Resolve-Path SimLogs/followup-godot/*console.exe).Path
}
if (($PSBoundParameters.ContainsKey('GroupVariance') -or $EvidenceSpread -or $StrongAffinity) -and $Arm -ne 'live') {
    throw 'Use the live arm for custom variance, affinity or evidence spread.'
}
if (!$PSBoundParameters.ContainsKey('GroupVariance')) {
    $GroupVariance = if ($Arm -eq 'groupTaste') { .60 } else { .25 }
}
$varianceText = $GroupVariance.ToString([System.Globalization.CultureInfo]::InvariantCulture)
# Match demand26-30. The control writes only the weekly clock and RNG witness.
$extra = @(
    '--observe-artist-recognition', '--fan-attachment-rung-response',
    '--fan-attachment-stranger-familiarity=.90', '--fan-attachment-stranger-half-saturation=.10',
    '--skip-telemetry=artist-fanbase-weekly,release-slate,single-capital-risk,media-demand,audience-ledger-cohorts',
    '--cell-exposure=.067', '--cell-age-split', '--cell-music-hours', '--cell-relationships',
    '--cell-group-draws', '--cell-enthusiasm', '--cell-request-cutoff', "--cell-group-variance=$varianceText",
    '--cell-act-affinity', '--cell-fandom=circle', '--cell-demographic-response', '--demand-trace-26'
)
if ($EvidenceSpread) { $extra += '--regional-fit-exposure-evidence' }
if ($ActExperiment -in 'weekly','combined') { $extra += '--weekly-chart-recognition' }
if ($ActExperiment -in 'realism','craft','roll','both','combined') { $extra += '--group-writer-realism' }
if ($ActExperiment -in 'craft','both','combined') { $extra += '--group-writer-craft' }
if ($ActExperiment -in 'roll','both','combined') { $extra += '--group-writer-roll' }
if ($History) { $Collaborators = $true; $extra += '--act-history' }
if ($Collaborators) { $Expectations = $true; $extra += '--act-collaborators' }
if ($Expectations) { $Arcs = $true; $extra += '--act-expectations' }
if ($Arcs) { $Persona = $true; $extra += '--act-arcs-v2' }
if ($Persona) { $OrderProjects = $true; $extra += '--act-persona' }
if ($GenreAnchor -or $OrderProjects) { $extra += '--act-genre-anchor' }
if ($OrderProjects) { $extra += '--act-genre-anchor-material' }
if ($LpIdentity) { $extra += '--lp-act-genre' }
if ($StrongAffinity) { $extra += '--cell-strong-affinity' }
if ($Reference -and !$Visits) { throw 'Choose a visit scope.' }
if ($VisitMechanisms) {
    if (!$VisitMargins) { throw 'Mechanism audit requires visit margins.' }
    $extra += '--promotion30-visit-mechanisms'
}
if ($VisitMargins) {
    if (!$VisitRequests) { throw 'Visit margins require visit requests.' }
    $extra += '--promotion30-visit-margins'
}
if ($VisitRequests) {
    if (!$Visits) { throw 'Visit requests require visits.' }
    $extra += '--promotion30-visit-requests'
}
if ($ComboA) {
    if (!$Visits) { throw 'ComboA preset requires visits.' }
    if (!$VisitTargeting) { $VisitTargeting = 'recent' }
    if (!$StandingMode) { $StandingMode = 'volume-sqrt' }
    $EarTaste = $true
    $EarCarry = $true
    $DjGenreAffinity = $true
}
if ($StandingMode) { $extra += "--station-regional-support-standing-mode=$StandingMode" }
if ($PSBoundParameters.ContainsKey('RankScale')) { $extra += "--station-regional-support-rank-scale=$($RankScale.ToString([System.Globalization.CultureInfo]::InvariantCulture))" }
if ($PSBoundParameters.ContainsKey('RankNoise')) { $extra += "--station-regional-support-rank-noise=$($RankNoise.ToString([System.Globalization.CultureInfo]::InvariantCulture))" }
if ($EarTaste) { $extra += '--station-ear-taste' }
if ($EarCarry) { $extra += '--station-ear-carry' }
if ($DjGenreAffinity) { $extra += '--station-dj-genre-affinity' }
if ($CappedCampaignForecast) { $extra += '--release-forecast-capped-campaign' }
if ($SingleForecastExcess) { $extra += '--single-forecast-realization-excess' }
if ($VisitsWholeSlate) {
    if (!$Visits) { throw 'Whole-slate visits require visits.' }
    $extra += '--promotion30-visits-whole-slate'
}
if ($VisitActPrior) {
    if (!$Visits) { throw 'Visit act prior requires visits.' }
    $extra += '--promotion30-visit-act-prior'
}
if ($VisitsBestWeek) {
    if (!$Visits) { throw 'Best-week visits require visits.' }
    $extra += '--promotion30-visits-best-week'
}
if ($RenewalDecliningFix) { $extra += '--renewal-declining-fix' }
if ($LpPromoForecastExcess) { $extra += '--lp-promo-forecast-excess' }
if ($DropGuardInFlight) { $extra += '--drop-guard-inflight' }
if ($PSBoundParameters.ContainsKey('CellCurrencyShift')) { $extra += "--cell-currency-shift=$($CellCurrencyShift.ToString([System.Globalization.CultureInfo]::InvariantCulture))" }
if ($CellCurrencyShiftCap) { $extra += '--cell-currency-shift-cap' }
if ($PSBoundParameters.ContainsKey('ChartExposureTailRank')) { $extra += "--chart-exposure-tail-rank=$ChartExposureTailRank" }
if ($ChartExposureTailRenorm) { $extra += '--chart-exposure-tail-renorm' }
if ($PSBoundParameters.ContainsKey('ChartVisibilityExponent')) { $extra += "--chart-visibility-exponent=$($ChartVisibilityExponent.ToString([System.Globalization.CultureInfo]::InvariantCulture))" }
if ($PSBoundParameters.ContainsKey('NamedAppealActShare')) { $extra += "--named-appeal-act-share=$($NamedAppealActShare.ToString([System.Globalization.CultureInfo]::InvariantCulture))" }
if ($NamedAppealEarAct) { $extra += '--named-appeal-ear-act' }
if ($WomQualityOnce) { $extra += '--wom-quality-once' }
if ($PSBoundParameters.ContainsKey('PostPeakDemandDecay')) { $extra += "--post-peak-demand-decay=$($PostPeakDemandDecay.ToString([System.Globalization.CultureInfo]::InvariantCulture))" }
if ($VisitTargeting) {
    if (!$Visits) { throw 'Visit targeting requires visits.' }
    $extra += "--promotion30-visit-targeting=$VisitTargeting"
}
if ($Visits) {
    if ($Arm -ne 'live' -or $CheckpointWeek -or $ResumeFrom) { throw 'Visits require uninterrupted live runs.' }
    $extra += "--promotion30-visits=$Visits"
    if ($Reference) { $extra += '--promotion30-reference' }
}
$flag = if ($Arm -eq 'control') { '--promotion30-control' } else { '--promotion30' }
if ($Arm -eq 'debut') { $extra += '--programme-debut-clock' }
if ($Arm -in @('priority','protected')) { $extra += '--midtier-newcomer-priority' }
if ($Arm -eq 'protected') { $extra += '--midtier-repeat-protection' }
$bundle = $Arm -in @('combined','withoutRights')
$live = $bundle -or $Arm -in @('live','localAge','groupTaste','link','hear','rights','idle','masters','penalty','retention','second','cool')
if ($live -or $Arm -in @('development','parallel','memory')) { $extra += '--funded-first-session' }
if ($live -or $Arm -in @('parallel','memory')) { $extra += '--development-parallel-lp' }
if ($live -or $Arm -eq 'memory') { $extra += '--development-label-memory' }
if ($live) { $extra += '--development-live-buzz' }
if ($bundle -or $Arm -in @('link','hear')) { $extra += '--development-link-advance' }
if ($bundle -or $Arm -eq 'hear') { $extra += '--development-hear-advance' }
if ($Arm -in @('rights','combined')) { $extra += '--development-rights' }
if ($Arm -in @('idle','masters','penalty','retention')) { $extra += "--development-rights-$Arm" }
if ($bundle -or $Arm -eq 'second') { $extra += '--development-second-pass' }
if ($bundle -or $Arm -eq 'cool') { $extra += '--development-cool-hits' }
if ($Arm -eq 'localAge') {
    if ($ResumeFrom -or $CheckpointWeek) { throw 'Local age requires uninterrupted station history.' }
    $extra += '--promotion30-local-age'
}
if ($RepAudition) {
    if ($Arm -ne 'localAge') { throw 'Rep audition requires the localAge reference calendar.' }
    $extra += '--promotion30-rep-audition'
}
if ($Arm -eq 'expiry') {
    if ($ResumeFrom -or $CheckpointWeek) { throw 'Expiry uses transient last-week push. Run uninterrupted.' }
    $extra += '--promotion30-expiry'
}
if ($CheckpointWeek -or $ResumeFrom) {
    if ($Seeds.Count -ne 1 -or ($CheckpointWeek -and $ResumeFrom)) {
        throw 'Use one seed and one checkpoint operation per run.'
    }
    if ($CheckpointWeek) {
        if ($CheckpointWeek -lt 1 -or $CheckpointWeek -ge $Weeks) { throw 'Checkpoint must precede the final week.' }
        $name = "$RunTag-$Arm-requests-$($Seeds[0])"
        if (Test-Path -LiteralPath "SimLogs/worlds/$name.world.json.gz") { throw 'Choose an unused world name.' }
        $extra += "--checkpoint-world=$name", "--checkpoint-weeks=$CheckpointWeek"
    } else {
        $extra += "--resume-world=$ResumeFrom", '--continue-checkpoint'
    }
}
& "$PSScriptRoot/RunFanAttachmentScreen.ps1" -RunTag "$RunTag-$Arm" -Weeks $Weeks -Seeds $Seeds -Arms requests -GatekeeperAudit -Godot $Godot -Extra ($extra + '--chart-exposure-plateau-rank=30' + $flag) -ArgumentsOnly:$ArgumentsOnly
