namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Required runtime effects called by TWealthAnimalMon.StruckDamage1.</summary>
public interface IWealthAnimalDamageHost
{
    void DamageHealth(int damage);
    int Random(int exclusiveUpperBound);
    void OpenCrazyMode(int seconds);
    void Broadcast(string message);
}

/// <summary>
/// Ports the active portion of ObjMon.pas TWealthAnimalMon.StruckDamage1.
/// The legacy bounty accumulation and alternate broadcasts are commented out.
/// </summary>
public static class WealthAnimalDamagePolicy
{
    public const string CrazyModeMessage = "系统公告：被围困的富贵兽，已经狂躁不安。豪华宝物，近在咫尺。请勇士们速速集结，杀怪夺宝。";

    public static void Apply(int damage, bool isDead, bool isCrazyMode, IWealthAnimalDamageHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (damage <= 0 || isDead)
            return;

        host.DamageHealth(damage);
        if (isCrazyMode)
            return;

        if (host.Random(100) == 0)
        {
            host.OpenCrazyMode(100);
            host.Broadcast(CrazyModeMessage);
        }
    }
}
