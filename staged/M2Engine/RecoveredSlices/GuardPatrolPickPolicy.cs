namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public interface IGuardPatrolPickItem
{
    string Name { get; }
    bool IsGhost { get; }
    void MakeGhost();
}

public interface IGuardPatrolPickHost
{
    IGuardPatrolPickItem? GetItemAtCurrentPosition();
    bool IsConfiguredName(string name);
    void HideItem(IGuardPatrolPickItem item);
}

/// <summary>Extracts TMoveSuperGuard.Run's locked item-pick branch.</summary>
public static class GuardPatrolPickPolicy
{
    public static bool TryPickCurrentItem(IGuardPatrolPickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        IGuardPatrolPickItem? item = host.GetItemAtCurrentPosition();
        if (item is null || item.IsGhost || !host.IsConfiguredName(item.Name))
            return false;

        item.MakeGhost();
        host.HideItem(item);
        return true;
    }
}
