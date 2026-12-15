using System.Globalization;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Mutable view of the recovered TGameZone record used by this click handler.</summary>
public interface IGameZoneRecord
{
    string GroupCaption { get; set; }
    string GameName { get; set; }
    string GameAddr { get; set; }
    int GamePort { get; set; }
    bool Checked { get; set; }
    string UpdateAddr { get; set; }
    int UpdatePort { get; set; }
    int FireWallPort { get; set; }
    IGameZoneRecord? Parent { get; }
}

public enum GameListChangeInput
{
    GameName,
    GameAddress,
    GamePort,
    UpdateAddress,
    UpdatePort,
    FirewallPort
}

public enum GameListChangeFocusTarget
{
    GameListTree,
    GameName,
    GameAddress,
    GamePort
}

public enum GameListChangeResult
{
    Updated,
    RejectedSelection,
    InvalidName,
    InvalidAddress,
    InvalidPort
}

/// <summary>
/// Host adapter for the original TFrmMain controls and globals. The handler itself preserves
/// the exact order of validation, messages, focus changes, record writes, tree rebuild and flags.
/// </summary>
public interface IGameListChangeHost
{
    IGameZoneRecord? SelectedGameZone { get; }
    string ReadText(GameListChangeInput input);
    void ShowMessage(string message, string caption, uint messageBoxFlags);
    void SetFocus(GameListChangeFocusTarget target);
    void RebuildGameTree();
    bool ChangeButtonEnabled { set; }
    bool ResourcesChanged { set; }
}

public static class TFrmMainGameListChangeHandler
{
    public const string MessageCaption = "提示信息";
    public const uint MessageIconAsterisk = 0x00000040;
    public const int MinimumGamePort = 0x400;
    public const int MaximumGamePort = 0xFFFF;
    public const string DefaultUpdateAddress = "127.0.0.1";

    public static GameListChangeResult Execute(IGameListChangeHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        IGameZoneRecord? zone = host.SelectedGameZone;
        if (zone is null || zone.GameName != string.Empty)
        {
            host.ShowMessage("请选择一个正确的游戏区！！！", MessageCaption, MessageIconAsterisk);
            host.SetFocus(GameListChangeFocusTarget.GameListTree);
            return GameListChangeResult.RejectedSelection;
        }

        // Keep the Delphi expression order: all six controls are read and trimmed, with integer
        // conversion immediately after each port field, before the first input validation.
        string name = DelphiTrim(host.ReadText(GameListChangeInput.GameName));
        string address = DelphiTrim(host.ReadText(GameListChangeInput.GameAddress));
        string gamePortText = DelphiTrim(host.ReadText(GameListChangeInput.GamePort));
        int gamePort = StrToIntDef(gamePortText, 0);
        string updateAddress = DelphiTrim(host.ReadText(GameListChangeInput.UpdateAddress));
        string updatePortText = DelphiTrim(host.ReadText(GameListChangeInput.UpdatePort));
        int updatePort = StrToIntDef(updatePortText, 0);
        string firewallPortText = DelphiTrim(host.ReadText(GameListChangeInput.FirewallPort));
        int firewallPort = StrToIntDef(firewallPortText, 0);

        if (name.Length == 0)
        {
            host.ShowMessage("服务器名称，输入不正确！！！", MessageCaption, MessageIconAsterisk);
            host.SetFocus(GameListChangeFocusTarget.GameName);
            return GameListChangeResult.InvalidName;
        }

        if (address.Length == 0)
        {
            host.ShowMessage("服务器地址，输入不正确！！！", MessageCaption, MessageIconAsterisk);
            host.SetFocus(GameListChangeFocusTarget.GameAddress);
            return GameListChangeResult.InvalidAddress;
        }

        if (gamePort < MinimumGamePort || gamePort > MaximumGamePort)
        {
            host.ShowMessage("服务器端口，输入不正确！！！", MessageCaption, MessageIconAsterisk);
            host.SetFocus(GameListChangeFocusTarget.GamePort);
            return GameListChangeResult.InvalidPort;
        }

        // Assignment order is significant: TreeView rebuilding synchronizes child Checked
        // states, then the button is disabled, then the shared dirty flag is set.
        zone.GroupCaption = name;
        zone.GameName = name;
        zone.GameAddr = address;
        zone.GamePort = gamePort;
        zone.UpdateAddr = updateAddress;
        zone.UpdatePort = updatePort;
        zone.FireWallPort = firewallPort;
        if (zone.Parent is not null)
            zone.Checked = zone.Parent.Checked;
        if (zone.UpdateAddr == string.Empty)
            zone.UpdateAddr = DefaultUpdateAddress;

        host.RebuildGameTree();
        host.ChangeButtonEnabled = false;
        host.ResourcesChanged = true;
        return GameListChangeResult.Updated;
    }

    /// <summary>Delphi SysUtils.Trim removes leading/trailing characters through U+0020.</summary>
    public static string DelphiTrim(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value[start..end];
    }

    /// <summary>StrToIntDef-compatible conversion for signed decimal or Delphi $-hex values.</summary>
    public static int StrToIntDef(string value, int defaultValue)
    {
        if (value.Length == 0)
            return defaultValue;

        bool negative = value[0] == '-';
        bool positive = value[0] == '+';
        ReadOnlySpan<char> digits = value.AsSpan(negative || positive ? 1 : 0);
        if (digits.IsEmpty)
            return defaultValue;

        if (digits[0] == '$')
        {
            digits = digits[1..];
            if (digits.IsEmpty || !uint.TryParse(digits, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint hex))
                return defaultValue;

            long signedHex = negative ? -(long)hex : hex;
            return signedHex is >= int.MinValue and <= int.MaxValue ? (int)signedHex : defaultValue;
        }

        if (int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int result))
            return result;
        return defaultValue;
    }
}
