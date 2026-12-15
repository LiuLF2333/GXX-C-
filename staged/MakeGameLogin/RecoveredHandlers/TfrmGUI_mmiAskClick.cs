using System.Text;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Virtual-tree operations used by TfrmGUI.mmiAskClick.</summary>
public interface ITfrmGUIAskHintTree
{
    object? GetFirst(bool includeHidden);
    object? GetNext(object node, bool includeHidden);
    Memory<byte> GetNodeData(object node);
    void Invalidate();
}

/// <summary>UI and virtual-tree services read or mutated by the recovered handler.</summary>
public interface ITfrmGUIAskClickHost
{
    int MessageBox(string message, string caption, uint flags);
    ITfrmGUIAskHintTree ItemHintTextTree { get; }
    bool SaveHintTextEnabled { get; set; }
}

/// <summary>Recovered translation of MakeGameLogin/ports/GuiEdit/TfrmGUI.mmiAskClick.pas.</summary>
public static class TfrmGUI_mmiAskClick
{
    public const uint MbYesNo = 0x00000004;
    public const uint MbIconQuestion = 0x00000020;
    public const uint MbYesNoIconQuestion = MbYesNo | MbIconQuestion;
    public const int IdYes = 6;
    public const int HintTextBufferOffset = 2;
    public const int HintTextBufferLength = 80;

    public const string ConfirmationMessage = "是否要还原默认的ASK提示文字？";
    public const string ConfirmationCaption = "确认信息";

    // cHintPropTextsAsk, row order from GuiEdit.pas. Encoding is supplied by the host
    // because Delphi ShortString bytes follow the executable's active ANSI code page.
    public static readonly string[] AskHintTexts =
    [
        "<TextW:80:-1:重量:><$v>",
        "<TextW:80:-1:持久:><$v>",
        "<TextW:80:-1:数量:><$v>",
        "<TextW:80:-1:品质:><$v>"
    ];

    /// <summary>
    /// On IDYES, visits visible nodes in virtual-tree order, selects the ASK text by
    /// Data[0], writes Delphi's 80-byte ShortString buffer at Data+2, invalidates once,
    /// then enables the save button. Other MessageBox results leave all state untouched.
    /// Exceptions propagate at the same point as the source's ordinary method calls.
    /// </summary>
    public static void Execute(ITfrmGUIAskClickHost host, Encoding ansiEncoding)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(ansiEncoding);

        int answer = host.MessageBox(ConfirmationMessage, ConfirmationCaption, MbYesNoIconQuestion);
        if (answer != IdYes)
            return;

        ITfrmGUIAskHintTree tree = host.ItemHintTextTree;
        object? node = tree.GetFirst(includeHidden: false);
        while (node is not null)
        {
            Span<byte> data = tree.GetNodeData(node).Span;
            byte propertyIndex = data[0];
            SetHintTextBuffer(data, AskHintTexts[propertyIndex], ansiEncoding);
            node = tree.GetNext(node, includeHidden: false);
        }

        tree.Invalidate();
        host.SaveHintTextEnabled = true;
    }

    private static void SetHintTextBuffer(Span<byte> nodeData, string text, Encoding ansiEncoding)
    {
        Span<byte> destination = nodeData.Slice(HintTextBufferOffset, HintTextBufferLength);
        byte[] textBytes = ansiEncoding.GetBytes(text);

        // Delphi assigns this text to a ShortString, then copies its first 80 bytes.
        // Represent the visible ShortString as its length byte plus byte payload; unused
        // bytes are zero-filled because the Delphi stack tail is unspecified and ignored
        // by consumers of the length-prefixed value.
        Span<byte> shortString = stackalloc byte[HintTextBufferLength];
        shortString.Clear();
        shortString[0] = checked((byte)Math.Min(byte.MaxValue, textBytes.Length));
        textBytes.AsSpan(0, Math.Min(textBytes.Length, HintTextBufferLength - 1))
            .CopyTo(shortString[1..]);
        shortString.CopyTo(destination);
    }
}
