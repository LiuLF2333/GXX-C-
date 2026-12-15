using System.Globalization;
using System.Net;
using GameOfGeeM2.CSharp.LogDataServer;

namespace GameOfGeeM2.CSharp.LogDataServer.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (!TryParseArguments(args, out var options, out var error))
            return Fail(error);

        if (options.Headless)
            return RunHeadlessAsync(options).GetAwaiter().GetResult();

        ApplicationConfiguration.Initialize();
        Application.Run(new LogDataServerForm(options.IniPath));
        return 0;
    }

    internal static bool TryParseArguments(string[] args, out LaunchOptions options, out string error)
    {
        var headless = false;
        var ini = Path.Combine(Environment.CurrentDirectory, "LogData.ini");
        int? duration = null;
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--headless", StringComparison.Ordinal)) headless = true;
            else if (string.Equals(args[i], "--ini", StringComparison.Ordinal) && i + 1 < args.Length && !string.IsNullOrWhiteSpace(args[i + 1]))
                ini = args[++i];
            else if (string.Equals(args[i], "--duration-seconds", StringComparison.Ordinal) && i + 1 < args.Length &&
                     int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) && parsed > 0)
                duration = int.Parse(args[++i], CultureInfo.InvariantCulture);
            else
            {
                options = default;
                error = "Usage: GameOfGeeM2.LogDataServer.exe [--ini <LogData.ini>] [--headless [--duration-seconds <seconds>]]";
                return false;
            }
        }

        if (duration.HasValue && !headless)
        {
            options = default;
            error = "--duration-seconds requires --headless.";
            return false;
        }
        options = new LaunchOptions(Path.GetFullPath(ini), headless, duration);
        error = string.Empty;
        return true;
    }

    private static async Task<int> RunHeadlessAsync(LaunchOptions launch)
    {
        using var cancellation = new CancellationTokenSource();
        using var handler = new ConsoleCancelHandler(cancellation);
        try
        {
            var runtime = CreateRuntime(launch.IniPath, Console.WriteLine);
            await using (runtime.ConfigureAwait(false))
            {
                await runtime.StartAsync(cancellation.Token).ConfigureAwait(false);
                Console.WriteLine($"RUNNING UDP={runtime.UdpLocalEndPoint} TCP={runtime.ControlLocalEndPoint?.ToString() ?? "disabled"}");
                if (launch.DurationSeconds is int seconds)
                    await Task.Delay(TimeSpan.FromSeconds(seconds), cancellation.Token).ConfigureAwait(false);
                else
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellation.Token).ConfigureAwait(false);
                return 0;
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { return 0; }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"LogDataServer failed: {ex.GetBaseException().Message}");
            return 1;
        }
    }

    internal static LogDataServerRuntime CreateRuntime(string iniPath, Action<string> status)
    {
        string fullIni = Path.GetFullPath(iniPath);
        string iniDirectory = Path.GetDirectoryName(fullIni)!;
        var loaded = LogDataServerOptions.LoadFromIni(fullIni, Path.Combine(iniDirectory, "ControlIP.txt"), status: status);
        var baseDirectory = Path.IsPathRooted(loaded.BaseDirectory)
            ? loaded.BaseDirectory
            : Path.GetFullPath(Path.Combine(iniDirectory, loaded.BaseDirectory));
        return new LogDataServerRuntime(new LogDataServerOptions
        {
            BaseDirectory = baseDirectory,
            ServerName = loaded.ServerName,
            UdpPort = loaded.UdpPort,
            ControlPort = loaded.ControlPort,
            EnableControlServer = loaded.EnableControlServer,
            UdpBindAddress = loaded.UdpBindAddress,
            ControlBindAddress = loaded.ControlBindAddress,
            ControlPassword = loaded.ControlPassword,
            AllowedControlAddresses = loaded.AllowedControlAddresses,
            AnsiEncoding = loaded.AnsiEncoding,
            Status = status
        });
    }

    private static int Fail(string message)
    {
        try { MessageBox.Show(message, "LogDataServer", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        catch { Console.Error.WriteLine(message); }
        return 2;
    }

    internal readonly record struct LaunchOptions(string IniPath, bool Headless, int? DurationSeconds);

    private sealed class ConsoleCancelHandler : IDisposable
    {
        private readonly ConsoleCancelEventHandler _handler;
        public ConsoleCancelHandler(CancellationTokenSource cancellation)
        {
            _handler = (_, e) => { e.Cancel = true; cancellation.Cancel(); };
            Console.CancelKeyPress += _handler;
        }
        public void Dispose() => Console.CancelKeyPress -= _handler;
    }
}

internal sealed partial class LogDataServerForm : Form
{
    private readonly string _iniPath;
    private LogDataServerRuntime? _runtime;
    private bool _closing;

    public LogDataServerForm(string iniPath)
    {
        _iniPath = iniPath;
        InitializeComponent();
        _start.Click += async (_, _) => await StartServerAsync();
        _stop.Click += async (_, _) => await StopServerAsync();
        _queryMenu.Click += (_, _) => LogManageForm.ShowLogManage(this, ResolveBaseDirectory());
        _remoteSettingsMenu.Click += (_, _) => AddLog("远程查询设置由 LogData.ini 和 ControlIP.txt 提供。");
        _log.DoubleClick += (_, _) => _log.Clear();
        _log.ContextMenuStrip = new ContextMenuStrip();
        _log.ContextMenuStrip.Items.Add("查询日志", null, (_, _) => LogManageForm.ShowLogManage(this, ResolveBaseDirectory()));
        FormClosing += async (_, e) =>
        {
            if (_closing || _runtime is null) return;
            e.Cancel = true;
            _closing = true;
            await StopServerAsync();
            BeginInvoke(Close);
        };
    }

    private string ResolveBaseDirectory()
    {
        var loaded = LogDataServerOptions.LoadFromIni(_iniPath, Path.Combine(Path.GetDirectoryName(_iniPath)!, "ControlIP.txt"));
        return Path.IsPathRooted(loaded.BaseDirectory)
            ? loaded.BaseDirectory
            : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(_iniPath)!, loaded.BaseDirectory));
    }

    private async Task StartServerAsync()
    {
        _start.Enabled = false;
        try
        {
            _runtime = Program.CreateRuntime(_iniPath, AddLog);
            await _runtime.StartAsync();
            _status.Text = $"运行中: UDP {_runtime.UdpLocalEndPoint}; TCP {_runtime.ControlLocalEndPoint?.ToString() ?? "未启用"}";
        _stop.Enabled = true;
        }
        catch (Exception ex)
        {
            AddLog("服务启动失败: " + ex.GetBaseException().Message);
            if (_runtime is not null) await _runtime.DisposeAsync();
            _runtime = null;
            _status.Text = "启动失败";
            _start.Enabled = true;
        }
    }

    private async Task StopServerAsync()
    {
        var runtime = _runtime;
        _runtime = null;
        if (runtime is not null) await runtime.DisposeAsync();
        _status.Text = "已停止";
        _stop.Enabled = false;
        _start.Enabled = !_closing;
    }

    private void AddLog(string message)
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired) { BeginInvoke(new Action<string>(AddLog), message); return; }
        _log.AppendText($"{DateTime.Now:HH:mm:ss} {message}{Environment.NewLine}");
    }
}
