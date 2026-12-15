using System.Globalization;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.LoginSrv;

namespace GameOfGeeM2.CSharp.LoginSrv.App;

/// <summary>Runnable WinForms shell for the migrated LMain startup lifecycle.</summary>
public sealed partial class LoginSrvMainForm : Form, ILoginSrvUiHost
{
    private TextBox _log => Memo1;
    private Label _status => Label1;
    private readonly System.Windows.Forms.Timer _startTimer = new() { Interval = 100, Enabled = false };
    private readonly System.Windows.Forms.Timer _executionTimer = new() { Interval = 100, Enabled = false };
    private readonly Func<ILoginSrvUiHost, LoginSrvApplicationBootstrap> _bootstrapFactory;
    private LoginSrvApplicationBootstrap? _bootstrap;
    private LoginSrvMainLifecycle? _lifecycle;
    private bool _closing;
    private bool _startAttempted;

    /// <summary>Design-time constructor; creates the visual tree without loading a host.</summary>
    public LoginSrvMainForm()
    {
        _bootstrapFactory = static _ => throw new InvalidOperationException("LoginSrv design-time form has no runtime host.");
        InitializeComponent();
    }

    public LoginSrvMainForm(Func<ILoginSrvUiHost, LoginSrvApplicationBootstrap> bootstrapFactory)
    {
        _bootstrapFactory = bootstrapFactory ?? throw new ArgumentNullException(nameof(bootstrapFactory));
        InitializeComponent();
        _startTimer.Tick += StartTimerTick;
        _executionTimer.Tick += ExecutionTimerTick;
        Shown += LoadHost;
        FormClosing += OnFormClosing;
        FormClosed += OnFormClosed;
        _startTimer.Enabled = true;
    }

    private void LoadHost(object? sender, EventArgs e)
    {
        try
        {
            _bootstrap = _bootstrapFactory(this);
            _lifecycle = new LoginSrvMainLifecycle(_bootstrap.Host);
            _startTimer.Start();
        }
        catch (Exception ex)
        {
            _status.Text = "00";
            AppendLog(ex.Message);
            MessageBox.Show(this, ex.Message, "LoginSrv host is required", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Close();
        }
    }

    private void StartTimerTick(object? sender, EventArgs e)
    {
        if (_startAttempted || _closing) return;
        _startAttempted = true;
        _startTimer.Stop();
        try
        {
            LoginSrvStartupResult result = (_lifecycle ?? throw new InvalidOperationException("LoginSrv host is not loaded.")).Start();
            _status.Text = result == LoginSrvStartupResult.Started ? "01" : "00";
        }
        catch (Exception ex)
        {
            _status.Text = "00";
            AppendLog("启动失败: " + ex.Message);
            MessageBox.Show(this, ex.ToString(), "LoginSrv 启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ExecutionTimerTick(object? sender, EventArgs e)
    {
        try { _lifecycle?.RunAccountDatabaseTick(LSShare.g_boDataDBReady); }
        catch (Exception ex) { AppendLog("数据库维护失败: " + ex.Message); }
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        _closing = true;
        _startTimer.Stop();
        _executionTimer.Stop();
    }

    private void OnFormClosed(object? sender, FormClosedEventArgs e)
    {
        try { _lifecycle?.Dispose(); }
        finally
        {
            _startTimer.Dispose();
            _executionTimer.Dispose();
            _bootstrap?.Dispose();
        }
    }

    public void DisableStartTimer() => _startTimer.Stop();
    public nint GetMainWindowHandle() => Handle;

    public void SendGameCenterNotice(LoginSrvStartupNotice notice, string text)
    {
        AppendLog($"[{notice}] {text}");
        _status.Text = notice == LoginSrvStartupNotice.Started ? "01" : "00";
    }

    public void ProcessUiMessages() => Application.DoEvents();
    public bool ApplicationTerminated => _closing || IsDisposed;
    public void SleepOneMillisecond() => Thread.Sleep(1);

    public void SetCaption(string caption) => Text = caption;

    public void AppendLog(string line)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action<string>(AppendLog), line); }
            catch (InvalidOperationException) { }
            return;
        }

        _log.AppendText($"[{DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)}] {line}{Environment.NewLine}");
        if (_log.Lines.Length > 2000)
        {
            string[] lines = _log.Lines;
            _log.Lines = lines[^1500..];
        }
    }

    public void EnableExecutionTimer() => _executionTimer.Start();
}
