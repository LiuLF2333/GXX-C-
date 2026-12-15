using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var oldMonster = new object();
var master = new object();
var clone = new object();

var host = new TestHost { Created = null };
Check(MonsterClonePolicy.MakeClone(host, "map", 12, 34, "wolf", oldMonster) is null, "missing monster returns nil");
Check(host.Calls.SequenceEqual(new[] { "regen:map:12:34:wolf" }), "nil creation performs no source reads/copies");

host = new TestHost { Created = clone, Master = null };
Check(ReferenceEquals(MonsterClonePolicy.MakeClone(host, "map", 12, 34, "wolf", oldMonster), clone), "valid clone returned");
var expected = new List<string> { "regen:map:12:34:wolf" };
expected.AddRange(new[]
{
    "copy:Master", "copy:MasterRoyaltyStartTick", "copy:MasterRoyaltyTime", "copy:SlaveMakeLevel",
    "copy:SlaveExpLevel", "copy:ChangeAbilityEnabled", "copy:ChangeAbility", "copy:BabyType",
    "copy:BabyAttributePlusValues", "recalculate", "refresh-name-color", "get-master",
    "copy:WorldAbility", "copy:StatusTimeArray", "copy:TargetCreature", "copy:TargetFocusTick",
    "copy:LastHitter", "copy:LastHitterTick", "copy:Direction"
});
Check(host.Calls.SequenceEqual(expected), "ordered clone setup with no-owner branch");

host = new TestHost { Created = clone, Master = master };
_ = MonsterClonePolicy.MakeClone(host, "map", 1, 2, "wolf", oldMonster);
int addSlave = host.Calls.IndexOf("add-slave");
Check(addSlave > host.Calls.IndexOf("refresh-name-color") && addSlave < host.Calls.IndexOf("copy:WorldAbility"), "owner list insertion order");
Check(ReferenceEquals(host.AddedMaster, master) && ReferenceEquals(host.AddedSlave, clone), "master receives clone");

host = new TestHost { Created = null };
Check(MonsterClonePolicy.MakeClone(host, "map", 0, 0, "wolf", null) is null, "nil source allowed when engine lookup misses");

host = new TestHost { Created = clone };
bool nullSourceFailed = false;
try { MonsterClonePolicy.MakeClone(host, "map", 0, 0, "wolf", null); }
catch (ArgumentNullException) { nullSourceFailed = true; }
Check(nullSourceFailed, "nil old monster fails only after a clone is created");
Check(host.Calls.SequenceEqual(new[] { "regen:map:0:0:wolf", "copy:Master" }), "nil old monster preserves partial call order");

host = new TestHost { Created = clone, ThrowOn = MonsterCloneField.ChangeAbility };
bool copyFailed = false;
try { MonsterClonePolicy.MakeClone(host, "map", 0, 0, "wolf", oldMonster); }
catch (InvalidOperationException e) when (e.Message == "copy failed") { copyFailed = true; }
Check(copyFailed, "copy failure propagates");
Check(host.Calls.TakeLast(1).SequenceEqual(new[] { "copy:ChangeAbility" }), "copy stops immediately on adapter failure");
Check(!host.Calls.Contains("recalculate") && !host.Calls.Contains("refresh-name-color"), "failed copy has no later effects");

host = new TestHost { ThrowOnCreate = true };
bool createFailed = false;
try { MonsterClonePolicy.MakeClone(host, "map", 0, 0, "wolf", oldMonster); }
catch (InvalidOperationException e) when (e.Message == "create failed") { createFailed = true; }
Check(createFailed && host.Calls.Count == 1, "creation failure propagates without copy calls");

Console.WriteLine("Monster clone policy checks passed.");

sealed class TestHost : IMonsterCloneHost
{
    public object? Created { get; init; } = new object();
    public object? Master { get; init; }
    public MonsterCloneField? ThrowOn { get; init; }
    public bool ThrowOnCreate { get; init; }
    public List<string> Calls { get; } = new();
    public object? AddedMaster { get; private set; }
    public object? AddedSlave { get; private set; }

    public object? RegenMonsterByName(string mapName, int x, int y, string monsterName)
    {
        Calls.Add($"regen:{mapName}:{x}:{y}:{monsterName}");
        if (ThrowOnCreate) throw new InvalidOperationException("create failed");
        return Created;
    }

    public void CopyField(object oldMonster, object clone, MonsterCloneField field)
    {
        Calls.Add("copy:" + field);
        ArgumentNullException.ThrowIfNull(oldMonster);
        if (ThrowOn == field) throw new InvalidOperationException("copy failed");
    }

    public void CopyBabyAttributePlusValues(object oldMonster, object clone)
    {
        Calls.Add("copy:BabyAttributePlusValues");
        ArgumentNullException.ThrowIfNull(oldMonster);
    }

    public void RecalculateAbilities(object clone) => Calls.Add("recalculate");
    public void RefreshNameColor(object clone) => Calls.Add("refresh-name-color");

    public object? GetMaster(object oldMonster)
    {
        ArgumentNullException.ThrowIfNull(oldMonster);
        Calls.Add("get-master");
        return Master;
    }

    public void AddSlave(object master, object clone)
    {
        Calls.Add("add-slave");
        AddedMaster = master;
        AddedSlave = clone;
    }
}
