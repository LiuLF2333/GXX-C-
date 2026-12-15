using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

/// <summary>
/// The two timers declared by uFrmMain.dfm.  Keeping the values in one place
/// makes the WinForms host free to use either System.Windows.Forms.Timer or an
/// injected dispatcher while retaining the Delphi startup state.
/// </summary>
public static class RunGateDashboardTimerPolicy
{
    public const int StartTimerIntervalMilliseconds = 500;
    // Delphi TTimer defaults Interval to 1000 when the DFM omits the field.
    // tmrRefreshInfo is declared without an Interval assignment in uFrmMain.dfm.
    public const int RefreshInfoTimerIntervalMilliseconds = 1000;
    public const int RefreshLogTimerIntervalMilliseconds = 500;

    public static void ApplyInitialState(IRunGateDashboardTimerHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.StartTimerIntervalMilliseconds = StartTimerIntervalMilliseconds;
        host.RefreshInfoTimerIntervalMilliseconds = RefreshInfoTimerIntervalMilliseconds;
        host.RefreshLogTimerIntervalMilliseconds = RefreshLogTimerIntervalMilliseconds;
        host.RefreshInfoTimerEnabled = false;
        host.StartTimerEnabled = true;
        host.RefreshLogTimerEnabled = true;
    }
}

public interface IRunGateDashboardTimerHost
{
    int StartTimerIntervalMilliseconds { get; set; }
    int RefreshInfoTimerIntervalMilliseconds { get; set; }
    int RefreshLogTimerIntervalMilliseconds { get; set; }
    bool StartTimerEnabled { get; set; }
    bool RefreshInfoTimerEnabled { get; set; }
    bool RefreshLogTimerEnabled { get; set; }
}

/// <summary>Thread-safe buffers behind GateShare.g_MainLogStrings and g_IOCPLogStrings.</summary>
public sealed class RunGateDashboardLogBuffer
{
    private readonly ConcurrentQueue<string> _main = new();
    private readonly ConcurrentQueue<string> _iocp = new();

    public int MainCount => _main.Count;
    public int IocpCount => _iocp.Count;

    public void EnqueueMain(string message, int level, int showLevel, bool addTime = true, DateTime? now = null)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (level > showLevel) return;
        _main.Enqueue(addTime ? PrefixTime(message, now) : message);
    }

    public void EnqueueIocp(string message, DateTime? now = null)
    {
        ArgumentNullException.ThrowIfNull(message);
        _iocp.Enqueue(PrefixTime(message, now));
    }

    internal List<string> DrainMain()
    {
        var values = new List<string>();
        while (_main.TryDequeue(out string? value)) values.Add(value);
        return values;
    }

    internal List<string> DrainIocp()
    {
        var values = new List<string>();
        while (_iocp.TryDequeue(out string? value)) values.Add(value);
        return values;
    }

    private static string PrefixTime(string message, DateTime? now)
        // Delphi SysUtils.TimeToStr uses ShortTimeFormat (the short-time
        // pattern), whereas .NET's uppercase "T" is the long-time pattern.
        => "[" + (now ?? DateTime.Now).ToString("t", CultureInfo.CurrentCulture) + "] " + message;
}

public interface IRunGateDashboardLogSink
{
    int MainLineCount { get; }
    int IocpLineCount { get; }
    void AppendMain(string line);
    void AppendIocp(string line);
    void ClearMain();
    void ClearIocp();
    void AppendMainError(string line);
}

public interface IRunGateDashboardLogFile
{
    /// <summary>Returns false when opening/appending the file fails.</summary>
    bool TryAppend(string path, IReadOnlyList<string> lines, Encoding encoding);
}

/// <summary>
/// Port of tmrRefreshLogTimer.  Queued records are always drained to the UI;
/// a file failure only suppresses persistence and adds the Delphi error line.
/// The 500-line cap is applied before each append, just like TMemo.Lines.
/// </summary>
public static class RunGateDashboardLogPolicy
{
    public const int MaximumVisibleLines = 500;
    public const string FileWriteErrorMessage = "保存日志信息出错！！！";

    public static void Flush(
        RunGateDashboardLogBuffer buffer,
        IRunGateDashboardLogSink sink,
        IRunGateDashboardLogFile file,
        string logFilePath,
        Encoding? encoding = null)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(logFilePath);
        // Delphi's TextFile/Writeln path uses the active Windows ANSI code
        // page.  Encoding.Default is UTF-8 on modern .NET, which changes
        // persisted Chinese (and other non-ASCII) log bytes.  Resolve the
        // system ACP explicitly while retaining a portable fallback for
        // non-Windows validation hosts.
        encoding ??= RunGateLegacyEncoding.SystemAnsi;

        List<string> main = buffer.DrainMain();
        if (main.Count > 0)
        {
            bool write = file.TryAppend(logFilePath, main, encoding);
            if (!write) sink.AppendMainError(FileWriteErrorMessage);
            foreach (string line in main)
            {
                if (sink.MainLineCount >= MaximumVisibleLines) sink.ClearMain();
                sink.AppendMain(line);
            }
        }

        List<string> iocp = buffer.DrainIocp();
        foreach (string line in iocp)
        {
            if (sink.IocpLineCount >= MaximumVisibleLines) sink.ClearIocp();
            sink.AppendIocp(line);
        }
    }
}

/// <summary>Encoding used by Delphi's BOM-less TextFile log output.</summary>
internal static class RunGateLegacyEncoding
{
    private static readonly Lazy<Encoding> Cached = new(Create);

    public static Encoding SystemAnsi => Cached.Value;

    private static Encoding Create()
    {
        if (!OperatingSystem.IsWindows()) return Encoding.Default;
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = checked((int)GetACP());
        return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback,
            DecoderFallback.ReplacementFallback);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}
