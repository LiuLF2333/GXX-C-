using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>
/// Host boundary for the Delphi ConfigManager and a RichEdit HWND. Reading the log level
/// should use the host's configuration lock when it shares mutable configuration state.
/// AppendRichEditText must perform the selection/replace/scroll sequence atomically.
/// </summary>
public interface ILoginGateLogHost
{
    int ShowLogLevel { get; }
    void AppendRichEditText(string text);
}

/// <summary>Managed port of LoginGate/LogManager.pas.</summary>
/// <remarks>
/// The Pascal source only appends to the configured RichEdit window; it does not persist,
/// truncate, or rotate a disk log. Its message text is exactly <c>[TimeToStr(Now)] msg CRLF</c>.
/// SendMessage is synchronous in the source, so the managed host preserves that behavior.
/// </remarks>
public sealed class TLogMgr
{
    private readonly ILoginGateLogHost _host;
    private readonly Func<DateTime, string> _timeFormatter;
    private readonly object _appendLock = new();

    public TLogMgr(ILoginGateLogHost host, Func<DateTime, string>? timeFormatter = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _timeFormatter = timeFormatter ?? DefaultTimeToStr;
    }

    public bool CheckLevel(int showLevel) => _host.ShowLogLevel >= showLevel;

    public void Add(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        lock (_appendLock)
        {
            string line = "[" + _timeFormatter(DateTime.Now) + "] " + message + "\r\n";
            _host.AppendRichEditText(line);
        }
    }

    private static string DefaultTimeToStr(DateTime now) => now.ToString("T", System.Globalization.CultureInfo.CurrentCulture);
}

/// <summary>
/// Win32 adapter matching the Delphi WM_GETTEXTLENGTH / EM_SETSEL / EM_REPLACESEL /
/// WM_VSCROLL(SB_LINEDOWN) sequence. The HWND must identify a RichEdit-compatible control.
/// </summary>
public sealed class WindowsRichEditLogHost : ILoginGateLogHost
{
    private const uint WmGetTextLength = 0x000E;
    private const uint EmSetSel = 0x00B1;
    private const uint EmReplaceSel = 0x00C2;
    private const uint WmVScroll = 0x0115;
    private const int SbLineDown = 1;

    private readonly nint _windowHandle;
    private readonly Func<int> _showLogLevel;
    private readonly object _sendLock = new();

    public WindowsRichEditLogHost(nint windowHandle, Func<int> showLogLevel)
    {
        if (windowHandle == 0) throw new ArgumentException("A RichEdit window handle is required.", nameof(windowHandle));
        _windowHandle = windowHandle;
        _showLogLevel = showLogLevel ?? throw new ArgumentNullException(nameof(showLogLevel));
    }

    public int ShowLogLevel => _showLogLevel();

    public void AppendRichEditText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        lock (_sendLock)
        {
            int length = checked((int)SendMessageW(_windowHandle, WmGetTextLength, 0, 0));
            _ = SendMessageW(_windowHandle, EmSetSel, (nint)length, (nint)(length + text.Length));
            nint message = Marshal.StringToHGlobalUni(text);
            try { _ = SendMessageW(_windowHandle, EmReplaceSel, 1, message); }
            finally { Marshal.FreeHGlobal(message); }
            _ = SendMessageW(_windowHandle, WmVScroll, SbLineDown, 0);
        }
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode)]
    private static extern nint SendMessageW(nint hWnd, uint msg, nint wParam, nint lParam);
}
