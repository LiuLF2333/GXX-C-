using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "NPCFormDeBug.pas"));
Match delphiHelper = Regex.Match(pascal,
    @"function GetFontStr\(D:TDxImageButton\):string;(?<body>.*?)\n  end;",
    RegexOptions.Singleline | RegexOptions.CultureInvariant);
Check(delphiHelper.Success, "Delphi GetFontStr method located");
int delphiEarlyExit = delphiHelper.Groups["body"].Value.IndexOf("if D.Caption = '' then Exit", StringComparison.Ordinal);
int delphiStyle = delphiHelper.Groups["body"].Value.IndexOf("if fsBold in D.CaptionColor.Up.Style", StringComparison.Ordinal);
Check(delphiEarlyExit >= 0 && delphiEarlyExit < delphiStyle,
    "Delphi GetFontStr returns before emitting font directives for an empty caption");

var host = new FakeHost();
using var form = new TFrmNPCDeBug(host);

string emptyLabel = form.SerializeControl(new NpcLabelDebugControl
{
    Caption = string.Empty,
    AutoColors = new[] { NpcRgb.FromDelphiColor(1), NpcRgb.FromDelphiColor(2) },
    CaptionFont = new(NpcRgb.FromDelphiColor(3), "Arial", 12, NpcFontStyle.Bold),
    CaptionDownFont = new(NpcRgb.FromDelphiColor(3))
});
Check(emptyLabel == "<99999&TEXT::0:0>",
    "actual port serializer omits every font attribute when a label caption is empty");

string styledLabel = form.SerializeControl(new NpcLabelDebugControl
{
    Caption = "Hello",
    AutoColors = new[] { NpcRgb.FromDelphiColor(1), NpcRgb.FromDelphiColor(2) },
    CaptionFont = new(NpcRgb.FromDelphiColor(3), "Arial", 12, NpcFontStyle.Bold),
    CaptionDownFont = new(NpcRgb.FromDelphiColor(3))
});
Check(styledLabel == "<99999&TEXT:Hello:0:0{AUTOCOLOR=1,2,:FBOLD:FSIZE=12:FNAME=Arial:}>",
    "nonempty label preserves auto-color precedence and style order in the actual port serializer");

string emptyButton = form.SerializeControl(new NpcButtonDebugControl
{
    Caption = string.Empty,
    ButtonCaption = "NEWOPUI",
    ImageUp = 8,
    CaptionFont = new(NpcRgb.FromDelphiColor(3), "Arial", 12, NpcFontStyle.Bold),
    CaptionDownFont = new(NpcRgb.FromDelphiColor(0x00FFFFFF))
});
Check(emptyButton == "<99999&NEWOPUI:8:0:0>",
    "actual port serializer omits font directives for empty button captions");

string coloredLabel = form.SerializeControl(new NpcCountdownLabelDebugControl
{
    Caption = "5",
    CaptionFont = new(NpcRgb.FromDelphiColor(2)),
    CaptionDownFont = new(NpcRgb.FromDelphiColor(1))
});
Check(coloredLabel == "<99999&COUNTDOWN:0:0:2:0:0{FCOLOR=2:}>",
    "non-label color suffix uses the up-state color when down color differs from white");

Console.WriteLine("Wave9/084 NPC font-string compatibility checks passed.");

sealed class FakeHost : INpcFormDebugHost
{
    public IReadOnlyList<NpcImageResource> EffectImages { get; } = Array.Empty<NpcImageResource>();
    public IReadOnlyList<NpcRgb> DefaultColorTable { get; } = Enumerable.Range(0, 256)
        .Select(value => NpcRgb.FromDelphiColor(value)).ToArray();
    public bool OpenMerchantBigDialog => false;
    public IReadOnlyList<NpcDebugControl> MerchantControls { get; } = Array.Empty<NpcDebugControl>();
    public void ShowMerchantDialog(int dialogId, string title, string message, bool compactMode, bool modal) { }
    public void ApplyMerchantImage(NpcImageResource image, int frameIndex) { }
}

