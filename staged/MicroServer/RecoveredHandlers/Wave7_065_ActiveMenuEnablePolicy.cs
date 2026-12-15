namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Observable VCL control operations used by TFrmSafeFilter.pmActiveChange.</summary>
public interface IActiveFilterMenuHost
{
    int ReadActiveItemCount();
    void SetActiveSortEnabled(bool enabled);
    bool ReadActiveSortEnabled();
    void SetAddAllToTemporaryEnabled(bool enabled);
    void SetAddAllToPermanentEnabled(bool enabled);
    int ReadActiveItemIndex();
    void SetAddSelectedToTemporaryEnabled(bool enabled);
    void SetAddSelectedToPermanentEnabled(bool enabled);
    void SetKickSelectedEnabled(bool enabled);
}

/// <summary>Exact assignment and getter order for TFrmSafeFilter.pmActiveChange.</summary>
public static class Wave7_065_ActiveMenuEnablePolicy
{
    public static void OnActiveChange(IActiveFilterMenuHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.SetActiveSortEnabled(host.ReadActiveItemCount() > 0);
        // The Delphi code reads the menu item's Enabled field back after SetEnabled;
        // preserve this independently observable read rather than reusing the count.
        host.SetAddAllToTemporaryEnabled(host.ReadActiveSortEnabled());
        host.SetAddAllToPermanentEnabled(host.ReadActiveSortEnabled());

        bool selected = false;
        if (host.ReadActiveItemIndex() >= 0)
            selected = host.ReadActiveItemIndex() < host.ReadActiveItemCount();

        host.SetAddSelectedToTemporaryEnabled(selected);
        host.SetAddSelectedToPermanentEnabled(selected);
        host.SetKickSelectedEnabled(selected);
    }
}
