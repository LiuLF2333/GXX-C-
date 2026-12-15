using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>The configuration and IP-filter portion of the LoginGate UI host.</summary>
/// <remarks>
/// This deliberately does not implement <see cref="ILoginGateHost"/>: the application
/// host also needs the protocol codec, session bridge, game-server callbacks, service
/// lifecycle, and GameCenter IPC. It composes only the staged configuration/filter
/// services and the configuration dialogs already available to that host.
/// </remarks>
public interface ILoginGateConfigurationHost : IDisposable, ILoginGateIpAddrFilterSettings
{
    TConfigMgr Configuration { get; }
    LoginGateIpAddrFilter AddressFilter { get; }
    void LoadConfiguration();
    void LoadBlockedIpList();
    void LoadBlockedIpAreaList();
    void SaveBlockedIpList();
    void SaveBlockedIpAreaList();
    DialogResult ShowConfigurationDialog(bool ipFilter, IWin32Window owner);
}

/// <summary>Presentation boundary that lets an application host own modal-dialog policy.</summary>
public interface ILoginGateConfigurationDialogPresenter
{
    DialogResult ShowGeneralConfiguration(TConfigMgr configuration, IWin32Window owner);
    DialogResult ShowIpFilterConfiguration(LoginGateConfigurationHostAdapter host, IWin32Window owner);
}

/// <summary>
/// Production adapter for the LoginGate configuration and IP-filter endpoints.
/// It can be passed directly to the managed acceptor as its live address-filter settings.
/// </summary>
public sealed class LoginGateConfigurationHostAdapter : ILoginGateConfigurationHost
{
    public const string DefaultConfigFile = @".\Config.ini";
    private readonly ILoginGateIpAddrFilterStorage _filterStorage;
    private readonly string _blockIpFile;
    private readonly string _blockIpAreaFile;
    private readonly ILoginGateConfigurationDialogPresenter _dialogs;
    private readonly object _fileLock = new();
    private bool _disposed;

    public LoginGateConfigurationHostAdapter(TConfigMgr configuration,
        ILoginGateIpAddrFilterStorage? filterStorage = null,
        string blockIpFile = LoginGateIpAddrFilter.DefaultBlockIpFile,
        string blockIpAreaFile = LoginGateIpAddrFilter.DefaultBlockIpAreaFile,
        ILoginGateConfigurationDialogPresenter? dialogs = null)
    {
        Configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _filterStorage = filterStorage ?? new LoginGateIpAddrFilterStorage();
        _blockIpFile = blockIpFile ?? throw new ArgumentNullException(nameof(blockIpFile));
        _blockIpAreaFile = blockIpAreaFile ?? throw new ArgumentNullException(nameof(blockIpAreaFile));
        _dialogs = dialogs ?? new LoginGateConfigurationDialogPresenter();
        AddressFilter = new LoginGateIpAddrFilter(this, _filterStorage,
            blockIpFile: _blockIpFile, blockIpAreaFile: _blockIpAreaFile);
    }

    /// <summary>Creates a complete settings/filter adapter backed by the legacy Config.ini and block-list files.</summary>
    public static LoginGateConfigurationHostAdapter OpenDefault(
        string configFile = DefaultConfigFile,
        string blockIpFile = LoginGateIpAddrFilter.DefaultBlockIpFile,
        string blockIpAreaFile = LoginGateIpAddrFilter.DefaultBlockIpAreaFile)
    {
        ArgumentException.ThrowIfNullOrEmpty(configFile);
        var config = new TConfigMgr(configFile, fileName => new WindowsProfileIniFile(fileName));
        var host = new LoginGateConfigurationHostAdapter(config,
            blockIpFile: blockIpFile, blockIpAreaFile: blockIpAreaFile);
        try
        {
            host.LoadConfiguration();
            host.LoadBlockedIpList();
            host.LoadBlockedIpAreaList();
            return host;
        }
        catch
        {
            host.Dispose();
            throw;
        }
    }

    public TConfigMgr Configuration { get; }
    public LoginGateIpAddrFilter AddressFilter { get; }
    public bool CheckNullSession => Volatile.Read(ref Configuration.m_fCheckNullSession);
    public int MaxConnectOfIp => Volatile.Read(ref Configuration.m_nMaxConnectOfIP);
    public bool CheckNewIdOfIp => Volatile.Read(ref Configuration.m_fCheckNewIDOfIP);
    public int CheckNewIdOfIpThreshold => Volatile.Read(ref Configuration.m_nCheckNewIDOfIP);

    public void LoadConfiguration()
    {
        ThrowIfDisposed();
        Configuration.LoadConfig();
    }

    public void LoadBlockedIpList()
    {
        ThrowIfDisposed();
        AddressFilter.LoadBlockIpList();
    }

    public void LoadBlockedIpAreaList()
    {
        ThrowIfDisposed();
        AddressFilter.LoadBlockIpAreaList();
    }

    public void SaveBlockedIpList()
    {
        ThrowIfDisposed();
        AddressFilter.SaveBlockIpList();
    }

    public void SaveBlockedIpAreaList()
    {
        ThrowIfDisposed();
        AddressFilter.SaveBlockIpAreaList();
    }

    public DialogResult ShowConfigurationDialog(bool ipFilter, IWin32Window owner)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(owner);
        return ipFilter
            ? _dialogs.ShowIpFilterConfiguration(this, owner)
            : _dialogs.ShowGeneralConfiguration(Configuration, owner);
    }

    /// <summary>Adds a valid persistent single-address rule and updates the live filter.</summary>
    public bool AddBlockedIp(string ip)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(ip);
        if (!LoginGateIpAddrFilter.TryParseIpv4(ip, out _)) return false;
        lock (_fileLock)
        {
            if (AddressFilter.BlockIpList.Contains(ip, StringComparer.OrdinalIgnoreCase)) return false;
            AddressFilter.AddToBlockIpList(ip);
            AddressFilter.SaveBlockIpList();
        }
        return true;
    }

    /// <summary>Adds a valid persistent IPv4 range and updates the live filter.</summary>
    public bool AddBlockedIpArea(string range)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(range);
        int separator = range.IndexOf('-');
        if (separator <= 0 || separator == range.Length - 1 || range.IndexOf('-', separator + 1) >= 0 ||
            !LoginGateIpAddrFilter.TryParseIpv4(range[..separator], out _) ||
            !LoginGateIpAddrFilter.TryParseIpv4(range[(separator + 1)..], out _))
            return false;

        lock (_fileLock)
        {
            if (AddressFilter.BlockIpAreaList.Contains(range, StringComparer.OrdinalIgnoreCase)) return false;
            var lines = AddressFilter.BlockIpAreaList.ToList();
            lines.Add(range);
            _filterStorage.WriteLines(_blockIpAreaFile, lines);
            AddressFilter.LoadBlockIpAreaList();
        }
        return true;
    }

    public bool RemoveBlockedIp(string ip)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(ip);
        lock (_fileLock)
        {
            string[] remaining = AddressFilter.BlockIpList
                .Where(item => !string.Equals(item, ip, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (remaining.Length == AddressFilter.BlockIpList.Count) return false;
            _filterStorage.WriteLines(_blockIpFile, remaining);
            AddressFilter.LoadBlockIpList();
        }
        return true;
    }

    public bool RemoveBlockedIpArea(string range)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(range);
        lock (_fileLock)
        {
            string[] remaining = AddressFilter.BlockIpAreaList
                .Where(item => !string.Equals(item, range, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (remaining.Length == AddressFilter.BlockIpAreaList.Count) return false;
            _filterStorage.WriteLines(_blockIpAreaFile, remaining);
            AddressFilter.LoadBlockIpAreaList();
        }
        return true;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Configuration.Dispose();
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}

/// <summary>Default modal presenters for the staged LoginGate configuration dialogs.</summary>
public sealed class LoginGateConfigurationDialogPresenter : ILoginGateConfigurationDialogPresenter
{
    public DialogResult ShowGeneralConfiguration(TConfigMgr configuration, IWin32Window owner) =>
        GeneralConfigForm.ShowForConfiguration(configuration, owner);

    public DialogResult ShowIpFilterConfiguration(LoginGateConfigurationHostAdapter host, IWin32Window owner)
    {
        using var form = new LoginGateIpFilterForm(host);
        return form.ShowDialog(owner);
    }
}

/// <summary>A small persistent block-list editor backed by the existing IP-filter storage contract.</summary>
[System.ComponentModel.DesignerCategory("Form")]
public sealed partial class LoginGateIpFilterForm : Form
{
    private readonly LoginGateConfigurationHostAdapter _host;

    public LoginGateIpFilterForm(LoginGateConfigurationHostAdapter host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeComponent();
        LoadConfigurationValues();
        RefreshLists();
    }

    private void AddIp()
    {
        string? value = PromptForText("添加永久过滤 IP", "请输入 IPv4 地址:");
        if (value is not null) _host.AddBlockedIp(value);
        RefreshLists();
    }

    private void AddIp(string value)
    {
        _host.AddBlockedIp(value);
        RefreshLists();
    }

    private void RemoveIp()
    {
        if (ListBoxBlockList!.SelectedItem is string ip) _host.RemoveBlockedIp(ip);
        RefreshLists();
    }

    private void AddArea()
    {
        string? value = PromptForText("添加 IP 段", "请输入 IPv4 范围 (起始-结束):");
        if (value is not null) _host.AddBlockedIpArea(value);
        RefreshLists();
    }

    private void RemoveArea()
    {
        if (ListBoxIPAreaFilter!.SelectedItem is string range) _host.RemoveBlockedIpArea(range);
        RefreshLists();
    }

    private void LoadConfigurationValues()
    {
        TConfigMgr config = _host.Configuration;
        etMaxConnectOfIP.Value = Clamp(config.m_nMaxConnectOfIP, etMaxConnectOfIP.Minimum, etMaxConnectOfIP.Maximum);
        etClientTimeOutTime.Value = Clamp(config.m_nClientTimeOutTime / 1000, etClientTimeOutTime.Minimum, etClientTimeOutTime.Maximum);
        etMaxClientMsgCount.Value = Clamp(config.m_nMaxClientPacketCount, etMaxClientMsgCount.Minimum, etMaxClientMsgCount.Maximum);
        etNomClientPacketSize.Value = Clamp(config.m_nNomClientPacketSize, etNomClientPacketSize.Minimum, etNomClientPacketSize.Maximum);
        cbDefenceCC.Checked = config.m_fDefenceCCPacket;
        cbCheckNullConnect.Checked = config.m_fCheckNullSession;
        cbKickOverPacketSize.Checked = config.m_fKickOverPacketSize;
        cbCheckNewIDOfIP.Checked = config.m_fCheckNewIDOfIP;
        TrackBarIDLimitLevel.Value = Math.Clamp(config.m_nCheckNewIDOfIP, TrackBarIDLimitLevel.Minimum, TrackBarIDLimitLevel.Maximum);
        rdDisConnect.Checked = config.m_tBlockIPMethod == BlockIpMethod.Disconnect;
        rdAddTempList.Checked = config.m_tBlockIPMethod == BlockIpMethod.TemporaryBlock;
        rdAddBlockList.Checked = config.m_tBlockIPMethod == BlockIpMethod.PermanentBlock;
    }

    private static decimal Clamp(int value, decimal minimum, decimal maximum) =>
        Math.Clamp((decimal)value, minimum, maximum);

    private void SaveConfiguration()
    {
        TConfigMgr config = _host.Configuration;
        config.m_nMaxConnectOfIP = decimal.ToInt32(etMaxConnectOfIP.Value);
        config.m_nClientTimeOutTime = decimal.ToInt32(etClientTimeOutTime.Value) * 1000;
        config.m_nMaxClientPacketCount = decimal.ToInt32(etMaxClientMsgCount.Value);
        config.m_nNomClientPacketSize = decimal.ToInt32(etNomClientPacketSize.Value);
        config.m_fDefenceCCPacket = cbDefenceCC.Checked;
        config.m_fCheckNullSession = cbCheckNullConnect.Checked;
        config.m_fKickOverPacketSize = cbKickOverPacketSize.Checked;
        config.m_fCheckNewIDOfIP = cbCheckNewIDOfIP.Checked;
        config.m_nCheckNewIDOfIP = TrackBarIDLimitLevel.Value;
        config.m_tBlockIPMethod = rdAddBlockList.Checked ? BlockIpMethod.PermanentBlock
            : rdAddTempList.Checked ? BlockIpMethod.TemporaryBlock : BlockIpMethod.Disconnect;
        config.SaveConfig(1);
        _host.SaveBlockedIpList();
        _host.SaveBlockedIpAreaList();
        btnSave.Enabled = false;
    }

    private void MarkConfigurationChanged(object? sender, EventArgs e)
    {
        if (btnSave is not null) btnSave.Enabled = true;
    }

    private void RefreshIpList(object? sender, EventArgs e) => RefreshLists();

    private void AddCurrentIp(object? sender, EventArgs e) => AddIp();
    private void DeleteCurrentIp(object? sender, EventArgs e) => RemoveIp();
    private void AddCurrentArea(object? sender, EventArgs e) => AddArea();
    private void DeleteCurrentArea(object? sender, EventArgs e) => RemoveArea();

    private void SaveClick(object? sender, EventArgs e) => SaveConfiguration();
    private void CloseClick(object? sender, EventArgs e) => Close();

    private void HandleNumericChanged(object? sender, EventArgs e) => MarkConfigurationChanged(sender, e);
    private void HandleSwitchChanged(object? sender, EventArgs e) => MarkConfigurationChanged(sender, e);
    private void HandleBlockMethodChanged(object? sender, EventArgs e)
    {
        if (sender is not RadioButton { Checked: true }) return;
        MarkConfigurationChanged(sender, e);
    }

    private void HandleContextMenuItem(ContextMenuStrip menu, ToolStripMenuItem item)
    {
        string caption = item.Text ?? string.Empty;
        if (ReferenceEquals(menu, ActiveListPopupMenu))
        {
            if (caption.Contains("排序", StringComparison.Ordinal)) SortList(ListBoxActiveList!);
            else if (caption.Contains("加入永久", StringComparison.Ordinal) && ListBoxActiveList!.SelectedItem is string ip) AddIp(ip);
            return;
        }
        if (ReferenceEquals(menu, TempBlockListPopupMenu))
        {
            if (caption.Contains("排序", StringComparison.Ordinal)) SortList(ListBoxTempList!);
            return; // The standalone config host has no live temporary-list owner.
        }
        if (ReferenceEquals(menu, BlockListPopupMenu))
        {
            if (caption.Contains("排序", StringComparison.Ordinal)) SortList(ListBoxBlockList!);
            else if (caption.Contains("增加", StringComparison.Ordinal)) AddIp();
            else if (caption.Contains("全部删除", StringComparison.Ordinal))
            {
                foreach (string ip in _host.AddressFilter.BlockIpList.ToArray()) _host.RemoveBlockedIp(ip);
                RefreshLists();
            }
            else if (caption.Contains("删除", StringComparison.Ordinal)) RemoveIp();
            return;
        }
        if (ReferenceEquals(menu, PopupMenu_IPAreaFilter))
        {
            if (caption.Contains("修改", StringComparison.Ordinal) && ListBoxIPAreaFilter!.SelectedItem is string selected)
            {
                string? replacement = PromptForText("修改 IP 段", "请输入 IPv4 范围 (起始-结束):", selected);
                if (replacement is not null)
                {
                    _host.RemoveBlockedIpArea(selected);
                    _host.AddBlockedIpArea(replacement);
                    RefreshLists();
                }
            }
            else if (caption.Contains("增加", StringComparison.Ordinal)) AddArea();
            else if (caption.Contains("全部删除", StringComparison.Ordinal))
            {
                foreach (string area in _host.AddressFilter.BlockIpAreaList.ToArray()) _host.RemoveBlockedIpArea(area);
                RefreshLists();
            }
            else if (caption.Contains("删除", StringComparison.Ordinal)) RemoveArea();
        }
    }

    private static void SortList(ListBox list)
    {
        string? selected = list.SelectedItem as string;
        string[] sorted = list.Items.Cast<object>().Select(item => Convert.ToString(item) ?? string.Empty)
            .OrderBy(item => item, StringComparer.CurrentCultureIgnoreCase).ToArray();
        list.BeginUpdate();
        list.Items.Clear();
        list.Items.AddRange(sorted);
        if (selected is not null) list.SelectedItem = selected;
        list.EndUpdate();
    }

    private static string? PromptForText(string title, string prompt, string initialValue = "")
    {
        using var dialog = new Form
        {
            Text = title,
            ClientSize = new Size(350, 105),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false
        };
        var label = new Label { Text = prompt, Left = 8, Top = 8, Width = 332, Height = 20 };
        var input = new TextBox { Left = 8, Top = 31, Width = 332, Text = initialValue };
        var ok = new Button { Text = "确定", Left = 176, Top = 66, Width = 78, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "取消", Left = 262, Top = 66, Width = 78, DialogResult = DialogResult.Cancel };
        dialog.Controls.AddRange(new Control[] { label, input, ok, cancel });
        dialog.AcceptButton = ok;
        dialog.CancelButton = cancel;
        return dialog.ShowDialog() == DialogResult.OK ? input.Text.Trim() : null;
    }

    private void RefreshLists()
    {
        ListBoxBlockList.BeginUpdate();
        ListBoxIPAreaFilter.BeginUpdate();
        try
        {
            ListBoxBlockList.Items.Clear();
            ListBoxBlockList.Items.AddRange(_host.AddressFilter.BlockIpList.Cast<object>().ToArray());
            ListBoxIPAreaFilter.Items.Clear();
            ListBoxIPAreaFilter.Items.AddRange(_host.AddressFilter.BlockIpAreaList.Cast<object>().ToArray());
        }
        finally
        {
            ListBoxBlockList.EndUpdate();
            ListBoxIPAreaFilter.EndUpdate();
        }
    }
}

/// <summary>Windows profile API implementation of the legacy TIniFile boundary.</summary>
public sealed class WindowsProfileIniFile : ILoginGateIniFile
{
    private readonly string _fileName;
    private bool _disposed;

    public WindowsProfileIniFile(string fileName)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("LoginGate profile INI files require Windows.");
        _fileName = Path.GetFullPath(fileName);
    }

    public string ReadString(string section, string ident, string defaultValue)
    {
        ThrowIfDisposed();
        var buffer = new System.Text.StringBuilder(512);
        uint copied;
        while (true)
        {
            copied = GetPrivateProfileStringW(section, ident, defaultValue, buffer, (uint)buffer.Capacity, _fileName);
            if (copied < buffer.Capacity - 1 || buffer.Capacity >= 32_768) break;
            buffer.EnsureCapacity(Math.Min(buffer.Capacity * 2, 32_768));
        }
        return buffer.ToString();
    }

    public void WriteString(string section, string ident, string value)
    {
        ThrowIfDisposed();
        if (!WritePrivateProfileStringW(section, ident, value, _fileName))
            throw new IOException($"Could not write [{section}] {ident} to {_fileName}.",
                new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
    }

    public int ReadInteger(string section, string ident, int defaultValue)
    {
        ThrowIfDisposed();
        // TIniFile.ReadInteger delegates to StrToIntDef(ReadString(...)). Reading
        // the profile text is necessary here: GetPrivateProfileIntW turns malformed
        // values into zero, while Delphi preserves the caller's default.
        return TryParseDelphiInteger(ReadString(section, ident, string.Empty), out int value)
            ? value
            : defaultValue;
    }

    // TIniFile.WriteInteger delegates through IntToStr, which writes invariant ASCII
    // digits and a leading '-' independently of the user's current locale.  Keep the
    // physical profile value parseable by GetPrivateProfileIntW for every culture.
    public void WriteInteger(string section, string ident, int value) => WriteString(section, ident, value.ToString(CultureInfo.InvariantCulture));

    public bool ReadBool(string section, string ident, bool defaultValue)
    {
        // TIniFile.ReadBool is an integer-backed flag, so textual True/False are
        // not special values; malformed text falls back to the supplied default.
        return ReadInteger(section, ident, defaultValue ? 1 : 0) != 0;
    }

    public void WriteBool(string section, string ident, bool value) => WriteString(section, ident, value ? "1" : "0");

    public double ReadFloat(string section, string ident, double defaultValue) =>
        double.TryParse(ReadString(section, ident, defaultValue.ToString("G", CultureInfo.CurrentCulture)),
            NumberStyles.Float, CultureInfo.CurrentCulture, out double value) ? value : defaultValue;

    public void WriteFloat(string section, string ident, double value) => WriteString(section, ident, value.ToString("G", CultureInfo.CurrentCulture));
    public void Dispose() => _disposed = true;

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private static bool TryParseDelphiInteger(string? text, out int value)
    {
        value = 0;
        if (string.IsNullOrEmpty(text)) return false;

        // SysUtils.Trim removes U+0000..U+0020 only. Keep NBSP and other Unicode
        // separators as data so they do not accidentally become valid integers.
        int start = 0;
        int end = text.Length;
        while (start < end && text[start] <= '\x20') start++;
        while (end > start && text[end - 1] <= '\x20') end--;
        if (start == end) return false;

        ReadOnlySpan<char> token = text.AsSpan(start, end - start);
        bool negative = token[0] == '-';
        bool positive = token[0] == '+';
        int offset = (negative || positive) ? 1 : 0;
        if (offset == token.Length) return false;
        ReadOnlySpan<char> digits = token[offset..];

        if (digits.Length > 1 && digits[0] == '$')
        {
            if (!uint.TryParse(digits[1..], NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint raw)) return false;
            long signed = negative ? -(long)raw : raw;
            if (signed < int.MinValue || signed > int.MaxValue) return false;
            value = (int)signed;
            return true;
        }

        return int.TryParse(token, NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out value);
    }


    [DllImport("kernel32.dll", EntryPoint = "GetPrivateProfileStringW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetPrivateProfileStringW(string section, string ident, string defaultValue,
        System.Text.StringBuilder returnedString, uint size, string fileName);

    [DllImport("kernel32.dll", EntryPoint = "WritePrivateProfileStringW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WritePrivateProfileStringW(string section, string ident, string? value, string fileName);
}
