$ErrorActionPreference = 'Stop'

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$projects = @(
    'validation/wave30/001/AsyncCallsWaitAll.csproj',
    'validation/wave30/003/CheckProcessModulesShareMode.Check.csproj',
    'validation/wave30/004/ClEventFileIndexParity.Check.csproj',
    'validation/wave30/005/ClFuncDirectionParity.csproj',
    'validation/wave30/006/ClientBuffParity.csproj',
    'validation/wave30/008/ScRestoreCommand.Check.csproj',
    'validation/wave30/009/ClMainLifecycleParity.csproj',
    'validation/wave30/010/CustomActorSayingGate.Check.csproj',
    'validation/async_calls/ClientHgeAsyncCalls.Check.csproj',
    'validation/custom_actor/CustomActor.Check.csproj',
    'validation/wave2_098/ClMain.Check.csproj',
    'validation/wave3_024/Wave3_024.Check.csproj',
    'validation/wave23/sdk_ui_loader/SdkUiLoader.Check.csproj',
    'validation/port_081/DrawScrn.Check.csproj',
    'validation/port_082/DropItemsMgr.Check.csproj'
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
    Write-Host 'Wave 30 focused checks passed.'
}
finally {
    Pop-Location
}
