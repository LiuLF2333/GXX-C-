$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$sourcePath = Join-Path $repoRoot 'CSharpPort\staged\M2Engine\ObjDummy.cs'
$source = Get-Content -LiteralPath $sourcePath -Raw

function Get-MethodSource([string] $text, [string] $signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Method signature not found: $signature" }
    $open = $text.IndexOf('{', $start)
    $arrow = $text.IndexOf('=>', $start, [StringComparison]::Ordinal)
    if ($arrow -ge 0 -and ($open -lt 0 -or $arrow -lt $open)) {
        $end = $text.IndexOf(';', $arrow)
        if ($end -lt 0) { throw "Expression body not terminated: $signature" }
        return $text.Substring($start, $end - $start + 1)
    }
    if ($open -lt 0) { throw "Method body not found: $signature" }

    $depth = 0
    for ($i = $open; $i -lt $text.Length; $i++) {
        if ($text[$i] -eq '{') { $depth++ }
        elseif ($text[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $text.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unclosed method body: $signature"
}

$clearMethod = Get-MethodSource $source 'private void ClearAutoGotoTargetIfReached()'
$tickMethod = Get-MethodSource $source 'private static uint TickDiff(uint then, uint now)'

# Keep the real call in Run adjacent to its source-order position, before movement logic.
$runStart = $source.IndexOf('public override void Run()', [StringComparison]::Ordinal)
$runEnd = $source.IndexOf('private bool ActiveForMovement()', $runStart, [StringComparison]::Ordinal)
if ($runStart -lt 0 -or $runEnd -lt 0) { throw 'Could not locate ObjDummy.Run body.' }
$runBody = $source.Substring($runStart, $runEnd - $runStart)
if ($runBody.IndexOf('ClearAutoGotoTargetIfReached();', [StringComparison]::Ordinal) -lt 0) {
    throw 'Run does not call the extracted arrival-clearing method.'
}
if ($source -notmatch 'TickDiff\(m_dwHitTick,\s*Runtime\.TickCount\)\s*<=\s*\(uint\)attackTime') {
    throw 'Attack cadence must compare the unsigned elapsed tick difference against the configured delay.'
}

$tempRoot = Join-Path ([IO.Path]::GetTempPath()) ('ObjDummyRegression_' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tempRoot | Out-Null

try {
    $escapedClear = $clearMethod
    $escapedTick = $tickMethod
    $program = @"
using System;

sealed class DummyBehavior
{
    public int m_nAutoGotoX;
    public int m_nAutoGotoY;
    public int m_nCurrX;
    public int m_nCurrY;

$escapedClear

$escapedTick

    public void Clear() => ClearAutoGotoTargetIfReached();
    public static uint Diff(uint then, uint now) => TickDiff(then, now);
}

static class Program
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    static void Main()
    {
        var exact = new DummyBehavior { m_nAutoGotoX = 10, m_nAutoGotoY = 20, m_nCurrX = 10, m_nCurrY = 20 };
        exact.Clear();
        Check(exact.m_nAutoGotoX == -1 && exact.m_nAutoGotoY == -1,
            "reaching the exact auto-goto cell clears both coordinates");

        var notThereYet = new DummyBehavior { m_nAutoGotoX = 10, m_nAutoGotoY = 20, m_nCurrX = 10, m_nCurrY = 19 };
        notThereYet.Clear();
        Check(notThereYet.m_nAutoGotoX == 10 && notThereYet.m_nAutoGotoY == 20,
            "a partial coordinate match must preserve the destination");

        Check(DummyBehavior.Diff(0x7FFFFFFEu, 0x80000005u) == 7u,
            "elapsed time across Int32.MaxValue remains positive");
        Check(DummyBehavior.Diff(0xFFFFFFFDu, 2u) == 4u,
            "uint wrap follows the Delphi LongWord tick_diff expression");
        Check(DummyBehavior.Diff(100u, 125u) == 25u,
            "ordinary elapsed time remains unchanged");

        Console.WriteLine("ObjDummy regression checks passed.");
    }
}
"@

    $project = @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
</Project>
'@
    Set-Content -LiteralPath (Join-Path $tempRoot 'Program.cs') -Value $program -Encoding utf8
    Set-Content -LiteralPath (Join-Path $tempRoot 'ObjDummyRegression.Check.csproj') -Value $project -Encoding utf8

    & dotnet run --project (Join-Path $tempRoot 'ObjDummyRegression.Check.csproj')
    if ($LASTEXITCODE -ne 0) { throw "Regression check failed with exit code $LASTEXITCODE." }
}
finally {
    Remove-Item -LiteralPath $tempRoot -Recurse -Force
}
