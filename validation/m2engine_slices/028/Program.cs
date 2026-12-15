using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

// Malformed value follows StrToInt64Def(..., 0); first operator character alone is used.
var invalidNumber = new FakeRuntime(42) { LogGameGoldChanges = true };
NpcActionCommandPolicy.ExecuteGameGold(new GameGoldActionArguments("=ignored", "not-a-number", "GAMEGOLD = not-a-number"), invalidNumber);
Assert(invalidNumber.Value == 0, "invalid integer defaults to zero and '=' assigns");
AssertSequence(invalidNumber.Calls, "read", "set:0", "changed", "log:Gold:Greeter:0:42:[open]GAMEGOLD = not-a-number");

// Empty operator and a negative value report script errors and return before update/log calls.
var emptyOperator = new FakeRuntime(17) { LogGameGoldChanges = true };
NpcActionCommandPolicy.ExecuteGameGold(new GameGoldActionArguments("", "10", "cmd"), emptyOperator);
AssertSequence(emptyOperator.Calls, "read", "error");
Assert(emptyOperator.Value == 17, "empty operator keeps current value");
var negative = new FakeRuntime(17) { LogGameGoldChanges = true };
NpcActionCommandPolicy.ExecuteGameGold(new GameGoldActionArguments("+", "-1", "cmd"), negative);
AssertSequence(negative.Calls, "read", "error");
Assert(negative.Value == 17, "negative amount returns before update");

// Minus floors at zero; notification happens after assignment, then optional log.
var subtract = new FakeRuntime(12) { LogGameGoldChanges = true };
NpcActionCommandPolicy.ExecuteGameGold(new GameGoldActionArguments("-suffix", "99", "TAKE 99"), subtract);
Assert(subtract.Value == 0, "subtraction floor");
AssertSequence(subtract.Calls, "read", "set:0", "changed", "log:Gold:Greeter:0:12:[open]TAKE 99");

// Plus saturates to UInt32 max. The > max input is clamped before applying it.
var add = new FakeRuntime(uint.MaxValue - 4) { LogGameGoldChanges = false };
NpcActionCommandPolicy.ExecuteGameGold(new GameGoldActionArguments("+", "5000000000", "add"), add);
Assert(add.Value == uint.MaxValue, "positive overflow clamp");
AssertSequence(add.Calls, "read", "set:4294967295", "changed");

// No operation for unsupported operator and unchanged assignments do not notify.
var unknown = new FakeRuntime(50) { LogGameGoldChanges = true };
NpcActionCommandPolicy.ExecuteGameGold(new GameGoldActionArguments("x", "20", "ignored"), unknown);
AssertSequence(unknown.Calls, "read");
var unchanged = new FakeRuntime(50) { LogGameGoldChanges = true };
NpcActionCommandPolicy.ExecuteGameGold(new GameGoldActionArguments("=", "50", "same"), unchanged);
AssertSequence(unchanged.Calls, "read");

Console.WriteLine("NpcAction GameGold policy checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

static void AssertSequence(IReadOnlyList<string> actual, params string[] expected)
{
    if (!actual.SequenceEqual(expected))
        throw new Exception($"Expected [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}]");
}

sealed class FakeRuntime(uint initial) : IGameGoldActionRuntime
{
    public uint Value { get; private set; } = initial;
    public bool LogGameGoldChanges { get; init; }
    public string NpcName => "Greeter";
    public string NpcLastLabel => "open";
    public string GameGoldName => "Gold";
    public List<string> Calls { get; } = new();

    public uint CurrentGameGold { get { Calls.Add("read"); return Value; } }
    public void ScriptActionError() => Calls.Add("error");
    public void SetGameGold(uint value) { Value = value; Calls.Add("set:" + value); }
    public void GameGoldChanged() => Calls.Add("changed");
    public void AddGameGoldChangeLog(string currencyName, string npcName, uint newValue, uint oldValue, string commandDescription)
        => Calls.Add($"log:{currencyName}:{npcName}:{newValue}:{oldValue}:{commandDescription}");
}

