// Recovered translation of MakeGameLogin/ports/GuiEdit/TfrmGUI.mmiDefaultClick.pas.
using System.Text;
namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Virtual-tree and UI operations called by the default hint-text menu item.</summary>
public interface ITfrmGUIMmiDefaultClickHost
{
    /// <summary>Delphi ShortString conversion code page used by this process.</summary>
    Encoding LegacyEncoding { get; }
    int MessageBox(string message, string caption, uint flags);
    object? GetFirstHintTextNode(bool includeHidden);
    object? GetNextHintTextNode(object node, bool includeHidden);
    Memory<byte> GetHintTextNodeData(object node);
    void InvalidateHintTextTree();
    bool SaveHintTextEnabled { set; }
}

/// <summary>Restore all four property hint strings to the default rendering style.</summary>
public static class TfrmGUI_mmiDefaultClick
{
    public const string ConfirmationMessage = "是否要还原默认的提示文字？";
    public const string ConfirmationCaption = "确认信息";
    public const uint MessageBoxYesNoQuestion = 0x00000024;
    public const int IdYes = 6;

    private const int NodeDataSize = 83;
    private const int ShortStringBufferOffset = 2;
    private const int ShortStringBufferSize = 80;

    private static readonly string[] DefaultTexts =
    [
        "重量: <$v>",
        "持久: <$v>",
        "数量: <$v>",
        "品质: <$v>"
    ];

    /// <summary>
    /// On IDYES, walks the non-hidden virtual-tree nodes in order, replacing bytes
    /// 2..81 of each 83-byte node with an 80-byte Delphi ShortString buffer, then
    /// invalidates the tree and enables the save button. Cancellation leaves all
    /// tree data and UI state untouched. Host exceptions propagate, preserving the
    /// source's ordered, non-transactional edits.
    /// </summary>
    public static void Execute(ITfrmGUIMmiDefaultClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        int answer = host.MessageBox(ConfirmationMessage, ConfirmationCaption, MessageBoxYesNoQuestion);
        if (answer != IdYes)
            return;

        object? node = host.GetFirstHintTextNode(includeHidden: false);
        while (node is not null)
        {
            Span<byte> data = host.GetHintTextNodeData(node).Span;
            if (data.Length < NodeDataSize)
                throw new ArgumentException("Hint text virtual-tree node data must contain 83 bytes.", nameof(host));

            int propertyIndex = data[0];
            if ((uint)propertyIndex >= (uint)DefaultTexts.Length)
                throw new IndexOutOfRangeException($"Hint property index {propertyIndex} is outside the four-entry default text table.");

            WriteShortStringBuffer(data.Slice(ShortStringBufferOffset, ShortStringBufferSize),
                DefaultTexts[propertyIndex], host.LegacyEncoding);
            node = host.GetNextHintTextNode(node, includeHidden: false);
        }

        host.InvalidateHintTextTree();
        host.SaveHintTextEnabled = true;
    }

    private static void WriteShortStringBuffer(Span<byte> destination, string value, Encoding encoding)
    {
        // The source converts the default string to a ShortString (maximum 255 bytes)
        // and then Move()s the full 80-byte node field. Each current default is ASCII.
        // Clear padding so unused bytes are deterministic while retaining the 80-byte
        // overwrite semantics of the original move.
        destination.Clear();
        byte[] encoded = encoding.GetBytes(value);
        int count = Math.Min(encoded.Length, byte.MaxValue);
        count = Math.Min(count, destination.Length - 1);
        destination[0] = (byte)count;
        encoded.AsSpan(0, count).CopyTo(destination[1..]);
    }
}
