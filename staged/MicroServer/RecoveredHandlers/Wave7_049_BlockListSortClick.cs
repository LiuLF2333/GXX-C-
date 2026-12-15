namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required access to TFrmSafeFilter.lstBlock's VCL Sorted property.</summary>
public interface IBlockListSortHost
{
    bool BlockListSorted { set; }
}

/// <summary>Ports TFrmSafeFilter.mniBlockSortClick: set lstBlock.Sorted to True.</summary>
public static class BlockListSortClickPolicy
{
    public static void Apply(object? sender, IBlockListSortHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _ = sender; // The Delphi event handler never reads Sender.
        host.BlockListSorted = true;
    }
}
