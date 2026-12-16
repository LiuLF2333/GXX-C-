using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static T Field<T>(object target, string name) where T : class =>
    (T)(target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target)
        ?? throw new InvalidOperationException($"Missing field {name}"));

string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCustomNpc.dfm"));
string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCustomNpc.pas"));
string cfg = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Server.cfg"));
string grobal2 = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Grobal2.pas"));
Check(cfg.Contains("-$R-", StringComparison.Ordinal), "M2Server disables Delphi range checking");
Check(grobal2.Contains("Std_Index: SmallInt", StringComparison.Ordinal) &&
      grobal2.Contains("Std_Count: Word", StringComparison.Ordinal) &&
      grobal2.Contains("Std_Time: Word", StringComparison.Ordinal) &&
      grobal2.Contains("Act_EffIndex: SmallInt", StringComparison.Ordinal),
    "action record fields retain packed SmallInt and Word storage widths");
Check(pas.Contains("Std_Time := seNpcBatchTime.Value", StringComparison.Ordinal) &&
      pas.Contains("Std_Index := seNpcCalcStartIndex.Value +", StringComparison.Ordinal) &&
      pas.Contains("Std_Count := seNpcCalcPlayCount.Value", StringComparison.Ordinal),
    "Delphi batch handlers write the integer controls directly into packed fields");

var config = new CustomNpcEditorConfig(321);
var services = new FakeServices(config);
using var form = new FrmCustomNpc(services);
form.Open();
Field<ListBox>(form, "_npcList").SelectedIndex = 0;

NumericUpDown hpStart = Field<NumericUpDown>(form, "_hpStart");
NumericUpDown batchTime = Field<NumericUpDown>(form, "_batchTime");
NumericUpDown calcStart = Field<NumericUpDown>(form, "_calcStart");
NumericUpDown calcPlayCount = Field<NumericUpDown>(form, "_calcPlayCount");
NumericUpDown calcEmptyCount = Field<NumericUpDown>(form, "_calcEmptyCount");
NumericUpDown directionCount = Field<NumericUpDown>(form, "_calcDirectionCount");
Check(hpStart.Minimum == -1m && hpStart.Maximum == 2_100_000_000m && batchTime.Maximum == 2_100_000_000m &&
      calcStart.Maximum == 2_100_000_000m && calcPlayCount.Maximum == 2_100_000_000m &&
      calcEmptyCount.Maximum == 2_100_000_000m && directionCount.Minimum == 1m && directionCount.Maximum == 8m,
    "managed controls preserve Delphi DFM batch and HP-index ranges");
Check(dfm.Contains("object seNpcHPStartIndex: TSpinEditEx", StringComparison.Ordinal) &&
      dfm.Contains("object seNpcCalcStartIndex: TSpinEditEx", StringComparison.Ordinal) &&
      dfm.Contains("object seNpcBatchTime: TSpinEditEx", StringComparison.Ordinal) &&
      dfm.Contains("MaxValue = 2100000000", StringComparison.Ordinal) &&
      dfm.Contains("object seNpcCalcDirCount: TSpinEditEx", StringComparison.Ordinal) &&
      dfm.Contains("MinValue = 1", StringComparison.Ordinal) && dfm.Contains("Value = 8", StringComparison.Ordinal),
    "DFM anchors the 2.1-billion batch limits and one-to-eight direction count");

batchTime.Value = 65_537m;
form.SetAllActionTimes(NpcActionKind.Stand, (int)batchTime.Value);
Check(config.Actions.All(a => a.StandTime == 1 && a.ActionTime == 200),
    "Word assignments retain the low 16 bits for batch times");

form.SetAllActionFiles(NpcActionKind.Stand, effects: false, fileIndex: 65_536);
Check(config.Actions.All(a => a.StandFile == 0),
    "Word assignments retain the low 16 bits for batch file indices");

calcStart.Value = 2_100_000_000m;
calcPlayCount.Value = 2_100_000_000m;
calcEmptyCount.Value = 2_100_000_000m;
directionCount.Value = 2m;
form.CalculateIndexes(NpcActionKind.Stand, effects: false,
    startIndex: (int)calcStart.Value, playCount: (int)calcPlayCount.Value,
    emptyCount: (int)calcEmptyCount.Value, directionCount: (int)directionCount.Value);
int secondIndex = unchecked(2_100_000_000 + unchecked(2_100_000_000 + 2_100_000_000));
Check(config.Actions[0].StandIndex == unchecked((short)2_100_000_000) &&
      config.Actions[1].StandIndex == unchecked((short)secondIndex) &&
      config.Actions[0].StandCount == unchecked((ushort)2_100_000_000),
    "index arithmetic and packed SmallInt/Word assignments preserve Delphi unchecked overflow");

Console.WriteLine("Custom-NPC batch range and packed assignment checks passed.");

sealed class FakeServices(CustomNpcEditorConfig config) : ICustomNpcEditorServices
{
    public object NpcListSyncRoot { get; } = new();
    public IReadOnlyList<CustomNpcEditorConfig> CustomNpcs { get; } = [config];
    public IReadOnlyList<string> EffectImageNames { get; } = ["zero", "one", "two", "three"];
    public bool SendCustomNpcConfig { get; set; }
    public int CustomNpcMoveTime { get; set; } = 200;
    public string CustomNpcClientConfigFileName { get; set; } = string.Empty;
    public string ApplicationDirectory { get; } = AppContext.BaseDirectory;
    public bool MultiThreadRun => false;
    public void WriteSetupBool(string key, bool value) { }
    public void WriteSetupInteger(string key, int value) { }
    public void WriteSetupString(string key, string value) { }
    public void SaveNpcToIni(CustomNpcEditorConfig value) { }
    public void RebuildCompressedNpcList(IReadOnlyList<NpcClientConfig> enabledDirectionsFirst) { }
    public void SaveClientConfigs(IReadOnlyList<CustomNpcEditorConfig> configs, string fileName) { }
}
