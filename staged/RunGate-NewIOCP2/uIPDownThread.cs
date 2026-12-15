// Managed port of RunGate-NewIOCP2/uIPDownThread.pas.
//
// The one-shot AutoResetEvent loop, cancellation checks, list replacement rules,
// update ordering, MD5 verification, and UI-thread completion callback are retained.
// WinInet, GateShare collections, the executable's DLL naming, and the main-form
// logger/synchronizer are host services so this unit remains independently testable.

using System.Security.Cryptography;
using System.Text;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

public enum DownloadRequestStatus
{
    ReadyToConnect = 0,
    Connected = 1,
    DoRequest = 2,
    ResponseOk = 3,
    StreamBreak = 4,
    StreamFinished = 5
}

public sealed record DownloadTextResult(DownloadRequestStatus Status, string Text);
public sealed record DownloadBytesResult(DownloadRequestStatus Status, byte[] Bytes);

public interface IRemoteDownloadClient : IDisposable
{
    uint TimeoutMilliseconds { get; set; }
    DownloadTextResult GetText(string url, Func<bool> isCancellationRequested);
    DownloadBytesResult GetBytes(string url, Func<bool> isCancellationRequested);
}

public interface IRemoteDownloadClientFactory
{
    IRemoteDownloadClient Create();
}

/// <summary>Subset of GateShare.TAddressList used by the remote IP downloader.</summary>
public interface IRemoteAddressList
{
    void Lock();
    void Unlock();
    void Clear();
    void Add(string ipAddress);
}

/// <summary>Subset of GateShare.TSafeHashStringList used by the remote MAC downloader.</summary>
public interface IRemoteMacList
{
    void Lock();
    void Unlock();
    void Clear();
    int IndexOf(string value);
    void Add(string value);
}

public interface IRemoteUpdateHost
{
    void AddMainLogMessage(string message, int level);
    bool IsIpAddress(string value);
    string ExecutableDirectory { get; }
    string RunGatePluginDllName { get; }
    /// <summary>Run the callback on the host UI thread, matching TThread.Synchronize.</summary>
    void Synchronize(Action callback);
}

/// <summary>
/// Delphi TDownloadThread's event-driven worker. Trigger calls coalesce while the
/// worker is busy, as with a Win32 auto-reset event; after a download it waits again.
/// </summary>
public abstract class TDownloadThread : IDisposable
{
    private readonly AutoResetEvent _event = new(false);
    private readonly Thread _thread;
    private volatile bool _terminateRequested;
    private volatile bool _isRun;
    private volatile bool _inExecuteLoop;
    private int _disposed;

    protected TDownloadThread(bool createSuspended)
    {
        _thread = new Thread(Execute) { IsBackground = true, Name = GetType().Name };
        if (!createSuspended)
            _thread.Start();
    }

    public bool IsRun => _isRun;
    public bool Sleeping => !_inExecuteLoop;
    public bool IsCancellationRequested => _terminateRequested;
    public bool IsAlive => _thread.IsAlive;

    public void Start()
    {
        if ((_thread.ThreadState & ThreadState.Unstarted) != 0)
            _thread.Start();
    }

    public virtual void Terminate()
    {
        _terminateRequested = true;
        TriggerEvent();
    }

    public void TriggerEvent()
    {
        if (Volatile.Read(ref _disposed) == 0)
            _event.Set();
    }

    public bool Join(TimeSpan timeout) => !_thread.IsAlive || _thread.Join(timeout);

    protected abstract void DoDownload();

    private void Execute()
    {
        _isRun = true;
        try
        {
            while (!_terminateRequested)
            {
                _event.WaitOne();
                if (_terminateRequested)
                    break;

                _inExecuteLoop = true;
                try
                {
                    DoDownload();
                }
                finally
                {
                    _inExecuteLoop = false;
                }
            }
        }
        finally
        {
            _isRun = false;
        }
    }

    public virtual void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        _terminateRequested = true;
        _event.Set();
        if (_thread.IsAlive && Thread.CurrentThread != _thread)
            _thread.Join();
        _event.Dispose();
    }
}

public sealed class TIPDownThread : TDownloadThread
{
    private readonly IRemoteAddressList _bindAddressList;
    private readonly IRemoteDownloadClientFactory _httpFactory;
    private readonly IRemoteUpdateHost _host;
    private readonly string _showText;
    private string _downUrl = string.Empty;

    public TIPDownThread(IRemoteAddressList bindAddressList, string showText,
        IRemoteDownloadClientFactory httpFactory, IRemoteUpdateHost host)
        : base(createSuspended: true)
    {
        _bindAddressList = bindAddressList ?? throw new ArgumentNullException(nameof(bindAddressList));
        _showText = showText ?? string.Empty;
        _httpFactory = httpFactory ?? throw new ArgumentNullException(nameof(httpFactory));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Start();
    }

    public string DownUrl { get => _downUrl; set => _downUrl = value ?? string.Empty; }

    protected override void DoDownload()
    {
        if (_downUrl.Length == 0)
            return;

        using IRemoteDownloadClient http = _httpFactory.Create();
        http.TimeoutMilliseconds = 3000;
        DownloadTextResult response;
        try
        {
            response = http.GetText(_downUrl, () => IsCancellationRequested);
        }
        catch
        {
            response = new DownloadTextResult(DownloadRequestStatus.ReadyToConnect, string.Empty);
        }

        if (IsCancellationRequested)
            return;

        if (response.Status != DownloadRequestStatus.StreamFinished)
        {
            _host.AddMainLogMessage(_showText + "失败", 7);
            return;
        }

        _bindAddressList.Lock();
        try
        {
            _bindAddressList.Clear();
            foreach (string raw in SplitLines(response.Text))
            {
                if (IsCancellationRequested)
                    return;

                string ip = Wave8_077_DelphiSysUtilsTrimPolicy.Trim(raw);
                if (ip.Length > 0 && _host.IsIpAddress(ip))
                    _bindAddressList.Add(ip);
            }
        }
        finally
        {
            _bindAddressList.Unlock();
        }

        _host.AddMainLogMessage(_showText + "成功", 7);
    }

    internal static IEnumerable<string> SplitLines(string text) =>
        (text ?? string.Empty).Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
}

public sealed class TMACDownThread : TDownloadThread
{
    private readonly IRemoteMacList _bindMacList;
    private readonly IRemoteDownloadClientFactory _httpFactory;
    private readonly IRemoteUpdateHost _host;
    private readonly string _showText;
    private string _downUrl = string.Empty;

    public TMACDownThread(IRemoteMacList bindMacList, string showText,
        IRemoteDownloadClientFactory httpFactory, IRemoteUpdateHost host)
        : base(createSuspended: true)
    {
        _bindMacList = bindMacList ?? throw new ArgumentNullException(nameof(bindMacList));
        _showText = showText ?? string.Empty;
        _httpFactory = httpFactory ?? throw new ArgumentNullException(nameof(httpFactory));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Start();
    }

    public string DownUrl { get => _downUrl; set => _downUrl = value ?? string.Empty; }

    protected override void DoDownload()
    {
        if (_downUrl.Length == 0)
            return;

        using IRemoteDownloadClient http = _httpFactory.Create();
        http.TimeoutMilliseconds = 3000;
        DownloadTextResult response;
        try
        {
            response = http.GetText(_downUrl, () => IsCancellationRequested);
        }
        catch
        {
            response = new DownloadTextResult(DownloadRequestStatus.ReadyToConnect, string.Empty);
        }

        if (IsCancellationRequested)
            return;

        if (response.Status != DownloadRequestStatus.StreamFinished)
        {
            _host.AddMainLogMessage(_showText + "失败", 7);
            return;
        }

        _bindMacList.Lock();
        try
        {
            _bindMacList.Clear();
            foreach (string raw in TIPDownThread.SplitLines(response.Text))
            {
                if (IsCancellationRequested)
                    return;

                string mac = Wave8_077_DelphiSysUtilsTrimPolicy.Trim(raw);
                if (mac.Length > 0 && _bindMacList.IndexOf(mac) < 0)
                    _bindMacList.Add(mac);
            }
        }
        finally
        {
            _bindMacList.Unlock();
        }

        _host.AddMainLogMessage(_showText + "成功", 7);
    }
}

/// <summary>
/// The downloader stores the verified RunGate DLL in memory so the host can unload the
/// currently loaded module before replacing its file. The client DLL is written immediately.
/// </summary>
public sealed class TAntiPlugDownThread : TDownloadThread
{
    private readonly IRemoteDownloadClientFactory _httpFactory;
    private readonly IRemoteUpdateHost _host;
    private readonly object _memoryLock = new();
    private byte[] _runGateDllBytes = Array.Empty<byte>();
    private string _configUrl = string.Empty;
    private Action<TAntiPlugDownThread, bool, bool>? _downloadFinished;
    private bool _isUpdateRunGateDll;
    private bool _isUpdateClientDll;

    public TAntiPlugDownThread(IRemoteDownloadClientFactory httpFactory, IRemoteUpdateHost host)
        : base(createSuspended: true)
    {
        _httpFactory = httpFactory ?? throw new ArgumentNullException(nameof(httpFactory));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Start();
    }

    public string ConfigUrl { get => _configUrl; set => _configUrl = value ?? string.Empty; }
    public Action<TAntiPlugDownThread, bool, bool>? OnDownloadFinished
    {
        get => _downloadFinished;
        set => _downloadFinished = value;
    }

    public void SaveGxxRunGateDllStreamToFile(string fileName)
    {
        byte[] bytes;
        lock (_memoryLock)
            bytes = (byte[])_runGateDllBytes.Clone();
        File.WriteAllBytes(fileName, bytes);
    }

    protected override void DoDownload()
    {
        if (_configUrl.Length == 0)
            return;

        try
        {
            DoDownloadCore();
        }
        finally
        {
            SetRunGateBytes(Array.Empty<byte>());
        }
    }

    private void DoDownloadCore()
    {
        using IRemoteDownloadClient http = _httpFactory.Create();
        http.TimeoutMilliseconds = 3000;
        DownloadTextResult configResponse;
        try
        {
            configResponse = http.GetText(_configUrl, () => IsCancellationRequested);
        }
        catch
        {
            configResponse = new DownloadTextResult(DownloadRequestStatus.ReadyToConnect, string.Empty);
        }

        if (IsCancellationRequested)
            return;
        if (configResponse.Status != DownloadRequestStatus.StreamFinished)
        {
            _host.AddMainLogMessage("插件更新配置文件获取失败：" + _configUrl, 1);
            return;
        }
        if (IsCancellationRequested)
            return;

        bool isUpdateClientDll = false;
        bool isUpdateRunGateDll = false;
        IReadOnlyDictionary<(string Section, string Key), string> ini = ParseIni(configResponse.Text);

        string fileMd5 = ReadIni(ini, "file", "md5");
        string fileUrl = ReadIni(ini, "file", "file");
        if (fileMd5.Length > 0 && fileUrl.Length > 0)
        {
            SetRunGateBytes(Array.Empty<byte>());
            string localClientDll = Path.Combine(_host.ExecutableDirectory, "rungate.dat");
            string currentMd5 = GetFileMd5(localClientDll);
            if (!string.Equals(currentMd5, fileMd5, StringComparison.OrdinalIgnoreCase))
            {
                DownloadBytesResult download;
                try
                {
                    download = http.GetBytes(fileUrl, () => IsCancellationRequested);
                }
                catch
                {
                    _host.AddMainLogMessage("反外挂模块更新失败：" + fileUrl, 0);
                    download = new DownloadBytesResult(DownloadRequestStatus.ReadyToConnect, Array.Empty<byte>());
                }

                if (download.Status == DownloadRequestStatus.StreamFinished)
                {
                    string actualMd5 = GetMd5(download.Bytes);
                    if (string.Equals(actualMd5, fileMd5, StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(localClientDll))!);
                            File.WriteAllBytes(localClientDll, download.Bytes);
                            _host.AddMainLogMessage("反外挂模块更新成功：" + fileUrl, 0);
                            isUpdateClientDll = true;
                            SetRunGateBytes(Array.Empty<byte>());
                        }
                        catch
                        {
                            _host.AddMainLogMessage("反外挂模块更新保存失败", 0);
                        }
                    }
                    else
                    {
                        _host.AddMainLogMessage("反外挂模块下载失败，MD5错误", 0);
                    }
                }
            }
        }

        fileMd5 = ReadIni(ini, "GxxRunGate", "md5");
        fileUrl = ReadIni(ini, "GxxRunGate", "file");
        SetRunGateBytes(Array.Empty<byte>());
        if (fileMd5.Length > 0 && fileUrl.Length > 0)
        {
            string localRunGateDll = Path.Combine(_host.ExecutableDirectory, _host.RunGatePluginDllName);
            string currentMd5 = GetFileMd5(localRunGateDll);
            if (!string.Equals(currentMd5, fileMd5, StringComparison.OrdinalIgnoreCase))
            {
                DownloadBytesResult download;
                try
                {
                    download = http.GetBytes(fileUrl, () => IsCancellationRequested);
                }
                catch
                {
                    _host.AddMainLogMessage("网关插件更新失败：" + fileUrl, 0);
                    download = new DownloadBytesResult(DownloadRequestStatus.ReadyToConnect, Array.Empty<byte>());
                }

                if (download.Status == DownloadRequestStatus.StreamFinished)
                {
                    string actualMd5 = GetMd5(download.Bytes);
                    if (string.Equals(actualMd5, fileMd5, StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            isUpdateRunGateDll = true;
                            SetRunGateBytes(download.Bytes);
                            _host.AddMainLogMessage("网关插件更新成功：" + fileUrl, 0);
                        }
                        catch
                        {
                            _host.AddMainLogMessage("网关插件更新保存失败", 0);
                        }
                    }
                    else
                    {
                        _host.AddMainLogMessage("网关插件下载失败，MD5错误", 0);
                    }
                }
            }
        }

        if (isUpdateClientDll || isUpdateRunGateDll)
        {
            _isUpdateRunGateDll = isUpdateRunGateDll;
            _isUpdateClientDll = isUpdateClientDll;
            _host.Synchronize(DoDownloadFinished);
        }

    }

    private void DoDownloadFinished() => _downloadFinished?.Invoke(this, _isUpdateRunGateDll, _isUpdateClientDll);

    private void SetRunGateBytes(byte[] bytes)
    {
        lock (_memoryLock)
            _runGateDllBytes = (byte[])bytes.Clone();
    }

    private static string GetFileMd5(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexString(MD5.HashData(stream));
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string GetMd5(ReadOnlySpan<byte> bytes) => Convert.ToHexString(MD5.HashData(bytes));

    private static IReadOnlyDictionary<(string Section, string Key), string> ParseIni(string text)
    {
        var values = new Dictionary<(string Section, string Key), string>(IniKeyComparer.Instance);
        string section = string.Empty;
        foreach (string raw in TIPDownThread.SplitLines(text))
        {
            // TMemIniFileEx.SetStrings uses Delphi SysUtils.Trim, which removes
            // only code units <= U+0020.  String.Trim() would incorrectly strip
            // NBSP and other Unicode whitespace from URLs and hashes.
            string line = Wave8_077_DelphiSysUtilsTrimPolicy.Trim(raw);
            // TMemIniFileEx.SetStrings treats only ';' as a comment marker;
            // a '#' at column zero is still a legal key when followed by '='.
            if (line.Length == 0 || line[0] == ';')
                continue;
            if (line[0] == '[' && line[^1] == ']')
            {
                section = Wave8_077_DelphiSysUtilsTrimPolicy.Trim(line[1..^1]);
                continue;
            }
            int equals = line.IndexOf('=');
            if (equals < 0)
                continue;
            values[(section,
                Wave8_077_DelphiSysUtilsTrimPolicy.Trim(line[..equals]))] =
                Wave8_077_DelphiSysUtilsTrimPolicy.Trim(line[(equals + 1)..]);
        }
        return values;
    }

    private static string ReadIni(IReadOnlyDictionary<(string Section, string Key), string> ini,
        string section, string key) => ini.TryGetValue((section, key), out string? value) ? value : string.Empty;

    private sealed class IniKeyComparer : IEqualityComparer<(string Section, string Key)>
    {
        public static IniKeyComparer Instance { get; } = new();
        public bool Equals((string Section, string Key) x, (string Section, string Key) y) =>
            string.Equals(x.Section, y.Section, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.Key, y.Key, StringComparison.OrdinalIgnoreCase);
        public int GetHashCode((string Section, string Key) value) =>
            HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(value.Section),
                StringComparer.OrdinalIgnoreCase.GetHashCode(value.Key));
    }
}
