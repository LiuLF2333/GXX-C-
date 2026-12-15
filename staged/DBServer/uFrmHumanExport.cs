// Port of GameOfGeeM2/DBServer/uFrmHumanExport.pas and its DFM.
// DB access, the native save dialog, text file encoding, and message boxes are
// deliberately provided by the DBServer host instead of Delphi globals/VCL.

using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

public sealed record HumanExportRole(string RoleName, string Account);

public sealed record HumanExportSaveDialogOptions(string Title, string Filter, string DefaultFileName);

public enum HumanExportMessageKind
{
    Information,
    Error
}

/// <summary>Adapter for g_RoleDB.HumanDB's two queries used by this dialog.</summary>
public interface IHumanExportDataSource
{
    IReadOnlyList<HumanExportRole> SearchByLevel(int limitCount, int minimumLevel);
    IReadOnlyList<string> GetMobileNumbers(bool onlyBoundMobile);
}

/// <summary>Adapters for TSaveDialog, TStringList.SaveToFile and Application.MessageBox.</summary>
public interface IHumanExportHost
{
    string? SelectSaveFile(HumanExportSaveDialogOptions options);
    void SaveLines(string path, IReadOnlyList<string> lines);
    void ShowMessage(string message, string caption, HumanExportMessageKind kind);
    DialogResult ShowModal(Form form);
}

public sealed class WinFormsHumanExportHost : IHumanExportHost
{
    private readonly IWin32Window? _owner;
    private readonly Encoding _textEncoding;

    public WinFormsHumanExportHost(IWin32Window? owner = null, Encoding? textEncoding = null)
    {
        _owner = owner;
        _textEncoding = textEncoding ?? GetCurrentWindowsAnsiEncoding();
    }

    public string? SelectSaveFile(HumanExportSaveDialogOptions options)
    {
        using var dialog = new SaveFileDialog
        {
            Title = options.Title,
            Filter = options.Filter,
            FileName = options.DefaultFileName,
            AddExtension = false,
            OverwritePrompt = true
        };
        return dialog.ShowDialog(_owner) == DialogResult.OK ? dialog.FileName : null;
    }

    public void SaveLines(string path, IReadOnlyList<string> lines) =>
        File.WriteAllLines(path, lines, _textEncoding);

    public void ShowMessage(string message, string caption, HumanExportMessageKind kind) =>
        MessageBox.Show(_owner, message, caption, MessageBoxButtons.OK,
            kind == HumanExportMessageKind.Error ? MessageBoxIcon.Error : MessageBoxIcon.Question);

    public DialogResult ShowModal(Form form) => form.ShowDialog(_owner);

    private static Encoding GetCurrentWindowsAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : Encoding.Default.CodePage;
        return Encoding.GetEncoding(codePage);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}

/// <summary>WinForms port of the DBServer human and mobile-number export window.</summary>
public sealed class TFrmHumanExport : Form
{
    private readonly IHumanExportDataSource _database;
    private readonly IHumanExportHost _host;
    private readonly NumericUpDown _limitCount;
    private readonly NumericUpDown _minimumLevel;
    private readonly Button _humanExport;
    private readonly Button _mobileExport;
    private readonly RadioButton _allMobile;
    private readonly RadioButton _boundMobile;
    private readonly ToolTip _toolTip = new();

    public TFrmHumanExport(IHumanExportDataSource database, IHumanExportHost host)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _host = host ?? throw new ArgumentNullException(nameof(host));

        Text = "导出人物数据";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(299, 161);
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        Font = new Font("Tahoma", 8.25F, FontStyle.Regular, GraphicsUnit.Point);

        var offlineGroup = new GroupBox
        {
            Text = "导出离线挂机人物",
            Location = new Point(11, 8),
            Size = new Size(278, 73),
            TabIndex = 0
        };
        offlineGroup.Controls.Add(new Label { Text = "限制导出数量：", Location = new Point(12, 20), Size = new Size(84, 13) });
        offlineGroup.Controls.Add(new Label { Text = "最低人物等级：", Location = new Point(12, 44), Size = new Size(84, 13) });
        _limitCount = CreateSpinEdit(100, new Point(94, 16), 0);
        _minimumLevel = CreateSpinEdit(20, new Point(94, 40), 1);
        _humanExport = new Button { Text = "导出", Location = new Point(193, 14), Size = new Size(75, 25), TabIndex = 2 };
        _humanExport.Click += (_, _) => ExportHumans();
        offlineGroup.Controls.AddRange([_limitCount, _minimumLevel, _humanExport]);

        var mobileGroup = new GroupBox
        {
            Text = "导出人物手机号码",
            Location = new Point(11, 88),
            Size = new Size(278, 65),
            TabIndex = 1
        };
        _mobileExport = new Button { Text = "导出", Location = new Point(193, 17), Size = new Size(75, 25), TabIndex = 0 };
        _mobileExport.Click += (_, _) => ExportMobileNumbers();
        _allMobile = new RadioButton { Text = "导出所有手机号码", Location = new Point(8, 21), Size = new Size(113, 17), AutoSize = false, TabIndex = 1 };
        _boundMobile = new RadioButton { Text = "导出已绑定的手机号码", Location = new Point(8, 42), Size = new Size(137, 17), AutoSize = false, TabIndex = 2, Checked = true };
        _toolTip.SetToolTip(_boundMobile, "绑定的手机号是经过验证码验证的");
        mobileGroup.Controls.AddRange([_mobileExport, _allMobile, _boundMobile]);

        Controls.AddRange([offlineGroup, mobileGroup]);
    }

    public NumericUpDown LimitCountEditor => _limitCount;
    public NumericUpDown MinimumLevelEditor => _minimumLevel;
    public Button HumanExportButton => _humanExport;
    public Button MobileExportButton => _mobileExport;
    public RadioButton AllMobileOption => _allMobile;
    public RadioButton BoundMobileOption => _boundMobile;

    protected override void Dispose(bool disposing)
    {
        if (disposing) _toolTip.Dispose();
        base.Dispose(disposing);
    }

    public static DialogResult ShowFrmHumanExport(IHumanExportDataSource database, IHumanExportHost host)
    {
        using var form = new TFrmHumanExport(database, host);
        return host.ShowModal(form);
    }

    /// <summary>Queries first, then prompts for a file, matching the original handler's order.</summary>
    public void ExportHumans()
    {
        RunExport(_humanExport, () =>
        {
            var rows = _database.SearchByLevel(Decimal.ToInt32(_limitCount.Value), Decimal.ToInt32(_minimumLevel.Value));
            var lines = rows.Select(row => row.RoleName + "\t" + row.Account).ToArray();
            ExportLines(lines, new HumanExportSaveDialogOptions("导出离线挂机人物名称", "AutoLoadOffline|*.txt", "AutoLoadOffline.txt"));
        });
    }

    public void ExportMobileNumbers()
    {
        RunExport(_mobileExport, () =>
        {
            var lines = _database.GetMobileNumbers(_boundMobile.Checked).ToArray();
            ExportLines(lines, new HumanExportSaveDialogOptions("导出人物手机号码", "文本文件(*.txt)|*.txt", "手机号码.txt"));
        });
    }

    /// <summary>Matches the source's case-sensitive ExtractFileExt comparison and extension replacement.</summary>
    public static string NormalizeTextFileName(string selectedPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(selectedPath);
        return string.Equals(Path.GetExtension(selectedPath), ".txt", StringComparison.Ordinal)
            ? selectedPath
            : Path.ChangeExtension(selectedPath, ".txt");
    }

    private void RunExport(Button button, Action operation)
    {
        button.Enabled = false;
        try
        {
            operation();
        }
        finally
        {
            button.Enabled = true;
        }
    }

    private void ExportLines(IReadOnlyList<string> lines, HumanExportSaveDialogOptions options)
    {
        var selectedPath = _host.SelectSaveFile(options);
        if (string.IsNullOrEmpty(selectedPath)) return;
        var outputPath = NormalizeTextFileName(selectedPath);
        try
        {
            _host.SaveLines(outputPath, lines);
            _host.ShowMessage(outputPath, "提示信息", HumanExportMessageKind.Information);
        }
        catch (Exception error)
        {
            _host.ShowMessage(error.Message, "错误信息", HumanExportMessageKind.Error);
        }
    }

    private static NumericUpDown CreateSpinEdit(int value, Point location, int tabIndex) => new()
    {
        Location = location,
        Size = new Size(88, 22),
        Minimum = int.MinValue,
        Maximum = int.MaxValue,
        Value = value,
        DecimalPlaces = 0,
        ThousandsSeparator = false,
        TabIndex = tabIndex
    };
}
