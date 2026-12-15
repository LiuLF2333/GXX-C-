using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.SelGate;

ApplicationConfiguration.Initialize();
using var config = new TConfigMgr(new MemoryIni());
var dialogType = typeof(TConfigMgr).Assembly.GetType(
    "GameOfGeeM2.CSharp.SelGate.GeneralOptionsDialog", throwOnError: true)!;
using var form = (Form)Activator.CreateInstance(dialogType, config)!;

Check(form.Font.Name == "宋体", $"Delphi form font family, got '{form.Font.Name}'");
Check(Math.Abs(form.Font.SizeInPoints - 9f) < 0.01f,
    $"Delphi -12px font height at 96 DPI maps to 9pt, got {form.Font.SizeInPoints}");
Check(form.Font.GdiCharSet == 1,
    $"Delphi DEFAULT_CHARSET maps to GDI charset 1, got {form.Font.GdiCharSet}");
Console.WriteLine("SelGate GeneralOptionsDialog DFM font checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class MemoryIni : ISelGateIniFile
{
    public string ReadString(string section, string ident, string defaultValue) => defaultValue;
    public void WriteString(string section, string ident, string value) { }
    public int ReadInteger(string section, string ident, int defaultValue) => defaultValue;
    public void WriteInteger(string section, string ident, int value) { }
    public bool ReadBool(string section, string ident, bool defaultValue) => defaultValue;
    public void WriteBool(string section, string ident, bool value) { }
    public double ReadFloat(string section, string ident, double defaultValue) => defaultValue;
    public void WriteFloat(string section, string ident, double value) { }
    public void Dispose() { }
}
