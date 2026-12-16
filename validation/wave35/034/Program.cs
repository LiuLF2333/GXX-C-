using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string sourceDirectory = Path.Combine(AppContext.BaseDirectory, "Sources");
string pascal = File.ReadAllText(Path.Combine(sourceDirectory, "uFrmGlobalVarEdit.pas"));
string dfm = File.ReadAllText(Path.Combine(sourceDirectory, "uFrmGlobalVarEdit.dfm"));
int editStart = pascal.IndexOf("procedure TFrmGlobalVarEdit.strngrdVarSetEditText", StringComparison.Ordinal);
int editEnd = pascal.IndexOf("procedure TFrmGlobalVarEdit.btnClearVarClick", editStart, StringComparison.Ordinal);
Check(editStart >= 0 && editEnd > editStart, "Delphi edit handler exists");
string editHandler = pascal[editStart..editEnd];
Check(editHandler.Contains("if ACol = 1 then", StringComparison.Ordinal) &&
      editHandler.Contains("btnSave.Enabled := True", StringComparison.Ordinal) &&
      editHandler.Contains("btnSaveDesc.Enabled := True", StringComparison.Ordinal),
    "Delphi enables value save only for column 1 and description save for all other columns");
Check(dfm.Contains("OnSetEditText = strngrdVarSetEditText", StringComparison.Ordinal),
    "DFM wires the cell edit callback used by the compatibility check");

var gHost = new FakeHost([3, 4, 5], ["a", "b"]);
var gSession = new GlobalVarEditSession(0, gHost);
Check(!gSession.SaveEnabled && !gSession.SaveDescriptionEnabled, "both save buttons begin disabled");
gSession.SetCell(0, 0, "renamed");
Check(!gSession.SaveEnabled && gSession.SaveDescriptionEnabled,
    "editing the name column enables the description-save button, matching the Delphi else branch");
gSession.SetCell(1, 0, "-$80000000");
Check(gSession.SaveEnabled && gSession.SaveDescriptionEnabled, "editing a value enables the value-save button");
gHost.ConfirmResult = true;
gSession.SaveValues();
Check(gHost.GlobalVal[0] == int.MinValue && !gSession.SaveEnabled,
    "G values preserve signed hexadecimal Int32 minimum and reset the save-button state");

gSession.SetCell(1, 0, "-$FFFFFFFF");
gSession.SetCell(1, 1, "  +$FFFFFFFF");
gSession.SetCell(1, 2, "$80000000");
gSession.SaveValues();
Check(gHost.GlobalVal[0] == 1 && gHost.GlobalVal[1] == -1 && gHost.GlobalVal[2] == int.MinValue,
    "G values match Delphi signed and overflowing hexadecimal conversion");

gSession.SetCell(1, 0, "0x10");
gSession.SetCell(1, 1, "x20");
gSession.SetCell(1, 2, "X30");
gSession.SaveValues();
Check(gHost.GlobalVal[0] == 16 && gHost.GlobalVal[1] == 32 && gHost.GlobalVal[2] == 48,
    "G values accept Delphi's 0x, x, and X hexadecimal aliases");

gSession.SetCell(1, 0, "-0xFFFFFFFF");
gSession.SetCell(1, 1, "  x40");
gSession.SetCell(1, 2, "-XFFFFFFFF");
gSession.SaveValues();
Check(gHost.GlobalVal[0] == 1 && gHost.GlobalVal[1] == 64 && gHost.GlobalVal[2] == 1,
    "signed aliases preserve leading whitespace and unchecked Int32 negation");

gSession.SetCell(1, 0, "  +12");
gSession.SetCell(1, 1, "-12 ");
gSession.SaveValues();
Check(gHost.GlobalVal[0] == 12 && gHost.GlobalVal[1] == 0,
    "decimal parsing accepts Delphi leading whitespace while rejecting trailing whitespace");

gSession.SetCell(0, 0, "G0");
Check(gSession.SaveDescriptionEnabled, "editing the name cell still flags description state");
gSession.SaveDescriptions();
Check(gHost.Descriptions["VarG:0"] == string.Empty && !gSession.SaveDescriptionEnabled,
    "description save writes values using the VarG section and clears its enabled state");

gHost.ConfirmResult = false;
gSession.ClearValues();
Check(gSession.SaveEnabled && gHost.GlobalVal[0] == 12,
    "cancelled clear leaves values intact while Delphi still enables save");

var aHost = new FakeHost([1], ["first"]);
var aSession = new GlobalVarEditSession(1, aHost);
aSession.SetCell(1, 0, "$FFFFFFFF");
aHost.ConfirmResult = true;
aSession.SaveValues();
Check(aHost.GlobalAVal[0] == "$FFFFFFFF", "A variables retain input text instead of integer parsing");

Console.WriteLine("GlobalVarEdit Delphi behavior checks passed.");

sealed class FakeHost(int[] globalValues, string[] globalAValues) : IGlobalVarEditHost
{
    public int[] GlobalVal { get; } = globalValues;
    public string[] GlobalAVal { get; } = globalAValues;
    public bool ConfirmResult { get; set; }
    public Dictionary<string, string> Descriptions { get; } = new(StringComparer.Ordinal);
    public bool Confirm(string message, string title) => ConfirmResult;
    public string ReadDescription(string section, string key, string defaultValue) =>
        Descriptions.TryGetValue(section + ":" + key, out string? value) ? value : defaultValue;
    public void WriteDescription(string section, string key, string value) =>
        Descriptions[section + ":" + key] = value;
}
