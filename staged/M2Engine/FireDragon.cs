using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// First-party port of M2Engine/FireDragon.pas. The original unit inherits from the Delphi
/// monster/object hierarchy and calls UserEngine, map, event, message, and tick services.
/// Those services are exposed here as a host contract so the port can be integrated with the
/// eventual C# engine without silently substituting gameplay behavior.
/// </summary>
public interface IFireDragonTarget
{
    int X { get; }
    int Y { get; }
    bool IsDead { get; }
    bool IsGhost { get; }
    object? Map { get; }

    void SendMessage(IFireDragonActor source, int message, int p1, int p2, int p3, int p4, string text);
}

public interface IFireDragonVisibleActor
{
    IFireDragonTarget? BaseObject { get; }
}

public interface IFireDragonActor : IFireDragonTarget
{
    int Direction { get; set; }
    int ViewRange { get; set; }
    int DcMin { get; }
    int DcMax { get; }
    void SendActorReferenceMessage(int message, int p1, int p2, int p3, object? reference, string text, int delay = 0);
}

public interface IFireDragonHost
{
    uint GetTickCount();
    int NextRandom(int exclusiveUpperBound);
    int GetNextDirection(int fromX, int fromY, int toX, int toY);
    bool IsProperTarget(IFireDragonActor attacker, IFireDragonTarget target);

    /// <summary>Return stable snapshots; the Delphi hash list was explicitly locked while scanned.</summary>
    IReadOnlyList<IFireDragonVisibleActor?> GetVisibleActors(IFireDragonActor owner);
    IReadOnlyList<IFireDragonTarget?> GetMonsterObjects();
    IReadOnlyList<IFireDragonTarget?> GetMapBaseObjects(IFireDragonActor owner, int x, int y, int range);

    void SetTarget(IFireDragonActor owner, IFireDragonTarget target);
    void SendMessage(IFireDragonTarget recipient, IFireDragonActor source, int message,
        int p1, int p2, int p3, int p4, string text);
    void SendReferenceMessage(IFireDragonActor source, int message, int p1, int p2, int p3,
        object? reference, string text, int delay = 0);
    void SendAttackMessage(IFireDragonActor owner, int message, int direction, int x, int y);
    void SendDelayMessage(IFireDragonActor owner, int message, int power, int packedPosition,
        int attackType, IFireDragonTarget target, string text, int delay);
    void AddFireBurnEvent(IFireDragonActor owner, int x, int y, int eventType, int duration, int damage);
    void SearchTarget(FireDragonMonster monster);
    void ClearVisibleActors(IFireDragonActor owner);
    void RunBase(IFireDragonActor actor);
    void RecalculateBaseAbility(IFireDragonActor actor);
    void LogException(string message);
}

/// <summary>Shared state inherited from the original Delphi monster/object classes.</summary>
public abstract class FireDragonActor : IFireDragonActor
{
    protected FireDragonActor(IFireDragonHost host) => Host = host ?? throw new ArgumentNullException(nameof(host));

    protected IFireDragonHost Host { get; }
    public int X { get; set; }
    public int Y { get; set; }
    public bool IsDead { get; set; }
    public bool IsGhost { get; set; }
    public object? Map { get; set; }
    public int Direction { get; set; }
    public int ViewRange { get; set; } = 13;
    public int DcMin { get; set; }
    public int DcMax { get; set; }
    public IFireDragonTarget? CurrentTarget { get; protected set; }
    public uint WalkTick { get; set; }
    public uint HitTick { get; set; }
    public uint SearchEnemyTick { get; set; }
    public int WalkSpeed { get; set; }
    public int NextHitTime { get; set; }
    public int WalkDelay { get; set; }
    public int HitDelay { get; set; }
    public uint TargetFocusTick { get; set; }
    public int AntiPoison { get; protected set; }
    public bool IsAnimal { get; protected set; } = true;
    public bool StickMode { get; protected set; }
    public bool UnParalysis { get; protected set; }
    public bool FixedHideMode { get; protected set; }
    public bool StoneMode { get; protected set; }
    public int[] StatusTime { get; } = new int[6];

    public virtual void SendMessage(IFireDragonActor source, int message, int p1, int p2, int p3, int p4, string text) =>
        Host.SendMessage(this, source, message, p1, p2, p3, p4, text);

    public void SendActorReferenceMessage(int message, int p1, int p2, int p3, object? reference,
        string text, int delay = 0) => Host.SendReferenceMessage(this, message, p1, p2, p3, reference, text, delay);

    public virtual void RecalculateAbilities() => Host.RecalculateBaseAbility(this);

    protected void SetTargetCreat(IFireDragonTarget target)
    {
        CurrentTarget = target;
        Host.SetTarget(this, target);
    }

    protected int RollDamage()
    {
        if (DcMax < DcMin)
            throw new InvalidOperationException("Fire dragon DC range is inverted.");

        return unchecked(Host.NextRandom(DcMax - DcMin + 1) + DcMin);
    }

    protected static uint Elapsed(uint now, uint then) => unchecked(now - then);
    protected static int PackedPosition(int x, int y) => unchecked((ushort)x | (y << 16));

    public abstract bool AttackTarget();
    public abstract void Run();
}

/// <summary>Fire Dragon Boss: visible-target scanning, lightning, fire-ring attack and guard coordination.</summary>
public sealed class FireDragonMonster : FireDragonActor
{
    public FireDragonMonster(IFireDragonHost host) : base(host)
    {
        IsAnimal = false;
        StickMode = true;
        AntiPoison = 200;
        UnParalysis = true;
        ViewRange = 13;
        AttackTick = host.GetTickCount();
        FixedHideMode = false;
        LightTick = host.GetTickCount();
    }

    public uint AttackTick { get; set; }
    public uint LightTick { get; set; }

    private static int DelphiAbsDifference(int left, int right)
    {
        int difference = unchecked(left - right);
        return difference < 0 ? unchecked(-difference) : difference;
    }

    public override void RecalculateAbilities()
    {
        base.RecalculateAbilities();
        StickMode = true;
        AntiPoison = 200;
        UnParalysis = true;
        FixedHideMode = false;
    }

    private bool CheckAttackTarget(int range)
    {
        foreach (var visible in Host.GetVisibleActors(this))
        {
            var target = visible?.BaseObject;
            if (target is null || target.IsDead || !Host.IsProperTarget(this, target))
                continue;
            if (DelphiAbsDifference(X, target.X) <= range && DelphiAbsDifference(Y, target.Y) <= range)
                return true;
        }
        return false;
    }

    private bool MagBigExplosion(int power, int x, int y, int range)
    {
        if (CurrentTarget is null)
            return false;

        Direction = Host.GetNextDirection(X, Y, CurrentTarget.X, CurrentTarget.Y);
        var hit = false;
        foreach (var target in Host.GetMapBaseObjects(this, x, y, range))
        {
            if (target is null || target.IsDead || target.IsGhost || !Host.IsProperTarget(this, target))
                continue;

            SetTargetCreat(target);
            target.SendMessage(this, FireDragonMessages.MagStruck, 0, power, 0, 0, string.Empty);
            hit = true;
        }
        return hit;
    }

    public override bool AttackTarget()
    {
        try
        {
            if (!CheckAttackTarget(ViewRange))
                return false;

            if (Elapsed(Host.GetTickCount(), LightTick) > 10_000)
            {
                LightTick = Host.GetTickCount();
                var guards = Host.GetMonsterObjects();
                if (guards.Count > 0)
                {
                    var selectedOrdinal = Host.NextRandom(6);
                    var ordinal = 0;
                    foreach (var candidate in guards)
                    {
                        if (candidate is null || !ReferenceEquals(candidate.Map, Map))
                            continue;

                        // The Delphi code blindly cast every same-map monster to TFireDragonGuard.
                        // C# uses a type check to avoid corrupting unrelated monster state.
                        if (candidate is not FireDragonGuard guard)
                            continue;
                        if (guard.IsLight || guard.CanAttack)
                            break;

                        if (ordinal == selectedOrdinal)
                        {
                            guard.CanAttack = true;
                            guard.LightDuration = 3_000;
                            guard.SendActorReferenceMessage(FireDragonMessages.FlyAxe, 1, guard.X, guard.Y,
                                guard, string.Empty);
                        }
                        else
                        {
                            guard.SendActorReferenceMessage(FireDragonMessages.Lighting, 1, guard.X, guard.Y,
                                guard, string.Empty);
                        }
                        guard.IsLight = true;
                        guard.SearchEnemyTick = Host.GetTickCount();
                        ordinal++;
                        if (ordinal >= 6)
                            break;
                    }
                }
            }

            if (!CheckAttackTarget(ViewRange - 2))
                return false;

            if (unchecked((int)Elapsed(Host.GetTickCount(), HitTick)) > NextHitTime)
            {
                HitTick = Host.GetTickCount();
                if (Host.NextRandom(3) == 0)
                {
                    Host.SendAttackMessage(this, FireDragonMessages.Hit, Direction, X, Y);
                    var power = RollDamage();
                    foreach (var visible in Host.GetVisibleActors(this))
                    {
                        var target = visible?.BaseObject;
                        if (target is null || target.IsDead || !Host.IsProperTarget(this, target))
                            continue;
                        if (DelphiAbsDifference(X, target.X) > ViewRange || DelphiAbsDifference(Y, target.Y) > ViewRange)
                            continue;

                        TargetFocusTick = Host.GetTickCount();
                        Host.SendDelayMessage(this, FireDragonMessages.DelayMagic, power,
                            PackedPosition(target.X, target.Y), 2, target, string.Empty, 600);
                        if (Host.NextRandom(4) == 0)
                            SetTargetCreat(target);
                    }
                }
                else if (CurrentTarget is not null)
                {
                    var target = CurrentTarget;
                    var power = RollDamage();
                    MagBigExplosion(power, target.X, target.Y, 3);
                    SendActorReferenceMessage(FireDragonMessages.Lighting, 1, X, Y, target, string.Empty);
                    SendActorReferenceMessage(FireDragonMessages.FlyAxe, 1, X, Y, target, string.Empty, 500);
                }
            }

            return true;
        }
        catch
        {
            Host.LogException("{异常} TFireDragon:AttackTarget");
            return false;
        }
    }

    public override void Run()
    {
        try
        {
            if (!IsGhost && !IsDead && StatusTime[FireDragonMessages.PoisonStone] == 0)
            {
                if (Elapsed(Host.GetTickCount(), SearchEnemyTick) > 1_000 && CurrentTarget is null)
                {
                    SearchEnemyTick = Host.GetTickCount();
                    Host.SearchTarget(this);
                }

                if (unchecked((int)Elapsed(Host.GetTickCount(), WalkTick)) > WalkSpeed)
                {
                    WalkTick = Host.GetTickCount();
                    if (Elapsed(Host.GetTickCount(), AttackTick) > 3_000)
                    {
                        if (AttackTarget())
                        {
                            Host.RunBase(this);
                            return;
                        }

                        if (Elapsed(Host.GetTickCount(), AttackTick) > 10_000)
                        {
                            // Delphi disposed visible-list wrapper records before clearing them.
                            // The C# host owns their lifetime and performs the corresponding clear.
                            Host.ClearVisibleActors(this);
                            AttackTick = Host.GetTickCount();
                        }
                    }
                }
            }
        }
        catch
        {
            Host.LogException("{异常} TFireDragon:Run");
        }
        Host.RunBase(this);
    }
}

/// <summary>Stone statue guard participating in the boss's light-and-attack sequence.</summary>
public sealed class FireDragonGuard : FireDragonActor
{
    public FireDragonGuard(IFireDragonHost host) : base(host)
    {
        StoneMode = true;
        IsAnimal = false;
        StickMode = true;
        AntiPoison = 200;
        UnParalysis = true;
        LightDuration = 2_500;
        AttackCoordinates = string.Empty;
    }

    public bool IsLight { get; set; }
    public bool CanAttack { get; set; }
    public uint LightTick { get; set; }
    public uint LightDuration { get; set; }
    public string AttackCoordinates { get; set; }

    public override void RecalculateAbilities()
    {
        base.RecalculateAbilities();
        StoneMode = true;
        IsAnimal = false;
        StickMode = true;
        AntiPoison = 200;
        UnParalysis = true;
    }

    private bool MagBigExplosion(int power, int x, int y, int range)
    {
        Host.AddFireBurnEvent(this, x, y, FireDragonMessages.FireDragonEvent, 4_000, 0);
        var hit = false;
        foreach (var target in Host.GetMapBaseObjects(this, x, y, range))
        {
            if (target is null || target.IsDead || target.IsGhost || !Host.IsProperTarget(this, target))
                continue;

            SetTargetCreat(target);
            target.SendMessage(this, FireDragonMessages.MagStruck, 0, power, 0, 0, string.Empty);
            hit = true;
        }
        return hit;
    }

    public override bool AttackTarget()
    {
        try
        {
            var now = Host.GetTickCount();
            if (unchecked((int)Elapsed(now, HitTick)) > NextHitTime)
            {
                HitTick = now;
                if (AttackCoordinates.Contains('|'))
                {
                    var power = RollDamage();
                    foreach (var coordinate in AttackCoordinates.Split('|'))
                    {
                        if (coordinate.Length == 0)
                            continue;
                        var (x, y) = RecoveredSlices.Wave9_082_FireDragonCoordinatePolicy.Parse(coordinate);
                        MagBigExplosion(power, x, y, 1);
                    }
                }
                // Source returns true after cooldown even when there are no valid coordinates.
                return true;
            }
            return false;
        }
        catch
        {
            Host.LogException("{异常} TFireDragonGuard:AttackTarget");
            return false;
        }
    }

    public override void Run()
    {
        try
        {
            if (!IsGhost && !IsDead && StatusTime[FireDragonMessages.PoisonStone] == 0)
            {
                var now = Host.GetTickCount();
                if (unchecked((int)Elapsed(now, WalkTick)) > WalkSpeed)
                {
                    WalkTick = now;
                    if (IsLight && Elapsed(now, SearchEnemyTick) > LightDuration)
                    {
                        SearchEnemyTick = now;
                        LightDuration = 2_500;
                        IsLight = false;
                    }

                    if (CanAttack && !IsLight && AttackCoordinates.Length > 0 && AttackTarget())
                        CanAttack = false;
                }
            }
            Host.RunBase(this);
        }
        catch
        {
            Host.LogException("{异常} TFireDragonGuard:Run");
        }
    }

}

public static class FireDragonMessages
{
    public const int Hit = 20006;
    public const int DelayMagic = 30004;
    public const int FlyAxe = 20101;
    public const int Lighting = 20102;
    public const int MagStruck = 30002;
    public const int PoisonStone = 5;
    public const int FireDragonEvent = 17;
}
