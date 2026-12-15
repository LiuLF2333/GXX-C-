namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>The required VCL VirtualTrees edit-link instance produced by TPropertyEditLink.Create.</summary>
public interface IPropertyEditLink
{
}

/// <summary>Host boundary for the unit-local Delphi TPropertyEditLink constructor.</summary>
public interface IFileListEditLinkHost
{
    /// <summary>Equivalent to TPropertyEditLink.Create; may return null if Delphi construction returns nil.</summary>
    IPropertyEditLink? CreatePropertyEditLink();
}

/// <summary>Source-faithful port of TFrmFileList.vstPakCreateEditor.</summary>
public static class FileListCreateEditorHandler
{
    /// <summary>
    /// Delphi clears the out interface on entry, creates one TPropertyEditLink, and assigns
    /// that interface to EditLink. Sender, Node, and Column are intentionally unused.
    /// </summary>
    public static void CreateEditor(
        object? sender,
        object? node,
        int column,
        IFileListEditLinkHost host,
        out IPropertyEditLink? editLink)
    {
        // Delphi's out-parameter initialization is observable if constructor code fails.
        editLink = null;
        ArgumentNullException.ThrowIfNull(host);
        editLink = host.CreatePropertyEditLink();
    }
}
