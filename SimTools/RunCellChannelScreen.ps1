# Cell-exposure channel screen (StationTrackRecordDesign.md, slices 6-7): peer talk, jukeboxes, night pass, TV, on top of music hours
# at L .067, no currency. Control: followup-cell-music-hours-067-requests-{1001,2002}. Arm 'off' reruns the control's
# flags under the new build: its records.csv.gz must match the control byte for byte. Arm 'talklike' is talk with
# --cell-buzz-liking=LIKECAP (buzz entry follows the record's regional response).
param(
    [int[]]$Seeds = @(1001, 2002),
    [ValidateSet('off', 'talk', 'talklike', 'matched', 'smooth', 'demo', 'demotalk', 'juke', 'night', 'tv')][string[]]$Arms = @('talk', 'juke'),
    [string]$TalkR0 = '.5',
    [string]$LikeCap = '1.5',
    [int]$Weeks = 105,
    [switch]$Replay,
    [switch]$Relationships,
    [switch]$GroupDraws,
    [switch]$GenreVariance,
    [switch]$ActAffinity,
    [ValidateSet('sustain','calls','both','known','audit','rush','wave','circle','repeat','confirm')][string]$Fandom,
    [switch]$Enthusiasm,
    [switch]$RequestCutoff,
    [ValidateSet('evidence','q3','q2','advance')][string]$Probe,
    [ValidateRange(0, 0.6)][double]$GroupVariance,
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
$armFlags.matched = $armFlags.talklike + '--cell-buzz-match'
$armFlags.smooth = $armFlags.matched + '--cell-buzz-smooth'
$armFlags.demo = @('--cell-demographic-response')
$armFlags.demotalk = $armFlags.matched + $armFlags.demo
if ($RequestCutoff -and !$Enthusiasm) { throw 'RequestCutoff requires Enthusiasm.' }
if (($GenreVariance -or $ActAffinity) -and !$GroupDraws) { throw 'GenreVariance and ActAffinity require GroupDraws.' }
if ($PSBoundParameters.ContainsKey('GroupVariance') -and !$GroupDraws) { throw 'GroupVariance requires GroupDraws.' }
if ($Relationships -or $GroupDraws -or $Enthusiasm) {
    if ($Arms | Where-Object { $_ -notin @('demo','demotalk') }) { throw 'Audience experiments require demo or demotalk.' }
    if ($Relationships) { $common += '--cell-relationships'; $TagSuffix += '-relationships' }
    if ($GroupDraws) { $common += '--cell-group-draws'; $TagSuffix += '-groups' }
    if ($Enthusiasm) { $common += '--cell-enthusiasm'; $TagSuffix += '-enthusiasm' }
    if ($RequestCutoff) { $common += '--cell-request-cutoff'; $TagSuffix += '-cutoff' }
    if ($PSBoundParameters.ContainsKey('GroupVariance')) {
        $value = $GroupVariance.ToString([System.Globalization.CultureInfo]::InvariantCulture)
        $common += "--cell-group-variance=$value"
        $TagSuffix += "-v$value"
    }
    if ($GenreVariance) { $common += '--cell-genre-variance'; $TagSuffix += '-genre' }
    if ($ActAffinity) { $common += '--cell-act-affinity'; $TagSuffix += '-affinity' }
}
if ($Fandom) {
    if (!$ActAffinity -or !$Relationships -or !$RequestCutoff) { throw 'Fandom requires the affinity screen.' }
    $common += "--cell-fandom=$Fandom"
    $TagSuffix += "-$Fandom"
    if ($Fandom -eq 'sustain') { $TagSuffix += '-fixed' }
    if ($Fandom -eq 'calls') { $TagSuffix += '-retry' }
}
if ($Probe) {
    if ($Fandom -notin @('circle','confirm')) { throw 'Conversion probes require Circle or Confirm.' }
    $common += switch ($Probe) {
        'evidence' { '--regional-fit-exposure-evidence' }
        'q3' { '--purchase-quality-exponent=3' }
        'q2' { '--purchase-quality-exponent=2' }
        'advance' { '--cell-wave-advance' }
    }
    $TagSuffix += "-$Probe"
}
if ($Replay) {
    if ($Arms | Where-Object { $_ -notin @('demo','demotalk') }) { throw 'Replay requires demo or demotalk.' }
    $common += '--cell-response-replay'
    $TagSuffix += '-replay'
}
$godotPath = (Resolve-Path -LiteralPath $Godot).Path
foreach ($arm in $Arms) {
    $tag = if ($arm -eq 'talk') { 'followup-cell-mh067-talk' + ($TalkR0 -replace '[^0-9]', '') }
        elseif ($arm -in @('talklike', 'matched', 'smooth', 'demotalk')) { 'followup-cell-mh067-talk' + ($TalkR0 -replace '[^0-9]', '') + '-like' + ($LikeCap -replace '[^0-9]', '') }
        else { "followup-cell-mh067-$arm" }
    if ($arm -in @('matched', 'smooth', 'demotalk')) { $tag += "-$arm" }
    $tag += $TagSuffix
    & "$PSScriptRoot/RunFanAttachmentScreen.ps1" -RunTag $tag -Godot $godotPath `
        -Weeks $Weeks -Seeds $Seeds -Arms requests -GatekeeperAudit -Extra ($common + $armFlags[$arm])
}
