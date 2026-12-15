using System.Text;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// The first field of TJSYObjectEntry is an AnsiString pointer. Its bytes live outside the
/// VirtualTree node-data block, so the native host must resolve the string pointer and expose
/// only its bounded byte payload; the handler then decodes those bytes with the Delphi ANSI code page.
/// </summary>
public readonly record struct DelphiAnsiStringPayload(ReadOnlyMemory<byte> Buffer, int ByteLength);

/// <summary>Host bridge for the 8-byte TJSYObjectEntry node and JSYTrace side effects.</summary>
public interface ITFrmJSYDesignObjectListTextSource
{
    int NodeDataSize { get; }
    nint GetNativeNodeAddress(object node);
    DelphiAnsiStringPayload GetNameAnsiString(object node);
    void TraceGetText(nint nodeAddress, int column);
    void TraceGetTextResult(string text);
}

/// <summary>Recovered translation of TFrmJSYDesign.vstObjectListGetText.</summary>
public static class TFrmJSYDesign_vstObjectListGetText
{
    // FormCreate sets NodeDataSize to 8: AnsiString pointer at +0 and Control pointer at +4.
    public const int RequiredNodeDataSize = 8;

    /// <summary>
    /// The source ignores Column and TextType: every cell receives the node's Name field.
    /// It logs before lookup and after assignment, replacing CellText for every column value.
    /// </summary>
    public static void GetText(
        ITFrmJSYDesignObjectListTextSource sender,
        object node,
        int column,
        int textType,
        Encoding delphiAnsiEncoding,
        ref string cellText)
    {
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(delphiAnsiEncoding);
        _ = textType; // TVSTTextType is not consulted by the recovered routine.

        if (sender.NodeDataSize < RequiredNodeDataSize)
            throw new InvalidOperationException(
                $"The object-list node record must be at least {RequiredNodeDataSize} bytes.");

        nint nodeAddress = sender.GetNativeNodeAddress(node);
        sender.TraceGetText(nodeAddress, column);

        DelphiAnsiStringPayload name = sender.GetNameAnsiString(node);
        if ((uint)name.ByteLength > (uint)name.Buffer.Length)
            throw new FormatException("The Delphi AnsiString byte length exceeds its available payload.");

        cellText = delphiAnsiEncoding.GetString(name.Buffer.Span[..name.ByteLength]);
        sender.TraceGetTextResult(cellText);
    }
}
