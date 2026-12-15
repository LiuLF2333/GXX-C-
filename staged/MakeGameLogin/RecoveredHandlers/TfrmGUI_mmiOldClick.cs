// Recovered translation of MakeGameLogin/ports/GuiEdit/TfrmGUI.mmiOldClick.pas.
// The VCL message box and VirtualTrees node storage are supplied by explicit host adapters.
using System.Text;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Required VirtualStringTree operations used by this handler.</summary>
public interface ITfrmGUIMmiOldHintTree
{
    object? GetFirst(bool includeHidden);
    object? GetNext(object node, bool includeHidden);
    Memory<byte> GetNodeData(object node);
    void Invalidate();
}

/// <summary>VCL message box, text-codepage, and form-control adapter.</summary>
public interface ITfrmGUIMmiOldClickHost
{
    /// <summary>Returns the native MessageBox result, including IDYES (= 6).</summary>
    int Confirm(string message, string caption, uint flags);
    Encoding AnsiEncoding { get; }
    ITfrmGUIMmiOldHintTree ItemHintTextTree { get; }
    bool SaveHintTextEnabled { get; set; }
}

public static class TfrmGUI_mmiOldClick
{
    public const string ConfirmationText = "是否要还原默认旧模式的提示文字？";
    public const string ConfirmationCaption = "确认信息";
    public const uint MB_YESNO = 0x00000004;
    public const uint MB_ICONQUESTION = 0x00000020;
    public const uint ConfirmationFlags = MB_YESNO | MB_ICONQUESTION;
    public const int IDYES = 6;
    public const int HintTextNodeSize = 83;
    public const int HintTextBufferOffset = 2;
    public const int HintTextBufferSize = 80;

    /// <summary>Delphi cHintPropTextsOld (off_62E60C), indexed by node data byte zero.</summary>
    public static IReadOnlyList<string> OldDefaultTexts { get; } = Array.AsReadOnly(new[]
    {
        "重量<$v>", "持久<$v>", "数量<$v>", "品质<$v>"
    });

    /// <summary>
    /// Restores the legacy item-hint text for every non-hidden node. The tree and save button
    /// remain untouched when the user declines. On Yes, each row is updated before the next
    /// node is requested, then the tree is invalidated and saving is enabled, in Delphi order.
    /// </summary>
    public static void Execute(ITfrmGUIMmiOldClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(host.AnsiEncoding);
        if (host.Confirm(ConfirmationText, ConfirmationCaption, ConfirmationFlags) != IDYES)
            return;

        ITfrmGUIMmiOldHintTree tree = host.ItemHintTextTree
            ?? throw new InvalidOperationException("The host did not provide the item-hint text tree.");
        object? node = tree.GetFirst(includeHidden: false);
        while (node is not null)
        {
            Memory<byte> memory = tree.GetNodeData(node);
            Span<byte> data = memory.Span;
            int propertyIndex = data[0];
            if ((uint)propertyIndex >= (uint)OldDefaultTexts.Count)
                throw new IndexOutOfRangeException($"Item-hint property index {propertyIndex} is outside the four legacy defaults.");
            if (data.Length < HintTextBufferOffset + HintTextBufferSize)
                throw new ArgumentException("The VirtualStringTree node data is shorter than the legacy 83-byte record.", nameof(host));

            WriteShortString(data.Slice(HintTextBufferOffset, HintTextBufferSize), OldDefaultTexts[propertyIndex], host.AnsiEncoding);
            node = tree.GetNext(node, includeHidden: false);
        }

        tree.Invalidate();
        host.SaveHintTextEnabled = true;
    }

    /// <summary>
    /// Writes Delphi's 80-byte Move of a ShortString into node data. The observable prefix is
    /// its length byte and payload; the original stack bytes after that prefix were unspecified,
    /// so this deterministic port clears the unused tail (matching the main GuiEdit port).
    /// </summary>
    private static void WriteShortString(Span<byte> destination, string text, Encoding ansiEncoding)
    {
        if (destination.Length != HintTextBufferSize)
            throw new ArgumentException("Expected an 80-byte legacy short-string destination.", nameof(destination));
        destination.Clear();
        byte[] encoded = ansiEncoding.GetBytes(text);
        int length = Math.Min(255, encoded.Length);
        // The backing node owns only 79 characters plus the length byte. Delphi's subsequent
        // fixed-width Move therefore exposes at most this many source bytes to the node.
        length = Math.Min(length, destination.Length - 1);
        destination[0] = (byte)length;
        encoded.AsSpan(0, length).CopyTo(destination[1..]);
    }
}
