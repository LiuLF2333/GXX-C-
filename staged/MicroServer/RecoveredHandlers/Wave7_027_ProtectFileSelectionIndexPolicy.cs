using System.Globalization;

namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>
/// VCL/runtime operations used by TFrmMain.lstProtectFileClick. Calls are kept
/// separate so repeated ItemIndex reads, partial row updates, and exception order
/// remain observable in a concrete WinForms adapter and in verification.
/// </summary>
public interface IProtectFileSelectionIndexHost
{
    void ClearImageIndexRows();

    /// <summary>Equivalent to lstProtectFile.ItemIndex; Delphi reads it twice on selection.</summary>
    int ProtectFileItemIndex { get; }

    /// <summary>Equivalent to lstProtectFile.Items.Objects[index].</summary>
    object? GetProtectFileObject(int index);

    /// <summary>Equivalent to the recovered TProtectFile.Count method.</summary>
    int GetImageIndexCount(object protectFile);

    /// <summary>Equivalent to the recovered TProtectFile.Items(index) method.</summary>
    int GetImageIndex(object protectFile, int index);

    /// <summary>Equivalent to lstProtectFileIndex.Items.Add.</summary>
    void AddImageIndexRow(string text);

    /// <summary>Equivalent to the form's Method_7F06E0 button-state refresh.</summary>
    void RefreshProtectFileButtons();
}

public static class ProtectFileSelectionIndexPolicy
{
    /// <summary>
    /// Rebuilds the image-index list from the selected protection record.
    /// The list is cleared before selection is checked. A missing selection or nil
    /// Objects[] entry skips enumeration, but still refreshes the buttons. The
    /// selected index is read again for the Objects[] lookup, and Count is captured
    /// once before the ascending loop, matching the source's call sequence.
    /// Exceptions propagate; in particular, they skip the final button refresh and
    /// preserve any rows already appended.
    /// </summary>
    public static void OnProtectFileSelectionChanged(IProtectFileSelectionIndexHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.ClearImageIndexRows();

        if (host.ProtectFileItemIndex >= 0)
        {
            object? protectFile = host.GetProtectFileObject(host.ProtectFileItemIndex);
            if (protectFile is not null)
            {
                int count = host.GetImageIndexCount(protectFile);
                for (int index = 0; index < count; index++)
                {
                    int value = host.GetImageIndex(protectFile, index);
                    string text = value.ToString(CultureInfo.InvariantCulture);
                    host.AddImageIndexRow(text);
                }
            }
        }

        host.RefreshProtectFileButtons();
    }
}
