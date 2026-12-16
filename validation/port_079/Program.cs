using GameOfGeeM2.CSharp.M2Engine.Forms;
using System.Collections.Generic;
using System.Windows.Forms;
sealed class Host : IServerValueSettingsHost {
 public ServerValueSettings Settings { get; } = new(); public bool Confirm = true; public List<string> Writes { get; } = new();
 public bool ConfirmRestoreDefaults() => Confirm;
 public void WriteInteger(string s,string k,int v)=>Writes.Add($"I:{s}:{k}:{v}");
 public void WriteString(string s,string k,string v)=>Writes.Add($"S:{s}:{k}:{v}");
 public void WriteBool(string s,string k,bool v)=>Writes.Add($"B:{s}:{k}:{v}");
}
static class Program
{
    [STAThread]
    static void Main()
    {
        var host = new Host();
        using var form = new TFrmServerValue(host);
        form.BeginEditSession();
        if (form.IsModified) throw new Exception("initial dirty");

        form.CbViewHack.Checked = true;
        if (!host.Settings.ViewHackMessage || !form.IsModified)
            throw new Exception("checkbox OnClick behavior");
        form.SaveSettings();
        if (host.Writes.Count != 16 || !host.Writes.Contains("S:Server:ViewHackMessage:TRUE") ||
            !host.Writes.Contains("B:Setup:SendCompressDataToRunGate2:False") ||
            host.Writes.Exists(write => write.Contains("AvailableBlock", StringComparison.Ordinal)))
            throw new Exception("INI writes");

        form.BeginEditSession();
        form.ButtonDefaultClick();
        // M2Share's declared initial MonLimit is 30, while the Delphi reset
        // button explicitly sets it to 10. The reset therefore changes a
        // numeric control through RefShow and marks the dialog dirty.
        if (host.Settings.ViewHackMessage || !form.IsModified)
            throw new Exception("reset defaults update checkbox state and mark changed numeric defaults dirty");

        host.Writes.Clear();
        form.BeginEditSession();
        form.ESendBlock.Value = 1;
        if (host.Settings.SendBlock != 10 || !form.IsModified) throw new Exception("send clamp");
        form.SaveSettings();
        if (form.IsModified || host.Writes.Count != 16) throw new Exception($"save {host.Writes.Count}");

        int sendBlockBeforeCancel = host.Settings.SendBlock;
        host.Confirm = false;
        form.ButtonDefaultClick();
        if (host.Settings.SendBlock != sendBlockBeforeCancel) throw new Exception("cancel defaults");
        host.Confirm = true;
        form.ButtonDefaultClick();
        if (host.Settings.HumLimit != 30 || host.Settings.SendBlock != 4000 || host.Settings.ProcessMonsterInterval != 3 || !form.IsModified)
            throw new Exception("default settings / Delphi checkbox event behavior");
        Console.WriteLine("FSrvValue checks passed");
    }
}
