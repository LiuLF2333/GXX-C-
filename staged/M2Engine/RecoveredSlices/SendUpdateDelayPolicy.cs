namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Client action identifiers used by TBaseObject.SendUpdateMsgA.</summary>
public static class M2ClientMessageIds
{
    public const ushort Spell = 3017, HorseRun = 3009, Turn = 3010, Walk = 3011,
        SitDown = 3012, Run = 3013, Hit = 3014, HeavyHit = 3015, BigHit = 3016,
        PowerHit = 3018, LongHit = 3019, WideHit = 3024, FireHit = 3025,
        CrsHit = 3036, TwnHit = 3037, Hit43 = 3043, SwordHit = 3056,
        Hit66 = 3066, Hit66_1 = 3166, Hit101 = 3101, Hit102 = 3102,
        Hit103 = 3103, Hit113 = 3113, Hit115 = 3115, CustomHit001 = 6000,
        CustomMagicCount = 300;
}

/// <summary>
/// Pure delay-cap policy extracted from Delphi SendUpdateMsgA. The source computes
/// the greatest elapsed time among replaced late messages, then limits it by the
/// configured cap for the action identifier. Unknown identifiers cap to zero.
/// </summary>
public static class SendUpdateDelayPolicy
{
    public readonly record struct Caps(int Magic, int Run, int Turn, int Walk, int DigUp, int Hit);

    public static bool IsLateAction(ushort ident, Caps caps, out uint maxDelay)
    {
        int cap = ident switch
        {
            M2ClientMessageIds.Spell => caps.Magic,
            M2ClientMessageIds.HorseRun or M2ClientMessageIds.Run => caps.Run,
            M2ClientMessageIds.Turn => caps.Turn,
            M2ClientMessageIds.Walk => caps.Walk,
            M2ClientMessageIds.SitDown => caps.DigUp,
            M2ClientMessageIds.Hit or M2ClientMessageIds.HeavyHit or M2ClientMessageIds.BigHit or
            M2ClientMessageIds.PowerHit or M2ClientMessageIds.LongHit or M2ClientMessageIds.CrsHit or
            M2ClientMessageIds.TwnHit or M2ClientMessageIds.WideHit or M2ClientMessageIds.FireHit or
            M2ClientMessageIds.Hit43 or M2ClientMessageIds.Hit66 or M2ClientMessageIds.Hit66_1 or
            M2ClientMessageIds.SwordHit or M2ClientMessageIds.Hit101 or M2ClientMessageIds.Hit102 or
            M2ClientMessageIds.Hit103 or M2ClientMessageIds.Hit113 or M2ClientMessageIds.Hit115 => caps.Hit,
            _ when ident >= M2ClientMessageIds.CustomHit001 &&
                   ident < M2ClientMessageIds.CustomHit001 + M2ClientMessageIds.CustomMagicCount => caps.Hit,
            _ => 0
        };
        maxDelay = unchecked((uint)Math.Max(cap, 0));
        return cap != 0;
    }

    public static uint ElapsedSince(uint now, uint deliveryTick) => unchecked(now - deliveryTick);

    public static uint ClampElapsed(uint elapsed, ushort ident, Caps caps)
    {
        IsLateAction(ident, caps, out uint cap);
        return Math.Min(elapsed, cap);
    }
}
