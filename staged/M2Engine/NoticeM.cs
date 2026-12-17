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

/// <summary>
/// Default filesystem adapter. Uses Delphi StringListHelper encoding detection
/// with the process ANSI code page as its fallback unless overridden.
/// </summary>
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
    public IReadOnlyList<string> ReadAllLines(string path)
    {
        byte[] buffer = File.ReadAllBytes(path);
        Encoding selected = DetectEncoding(buffer, Encoding, out int preambleLength);
        string text = selected.GetString(buffer, preambleLength, buffer.Length - preambleLength);
        return SplitText(text);
    }

    public void LogError(string message) => Log(message);

    private static Encoding GetAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows()
            ? checked((int)GetACP())
            : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        return Encoding.GetEncoding(codePage);
    }

    private static Encoding DetectEncoding(ReadOnlySpan<byte> buffer, Encoding fallback, out int preambleLength)
    {
        if (HasPrefix(buffer, Encoding.UTF8.GetPreamble()))
        {
            preambleLength = Encoding.UTF8.GetPreamble().Length;
            return Encoding.UTF8;
        }
        if (HasPrefix(buffer, Encoding.Unicode.GetPreamble()))
        {
            preambleLength = Encoding.Unicode.GetPreamble().Length;
            return Encoding.Unicode;
        }
        if (HasPrefix(buffer, Encoding.BigEndianUnicode.GetPreamble()))
        {
            preambleLength = Encoding.BigEndianUnicode.GetPreamble().Length;
            return Encoding.BigEndianUnicode;
        }
        if (IsDelphiUtf8(buffer))
        {
            preambleLength = 0;
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);
        }

        preambleLength = 0;
        return fallback;
    }

    private static bool HasPrefix(ReadOnlySpan<byte> buffer, ReadOnlySpan<byte> prefix) =>
        prefix.Length <= buffer.Length && buffer[..prefix.Length].SequenceEqual(prefix);

    // Mirrors EncodingHelper.IsBufferUTF8 as used by StringListHelper.LoadFromFile.
    private static bool IsDelphiUtf8(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return false;
        int index = 0;
        while (index < bytes.Length && bytes[index] <= 0x7f) index++;
        if (index == bytes.Length) return false;

        while (index < bytes.Length)
        {
            byte lead = bytes[index];
            int length = lead switch
            {
                <= 0x7f => 1,
                >= 0xc0 and <= 0xdf => 2,
                >= 0xe0 and <= 0xef => 3,
                >= 0xf0 and <= 0xf7 => 4,
                >= 0xf8 and <= 0xfb => 5,
                >= 0xfc and <= 0xfd => 6,
                _ => 0
            };
            if (length == 0 || index + length > bytes.Length) return false;
            for (int i = 1; i < length; i++)
                if (bytes[index + i] is < 0x80 or > 0xbf) return false;
            index += length;
        }
        return true;
    }

    // TStringList.SetTextStr splits CRLF, LF, and CR without adding a row after
    // a final terminator, while preserving empty rows between terminators.
    private static IReadOnlyList<string> SplitText(string text)
    {
        var lines = new List<string>();
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch is not ('\r' or '\n')) continue;
            lines.Add(text[start..i]);
            if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
            start = i + 1;
        }
        if (start < text.Length) lines.Add(text[start..]);
        return lines;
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
/// lookups use Delphi CompareText's ASCII-only case folding, and a missing cache
/// entry is loaded into the first free slot on demand.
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
            if (!DelphiCompareTextEquals(notice.Name, noticeName))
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

    private static bool DelphiCompareTextEquals(string left, string right)
    {
        if (left.Length != right.Length) return false;
        for (int i = 0; i < left.Length; i++)
        {
            if (FoldAscii(left[i]) != FoldAscii(right[i])) return false;
        }
        return true;
    }

    private static char FoldAscii(char value) =>
        value is >= 'a' and <= 'z' ? (char)(value - ('a' - 'A')) : value;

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
