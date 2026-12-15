// C# migration of GameOfGeeM2/DBServer/Setting.pas.
// The original VCL form, global DBShare state and TIniFile are expressed as
// WinForms controls plus host adapters. Delphi source remains unchanged.

using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>DBServer settings represented by the original Setting form.</summary>
public sealed class DbServerSettingState
{
    public bool CanCreateHuman { get; set; } = true;
    public bool CanDeleteHuman { get; set; } = true;
    public bool CanGetBackDeleteHuman { get; set; } = true;
    public int CanDeleteHumanLowLevel { get; set; } = 45;
    public bool ForbidNumberName { get; set; }
    public bool ForbidLetterName { get; set; }
    public bool DenyChrName { get; set; }
    public bool UseActiveRunGage { get; set; }
    public bool ShowBlockIPLog { get; set; }
    public bool CanRanking { get; set; } = true;
    public int CreateChrNameCount { get; set; } = 20;

    /// <summary>Matches DBShare.pas's process-start filter defaults.</summary>
    public static List<string> DefaultNewHumanNameFilters() => [" ", "\t"];
    public static List<string> DefaultRankingNameFilters() => ["GM", "管理"];
}

public interface IDbSettingIniStore : IDisposable
{
    void WriteBool(string section, string key, bool value);
    void WriteInteger(string section, string key, int value);
}

/// <summary>
/// Host boundary for DBShare globals, TIniFile and TStringList persistence.
/// SaveTextLines should use the same text encoding as the Delphi server.
/// </summary>
public interface IDbSettingHost
{
    DbServerSettingState Settings { get; }
    IList<string> NewHumanNameFilters { get; }
    IList<string> RankingNameFilters { get; }
    string ConfigurationFileName { get; }
    string FilePathPrefix { get; }
    IDbSettingIniStore? CreateIniStore(string configurationFileName);
    void SaveTextLines(string fileName, IReadOnlyList<string> lines);
}

/// <summary>Values displayed in the original form, independent of the UI toolkit.</summary>
public sealed class DbSettingDialogValues
{
    public bool DenyChrName { get; set; }
    public bool CanCreateHuman { get; set; }
    public bool CanDeleteHuman { get; set; }
    public bool CanGetBackDeleteHuman { get; set; }
    public bool ForbidNumberName { get; set; }
    public bool ForbidLetterName { get; set; }
    public bool CanRanking { get; set; }
    public bool UseActiveRunGage { get; set; }
    public bool ShowBlockIPLog { get; set; }
    public int CreateChrNameCount { get; set; }
    public int CanDeleteHumanLowLevel { get; set; }
    public string NewHumanNameFilterText { get; set; } = string.Empty;
    public string RankingNameFilterText { get; set; } = string.Empty;
}

/// <summary>
/// Preserves Setting.Open's global-to-control load and ButtonOKClick's
/// control-to-global, INI and filter-file save sequence.
/// </summary>
public sealed class DbSettingController
{
    private readonly IDbSettingHost _host;

    public DbSettingController(IDbSettingHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    public DbSettingDialogValues Open()
    {
        var state = _host.Settings;
        return new DbSettingDialogValues
        {
            DenyChrName = state.DenyChrName,
            CanCreateHuman = state.CanCreateHuman,
            CanDeleteHuman = state.CanDeleteHuman,
            CanGetBackDeleteHuman = state.CanGetBackDeleteHuman,
            ForbidNumberName = state.ForbidNumberName,
            ForbidLetterName = state.ForbidLetterName,
            CanRanking = state.CanRanking,
            UseActiveRunGage = state.UseActiveRunGage,
            ShowBlockIPLog = state.ShowBlockIPLog,
            CreateChrNameCount = ClampCreateCount(state.CreateChrNameCount),
            CanDeleteHumanLowLevel = state.CanDeleteHumanLowLevel,
            NewHumanNameFilterText = JoinLines(_host.NewHumanNameFilters),
            RankingNameFilterText = JoinLines(_host.RankingNameFilters)
        };
    }

    /// <summary>
    /// Applies the spin-edit bounds (new-name count 1..20; deletion level uses
    /// the DFM's MinValue=MaxValue=0 unbounded sentinel and remains a signed
    /// Integer), writes the exact legacy Setup keys, then best-effort saves both
    /// filter lists. The source commits global values before attempting INI writes.
    /// </summary>
    public void Save(DbSettingDialogValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var state = _host.Settings;

        state.CanCreateHuman = values.CanCreateHuman;
        state.CanDeleteHuman = values.CanDeleteHuman;
        state.CanDeleteHumanLowLevel = values.CanDeleteHumanLowLevel;
        state.CanGetBackDeleteHuman = values.CanGetBackDeleteHuman;
        state.DenyChrName = values.DenyChrName;
        state.ForbidNumberName = values.ForbidNumberName;
        state.ForbidLetterName = values.ForbidLetterName;
        state.CreateChrNameCount = ClampCreateCount(values.CreateChrNameCount);
        ReplaceFromText(_host.NewHumanNameFilters, values.NewHumanNameFilterText);
        state.UseActiveRunGage = values.UseActiveRunGage;
        state.CanRanking = values.CanRanking;
        ReplaceFromText(_host.RankingNameFilters, values.RankingNameFilterText);
        state.ShowBlockIPLog = values.ShowBlockIPLog;

        using (var ini = _host.CreateIniStore(_host.ConfigurationFileName))
        {
            if (ini is not null)
            {
                ini.WriteBool("Setup", "CanCreateHuman", state.CanCreateHuman);
                ini.WriteBool("Setup", "CanDeleteHuman", state.CanDeleteHuman);
                ini.WriteBool("Setup", "CanGetBackDeleteHuman", state.CanGetBackDeleteHuman);
                ini.WriteInteger("Setup", "CanDeleteHumanLowLevel", state.CanDeleteHumanLowLevel);
                ini.WriteBool("Setup", "ForbidNumberName", state.ForbidNumberName);
                ini.WriteBool("Setup", "ForbidLetterName", state.ForbidLetterName);
                ini.WriteBool("Setup", "DenyChrName", state.DenyChrName);
                ini.WriteBool("Setup", "CanRanking", state.CanRanking);
                ini.WriteInteger("Setup", "CreateChrNameCount", state.CreateChrNameCount);
                ini.WriteBool("Setup", "UseActiveRunGage", state.UseActiveRunGage);
                ini.WriteBool("Setup", "ShowBlockIPLog", state.ShowBlockIPLog);
            }
        }

        // The Delphi event suppresses exceptions independently for each list.
        TrySaveFilters(_host.FilePathPrefix + "FilterNewHumanNameString.txt", _host.NewHumanNameFilters);
        TrySaveFilters(_host.FilePathPrefix + "FilterRankingNameString.txt", _host.RankingNameFilters);
    }

    private void TrySaveFilters(string path, IList<string> lines)
    {
        try
        {
            _host.SaveTextLines(path, lines.ToArray());
        }
        catch
        {
            // The legacy form ignored filter SaveToFile failures and still closed.
        }
    }

    private static int ClampCreateCount(int value) => Math.Clamp(value, 1, 20);

    private static string JoinLines(IEnumerable<string> lines) => string.Join(Environment.NewLine, lines);

    private static void ReplaceFromText(IList<string> destination, string? text)
    {
        destination.Clear();
        if (string.IsNullOrEmpty(text))
            return;

        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var lines = normalized.Split('\n');
        var count = lines.Length;
        // TStringList.Text parsing does not create an extra item after the
        // final line terminator, matching the editor's line-oriented text.
        if (count > 0 && lines[count - 1].Length == 0)
            count--;
        for (var i = 0; i < count; i++)
            destination.Add(lines[i]);
    }
}

/// <summary>WinForms replacement for TFrmSetting; host services remain injected.</summary>
[System.ComponentModel.DesignerCategory("Form")]
public sealed partial class DbServerSettingForm : Form
{
    private readonly DbSettingController _controller;
    private CheckBox _denyChrName = null!;
    private CheckBox _canCreateHuman = null!;
    private CheckBox _canDeleteHuman = null!;
    private CheckBox _canGetBackDeleteHuman = null!;
    private CheckBox _forbidNumberName = null!;
    private CheckBox _forbidLetterName = null!;
    private CheckBox _canRanking = null!;
    private CheckBox _useActiveRunGage = null!;
    private CheckBox _showBlockIpLog = null!;
    private NumericUpDown _createNameCount = null!;
    private NumericUpDown _deleteLevel = null!;
    private TextBox _newHumanFilters = null!;
    private TextBox _rankingFilters = null!;

    public DbServerSettingForm(IDbSettingHost host)
    {
        _controller = new DbSettingController(host);
        InitializeComponent();
        _buttonOk.Click += (_, _) => SaveValues();
        // The source attaches ButtonOKClick to both OK and Cancel; cancellation
        // still commits and persists edits before its modal result is applied.
        _buttonCancel.Click += (_, _) => SaveValues();
        LoadValues(_controller.Open());
    }

    /// <summary>Returns true only when the modal dialog result is OK.</summary>
    public static bool ShowFrmSetting(IDbSettingHost host, IWin32Window? owner = null)
    {
        using var form = new DbServerSettingForm(host);
        return owner is null ? form.ShowDialog() == DialogResult.OK : form.ShowDialog(owner) == DialogResult.OK;
    }

    private void LoadValues(DbSettingDialogValues values)
    {
        _denyChrName.Checked = values.DenyChrName;
        _canCreateHuman.Checked = values.CanCreateHuman;
        _canDeleteHuman.Checked = values.CanDeleteHuman;
        _canGetBackDeleteHuman.Checked = values.CanGetBackDeleteHuman;
        _forbidNumberName.Checked = values.ForbidNumberName;
        _forbidLetterName.Checked = values.ForbidLetterName;
        _canRanking.Checked = values.CanRanking;
        _useActiveRunGage.Checked = values.UseActiveRunGage;
        _showBlockIpLog.Checked = values.ShowBlockIPLog;
        _createNameCount.Value = values.CreateChrNameCount;
        _deleteLevel.Value = values.CanDeleteHumanLowLevel;
        _newHumanFilters.Text = values.NewHumanNameFilterText;
        _rankingFilters.Text = values.RankingNameFilterText;
    }

    private void SaveValues()
    {
        var values = new DbSettingDialogValues
        {
            DenyChrName = _denyChrName.Checked,
            CanCreateHuman = _canCreateHuman.Checked,
            CanDeleteHuman = _canDeleteHuman.Checked,
            CanGetBackDeleteHuman = _canGetBackDeleteHuman.Checked,
            ForbidNumberName = _forbidNumberName.Checked,
            ForbidLetterName = _forbidLetterName.Checked,
            CanRanking = _canRanking.Checked,
            UseActiveRunGage = _useActiveRunGage.Checked,
            ShowBlockIPLog = _showBlockIpLog.Checked,
            CreateChrNameCount = decimal.ToInt32(_createNameCount.Value),
            CanDeleteHumanLowLevel = decimal.ToInt32(_deleteLevel.Value),
            NewHumanNameFilterText = _newHumanFilters.Text,
            RankingNameFilterText = _rankingFilters.Text
        };
        _controller.Save(values);
    }
}
