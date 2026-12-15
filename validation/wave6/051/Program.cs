using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

var host = new Host();
var player = new Player("dstA", "dstB", "");
var broke = false;
NpcReturnPolicy.Execute(host, player, new NpcReturnAction("RETURN  first, second\tthird  "), () => broke = true);
Check(host.Resolved.SequenceEqual(new[] { "first", "second", "third" }), "tokens skip leading/repeated separators");
Check(host.Assignments.SequenceEqual(new[] { "dstA=first:11", "dstB=second:22" }), "return slots receive values in source order");
Check(host.Errors.Count == 0 && broke, "successful return marks branch break");

host = new Host { FailName = "bad" };
player = new Player("bad", "ok", "");
broke = false;
NpcReturnPolicy.Execute(host, player, new NpcReturnAction("RETURN one,two"), () => broke = true);
Check(host.Errors.Count == 1 && host.Errors[0] == "RETURN one,two" && host.Assignments.Count == 2,
    "failed assignment reports source command and processing continues");
Check(broke, "failed assignment still breaks after processing");

host = new Host();
player = new Player("only", "second");
bool rangeThrown = false;
try { NpcReturnPolicy.Execute(host, player, new NpcReturnAction("RETURN one"), () => { }); }
catch (ArgumentOutOfRangeException) { rangeThrown = true; }
Check(rangeThrown, "missing resolved value preserves Delphi list range failure");

host = new Host();
player = new Player("only", "", "ignored");
broke = false;
NpcReturnPolicy.Execute(host, player, new NpcReturnAction("RETURN one"), () => broke = true);
Check(host.Assignments.Count == 1 && broke, "first empty return slot stops writes but still breaks");

Console.WriteLine("NpcReturnPolicy checks passed.");

sealed class Player(params string[] names) : INpcReturnPlayer
{
    public IList<string> ReturnParameters { get; } = names.ToList();
}

sealed class Host : INpcReturnHost
{
    public string? FailName { get; init; }
    public List<string> Resolved { get; } = [];
    public List<string> Assignments { get; } = [];
    public List<string> Errors { get; } = [];
    public void GetVariable(string expression, out string text, out int number, out bool breakParsing)
    {
        Resolved.Add(expression);
        text = expression;
        number = expression switch { "first" or "one" => 11, "second" or "two" => 22, "bad" or "ok" => 33, _ => 44 };
        breakParsing = false;
    }
    public bool SetVariable(string expression, string text, int number)
    {
        Assignments.Add($"{expression}={text}:{number}");
        return !string.Equals(expression, FailName, StringComparison.Ordinal);
    }
    public void ScriptActionError(NpcReturnAction action) => Errors.Add(action.CommandLine == "one,two" ? "one" : action.CommandLine);
}
