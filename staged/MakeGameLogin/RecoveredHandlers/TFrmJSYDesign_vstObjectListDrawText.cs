using System.Buffers.Binary;
using System.Drawing;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host boundary for VirtualTrees node storage, legacy VCL object inspection,
/// and the two fonts touched by the recovered cell-paint callback.
/// </summary>
public interface ITFrmJSYDesignObjectListDrawTextHost
{
    /// <summary>Equivalent to Sender.GetNodeData(Node); null means no node data.</summary>
    ReadOnlyMemory<byte>? GetNodeData(object? sender, object? node);

    /// <summary>
    /// Reads TControl.Enabled from the original 32-bit VCL object at byte offset
    /// 0x57. The source performs an unchecked TControl cast before this read.
    /// </summary>
    bool ReadLegacyEnabledFlag(uint objectAddress, int byteOffset);

    /// <summary>Equivalent to Obj is TRzTabSheet, including descendant classes.</summary>
    bool IsRzTabSheet(uint objectAddress);

    int GetSenderFontColor(object? sender);
    void SetTargetCanvasFontColor(object? targetCanvas, int color);
}

/// <summary>Outcome used for tests and callers that need to observe no-op paths.</summary>
public enum ObjectListDrawTextResult
{
    NoNodeData,
    NullObject,
    SenderFontColor,
    DisabledObjectGray
}

/// <summary>
/// Recovered translation of TFrmJSYDesign.vstObjectListDrawText (VA 0x005FCFA8).
/// The DFM labels it DrawText, but the machine-code stack cleanup is ret 0x14:
/// the actual event contract is OnBeforeCellPaint(sender, canvas, node, column,
/// cellRect). The generated Text/DefaultDraw parameters are consequently ignored.
/// </summary>
public static class TFrmJSYDesign_vstObjectListDrawText
{
    public const int ObjectEntrySize = 8;
    public const int ObjectPointerOffset = 4;
    public const int LegacyEnabledOffset = 0x57;
    public const int DisabledFontColor = 0x00808080;
    public const string RzTabSheetClassName = "TRzTabSheet";

    /// <summary>
    /// Executes the paint callback. It reads the 32-bit object reference from
    /// node-data byte offset +4; a null node-data pointer or object reference is
    /// an early no-op. A too-short node record raises ArgumentOutOfRangeException,
    /// matching the invalid memory access boundary instead of inventing a value.
    /// </summary>
    public static ObjectListDrawTextResult Execute(
        ITFrmJSYDesignObjectListDrawTextHost host,
        object? sender,
        object? targetCanvas,
        object? node,
        int column,
        string? text,
        Rectangle cellRect,
        ref bool defaultDraw)
    {
        ArgumentNullException.ThrowIfNull(host);

        ReadOnlyMemory<byte>? nodeData = host.GetNodeData(sender, node);
        if (nodeData is null)
            return ObjectListDrawTextResult.NoNodeData;

        // The original record is explicitly 8 bytes on Win32: AnsiString pointer
        // at +0 followed by a TObject pointer at +4. Do not use IntPtr.Size here.
        ReadOnlySpan<byte> bytes = nodeData.Value.Span;
        if (bytes.Length < ObjectPointerOffset + sizeof(uint))
            throw new ArgumentOutOfRangeException(nameof(node),
                $"The VirtualTrees node data must contain the 32-bit object pointer at byte offset {ObjectPointerOffset}.");

        uint objectAddress = BinaryPrimitives.ReadUInt32LittleEndian(
            bytes.Slice(ObjectPointerOffset, sizeof(uint)));
        if (objectAddress == 0)
            return ObjectListDrawTextResult.NullObject;

        // Delphi evaluates (not Enabled) first and only performs the class test
        // when Enabled is false. Preserve that short-circuit ordering.
        bool enabled = host.ReadLegacyEnabledFlag(objectAddress, LegacyEnabledOffset);
        if (!enabled && !host.IsRzTabSheet(objectAddress))
        {
            host.SetTargetCanvasFontColor(targetCanvas, DisabledFontColor);
            return ObjectListDrawTextResult.DisabledObjectGray;
        }

        int senderColor = host.GetSenderFontColor(sender);
        host.SetTargetCanvasFontColor(targetCanvas, senderColor);
        return ObjectListDrawTextResult.SenderFontColor;
    }
}
