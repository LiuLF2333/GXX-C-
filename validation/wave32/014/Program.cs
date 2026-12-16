using GameOfGeeM2.CSharp.M2Engine;

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjFireDragon.pas"));
int monsterCountCheck = source.IndexOf("if UserEngine.m_MonObjectList.Count > 0 then", StringComparison.Ordinal);
int randomize = source.IndexOf("Randomize;", monsterCountCheck, StringComparison.Ordinal);
int randomSelection = source.IndexOf("K := Random(6);", randomize, StringComparison.Ordinal);
Check(monsterCountCheck >= 0 && randomize > monsterCountCheck && randomSelection > randomize,
    "Delphi reads the guard-list count before selecting a random ordinal");

var host = new TestHost([0, 0, 20_000, 20_001, 20_002]);
var dragon = new TFireDragon(host)
{
    NextHitTime = int.MaxValue
};
host.VisibleTarget = new TestTarget();

Check(dragon.AttackTarget(), "the boss proceeds after finding a visible target");
Check(host.MonsterListReads == 1, "the expired light sequence reads the monster list");
Check(host.RandomBounds.Count == 0,
    "an empty monster list does not consume a random number");
Console.WriteLine("Wave32/014 ObjFireDragon guard-selection checks passed.");

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

sealed class TestHost(IEnumerable<uint> ticks) : IObjFireDragonHost
{
    private readonly Queue<uint> _ticks = new(ticks);
    public int MonsterListReads { get; private set; }
    public List<int> RandomBounds { get; } = [];
    public IFireDragonTarget? VisibleTarget { get; set; }

    public uint GetTickCount() => _ticks.Count > 0 ? _ticks.Dequeue() :
        throw new InvalidOperationException("Unexpected tick read.");

    public int NextRandom(int exclusiveUpperBound)
    {
        RandomBounds.Add(exclusiveUpperBound);
        return 0;
    }

    public int GetNextDirection(int fromX, int fromY, int toX, int toY) => 0;
    public bool IsProperTarget(IFireDragonActor attacker, IFireDragonTarget target) => true;
    public IReadOnlyList<IFireDragonVisibleActor?> GetVisibleActors(IFireDragonActor owner) =>
        VisibleTarget is null ? Array.Empty<IFireDragonVisibleActor?>() : [new TestVisibleActor(VisibleTarget)];
    public IReadOnlyList<IFireDragonTarget?> GetMonsterObjects()
    {
        MonsterListReads++;
        return Array.Empty<IFireDragonTarget?>();
    }
    public IReadOnlyList<IFireDragonTarget?> GetMapBaseObjects(IFireDragonActor owner, int x, int y, int range) =>
        Array.Empty<IFireDragonTarget?>();
    public void SetTarget(IFireDragonActor owner, IFireDragonTarget target) { }
    public void SendMessage(IFireDragonTarget recipient, IFireDragonActor source, int message,
        int p1, int p2, int p3, int p4, string text) { }
    public void SendReferenceMessage(IFireDragonActor source, int message, int p1, int p2, int p3,
        object? reference, string text, int delay = 0) { }
    public void SendTargetReferenceMessage(IFireDragonTarget recipient, int message, int p1, int p2, int p3,
        object? reference, string text, int delay = 0) { }
    public void SendTargetMessage(IFireDragonTarget recipient, int message, int p1, int p2, int p3, int p4,
        string text, int delay = 0) { }
    public void SendAttackMessage(IFireDragonActor owner, int message, int direction, int x, int y) { }
    public void SendDelayMessage(IFireDragonActor owner, int message, int power, int packedPosition,
        int attackType, IFireDragonTarget target, string text, int delay) { }
    public void AddFireBurnEvent(IFireDragonActor owner, int x, int y, int eventType, int duration, int damage) { }
    public void SearchTarget(FireDragonMonster monster) { }
    public void SearchTarget(IFireDragonActor owner) { }
    public void ClearVisibleActors(IFireDragonActor owner) { }
    public void RunBase(IFireDragonActor actor) { }
    public void RecalculateBaseAbility(IFireDragonActor actor) { }
    public void LogException(string message) => throw new InvalidOperationException(message);
}

sealed class TestVisibleActor(IFireDragonTarget baseObject) : IFireDragonVisibleActor
{
    public IFireDragonTarget? BaseObject { get; } = baseObject;
}

sealed class TestTarget : IFireDragonTarget
{
    public int X => 1;
    public int Y => 1;
    public bool IsDead => false;
    public bool IsGhost => false;
    public object? Map => null;
    public void SendMessage(IFireDragonActor source, int message,
        int p1, int p2, int p3, int p4, string text) { }
}
