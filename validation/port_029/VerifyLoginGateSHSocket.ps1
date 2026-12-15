$ErrorActionPreference = 'Stop'

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$loginGate = [IO.File]::ReadAllText((Join-Path $repo 'LoginGate\SHSocket.pas'))
$selGate = [IO.File]::ReadAllText((Join-Path $repo 'SelGate\SHSocket.pas'))
$port = [IO.File]::ReadAllText((Join-Path $repo 'CSharpPort\staged\SelGate\SHSocket.cs'))

function Get-ImplementationText([string] $source) {
    $start = $source.IndexOf('implementation', [StringComparison]::OrdinalIgnoreCase)
    if ($start -lt 0) { throw 'Delphi implementation section not found.' }
    return [regex]::Replace($source.Substring($start), '\s+', ' ').Trim()
}

if ((Get-ImplementationText $loginGate) -cne (Get-ImplementationText $selGate)) {
    throw 'LoginGate and SelGate SHSocket implementation sections differ.'
}

function Get-InterfaceText([string] $source) {
    $end = $source.IndexOf('implementation', [StringComparison]::OrdinalIgnoreCase)
    if ($end -lt 0) { throw 'Delphi implementation section not found.' }
    return $source.Substring(0, $end)
}

$loginInterface = Get-InterfaceText $loginGate
$selInterface = Get-InterfaceText $selGate
if ($loginInterface -match '(?m)^\s*function SafeSend\(Socket: TSocket; var Buffer; BufferSize: Integer\): Boolean;') {
    throw 'LoginGate interface should keep its SHSocket SafeSend declaration commented.'
}
if ($selInterface -notmatch '(?m)^\s*function SafeSend\(Socket: TSocket; var Buffer; BufferSize: Integer\): Boolean;') {
    throw 'SelGate interface should expose SafeSend.'
}
if ($port -notmatch 'public bool SafeSend\(Socket socket, byte\[\] buffer, int bufferSize\)') {
    throw 'Shared C# SHSocket port lacks the LoginGate-only public SafeSend surface.'
}

Write-Output 'LoginGate and SelGate SHSocket implementation sections match.'
Write-Output 'The shared C# SHSocket port exposes SafeSend, which is active in LoginGate and commented out in SelGate.'

dotnet run --project (Join-Path $repo 'CSharpPort\validation\port_007\SHSocket.Check.csproj')
if ($LASTEXITCODE -ne 0) { throw "Shared SHSocket behavior validation failed ($LASTEXITCODE)." }
