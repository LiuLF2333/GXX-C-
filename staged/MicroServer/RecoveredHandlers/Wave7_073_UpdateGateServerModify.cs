using System.Text;

namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>The tree-node MoveTo operation used by the reconstructed Delphi unit.</summary>
public enum UpdateGateNodeAttachMode
{
    AddChild = 2
}

/// <summary>Required runtime surface for TfrmMain.btnModifyClick.</summary>
public interface IUpdateGateServerModifyHost
{
    object? SelectedNode { get; }
    object? GetNodeData(object node);
    object GetSocket(object serverRecord);

    string IpText { get; }
    string PortText { get; }
    string KeywordText { get; }
    int GroupIndex { get; }
    Encoding AnsiEncoding { get; }
    bool TryStrToInt(string value, out int result);

    void SetSocketActive(object socket, bool active);
    void SetSocketAddress(object socket, string address);
    void SetSocketHost(object socket, string host);
    void SetSocketPort(object socket, int port);
    void SetKeywordShortString(object serverRecord, ReadOnlyMemory<byte> shortString21Bytes);
    void SetRecordGroup(object serverRecord, int groupIndex);
    void RewriteServerInfo();
    object? NormalGroupRoot { get; }
    object? HighDefenseGroupRoot { get; }
    void MoveNode(object node, object parent, UpdateGateNodeAttachMode mode);
    void ShowMessage(string message);
}

/// <summary>
/// Source-faithful port of MircroServer's TfrmMain.btnModifyClick handler.
/// The method deliberately has no catch/finally: an exception stops later side effects.
/// </summary>
public static class UpdateGateServerModifyPolicy
{
    public const string SuccessMessage = "修改成功";

    public static void Click(IUpdateGateServerModifyHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        object? node = host.SelectedNode;
        if (node is null || host.GetNodeData(node) is null)
            return;

        // The source reads Node.Data a second time after its guard.
        object record = host.GetNodeData(node)!;
        object socket = host.GetSocket(record);

        host.SetSocketActive(socket, false);
        host.SetSocketAddress(socket, string.Empty);
        host.SetSocketHost(socket, string.Empty);

        if (IsIpv4Literal(host.IpText, host.TryStrToInt))
            host.SetSocketAddress(socket, host.IpText);
        else
            host.SetSocketHost(socket, host.IpText);

        int port = ParseDelphiInteger(host.PortText, host.TryStrToInt);
        host.SetSocketPort(socket, port);

        byte[] keyword = EncodeShortString20(host.KeywordText, host.AnsiEncoding);
        host.SetKeywordShortString(record, keyword);

        host.SetSocketActive(socket, true);
        host.SetRecordGroup(record, host.GroupIndex);
        host.RewriteServerInfo();

        object? normalRoot = host.NormalGroupRoot;
        if (normalRoot is not null)
        {
            object? highDefenseRoot = host.HighDefenseGroupRoot;
            if (highDefenseRoot is not null)
            {
                // ItemIndex is read once for the record and again for this tree move.
                if (host.GroupIndex == 0)
                    host.MoveNode(node, normalRoot, UpdateGateNodeAttachMode.AddChild);
                else
                    host.MoveNode(node, highDefenseRoot, UpdateGateNodeAttachMode.AddChild);
            }
        }

        host.ShowMessage(SuccessMessage);
    }

    /// <summary>Emulates the 4-part TryStrToInt and 0..255 checks in Func_4ADD34.</summary>
    public static bool IsIpv4Literal(string? value, TryStrToIntDelegate tryStrToInt)
    {
        ArgumentNullException.ThrowIfNull(tryStrToInt);
        if (value is null) return false;

        int first = value.IndexOf('.');
        if (first < 0) return false;
        int second = value.IndexOf('.', first + 1);
        if (second < 0) return false;
        int third = value.IndexOf('.', second + 1);
        if (third < 0 || value.IndexOf('.', third + 1) >= 0) return false;

        return IsByte(value[..first], tryStrToInt)
            && IsByte(value[(first + 1)..second], tryStrToInt)
            && IsByte(value[(second + 1)..third], tryStrToInt)
            && IsByte(value[(third + 1)..], tryStrToInt);
    }

    /// <summary>Delphi StrToInt: the host parser owns its platform/code-page rules.</summary>
    public static int ParseDelphiInteger(string value, TryStrToIntDelegate tryStrToInt)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(tryStrToInt);
        if (tryStrToInt(value, out int result)) return result;
        throw new FormatException($"Invalid integer: {value}");
    }

    /// <summary>Delphi string[20] storage: one length byte plus at most 20 ANSI bytes.</summary>
    public static byte[] EncodeShortString20(string value, Encoding ansiEncoding)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(ansiEncoding);
        byte[] encoded = ansiEncoding.GetBytes(value);
        int length = Math.Min(20, encoded.Length);
        var result = new byte[21];
        result[0] = (byte)length;
        encoded.AsSpan(0, length).CopyTo(result.AsSpan(1));
        return result;
    }

    private static bool IsByte(string part, TryStrToIntDelegate tryStrToInt) =>
        tryStrToInt(part, out int value) && value is >= 0 and <= 255;
}

public delegate bool TryStrToIntDelegate(string value, out int result);
