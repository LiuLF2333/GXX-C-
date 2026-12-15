namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Required effects for TMagicManager.MagReturn.</summary>
public interface IMagicResurrectionHost
{
    void ReviveTarget();
    void SetTargetHitPoints(int hitPoints);
    void SendAbilityUpdate(int messageCode, int param1, int param2, int param3, int param4, string text);
}

/// <summary>Ports MagReturn's unconditional revival, health restore, and notification order.</summary>
public static class MagicResurrectionPolicy
{
    public const int AbilityMessageCode = 20064;

    public static bool MagReturn(int targetMaxHitPoints, IMagicResurrectionHost target)
    {
        ArgumentNullException.ThrowIfNull(target);
        target.ReviveTarget();
        target.SetTargetHitPoints(targetMaxHitPoints);
        target.SendAbilityUpdate(AbilityMessageCode, 0, 0, 0, 0, string.Empty);
        return true;
    }
}
