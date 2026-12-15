using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DxControls.pas"));
Check(source.Contains("FSize := 9", StringComparison.Ordinal), "Delphi TDxFont default size anchor");
Check(source.Contains("FName := ''", StringComparison.Ordinal), "Delphi TDxFont default name anchor");
Check(source.Contains("FDisabled.Color := clBtnFace", StringComparison.Ordinal), "Delphi disabled color anchor");

var fonts = new ButtonFontSet();
foreach (var font in new[] { fonts.Up, fonts.Hot, fonts.Down, fonts.Checked })
{
    Check(font.Name == string.Empty && font.Size == 9 && font.Bold && font.Color == 0x00FFFFFF,
        "enabled caption font defaults match TDxCaptionColor");
}
Check(fonts.Disabled.Name == string.Empty && fonts.Disabled.Size == 9 && fonts.Disabled.Bold &&
      fonts.Disabled.Color == unchecked((int)0x8000000F), "disabled caption font defaults match clBtnFace");

Console.WriteLine("DxImageButton defaults and source-contract checks passed.");

