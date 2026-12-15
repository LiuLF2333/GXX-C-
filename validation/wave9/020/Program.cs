using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

bool saveValues = false;
bool saveDescriptions = false;
Wave9_020_GlobalVarEditColumnChangePolicy.Apply(0, ref saveValues, ref saveDescriptions);
Check(!saveValues && saveDescriptions, "editing the variable-name column enables description save");

saveValues = false;
saveDescriptions = false;
Wave9_020_GlobalVarEditColumnChangePolicy.Apply(1, ref saveValues, ref saveDescriptions);
Check(saveValues && !saveDescriptions, "editing the value column enables variable save");

saveValues = false;
saveDescriptions = false;
Wave9_020_GlobalVarEditColumnChangePolicy.Apply(2, ref saveValues, ref saveDescriptions);
Check(!saveValues && saveDescriptions, "editing the description column enables description save");

saveValues = true;
saveDescriptions = false;
Wave9_020_GlobalVarEditColumnChangePolicy.Apply(0, ref saveValues, ref saveDescriptions);
Check(saveValues && saveDescriptions, "name edits preserve prior value-dirty state");

Console.WriteLine("Wave9/020 global variable grid dirty-button checks passed.");

var noteHost = new GlobalVarEditTestHost(globalValues: [3, 4], alphaValues: ["left", "right"]);
noteHost.Descriptions[("VarG", "0")] = "existing G note";
var gSession = new GlobalVarEditSession(0, noteHost);
Check(gSession.Rows[0].Description == "existing G note", "production session loads the existing G note");
gSession.SetCell(2, 1, "updated G note");
Check(gSession.SaveDescriptionEnabled && !gSession.SaveEnabled,
    "production session enables only note save after editing a description");
gSession.SaveDescriptions();
Check(!gSession.SaveDescriptionEnabled, "production notes save disables its button state");
Check(noteHost.DescriptionWrites.SequenceEqual([
        ("VarG", "0", "existing G note"),
        ("VarG", "1", "updated G note")]),
    "production notes save writes every row using VarG and zero-based keys");
Check(noteHost.ConfirmCalls == 0, "production notes save does not ask for confirmation");
Check(noteHost.GlobalVal.SequenceEqual([3, 4]), "saving G notes does not modify variable values");

noteHost.DescriptionWrites.Clear();
var aSession = new GlobalVarEditSession(1, noteHost);
aSession.SetCell(2, 0, "updated A note");
aSession.SaveDescriptions();
Check(noteHost.DescriptionWrites.SequenceEqual([
        ("VarA", "0", "updated A note"),
        ("VarA", "1", "")]),
    "production notes save writes every row using VarA and zero-based keys");
Check(noteHost.ConfirmCalls == 0, "saving A notes does not ask for confirmation");
Check(noteHost.GlobalAVal.SequenceEqual(["left", "right"]), "saving A notes does not modify variable values");

Console.WriteLine("Wave9/020 production global variable note-save checks passed.");

sealed class GlobalVarEditTestHost(int[] globalValues, string[] alphaValues) : IGlobalVarEditHost
{
    private readonly Dictionary<(string Section, string Key), string> _descriptions = [];

    public int[] GlobalVal { get; } = globalValues;
    public string[] GlobalAVal { get; } = alphaValues;
    public List<(string Section, string Key, string Value)> DescriptionWrites { get; } = [];
    public int ConfirmCalls { get; private set; }
    public Dictionary<(string Section, string Key), string> Descriptions => _descriptions;

    public bool Confirm(string message, string title)
    {
        ConfirmCalls++;
        return true;
    }

    public string ReadDescription(string section, string key, string defaultValue) =>
        _descriptions.GetValueOrDefault((section, key), defaultValue);

    public void WriteDescription(string section, string key, string value)
    {
        DescriptionWrites.Add((section, key, value));
        _descriptions[(section, key)] = value;
    }
}
