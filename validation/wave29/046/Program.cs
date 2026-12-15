using System.Windows.Forms;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

ApplicationConfiguration.Initialize();
var host = new Host();
using var form = new TFrmProcessBlacklist(host);
using var addForm = new AddProcessBlacklistDialog(host);

Check(form.Font.Name == "宋体" && form.Font.Size == 9.75f && form.Font.GdiCharSet == 134,
    "process blacklist form uses the Delphi GB2312 font configuration");
Check(addForm.Font.Name == "宋体" && addForm.Font.Size == 9.75f && addForm.Font.GdiCharSet == 134,
    "add-process dialog uses the Delphi GB2312 font configuration");

Console.WriteLine("Process blacklist DFM font checks passed.");

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed class Host : IProcessBlacklistHost
{
    public int MaxCount => 80;
    public IReadOnlyList<ProcessBlacklistEntry> Snapshot() => Array.Empty<ProcessBlacklistEntry>();
    public bool TryAddProcess(string processName, string md5, out ProcessBlacklistEntry? added)
    {
        added = new ProcessBlacklistEntry(processName, md5);
        return true;
    }
    public bool DeleteProcess(ProcessBlacklistEntry entry) => true;
    public void SaveProcessBlacklist() { }
    public void RebuildProcessBlacklist() { }
}
