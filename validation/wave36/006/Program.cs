using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

Application.SetHighDpiMode(HighDpiMode.SystemAware);
using var form = new HumanInfoForm(new FakeContext());
var buttons = (Dictionary<string, Button>)typeof(HumanInfoForm)
    .GetField("_button", BindingFlags.Instance | BindingFlags.NonPublic)!
    .GetValue(form)!;

Check(buttons["saveU"].Enabled && buttons["saveT"].Enabled &&
      buttons["saveJ"].Enabled && buttons["saveZ"].Enabled,
    "the DFM default enables all variable-save buttons before Open");

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "HumanInfo.pas"));
string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "HumanInfo.dfm"));
int openStart = pas.IndexOf("procedure TfrmHumanInfo.Open;", StringComparison.Ordinal);
int openEnd = pas.IndexOf("procedure TfrmHumanInfo.RefHumanInfo", openStart, StringComparison.Ordinal);
Check(openStart >= 0 && openEnd > openStart, "the Delphi Open method exists");
string openSource = pas[openStart..openEnd];
Check(openSource.Contains("btnSaveU.Enabled := False", StringComparison.Ordinal) &&
      openSource.Contains("btnSaveT.Enabled := False", StringComparison.Ordinal) &&
      !openSource.Contains("btnSaveJ.Enabled", StringComparison.Ordinal) &&
      !openSource.Contains("btnSaveZ.Enabled", StringComparison.Ordinal),
    "Delphi Open explicitly disables only U and T save buttons");

foreach (string key in new[] { "btnSaveU", "btnSaveT", "btnSaveJ", "btnSaveZ" })
{
    int start = dfm.IndexOf($"object {key}: TButton", StringComparison.Ordinal);
    Check(start >= 0, $"DFM contains {key}");
    int end = dfm.IndexOf("\n", start, StringComparison.Ordinal);
    int nextObject = dfm.IndexOf("object ", end, StringComparison.Ordinal);
    string buttonSource = dfm[start..(nextObject < 0 ? dfm.Length : nextObject)];
    Check(!buttonSource.Contains("Enabled = False", StringComparison.Ordinal),
        $"DFM leaves {key} enabled by default");
}

string csharp = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "HumanInfo.cs"));
int csOpenStart = csharp.IndexOf("public void Open(", StringComparison.Ordinal);
int csOpenEnd = csharp.IndexOf("private void BuildPage", csOpenStart, StringComparison.Ordinal);
string csOpen = csharp[csOpenStart..csOpenEnd];
Check(csOpen.Contains("SetEnabled(\"saveU\", false)", StringComparison.Ordinal) &&
      csOpen.Contains("SetEnabled(\"saveT\", false)", StringComparison.Ordinal) &&
      !csOpen.Contains("SetEnabled(\"saveJ\", false)", StringComparison.Ordinal) &&
      !csOpen.Contains("SetEnabled(\"saveZ\", false)", StringComparison.Ordinal),
    "managed Open preserves the source U/T-only reset behavior");

Console.WriteLine("HumanInfo variable-save button default checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeContext : IHumanInfoContext
{
    public uint TickCount => 0;
    public int MaximumLevelMode => 0;
    public int MaximumNgLevel => 0;
    public bool LogGold => false;
    public bool LogGameGold => false;
    public bool LogGamePoint => false;
    public HumanInfoItemDefinition? GetStandardItem(ushort index) => null;
    public HumanInfoItemDefinition ApplyItemAddValue(HumanInfoUserItem item, HumanInfoItemDefinition definition) => definition;
    public void RecordChange(string kind, string name, object newValue, object oldValue, IHumanInfoObject target, string details) { }
    public void RefreshNameColor(IHumanInfoSmartTarget target) { }
    public void GameGoldChanged(IHumanInfoPlayer player) { }
    public void NewGamePointChanged(IHumanInfoPlayer player) { }
    public void SendGameGlory(IHumanInfoPlayer player) { }
    public void NotifyAbilityChanged(IHumanInfoSmartTarget target) { }
    public void LevelUp(IHumanInfoSmartTarget target) { }
    public void NgLevelUp(IHumanInfoSmartTarget target) { }
}
