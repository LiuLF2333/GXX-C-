$ErrorActionPreference = 'Stop'

$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$loginGateUnit = Join-Path $root 'LoginGate\IPAddrFilter.pas'
$selGateUnit = Join-Path $root 'SelGate\IPAddrFilter.pas'

$loginGateHash = (Get-FileHash -LiteralPath $loginGateUnit -Algorithm SHA256).Hash
$selGateHash = (Get-FileHash -LiteralPath $selGateUnit -Algorithm SHA256).Hash
if ($loginGateHash -ne $selGateHash) {
    throw 'LoginGate and SelGate IPAddrFilter source units differ; shared port assumptions need review.'
}

Write-Output "Source units are byte-identical (SHA256 $loginGateHash)."
dotnet run --project (Join-Path $PSScriptRoot '..\port_009\Port009.Check.csproj')
if ($LASTEXITCODE -ne 0) {
    throw "Shared SelGate IPAddrFilter behavior validation failed (exit $LASTEXITCODE)."
}
