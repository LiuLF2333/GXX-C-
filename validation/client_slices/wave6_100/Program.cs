using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static RunTile Step(int direction, int x, int y)
{
    Check(direction == 3, "direction callback result forwarded");
    return new RunTile(x + 1, y + 1);
}

var events = new List<string>();
bool CanWalk(int x, int y)
{
    events.Add($"walk:{x},{y}");
    return true;
}

Check(PlaySceneRunPolicy.CanRun(1, 2, 8, 9, false, true,
        (sx, sy, ex, ey) => { events.Add($"dir:{sx},{sy}->{ex},{ey}"); return 3; },
        (dir, x, y) => { events.Add($"step:{x},{y}"); return Step(dir, x, y); }, CanWalk),
    "ordinary CanRun accepted");
Check(events.SequenceEqual(new[] { "dir:1,2->8,9", "step:1,2", "walk:2,3", "walk:8,9" }),
    "CanRun callback order and short path");

events.Clear();
Check(PlaySceneRunPolicy.CanRun(1, 2, 8, 9, true, true,
        (_, _, _, _) => 3,
        (dir, x, y) => { events.Add($"step:{x},{y}"); return Step(dir, x, y); }, CanWalk),
    "mounted three-grid CanRun accepted");
Check(events.SequenceEqual(new[] { "step:1,2", "walk:2,3", "walk:8,9", "step:2,3", "walk:3,4" }),
    "three-grid second tile is checked after endpoint");

events.Clear();
Check(!PlaySceneRunPolicy.CanRun(1, 2, 8, 9, true, true,
        (_, _, _, _) => 3, Step, (x, y) => { events.Add($"walk:{x},{y}"); return false; }),
    "first tile rejection stops CanRun");
Check(events.SequenceEqual(new[] { "walk:2,3" }), "CanRun short-circuits endpoint and later step");

events.Clear();
Check(PlaySceneRunPolicy.NewCanRun(1, 2, 8, 9,
        (_, _, _, _) => 3, Step, (x, y) => { events.Add($"new:{x},{y}"); return true; }),
    "NewCanRun accepts first and destination");
Check(events.SequenceEqual(new[] { "new:2,3", "new:8,9" }),
    "NewCanRun ignores horse extension and checks only first plus destination");

events.Clear();
Check(PlaySceneRunPolicy.CanHorseRun(1, 2, 8, 9,
        (_, _, _, _) => 3, Step,
        (x, y) => { events.Add($"map:{x},{y}"); return true; },
        (x, y) => { events.Add($"walk:{x},{y}"); return true; }),
    "CanHorseRun accepts three validated locations");
Check(events.SequenceEqual(new[] { "map:2,3", "walk:2,3", "map:3,4", "walk:3,4", "map:8,9", "walk:8,9" }),
    "CanHorseRun preserves explicit map then walk check order");

events.Clear();
Check(!PlaySceneRunPolicy.CanHorseRun(1, 2, 8, 9,
        (_, _, _, _) => 3, Step,
        (x, y) => { events.Add($"map:{x},{y}"); return false; },
        (x, y) => { events.Add($"walk:{x},{y}"); return true; }),
    "CanHorseRun rejects a map-blocked intermediate");
Check(events.SequenceEqual(new[] { "map:2,3" }), "map rejection short-circuits remaining checks");

Console.WriteLine("PlayScene run policy checks passed.");
