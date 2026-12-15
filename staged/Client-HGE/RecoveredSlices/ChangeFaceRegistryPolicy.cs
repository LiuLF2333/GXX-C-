namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Storage contract for the client change-face recognition list.</summary>
public interface IChangeFaceRegistry
{
    int Count { get; }
    long Get(int index);
    void Add(long recognitionId);
    void DisposeAt(int index);
    void DeleteAt(int index);
}

/// <summary>
/// Ports ClFunc.pas AddChangeFace, DelChangeFace and IsChangingFace. The Delphi
/// list intentionally keeps duplicates; deletion removes and disposes only the
/// first matching pointer, while lookup stops at its first match.
/// </summary>
public static class ChangeFaceRegistryPolicy
{
    public static void AddChangeFace(long recognitionId, IChangeFaceRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.Add(recognitionId);
    }

    public static void DelChangeFace(long recognitionId, IChangeFaceRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        for (int i = 0; i < registry.Count; i++)
        {
            if (registry.Get(i) != recognitionId)
                continue;
            registry.DisposeAt(i);
            registry.DeleteAt(i);
            break;
        }
    }

    public static bool IsChangingFace(long recognitionId, IChangeFaceRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        for (int i = 0; i < registry.Count; i++)
            if (registry.Get(i) == recognitionId)
                return true;
        return false;
    }
}
