var (pascalPath, csharpPath) = FindSources();
var pascal = File.ReadAllText(pascalPath);
var csharp = File.ReadAllText(csharpPath);

Require(pascal.Contains("m_boAllowClose := True", StringComparison.Ordinal), "Delphi base event enables closing by default");
Require(csharp.Contains("m_boAllowClose = true", StringComparison.Ordinal), "C# base event enables closing by default");
Require(pascal.Contains("MyGetTickCount - m_dwOpenStartTick > m_dwContinueTime", StringComparison.Ordinal), "Delphi duration check");
Require(csharp.Contains("TickDiff(m_dwOpenStartTick, now) > m_dwContinueTime", StringComparison.Ordinal), "C# duration check");
Require(pascal.Contains("Event.m_boActive and (tick_diff(Event.m_dwRunStart, MyGetTickCount) > 250)", StringComparison.Ordinal), "Delphi event cadence gate");
Require(csharp.Contains("gameEvent.m_boActive && TGameEvent.TickDiff(gameEvent.m_dwRunStart, runtime.TickCount) > 250", StringComparison.Ordinal), "C# event cadence gate");
Require(pascal.Contains("if tick_diff(dwCheckTime, MyGetTickCount) > 10", StringComparison.Ordinal), "Delphi event time budget");
Require(csharp.Contains("if (TGameEvent.TickDiff(checkTime, runtime.TickCount) > 10)", StringComparison.Ordinal), "C# event time budget");
Require(pascal.Contains("MyGetTickCount - FCreateTick >= FShowTime * 1000", StringComparison.Ordinal), "Delphi safe-event expiry");
Require(csharp.Contains("TickDiff(_createTick, GameEventRuntime.Current.TickCount) >= unchecked((uint)(_showTime * 1000))", StringComparison.Ordinal), "C# safe-event expiry");
Require(pascal.Contains("if MyGetTickCount > m_dwSpeedTick", StringComparison.Ordinal), "Delphi map-effect expiry");
Require(csharp.Contains("GameEventRuntime.Current.TickCount > m_dwSpeedTick", StringComparison.Ordinal), "C# map-effect expiry");
Require(csharp.Contains("Delphi's active implementation sends the unmodified damage", StringComparison.Ordinal), "C# preserves commented Delphi magic-damage calculation");
Require(pascal.Contains("TargeTBaseObject.m_btRaceServer = RC_PLAYOBJECT", StringComparison.Ordinal), "Delphi map-magic player filter");
Require(csharp.Contains("target.RaceServer != GameEventConstants.RC_PLAYOBJECT", StringComparison.Ordinal), "C# map-magic player filter");

Console.WriteLine("GameEvent Delphi parity source checks passed.");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static (string Pascal, string CSharp) FindSources()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        string pascal = Path.Combine(directory.FullName, "M2Engine", "GameEvent.pas");
        string csharp = Path.Combine(directory.FullName, "CSharpPort", "staged", "M2Engine", "GameEvent.cs");
        if (File.Exists(pascal) && File.Exists(csharp)) return (pascal, csharp);
    }
    throw new DirectoryNotFoundException("Could not locate GameEvent source files.");
}
