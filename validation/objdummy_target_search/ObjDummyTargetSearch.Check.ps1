$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$sourcePath = Join-Path $repoRoot 'CSharpPort\staged\M2Engine\DummyMapEnvironment.cs'
$tempRoot = Join-Path ([IO.Path]::GetTempPath()) ('ObjDummyTargetSearch_' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tempRoot | Out-Null

try {
    Copy-Item -LiteralPath $sourcePath -Destination (Join-Path $tempRoot 'DummyMapEnvironment.cs')

    $program = @'
using System.Reflection;
using GameOfGeeM2.CSharp.M2Engine;

namespace GameOfGeeM2.CSharp.M2Engine
{
    sealed class DummyMapRuntime : IDummyMapRuntime
    {
        public TBaseObject? SearchResult { get; set; }
        public bool GetNextPosition(int sx, int sy, int direction, int distance, out int x, out int y)
        { x = sx; y = sy; return false; }
        public TBaseObject? GetMovingObjectEx(TBaseObject seeker, int x, int y, bool excludeDead) => null;
        public TGameEvent? GetEvent(int x, int y) => null;
        public TBaseObject? SearchTarget(TDummyObject dummy) => SearchResult;
        public bool CanWalk(int x, int y, bool allowOccupied) => true;
    }

    public partial class TBaseObject { }
    public sealed class TGameEvent { }
    public partial class TDummyObject : TBaseObject { public TBaseObject? m_TargetCret; }
}

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices
{
    public sealed class MapSceneAdapter
    {
        public bool TryGetNextPosition(int sx, int sy, int direction, int distance, out int x, out int y)
        { x = sx; y = sy; return false; }
        public object? GetMovingObject(object seeker, int x, int y, bool excludeDead) => null;
        public object? GetEvent(int x, int y) => null;
        public bool CanWalk(int x, int y, bool allowOccupied) => true;
    }
}

static class Program
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    static void Search(TDummyObject dummy) => typeof(TDummyObject)
        .GetMethod("SearchTarget", BindingFlags.Instance | BindingFlags.NonPublic)!
        .Invoke(dummy, null);

    static void Main()
    {
        var runtime = new DummyMapRuntime();
        var dummy = new TDummyObject { m_PEnvir = new TDummyMapEnvironment(runtime), m_TargetCret = new TBaseObject() };
        Check(dummy.m_PEnvir!.IsSameMap(new TDummyMapEnvironment(runtime)),
            "wrappers over the same runtime represent the same map");
        Check(!dummy.m_PEnvir.IsSameMap(new TDummyMapEnvironment(new DummyMapRuntime())),
            "wrappers over different runtimes represent different maps");

        Search(dummy);
        Check(dummy.m_TargetCret is not null,
            "a timed search returning no target retains the existing target without throwing");

        dummy.m_TargetCret = null;
        Search(dummy);
        Check(dummy.m_TargetCret is null,
            "an initial search with no target remains empty without throwing");

        var candidate = new TBaseObject();
        runtime.SearchResult = candidate;
        Search(dummy);
        Check(ReferenceEquals(dummy.m_TargetCret, candidate), "a found target is assigned");

        dummy.m_PEnvir = null;
        try
        {
            Search(dummy);
            throw new InvalidOperationException("a missing map environment must still fail clearly");
        }
        catch (TargetInvocationException exception) when (exception.InnerException is InvalidOperationException)
        {
        }

        Console.WriteLine("ObjDummy target search checks passed.");
    }
}
'@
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
    Set-Content -LiteralPath (Join-Path $tempRoot 'ObjDummyTargetSearch.Check.csproj') -Value $project -Encoding utf8
    & dotnet run --project (Join-Path $tempRoot 'ObjDummyTargetSearch.Check.csproj')
    if ($LASTEXITCODE -ne 0) { throw "Regression check failed with exit code $LASTEXITCODE." }
}
finally {
    Remove-Item -LiteralPath $tempRoot -Recurse -Force
}
