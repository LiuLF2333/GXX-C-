using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var first = new TestMember();
var second = new TestMember();
NationRenameMemberPolicy.Apply(new INationMember?[] { first, second }, "NewNation");
Check(first.NationName == "NewNation" && second.NationName == "NewNation",
    "all non-null member records receive the new name in list order");
Check(first.Events.SequenceEqual(new[] { "name:NewNation" }) && second.Events.SequenceEqual(new[] { "name:NewNation" }),
    "each stored member is assigned exactly once");

var beforeNull = new TestMember();
var afterNull = new TestMember();
bool nullEntryFailed = false;
try
{
    NationRenameMemberPolicy.Apply(new INationMember?[] { beforeNull, null, afterNull }, "Partial");
}
catch (NullReferenceException)
{
    nullEntryFailed = true;
}
Check(nullEntryFailed, "a nil entry faults at its source position instead of being silently skipped");
Check(beforeNull.NationName == "Partial" && afterNull.NationName == string.Empty,
    "failure preserves earlier mutation and prevents later member updates");

Console.WriteLine("NationRenameMemberPolicy checks passed.");

sealed class TestMember : INationMember
{
    private string _nationName = string.Empty;
    public ushort NationId => 1;
    public string NationName
    {
        get => _nationName;
        set { Events.Add("name:" + value); _nationName = value; }
    }
    public bool BanNationChat => false;
    public List<string> Events { get; } = [];
    public void SendMessage(INationMember source, int messageId, int p1, int p2, int p3, int p4, string text) { }
}
