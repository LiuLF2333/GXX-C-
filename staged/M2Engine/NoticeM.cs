using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// File and logging boundary for the Delphi M2Share configuration and MainOutMessage.
/// NoticeM.pas itself does not sort notices or schedule delivery: it caches at most
/// 100 named text files and appends their lines to the caller's list.
/// </summary>
public interface INoticeManagerHost
{
    string NoticeDirectory { get; }
    bool FileExists(string path);
    IReadOnlyList<string> ReadAllLines(string path);
    void LogError(string message);
}

/// <summary>Default filesystem adapter. Uses the Delphi process ANSI code page unless overridden.</summary>
public sealed class NoticeFileHost : INoticeManagerHost
{
    public NoticeFileHost(string noticeDirectory, Encoding? encoding = null, Action<string>? log = null)
    {
        NoticeDirectory = noticeDirectory ?? throw new ArgumentNullException(nameof(noticeDirectory));
        Encoding = encoding ?? GetAnsiEncoding();
        Log = log ?? (_ => { });
    }

    public string NoticeDirectory { get; }
    public Encoding Encoding { get; }
    public Action<string> Log { get; }
    public bool FileExists(string path) => File.Exists(path);
    public IReadOnlyList<string> ReadAllLines(string path) => File.ReadAllLines(path, Encoding);
    public void LogError(string message) => Log(message);

    private static Encoding GetAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows()
            ? checked((int)GetACP())
            : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        return Encoding.GetEncoding(codePage);
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetACP();
}

/// <summary>Managed form of the Delphi TNoticeMsg cache slot.</summary>
public sealed class NoticeMessageRecord
{
    internal NoticeMessageRecord()
    {
        Name = string.Empty;
        Lines = null;
        LegacyFlag = true;
    }

    public string Name { get; internal set; }
    public IReadOnlyList<string>? CachedLines => Lines;
    /// <summary>Source bo0C initializes this true and does not otherwise change it.</summary>
    public bool LegacyFlag { get; internal set; }
    internal List<string>? Lines { get; set; }
}

/// <summary>
/// Behavior-preserving port of M2Engine/NoticeM.pas. Slots remain in source order,
/// lookups use Delphi CompareText-style case-insensitive matching, and a missing
/// cache entry is loaded into the first free slot on demand.
/// </summary>
public sealed class NoticeManager : IDisposable
{
    public const int Capacity = 100;
    private readonly INoticeManagerHost _host;
    private readonly NoticeMessageRecord[] _noticeList;
    private bool _disposed;

    public NoticeManager(INoticeManagerHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _noticeList = Enumerable.Range(0, Capacity).Select(_ => new NoticeMessageRecord()).ToArray();
    }

    public IReadOnlyList<NoticeMessageRecord> NoticeList => _noticeList;

    /// <summary>Loads all already-named slots from NoticeDirectory/name.txt.</summary>
    public void LoadingNotice()
    {
        ThrowIfDisposed();
        foreach (NoticeMessageRecord notice in _noticeList)
        {
            if (notice.Name.Length == 0)
                continue;

            string fileName = BuildFileName(notice.Name);
            if (!_host.FileExists(fileName))
                continue;

            try
            {
                notice.Lines ??= new List<string>();
                ReplaceLines(notice.Lines, _host.ReadAllLines(fileName));
            }
            catch
            {
                _host.LogError("Error in loading notice text. file name is " + fileName);
            }
        }
    }

    /// <summary>
    /// Appends notice lines to <paramref name="loadList"/>. Existing cached names
    /// are searched case-insensitively across every slot (including duplicates),
    /// matching the source's full first pass. An unknown name loads into the first
    /// empty slot only when its corresponding .txt file exists.
    /// </summary>
    public bool GetNoticeMsg(string noticeName, IList<string> loadList)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(noticeName);
        ArgumentNullException.ThrowIfNull(loadList);

        bool notFoundInCache = true;
        bool result = false;
        foreach (NoticeMessageRecord notice in _noticeList)
        {
            if (!string.Equals(notice.Name, noticeName, StringComparison.OrdinalIgnoreCase))
                continue;

            if (notice.Lines is not null)
            {
                foreach (string line in notice.Lines)
                    loadList.Add(line);
                result = true;
            }
            notFoundInCache = false;
        }

        // A known name with an unloaded/null line list does not fall through to disk.
        if (!notFoundInCache)
            return result;

        string fileName = BuildFileName(noticeName);
        foreach (NoticeMessageRecord notice in _noticeList)
        {
            if (notice.Name.Length != 0 || !_host.FileExists(fileName))
                continue;

            try
            {
                notice.Lines ??= new List<string>();
                ReplaceLines(notice.Lines, _host.ReadAllLines(fileName));
                foreach (string line in notice.Lines)
                    loadList.Add(line);
            }
            catch
            {
                _host.LogError("Error in loading notice text. file name is " + fileName);
            }

            // Delphi assigns the slot name and reports success even when LoadFromFile
            // raised inside the try/except above; retain that observable behavior.
            notice.Name = noticeName;
            result = true;
            break;
        }

        return result;
    }

    private string BuildFileName(string noticeName) => _host.NoticeDirectory + noticeName + ".txt";

    private static void ReplaceLines(List<string> destination, IReadOnlyList<string> source)
    {
        destination.Clear();
        for (int i = 0; i < source.Count; i++)
            destination.Add(source[i]);
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        foreach (NoticeMessageRecord notice in _noticeList)
            notice.Lines?.Clear();
    }
}
