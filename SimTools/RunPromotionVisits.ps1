param(
    [Parameter(Mandatory)][string]$Tag,
    [Parameter(Mandatory)][ValidateSet('A','B','C','D','pilot','ref')][string]$Case,
    [int[]]$Seeds = @(5101,5202,5303,5404,5505,5606),
    [ValidateRange(1,4)][int]$BatchSize = 4
)
$ErrorActionPreference = 'Stop'
$settings = @{ Arm='live'; RunTag="$Tag$Case"; GroupVariance=.50 }
switch ($Case) {
    'A' { $settings.GroupVariance = .25 }
    'C' { $settings.EvidenceSpread = $true }
    'D' { $settings.Visits = 'all' }
    'pilot' { $settings.Visits = 'label_0005' }
    'ref' { $settings.Visits = 'label_0005'; $settings.Reference = $true }
}
for ($i=0; $i -lt $Seeds.Count; $i+=$BatchSize) {
    $batch=$Seeds[$i..([Math]::Min($Seeds.Count,$i+$BatchSize)-1)]
    & "$PSScriptRoot/RunPromotion30.ps1" @settings -Seeds $batch
}
