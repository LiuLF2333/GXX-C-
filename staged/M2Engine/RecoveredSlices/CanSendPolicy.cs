namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Exact THeroObject.CanSend gate before forwarding hero messages to its master.</summary>
public readonly record struct HeroMasterSendState(bool HasMaster, bool MasterOffline, bool MasterDummy);

public static class HeroCanSendPolicy
{
    public static bool CanSend(HeroMasterSendState state) =>
        state.HasMaster && !state.MasterOffline && !state.MasterDummy;
}
