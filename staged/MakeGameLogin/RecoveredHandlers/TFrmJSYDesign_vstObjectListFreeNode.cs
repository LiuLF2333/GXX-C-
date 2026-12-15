namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host access to the legacy 32-bit VirtualTrees node payload. The entry layout
/// is an AnsiString pointer at byte offset zero followed by a Control pointer.
/// </summary>
public interface IJSYDesignFreeNodeHost
{
    /// <summary>Equivalent to TBaseVirtualTree.GetNodeData(Sender, Node).</summary>
    nint GetNodeData(nint sender, nint node);

    /// <summary>
    /// Releases/clears the Delphi AnsiString reference stored at the supplied
    /// entry field offset. This must use the Delphi runtime's string cleanup
    /// semantics; a managed C# string must not be freed or substituted here.
    /// </summary>
    void ClearDelphiAnsiStringField(nint entryAddress, int fieldOffset);
}

/// <summary>Recovered handler for TFrmJSYDesign.vstObjectListFreeNode.</summary>
public static class TFrmJSYDesign_vstObjectListFreeNode
{
    public const int NameFieldOffset = 0;

    /// <summary>
    /// Gets the node payload and clears only its name reference. The Control
    /// pointer at offset +4 is intentionally left untouched, as in the original.
    /// </summary>
    public static void Execute(IJSYDesignFreeNodeHost host, nint sender, nint node)
    {
        ArgumentNullException.ThrowIfNull(host);

        nint entry = host.GetNodeData(sender, node);
        if (entry == 0)
            return;

        // Delphi Entry.Name := '' compiles to System.@LStrClr on payload +0.
        host.ClearDelphiAnsiStringField(entry, NameFieldOffset);
    }
}
