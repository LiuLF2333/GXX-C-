$ErrorActionPreference = 'Stop'

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$projects = @(
    'validation/wave31/001/BoxGetItemException.Check.csproj',
    'validation/wave31/002/CastleDefaults.Check.csproj',
    'validation/wave13/manifest_041/Manifest041.Check.csproj',
    'validation/port_054/Port054.csproj',
    'validation/wave31/006/FilterTextsParity.Check.csproj',
    'validation/wave31/007/GroupItemsMembership.Check.csproj',
    'validation/wave13/manifest_055/Manifest055.Check.csproj',
    'validation/wave6/027/Wave6ItemEffectsSaveFailurePolicy.Check.csproj',
    'validation/port_065/Port065.csproj',
    'validation/wave28/044/JClassesWave28_044.Check.csproj',
    'validation/wave6/028/recheck_b/event/ItemEventResidual.Check.csproj',
    'validation/wave6/028/recheck_b/pickup/ItemPickupClaim.Check.csproj',
    'validation/wave6/029/ItemRulesSearchPolicy.Check.csproj',
    'validation/magic_interval/MagicInterval.Check.csproj',
    'validation/port_064/Port064.Check.csproj',
    'validation/wave13/manifest_059/Manifest059.Check.csproj',
    'validation/port_045/PowerBase64.Check.csproj',
    'validation/port_043/SafeAreaManager.Check.csproj'
)

Push-Location $repositoryRoot
try {
    foreach ($project in $projects) {
        Write-Host "== $project =="
        & dotnet run --project $project --configuration Release -p:NuGetAudit=false
        if ($LASTEXITCODE -ne 0) {
            throw "Validation failed: $project (exit code $LASTEXITCODE)"
        }
    }
    Write-Host 'Wave 31 focused checks passed.'
}
finally {
    Pop-Location
}
