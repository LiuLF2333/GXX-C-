namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Mutable portion of a base object used by TCustomMonster.ImprisonRange.</summary>
public sealed class ImprisonRangeTarget
{
    public int X { get; set; }
    public int Y { get; set; }
    public bool IsDead { get; init; }
    public bool IsGhost { get; init; }
    public bool IsImmune { get; init; }
    public uint ImprisonTick { get; set; }
    public int ImprisonMilliseconds { get; set; }
    public int ImprisonRange { get; set; }
    public int ImprisonX { get; set; }
    public int ImprisonY { get; set; }
    public bool IsImprisoned { get; set; }
}

public interface IImprisonRangeEvent
{
    void AddTarget(ImprisonRangeTarget target);
    void AddCurtain(IImprisonCurtain curtain);
}

public interface IImprisonCurtain
{
}

/// <summary>Required event and timer operations supplied by the game runtime.</summary>
public interface IImprisonRangeHost
{
    uint TickCount { get; }
    IImprisonRangeEvent CreateMagicEvent(bool formNpc, uint startTick, int durationMilliseconds);
    void RegisterMagicEvent(IImprisonRangeEvent magicEvent);
    IImprisonCurtain CreateCurtain(int x, int y, int durationMilliseconds);
    void RegisterCurtain(IImprisonCurtain curtain);
}

/// <summary>
/// Behavioral port of TCustomMonster.ImprisonRange. Event registration, per-target mutation,
/// curtain creation and list append order mirror ObjCustomMon.pas; host exceptions propagate
/// with the same partial mutations already performed.
/// </summary>
public static class ImprisonRangePolicy
{
    public static void Apply(
        ImprisonRangeTarget primary,
        int durationSeconds,
        int range,
        IReadOnlyList<ImprisonRangeTarget?> targets,
        IImprisonRangeHost host)
    {
        ArgumentNullException.ThrowIfNull(primary);
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(host);

        if (primary.IsImprisoned)
            return;

        if (range == 0)
        {
            if (primary.IsDead || primary.IsGhost || primary.IsImmune)
                return;

            var event0 = CreateAndRegisterEvent(durationSeconds, host);
            Imprison(primary, primary.X, primary.Y, durationSeconds, range, host);
            event0.AddTarget(primary);

            AddCurtain(event0, primary.X - 1, primary.Y, durationSeconds, host);
            AddCurtain(event0, primary.X + 1, primary.Y, durationSeconds, host);
            AddCurtain(event0, primary.X, primary.Y - 1, durationSeconds, host);
            AddCurtain(event0, primary.X, primary.Y + 1, durationSeconds, host);
            return;
        }

        var magicEvent = CreateAndRegisterEvent(durationSeconds, host);
        if (targets.Count > 0)
        {
            for (var i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                if (target is null || target.IsDead || target.IsGhost || target.IsImmune)
                    continue;
                if (DelphiAbs(unchecked(target.X - primary.X)) > range ||
                    DelphiAbs(unchecked(target.Y - primary.Y)) > range)
                    continue;

                Imprison(target, primary.X, primary.Y, durationSeconds, range, host);
                magicEvent.AddTarget(target);
            }
        }
        else
        {
            // ObjNpc.pas deliberately applies imprisonment to the primary without checking
            // death, ghost, or immunity when the caller's target list is empty.
            Imprison(primary, primary.X, primary.Y, durationSeconds, range, host);
            magicEvent.AddTarget(primary);
        }

        var minX = unchecked(primary.X - range);
        var maxX = unchecked(primary.X + range);
        var minY = unchecked(primary.Y - range);
        var maxY = unchecked(primary.Y + range);
        if (minX > maxX || minY > maxY)
            return;

        for (var x = minX; ; x = unchecked(x + 1))
        {
            for (var y = minY; ; y = unchecked(y + 1))
            {
                if (x == maxX || y == maxY || (x < maxX && y == minY) || (y < maxY && x == minX))
                    AddCurtain(magicEvent, x, y, durationSeconds, host);
                if (y == maxY)
                    break;
            }
            if (x == maxX)
                break;
        }
    }

    private static IImprisonRangeEvent CreateAndRegisterEvent(int durationSeconds, IImprisonRangeHost host)
    {
        var durationMilliseconds = unchecked(durationSeconds * 1000);
        var magicEvent = host.CreateMagicEvent(true, host.TickCount, durationMilliseconds);
        host.RegisterMagicEvent(magicEvent);
        return magicEvent;
    }

    private static void Imprison(
        ImprisonRangeTarget target, int centerX, int centerY, int durationSeconds, int range, IImprisonRangeHost host)
    {
        target.ImprisonTick = host.TickCount;
        target.ImprisonMilliseconds = unchecked(durationSeconds * 1000);
        target.ImprisonRange = range;
        target.ImprisonX = centerX;
        target.ImprisonY = centerY;
        target.IsImprisoned = true;
    }

    private static void AddCurtain(
        IImprisonRangeEvent magicEvent, int x, int y, int durationSeconds, IImprisonRangeHost host)
    {
        var curtain = host.CreateCurtain(x, y, unchecked(durationSeconds * 1000));
        host.RegisterCurtain(curtain);
        magicEvent.AddCurtain(curtain);
    }

    private static int DelphiAbs(int value) => value < 0 ? unchecked(-value) : value;
}
