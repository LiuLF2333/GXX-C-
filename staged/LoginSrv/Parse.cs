// Managed port of GameOfGeeM2/LoginSrv/Parse.pas.
// The Delphi parser builds sorted, case-insensitive TQuickList objects where each
// name maps to a 32-bit MakeLong value. The server's config/list locking and log
// delivery are supplied by IThreadParseHost.

using System.Globalization;
using System.Text;

namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>A key and the packed 32-bit object value used by TQuickList.AddRecord.</summary>
public readonly record struct FeedCostEntry(string Name, int CostValue);

/// <summary>Application services owned by LSShare/LMain in the Delphi program.</summary>
public interface IThreadParseHost
{
    string AccountFeedPath { get; }
    string IpFeedPath { get; }

    /// <summary>Replace g_Config.AccountCostList while holding the application's DB lock.</summary>
    void LoadAccountCostList(IReadOnlyList<FeedCostEntry> entries);

    /// <summary>Replace g_Config.IPaddrCostList while holding the application's DB lock.</summary>
    void LoadIpAddressCostList(IReadOnlyList<FeedCostEntry> entries);

    void MainOutMessage(string message);
}

/// <summary>
/// Polls the two configured feed lists at five-minute intervals, matching the active
/// behavior of TThreadParseList.Execute. File decoding defaults to the current Windows
/// ANSI code page with BOM detection; supply LegacyEncoding explicitly to pin an old
/// server's exact code page across machines.
/// </summary>
public sealed class TThreadParseList : IDisposable
{
    private const uint DefaultRefreshIntervalMilliseconds = 5 * 60 * 1000;
    private const int DefaultPollIntervalMilliseconds = 10;
    private readonly IThreadParseHost _host;
    private readonly Func<uint> _tickCount;
    private readonly Encoding _legacyEncoding;
    private readonly CancellationTokenSource _stop = new();
    private readonly object _lifecycleGate = new();
    private IReadOnlyList<FeedCostEntry> _accountCache = Array.Empty<FeedCostEntry>();
    private IReadOnlyList<FeedCostEntry> _ipAddressCache = Array.Empty<FeedCostEntry>();
    private Thread? _thread;
    private bool _disposed;

    public TThreadParseList(
        bool createSuspended,
        IThreadParseHost host,
        Encoding? legacyEncoding = null,
        Func<uint>? tickCount = null,
        int pollIntervalMilliseconds = DefaultPollIntervalMilliseconds,
        uint refreshIntervalMilliseconds = DefaultRefreshIntervalMilliseconds)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _legacyEncoding = legacyEncoding ?? GetDefaultLegacyEncoding();
        _tickCount = tickCount ?? (() => unchecked((uint)Environment.TickCount64));
        if (pollIntervalMilliseconds < 1) throw new ArgumentOutOfRangeException(nameof(pollIntervalMilliseconds));
        PollIntervalMilliseconds = pollIntervalMilliseconds;
        RefreshIntervalMilliseconds = refreshIntervalMilliseconds;
        if (!createSuspended) Start();
    }

    private int PollIntervalMilliseconds { get; }
    private uint RefreshIntervalMilliseconds { get; }
    public bool IsRunning { get { lock (_lifecycleGate) return _thread is { IsAlive: true }; } }

    /// <summary>Start the worker corresponding to resuming a suspended Delphi TThread.</summary>
    public void Start()
    {
        lock (_lifecycleGate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_thread is { IsAlive: true }) return;
            _thread = new Thread(Execute)
            {
                IsBackground = true,
                Name = "LoginSrv feed cost parser"
            };
            _thread.Start();
        }
    }

    /// <summary>Request termination; like Delphi Terminate, it is cooperative at the loop boundary.</summary>
    public void Terminate() => _stop.Cancel();

    /// <summary>Perform one refresh pass synchronously. Missing files intentionally leave the old list intact.</summary>
    public void RefreshOnce()
    {
        RefreshAccountList();
        RefreshIpAddressList();
    }

    private void Execute()
    {
        uint lastRefreshTick = 0;
        while (!_stop.IsCancellationRequested)
        {
            uint now = _tickCount();
            if (unchecked(now - lastRefreshTick) > RefreshIntervalMilliseconds)
            {
                // Preserve the source's separate GetTickCount call when storing the new baseline.
                lastRefreshTick = _tickCount();
                RefreshAccountList();
                RefreshIpAddressList();
            }

            if (_stop.Token.WaitHandle.WaitOne(PollIntervalMilliseconds)) break;
        }
    }

    private void RefreshAccountList()
    {
        string path = _host.AccountFeedPath;
        if (!File.Exists(path)) return;

        try
        {
            IReadOnlyList<FeedCostEntry> entries = ParseFeedFile(path, accountList: true, yieldWhileParsing: true);
            // Delphi only clears AccountCostList when TStringList.Count > 0. An empty
            // existing file reloads the previously cached list instead of clearing it.
            if (entries.Count > 0) _accountCache = entries;
            _host.LoadAccountCostList(_accountCache);
        }
        catch
        {
            _host.MainOutMessage("Exception] loading on IDStrList.");
        }
    }

    private void RefreshIpAddressList()
    {
        string path = _host.IpFeedPath;
        if (!File.Exists(path)) return;

        try
        {
            IReadOnlyList<FeedCostEntry> entries = ParseFeedFile(path, accountList: false, yieldWhileParsing: true);
            if (entries.Count > 0) _ipAddressCache = entries;
            _host.LoadIpAddressCostList(_ipAddressCache);
        }
        catch
        {
            _host.MainOutMessage("Exception] loading on IPStrList.");
        }
    }

    /// <summary>Parse text using TStringList-like line handling and the TQuickList.AddRecord policy.</summary>
    public IReadOnlyList<FeedCostEntry> ParseFeedFile(string path, bool accountList, bool yieldWhileParsing = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        Action<int>? yield = yieldWhileParsing ? i => { if (i % 100 == 0) Thread.Sleep(1); } : null;
        return ParseFeedText(DecodeText(File.ReadAllBytes(path), _legacyEncoding), accountList, yield);
    }

    /// <summary>
    /// Each nonduplicate name is inserted into a sorted, case-insensitive list. Fields are
    /// tokenized by space/tab through the Delphi GetValidStr3 rule (drop leading delimiters,
    /// consume one separator, retain the rest). Cost is MakeLong(max(field3,0),max(field2,0)).
    /// </summary>
    public static IReadOnlyList<FeedCostEntry> ParseFeedText(string text, bool accountList, Action<int>? afterRow = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        string[] lines = SplitDelphiLines(text);
        var sorted = new SortedDictionary<string, int>(StringComparer.CurrentCultureIgnoreCase);

        for (int index = 0; index < lines.Length; index++)
        {
            string remaining = TrimDelphi(lines[index]);
            remaining = SplitValidString(remaining, out string name);
            remaining = SplitValidString(remaining, out string field2);
            SplitValidString(remaining, out string field3);

            int n10 = accountList ? StrToInt(field2, 0) : StrToIntDef(field2, 0);
            int n14 = StrToIntDef(field3, 0);
            uint lowWord = unchecked((uint)Math.Max(n14, 0)) & 0xFFFFu;
            uint highWord = unchecked((uint)Math.Max(n10, 0)) & 0xFFFFu;
            int makeLong = unchecked((int)(lowWord | (highWord << 16)));

            // Delphi TQuickList starts unsorted, but AddRecord inserts by CompareText and
            // rejects case-insensitive duplicate names (first row wins).
            if (!sorted.ContainsKey(name)) sorted.Add(name, makeLong);
            afterRow?.Invoke(index);
        }

        return sorted.Select(pair => new FeedCostEntry(pair.Key, pair.Value)).ToArray();
    }

    private static string SplitValidString(string source, out string destination)
    {
        destination = source;
        if (source.Length == 0) return string.Empty;

        static bool IsDelimiter(char c) => c is ' ' or '\t';
        int start = 0;
        while (start < source.Length && IsDelimiter(source[start])) start++;
        if (start == source.Length) return string.Empty;

        int end = start;
        while (end < source.Length && !IsDelimiter(source[end])) end++;
        destination = source[start..end];
        return end < source.Length ? source[(end + 1)..] : string.Empty;
    }

    private static int StrToInt(string value, int defaultValue)
    {
        // HUtil32.Str_ToInt only calls SysUtils.StrToInt64 when the first code unit is
        // an ASCII digit or sign; in particular, a leading '$' hexadecimal prefix defaults.
        string trimmed = TrimDelphi(value);
        if (trimmed.Length == 0 || !(char.IsAsciiDigit(trimmed[0]) || trimmed[0] is '+' or '-'))
            return defaultValue;
        return long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed)
            ? unchecked((int)parsed)
            : defaultValue;
    }

    private static int StrToIntDef(string value, int defaultValue)
    {
        string trimmed = TrimDelphi(value);
        if (trimmed.Length == 0) return defaultValue;

        if (trimmed[0] == '$')
            return uint.TryParse(trimmed.AsSpan(1), NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture, out uint hex) ? unchecked((int)hex) : defaultValue;
        if (trimmed[0] == '&')
        {
            // SysUtils also accepts Pascal-style octal. Decimal digits in an octal
            // literal are interpreted in base 8 (8/9 make it invalid).
            try
            {
                long octal = Convert.ToInt64(trimmed[1..], 8);
                return octal is >= int.MinValue and <= int.MaxValue ? (int)octal : defaultValue;
            }
            catch (Exception) { return defaultValue; }
        }
        return int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : defaultValue;
    }

    private static string TrimDelphi(string value)
    {
        int begin = 0;
        int end = value.Length - 1;
        while (begin <= end && value[begin] <= ' ') begin++;
        while (end >= begin && value[end] <= ' ') end--;
        return begin == 0 && end == value.Length - 1 ? value : value.Substring(begin, end - begin + 1);
    }

    private static string[] SplitDelphiLines(string text)
    {
        if (text.Length == 0) return [];
        string normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        string[] lines = normalized.Split('\n');
        // TStringList does not add a phantom final row for a single terminal line break.
        if (lines.Length > 0 && lines[^1].Length == 0 && normalized[^1] == '\n')
            Array.Resize(ref lines, lines.Length - 1);
        return lines;
    }

    private static string DecodeText(byte[] bytes, Encoding legacyEncoding)
    {
        if (bytes.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }))
            return new UTF8Encoding(false, false).GetString(bytes, 3, bytes.Length - 3);
        if (bytes.AsSpan().StartsWith(new byte[] { 0xFF, 0xFE }))
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes.AsSpan().StartsWith(new byte[] { 0xFE, 0xFF }))
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        return legacyEncoding.GetString(bytes);
    }

    private static Encoding GetDefaultLegacyEncoding()
    {
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage,
                EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        }
        catch { return Encoding.Default; }
    }

    public void Dispose()
    {
        Thread? thread;
        lock (_lifecycleGate)
        {
            if (_disposed) return;
            _disposed = true;
            _stop.Cancel();
            thread = _thread;
        }
        if (thread is { IsAlive: true } && thread != Thread.CurrentThread)
            thread.Join();
        _stop.Dispose();
    }
}
