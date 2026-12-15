using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.ClientHge.DxComponent.RecoveredSlices;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

public sealed record GuiFileNameEntry(string FileName, int SourceSectionIndex);

public interface IClientConfigIni
{
    int ReadInteger(string section, string key, int defaultValue);
    bool ReadBoolean(string section, string key, bool defaultValue);
    string ReadString(string section, string key, string defaultValue);
    IReadOnlyList<string> ReadSection(string section);
    void WriteInteger(string section, string key, int value);
    void WriteBoolean(string section, string key, bool value);
    void WriteString(string section, string key, string value);
}

public interface IClientLoginHost
{
    IClientConfigIni Ini { get; }
    string MirDataDirectory { get; set; }
    GuiClientVersion ClientVersion { get; set; }
    bool D3DFormat { get; set; }
    IList<string> MirDataDirectories { get; }
    IList<GuiFileNameEntry> FileNameList { get; }
    bool DirectoryExists(string path);
    /// <summary>Returns null when the user cancels; the host should preserve the native shell picker semantics.</summary>
    string? SelectClientDirectory(IWin32Window owner, string caption, string initialDirectory);
}

/// <summary>Dialog result values used by GuiEdit.dpr.</summary>
public enum ClientLoginResult
{
    No = 7,
    Yes = 6
}

/// <summary>
/// Stateful behavior from DxComponent/LoginDlg.pas, separated from VCL globals through IClientLoginHost.
/// The DFM contains seven radio captions, while TClientVersion has six live ordinals; the stale seventh
/// caption is retained but disabled so it cannot index beyond g_MirDataDirectoryList.
/// </summary>
public sealed class ClientLoginDialogModel
{
    private readonly IClientLoginHost _host;
    private bool _loaded;

    public ClientLoginDialogModel(IClientLoginHost host) => _host = host ?? throw new ArgumentNullException(nameof(host));

    public string GamePathText { get; set; } = string.Empty;
    public int RadioIndex { get; private set; }
    public bool D3DChecked { get; private set; }
    public ClientLoginResult ModalResult { get; private set; } = ClientLoginResult.No;
    public bool IsClosed { get; private set; }

    public void Load()
    {
        ModalResult = ClientLoginResult.No;
        IsClosed = false;
        var ini = _host.Ini;

        int storedVersion = ini.ReadInteger("Setup", "ClientVersion", (int)_host.ClientVersion);
        if (storedVersion >= byte.MinValue && storedVersion <= byte.MaxValue &&
            Enum.IsDefined(typeof(GuiClientVersion), (byte)storedVersion))
            _host.ClientVersion = (GuiClientVersion)storedVersion;

        _host.D3DFormat = ini.ReadBoolean("Setup", "D3DFormat", _host.D3DFormat);
        EnsureDirectorySlots();
        for (int i = 0; i < VersionCount; i++)
            _host.MirDataDirectories[i] = ini.ReadString("Directory", i.ToString(), _host.MirDataDirectory);

        RadioIndex = (int)_host.ClientVersion;
        _host.MirDataDirectory = _host.MirDataDirectories[RadioIndex];
        GamePathText = _host.MirDataDirectory;
        D3DChecked = _host.D3DFormat;
        _loaded = true;
    }

    public bool SelectVersion(int radioIndex)
    {
        EnsureLoaded();
        if ((uint)radioIndex >= VersionCount)
            return false;
        RadioIndex = radioIndex;
        _host.ClientVersion = (GuiClientVersion)radioIndex;
        GamePathText = _host.MirDataDirectories[radioIndex];
        return true;
    }

    public void SetD3DFormat(bool value)
    {
        EnsureLoaded();
        D3DChecked = value;
        _host.D3DFormat = value;
    }

    /// <summary>Matches EditGamePathButtonClick: picker cancellation closes with mrNo.</summary>
    public bool Browse(IWin32Window owner)
    {
        EnsureLoaded();
        GamePathText = _host.MirDataDirectory;
        if (!_host.DirectoryExists(_host.MirDataDirectory))
            _host.MirDataDirectory = string.Empty;
        string? selected = _host.SelectClientDirectory(
            owner,
            "请选择传奇客户端“Legend of mir2”目录",
            _host.MirDataDirectory);
        if (selected is null)
        {
            Cancel();
            return false;
        }

        _host.MirDataDirectory = selected;
        GamePathText = _host.MirDataDirectory;
        return true;
    }

    public void Confirm()
    {
        EnsureLoaded();
        _host.MirDataDirectory = Wave9_019_LoginDlgPathTrimPolicy.Trim(GamePathText);
        var ini = _host.Ini;
        ini.WriteInteger("Setup", "ClientVersion", (int)_host.ClientVersion);
        ini.WriteBoolean("Setup", "D3DFormat", _host.D3DFormat);

        // The Delphi code appends every configured filename each time OK is clicked; it does not clear the list.
        int i = 0;
        foreach (string key in ini.ReadSection("FileNames"))
        {
            string fileName = ini.ReadString("FileNames", key, string.Empty);
            if (fileName.Length != 0)
                _host.FileNameList.Add(new GuiFileNameEntry(fileName, i));
            i++;
        }

        EnsureDirectorySlots();
        _host.MirDataDirectories[(int)_host.ClientVersion] = _host.MirDataDirectory;
        for (i = 0; i < VersionCount; i++)
            ini.WriteString("Directory", i.ToString(), _host.MirDataDirectories[i]);

        IsClosed = true;
        ModalResult = ClientLoginResult.Yes;
    }

    public void Cancel()
    {
        IsClosed = true;
        ModalResult = ClientLoginResult.No;
        // Like the original event handlers, Cancel does not roll back radio/checkbox globals changed earlier.
    }

    private const int VersionCount = 6;

    private void EnsureDirectorySlots()
    {
        if (_host.MirDataDirectories.Count < VersionCount)
            throw new InvalidOperationException("MirDataDirectories must contain one slot for each live client version.");
    }

    private void EnsureLoaded()
    {
        if (!_loaded) throw new InvalidOperationException("Load must be called before using the login dialog.");
        if (IsClosed) throw new InvalidOperationException("The login dialog is already closed.");
    }
}

/// <summary>WinForms recreation of the fixed-size DFM dialog.</summary>
public sealed class ClientLoginDialog : Form
{
    private readonly ClientLoginDialogModel _model;
    private readonly TextBox _gamePath = new();
    private readonly CheckBox _d3d = new();
    private readonly RadioButton[] _versions = new RadioButton[7];

    public ClientLoginDialog(IClientLoginHost host)
    {
        _model = new ClientLoginDialogModel(host);
        Text = "FrmLogin";
        ClientSize = new Size(508, 152);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;

        var label = new System.Windows.Forms.Label { Text = "传奇目录", Left = 16, Top = 20, Width = 48, Height = 18 };
        _gamePath.SetBounds(72, 16, 375, 22);
        var browse = new Button { Text = "...", Left = 451, Top = 15, Width = 38, Height = 24 };
        browse.Click += (_, _) => { _model.GamePathText = _gamePath.Text; _model.Browse(this); SyncFromModel(); if (_model.IsClosed) DialogResult = DialogResult.No; };

        var group = new GroupBox { Left = 16, Top = 46, Width = 473, Height = 61 };
        string[] labels = { "1.76", "1.85", "英雄版", "连击版", "传奇续章", "传奇外传", "传奇归来" };
        for (int i = 0; i < _versions.Length; i++)
        {
            int column = i % 4;
            int row = i / 4;
            _versions[i] = new RadioButton
            {
                Text = labels[i],
                AutoSize = true,
                Left = 8 + column * 108,
                Top = 8 + row * 23,
                Enabled = i < 6,
                Tag = i
            };
            _versions[i].CheckedChanged += (_, _) =>
            {
                if (_versions[i].Checked && _model.SelectVersion(i)) SyncFromModel();
            };
            group.Controls.Add(_versions[i]);
        }
        _d3d.Text = "纹理压缩";
        _d3d.SetBounds(192, 32, 85, 18);
        _d3d.CheckedChanged += (_, _) => _model.SetD3DFormat(_d3d.Checked);
        group.Controls.Add(_d3d);

        var buttons = new Panel { Left = 0, Top = 116, Width = 508, Height = 36 };
        var ok = new Button { Text = "确定", DialogResult = DialogResult.None, Left = 330, Top = 4, Width = 75, Height = 26 };
        var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Left = 410, Top = 4, Width = 75, Height = 26 };
        ok.Click += (_, _) =>
        {
            _model.GamePathText = _gamePath.Text;
            _model.Confirm();
            DialogResult = DialogResult.Yes;
            Close();
        };
        cancel.Click += (_, _) => { _model.Cancel(); DialogResult = DialogResult.No; Close(); };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        Controls.Add(label);
        Controls.Add(_gamePath);
        Controls.Add(browse);
        Controls.Add(group);
        Controls.Add(buttons);
        AcceptButton = ok;
        CancelButton = cancel;

        Load += (_, _) =>
        {
            _model.Load();
            SyncFromModel();
        };
        FormClosing += (_, _) =>
        {
            if (!_model.IsClosed) _model.Cancel();
        };
    }

    public ClientLoginDialogModel Model => _model;
    public TextBox GamePathEdit => _gamePath;
    public IReadOnlyList<RadioButton> VersionButtons => _versions;
    public CheckBox D3DCheckBox => _d3d;

    private void SyncFromModel()
    {
        _gamePath.Text = _model.GamePathText;
        for (int i = 0; i < 6; i++) _versions[i].Checked = _model.RadioIndex == i;
        _d3d.Checked = _model.D3DChecked;
    }
}
