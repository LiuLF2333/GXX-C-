using System.Globalization;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Mutable game-group/zone fields written by the recovered Delphi handler.</summary>
public sealed class TGameZone
{
    public TGameZone? Parent { get; set; }
    public string GroupCaption { get; set; } = string.Empty;
    public string GameName { get; set; } = string.Empty;
    public string GameAddr { get; set; } = string.Empty;
    public int GamePort { get; set; }
    public bool Checked { get; set; }
    public string UpdateAddr { get; set; } = string.Empty;
    public int UpdatePort { get; set; }
    public int FireWallPort { get; set; }
}

/// <summary>Host UI, tree, and resource operations used by btnGameListAddClick.</summary>
public interface ITFrmMainGameListAddHost
{
    TGameZone? SelectedZone { get; }
    string GameNameText { get; }
    string GameAddressText { get; }
    string GamePortText { get; }
    string UpdateAddressText { get; }
    string UpdatePortText { get; }
    string FirewallPortText { get; }

    void ShowInformation(string message, string caption, uint messageBoxFlags);
    void FocusGameListTree();
    void FocusGameName();
    void FocusGameAddress();
    void FocusGamePort();
    TGameZone? CreateGameZone();
    void AttachGameZoneToGroup(TGameZone group, string name, TGameZone zone);
    void RebuildGameTree();
    bool ResourcesChanged { get; set; }
}

/// <summary>
/// Behavior translation of MakeGameLogin/ports/Main/TFrmMain.btnGameListAddClick.pas.
/// Validation order, focus/message order, and the nil-allocation side effects match
/// the source. Unvalidated update/firewall ports use Delphi StrToIntDef(..., 0).
/// </summary>
public static class TFrmMain_btnGameListAddClick
{
    public const string InformationCaption = "提示信息";
    public const string InvalidGroupMessage = "请选择一个正确的服务器分组！！！";
    public const string InvalidNameMessage = "服务器名称，输入不正确！！！";
    public const string InvalidAddressMessage = "服务器地址，输入不正确！！！";
    public const string InvalidPortMessage = "服务器端口，输入不正确！！！";
    public const string DefaultUpdateAddress = "127.0.0.1";
    public const int MinimumGamePort = 0x400;
    public const int MaximumPort = 0xFFFF;
    public const uint InformationMessageBoxFlags = 0x40;

    public static void Execute(ITFrmMainGameListAddHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        TGameZone? group = host.SelectedZone;
        if (group is null || group.GameName.Length != 0)
        {
            host.ShowInformation(InvalidGroupMessage, InformationCaption, InformationMessageBoxFlags);
            host.FocusGameListTree();
            return;
        }

        string name = DelphiTrim(host.GameNameText);
        string address = DelphiTrim(host.GameAddressText);
        string gamePortText = DelphiTrim(host.GamePortText);
        int gamePort = DelphiStrToIntDef(gamePortText, 0);
        string updateAddress = DelphiTrim(host.UpdateAddressText);
        string updatePortText = DelphiTrim(host.UpdatePortText);
        int updatePort = DelphiStrToIntDef(updatePortText, 0);
        string firewallPortText = DelphiTrim(host.FirewallPortText);
        int firewallPort = DelphiStrToIntDef(firewallPortText, 0);

        if (name.Length == 0)
        {
            host.ShowInformation(InvalidNameMessage, InformationCaption, InformationMessageBoxFlags);
            host.FocusGameName();
        }
        else if (address.Length == 0)
        {
            host.ShowInformation(InvalidAddressMessage, InformationCaption, InformationMessageBoxFlags);
            host.FocusGameAddress();
        }
        else if (gamePort < MinimumGamePort || gamePort > MaximumPort)
        {
            host.ShowInformation(InvalidPortMessage, InformationCaption, InformationMessageBoxFlags);
            host.FocusGamePort();
        }
        else
        {
            TGameZone? zone = host.CreateGameZone();
            if (zone is not null)
            {
                zone.Parent = group;
                zone.GroupCaption = name;
                zone.GameName = name;
                zone.GameAddr = address;
                zone.GamePort = gamePort;
                zone.Checked = group.Checked;
                zone.UpdateAddr = updateAddress.Length == 0 ? DefaultUpdateAddress : updateAddress;
                zone.UpdatePort = updatePort;
                zone.FireWallPort = firewallPort;
                host.AttachGameZoneToGroup(group, name, zone);
            }

            // The Delphi code does these even when NewGameZone returns nil.
            host.RebuildGameTree();
            host.ResourcesChanged = true;
        }
    }

    /// <summary>SysUtils.Trim-compatible boundary: remove leading/trailing chars U+0000..U+0020.</summary>
    public static string DelphiTrim(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        int start = 0;
        int end = value.Length - 1;
        while (start <= end && value[start] <= ' ') start++;
        while (end >= start && value[end] <= ' ') end--;
        return start == 0 && end == value.Length - 1 ? value : value.Substring(start, end - start + 1);
    }

    /// <summary>
    /// Implements the integer forms accepted by SysUtils.StrToInt for the
    /// practical launcher input path: decimal, Delphi '$' hexadecimal, '0x'
    /// hexadecimal, '&amp;' octal, and '%' binary. Invalid/overflow values use Def.
    /// </summary>
    public static int DelphiStrToIntDef(string value, int fallback)
    {
        if (string.IsNullOrEmpty(value))
            return fallback;

        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int decimalValue))
            return decimalValue;

        bool negative = value[0] == '-';
        int prefixIndex = negative || value[0] == '+' ? 1 : 0;
        if (prefixIndex >= value.Length)
            return fallback;

        int radix;
        char prefix = value[prefixIndex];
        if (prefix == '$')
            radix = 16;
        else if (prefix == '&')
            radix = 8;
        else if (prefix == '%')
            radix = 2;
        else if (prefix == '0' && prefixIndex + 1 < value.Length && (value[prefixIndex + 1] is 'x' or 'X'))
        {
            radix = 16;
            prefixIndex++;
        }
        else
            return fallback;

        string digits = value[(prefixIndex + 1)..];
        if (digits.Length == 0 || !uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint parsed) && radix == 16)
            return ParseNonHexOrFallback(digits, radix, negative, fallback);

        if (radix == 16)
        {
            long signed = negative ? -(long)parsed : parsed;
            return signed is >= int.MinValue and <= int.MaxValue ? (int)signed : fallback;
        }

        if (!TryParseRadix(digits, radix, out ulong nonHex))
            return fallback;
        long signedNonHex = negative ? -(long)nonHex : (long)nonHex;
        return signedNonHex is >= int.MinValue and <= int.MaxValue ? (int)signedNonHex : fallback;
    }

    private static int ParseNonHexOrFallback(string digits, int radix, bool negative, int fallback)
    {
        if (radix == 16 || !TryParseRadix(digits, radix, out ulong parsed))
            return fallback;
        long signed = negative ? -(long)parsed : (long)parsed;
        return signed is >= int.MinValue and <= int.MaxValue ? (int)signed : fallback;
    }

    private static bool TryParseRadix(string digits, int radix, out ulong value)
    {
        value = 0;
        if (digits.Length == 0)
            return false;
        foreach (char character in digits)
        {
            int digit = character is >= '0' and <= '9' ? character - '0' : -1;
            if (digit < 0 || digit >= radix || value > (ulong.MaxValue - (uint)digit) / (uint)radix)
                return false;
            value = value * (uint)radix + (uint)digit;
        }
        return true;
    }
}
