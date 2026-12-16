using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCustomMagicCopySetting.pas"));
string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCustomMagicCopySetting.dfm"));
Check(pas.Contains("for PlusLevel := Low(TMagicPlusLevel) to High(TMagicPlusLevel) do", StringComparison.Ordinal) &&
      pas.Contains("if PlusLevel <> Source then", StringComparison.Ordinal) &&
      pas.Contains("cbbDest.ItemIndex := 0", StringComparison.Ordinal),
    "Delphi populates all non-source levels in ordinal order and selects the first destination");
Check(pas.Contains("Result := FrmCustomMagicCopySetting.ShowModal = mrOk", StringComparison.Ordinal) &&
      pas.Contains("Dest := FrmCustomMagicCopySetting.FDestLevel", StringComparison.Ordinal),
    "Delphi only updates the destination after an OK modal result");
Check(dfm.Contains("ClientHeight = 122", StringComparison.Ordinal) &&
      dfm.Contains("ClientWidth = 237", StringComparison.Ordinal) &&
      dfm.Contains("BorderStyle = bsDialog", StringComparison.Ordinal) &&
      dfm.Contains("Default = True", StringComparison.Ordinal) &&
      dfm.Contains("ModalResult = 2", StringComparison.Ordinal),
    "DFM describes the fixed dialog and default/cancel buttons");

string[] names = ["无强化", "强化1-3重", "强化4-6重", "强化7-9重"];
Check(CustomMagicMetadata.MagicPlusLevelNames.SequenceEqual(names), "C# display names match Delphi metadata order");
for (int sourceOrdinal = 0; sourceOrdinal < names.Length; sourceOrdinal++)
{
    var source = (CustomMagicPlusLevel)sourceOrdinal;
    var choices = CustomMagicCopySettingForm.GetDestinationChoices(source);
    Check(choices.Count == 3 && choices.All(choice => choice.Level != source), "source level is excluded");
    Check(choices.Select(choice => (int)choice.Level).SequenceEqual(Enumerable.Range(0, names.Length).Where(i => i != sourceOrdinal)),
        "remaining levels preserve Delphi enum order");
    Check(choices.Select(choice => choice.DisplayName).SequenceEqual(names.Where((_, i) => i != sourceOrdinal)),
        "remaining labels match Delphi order");
}

using (var form = new CustomMagicCopySettingForm(CustomMagicPlusLevel.Level1To3))
{
    Check(form.ClientSize == new Size(237, 122) && form.FormBorderStyle == FormBorderStyle.FixedDialog,
        "C# dialog preserves the DFM client size and fixed border");
    Check(form.AcceptButton is Button { Text: "确定" } && form.CancelButton is Button { Text: "取消", DialogResult: DialogResult.Cancel },
        "C# default and cancel buttons match the DFM contract");
    Check(form.SelectedDestination == CustomMagicPlusLevel.None, "C# dialog defaults to the first remaining level");
    Check(form.Controls.OfType<GroupBox>().Single().Controls.OfType<Label>().Any(label => label.Text == "复制源配置："),
        "the visible source label is retained");
}

string csharp = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCustomMagicCopySetting.cs"));
Check(csharp.Contains("if (result != DialogResult.OK", StringComparison.Ordinal) &&
      csharp.Contains("destination = selected", StringComparison.Ordinal),
    "C# returns without modifying the ref destination unless the modal dialog is accepted");
Console.WriteLine("CustomMagicCopySetting Delphi dialog parity checks passed.");
