using GameOfGeeM2.CSharp.M2Engine.Forms.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new Host();
var settings = new ConfigClientGameAuxiliarySettings(
    ConfigDialogType: 2,
    StartGameAuxiliary: true,
    CanOpenGameConfigDialog: false,
    NotCanUseClientConfig: true,
    GreenHintNewStyle: false,
    MoveSpeed: -3,
    AttackSpeed: 4,
    SpellSpeed: 5,
    PluginPickupTime: 0xFEDCBA98,
    PluginMinEatItemTime: 0x80000000,
    IncSpeedDecInterval: 101,
    IncMoveSpeedDecInterval: 202,
    IncSpellSpeedDecInterval: 303,
    ClientConfigs: [true, false, true],
    ClientConfigTabSheetVisibles: [false, true],
    MoveFrameTime: 0xFFFFFFFF,
    HitFrameTime: 600,
    MagicHitFrameTime: 800);

ConfigClientGameAuxiliarySavePolicy.Save(host, settings);

var expected = new[]
{
    "I:Setup:PlugIn:2",
    "B:Setup:StartGameAuxiliary:True",
    "B:Setup:CanOpenGameConfigDlg:False",
    "B:Setup:NotCanUseClientConfig:True",
    "B:Setup:GreenHintNewStyle:False",
    "I:Setup:MoveSpeed:-3",
    "I:Setup:AttackSpeed:4",
    "I:Setup:SpellSpeed:5",
    "I:Setup:PluginPickupTime:-19088744",
    "I:Setup:PluginMinEatItemTime:-2147483648",
    "I:Setup:IncSpeedDecInterval:101",
    "I:Setup:IncMoveSpeedDecInterval:202",
    "I:Setup:IncSpellSpeedDecInterval:303",
    "B:Setup:ClientConfig0:True",
    "B:Setup:ClientConfig1:False",
    "B:Setup:ClientConfig2:True",
    "B:Setup:ClientConfigTabSheetVisible0:False",
    "B:Setup:ClientConfigTabSheetVisible1:True",
    "I:Setup:MoveFrameTime:-1",
    "I:Setup:HitFrameTime:600",
    "I:Setup:MagicHitFrameTime:800",
    "SEND",
    "CLEAR"
};
Check(host.Events.SequenceEqual(expected), "all INI entries, dynamic array order, send, and clear sequence match Delphi");
Check(host.SendCount == 1 && host.ClearCount == 1, "one server sync and one save-state reset");

var emptyArrayHost = new Host();
ConfigClientGameAuxiliarySavePolicy.Save(emptyArrayHost, settings with
{
    ClientConfigs = [],
    ClientConfigTabSheetVisibles = []
});
Check(emptyArrayHost.Events.Count == expected.Length - 5, "empty Delphi arrays produce no indexed writes");
Check(emptyArrayHost.Events[^2..].SequenceEqual(["SEND", "CLEAR"]), "side effects still follow the scalar writes");

Console.WriteLine("ConfigClient GameAuxiliary exact save mapping checks passed.");

sealed class Host : IConfigClientGameAuxiliaryHost
{
    public List<string> Events { get; } = new();
    public int SendCount { get; private set; }
    public int ClearCount { get; private set; }
    public void WriteBool(string section, string key, bool value) => Events.Add($"B:{section}:{key}:{value}");
    public void WriteInteger(string section, string key, int value) => Events.Add($"I:{section}:{key}:{value}");
    public void SendServerConfig() { SendCount++; Events.Add("SEND"); }
    public void ClearConfigSaveButtons() { ClearCount++; Events.Add("CLEAR"); }
}
