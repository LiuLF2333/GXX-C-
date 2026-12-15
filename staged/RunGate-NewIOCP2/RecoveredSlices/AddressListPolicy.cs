using System.Buffers.Binary;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

/// <summary>
/// The address metadata kept by GateShare.TAddressListEx. Fields with no assignment in the
/// Delphi Add routine are zero-initialized; Ip retains the spelling used by the first Add.
/// </summary>
public sealed class AddressInfo
{
    public string Ip { get; internal set; } = string.Empty;
    public uint IpAddress { get; internal set; }
    public int Count { get; set; }
    public uint IpCountTick1 { get; set; }
    public int IpCount1 { get; set; }
    public uint IpCountTick2 { get; set; }
    public int IpCount2 { get; set; }
    public uint DenyTick { get; set; }
    public int IpDenyCount { get; set; }
}

/// <summary>
/// Adapter for the source's WinSock inet_addr conversion and the caller-owned list lock.
/// ParseInAddr returns the WinSock ULONG bit pattern; 0xFFFFFFFF is its invalid/broadcast
/// sentinel and cannot be added, matching the Delphi Add method.
/// </summary>
public interface IAddressListPolicyHost
{
    bool TryParseInAddr(string address, out uint inAddr);
    void Lock();
    void Unlock();
}

/// <summary>
/// Focused policy port of GateShare.TAddressListEx. The source collection is an unsorted
/// TList: Add appends, Find scans from index zero and compares numeric inet_addr values, and
/// Delete removes only the exact record object passed by the caller. Public methods acquire
/// the injected lock and always release it in finally; hosts that already hold a Delphi-style
/// reentrant critical section can safely nest this adapter contract.
/// </summary>
public sealed class AddressListPolicy
{
    public const uint InAddrNone = uint.MaxValue;

    private readonly IAddressListPolicyHost _host;
    private readonly List<AddressInfo> _items = new();

    public AddressListPolicy(IAddressListPolicyHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    public int Count => UnderLock(() => _items.Count);

    public AddressInfo? this[int index] => UnderLock(() =>
        (uint)index < (uint)_items.Count ? _items[index] : null);

    public AddressInfo? Add(string? address) => UnderLock(() =>
    {
        if (string.IsNullOrEmpty(address))
            return null;

        if (!_host.TryParseInAddr(address, out var ipAddress) || ipAddress == InAddrNone)
            return null;

        var existing = FindByAddress(ipAddress);
        if (existing is not null)
            return existing;

        var created = new AddressInfo { IpAddress = ipAddress, Ip = address };
        _items.Add(created);
        return created;
    });

    public AddressInfo? Find(string? address) => UnderLock(() =>
    {
        if (!_host.TryParseInAddr(address ?? string.Empty, out var ipAddress))
            return null;
        // Unlike Add, source Find does not reject INADDR_NONE before scanning. Add can never
        // create that sentinel value, but retaining this distinction preserves the API rule.
        return FindByAddress(ipAddress);
    });

    public bool Delete(AddressInfo? addressInfo) => UnderLock(() =>
    {
        if (addressInfo is null)
            return false;

        for (var index = 0; index < _items.Count; index++)
        {
            if (!ReferenceEquals(_items[index], addressInfo))
                continue;
            _items.RemoveAt(index);
            return true;
        }
        return false;
    });

    public void Clear() => UnderLock(() =>
    {
        _items.Clear();
        return 0;
    });

    public IReadOnlyList<AddressInfo> Snapshot() => UnderLock(() => _items.ToArray());

    private AddressInfo? FindByAddress(uint ipAddress)
    {
        for (var index = 0; index < _items.Count; index++)
            if (_items[index].IpAddress == ipAddress)
                return _items[index];
        return null;
    }

    private T UnderLock<T>(Func<T> action)
    {
        _host.Lock();
        try { return action(); }
        finally { _host.Unlock(); }
    }
}

/// <summary>
/// Default managed adapter for WinSock IPv4 comparison values: it returns the same native
/// little-endian ULONG bit pattern as inet_addr on Windows. A host targeting another legacy
/// parser can instead implement IAddressListPolicyHost directly.
/// </summary>
public sealed class WinSockInAddrPolicyHost : IAddressListPolicyHost
{
    private readonly object _sync = new();

    public bool TryParseInAddr(string address, out uint inAddr)
    {
        return InAddrParser.TryParse(address, out inAddr);
    }

    public void Lock() => Monitor.Enter(_sync);
    public void Unlock() => Monitor.Exit(_sync);
}

/// <summary>Managed equivalent of WinSock inet_addr, including its 1-4 part and radix forms.</summary>
internal static class InAddrParser
{
    public static bool TryParse(string? address, out uint inAddr)
    {
        inAddr = AddressListPolicy.InAddrNone;
        if (string.IsNullOrEmpty(address)) return false;

        var parts = address.Split('.');
        if (parts.Length is < 1 or > 4) return false;
        Span<uint> numbers = stackalloc uint[4];
        for (var i = 0; i < parts.Length; i++)
            if (!TryParsePart(parts[i], out numbers[i])) return false;

        for (var i = 0; i < parts.Length - 1; i++)
            if (numbers[i] > byte.MaxValue) return false;

        var lastWidth = 8 * (5 - parts.Length);
        var lastLimit = lastWidth == 32 ? uint.MaxValue : (1u << lastWidth) - 1;
        if (numbers[parts.Length - 1] > lastLimit) return false;

        uint networkOrder = numbers[parts.Length - 1];
        for (var i = 0; i < parts.Length - 1; i++)
            networkOrder |= numbers[i] << (24 - 8 * i);

        inAddr = BinaryPrimitives.ReverseEndianness(networkOrder);
        return true;
    }

    private static bool TryParsePart(string part, out uint value)
    {
        value = 0;
        if (part.Length == 0) return false;
        var radix = 10;
        var start = 0;
        if (part.Length >= 2 && part[0] == '0' && (part[1] is 'x' or 'X'))
        {
            radix = 16;
            start = 2;
        }
        else if (part.Length > 1 && part[0] == '0')
        {
            radix = 8;
            start = 1;
        }
        if (start == part.Length) return radix == 8; // "0" / "00" are zero; bare "0x" is invalid.

        for (var i = start; i < part.Length; i++)
        {
            var c = part[i];
            var digit = c is >= '0' and <= '9' ? c - '0'
                : c is >= 'a' and <= 'f' ? c - 'a' + 10
                : c is >= 'A' and <= 'F' ? c - 'A' + 10
                : -1;
            if (digit < 0 || digit >= radix || value > (uint.MaxValue - (uint)digit) / (uint)radix)
                return false;
            value = value * (uint)radix + (uint)digit;
        }
        return true;
    }
}
