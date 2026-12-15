using GameOfGeeM2.CSharp.DBServer;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var database = new FakeDatabase();
        var host = new FakeHost { SelectedPath = @"C:\out\people.csv" };
        using var form = new TFrmHumanExport(database, host);
        Assert(form.LimitCountEditor.Value == 100 && form.MinimumLevelEditor.Value == 20, "DFM defaults");
        Assert(form.BoundMobileOption.Checked && !form.AllMobileOption.Checked, "bound mobile default");

        form.LimitCountEditor.Value = -1;
        form.MinimumLevelEditor.Value = -5;
        form.ExportHumans();
        Assert(database.LastLimit == -1 && database.LastMinimumLevel == -5,
            "DFM zero bounds leave signed spin-edit values unrestricted");
        form.LimitCountEditor.Value = 100;
        form.MinimumLevelEditor.Value = 20;

        form.ExportHumans();
        Assert(database.LastLimit == 100 && database.LastMinimumLevel == 20, "search parameters");
        Assert(host.LastOptions == new HumanExportSaveDialogOptions("导出离线挂机人物名称", "AutoLoadOffline|*.txt", "AutoLoadOffline.txt"), "human dialog options");
        Assert(host.SavedPath == @"C:\out\people.txt", "replace non-txt extension");
        Assert(host.SavedLines.SequenceEqual(["角色甲\taccount-a", "角色乙\taccount-b"]), "human TSV rows");
        Assert(host.Messages.Last() == ("C:\\out\\people.txt", "提示信息", HumanExportMessageKind.Information), "success message");
        Assert(form.HumanExportButton.Enabled, "human button restored");

        host.SelectedPath = null;
        form.ExportHumans();
        Assert(host.SavedLines.Count == 2, "cancel skips write");

        host.SelectedPath = @"C:\out\phones.TXT";
        host.ThrowOnSave = true;
        form.AllMobileOption.Checked = true;
        form.ExportMobileNumbers();
        Assert(database.LastOnlyBound is false, "all mobile selection");
        Assert(host.LastOptions == new HumanExportSaveDialogOptions("导出人物手机号码", "文本文件(*.txt)|*.txt", "手机号码.txt"), "mobile dialog options");
        Assert(host.Messages.Last() == ("disk full", "错误信息", HumanExportMessageKind.Error), "save error message");
        Assert(form.MobileExportButton.Enabled, "mobile button restored after save error");

        Assert(TFrmHumanExport.NormalizeTextFileName("account.txt") == "account.txt", "lowercase txt preserved");
        Assert(TFrmHumanExport.NormalizeTextFileName("account.TXT") == "account.txt", "uppercase extension replaced");

        database.ThrowOnSearch = true;
        try
        {
            form.ExportHumans();
            throw new InvalidOperationException("database exception should propagate");
        }
        catch (ApplicationException) { }
        Assert(form.HumanExportButton.Enabled, "human button restored after database error");
        Console.WriteLine("human export smoke checks passed");
    }

    private static void Assert(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
    }

    private sealed class FakeDatabase : IHumanExportDataSource
    {
        public int LastLimit { get; private set; }
        public int LastMinimumLevel { get; private set; }
        public bool? LastOnlyBound { get; private set; }
        public bool ThrowOnSearch { get; set; }
        public IReadOnlyList<HumanExportRole> SearchByLevel(int limitCount, int minimumLevel)
        {
            if (ThrowOnSearch) throw new ApplicationException("db down");
            LastLimit = limitCount;
            LastMinimumLevel = minimumLevel;
            return [new("角色甲", "account-a"), new("角色乙", "account-b")];
        }
        public IReadOnlyList<string> GetMobileNumbers(bool onlyBoundMobile)
        {
            LastOnlyBound = onlyBoundMobile;
            return ["13800138000", "13900139000"];
        }
    }

    private sealed class FakeHost : IHumanExportHost
    {
        public string? SelectedPath { get; set; }
        public HumanExportSaveDialogOptions? LastOptions { get; private set; }
        public string? SavedPath { get; private set; }
        public IReadOnlyList<string> SavedLines { get; private set; } = Array.Empty<string>();
        public List<(string Message, string Caption, HumanExportMessageKind Kind)> Messages { get; } = new();
        public bool ThrowOnSave { get; set; }
        public string? SelectSaveFile(HumanExportSaveDialogOptions options) { LastOptions = options; return SelectedPath; }
        public void SaveLines(string path, IReadOnlyList<string> lines)
        {
            if (ThrowOnSave) throw new IOException("disk full");
            SavedPath = path;
            SavedLines = lines.ToArray();
        }
        public void ShowMessage(string message, string caption, HumanExportMessageKind kind) => Messages.Add((message, caption, kind));
        public DialogResult ShowModal(Form form) => DialogResult.Cancel;
    }
}
