using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FireDragon.pas"));
string config = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Server.cfg"));
Check(delphi.Contains("abs(m_nCurrX - BaseObject.m_nCurrX) <= nViewRange", StringComparison.Ordinal) &&
      delphi.Contains("abs(m_nCurrY - BaseObject.m_nCurrY) <= nViewRange", StringComparison.Ordinal),
    "Delphi checks the wrapped signed coordinate difference with Abs");
Check(config.Contains("-$Q-", StringComparison.Ordinal),
    "the Win32 M2Server unit disables integer overflow checking");

var host = new Host();
var dragon = new FireDragonMonster(host)
{
    X = 0,
    Y = 0,
    NextHitTime = int.MaxValue
};
host.VisibleTarget = new Target { X = int.MinValue, Y = 0 };

Check(dragon.AttackTarget(),
    "Delphi unchecked Abs(Int32.MinValue) remains Int32.MinValue and passes the <= range comparison");
Check(host.LoggedExceptions == 0,
    "the Int32.MinValue coordinate edge does not throw in the managed FireDragon slice");

Console.WriteLine("FireDragon unchecked coordinate Abs parity checks passed.");

sealed class Host : IFireDragonHost
{
    public IFireDragonTarget? VisibleTarget { get; set; }
    public int LoggedExceptions { get; private set; }
    public uint GetTickCount() => 100;
    public int NextRandom(int exclusiveUpperBound) => 0;
    public int GetNextDirection(int fromX, int fromY, int toX, int toY) => 0;
    public bool IsProperTarget(IFireDragonActor attacker, IFireDragonTarget target) => true;
    public IReadOnlyList<IFireDragonVisibleActor?> GetVisibleActors(IFireDragonActor owner) =>
        VisibleTarget is null ? [] : [new VisibleActor(VisibleTarget)];
    public IReadOnlyList<IFireDragonTarget?> GetMonsterObjects() => [];
    public IReadOnlyList<IFireDragonTarget?> GetMapBaseObjects(IFireDragonActor owner, int x, int y, int range) => [];
    public void SetTarget(IFireDragonActor owner, IFireDragonTarget target) { }
    public void SendMessage(IFireDragonTarget recipient, IFireDragonActor source, int message,
        int p1, int p2, int p3, int p4, string text) { }
    public void SendReferenceMessage(IFireDragonActor source, int message, int p1, int p2, int p3,
        object? reference, string text, int delay = 0) { }
    public void SendAttackMessage(IFireDragonActor owner, int message, int direction, int x, int y) { }
    public void SendDelayMessage(IFireDragonActor owner, int message, int power, int packedPosition,
        int attackType, IFireDragonTarget target, string text, int delay) { }
    public void AddFireBurnEvent(IFireDragonActor owner, int x, int y, int eventType, int duration, int damage) { }
    public void SearchTarget(FireDragonMonster monster) { }
    public void ClearVisibleActors(IFireDragonActor owner) { }
    public void RunBase(IFireDragonActor actor) { }
    public void RecalculateBaseAbility(IFireDragonActor actor) { }
    public void LogException(string message) => LoggedExceptions++;
}

sealed class VisibleActor(IFireDragonTarget target) : IFireDragonVisibleActor
{
    public IFireDragonTarget? BaseObject { get; } = target;
}

sealed class Target : IFireDragonTarget
{
    public int X { get; init; }
    public int Y { get; init; }
    public bool IsDead => false;
    public bool IsGhost => false;
    public object? Map => null;
    public void SendMessage(IFireDragonActor source, int message, int p1, int p2, int p3, int p4, string text) { }
}
