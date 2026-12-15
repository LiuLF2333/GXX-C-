using GameOfGeeM2.CSharp.M2Engine.HeroPathFinding;
using System.Drawing;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// The source uses directions 0..7 as a stable neighbor enumeration order:
// up, up-right, right, down-right, down, down-left, left, up-left.
Check(HeroPathTiePolicy.DirectionOffset(0) == (0, -1), "direction 0 is up");
Check(HeroPathTiePolicy.DirectionOffset(1) == (1, -1), "direction 1 is up-right");
Check(HeroPathTiePolicy.DirectionOffset(2) == (1, 0), "direction 2 is right");
Check(HeroPathTiePolicy.DirectionOffset(3) == (1, 1), "direction 3 is down-right");
Check(HeroPathTiePolicy.DirectionOffset(4) == (0, 1), "direction 4 is down");
Check(HeroPathTiePolicy.DirectionOffset(5) == (-1, 1), "direction 5 is down-left");
Check(HeroPathTiePolicy.DirectionOffset(6) == (-1, 0), "direction 6 is left");
Check(HeroPathTiePolicy.DirectionOffset(7) == (-1, -1), "direction 7 is up-left");
Check(HeroPathTiePolicy.DirectionOffset(8) == (0, -1), "movement direction is masked to low three bits");

// Expand one center cell: all candidates preserve source direction order; diagonal movement
// costs six while orthogonal movement costs four (GetCost's 4 + (4 shr 1) rule).
var openMap = new MapHost(5, 5) { DiagonalCost = 6, OrthogonalCost = 4 };
var root = new HeroPathCandidate(2, 2, 0, 0);
var firstLayer = HeroPathTiePolicy.AdvanceWave([root], openMap);
Check(firstLayer.Finalized.SequenceEqual([root]), "the seed is finalized first");
Check(firstLayer.NextWave.Select(c => c.Direction).SequenceEqual(Enumerable.Range(0, 8)), "neighbor ties retain direction insertion order");
Check(firstLayer.NextWaveMinimumCost == 4, "TWave MinCost retains the minimum candidate cost");
Check(firstLayer.NextWave.Select(c => c.Cost).SequenceEqual([4, 6, 4, 6, 4, 6, 4, 6]), "diagonal cost follows source 1.5 multiplier");
Check(firstLayer.NextWave.Select(c => (c.X, c.Y)).SequenceEqual(
    [(2,1), (3,1), (3,2), (3,3), (2,3), (1,3), (1,2), (1,1)]), "candidate coordinates follow source direction order");

// If two queued candidates tie for the same tile, the first candidate wins because
// Distance is assigned immediately before the later queue entry is considered.
var tiedHost = new MapHost(8, 8) { BlockAllNeighbors = true };
var tieA = new HeroPathCandidate(4, 4, 4, 1);
var tieB = new HeroPathCandidate(4, 4, 4, 6);
var tieResult = HeroPathTiePolicy.AdvanceWave([tieA, tieB], tiedHost);
Check(tieResult.Finalized.SequenceEqual([tieA]), "first inserted equal-cost candidate claims a duplicated destination");
Check(tiedHost.Parents[(4, 4)] == 1, "the first candidate's predecessor direction is retained");

// A higher-cost queued candidate is reduced and deferred in place; finalized nodes
// append their children immediately after earlier deferred nodes, just like TWave.Add.
var interleaveHost = new MapHost(8, 8) { BlockAllNeighbors = true };
var expensive = new HeroPathCandidate(3, 3, 6, 3);
var cheap1 = new HeroPathCandidate(4, 4, 4, 2);
var cheap2 = new HeroPathCandidate(5, 5, 4, 4);
var interleaved = HeroPathTiePolicy.AdvanceWave([expensive, cheap1, cheap2], interleaveHost);
Check(interleaved.Finalized.SequenceEqual([cheap1, cheap2]), "minimum-cost candidates finalize in old-wave order");
Check(interleaved.NextWave.SequenceEqual([expensive with { Cost = 2 }]), "residual-cost node keeps its position before later wave additions");
Check(interleaved.NextWaveMinimumCost == 2, "reduced candidate updates the next wave minimum");

// Navigation cost is the required host callback and is consulted before bounds/visited checks.
// From (0,0), the map rejects off-map candidates via IsInside and one in-bounds tile via cost -1.
var edgeHost = new MapHost(3, 3)
{
    Blocked = (x, y, _) => (x, y) == (1, 1)
};
var edgeResult = HeroPathTiePolicy.AdvanceWave([new HeroPathCandidate(0, 0, 0, 0)], edgeHost);
Check(edgeResult.NextWave.Select(c => c.Direction).SequenceEqual([2, 4]), "bounds and blocked candidates are excluded without perturbing remaining tie order");
Check(edgeHost.CostCalls.Count == 8, "the navigation callback sees all eight source candidates, including off-map positions");
Check(edgeHost.CostCalls[0] == (-0, -1, 0) && edgeHost.CostCalls[1] == (1, -1, 1), "off-map coordinates reach the host cost guard before bounds filtering");

// Duplicate visited cells are discarded before finalization; blocked GetCost values never enter a wave.
var visitedHost = new MapHost(5, 5) { BlockAllNeighbors = true };
visitedHost.Visited.Add((1, 1));
var visitedResult = HeroPathTiePolicy.AdvanceWave([new HeroPathCandidate(1, 1, 4, 2)], visitedHost);
Check(visitedResult.Finalized.Count == 0 && visitedResult.NextWave.Count == 0, "already-visited candidates do not overwrite path direction or expand");

// Source uses `if (++nLoopCount >= 2000) Break`, so at most 1999 candidates are processed.
var limitHost = new MapHost(1, 1) { BlockAllNeighbors = true };
var hugeWave = Enumerable.Range(0, 2000).Select(i => new HeroPathCandidate(i, 0, 0, 0)).ToArray();
var limited = HeroPathTiePolicy.AdvanceWave(hugeWave, limitHost);
Check(limited.Finalized.Count == 1999 && limited.Stopped, "wave candidate cap matches the 1999-node source boundary");

// Core tie semantics were already preserved in PathFind_Hero.cs. Compare this isolated
// selection policy against that core on concrete maps rather than claiming a new heuristic.
// Include a symmetric equal-cost detour, an edge start, and a blocked target.
var scenarios = new[]
{
    new Scenario(7, 7, (3, 3), (5, 4), []),
    new Scenario(7, 7, (1, 3), (5, 3), [(3, 2), (3, 3), (3, 4)]),
    new Scenario(5, 5, (0, 0), (4, 4), [(1, 1)]),
    new Scenario(5, 5, (2, 2), (4, 4), [(4, 4)])
};
foreach (Scenario scenario in scenarios)
{
    var isolated = new DifferentialHost(scenario);
    IReadOnlyList<HeroPathCandidate> wave = [new(scenario.Start.X, scenario.Start.Y, 0, 0)];
    for (int i = 0; i < 1999 && wave.Count > 0; i++)
    {
        HeroPathWaveAdvance layer = HeroPathTiePolicy.AdvanceWave(wave, isolated);
        wave = layer.NextWave;
        if (layer.Stopped) break;
    }

    var staged = new ProbeMap(scenario);
    PathMapCell[,]? stagedMap = staged.Build();
    Check(stagedMap is not null, "valid map produces a staged path map");
    for (int y = 0; y < scenario.Height; y++)
    {
        for (int x = 0; x < scenario.Width; x++)
        {
            var point = (x, y);
            int isolatedDistance = isolated.Distances.GetValueOrDefault(point, -1);
            Check(stagedMap![y, x].Distance == isolatedDistance,
                $"differential distance at ({x},{y}) in {scenario.Start}->{scenario.Target}");
            if (isolatedDistance > 0)
                Check(stagedMap[y, x].Direction == isolated.Directions[point],
                    $"differential tie parent direction at ({x},{y}) in {scenario.Start}->{scenario.Target}");
        }
    }
}

Console.WriteLine("HeroPathTiePolicy differential behavior checks passed.");

// Exercise the Hero-specific production entry point, including its actor and global
// walkability rules, reconstructed map-coordinate paths, and run compaction.
var heroEnvironment = new HeroEnvironment(7, 7)
{
    Walkable = (x, y) => (x, y) != (3, 3)
};
var heroActor = new HeroActor(Permission: 10, InSafeZone: false);
using (var hero = new TFindPath(new HeroPathSettings { GmRunAll = true }))
{
    hero.BaseObject = heroActor;
    Point[]? heroPath = hero.FindPath(heroEnvironment, 1, 3, 5, 3, run: false, flag: false);
    Check(heroPath is { Length: > 0 }, "Hero TFindPath returns a route through the real search algorithm");
    Check(heroPath![0] == new Point(1, 3) && heroPath[^1] == new Point(5, 3),
        "reconstructed Hero path includes map-coordinate start and target");
    Check(heroPath.All(point => point != new Point(3, 3)), "Hero path respects the environment obstacle");
    Check(heroPath.Zip(heroPath.Skip(1), (from, to) =>
            Math.Abs(from.X - to.X) <= 1 && Math.Abs(from.Y - to.Y) <= 1 && from != to).All(isStep => isStep),
        "every reconstructed Hero path edge is one of the eight legal neighbor steps");
    Check(heroEnvironment.ActorWalkCalls.Count > 0 && heroEnvironment.ActorWalkCalls.All(call => call.AllowRun),
        "GM run-all rule is passed to actor-aware collision checks");

    Point[]? compressed = hero.FindPath(heroEnvironment, 0, 0, 6, 0, run: true, flag: false);
    Check(compressed is { Length: > 0 and < 6 } && compressed[^1] == new Point(6, 0),
        "run path compaction drops the start, reduces a straight walk, and retains its destination");
    Check(compressed!.All(point => point.Y == 0 && point.X > 0), "run path points remain on the traversed line");

    Point[]? flagPath = hero.FindPath(heroEnvironment, 1, 1, 2, 1, run: false, flag: true);
    Check(flagPath is { Length: 2 } && flagPath[^1] == new Point(2, 1),
        "path-flag mode also produces a concrete Hero route");
    Check(heroEnvironment.FlagWalkCalls.Contains((2, 1, true)) &&
          heroEnvironment.ActorWalkCalls.All(call => call.AllowRun),
        "path-flag collision uses the coordinate-only environment overload");
    Check(hero.FindPath(heroEnvironment, 1, 1, 2, 1, flag: false),
        "Hero boolean overload reports a reachable route");
}

var safeEnvironment = new HeroEnvironment(3, 3) { Walkable = (_, _) => false };
using (var safeHero = new TFindPath(new HeroPathSettings { SafeAreaLimited = true }))
{
    safeHero.BaseObject = new HeroActor(Permission: 0, InSafeZone: true);
    Point[]? safePath = safeHero.FindPath(safeEnvironment, 0, 0, 1, 0, run: false, flag: false);
    Check(safePath is { Length: 2 } && safePath[^1] == new Point(1, 0),
        "safe-area override preserves the source rule for actor-aware walkability");
}

var runDisabledEnvironment = new HeroEnvironment(3, 3);
using (var runDisabledHero = new TFindPath(new HeroPathSettings { DisableHumanRun = true }))
{
    runDisabledHero.BaseObject = new HeroActor(Permission: 0, InSafeZone: false);
    Check(runDisabledHero.FindPath(runDisabledEnvironment, 0, 0, 1, 0, run: false, flag: false) is { Length: 2 },
        "ordinary actor route remains available when human run is disabled");
    Check(runDisabledEnvironment.ActorWalkCalls.Count > 0 && runDisabledEnvironment.ActorWalkCalls.All(call => call.AllowRun),
        "disable-human-run option is forwarded with the source's Boolean meaning");
}

var blockedEnvironment = new HeroEnvironment(3, 3) { Walkable = (_, _) => false };
using (var blockedHero = new TFindPath())
{
    blockedHero.BaseObject = new HeroActor(Permission: 0, InSafeZone: false);
    Check(blockedHero.FindPath(blockedEnvironment, 0, 0, 2, 2, run: false, flag: false) is null,
        "unreachable destination returns null from the real Hero path search");
    Check(!blockedHero.FindPath(blockedEnvironment, 0, 0, 2, 2, flag: false),
        "Hero boolean overload reports an unreachable destination");
}

Console.WriteLine("PathFind_Hero end-to-end checks passed.");

sealed record Scenario(int Width, int Height, (int X, int Y) Start, (int X, int Y) Target,
    HashSet<(int X, int Y)> Blocked);

sealed class DifferentialHost(Scenario scenario) : IHeroPathTiePolicyHost
{
    public bool SearchActive => true;
    public Dictionary<(int X, int Y), int> Distances { get; } = [];
    public Dictionary<(int X, int Y), int> Directions { get; } = [];
    public bool IsInside(int x, int y) => (uint)x < (uint)scenario.Width && (uint)y < (uint)scenario.Height;
    public bool IsVisited(int x, int y) => Distances.ContainsKey((x, y));
    public int GetCost(int x, int y, int direction) => !IsInside(x, y) || scenario.Blocked.Contains((x, y))
        ? -1 : (direction & 1) == 1 ? 6 : 4;
    public bool MarkVisited(HeroPathCandidate candidate)
    {
        var point = (candidate.X, candidate.Y);
        if (point == scenario.Start) Distances[point] = 0;
        else
        {
            int previousX = candidate.X - HeroPathTiePolicy.DirToDx(candidate.Direction);
            int previousY = candidate.Y - HeroPathTiePolicy.DirToDy(candidate.Direction);
            Distances[point] = Distances[(previousX, previousY)] + 1;
        }
        Directions[point] = candidate.Direction;
        return point == scenario.Target;
    }
}

sealed class ProbeMap : TPathMap
{
    private readonly Scenario _scenario;
    public ProbeMap(Scenario scenario)
    {
        _scenario = scenario;
        Width = scenario.Width;
        Height = scenario.Height;
        StartFind = true;
    }
    public PathMapCell[,]? Build() => FillPathMap(_scenario.Start.X, _scenario.Start.Y,
        _scenario.Target.X, _scenario.Target.Y, flag: false);
    protected override int GetCost(int x, int y, int direction, bool flag) =>
        (uint)x >= (uint)_scenario.Width || (uint)y >= (uint)_scenario.Height || _scenario.Blocked.Contains((x, y))
            ? -1 : (direction & 1) == 1 ? 6 : 4;
}

sealed class MapHost(int width, int height) : IHeroPathTiePolicyHost
{
    public bool SearchActive { get; set; } = true;
    public int OrthogonalCost { get; init; } = 4;
    public int DiagonalCost { get; init; } = 6;
    public bool BlockAllNeighbors { get; init; }
    public Func<int, int, int, bool>? Blocked { get; init; }
    public HashSet<(int X, int Y)> Visited { get; } = [];
    public Dictionary<(int X, int Y), int> Parents { get; } = [];
    public List<(int X, int Y, int Direction)> CostCalls { get; } = [];

    public int GetCost(int x, int y, int direction)
    {
        CostCalls.Add((x, y, direction));
        if (Blocked?.Invoke(x, y, direction) == true || BlockAllNeighbors) return -1;
        return ((direction & 1) == 1) ? DiagonalCost : OrthogonalCost;
    }

    public bool IsInside(int x, int y) => (uint)x < (uint)width && (uint)y < (uint)height;
    public bool IsVisited(int x, int y) => Visited.Contains((x, y));

    public bool MarkVisited(HeroPathCandidate candidate)
    {
        Visited.Add((candidate.X, candidate.Y));
        Parents[(candidate.X, candidate.Y)] = candidate.Direction;
        return false;
    }
}

sealed record HeroActor(int Permission, bool InSafeZone) : IHeroPathActor;

sealed class HeroEnvironment(int width, int height) : IHeroPathEnvironment
{
    public int Width { get; } = width;
    public int Height { get; } = height;
    public Func<int, int, bool> Walkable { get; init; } = (_, _) => true;
    public List<(int X, int Y, bool PathFlag)> FlagWalkCalls { get; } = [];
    public List<(int X, int Y, bool AllowRun)> ActorWalkCalls { get; } = [];

    public bool CanWalkEx(int x, int y, bool pathFlag)
    {
        FlagWalkCalls.Add((x, y, pathFlag));
        return Walkable(x, y);
    }

    public bool CanWalkEx(IHeroPathActor actor, int x, int y, bool allowRun)
    {
        ActorWalkCalls.Add((x, y, allowRun));
        return Walkable(x, y);
    }
}
