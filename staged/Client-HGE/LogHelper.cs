using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>Matches Delphi TLogFile.TLogMode.</summary>
public enum TLogMode
{
    LogAppend,
    LogNew
}

/// <summary>The formatted line queued by TLogFile for its background writer.</summary>
public sealed record LogFileEntry(string FileName, string MutexName, string Line);

/// <summary>Equivalent callback shape to Delphi LPFN_WRITE_ERROR_MESSAGE.</summary>
public delegate void LPFN_WRITE_ERROR_MESSAGE(string message);

/// <summary>
/// Host boundary for log persistence. Implementations receive the already timestamped line;
/// tests and application hosts can provide a sink without replacing LogHelper semantics.
/// </summary>
public interface ILogFileSink
{
    void Initialize(string fileName, TLogMode mode);
    void AppendLine(string fileName, string mutexName, string line, TimeSpan mutexTimeout);
}

/// <summary>
/// Windows file sink matching LogHelper.pas: serialize writers by a named global mutex,
/// wait at most five seconds, append CRLF-terminated lines, and truncate in LogNew mode.
/// </summary>
public sealed class NamedMutexFileLogSink : ILogFileSink
{
    private readonly Encoding _encoding;

    public NamedMutexFileLogSink(Encoding? legacyEncoding = null)
    {
        _encoding = legacyEncoding ?? LegacyWindowsEncoding.Create();
    }

    public void Initialize(string fileName, TLogMode mode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        var directory = Path.GetDirectoryName(Path.GetFullPath(fileName));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        if (mode == TLogMode.LogNew)
        {
            using var stream = new FileStream(fileName, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
        }
    }

    public void AppendLine(string fileName, string mutexName, string line, TimeSpan mutexTimeout)
    {
        using var mutex = new Mutex(false, mutexName);
        var acquired = false;
        try
        {
            try { acquired = mutex.WaitOne(mutexTimeout); }
            catch (AbandonedMutexException) { acquired = true; }
            if (!acquired) return;

            var directory = Path.GetDirectoryName(Path.GetFullPath(fileName));
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            using var stream = new FileStream(fileName, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            using var writer = new StreamWriter(stream, _encoding, 1024, leaveOpen: true);
            writer.Write(line);
            writer.Write("\r\n");
            writer.Flush();
        }
        finally
        {
            if (acquired) mutex.ReleaseMutex();
        }
    }
}

/// <summary>
/// Background, serialized file logger ported from Client-HGE/LogHelper.pas.
/// WriteLog ignores empty messages, stamps the local time as [yyyy-MM-dd HH:mm:ss] text,
/// and queues the write. Dispose drains pending entries, as the Delphi destructor wakes
/// and joins its writer thread before releasing the event/thread handles.
/// </summary>
public sealed class TLogFile : IDisposable
{
    private sealed record Pending(string Line);

    private static readonly TimeSpan MutexTimeout = TimeSpan.FromSeconds(5);
    private readonly string _fileName;
    private readonly string _mutexName;
    private readonly ILogFileSink _sink;
    private readonly Func<DateTime> _clock;
    private readonly BlockingCollection<Pending> _queue = new(new ConcurrentQueue<Pending>());
    private readonly Task _writerTask;
    private readonly object _lifecycleLock = new();
    private bool _disposed;

    public TLogFile(string logFile, TLogMode logMode = TLogMode.LogAppend,
        ILogFileSink? sink = null, Func<DateTime>? clock = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logFile);
        _fileName = logFile;
        _mutexName = "Global\\" + GetUniqueMutexName(logFile);
        _sink = sink ?? new NamedMutexFileLogSink();
        _clock = clock ?? (() => DateTime.Now);
        _sink.Initialize(_fileName, logMode);
        _writerTask = Task.Factory.StartNew(WriterLoop, CancellationToken.None,
            TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    public string FileName => _fileName;
    public string MutexName => _mutexName;

    /// <summary>Raised on the writer thread if the injected sink fails.</summary>
    public event Action<Exception>? WriteFailed;

    public void WriteLog(string log)
    {
        if (string.IsNullOrEmpty(log)) return;
        Enqueue(Stamp(log));
    }

    /// <summary>Writes a Delphi Format-style message with sequential or explicit argument indices.</summary>
    public void WriteLog(string format, params object?[] args)
    {
        if (string.IsNullOrEmpty(format)) return;
        var message = DelphiFormat.Format(format, args ?? Array.Empty<object?>(), CultureInfo.CurrentCulture);
        Enqueue(Stamp(message));
    }

    private string Stamp(string message) => $"[{_clock().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}] {message}";

    private void Enqueue(string line)
    {
        lock (_lifecycleLock)
        {
            if (_disposed) return;
            _queue.Add(new Pending(line));
        }
    }

    private void WriterLoop()
    {
        foreach (var entry in _queue.GetConsumingEnumerable())
        {
            try { _sink.AppendLine(_fileName, _mutexName, entry.Line, MutexTimeout); }
            catch (Exception exception)
            {
                try { WriteFailed?.Invoke(exception); }
                catch { /* Diagnostics must not terminate the logging worker. */ }
            }
        }
    }

    /// <summary>
    /// Stable mutex suffix matching Delphi 7's BinToHex(PChar(sName), ..., Length(sName)):
    /// PChar is ANSI there, so the suffix encodes the legacy Windows code-page bytes.
    /// </summary>
    public static string GetUniqueMutexName(string name, Encoding? legacyEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Convert.ToHexString((legacyEncoding ?? LegacyWindowsEncoding.Create()).GetBytes(name));
    }

    public void Dispose()
    {
        lock (_lifecycleLock)
        {
            if (_disposed) return;
            _disposed = true;
            _queue.CompleteAdding();
        }
        _writerTask.GetAwaiter().GetResult();
        _queue.Dispose();
    }
}

public static class LogHelper
{
    public const int GLOBAL_LOG_LEVEL = 0;
    public const int LOG_LEVEL_0 = 0;
    public const int LOG_LEVEL_1 = 1;
    public const int LOG_LEVEL_2 = 2;
    public const int LOG_LEVEL_3 = 3;

    private static TLogFile _logFile = new(Path.Combine(AppContext.BaseDirectory, "MirUI.log"));

    static LogHelper()
    {
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { _logFile.Dispose(); }
            catch { /* Process shutdown should not be blocked by a log sink failure. */ }
        };
    }

    /// <summary>Equivalent to Delphi g_LogFile; replace with an injected instance in hosts/tests.</summary>
    public static TLogFile g_LogFile
    {
        get => Volatile.Read(ref _logFile);
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            Interlocked.Exchange(ref _logFile, value);
        }
    }

    public static void WriteToLogFile(string log, int level)
    {
        if (level >= GLOBAL_LOG_LEVEL) g_LogFile.WriteLog(log);
    }
}

/// <summary>Current Windows ANSI encoding, injectable for Delphi builds using another code page.</summary>
public static class LegacyWindowsEncoding
{
    public static Encoding Create()
    {
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage,
                EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        }
        catch (ArgumentException) { return Encoding.Default; }
    }
}

/// <summary>Formatter for Delphi SysUtils.Format placeholders used by the logger.</summary>
internal static class DelphiFormat
{
    public static string Format(string format, object?[] args, IFormatProvider provider)
    {
        var output = new StringBuilder(format.Length + 16);
        var sequential = 0;
        for (var i = 0; i < format.Length; i++)
        {
            if (format[i] != '%') { output.Append(format[i]); continue; }
            if (i + 1 < format.Length && format[i + 1] == '%') { output.Append('%'); i++; continue; }

            var start = i;
            i++;
            var explicitIndex = -1;
            var digitStart = i;
            while (i < format.Length && char.IsAsciiDigit(format[i])) i++;
            if (i > digitStart && i < format.Length && format[i] == ':')
            {
                explicitIndex = int.Parse(format.AsSpan(digitStart, i - digitStart), CultureInfo.InvariantCulture);
                i++;
            }
            else i = digitStart;

            var leftAlign = false;
            if (i < format.Length && format[i] == '-') { leftAlign = true; i++; }
            var width = ReadDigits(format, ref i);
            int? precision = null;
            if (i < format.Length && format[i] == '.')
            {
                i++;
                precision = ReadDigits(format, ref i);
            }
            if (i >= format.Length) throw new FormatException($"Incomplete Delphi format specifier at offset {start}.");
            var specifier = char.ToLowerInvariant(format[i]);
            if (specifier is not ('s' or 'd' or 'u' or 'x' or 'p' or 'c' or 'f' or 'e' or 'g' or 'n' or 'm'))
                throw new FormatException($"Unknown Delphi format specifier '%{format[i]}'.");
            var argumentIndex = explicitIndex >= 0 ? explicitIndex : sequential++;
            if ((uint)argumentIndex >= (uint)args.Length)
                throw new FormatException($"Format argument index {argumentIndex} is outside the supplied argument list.");
            var value = FormatValue(args[argumentIndex], specifier, precision, provider);
            if (width > value.Length)
            {
                var padding = new string(' ', width - value.Length);
                value = leftAlign ? value + padding : padding + value;
            }
            output.Append(value);
        }
        return output.ToString();
    }

    private static int ReadDigits(string text, ref int index)
    {
        var start = index;
        while (index < text.Length && char.IsAsciiDigit(text[index])) index++;
        return start == index ? 0 : int.Parse(text.AsSpan(start, index - start), CultureInfo.InvariantCulture);
    }

    private static string FormatValue(object? value, char specifier, int? precision, IFormatProvider provider)
    {
        if (value is null) return string.Empty;
        return specifier switch
        {
            's' => Convert.ToString(value, provider) ?? string.Empty,
            'd' => Convert.ToInt64(value, provider).ToString(provider),
            'u' => Convert.ToUInt64(value, provider).ToString(provider),
            'x' => Convert.ToUInt64(value, provider).ToString("X", provider),
            'p' => "0x" + Convert.ToUInt64(value, provider).ToString("X", provider),
            'c' => value is char c ? c.ToString() : Convert.ToChar(Convert.ToInt32(value, provider)).ToString(),
            'f' => Convert.ToDouble(value, provider).ToString("F" + (precision ?? 2), provider),
            'e' => Convert.ToDouble(value, provider).ToString("E" + (precision ?? 6), provider),
            'g' => Convert.ToDouble(value, provider).ToString("G" + (precision ?? 15), provider),
            'n' => Convert.ToDouble(value, provider).ToString("N" + (precision ?? 2), provider),
            'm' => Convert.ToDecimal(value, provider).ToString("C" + (precision ?? 2), provider),
            _ => throw new FormatException($"Unsupported Delphi format specifier '{specifier}'.")
        };
    }
}
