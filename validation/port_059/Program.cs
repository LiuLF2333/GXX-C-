using GameOfGeeM2.CSharp.M2Engine;

var npc = new NpcInteractionState();
npc.AddSelectLabel("@blocked");
npc.AddSelectLabel("@BLOCKED-child"); // ignored: existing prefix blocks it
npc.AddSelectLabel("@block"); // retained: existing label is longer than this input
Require(npc.NoUserSelectLabels.SequenceEqual(new[] { "@blocked", "@block" }), "prefix insertion semantics");

var messages = new List<string>();
Require(!npc.AllowSelect("@BLOCKED-child", isFunctionOrMissionNpc: true, messages.Add), "blocked prefix lookup");
Require(messages.SequenceEqual(new[] { "不可点字段:@blocked" }), "special NPC rejection log");
Require(npc.AllowSelect("@free"), "unblocked label");
npc.DeleteSelectLabel("@blocked-and-more");
Require(npc.NoUserSelectLabels.SequenceEqual(new[] { "@block" }), "delete first matching prefix");

var unicodeNpc = new NpcInteractionState();
unicodeNpc.AddSelectLabel("@École");
unicodeNpc.AddSelectLabel("@école");
Require(unicodeNpc.NoUserSelectLabels.SequenceEqual(new[] { "@École", "@école" }),
    "Delphi UpCase(Char) does not fold non-ASCII Unicode letters");
unicodeNpc.DeleteSelectLabel("@école");
Require(unicodeNpc.AllowSelect("@école-child"),
    "non-ASCII case variants do not block one another under Delphi CompareLStr");
var asciiNpc = new NpcInteractionState();
asciiNpc.AddSelectLabel("@BLOCKED");
Require(!asciiNpc.AllowSelect("@blocked-child"), "ASCII case-insensitive prefix still matches");

var player = new Player
{
    ScriptGotoCount = 9,
    CurrentScriptLabel = "@old",
    GoBackScriptLabel = "@older",
    RandomString = "r",
    InputData = "input",
    SelectedNpcItemName = "sword"
};
npc.Click(player);
Require(player.ScriptGotoCount == 0 && player.CurrentScriptLabel == string.Empty &&
        player.GoBackScriptLabel == string.Empty && player.RandomString == string.Empty &&
        player.InputData == string.Empty && player.SelectedNpcItemName == string.Empty,
    "click state reset");
Require(player.Gotos.SequenceEqual(new[] { ("@main", false) }), "click enters @main without external jump");

player.ScriptGotoCount = 7;
player.CurrentScriptLabel = "@current";
npc.UserSelect(player, "@next\roption payload");
Require(player.ScriptGotoCount == 0 && player.CurrentScriptLabel == "@next" &&
        player.GoBackScriptLabel == "@current", "normal script selection and back-label capture");

npc.UserSelect(player, "@back\rreturn");
Require(player.CurrentScriptLabel == string.Empty && player.GoBackScriptLabel == "@current",
    "back selection clears current label and retains parent");

player.CurrentScriptLabel = string.Empty;
player.GoBackScriptLabel = "@parent";
npc.UserSelect(player, "@BACK\rreturn");
Require(player.CurrentScriptLabel == string.Empty && player.GoBackScriptLabel == string.Empty,
    "back selection is case-insensitive and clears stale parent at root");

player.CurrentScriptLabel = "@same";
player.GoBackScriptLabel = "@old-parent";
npc.UserSelect(player, "@same\rignored");
Require(player.CurrentScriptLabel == "@same" && player.GoBackScriptLabel == "@old-parent",
    "same-label selection leaves navigation state untouched");

int previousGotoCount = player.Gotos.Count;
npc.UserSelect(player, "@HeroMap\rmap payload");
Require(player.Gotos.Count == previousGotoCount + 1 && player.Gotos[^1] == ("@HeroMap", false),
    "hero map selection immediately invokes label jump");

Console.WriteLine("ObjNpc interaction checks passed.");

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException($"Failed: {message}");
}

sealed class Player : INpcInteractionPlayer
{
    public int ScriptGotoCount { get; set; }
    public string CurrentScriptLabel { get; set; } = string.Empty;
    public string GoBackScriptLabel { get; set; } = string.Empty;
    public string RandomString { get; set; } = string.Empty;
    public string InputData { get; set; } = string.Empty;
    public string SelectedNpcItemName { get; set; } = string.Empty;
    public List<(string Label, bool External)> Gotos { get; } = new();
    public void GotoLabel(string label, bool externalJump) => Gotos.Add((label, externalJump));
}
