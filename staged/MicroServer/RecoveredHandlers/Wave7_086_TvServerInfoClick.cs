using System.Globalization;
using System.Text;

namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Socket fields read from the selected UpdateGate server record.</summary>
public interface IUpdateGateServerSocket
{
    string Address { get; }
    int Port { get; }
}

/// <summary>
/// Recovered heap record layout used by TfrmMain.tvServerInfoClick:
/// Keyword is a length-prefixed Delphi ShortString[20], Group is a signed Integer,
/// and Socket is the stored client socket reference.
/// </summary>
public sealed class UpdateGateServerInfoRecord
{
    public required IUpdateGateServerSocket Socket { get; init; }
    public required byte[] KeywordShortString { get; init; }
    public required int Group { get; init; }
}

public interface IUpdateGateServerInfoNode
{
    object? Data { get; }
}

public interface IUpdateGateServerInfoForm
{
    IUpdateGateServerInfoNode? Selected { get; }
    Encoding LegacyAnsiEncoding { get; }
    void SetIpText(string value);
    void SetPortText(string value);
    void SetKeywordText(string value);
    void SetGroupItemIndex(int value);
}

/// <summary>Behavioral port of the recovered TfrmMain.tvServerInfoClick body.</summary>
public static class Wave7_086_TvServerInfoClick
{
    public static void Handle(IUpdateGateServerInfoForm host)
    {
        ArgumentNullException.ThrowIfNull(host);

        IUpdateGateServerInfoNode? node = host.Selected;
        // Keep the two Data reads separate: Delphi checks Node.Data, then reads it again
        // to assign Rec. This preserves observable accessor/exception order.
        if (node is null || node.Data is null)
            return;

        var record = (UpdateGateServerInfoRecord)node.Data!;
        host.SetIpText(record.Socket.Address);
        host.SetPortText(record.Socket.Port.ToString(CultureInfo.InvariantCulture));
        host.SetKeywordText(DecodeShortString(record.KeywordShortString, host.LegacyAnsiEncoding));
        host.SetGroupItemIndex(record.Group == 0 ? 0 : 1);
    }

    /// <summary>Decode Delphi ShortString[20] bytes using the caller's legacy ANSI code page.</summary>
    public static string DecodeShortString(ReadOnlySpan<byte> field, Encoding legacyAnsiEncoding)
    {
        ArgumentNullException.ThrowIfNull(legacyAnsiEncoding);
        if (field.IsEmpty)
            throw new ArgumentException("A Delphi ShortString requires its length byte.", nameof(field));

        int length = Math.Min((int)field[0], 20);
        return legacyAnsiEncoding.GetString(field.Slice(1, length));
    }
}
