using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>Screen/display operations used by the legacy progress form.</summary>
public interface IProgressEnvironment
{
    bool IsWindowMode { get; }
    bool ChangeScreenBitCountEnabled { get; }
    bool TryGetCurrentBitsPerPixel(out int bitsPerPixel);
    bool TryChangeTo16BitFullscreen();
    void ChangeTo16BitDisplaySettings();
}

/// <summary>View boundary for the progress dialog's background, tip and progress bar.</summary>
public interface IProgressRenderer
{
    void SetBackgroundImage(string? path);
    void SetMessage(string message);
    void CenterMessage();
    void SetProgress(int position, int maximum);
    void SetTimerEnabled(bool enabled, int intervalMilliseconds);
    void CloseWithOkResult();
}

/// <summary>
/// Behavior model for Progress.pas. The original uses a 10 ms TTimer, checks
/// display color depth once, advances one unit per tick, and closes at Max.
/// </summary>
public sealed class ProgressController
{
    private readonly IProgressEnvironment _environment;
    private readonly IProgressRenderer _renderer;
    private readonly Func<int, int> _nextRandom;
    private readonly Encoding _tipsEncoding;
    private bool _initialized;
    private bool _closed;

    // Corresponds to the original unit global (including its spelling).
    public static bool g_boCheckSrceenBitCount;

    public ProgressController(
        IProgressEnvironment environment,
        IProgressRenderer renderer,
        int maximum = 100,
        Func<int, int>? nextRandom = null,
        Encoding? tipsEncoding = null)
    {
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        _renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
        if (maximum <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximum), "The progress maximum must be positive.");

        Maximum = maximum;
        _nextRandom = nextRandom ?? Random.Shared.Next;
        _tipsEncoding = tipsEncoding ?? GetLegacyDelphiEncoding();
    }

    public int Position { get; private set; }
    public int Maximum { get; }
    public bool IsClosed => _closed;
    public bool IsInitialized => _initialized;
    public bool TimerEnabled { get; private set; }
    public const int TimerIntervalMilliseconds = 10;

    /// <summary>Loads Data/progress.bmp and a random nonblank line from Data/Tips.dat.</summary>
    public void Initialize(string applicationDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationDirectory);
        if (_initialized)
            throw new InvalidOperationException("The progress controller is already initialized.");

        string dataDirectory = Path.Combine(applicationDirectory, "Data");
        string imagePath = Path.Combine(dataDirectory, "progress.bmp");
        _renderer.SetBackgroundImage(File.Exists(imagePath) ? imagePath : null);

        string tipsPath = Path.Combine(dataDirectory, "Tips.dat");
        if (File.Exists(tipsPath))
        {
            try
            {
                string[] lines = DelphiProgressTipsPolicy.KeepNonBlankLines(
                    File.ReadAllLines(tipsPath, _tipsEncoding));

                // Delphi calls Random(Count - 1), which excludes the final
                // nonblank item whenever there are at least two entries.
                int randomRange = Math.Max(0, lines.Length - 1);
                int index = lines.Length == 0 ? -1 : _nextRandom(randomRange);
                if (index >= 0 && index < lines.Length)
                    _renderer.SetMessage(lines[index]);
            }
            catch (IOException)
            {
                // The Delphi form intentionally ignored failures loading Tips.dat.
            }
            catch (UnauthorizedAccessException)
            {
                // Preserve the source's best-effort tips loading.
            }

            _renderer.CenterMessage();
        }

        _initialized = true;
        TimerEnabled = true;
        _renderer.SetTimerEnabled(true, TimerIntervalMilliseconds);
    }

    /// <summary>Equivalent to FormCloseQuery: allow close and set ModalResult=mrOk.</summary>
    public void OnCloseQuery()
    {
        if (_closed)
            return;
        _closed = true;
        TimerEnabled = false;
        _renderer.SetTimerEnabled(false, TimerIntervalMilliseconds);
        _renderer.CloseWithOkResult();
    }

    /// <summary>Updates the model when the host form is already in its close path.</summary>
    public void OnFormClosing()
    {
        if (_closed)
            return;
        _closed = true;
        TimerEnabled = false;
        _renderer.SetTimerEnabled(false, TimerIntervalMilliseconds);
    }

    /// <summary>Equivalent to TimerTimer.</summary>
    public void OnTimerTick()
    {
        if (!_initialized)
            throw new InvalidOperationException("Initialize the progress controller before ticking it.");
        if (_closed || !TimerEnabled)
            return;

        CheckScreenColorDepthOnce();

        if (Position < int.MaxValue)
            Position++;
        _renderer.SetProgress(Position, Maximum);

        if (Position >= Maximum)
            OnCloseQuery();
    }

    private void CheckScreenColorDepthOnce()
    {
        if (g_boCheckSrceenBitCount || !_environment.IsWindowMode ||
            !_environment.ChangeScreenBitCountEnabled)
            return;

        // The Delphi source sets its global before querying the display, so
        // failed EnumDisplaySettings calls are not retried on later timer ticks.
        g_boCheckSrceenBitCount = true;
        if (!_environment.TryGetCurrentBitsPerPixel(out int currentBitsPerPixel) ||
            currentBitsPerPixel == 16)
            return;

        if (!_environment.TryChangeTo16BitFullscreen())
            _environment.ChangeTo16BitDisplaySettings();
    }

    private static Encoding GetLegacyDelphiEncoding()
    {
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(936); // Delphi ANSI on the source's Chinese Windows target.
        }
        catch (ArgumentException)
        {
            return Encoding.Default;
        }
    }
}

/// <summary>WinForms replacement for the borderless 550x99 TFrmProgress.</summary>
public sealed class ProgressForm : Form, IProgressRenderer
{
    private readonly ProgressBar _progressBar;
    private readonly PictureBox _background;
    private readonly Label _waitLabel;
    private readonly Label _messageLabel;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly ProgressController _controller;
    private Image? _loadedBackground;

    public ProgressForm(IProgressEnvironment environment, int progressMaximum = 100,
        Func<int, int>? nextRandom = null, Encoding? tipsEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(environment);

        FormBorderStyle = FormBorderStyle.None;
        ClientSize = new Size(550, 99);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;

        _background = new PictureBox
        {
            Dock = DockStyle.Fill,
            SizeMode = PictureBoxSizeMode.StretchImage
        };
        _waitLabel = new Label
        {
            AutoSize = true,
            BackColor = Color.Transparent,
            ForeColor = Color.White,
            Text = "请 稍 等......",
            Location = new Point(14, 76)
        };
        _messageLabel = new Label
        {
            AutoSize = true,
            BackColor = Color.Transparent,
            ForeColor = Color.Yellow,
            Location = new Point(192, 24)
        };
        _progressBar = new ProgressBar
        {
            Minimum = 0,
            Maximum = progressMaximum,
            Value = 0,
            Location = new Point(12, 54),
            Size = new Size(528, 12),
            Style = ProgressBarStyle.Continuous
        };
        _background.Controls.Add(_waitLabel);
        _background.Controls.Add(_messageLabel);
        _background.Controls.Add(_progressBar);
        Controls.Add(_background);

        _timer = new System.Windows.Forms.Timer { Interval = ProgressController.TimerIntervalMilliseconds };
        _timer.Tick += (_, _) => _controller!.OnTimerTick();
        FormClosing += (_, e) =>
        {
            _controller!.OnFormClosing();
            DialogResult = DialogResult.OK;
        };

        _controller = new ProgressController(environment, this, progressMaximum, nextRandom, tipsEncoding);
    }

    public ProgressController Controller => _controller;

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (!_controller.IsInitialized)
            _controller.Initialize(AppContext.BaseDirectory);
    }

    public void SetBackgroundImage(string? path)
    {
        _loadedBackground?.Dispose();
        _loadedBackground = null;
        _background.Image = null;
        if (path is null)
            return;

        try
        {
            using var source = Image.FromFile(path);
            _loadedBackground = new Bitmap(source);
            _background.Image = _loadedBackground;
        }
        catch
        {
            // The Delphi TImage load is wrapped in an empty except block.
        }
    }

    public void SetMessage(string message) => _messageLabel.Text = message;

    public void CenterMessage() => _messageLabel.Left = (ClientSize.Width - _messageLabel.Width) / 2;

    public void SetProgress(int position, int maximum)
    {
        _progressBar.Maximum = maximum;
        _progressBar.Value = Math.Clamp(position, _progressBar.Minimum, maximum);
    }

    public void SetTimerEnabled(bool enabled, int intervalMilliseconds)
    {
        _timer.Interval = intervalMilliseconds;
        _timer.Enabled = enabled;
    }

    public void CloseWithOkResult()
    {
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _loadedBackground?.Dispose();
        }
        base.Dispose(disposing);
    }
}
