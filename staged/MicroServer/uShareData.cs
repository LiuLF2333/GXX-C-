using System.Globalization;
using System.Text;

namespace GameOfGeeM2.CSharp.MircroServer;

/// <summary>
/// The Delphi TShareKind is an ordinal enum with explicit values 0..4. The MicroServer
/// project does not widen enums, so store it as one byte when crossing a binary boundary.
/// </summary>
public enum ShareKind : byte
{
    Pak = 0,
    Wzl = 1,
    Wav = 2,
    Map = 3,
    Other = 4
}

/// <summary>String path paired with its one-byte shared-resource category.</summary>
public readonly record struct SharedResourceEntry(string Path, ShareKind Kind);

/// <summary>Adapter for Delphi TStrings.AddObject, whose Objects slot carries the enum ordinal.</summary>
public interface IShareListSink
{
    void Add(string path, ShareKind kind);
}

/// <summary>File-system boundary for loading optional pak.txt lines.</summary>
public interface ISharePasswordFileSource
{
    bool FileExists(string fileName);
    IReadOnlyList<string> ReadAllLines(string fileName);
}

public sealed class SharePasswordFileSource : ISharePasswordFileSource
{
    public bool FileExists(string fileName) => File.Exists(fileName);

    public IReadOnlyList<string> ReadAllLines(string fileName)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding ansi = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage);
        using var reader = new StreamReader(fileName, ansi, detectEncodingFromByteOrderMarks: true);
        string contents = reader.ReadToEnd();
        return contents.Split(["\r\n", "\n", "\r"], StringSplitOptions.None);
    }
}

/// <summary>
/// Managed port of MircroServer/DelphiSource/uShareData.pas. The original unit contains
/// no packed records or process-global data: its enum ordinals are explicit and its list,
/// password dictionary, application path and file access are supplied by the host.
/// </summary>
public static class UShareData
{
    public static void EnsureShareContainers(
        ref List<SharedResourceEntry>? shareList,
        ref Dictionary<string, string>? pakPasswordDictionary)
    {
        shareList ??= new List<SharedResourceEntry>();
        pakPasswordDictionary ??= new Dictionary<string, string>(StringComparer.Ordinal);
    }

    public static int ShareDictCount(IReadOnlyDictionary<string, string>? dictionary) =>
        dictionary?.Count ?? 0;

    /// <summary>Preserves the exact ordering: clear, seed kind=Pak entries, then parse pak.txt.</summary>
    public static void LoadSharePasswords(
        IEnumerable<SharedResourceEntry>? sharedResources,
        IDictionary<string, string>? dictionary,
        string? appPath,
        ISharePasswordFileSource files)
    {
        ArgumentNullException.ThrowIfNull(files);
        if (dictionary is null)
            return;

        dictionary.Clear();
        if (sharedResources is not null)
        {
            foreach (SharedResourceEntry entry in sharedResources)
            {
                if ((byte)entry.Kind == (byte)ShareKind.Pak)
                    dictionary[entry.Path] = string.Empty;
            }
        }

        string path = appPath ?? string.Empty;
        string fileName = path.Length == 0
            ? "pak.txt"
            : path + "pak.txt"; // Delphi concatenates g_AppPath + 'pak.txt', not Path.Combine.
        if (!files.FileExists(fileName))
            return;

        foreach (string line in files.ReadAllLines(fileName))
        {
            int separator = line.IndexOf('|'); // Delphi Pos is one-based; IndexOf is zero-based.
            if (separator < 0)
                continue;

            string head = line[..separator];
            string password = line[(separator + 1)..];
            if (password.Length > 0)
            {
                // Delphi LowerCase uses the current locale; preserve that behavior for the host.
                dictionary[head.ToLower(CultureInfo.CurrentCulture)] = password;
            }
        }
    }

    /// <summary>Writes a category as Delphi AddObject stores it: the enum ordinal as a pointer-sized value.</summary>
    public static void AddSharedResource(IShareListSink? sink, string path, ShareKind kind)
    {
        sink?.Add(path, kind);
    }
}

/// <summary>Convenience adapter for managed consumers keeping the shared list in a List.</summary>
public sealed class SharedResourceListSink(List<SharedResourceEntry> entries) : IShareListSink
{
    private readonly List<SharedResourceEntry> _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    public void Add(string path, ShareKind kind) => _entries.Add(new SharedResourceEntry(path, kind));
}
