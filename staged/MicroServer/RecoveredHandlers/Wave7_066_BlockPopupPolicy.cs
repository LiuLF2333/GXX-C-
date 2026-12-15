namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required reads and writes used by TFrmSafeFilter.mniBlockPopup.</summary>
public interface IBlockPopupHost
{
    int ReadBlockItemCount();
    int ReadBlockItemIndex();
    bool BlockSortEnabled { get; set; }
    bool BlockClearEnabled { get; set; }
    bool BlockAddAllToTempEnabled { get; set; }
    bool BlockDeleteEnabled { get; set; }
    bool BlockAddToTempEnabled { get; set; }
}

/// <summary>Ports the popup-time enabled-state projection for the block list.</summary>
public static class BlockPopupPolicy
{
    public static void Apply(IBlockPopupHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.BlockSortEnabled = host.ReadBlockItemCount() > 0;
        host.BlockClearEnabled = host.BlockSortEnabled;
        host.BlockAddAllToTempEnabled = host.BlockSortEnabled;

        int initialIndex = host.ReadBlockItemIndex();
        bool selected = initialIndex >= 0;
        if (selected)
        {
            int currentIndex = host.ReadBlockItemIndex();
            int currentCount = host.ReadBlockItemCount();
            selected = currentIndex < currentCount;
        }

        host.BlockDeleteEnabled = selected;
        host.BlockAddToTempEnabled = selected;
    }
}
