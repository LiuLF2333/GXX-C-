namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Host access to the list/menu properties read by TFrmSafeFilter.pmIpSectionPopup.</summary>
public interface IIpSectionPopupHost
{
    int ReadItemCount();
    int ReadItemIndex();
    void WriteSortEnabled(bool value);
    void WriteDeleteEnabled(bool value);
}

/// <summary>
/// Ports the popup projection for the IP-section menu. Each Delphi property read is a
/// separate host call, preserving its short-circuit behavior and observable read order.
/// </summary>
public static class Wave7_067_IpSectionPopupPolicy
{
    public static void Execute(IIpSectionPopupHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.WriteSortEnabled(host.ReadItemCount() > 0);
        bool selected = host.ReadItemIndex() >= 0 &&
                        host.ReadItemIndex() < host.ReadItemCount();
        host.WriteDeleteEnabled(selected);
    }
}
