using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

/// <summary>Application lifetime seam for the RunGate.dpr startup sequence.</summary>
public interface IRunGateApplicationLifetime
{
    void DisableImeForCurrentThread();
    void Initialize(string title, bool mainFormOnTaskBar);
    void Run(Form mainForm);
}

/// <summary>
/// Optional hint-timing seam. VCL exposes these values on <c>Application</c>;
/// WinForms hosts can retain them for tooltip adapters without changing the
/// startup contract implemented by existing hosts.
/// </summary>
public interface IRunGateHintLifetime
{
    void ConfigureHints(int hintPauseMilliseconds, int hintShortPauseMilliseconds, int hintHidePauseMilliseconds);
}

/// <summary>WinForms implementation used by a production RunGate host.</summary>
public sealed partial class WinFormsRunGateApplicationLifetime : IRunGateApplicationLifetime, IRunGateHintLifetime
{
    private string _title = "RunGate";
    private bool _mainFormOnTaskBar = true;

    public int HintPauseMilliseconds { get; private set; }
    public int HintShortPauseMilliseconds { get; private set; }
    public int HintHidePauseMilliseconds { get; private set; }

    [System.Runtime.InteropServices.LibraryImport("imm32.dll", EntryPoint = "ImmDisableIME")]
    private static partial int ImmDisableIme(uint threadId);

    public void DisableImeForCurrentThread() => _ = ImmDisableIme(uint.MaxValue);
    public void Initialize(string title, bool mainFormOnTaskBar)
    {
        _title = title;
        _mainFormOnTaskBar = mainFormOnTaskBar;
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
    }

    public void ConfigureHints(int hintPauseMilliseconds, int hintShortPauseMilliseconds, int hintHidePauseMilliseconds)
    {
        if (hintPauseMilliseconds < 0 || hintShortPauseMilliseconds < 0 || hintHidePauseMilliseconds < 0)
            throw new ArgumentOutOfRangeException(nameof(hintPauseMilliseconds));
        HintPauseMilliseconds = hintPauseMilliseconds;
        HintShortPauseMilliseconds = hintShortPauseMilliseconds;
        HintHidePauseMilliseconds = hintHidePauseMilliseconds;
    }
    public void Run(Form mainForm)
    {
        ArgumentNullException.ThrowIfNull(mainForm);
        if (string.IsNullOrEmpty(mainForm.Text)) mainForm.Text = _title;
        mainForm.ShowInTaskbar = _mainFormOnTaskBar;
        Application.Run(mainForm);
    }
}

/// <summary>
/// Recreates RunGate.dpr's ordering without assuming a particular UI/IOCP implementation:
/// disable IME, initialize VCL/WinForms, create the main form, then enter the message loop.
/// </summary>
public sealed class RunGateStartupComposition
{
    private readonly IRunGateApplicationLifetime _lifetime;
    private readonly Func<Form> _mainFormFactory;
    private readonly string _title;

    public RunGateStartupComposition(
        IRunGateApplicationLifetime lifetime,
        Func<Form> mainFormFactory,
        string title = "RunGate")
    {
        _lifetime = lifetime ?? throw new ArgumentNullException(nameof(lifetime));
        _mainFormFactory = mainFormFactory ?? throw new ArgumentNullException(nameof(mainFormFactory));
        _title = title;
    }

    public int Run()
    {
        _lifetime.DisableImeForCurrentThread();
        _lifetime.Initialize(_title, mainFormOnTaskBar: true);
        if (_lifetime is IRunGateHintLifetime hints)
            hints.ConfigureHints(0, 0, 5000);
        using Form mainForm = _mainFormFactory();
        _lifetime.Run(mainForm);
        return 0;
    }
}
