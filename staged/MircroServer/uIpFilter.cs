using System.Globalization;
using System.Net;
using System.Text;

namespace GameOfGeeM2.CSharp.MicroServer;

public readonly record struct IpSection(uint First, uint Last);

/// <summary>File boundary used by the MicroServer IP filter loader.</summary>
public interface IIpFilterFileSource
{
    bool Exists(string path);
    IReadOnlyList<string> ReadLines(string path);
}

public sealed class PhysicalIpFilterFileSource : IIpFilterFileSource
{
    private readonly Encoding _encoding;

    public PhysicalIpFilterFileSource(Encoding? encoding = null) => _encoding = encoding ?? new UTF8Encoding(false, false);
    public bool Exists(string path) => File.Exists(path);
    public IReadOnlyList<string> ReadLines(string path) => File.ReadAllLines(path, _encoding);
}

/// <summary>
/// Managed port of MircroServer/DelphiSource/uIpFilter.pas. Addresses are stored
/// as host-order IPv4 uint values; ranges include both endpoints. Invalid IPs,
/// including 255.255.255.255 (Winsock INADDR_NONE), are not entered and are
/// accepted by the connection filter, matching the source behavior.
/// </summary>
public sealed class IpFilter
{
    public const string IpFilterFileName = "BlockIPList.txt";
    public const string IpSectionFileName = "IPSectionList.txt";
    public const string LogIpFilterLoaded = "加载IP过滤列表完成";
    public const string LogIpSectionsLoaded = "加载IP段过滤列表完成";

    private readonly IIpFilterFileSource _files;
    private readonly object _gate = new();
    private uint[] _ipList = Array.Empty<uint>();
    private IpSection[] _sections = Array.Empty<IpSection>();
    private int _refused;

    public IpFilter(IIpFilterFileSource? files = null) => _files = files ?? new PhysicalIpFilterFileSource();

    public int IpFilterCount { get { lock (_gate) return _ipList.Length; } }
    public int IpSectionCount { get { lock (_gate) return _sections.Length; } }
    public int IpFilterRefused => Volatile.Read(ref _refused);
    public IReadOnlyList<uint> IpValues { get { lock (_gate) return Array.AsReadOnly((uint[])_ipList.Clone()); } }
    public IReadOnlyList<IpSection> Sections { get { lock (_gate) return Array.AsReadOnly((IpSection[])_sections.Clone()); } }

    /// <summary>Parse Winsock inet_addr's 1-4 part IPv4 syntax, including octal/hex parts.</summary>
    public static bool TryIpToValue(string? ip, out uint value)
    {
        value = 0;
        if (string.IsNullOrEmpty(ip)) return false;
        string input = ip;
        // Winsock inet_addr stops parsing at the first ASCII whitespace byte.
        // This is observable for direct calls and list entries with trailing text.
        int trailingText = input.IndexOfAny([' ', '\t', '\r', '\n', '\v', '\f']);
        if (trailingText >= 0) input = input[..trailingText];
        if (input.Length == 0) return false;
        if (input.Contains('%')) return false;

        // inet_addr accepts the historical BSD forms: a, a.b, a.b.c, a.b.c.d.
        string[] parts = input.Split('.');
        if (parts.Length is < 1 or > 4 || parts.Any(static p => p.Length == 0)) return false;
        Span<ulong> numbers = stackalloc ulong[4];
        for (int i = 0; i < parts.Length; i++)
            if (!TryParseInetNumber(parts[i], out numbers[i])) return false;

        ulong result;
        switch (parts.Length)
        {
            case 1:
                if (numbers[0] > uint.MaxValue) return false;
                result = numbers[0];
                break;
            case 2:
                if (numbers[0] > 0xff || numbers[1] > 0xffffff) return false;
                result = (numbers[0] << 24) | numbers[1];
                break;
            case 3:
                if (numbers[0] > 0xff || numbers[1] > 0xff || numbers[2] > 0xffff) return false;
                result = (numbers[0] << 24) | (numbers[1] << 16) | numbers[2];
                break;
            default:
                if (numbers[0] > 0xff || numbers[1] > 0xff || numbers[2] > 0xff || numbers[3] > 0xff) return false;
                result = (numbers[0] << 24) | (numbers[1] << 16) | (numbers[2] << 8) | numbers[3];
                break;
        }

        value = (uint)result;
        return value != uint.MaxValue; // inet_addr's INADDR_NONE sentinel is treated as invalid.
    }

    private static bool TryParseInetNumber(string part, out ulong value)
    {
        value = 0;
        int radix = 10;
        ReadOnlySpan<char> digits = part.AsSpan();
        if (digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            radix = 16;
            digits = digits[2..];
            if (digits.IsEmpty) return false;
        }
        else if (digits.Length > 1 && digits[0] == '0')
        {
            radix = 8;
            digits = digits[1..];
            if (digits.IsEmpty) { value = 0; return true; }
        }

        foreach (char ch in digits)
        {
            int digit = ch is >= '0' and <= '9' ? ch - '0'
                : ch is >= 'a' and <= 'f' ? ch - 'a' + 10
                : ch is >= 'A' and <= 'F' ? ch - 'A' + 10
                : int.MaxValue;
            if (digit >= radix || digit == int.MaxValue) return false;
            if (value > (ulong.MaxValue - (uint)digit) / (uint)radix) return false;
            value = value * (uint)radix + (uint)digit;
        }
        return !digits.IsEmpty;
    }

    public static bool TryIpToValue(string? ip, out uint value, out bool valid)
    {
        valid = TryIpToValue(ip, out value);
        return valid;
    }

    /// <summary>Load BlockIPList.txt; returns the original completion log even if absent.</summary>
    public string LoadIps(string appPath)
    {
        var loaded = new List<uint>();
        string path = Path.Combine(appPath ?? string.Empty, IpFilterFileName);
        try
        {
            if (_files.Exists(path))
                foreach (string line in _files.ReadLines(path))
                {
                    string trimmed = TrimDelphiWhitespace(line);
                    if (IsSkippable(trimmed)) continue;
                    if (TryIpToValue(trimmed, out uint value)) loaded.Add(value);
                }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        lock (_gate) _ipList = loaded.ToArray();
        return LogIpFilterLoaded;
    }

    /// <summary>Load IPSectionList.txt; invalid and reversed ranges are skipped.</summary>
    public string LoadSections(string appPath)
    {
        var loaded = new List<IpSection>();
        string path = Path.Combine(appPath ?? string.Empty, IpSectionFileName);
        try
        {
            if (_files.Exists(path))
                foreach (string line in _files.ReadLines(path))
                {
                    string trimmed = TrimDelphiWhitespace(line);
                    if (IsSkippable(trimmed)) continue;
                    int delimiter = trimmed.IndexOf('-');
                    if (delimiter <= 0) continue;
                    string left = TrimDelphiWhitespace(trimmed[..delimiter]);
                    string right = TrimDelphiWhitespace(trimmed[(delimiter + 1)..]);
                    if (!TryIpToValue(left, out uint first) || !TryIpToValue(right, out uint last) || first > last) continue;
                    loaded.Add(new IpSection(first, last));
                }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        lock (_gate) _sections = loaded.ToArray();
        return LogIpSectionsLoaded;
    }

    /// <summary>Return true if accepted; the port is intentionally unused by the Delphi source.</summary>
    public bool Accept(string ip, ushort port = 0)
    {
        if (!TryIpToValue(ip, out uint value)) return true;
        lock (_gate)
        {
            if (Array.IndexOf(_ipList, value) >= 0 || _sections.Any(section => value >= section.First && value <= section.Last))
            {
                Interlocked.Increment(ref _refused);
                return false;
            }
            return true;
        }
    }

    private static bool IsSkippable(string line) => line.Length == 0 || line[0] is ';' or '#';

    // Delphi SysUtils.Trim removes only characters whose ordinal value is <= U+0020.
    // string.Trim() also removes Unicode whitespace such as NBSP, which changes which
    // malformed IP-list entries are accepted compared with the original loader.
    private static string TrimDelphiWhitespace(string value)
    {
        int start = 0;
        int end = value.Length - 1;
        while (start <= end && value[start] <= '\u0020') start++;
        while (end >= start && value[end] <= '\u0020') end--;
        return start == 0 && end == value.Length - 1
            ? value
            : value.Substring(start, end - start + 1);
    }
}
