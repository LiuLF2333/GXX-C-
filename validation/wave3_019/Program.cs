using GameOfGeeM2.CSharp.MakeGameLogin;

string[] expected =
{
    "TImageList", "TButton", "TComboBox", "TEdit", "TGroupBox", "TLabel", "TListBox", "TMemo", "TRadioButton",
    "TBevel", "TImage", "TPanel", "TRadioGroup", "TShape", "TSplitter", "TTimer", "TListView", "TPageControl",
    "TProgressBar", "TStatusBar", "TTabSheet", "TTrackBar", "TTreeView", "TStringGrid", "TColorDialog", "TOpenDialog",
    "TSaveDialog", "TOpenPictureDialog", "TSavePictureDialog", "TMenuItem", "TPopupMenu", "TScrollBox", "TSpinEdit", "TXPManifest",
    "TRzEdit", "TRzColorEdit", "TRzNumericEdit", "TRzHotKeyEdit", "TRzButtonEdit", "TRzButtonPair", "TRzCheckGroup", "TRzCheckBox",
    "TRzPageControl", "TRzBmpButton", "TRzSelectFolderDialog", "TJvDesignPanel", "TJvInspector", "TJvSplitter", "TJvCaptionPanel",
    "TVirtualStringTree", "TSpinEditEx", "TBmpProgressBar", "TColorIndexEdit", "TPaintPanel", "TPictureButton", "THtmlLabel", "TVCLZip"
};
string[] actual = RegisterClasses.GetRequiredClassNames().ToArray();
if (expected.Length != 57 || actual.Length != expected.Length) throw new InvalidOperationException($"Expected 57 active Delphi registration entries; found {actual.Length}.");
if (!actual.SequenceEqual(expected, StringComparer.Ordinal)) throw new InvalidOperationException("Ordered Delphi registration names differ.");
if (actual.Distinct(StringComparer.OrdinalIgnoreCase).Count() != actual.Length) throw new InvalidOperationException("Duplicate registration name.");
Check(RegisterClasses.Find("TRzPageControl")?.Group == RuntimeClassGroup.Raize, "Raize class metadata");
Check(RegisterClasses.Find("TJvCaptionPanel")?.Group == RuntimeClassGroup.Jvcl, "JVCL class metadata");
Check(RegisterClasses.Find("TSpinEdit")?.Group == RuntimeClassGroup.Vcl, "VCL class metadata");
Check(RegisterClasses.Find("UnknownDelphiClass") is null, "unknown class remains unknown");
Console.WriteLine("Wave3_019 registration contract passed (57 ordered class names; metadata only).");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Check failed: " + message);
}
