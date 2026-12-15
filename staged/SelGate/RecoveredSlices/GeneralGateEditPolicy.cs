using System.Globalization;

namespace GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

/// <summary>One configured SelGate endpoint edited by GeneralConfig.</summary>
public sealed record GeneralGateEndpoint(string ServerAddress, int ServerPort, int GatePort);

/// <summary>Result of applying GeneralConfig.EditServerIPaddrChange to a one-based gate index.</summary>
public readonly record struct GeneralGateEditResult(bool IndexAccepted, bool AddressChanged, bool ServerPortChanged, bool GatePortChanged);

/// <summary>
/// Pure port of SelGate/GeneralConfig.pas EditServerIPaddrChange. Each field is independently
/// validated and applied in source order; an invalid address or port leaves only that field alone.
/// </summary>
public static class GeneralGateEditPolicy
{
    public static GeneralGateEditResult Apply(
        bool formShown,
        int gateIndex,
        IList<GeneralGateEndpoint> gates,
        string? addressText,
        string? serverPortText,
        string? gatePortText)
    {
        ArgumentNullException.ThrowIfNull(gates);
        if (!formShown || gateIndex < 1 || gateIndex > gates.Count)
            return new(false, false, false, false);

        int slot = gateIndex - 1;
        GeneralGateEndpoint current = gates[slot];
        bool addressChanged = false;
        bool serverPortChanged = false;
        bool gatePortChanged = false;

        string address = TrimLikeDelphi(addressText ?? string.Empty);
        if (IsValidLegacyInetAddress(address))
        {
            current = current with { ServerAddress = address };
            addressChanged = true;
        }

        if (TryParseDelphiInteger(TrimLikeDelphi(serverPortText ?? string.Empty), out int serverPort) &&
            serverPort > 0 && serverPort < 65536)
        {
            current = current with { ServerPort = serverPort };
            serverPortChanged = true;
        }

        if (TryParseDelphiInteger(TrimLikeDelphi(gatePortText ?? string.Empty), out int gatePort) &&
            gatePort > 0 && gatePort < 65536)
        {
            current = current with { GatePort = gatePort };
            gatePortChanged = true;
        }

        gates[slot] = current;
        return new(true, addressChanged, serverPortChanged, gatePortChanged);
    }

    private static bool TryParseDelphiInteger(string value, out int result)
    {
        if (value.Length > 0 && (value[0] is >= '0' and <= '9' or '+' or '-') &&
            long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed) &&
            parsed is >= int.MinValue and <= int.MaxValue)
        {
            result = (int)parsed;
            return true;
        }
        result = 0;
        return false;
    }

    private static string TrimLikeDelphi(string value)
    {
        // SysUtils.Trim removes only characters whose ordinal is <= U+0020.
        int start = 0;
        int end = value.Length - 1;
        while (start <= end && value[start] <= '\u0020') start++;
        while (end >= start && value[end] <= '\u0020') end--;
        return start == 0 && end == value.Length - 1 ? value : value.Substring(start, end - start + 1);
    }

    private static bool IsValidLegacyInetAddress(string address)
    {
        // Winsock inet_addr rejects whitespace, host names, and IPv6; the caller already Trim()s.
        if (address.Length == 0 || address.Contains(':') || address.Contains(' ') || address.Contains('\t'))
            return false;

        // Preserve inet_addr's historical IPv4 forms: one to four decimal/octal/hex parts,
        // each parsed as an unsigned 32-bit value and packed according to its part count.
        string[] parts = address.Split('.');
        if (parts.Length is < 1 or > 4 || parts.Any(p => p.Length == 0)) return false;
        Span<uint> values = stackalloc uint[4];
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i];
            int radix = part.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? 16 :
                part.Length > 1 && part[0] == '0' ? 8 : 10;
            ReadOnlySpan<char> digits = radix == 16 ? part.AsSpan(2) : part.AsSpan();
            if (digits.IsEmpty) return false;
            uint value = 0;
            foreach (char c in digits)
            {
                int digit = c is >= '0' and <= '9' ? c - '0' :
                    c is >= 'a' and <= 'f' ? c - 'a' + 10 :
                    c is >= 'A' and <= 'F' ? c - 'A' + 10 : -1;
                if (digit < 0 || digit >= radix || value > (uint.MaxValue - (uint)digit) / (uint)radix)
                    return false;
                value = value * (uint)radix + (uint)digit;
            }
            values[i] = value;
        }

        uint packed = parts.Length switch
        {
            1 => values[0],
            2 when values[0] <= byte.MaxValue && values[1] <= 0x00FF_FFFF => (values[0] << 24) | values[1],
            3 when values[0] <= byte.MaxValue && values[1] <= byte.MaxValue && values[2] <= 0xFFFF =>
                (values[0] << 24) | (values[1] << 16) | values[2],
            4 when values[0] <= byte.MaxValue && values[1] <= byte.MaxValue &&
                   values[2] <= byte.MaxValue && values[3] <= byte.MaxValue =>
                (values[0] << 24) | (values[1] << 16) | (values[2] << 8) | values[3],
            _ => uint.MaxValue
        };
        // INADDR_NONE is the sentinel returned by Winsock inet_addr.
        return packed != uint.MaxValue;
    }
}
