using GameOfGeeM2.CSharp.M2Engine;

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static void RequireSequence(IReadOnlyList<string> actual, params string[] expected) =>
    Require(actual.SequenceEqual(expected), $"Expected [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}].");

var state = new NpcInteractionState();
var player = new TestPlayer
{
    ScriptGotoCount = 7,
    CurrentScriptLabel = "@old",
    GoBackScriptLabel = "@older",
    RandomString = "random",
    InputData = "input",
    SelectedNpcItemName = "item"
};
state.Click(player);
Require(player.ScriptGotoCount == 0 && player.CurrentScriptLabel.Length == 0 &&
        player.GoBackScriptLabel.Length == 0 && player.RandomString.Length == 0 &&
        player.InputData.Length == 0 && player.SelectedNpcItemName.Length == 0,
    "Click should reset interaction state before entering @main.");
RequireSequence(player.GotoCalls, "@main|False");

state.AddSelectLabel("@Blocked");
state.AddSelectLabel("@blockedMore"); // An already blocked prefix subsumes this entry.
state.AddSelectLabel("@blocked");
state.AddSelectLabel("@Étage");
state.AddSelectLabel("@étage"); // Delphi's legacy UpCase(Char) only folds ASCII.
Require(state.NoUserSelectLabels.Count == 3, "Blocked labels should be deduplicated by the legacy prefix comparison.");
Require(!state.AllowSelect("@bLOCKED-action"), "A blocked label prefix should reject selection case-insensitively.");
Require(state.AllowSelect("@other"), "An unrelated label should remain selectable.");
var logs = new List<string>();
Require(!state.AllowSelect("@BLOCKED-option", isFunctionOrMissionNpc: true, logs.Add),
    "Function/mission NPCs should reject blocked labels.");
RequireSequence(logs, "不可点字段:@Blocked");
logs.Clear();
Require(!state.AllowSelect("@blocked-option", isFunctionOrMissionNpc: false, logs.Add) && logs.Count == 0,
    "Other NPC types should reject blocked labels without logging.");
state.DeleteSelectLabel("@BLOCKED-and-more");
Require(state.NoUserSelectLabels.Count == 2 && state.AllowSelect("@blocked-action"),
    "DeleteSelectLabel should remove the first matching blocked prefix.");

player.GotoCalls.Clear();
player.ScriptGotoCount = 12;
player.CurrentScriptLabel = "@old";
player.GoBackScriptLabel = "@older";
state.UserSelect(player, "say something");
Require(player.ScriptGotoCount == 0 && player.CurrentScriptLabel == "@old" && player.GoBackScriptLabel == "@older",
    "Non-label selection should reset the goto counter without changing label state.");
Require(player.GotoCalls.Count == 0, "Non-label selection must not dispatch a script label.");

player.ScriptGotoCount = 4;
state.UserSelect(player, "@next\rdisplay text");
Require(player.ScriptGotoCount == 0 && player.CurrentScriptLabel == "@next" && player.GoBackScriptLabel == "@old",
    "A regular selection should extract the label and preserve the prior current label as back state.");
Require(player.GotoCalls.Count == 0, "Regular labels update bookkeeping; the host owns script execution.");
state.UserSelect(player, "@next\rnew display");
Require(player.GoBackScriptLabel == "@old", "Selecting the same current label should leave back state unchanged.");
state.UserSelect(player, "@BACK\rback text");
Require(player.CurrentScriptLabel.Length == 0 && player.GoBackScriptLabel == "@old",
    "@back should compare case-insensitively and clear the current label.");
state.UserSelect(player, "@back");
Require(player.GoBackScriptLabel.Length == 0, "@back with no current label should clear the back label.");

state.UserSelect(player, "@HeroMap\rignored");
RequireSequence(player.GotoCalls, "@HeroMap|False");
Require(player.CurrentScriptLabel.Length == 0, "@HeroMap should dispatch directly without changing the current label.");

var runtime = new TestUserCommandRuntime();
var commands = new TUserCmds(Path.GetTempPath(), runtime);
commands.Add("Warp", 17);
commands.Add("WARP", 99);
var playObject = new object();
Require(commands.GotoLabel(playObject, "warp"), "A configured alias should resolve case-insensitively.");
RequireSequence(runtime.Calls, "reset", "goto:@UserCmd17|False");
Require(ReferenceEquals(runtime.LastPlayObject, playObject), "Runtime callbacks should receive the requesting player object.");
Require(!commands.GotoLabel(playObject, "missing") && runtime.Calls.Count == 2,
    "Unknown aliases must not dispatch to the script runtime.");
Require(!new TUserCmds(Path.GetTempPath()).GotoLabel(playObject, "warp"),
    "Alias lookup without an injected runtime should report that no dispatch occurred.");
commands.GotoLabel(playObject, -1);
Require(runtime.Calls.Count == 2, "Negative script indexes must not dispatch.");

Console.WriteLine("NPC interaction and runtime-boundary checks passed; script body execution is host-owned.");

sealed class TestPlayer : INpcInteractionPlayer
{
    public int ScriptGotoCount { get; set; }
    public string CurrentScriptLabel { get; set; } = string.Empty;
    public string GoBackScriptLabel { get; set; } = string.Empty;
    public string RandomString { get; set; } = string.Empty;
    public string InputData { get; set; } = string.Empty;
    public string SelectedNpcItemName { get; set; } = string.Empty;
    public List<string> GotoCalls { get; } = [];
    public void GotoLabel(string label, bool externalJump) => GotoCalls.Add($"{label}|{externalJump}");
}

sealed class TestUserCommandRuntime : IUserCommandRuntime
{
    public List<string> Calls { get; } = [];
    public object? LastPlayObject { get; private set; }
    public void ResetScriptGotoCount(object playObject)
    {
        LastPlayObject = playObject;
        Calls.Add("reset");
    }
    public void GotoLabel(object playObject, string label, bool flag)
    {
        LastPlayObject = playObject;
        Calls.Add($"goto:{label}|{flag}");
    }
}
