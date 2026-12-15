namespace GameOfGeeM2.CSharp.DBServer.RecoveredSlices;

/// <summary>Host operations used by DBServer/Ranking.pas manual refresh.</summary>
public interface IWave9_056_ManualRankingRefreshHost
{
    bool GlobalRefreshActive { get; }
    bool RefreshButtonEnabled { get; set; }
    uint GetTickCount();
    void SetAutoRefreshTick(uint tick);
    void RefreshRankingEngine();
    void RefreshDisplayedRanks();
}

/// <summary>
/// Preserves ButtonRefRankingClick statement order, including its lack of a
/// finally block: an exception leaves the refresh button disabled and skips
/// every later operation just as in the Delphi handler.
/// </summary>
public static class Wave9_056_ManualRankingRefreshPolicy
{
    public static void OnClick(IWave9_056_ManualRankingRefreshHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (host.GlobalRefreshActive)
            return;

        host.RefreshButtonEnabled = false;
        host.SetAutoRefreshTick(host.GetTickCount());
        host.RefreshRankingEngine();
        host.RefreshDisplayedRanks();
        host.RefreshButtonEnabled = true;
    }
}
