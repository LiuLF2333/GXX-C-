using System.Drawing;
using System.Text.Json;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.HeroPathFinding;
using M2ClientPathFinding = GameOfGeeM2.CSharp.M2Engine.ClientPathFinding;
using ClientPathFinding = GameOfGeeM2.CSharp.ClientHge;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var root = AppContext.BaseDirectory;
using var assignments = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "audit-assignments.json")));
var task = assignments.RootElement.GetProperty("tasks").EnumerateArray()
    .Single(item => item.GetProperty("id").GetString() == "063");
var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
{
    ["M2Engine\\ObjRobot.pas"] = ["CSharpPort\\staged\\M2Engine\\ObjRobot.cs"],
    ["M2Engine\\ObjSmartMon.pas"] = ["CSharpPort\\staged\\M2Engine\\ObjSmartMon.cs"],
    ["M2Engine\\PathFind_Hero.pas"] = ["CSharpPort\\staged\\M2Engine\\PathFind_Hero.cs"],
    ["M2Engine\\PathFind.pas"] =
    [
        "CSharpPort\\staged\\Client-HGE\\PathFind.cs",
        "CSharpPort\\staged\\M2Engine\\PathFind.cs"
    ],
    ["M2Engine\\PathFindClient.pas"] = ["CSharpPort\\staged\\M2Engine\\PathFindClient.cs"]
};
var manifestFiles = task.GetProperty("files").EnumerateArray().ToArray();
Check(manifestFiles.Length == expected.Count, "task 063 contains exactly its five assigned Delphi sources");
foreach (var file in manifestFiles)
{
    string source = file.GetProperty("source").GetString()!;
    string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
        .Select(candidate => candidate.GetString()!).ToArray();
    Check(expected.TryGetValue(source, out string[]? expectedCandidates) &&
          candidates.SequenceEqual(expectedCandidates, StringComparer.Ordinal),
        $"task 063 mapping and candidate order are exact for {source}");
    Check(File.Exists(Path.GetFullPath(Path.Combine(root, "..", "..", "..", "..", "..", "..", "..",
              source.Replace('\\', Path.DirectorySeparatorChar)))), $"Delphi source is present: {source}");
    foreach (string candidate in candidates)
        Check(candidate.StartsWith("CSharpPort\\", StringComparison.Ordinal) &&
              File.Exists(Path.GetFullPath(Path.Combine(root, "..", "..", "..", "..", "..", "..",
                  candidate["CSharpPort\\".Length..].Replace('\\', Path.DirectorySeparatorChar)))),
            $"staged candidate is present: {candidate}");
}

// These assertions tie the isolated behavior checks below to the assigned Delphi routines.
string robotPas = Read("ObjRobot.pas");
string smartMonPas = Read("ObjSmartMon.pas");
string heroPas = Read("PathFind_Hero.pas");
string pathPas = Read("M2Engine.PathFind.pas");
string clientPas = Read("PathFindClient.pas");
Contains(robotPas, "sROAUTORUN = '#AUTORUN'", "robot autorun directive");
Contains(robotPas, "sRONPCLABLEJMP = 'NPC'", "robot NPC jump command");
Contains(robotPas, "if (wWeek = nWeek) and (wHour = nHOUR)", "weekly schedule compares Delphi weekday and hour");
Contains(robotPas, "if (wMin = nMIN)", "daily and weekly schedules compare minute");
Contains(smartMonPas, "m_boProtectMode and ((abs(m_nInitX - m_nCurrX) > m_nProtectRange)", "smart monster home leash");
Contains(smartMonPas, "m_boProtectMode and ((abs(m_nInitX - m_TargetCret.m_nCurrX) > m_nProtectRange)", "smart monster target leash");
Contains(smartMonPas, "Round(m_Master.m_WAbil.AC1 / 100 * m_nInheritedPercent)", "clone ability scaling from master");
Contains(smartMonPas, "// m_WAbil.HP := Round(m_Master.m_WAbil.HP / 100 * m_nInheritedPercent);", "clone current HP remains unscaled");
Contains(heroPas, "g_Config.boDiableHumanRun or ((TBaseObject(FBaseObject).m_btPermission > 9) and g_Config.boGMRunAll)", "hero path run-option mapping");
Contains(pathPas, "function TFindPath.FindPath1", "M2 engine path search entry point");
Contains(pathPas, "function TFindPath.FindPath2", "M2 engine prefilled-map entry point");
Contains(clientPas, "function TLegendMap.GetCost(X, Y, Direction: Integer): Integer", "client legend-map cost policy");
Contains(clientPas, "PlayScene.NewCanWalkEx_2(nX, nY)", "client exclude-monster collision mode");
Contains(clientPas, "PathWidth := PathSpace", "client path-space forwarding");

// Robot parsing and schedule behavior, including the source's one-shot minute latch.
Check(RobotAutoRun.TryParseLine("#AUTORUN NPC MIN 1 target", 100, out RobotAutoRunInfo? parsed) &&
      parsed is { Method: RobotAutoRunCommands.MinuteId, NumericParam1: 1, Param2: "target" },
    "ObjRobot parses the assigned autorun definition");
var due = RobotAutoRun.Evaluate(parsed! with { RunTick = 0 }, 60_001, DateTime.UnixEpoch, 1,
    hasRobotNpc: true, hasEnvironment: true, out bool jump);
Check(jump && due.RunTick == 60_001, "ObjRobot fires an elapsed minute interval");
var daily = new RobotAutoRunInfo
{
    RunCommand = RobotAutoRunCommands.NpcLabelJumpId,
    Method = RobotAutoRunCommands.RunOnDayId,
    Param1 = "9:30",
    Param2 = "daily"
};
daily = RobotAutoRun.Evaluate(daily, 1, new DateTime(2026, 12, 12, 9, 30, 0), 6, true, true, out jump);
Check(jump && daily.Status, "ObjRobot runs the daily schedule once at its configured minute");
daily = RobotAutoRun.Evaluate(daily, 2, new DateTime(2026, 12, 12, 9, 30, 30), 6, true, true, out jump);
Check(!jump && daily.Status, "ObjRobot keeps the daily schedule latched during the matching minute");

// Smart monster ability inheritance and home/target leash source rules.
var ability = TCopyMonAbilitySlice.FromMaster(1, 3, 5, 7, 9, 11, 13, 15, 17, 19,
    101, 102, 103, 104);
var clone = new TCopyMonAbilityRules(9) { InheritedPercent = 50 };
var scaled = clone.ApplyInheritedPercent(ability, ability);
Check(scaled.AC1 == 0 && scaled.AC2 == 2 && scaled.MaxHP == 52 && scaled.HP == 101,
    "ObjSmartMon inherits rounded maxima while leaving current HP unchanged");
var range = new TSmartMonsterRangeState(false, true, 5, 100, 200, 105, 195,
    false, true, 104, 204);
Check(!TSmartMonsterRules.IsOutsideHomeRange(range) && !TSmartMonsterRules.IsTargetOutsideHomeRange(range) &&
      TSmartMonsterRules.IsOutsideHomeRange(range with { CurrentX = 106 }) &&
      TSmartMonsterRules.IsTargetOutsideHomeRange(range with { TargetY = 206 }),
    "ObjSmartMon applies independent inclusive home and target range bounds");

// Hero pathfinder checks the actual production search and injected actor-aware collision contract.
var heroEnvironment = new HeroEnvironment(7, 7) { Walkable = (x, y) => (x, y) != (3, 3) };
using (var hero = new GameOfGeeM2.CSharp.M2Engine.HeroPathFinding.TFindPath(
           new HeroPathSettings { GmRunAll = true }))
{
    hero.BaseObject = new HeroActor(10, false);
    Point[]? route = hero.FindPath(heroEnvironment, 1, 3, 5, 3, run: false, flag: false);
    Check(route is { Length: > 0 } && route[0] == new Point(1, 3) && route[^1] == new Point(5, 3) &&
          route.All(point => point != new Point(3, 3)), "PathFind_Hero routes around blocked cells and preserves endpoints");
    Check(heroEnvironment.ActorWalkCalls.Count > 0 && heroEnvironment.ActorWalkCalls.All(call => call.AllowRun),
        "PathFind_Hero forwards the GM run-all option to actor walkability");
}

// M2 engine PathFind is a distinct assigned candidate, while PathFindClient wraps the
// Client-HGE PathFind candidate and supplies live host state to its collision callbacks.
var engineMap = new ProbeM2PathMap();
engineMap.SetOpenMap(4, 1);
PathPoint[]? engineRoute = engineMap.FindPathOnMap(3, 0);
Check(engineRoute is { Length: 4 } && engineRoute[0] == new PathPoint(0, 0) &&
      engineRoute[^1] == new PathPoint(3, 0), "M2Engine PathFind reconstructs the route from its prefilled map");

var clientHost = new ClientHost();
var clientMap = new ClientPathFinding.LegendMap(clientHost.NewCanWalk, clientHost.NewCanWalkIgnoringMonsters)
    { Width = 7, Height = 7 };
clientMap.FindPath(1, 1, 5, 5);
Check(clientMap.Path is { Length: > 1 } && clientMap.Path[0] == new System.Drawing.Point(1, 1) &&
      clientMap.Path[^1] == new System.Drawing.Point(5, 5) &&
      clientMap.Path.All(point => point.X != 3 || point.Y is < 1 or > 5),
    "Client-HGE PathFind candidate reaches the target without crossing a blocked column");

var m2Client = new M2ClientPathFinding.TLegendMap(clientHost);
m2Client.FindPath(1, 1, 5, 5);
Check(m2Client.Path is { Length: > 1 } && m2Client.Path[0] == new System.Drawing.Point(1, 1) &&
      m2Client.Path[^1] == new System.Drawing.Point(5, 5) &&
      m2Client.Path.All(point => point.X != 3 || point.Y is < 1 or > 5),
    "PathFindClient facade preserves route endpoints and injected collision policy");
m2Client.Stop();
Check(m2Client.FindCount == 0 && m2Client.BeginX == -1 && m2Client.PathMapArray.Length == 0,
    "PathFindClient Stop clears source-visible search state");

Console.WriteLine("Wave13 manifest task 063 Release checks passed.");

string Read(string name) => File.ReadAllText(Path.Combine(root, name));

void Contains(string text, string expected, string message) =>
    Check(text.Contains(expected, StringComparison.Ordinal), message);

sealed class ProbeM2PathMap : GameOfGeeM2.CSharp.M2Engine.TPathMap
{
    public void SetOpenMap(int width, int height)
    {
        Width = width;
        Height = height;
        GetCostFunc = (_, _, _, _, _) => 4;
        StartFind = true;
        PathMapArray = FillPathMap(0, 0, -1, -1, false, false);
    }
}

sealed record HeroActor(int Permission, bool InSafeZone) : IHeroPathActor;

sealed class HeroEnvironment(int width, int height) : IHeroPathEnvironment
{
    public Func<int, int, bool> Walkable { get; init; } = (_, _) => true;
    public List<(int X, int Y, bool AllowRun)> ActorWalkCalls { get; } = [];
    public int Width => width;
    public int Height => height;
    public bool CanWalkEx(int x, int y, bool pathFlag) => Walkable(x, y);
    public bool CanWalkEx(IHeroPathActor actor, int x, int y, bool allowRun)
    {
        ActorWalkCalls.Add((x, y, allowRun));
        return Walkable(x, y);
    }
}

sealed class ClientHost : M2ClientPathFinding.IM2ClientPathfindingHost
{
    public int MapWidth => 7;
    public int MapHeight => 7;
    public bool IsMounted => false;
    public bool HorseRun3GridEnabled => false;
    public bool NewCanWalk(int x, int y) => !(x == 3 && y is >= 1 and <= 5);
    public bool NewCanWalkIgnoringMonsters(int x, int y) => NewCanWalk(x, y);
}
