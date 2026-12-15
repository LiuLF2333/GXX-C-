namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>A Delphi visible-list slot; its Item may be nil.</summary>
public sealed record StickMonsterVisibleSlot(object? Item);

/// <summary>Required list and reference-message operations for TStickMonster.VisbleActors.</summary>
public interface IStickMonsterVisibleCleanupHost
{
    void SendDigDown(int direction, int x, int y);
    void LockVisibleActors();
    int VisibleActorCount { get; }
    StickMonsterVisibleSlot? GetVisibleActorSlot(int index);
    void DisposeVisibleActorSlot(StickMonsterVisibleSlot slot);
    void ClearVisibleActors();
    void UnlockVisibleActors();
    void LogDisposeException(string exactMessage);
}

/// <summary>
/// Exact cleanup order for TStickMonster.VisbleActors from ObjMon2.pas. The reference
/// message is outside the cleanup try/catch; disposal failures are logged and swallowed,
/// while FixedHideMode is set after the caught cleanup block.
/// </summary>
public static class StickMonsterVisibleCleanupPolicy
{
    public const string DisposeExceptionMessage = "[Exception] TStickMonster.VisbleActors Dispose";

    public static void HideAndDispose(
        IStickMonsterVisibleCleanupHost host,
        int direction,
        int x,
        int y,
        Action<bool> setFixedHideMode)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(setFixedHideMode);

        host.SendDigDown(direction, x, y);
        try
        {
            host.LockVisibleActors();
            try
            {
                int count = host.VisibleActorCount;
                for (int i = 0; i < count; i++)
                {
                    StickMonsterVisibleSlot? slot = host.GetVisibleActorSlot(i);
                    if (slot?.Item is not null)
                        host.DisposeVisibleActorSlot(slot);
                }
                host.ClearVisibleActors();
            }
            finally
            {
                host.UnlockVisibleActors();
            }
        }
        catch
        {
            host.LogDisposeException(DisposeExceptionMessage);
        }

        setFixedHideMode(true);
    }
}
