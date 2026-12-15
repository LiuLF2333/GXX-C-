using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.Launcher;

public sealed record LauncherPackResult(string StandardOutput, string StandardError, bool TimedOut, int? ExitCode);

/// <summary>Host services used by the launcher configuration window.</summary>
public interface ILauncherConfigHost
{
    string ApplicationDirectory { get; }
    bool FileExists(string path);
    bool DirectoryExists(string path);
    string? ChooseClientExecutable(string initialDirectory);
    string? ChooseSourceDirectory(string title);
    string ReadIniString(string path, string section, string key, string defaultValue);
    int ReadIniInteger(string path, string section, string key, int defaultValue);
    bool ReadIniBoolean(string path, string section, string key, bool defaultValue);
    void WriteIniString(string path, string section, string key, string value);
    void WriteIniInteger(string path, string section, string key, int value);
    void WriteIniBoolean(string path, string section, string key, bool value);
    Task<LauncherPackResult> RunPackerAsync(string executable, string clientDirectory,
        string sourceDirectory, string planName, TimeSpan timeout, CancellationToken cancellationToken = default);
    long GetFileSize(string path);
    void ShowMessage(string message);
    void OpenDirectory(string path);
    void LaunchExecutable(string path, string workingDirectory);
    void TerminateApplication();
}

/// <summary>
/// Default Windows adapter. Hosts may supply a custom INI implementation or process launcher
/// while keeping the configuration form's behavior unchanged.
/// </summary>
public sealed class WindowsLauncherConfigHost : ILauncherConfigHost
{
    public string ApplicationDirectory { get; }

    public WindowsLauncherConfigHost(string? applicationDirectory = null) =>
        ApplicationDirectory = Path.GetFullPath(applicationDirectory ?? AppContext.BaseDirectory);

    /// <summary>
    /// Delphi's <c>TIniFile</c> reads and writes the process Windows ANSI code page.
    /// Keep the adapter tied to the system ACP instead of assuming CP936; this matters
    /// when the launcher is deployed on a non-Chinese Windows installation.
    /// </summary>
    public static Encoding SystemAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : Encoding.Default.CodePage;
        return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    public bool FileExists(string path) => File.Exists(path);
    public bool DirectoryExists(string path) => Directory.Exists(path);

    public string? ChooseClientExecutable(string initialDirectory)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "选择 Client.exe",
            Filter = "Client.exe|Client.exe|可执行文件(*.exe)|*.exe",
            InitialDirectory = Directory.Exists(initialDirectory) ? initialDirectory : ApplicationDirectory,
            FileName = "Client.exe"
        };
        return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
    }

    public string? ChooseSourceDirectory(string title)
    {
        using var dialog = new FolderBrowserDialog { Description = title, ShowNewFolderButton = false };
        return dialog.ShowDialog() == DialogResult.OK ? dialog.SelectedPath : null;
    }

    public string ReadIniString(string path, string section, string key, string defaultValue) =>
        ReadIni(path).TryGetValue((section, key), out string? value) ? value : defaultValue;

    public int ReadIniInteger(string path, string section, string key, int defaultValue) =>
        ParseDelphiInteger(ReadIniString(path, section, key, string.Empty), defaultValue);

    public bool ReadIniBoolean(string path, string section, string key, bool defaultValue)
    {
        string raw = ReadIniString(path, section, key, string.Empty);
        // Delphi's TCustomIniFile.ReadBool delegates to ReadInteger, so signed
        // and `$`-prefixed values follow SysUtils.StrToIntDef semantics.
        const int Missing = int.MinValue;
        int number = ParseDelphiInteger(raw, Missing);
        if (number != Missing) return number != 0;
        if (bool.TryParse(DelphiTrim(raw), out bool value)) return value;
        return defaultValue;
    }

    public void WriteIniString(string path, string section, string key, string value) =>
        UpdateIni(path, section, key, value);
    public void WriteIniInteger(string path, string section, string key, int value) =>
        UpdateIni(path, section, key, value.ToString(CultureInfo.CurrentCulture));
    public void WriteIniBoolean(string path, string section, string key, bool value) =>
        UpdateIni(path, section, key, value ? "1" : "0");

    public async Task<LauncherPackResult> RunPackerAsync(string executable, string clientDirectory,
        string sourceDirectory, string planName, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = Path.GetDirectoryName(executable) ?? ApplicationDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.ArgumentList.Add(clientDirectory);
        start.ArgumentList.Add(sourceDirectory);
        start.ArgumentList.Add(planName);

        using var process = new Process { StartInfo = start };
        if (!process.Start()) return new LauncherPackResult(string.Empty, "启动进程失败", false, null);
        Task<string> stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
        Task<string> stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);
        bool timedOut = false;
        try { await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            timedOut = true;
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        }
        string output = await stdout.ConfigureAwait(false);
        string error = await stderr.ConfigureAwait(false);
        return new LauncherPackResult(output, error, timedOut, process.ExitCode);
    }

    public long GetFileSize(string path) => new FileInfo(path).Length;
    public void ShowMessage(string message) => MessageBox.Show(message, "登录器配置工具", MessageBoxButtons.OK, MessageBoxIcon.Information);
    public void OpenDirectory(string path) => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    public void LaunchExecutable(string path, string workingDirectory) =>
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = workingDirectory });
    public void TerminateApplication() => Application.Exit();

    private static Dictionary<(string Section, string Key), string> ReadIni(string path)
    {
        var values = new Dictionary<(string, string), string>(new IniKeyComparer());
        if (!File.Exists(path)) return values;
        string section = string.Empty;
        foreach (string sourceLine in File.ReadAllLines(path, SystemAnsiEncoding()))
        {
            string line = sourceLine.Trim();
            if (line.Length == 0 || line[0] is ';' or '#') continue;
            if (line[0] == '[' && line[^1] == ']') { section = line[1..^1].Trim(); continue; }
            int equals = line.IndexOf('=');
            if (equals > 0) values[(section, line[..equals].Trim())] = line[(equals + 1)..].Trim();
        }
        return values;
    }

    private static void UpdateIni(string path, string section, string key, string value)
    {
        Dictionary<(string Section, string Key), string> values = ReadIni(path);
        values[(section, key)] = value;
        var sections = new List<string>();
        foreach (var item in values.Keys)
            if (!sections.Contains(item.Section, StringComparer.OrdinalIgnoreCase)) sections.Add(item.Section);
        using var writer = new StreamWriter(path, false, SystemAnsiEncoding());
        foreach (string currentSection in sections)
        {
            writer.WriteLine($"[{currentSection}]");
            foreach (var pair in values)
                if (string.Equals(pair.Key.Section, currentSection, StringComparison.OrdinalIgnoreCase))
                    writer.WriteLine($"{pair.Key.Key}={pair.Value}");
            writer.WriteLine();
        }
    }

    private sealed class IniKeyComparer : IEqualityComparer<(string Section, string Key)>
    {
        public bool Equals((string Section, string Key) x, (string Section, string Key) y) =>
            StringComparer.OrdinalIgnoreCase.Equals(x.Section, y.Section) && StringComparer.OrdinalIgnoreCase.Equals(x.Key, y.Key);
        public int GetHashCode((string Section, string Key) value) => HashCode.Combine(
            StringComparer.OrdinalIgnoreCase.GetHashCode(value.Section), StringComparer.OrdinalIgnoreCase.GetHashCode(value.Key));
    }

    private static int ParseDelphiInteger(string value, int fallback)
    {
        string text = DelphiTrim(value);
        bool negative = text.StartsWith("-", StringComparison.Ordinal);
        if (negative || text.StartsWith("+", StringComparison.Ordinal)) text = text[1..];
        if (text.StartsWith("$", StringComparison.Ordinal) &&
            int.TryParse(text[1..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int hex))
            return negative ? unchecked(-hex) : hex;
        return int.TryParse((negative ? "-" : string.Empty) + text,
            NumberStyles.Integer, CultureInfo.CurrentCulture, out int number) ? number : fallback;
    }

    // SysUtils.Trim removes only characters <= U+0020; String.Trim would also
    // remove NBSP and therefore changes malformed/legacy INI edge cases.
    private static string DelphiTrim(string value)
    {
        int first = 0, last = value.Length - 1;
        while (first <= last && value[first] <= '\u0020') first++;
        while (last >= first && value[last] <= '\u0020') last--;
        return first > last ? string.Empty : value[first..(last + 1)];
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}

/// <summary>Executable settings represented by the shared 启动游戏.ini file.</summary>
public sealed record LauncherConfig(
    string Host = "127.0.0.1", int Port = 7000, string ServerCaption = "沉默世界",
    int Screen = 1, int BitCount = 16, bool WindowMode = true, bool VSync = true,
    string ClientExe = "", int MaxClient = 3, int Version = 3,
    string SourceDirectory = @"H:\GXX\GxxSource\GameOfGeeM2", string PlanName = "鬼服传3UI.pak");

/// <summary>WinForms port of the dynamically-built Delphi TfrmConfig window.</summary>
public sealed class LauncherConfigForm : Form
{
    private static readonly string[] ScreenModes = ["800x600", "1024x768", "1280x720", "1280x800", "1440x900", "1600x900", "1920x1080"];
    private static readonly string[] VersionNames = ["176", "185", "英雄版", "连击版", "传奇续章", "外传/新UI"];
    private readonly ILauncherConfigHost _host;
    private readonly TabControl _pages = new();
    private readonly TextBox _hostText = new();
    private readonly TextBox _portText = new();
    private readonly TextBox _captionText = new();
    private readonly ComboBox _screen = new();
    private readonly CheckBox _window = new();
    private readonly CheckBox _vsync = new();
    private readonly TextBox _bitCount = new();
    private readonly TextBox _client = new();
    private readonly TextBox _maxClient = new();
    private readonly ComboBox _version = new();
    private readonly CheckBox _sameDirectory = new();
    private readonly TextBox _sourceDirectory = new();
    private readonly TextBox _planName = new();
    private readonly CheckBox _runPackOnSave = new();
    private readonly TextBox _log = new();

    public LauncherConfigForm(ILauncherConfigHost? host = null)
    {
        _host = host ?? new WindowsLauncherConfigHost();
        BuildUi();
        LoadIni();
        Log("登录器配置工具已就绪。");
        Log("改完设置记得点[保存配置]；生成 ClientData.dat 需要 PackClientData.exe 在同一目录。");
    }

    public string IniPath => Path.Combine(_host.ApplicationDirectory, "启动游戏.ini");
    public string ClientDirectory
    {
        get
        {
            string? directory = Path.GetDirectoryName(_client.Text.Trim());
            return string.IsNullOrEmpty(directory) ? _host.ApplicationDirectory : directory;
        }
    }

    public string[] LogLines => _log.Lines;
    public LauncherConfig CurrentConfig => ReadControls();

    public void LoadIni()
    {
        _client.Text = Path.Combine(_host.ApplicationDirectory, "Client.exe");
        if (!_host.FileExists(IniPath)) return;
        {
            _hostText.Text = _host.ReadIniString(IniPath, "Login", "Host", "127.0.0.1");
            _portText.Text = _host.ReadIniInteger(IniPath, "Login", "Port", 7000).ToString(CultureInfo.CurrentCulture);
            _captionText.Text = _host.ReadIniString(IniPath, "Login", "ServerCaption", "沉默世界");
            _screen.SelectedIndex = ValidIndex(_host.ReadIniInteger(IniPath, "Login", "Screen", 1), ScreenModes.Length, 1);
            _bitCount.Text = _host.ReadIniInteger(IniPath, "Login", "BitCount", 16).ToString(CultureInfo.CurrentCulture);
            _window.Checked = _host.ReadIniBoolean(IniPath, "Login", "WindowMode", true);
            _vsync.Checked = _host.ReadIniBoolean(IniPath, "Login", "VSync", true);
            _client.Text = _host.ReadIniString(IniPath, "Login", "ClientExe", _client.Text);
            _maxClient.Text = _host.ReadIniInteger(IniPath, "Login", "MaxClient", 3).ToString(CultureInfo.CurrentCulture);
            _version.SelectedIndex = ValidIndex(_host.ReadIniInteger(IniPath, "Login", "Version", 3), VersionNames.Length, 3);
            _sourceDirectory.Text = _host.ReadIniString(IniPath, "Pack", "SrcDir", @"H:\GXX\GxxSource\GameOfGeeM2");
            _planName.Text = _host.ReadIniString(IniPath, "Pack", "PlanName", "鬼服传3UI.pak");
        }
        Log("已读取 " + IniPath);
        string configuredClient = _host.ReadIniString(IniPath, "Login", "ClientExe", string.Empty);
        if (configuredClient.Length > 0 && !_host.FileExists(configuredClient))
            Log("注意：配置里的 Client.exe 不存在 -> " + configuredClient);
    }

    public void SaveIni()
    {
        LauncherConfig config = ReadControls();
        _host.WriteIniString(IniPath, "Login", "Host", config.Host);
        _host.WriteIniInteger(IniPath, "Login", "Port", config.Port);
        _host.WriteIniString(IniPath, "Login", "ServerCaption", config.ServerCaption);
        _host.WriteIniInteger(IniPath, "Login", "Screen", config.Screen);
        _host.WriteIniInteger(IniPath, "Login", "BitCount", config.BitCount);
        _host.WriteIniBoolean(IniPath, "Login", "WindowMode", config.WindowMode);
        _host.WriteIniBoolean(IniPath, "Login", "VSync", config.VSync);
        _host.WriteIniString(IniPath, "Login", "ClientExe", config.ClientExe);
        _host.WriteIniInteger(IniPath, "Login", "MaxClient", config.MaxClient);
        _host.WriteIniInteger(IniPath, "Login", "Version", config.Version);
        _host.WriteIniString(IniPath, "Pack", "SrcDir", config.SourceDirectory);
        _host.WriteIniString(IniPath, "Pack", "PlanName", config.PlanName);
        Log("已保存 " + IniPath);
    }

    public async Task PackAsync()
    {
        SaveIni();
        string packer = Path.Combine(_host.ApplicationDirectory, "PackClientData.exe");
        if (!_host.FileExists(packer))
        {
            Log("[错误] 找不到 " + packer);
            _host.ShowMessage("找不到 PackClientData.exe，请把它放到本工具同目录。");
            return;
        }

        LauncherConfig config = ReadControls();
        string command = $"\"{packer}\" \"{ClientDirectory}\" \"{config.SourceDirectory}\" \"{config.PlanName}\"";
        Log("执行: " + command);
        LauncherPackResult result;
        try
        {
            result = await _host.RunPackerAsync(packer, ClientDirectory, config.SourceDirectory, config.PlanName, TimeSpan.FromSeconds(60));
        }
        catch (Exception ex)
        {
            Log("[错误] 启动打包器失败: " + ex.Message);
            return;
        }
        if (result.TimedOut) Log("[警告] 打包器 60 秒未结束");
        Log("--- 打包器输出 ---");
        if (!string.IsNullOrEmpty(result.StandardOutput)) AppendLogText(result.StandardOutput);
        if (!string.IsNullOrEmpty(result.StandardError)) AppendLogText(result.StandardError);
        string outputFile = Path.Combine(ClientDirectory, "ClientData.dat");
        if (_host.FileExists(outputFile)) Log($"完成：{outputFile}（{_host.GetFileSize(outputFile)} 字节）");
    }

    public void OpenClientDirectory()
    {
        string directory = ClientDirectory;
        if (!_host.DirectoryExists(directory))
        {
            _host.ShowMessage("目录不存在：" + directory);
            return;
        }
        _host.OpenDirectory(directory);
    }

    public void LaunchConfiguredLauncher()
    {
        SaveIni();
        string launcher = Path.Combine(_host.ApplicationDirectory, "启动游戏.exe");
        if (!_host.FileExists(launcher)) launcher = Path.Combine(_host.ApplicationDirectory, "Launcher.exe");
        if (!_host.FileExists(launcher))
        {
            _host.ShowMessage("找不到启动器（启动游戏.exe / Launcher.exe），请放在本工具同目录。");
            return;
        }
        _host.LaunchExecutable(launcher, Path.GetDirectoryName(launcher) ?? _host.ApplicationDirectory);
        Log("已启动 " + launcher);
    }

    private void BuildUi()
    {
        Text = "登录器配置工具";
        Name = "TfrmConfig";
        FormBorderStyle = FormBorderStyle.Sizable;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(640, 460);
        MinimumSize = new Size(560, 400);
        Font = new Font("宋体", 9f, FontStyle.Regular, GraphicsUnit.Point);
        _pages.SetBounds(8, 8, ClientSize.Width - 16, ClientSize.Height - 76);
        _pages.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _pages.SelectedIndexChanged += (_, _) => { /* source reserves this for page refresh */ };
        Controls.Add(_pages);
        TabPage server = AddPage(" 服务器设置 ");
        _captionText.Text = "沉默世界";
        _hostText.Text = "127.0.0.1";
        _portText.Text = "7000";
        AddLabel(server, "服务器名称", 16, 18, 70); _captionText.SetBounds(96, 18, 200, 24); server.Controls.Add(_captionText);
        AddLabel(server, "（显示在客户端标题上）", 304, 18, 200);
        AddLabel(server, "登录网关地址", 16, 50, 70); _hostText.SetBounds(96, 50, 200, 24); server.Controls.Add(_hostText);
        AddLabel(server, "登录网关端口", 16, 82, 70); _portText.SetBounds(96, 82, 80, 24); server.Controls.Add(_portText); AddLabel(server, "（LoginGate 的监听端口）", 184, 82, 240);

        TabPage display = AddPage(" 显示设置 ");
        _bitCount.Text = "16";
        AddLabel(display, "分辨率", 16, 18, 70); SetupCombo(_screen, ScreenModes, 96, 18, 120, 1); display.Controls.Add(_screen);
        AddLabel(display, "颜色位数", 16, 50, 70); _bitCount.SetBounds(96, 50, 60, 24); display.Controls.Add(_bitCount); AddLabel(display, "（客户端默认 16）", 164, 50, 200);
        SetupCheck(_window, "窗口模式", 96, 82, 120, true); display.Controls.Add(_window);
        SetupCheck(_vsync, "垂直同步", 96, 110, 120, true); display.Controls.Add(_vsync);

        TabPage client = AddPage(" 客户端设置 ");
        _maxClient.Text = "3";
        AddLabel(client, "Client.exe", 16, 18, 70); _client.SetBounds(96, 18, 360, 24); client.Controls.Add(_client);
        AddButton(client, "浏览...", 464, 17, 70, 25, BrowseClient);
        AddLabel(client, "多开数量", 16, 50, 70); _maxClient.SetBounds(96, 50, 60, 24); client.Controls.Add(_maxClient); AddLabel(client, "（1~30）", 164, 50, 100);
        AddLabel(client, "客户端版本", 16, 82, 70); SetupCombo(_version, VersionNames, 96, 82, 150, 3); client.Controls.Add(_version);
        SetupCheck(_sameDirectory, "客户端与配置工具在同一目录（保存时自动把 Client.exe 补上）", 96, 114, 470, true); client.Controls.Add(_sameDirectory);

        TabPage data = AddPage(" 配置数据 ");
        _sourceDirectory.Text = @"H:\GXX\GxxSource\GameOfGeeM2";
        _planName.Text = "鬼服传3UI.pak";
        AddLabel(data, "源码根目录", 16, 14, 70); _sourceDirectory.SetBounds(96, 14, 360, 24); data.Controls.Add(_sourceDirectory);
        AddButton(data, "浏览...", 464, 13, 70, 25, BrowseSource);
        AddLabel(data, "必备补丁名", 16, 44, 70); _planName.SetBounds(96, 44, 200, 24); data.Controls.Add(_planName); AddLabel(data, "（Data 目录下的 UI 补丁包名）", 304, 44, 240);
        SetupCheck(_runPackOnSave, "保存时自动重新生成 ClientData.dat", 96, 74, 300, false); data.Controls.Add(_runPackOnSave);
        AddButton(data, "生成 ClientData.dat", 16, 108, 130, 28, async (_, _) => await PackAsync());
        AddButton(data, "打开客户端目录", 154, 108, 110, 28, (_, _) => OpenClientDirectory());
        _log.Multiline = true; _log.ReadOnly = true; _log.WordWrap = false; _log.ScrollBars = ScrollBars.Both;
        _log.BackColor = SystemColors.Control; _log.SetBounds(16, 144, data.ClientSize.Width - 32, data.ClientSize.Height - 156);
        _log.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right; data.Controls.Add(_log);

        var save = new Button { Text = "保存配置", Bounds = new Rectangle(8, ClientSize.Height - 60, 130, 34), Anchor = AnchorStyles.Left | AnchorStyles.Bottom, DialogResult = DialogResult.None };
        save.Click += async (_, _) => { SaveIni(); if (_runPackOnSave.Checked) await PackAsync(); };
        Controls.Add(save); AcceptButton = save;
        var launch = new Button { Text = "试跑启动器", Bounds = new Rectangle(146, ClientSize.Height - 60, 130, 34), Anchor = AnchorStyles.Left | AnchorStyles.Bottom };
        launch.Click += (_, _) => LaunchConfiguredLauncher(); Controls.Add(launch);
        FormClosed += (_, _) => _host.TerminateApplication();
    }

    private TabPage AddPage(string caption) { var page = new TabPage(caption); _pages.TabPages.Add(page); return page; }
    private static void AddLabel(Control parent, string text, int x, int y, int width)
    {
        var label = new Label { Text = text, Bounds = new Rectangle(x, y + 3, width, 20), AutoSize = false };
        parent.Controls.Add(label);
    }
    private static void SetupCombo(ComboBox combo, string[] items, int x, int y, int width, int selectedIndex)
    {
        combo.SetBounds(x, y, width, 24); combo.DropDownStyle = ComboBoxStyle.DropDownList;
        combo.Items.AddRange(items); combo.SelectedIndex = selectedIndex;
    }
    private static void SetupCheck(CheckBox checkbox, string text, int x, int y, int width, bool value)
    {
        checkbox.Text = text; checkbox.SetBounds(x, y, width, 24); checkbox.Checked = value;
    }
    private static Button AddButton(Control parent, string text, int x, int y, int width, int height, EventHandler handler)
    {
        var button = new Button { Text = text, Bounds = new Rectangle(x, y, width, height) }; button.Click += handler; parent.Controls.Add(button); return button;
    }

    private void BrowseClient(object? sender, EventArgs e)
    {
        string initial = Path.GetDirectoryName(_client.Text) ?? _host.ApplicationDirectory;
        string? selected = _host.ChooseClientExecutable(initial);
        if (!string.IsNullOrEmpty(selected)) _client.Text = selected;
    }
    private void BrowseSource(object? sender, EventArgs e)
    {
        string? selected = _host.ChooseSourceDirectory("选择源码根目录（含 Client-HGE 的目录）");
        if (string.IsNullOrEmpty(selected)) return;
        _sourceDirectory.Text = selected; Log("源码根目录: " + selected);
    }

    private void Log(string message)
    {
        _log.AppendText(DateTime.Now.ToString("[HH:mm:ss] ", CultureInfo.InvariantCulture) + message + Environment.NewLine);
    }
    private void AppendLogText(string value)
    {
        _log.AppendText(value);
        if (!value.EndsWith('\n')) _log.AppendText(Environment.NewLine);
    }

    private LauncherConfig ReadControls() => new(
        _hostText.Text.Trim(), ParseInt(_portText.Text, 7000), _captionText.Text.Trim(),
        _screen.SelectedIndex, ParseInt(_bitCount.Text, 16), _window.Checked, _vsync.Checked,
        _client.Text.Trim(), ParseInt(_maxClient.Text, 3), _version.SelectedIndex,
        _sourceDirectory.Text.Trim(), _planName.Text.Trim());

    private static int ParseInt(string value, int fallback) => ParseDelphiInteger(value, fallback);

    private static int ParseDelphiInteger(string value, int fallback)
    {
        string text = value.Trim();
        bool negative = text.StartsWith("-", StringComparison.Ordinal);
        if (negative || text.StartsWith("+", StringComparison.Ordinal)) text = text[1..];
        if (text.StartsWith("$", StringComparison.Ordinal) &&
            int.TryParse(text[1..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int hex))
            return negative ? unchecked(-hex) : hex;
        return int.TryParse((negative ? "-" : string.Empty) + text,
            NumberStyles.Integer, CultureInfo.CurrentCulture, out int number) ? number : fallback;
    }
    private static int ValidIndex(int value, int count, int fallback) => value >= 0 && value < count ? value : fallback;
}
