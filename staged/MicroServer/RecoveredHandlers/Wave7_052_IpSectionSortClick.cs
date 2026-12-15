namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

public interface IIpSectionSortClickHost
{
    bool IpSectionListSorted { set; }
}

/// <summary>Ports TFrmSafeFilter.mniIpSectionSortClick: set lstIpSection.Sorted := True.</summary>
public static class Wave7_052_IpSectionSortClick
{
    public static void Execute(object? sender, IIpSectionSortClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.IpSectionListSorted = true;
    }
}
