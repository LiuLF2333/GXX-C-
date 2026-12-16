using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FireDragon.pas"));
int start = source.IndexOf("procedure TFireDragonGuard.Run;", StringComparison.Ordinal);
Check(start >= 0, "Delphi guard Run procedure exists");
int end = source.IndexOf("end;\r\n\r\nend.", start, StringComparison.Ordinal);
if (end < 0) end = source.IndexOf("end;\n\nend.", start, StringComparison.Ordinal);
Check(end > start, "Delphi guard Run procedure end exists");
string runSource = source[start..end];
int inherited = runSource.LastIndexOf("inherited;", StringComparison.OrdinalIgnoreCase);
int exception = runSource.IndexOf("except", StringComparison.OrdinalIgnoreCase);
Check(inherited >= 0 && exception > inherited,
    "Delphi invokes inherited Run inside the try body before the exception handler");
Check(runSource.IndexOf("inherited;", exception, StringComparison.OrdinalIgnoreCase) < 0,
    "Delphi exception handler does not invoke inherited Run a second time");

var tickFailureHost = new Host { ThrowOnTick = true };
var tickFailureGuard = new FireDragonGuard(tickFailureHost);
tickFailureGuard.Run();
Check(tickFailureHost.BaseRuns == 0,
    "an exception before the Delphi inherited call does not invoke base Run");
Check(tickFailureHost.LoggedExceptions == 1, "the caught run failure is logged once");

var baseFailureHost = new Host { ThrowOnBase = true };
var baseFailureGuard = new FireDragonGuard(baseFailureHost);
baseFailureGuard.Run();
Check(baseFailureHost.BaseRuns == 1,
    "an exception from the inherited call is logged without retrying the base call");
Check(baseFailureHost.LoggedExceptions == 1, "the inherited failure is logged once");

var normalHost = new Host();
var normalGuard = new FireDragonGuard(normalHost);
normalGuard.Run();
Check(normalHost.BaseRuns == 1, "a normal guard tick invokes base Run once");

Console.WriteLine("FireDragon guard Run exception-dispatch checks passed.");

sealed class Host : IFireDragonHost
{
    public bool ThrowOnTick { get; init; }
    public bool ThrowOnBase { get; init; }
    public int BaseRuns { get; private set; }
    public int LoggedExceptions { get; private set; }

    public uint GetTickCount() => ThrowOnTick ? throw new InvalidOperationException("tick") : 10u;
    public int NextRandom(int exclusiveUpperBound) => 0;
    public int GetNextDirection(int fromX, int fromY, int toX, int toY) => 0;
    public bool IsProperTarget(IFireDragonActor attacker, IFireDragonTarget target) => true;
    public IReadOnlyList<IFireDragonVisibleActor?> GetVisibleActors(IFireDragonActor owner) => [];
    public IReadOnlyList<IFireDragonTarget?> GetMonsterObjects() => [];
    public IReadOnlyList<IFireDragonTarget?> GetMapBaseObjects(IFireDragonActor owner, int x, int y, int range) => [];
    public void SetTarget(IFireDragonActor owner, IFireDragonTarget target) { }
    public void SendMessage(IFireDragonTarget recipient, IFireDragonActor source, int message, int p1, int p2, int p3, int p4, string text) { }
    public void SendReferenceMessage(IFireDragonActor source, int message, int p1, int p2, int p3, object? reference, string text, int delay = 0) { }
    public void SendAttackMessage(IFireDragonActor owner, int message, int direction, int x, int y) { }
    public void SendDelayMessage(IFireDragonActor owner, int message, int power, int packedPosition, int attackType, IFireDragonTarget target, string text, int delay) { }
    public void AddFireBurnEvent(IFireDragonActor owner, int x, int y, int eventType, int duration, int damage) { }
    public void SearchTarget(FireDragonMonster monster) { }
    public void ClearVisibleActors(IFireDragonActor owner) { }
    public void RunBase(IFireDragonActor actor)
    {
        BaseRuns++;
        if (ThrowOnBase) throw new InvalidOperationException("base");
    }
    public void RecalculateBaseAbility(IFireDragonActor actor) { }
    public void LogException(string message) => LoggedExceptions++;
}
