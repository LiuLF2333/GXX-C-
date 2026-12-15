using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>Live SelGate limits read on each operation, matching the Delphi ConfigManager globals.</summary>
public interface IIpAddrFilterSettings
{
    bool CheckNullSession { get; }
    int MaxConnectOfIp { get; }
    bool CheckNewIdOfIp { get; }
    int CheckNewIdOfIpThreshold { get; }
}

/// <summary>Text-file boundary for the two persistent block lists.</summary>
public interface IIpAddrFilterStorage
{
    bool Exists(string fileName);
    IReadOnlyList<string> ReadLines(string fileName);
    void WriteLines(string fileName, IReadOnlyList<string> lines);
}

public sealed class FileIpAddrFilterStorage : IIpAddrFilterStorage
{
    private readonly Encoding _encoding;
    // Delphi TStringList.LoadFromFile/SaveToFile uses the process Windows ACP
    // for these legacy SelGate list files.  Encoding.Default is UTF-8 on
    // modern .NET and can corrupt Chinese/ACP entries.
    public FileIpAddrFilterStorage(Encoding? encoding = null) => _encoding = encoding ?? CreateSystemAnsiEncoding();
    public bool Exists(string fileName) => File.Exists(fileName);
    public IReadOnlyList<string> ReadLines(string fileName) => File.ReadAllLines(fileName, _encoding);
    public void WriteLines(string fileName, IReadOnlyList<string> lines) => File.WriteAllLines(fileName, lines, _encoding);

    private static Encoding CreateSystemAnsiEncoding()
    {
        if (!OperatingSystem.IsWindows()) return Encoding.Default;
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        try
        {
            return Encoding.GetEncoding(checked((int)GetACP()),
                EncoderFallback.ReplacementFallback,
                DecoderFallback.ReplacementFallback);
        }
        catch (ArgumentException)
        {
            return Encoding.Default;
        }
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}

/// <summary>
/// Managed port of SelGate/IPAddrFilter.pas. Native addresses use the Windows
/// sockaddr convention: for 1.2.3.4, the 32-bit integer is 0x04030201.
/// </summary>
public sealed class IpAddrFilter
{
    public const string DefaultBlockIpFile = @".\BlockIPList.txt";
    public const string DefaultBlockIpAreaFile = @".\BlockIPAreaList.txt";
    private const uint NewIdWindowMilliseconds = 4_000;

    private sealed record BlockEntry(string Text, int NativeAddress);
    private sealed record IpArea(string Text, uint Low, uint High);
    private sealed class CountEntry(int count)
    {
        public int Count = count;
    }
    private sealed class NewIdEntry(int count, uint tick)
    {
        public int Count = count;
        public uint Tick = tick;
    }

    private readonly object _connectLock = new();
    private readonly object _newIdLock = new();
    private readonly object _blockLock = new();
    private readonly IIpAddrFilterSettings _settings;
    private readonly IIpAddrFilterStorage _storage;
    private readonly Func<uint> _getTickCount;
    private readonly string _blockIpFile;
    private readonly string _blockIpAreaFile;
    private readonly List<BlockEntry> _blockIps = [];
    private readonly List<BlockEntry> _temporaryBlockIps = [];
    private readonly List<IpArea> _blockIpAreas = [];
    private readonly Dictionary<int, CountEntry> _connectionsByIp = [];
    private readonly Dictionary<int, NewIdEntry> _newIdsByIp = [];

    public IpAddrFilter(IIpAddrFilterSettings settings, IIpAddrFilterStorage? storage = null,
        Func<uint>? getTickCount = null, string blockIpFile = DefaultBlockIpFile,
        string blockIpAreaFile = DefaultBlockIpAreaFile)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _storage = storage ?? new FileIpAddrFilterStorage();
        _getTickCount = getTickCount ?? (() => unchecked((uint)Environment.TickCount));
        _blockIpFile = blockIpFile;
        _blockIpAreaFile = blockIpAreaFile;
    }

    public IReadOnlyList<string> BlockIpList { get { lock (_blockLock) return _blockIps.Select(x => x.Text).ToArray(); } }
    public IReadOnlyList<string> TemporaryBlockIpList { get { lock (_blockLock) return _temporaryBlockIps.Select(x => x.Text).ToArray(); } }
    public IReadOnlyList<string> BlockIpAreaList { get { lock (_blockLock) return _blockIpAreas.Select(x => x.Text).ToArray(); } }

    public void LoadBlockIpList()
    {
        if (!_storage.Exists(_blockIpFile)) _storage.WriteLines(_blockIpFile, []);
        var parsed = new List<BlockEntry>();
        foreach (string line in _storage.ReadLines(_blockIpFile))
        {
            if (line.Length == 0 || !TryParseIpv4(line, out int native)) continue;
            parsed.Add(new BlockEntry(line, native));
        }
        lock (_blockLock)
        {
            _blockIps.Clear();
            _blockIps.AddRange(parsed);
        }
    }

    public void SaveBlockIpList()
    {
        string[] lines;
        lock (_blockLock) lines = _blockIps.Where(x => x.Text.Length != 0).Select(x => x.Text).ToArray();
        _storage.WriteLines(_blockIpFile, lines);
    }

    /// <summary>Replaces the permanent IPv4 rules after the options dialog edits its backing list.</summary>
    public void ReplaceBlockIpList(IEnumerable<string> addresses)
    {
        ArgumentNullException.ThrowIfNull(addresses);
        var parsed = ParseBlockEntries(addresses);
        lock (_blockLock) { _blockIps.Clear(); _blockIps.AddRange(parsed); }
    }

    /// <summary>Replaces the in-memory temporary IPv4 rules after an options edit.</summary>
    public void ReplaceTempBlockIpList(IEnumerable<string> addresses)
    {
        ArgumentNullException.ThrowIfNull(addresses);
        var parsed = ParseBlockEntries(addresses);
        lock (_blockLock) { _temporaryBlockIps.Clear(); _temporaryBlockIps.AddRange(parsed); }
    }

    private static List<BlockEntry> ParseBlockEntries(IEnumerable<string> addresses)
    {
        var parsed = new List<BlockEntry>();
        foreach (string address in addresses)
            if (address.Length != 0 && TryParseIpv4(address, out int native) &&
                !parsed.Any(x => x.NativeAddress == native))
                parsed.Add(new BlockEntry(address, native));
        return parsed;
    }

    /// <summary>Replaces configured address ranges after an options edit.</summary>
    public void ReplaceBlockIpAreaList(IEnumerable<string> ranges)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        var parsed = new List<IpArea>();
        foreach (string text in ranges)
        {
            if (string.IsNullOrEmpty(text)) continue;
            int separator = text.IndexOf('-');
            if (separator <= 0 || separator == text.Length - 1 ||
                !TryParseIpv4(text[..separator], out int lowNative) ||
                !TryParseIpv4(text[(separator + 1)..], out int highNative)) continue;
            uint low = ReverseIp(unchecked((uint)lowNative));
            uint high = ReverseIp(unchecked((uint)highNative));
            if (low > high) (low, high) = (high, low);
            if (!parsed.Any(x => x.Low == low && x.High == high)) parsed.Add(new IpArea(text, low, high));
        }
        lock (_blockLock) { _blockIpAreas.Clear(); _blockIpAreas.AddRange(parsed); }
    }

    public void AddToBlockIpList(string ip)
    {
        ArgumentNullException.ThrowIfNull(ip);
        lock (_blockLock)
        {
            // TStringList.IndexOf is case-insensitive by default. Preserve that
            // string-key check separately from the integer overload's address check.
            if (_blockIps.Any(x => string.Equals(x.Text, ip, StringComparison.OrdinalIgnoreCase))) return;
            if (TryParseIpv4(ip, out int native)) _blockIps.Add(new BlockEntry(ip, native));
        }
    }

    public void AddToBlockIpList(int nativeIp)
    {
        lock (_blockLock)
            if (!_blockIps.Any(x => x.NativeAddress == nativeIp))
                _blockIps.Add(new BlockEntry(FormatNativeIpv4(nativeIp), nativeIp));
    }

    public void AddToTempBlockIpList(string ip)
    {
        ArgumentNullException.ThrowIfNull(ip);
        lock (_blockLock)
        {
            if (_temporaryBlockIps.Any(x => string.Equals(x.Text, ip, StringComparison.OrdinalIgnoreCase))) return;
            if (TryParseIpv4(ip, out int native)) _temporaryBlockIps.Add(new BlockEntry(ip, native));
        }
    }

    public void AddToTempBlockIpList(int nativeIp)
    {
        lock (_blockLock)
            if (!_temporaryBlockIps.Any(x => x.NativeAddress == nativeIp))
                _temporaryBlockIps.Add(new BlockEntry(FormatNativeIpv4(nativeIp), nativeIp));
    }

    public bool IsBlockIp(int nativeRemoteIp)
    {
        lock (_blockLock)
            return _blockIps.Any(x => x.NativeAddress == nativeRemoteIp) ||
                   _temporaryBlockIps.Any(x => x.NativeAddress == nativeRemoteIp);
    }

    /// <summary>Returns true when this additional connection exceeds the configured per-IP limit.</summary>
    public bool OverConnectOfIp(int nativeIp)
    {
        if (!_settings.CheckNullSession) return false;
        lock (_connectLock)
        {
            if (_connectionsByIp.TryGetValue(nativeIp, out var entry))
            {
                if (entry.Count + 1 > _settings.MaxConnectOfIp) return true;
                entry.Count++;
                return false;
            }
            _connectionsByIp.Add(nativeIp, new CountEntry(1));
            return false;
        }
    }

    public void DeleteConnectOfIp(int nativeIp)
    {
        if (!_settings.CheckNullSession) return;
        lock (_connectLock)
        {
            if (!_connectionsByIp.TryGetValue(nativeIp, out var entry)) return;
            if (entry.Count > 0) entry.Count--;
            if (entry.Count <= 0) _connectionsByIp.Remove(nativeIp);
        }
    }

    public void ClearConnectOfIp()
    {
        if (!_settings.CheckNullSession) return;
        lock (_connectLock) _connectionsByIp.Clear();
    }

    public void LoadBlockIpAreaList()
    {
        if (!_storage.Exists(_blockIpAreaFile)) _storage.WriteLines(_blockIpAreaFile, []);
        var parsed = new List<IpArea>();
        foreach (string text in _storage.ReadLines(_blockIpAreaFile))
        {
            if (text.Length == 0) continue;
            int separator = text.IndexOf('-');
            if (separator <= 0 || separator == text.Length - 1) continue;
            string lowText = text[..separator];
            string highText = text[(separator + 1)..];
            if (!TryParseIpv4(lowText, out int lowNative) || !TryParseIpv4(highText, out int highNative)) continue;
            uint low = ReverseIp(unchecked((uint)lowNative));
            uint high = ReverseIp(unchecked((uint)highNative));
            if (low > high) (low, high) = (high, low);
            parsed.Add(new IpArea(text, low, high));
        }
        lock (_blockLock)
        {
            _blockIpAreas.Clear();
            _blockIpAreas.AddRange(parsed);
        }
    }

    public void SaveBlockIpAreaList()
    {
        string[] lines;
        lock (_blockLock) lines = _blockIpAreas.Where(x => x.Text.Length != 0).Select(x => x.Text).ToArray();
        _storage.WriteLines(_blockIpAreaFile, lines);
    }

    public bool IsBlockIpArea(int nativeRemoteIp)
    {
        uint address = ReverseIp(unchecked((uint)nativeRemoteIp));
        lock (_blockLock) return _blockIpAreas.Any(x => address >= x.Low && address <= x.High);
    }

    /// <summary>Converts the endpoint address used by the managed acceptor to Winsock's native integer form.</summary>
    public bool IsBlockIp(System.Net.IPAddress remoteAddress)
    {
        ArgumentNullException.ThrowIfNull(remoteAddress);
        byte[] bytes = remoteAddress.MapToIPv4().GetAddressBytes();
        int nativeAddress = bytes[0] | (bytes[1] << 8) | (bytes[2] << 16) | (bytes[3] << 24);
        return IsBlockIp(nativeAddress);
    }

    /// <summary>Tests both persisted and temporary exact/range block lists for an accepted endpoint.</summary>
    public bool ShouldBlock(System.Net.IPAddress remoteAddress)
    {
        ArgumentNullException.ThrowIfNull(remoteAddress);
        if (IsBlockIp(remoteAddress)) return true;
        byte[] bytes = remoteAddress.MapToIPv4().GetAddressBytes();
        int nativeAddress = bytes[0] | (bytes[1] << 8) | (bytes[2] << 16) | (bytes[3] << 24);
        return IsBlockIpArea(nativeAddress);
    }

    /// <summary>Applies SelGate's per-IP connection cap and reports the count key to release on disconnect.</summary>
    public bool TryAcquireConnection(System.Net.IPAddress remoteAddress, out int? trackedNativeIp)
    {
        ArgumentNullException.ThrowIfNull(remoteAddress);
        trackedNativeIp = null;
        if (!_settings.CheckNullSession) return true;

        byte[] bytes = remoteAddress.MapToIPv4().GetAddressBytes();
        int nativeIp = bytes[0] | (bytes[1] << 8) | (bytes[2] << 16) | (bytes[3] << 24);
        lock (_connectLock)
        {
            if (_connectionsByIp.TryGetValue(nativeIp, out var entry))
            {
                if (entry.Count + 1 > _settings.MaxConnectOfIp) return false;
                entry.Count++;
            }
            else
            {
                _connectionsByIp.Add(nativeIp, new CountEntry(1));
            }
        }
        trackedNativeIp = nativeIp;
        return true;
    }

    /// <summary>Releases a count acquired for an accepted connection regardless of later live setting changes.</summary>
    public void ReleaseAcceptedConnection(int nativeIp)
    {
        lock (_connectLock)
        {
            if (!_connectionsByIp.TryGetValue(nativeIp, out var entry)) return;
            if (entry.Count > 0) entry.Count--;
            if (entry.Count <= 0) _connectionsByIp.Remove(nativeIp);
        }
    }

    /// <summary>Counts new-character attempts in a rolling four-second window; preserves the source's decay behavior after the window.</summary>
    public bool CheckNewIdOfIp(int nativeIp)
    {
        if (!_settings.CheckNewIdOfIp) return false;
        lock (_newIdLock)
        {
            if (_newIdsByIp.TryGetValue(nativeIp, out var entry))
            {
                if (unchecked(_getTickCount() - entry.Tick) < NewIdWindowMilliseconds)
                {
                    entry.Count++;
                    return entry.Count > _settings.CheckNewIdOfIpThreshold;
                }
                entry.Tick = _getTickCount();
                if (entry.Count > 0) entry.Count--;
                if (entry.Count <= 0) _newIdsByIp.Remove(nativeIp);
                return false;
            }
            _newIdsByIp.Add(nativeIp, new NewIdEntry(1, _getTickCount()));
            return false;
        }
    }

    /// <summary>Reverses the byte order used by the original Misc.ReverseIP helper.</summary>
    public static uint ReverseIp(uint value) =>
        ((value & 0x000000FFU) << 24) | ((value & 0x0000FF00U) << 8) |
        ((value & 0x00FF0000U) >> 8) | ((value & 0xFF000000U) >> 24);

    /// <summary>
    /// Parses the IPv4 forms accepted by Winsock inet_addr, including historical
    /// 1-4 component decimal/octal/hex forms. INADDR_NONE (255.255.255.255) is
    /// treated as invalid, as in the source unit.
    /// </summary>
    public static bool TryParseIpv4(string text, out int nativeAddress)
    {
        nativeAddress = 0;
        if (string.IsNullOrEmpty(text)) return false;
        string[] pieces = text.Split('.');
        if (pieces.Length is < 1 or > 4 || pieces.Any(x => x.Length == 0)) return false;
        Span<uint> values = stackalloc uint[4];
        for (int i = 0; i < pieces.Length; i++)
            if (!TryParseInetNumber(pieces[i], out values[i])) return false;

        ulong address;
        switch (pieces.Length)
        {
            case 1:
                if (values[0] > uint.MaxValue) return false;
                address = values[0];
                break;
            case 2:
                if (values[0] > 0xFF || values[1] > 0xFFFFFF) return false;
                address = ((ulong)values[0] << 24) | values[1];
                break;
            case 3:
                if (values[0] > 0xFF || values[1] > 0xFF || values[2] > 0xFFFF) return false;
                address = ((ulong)values[0] << 24) | ((ulong)values[1] << 16) | values[2];
                break;
            default:
                if (values[0] > 0xFF || values[1] > 0xFF || values[2] > 0xFF || values[3] > 0xFF) return false;
                address = ((ulong)values[0] << 24) | ((ulong)values[1] << 16) | ((ulong)values[2] << 8) | values[3];
                break;
        }
        uint networkOrder = (uint)address;
        if (networkOrder == uint.MaxValue) return false;
        nativeAddress = unchecked((int)ReverseIp(networkOrder));
        return true;
    }

    private static bool TryParseInetNumber(string text, out uint value)
    {
        value = 0;
        int radix = 10;
        int start = 0;
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            radix = 16;
            start = 2;
            if (start == text.Length) return false;
        }
        else if (text.Length > 1 && text[0] == '0') { radix = 8; start = 1; }
        if (start == text.Length) { value = 0; return true; }
        ulong accumulator = 0;
        for (int i = start; i < text.Length; i++)
        {
            char c = text[i];
            int digit = c is >= '0' and <= '9' ? c - '0' :
                c is >= 'a' and <= 'f' ? c - 'a' + 10 :
                c is >= 'A' and <= 'F' ? c - 'A' + 10 : -1;
            if (digit < 0 || digit >= radix) return false;
            if (accumulator > (uint.MaxValue - (uint)digit) / (uint)radix) return false;
            accumulator = accumulator * (uint)radix + (uint)digit;
        }
        value = (uint)accumulator;
        return true;
    }

    private static string FormatNativeIpv4(int nativeAddress)
    {
        uint networkOrder = ReverseIp(unchecked((uint)nativeAddress));
        return string.Create(CultureInfo.InvariantCulture, $"{(networkOrder >> 24) & 255}.{(networkOrder >> 16) & 255}.{(networkOrder >> 8) & 255}.{networkOrder & 255}");
    }
}
