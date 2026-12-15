[CmdletBinding()]
param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$portRoot = (Resolve-Path (Join-Path $PSScriptRoot "../../..")).Path
$projects = @(
    "Foundation.csproj",
    "LoginSrv.Port.csproj",
    "MakeGameLogin.Port.csproj",
    "MicroServer.Port.csproj",
    "SelGate.Port.csproj",
    "TcpListServer.Port.csproj",
    "ClientControls.Port.csproj",
    "ClientActor.Core.Port.csproj",
    "Client-HGE.SDK.Port.csproj",
    "GameCenter.Port.csproj",
    "DBServer.Setting.Port.csproj",
    "RunGateProcessBlacklist.Port.csproj",
    "Launcher.Port.csproj",
    "LogDataServer.Port.csproj"
)

foreach ($project in $projects) {
    if ($project -match "Bass") { throw "BASS projects are permanently excluded: $project" }
    $path = Join-Path $portRoot $project
    if (-not (Test-Path -LiteralPath $path)) { throw "Missing allow-listed project: $project" }

    dotnet build $path -c $Configuration --no-restore `
        -p:ContinuousIntegrationBuild=true `
        -p:Deterministic=true `
        -p:UseSharedCompilation=false `
        -p:BuildInParallel=false `
        -p:TreatWarningsAsErrors=true
    if ($LASTEXITCODE -ne 0) { throw "Build failed: $project" }
}

Write-Host ("Safe deterministic {0} build passed for {1} projects; ClientBass/BASS excluded." -f $Configuration, $projects.Count)
