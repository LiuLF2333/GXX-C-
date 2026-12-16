using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.Forms;

using var magicCopy = new CustomMagicCopySettingForm(CustomMagicPlusLevel.Level1To3);
var copyButtons = magicCopy.Controls.OfType<Button>().OrderBy(button => button.Left).ToArray();
Check(copyButtons.Length == 2, "custom-magic copy dialog exposes both buttons");
Console.WriteLine($"Custom-magic copy button bounds: {string.Join("; ", copyButtons.Select(button => button.Bounds))}");

using var confirm = new ConfirmReplaceDialog("text");
Check(confirm.ClientSize == new Size(328, 98) && confirm.Font.Name == "Microsoft Sans Serif",
    "confirm-replace dimensions/font remain aligned to the SynEdit DFM");

using var combat = new FrmCombatPowerAddVar();
FieldInfo startField = typeof(FrmCombatPowerAddVar).GetField("_startIndex", BindingFlags.Instance | BindingFlags.NonPublic)!;
FieldInfo countField = typeof(FrmCombatPowerAddVar).GetField("_count", BindingFlags.Instance | BindingFlags.NonPublic)!;
var startControl = (NumericUpDown)startField.GetValue(combat)!;
var countControl = (NumericUpDown)countField.GetValue(combat)!;
string combatDfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCombatPowerAddVar.dfm"));
string spinSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SpinEditEx.pas"));
Check(combatDfm.Contains("Font.Name = 'Tahoma'", StringComparison.Ordinal), "DFM sets the combat dialog font to Tahoma");
Check(spinSource.Contains("if (MaxValue <> MinValue) then", StringComparison.Ordinal),
    "TSpinEditEx only clamps values if MaxValue differs from MinValue");
Check(combatDfm.Contains("MaxValue = 0", StringComparison.Ordinal) && combatDfm.Contains("MinValue = 0", StringComparison.Ordinal),
    "the Delphi start-index spin has equal zero range endpoints");
Console.WriteLine($"Combat-power form font is '{combat.Font.Name}', DFM specifies Tahoma.");
Console.WriteLine($"Combat-power start index NumericUpDown range is {startControl.Minimum}..{startControl.Maximum}; Delphi zero/zero spin endpoints disable range clamping.");

using var replace = new TextReplaceDialog();
var optionBox = replace.Controls.OfType<GroupBox>().Single(box => box.Text == "搜索选项");
var checkBounds = optionBox.Controls.OfType<CheckBox>().Select(check => check.Bounds).OrderBy(bounds => bounds.Top).ToArray();
Console.WriteLine($"Replace-dialog option checkbox bounds: {string.Join("; ", checkBounds)}");

Console.WriteLine("Dialog cross-review completed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
