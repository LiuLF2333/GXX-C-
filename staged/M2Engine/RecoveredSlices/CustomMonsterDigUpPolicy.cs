namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Source facts and effects used by ObjCustomMon.TCustomMonster.DigUpAll.</summary>
public interface ICustomMonsterDigUpCandidate
{
    bool StoneMode { get; }
    bool IsCustomMonster { get; }
    void DigUp();
}

public interface ICustomMonsterDigUpHost
{
    IReadOnlyList<ICustomMonsterDigUpCandidate?> GetMapObjects(int range);
}

/// <summary>
/// Preserves TCustomMonster.DigUpAll order: wake self first, query radius seven,
/// then wake only non-null stone-mode custom monsters in returned-list order.
/// </summary>
public static class CustomMonsterDigUpPolicy
{
    public const int NearbyDigUpRange = 7;

    public static void DigUpAll(ICustomMonsterDigUpCandidate self, ICustomMonsterDigUpHost host)
    {
        ArgumentNullException.ThrowIfNull(self);
        ArgumentNullException.ThrowIfNull(host);

        self.DigUp();
        IReadOnlyList<ICustomMonsterDigUpCandidate?> nearby = host.GetMapObjects(NearbyDigUpRange);
        int count = nearby.Count;
        for (int i = 0; i < count; i++)
        {
            ICustomMonsterDigUpCandidate? candidate = nearby[i];
            if (candidate is null || !candidate.StoneMode || !candidate.IsCustomMonster)
                continue;

            candidate.DigUp();
        }
    }
}
