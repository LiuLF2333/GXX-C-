using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCombatPowerAddVar.pas"));
string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCombatPowerAddVar.dfm"));
string spinEdit = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SpinEditEx.pas"));
Check(pas.Contains("VarName := Trim(FrmCombatPowerAddVar.cbbVarName.Text)", StringComparison.Ordinal),
    "Delphi returns a trimmed variable name after modal success");
Check(pas.Contains("Result := FrmCombatPowerAddVar.ShowModal = mrOk", StringComparison.Ordinal),
    "Delphi only returns values after mrOk");
Check(pas.Contains("CharInSet(VarName[1], ['D', 'M', 'N', 'U', 'J'])", StringComparison.Ordinal) &&
      pas.Contains("Copy(VarName, 1, 2) = 'N$'", StringComparison.Ordinal),
    "Delphi variable prefix checks and legacy N$ fallback remain anchored");
Check(dfm.Contains("Items.Strings = (\r\n        'D'\r\n        'M'\r\n        'N'\r\n        'U'\r\n        'J'\r\n        'N$')", StringComparison.Ordinal) ||
      dfm.Contains("        'D'\n        'M'\n        'N'\n        'U'\n        'J'\n        'N$'", StringComparison.Ordinal),
    "Delphi combo-box choices are present in the form resource");
Check(dfm.Contains("MaxValue = 600", StringComparison.Ordinal) &&
      dfm.Contains("MinValue = 1", StringComparison.Ordinal) &&
      dfm.Contains("MaxValue = 0", StringComparison.Ordinal) &&
      dfm.Contains("MinValue = 0", StringComparison.Ordinal) &&
      dfm.Contains("Font.Name = 'Tahoma'", StringComparison.Ordinal) &&
      dfm.Contains("Checked = True", StringComparison.Ordinal),
    "Delphi batch defaults, unbounded index spin and form font are anchored");
Check(spinEdit.Contains("function TSpinEditEx.CheckValue(NewValue: Integer): Integer", StringComparison.Ordinal) &&
      spinEdit.Contains("if (MaxValue <> MinValue) then", StringComparison.Ordinal),
    "the shared spin control leaves equal zero endpoints unrestricted");

using var dialog = new FrmCombatPowerAddVar();
Check(dialog.IsBatch && dialog.StartIndex == 0 && dialog.Count == 1,
    "C# dialog defaults match the DFM");
Check(CombatPowerAddVarSelection.IsSupportedVariableName("D") &&
      CombatPowerAddVarSelection.IsSupportedVariableName("mVar") &&
      CombatPowerAddVarSelection.IsSupportedVariableName("N$anything") &&
      CombatPowerAddVarSelection.IsSupportedVariableName("u") &&
      CombatPowerAddVarSelection.IsSupportedVariableName("J"),
    "supported prefixes match CheckCombatPowerVarSupport");
Check(!CombatPowerAddVarSelection.IsSupportedVariableName("X"),
    "unsupported prefixes remain rejected");

dialog.VariableName = "\0 \tN$variable\v\r";
CombatPowerAddVarSelection selection = dialog.GetSelection();
Check(selection.VariableName == "N$variable" && selection.IsValid(out _),
    "the successful C# selection applies Delphi SysUtils.Trim semantics");
dialog.VariableName = "\u00a0D";
Check(!dialog.GetSelection().IsValid(out string nonAsciiSpaceError) && nonAsciiSpaceError == "不支持的变量",
    "non-ASCII whitespace remains significant under the Delphi trim policy");

dialog.StartIndex = -2;
dialog.Count = 0;
Check(dialog.StartIndex == -2 && dialog.Count == 1,
    "the index spin accepts negative values while count clamps to its DFM minimum");
Check(dialog.Font.Name == "Tahoma" && dialog.Font.Size == 8.25f,
    "the form uses the explicit DFM Tahoma font");
Check(new CombatPowerAddVarSelection("D", true, -2, 1).IsValid(out _),
    "negative start indices are not rejected by the Delphi OK handler");
dialog.StartIndex = int.MinValue;
Check(dialog.StartIndex == int.MinValue,
    "the 0/0 DFM spin range remains unrestricted across signed Int32");
dialog.StartIndex = 20;
dialog.Count = 601;
Check(dialog.StartIndex == 20 && dialog.Count == 600,
    "spin-editor count assignments clamp to DFM maximum");

FieldInfo startField = typeof(FrmCombatPowerAddVar).GetField("_startIndex", BindingFlags.Instance | BindingFlags.NonPublic)
    ?? throw new InvalidOperationException("start-index control field missing");
FieldInfo countField = typeof(FrmCombatPowerAddVar).GetField("_count", BindingFlags.Instance | BindingFlags.NonPublic)
    ?? throw new InvalidOperationException("count control field missing");
var startControl = (NumericUpDown)startField.GetValue(dialog)!;
var countControl = (NumericUpDown)countField.GetValue(dialog)!;
dialog.IsBatch = false;
Check(!startControl.Enabled && !countControl.Enabled,
    "disabling batch mode disables both index controls");
dialog.IsBatch = true;
Check(startControl.Enabled && countControl.Enabled,
    "enabling batch mode restores both index controls");

Console.WriteLine("CombatPowerAddVar Delphi dialog parity checks passed.");
