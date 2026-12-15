namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Source-faithful edit gate for TFrmFileList.vstPakEditing.</summary>
public static class Wave7_012_PakEditingPolicy
{
    /// <summary>
    /// Delphi sets Allowed on every call: only a non-nil node in column 3 (the cleartext
    /// password column) is editable. Sender is deliberately not consulted by the source.
    /// </summary>
    public static void Apply(object? node, int column, ref bool allowed)
    {
        allowed = node is not null && column == 3;
    }
}
