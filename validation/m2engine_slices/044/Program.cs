using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new RecordingHost();
var settings = new ConfigClientAuxWindowSettings(
    HintFontNameText: "  Microsoft YaHei  ",
    ShowHintWindowFrame: true,
    ShowHintLines: false,
    HintWindowBackgroundColor: 0x123456,
    HintWindowBackgroundAlpha: 238,
    HintWindowBorderWidthLeft: 1,
    HintWindowBorderWidthTop: 2,
    HintWindowBorderWidthRight: 3,
    HintWindowBorderWidthBottom: 4,
    SuspensionShowItem: 5,
    BagFastItemCompareMode: 6,
    EscCloseNpc: true,
    HintWithMouse: false,
    NpcDialogHintWithMouse: true,
    HelmetShowInBox: false,
    ShowNormalFashion: true,
    ShowFashionHideShield: false,
    ShowFashionHideHats: true,
    FashionJewelryOpen: false,
    UseOldSerialWindows: true,
    StateWindowsType: 2,
    MoveItemShowId: false,
    HideTabSheet2: true,
    HeroHideTabSheet2: false,
    HideTabSheet5: true,
    HeroHideTabSheet5: false,
    HideTabSheet7: true,
    ThrowAwayItemColor: 9,
    ShowHintNameFontSize: 12,
    ShowHintNameFontBold: 1,
    ShowHintNameFontStroke: 2,
    ShowHintOtherFontSize: 10,
    ShowHintOtherFontBold: 3,
    ShowHintOtherFontStroke: 4,
    ShowItemForm: true,
    ShowItemSellPrice: false,
    ShowInsuranceInfo: true,
    ShowItemFormColor: 11,
    ShowInsuranceInfoColor: 12,
    ShowItemSellPriceColor: 13,
    ShowItemFromFields: [true, false, true, false, true, false, true]);

ConfigClientAuxSavePolicy.Save(host, settings);

var expected = new[]
{
    "FONT:  Microsoft YaHei  ",
    "B:Setup:ShowHintWindowFrame:True",
    "B:Setup:ShowHintLines:False",
    "I:Setup:HintWindowbackgroundColor:1193046",
    "I:Setup:HintWindowbackgroundAlpha:238",
    "I:Setup:HintWindowBorderWidthLeft:1",
    "I:Setup:HintWindowBorderWidthTop:2",
    "I:Setup:HintWindowBorderWidthRight:3",
    "I:Setup:HintWindowBorderWidthBottom:4",
    "I:Setup:SuspensionShowItem:5",
    "I:Setup:BagFastItemCompareMode:6",
    "B:Setup:EscCloseNPC:True",
    "B:Setup:HintWithMouse:False",
    "B:Setup:NpcDlgHintWithMouse:True",
    "B:Setup:HelmetShowInBox:False",
    "B:Setup:ShowNormalFashion:True",
    "B:Setup:ShowFashionHideShield:False",
    "B:Setup:ShowFashionHideHats:True",
    "B:Setup:FashionJewelryOpen:False",
    "B:Setup:UseOldSerialWindows:True",
    "I:Setup:boStateWindowsType:2",
    "B:Setup:MoveItemShowID:False",
    "B:Setup:HideTabSheet2:True",
    "B:Setup:HeroHideTabSheet2:False",
    "B:Setup:HideTabSheet5:True",
    "B:Setup:HeroHideTabSheet5:False",
    "B:Setup:HideTabSheet7:True",
    "I:Setup:ThrowAwayItemColor:9",
    "S:Setup:ShowHintFontName:  Microsoft YaHei  ",
    "I:Setup:ShowHintNameFontSize:12",
    "I:Setup:ShowHintNameFontBold:1",
    "I:Setup:ShowHintNameFontStroke:2",
    "I:Setup:ShowHintOtherFontSize:10",
    "I:Setup:ShowHintOtherFontBold:3",
    "I:Setup:ShowHintOtherFontStroke:4",
    "B:Setup:ShowItemForm:True",
    "B:Setup:ShowItemSellPrice:False",
    "B:Setup:ShowInsuranceInfo:True",
    "I:Setup:ShowItemFormColor:11",
    "I:Setup:ShowInsuranceInfoColor:12",
    "I:Setup:ShowItemSellPriceColor:13",
    "B:Setup:ShowItemFromFields0:True",
    "B:Setup:ShowItemFromFields1:False",
    "B:Setup:ShowItemFromFields2:True",
    "B:Setup:ShowItemFromFields3:False",
    "B:Setup:ShowItemFromFields4:True",
    "B:Setup:ShowItemFromFields5:False",
    "B:Setup:ShowItemFromFields6:True",
    "SEND",
    "CLEAR"
};
Check(host.Events.SequenceEqual(expected), "INI field names, values, and side-effect order match the Delphi handler.");
Check(host.SetFontCallCount == 1 && host.SendCount == 1 && host.ClearCount == 1,
    "The live font assignment, server send, and button reset each occur once.");

var noFieldsHost = new RecordingHost();
ConfigClientAuxSavePolicy.Save(noFieldsHost, settings with { ShowItemFromFields = [] });
Check(!noFieldsHost.Events.Any(entry => entry.StartsWith("B:Setup:ShowItemFromFields", StringComparison.Ordinal)),
    "No indexed writes are emitted for an empty managed array.");
Check(noFieldsHost.Events[^2..].SequenceEqual(["SEND", "CLEAR"]),
    "Server sync and save-button reset remain the final operations.");

Console.WriteLine("ConfigClient auxiliary save policy checks passed.");

sealed class RecordingHost : IConfigClientAuxSaveHost
{
    public List<string> Events { get; } = new();
    public int SetFontCallCount { get; private set; }
    public int SendCount { get; private set; }
    public int ClearCount { get; private set; }

    public void SetHintFontName(string value)
    {
        SetFontCallCount++;
        Events.Add("FONT:" + value);
    }
    public void WriteBool(string section, string key, bool value) => Events.Add($"B:{section}:{key}:{value}");
    public void WriteInteger(string section, string key, int value) => Events.Add($"I:{section}:{key}:{value}");
    public void WriteString(string section, string key, string value) => Events.Add($"S:{section}:{key}:{value}");
    public void SendServerConfig() { SendCount++; Events.Add("SEND"); }
    public void ClearConfigSaveButtons() { ClearCount++; Events.Add("CLEAR"); }
}
