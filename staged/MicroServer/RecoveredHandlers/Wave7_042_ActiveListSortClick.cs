namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required access to the TFrmSafeFilter.lstActive TListBox Sorted property.</summary>
public interface IActiveListSortHost
{
    bool ActiveListSorted { set; }
}

/// <summary>Ports TFrmSafeFilter.mniActiveSortClick: set lstActive.Sorted to True.</summary>
public static class ActiveListSortClickPolicy
{
    public static void Apply(object? sender, IActiveListSortHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _ = sender; // Sender is not referenced by the Delphi handler.
        host.ActiveListSorted = true;
    }
}
