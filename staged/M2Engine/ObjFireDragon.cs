using System;
using System.Collections.Generic;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Source-compatible form of M2Share.pas tick_diff for wrapping DWORD ticks.</summary>
internal static class ObjFireDragonTickMath
{
    public static uint TickDiff(uint start, uint end) =>
        end >= start ? end - start : unchecked(uint.MaxValue - start + end);
}

/// <summary>Source-specific callbacks missing from the earlier shared FireDragon adapter.</summary>
public interface IObjFireDragonHost : IFireDragonHost
{
    void SearchTarget(IFireDragonActor owner);
    void SendTargetReferenceMessage(IFireDragonTarget recipient, int message, int p1, int p2, int p3,
        object? reference, string text, int delay = 0);
    void SendTargetMessage(IFireDragonTarget recipient, int message, int p1, int p2, int p3, int p4,
        string text, int delay = 0);
}

/// <summary>
/// Source-specific port of ObjFireDragon.pas. The sibling FireDragon.cs contains an
/// earlier behavior-focused reconstruction; these named classes preserve the Delphi
/// TFireDragon / TFireDragonGuard responsibilities and timing rules. Map, visible-list,
/// event, message, and random services are supplied through IFireDragonHost.
/// </summary>
public sealed class TFireDragon : FireDragonActor
{
    public const int FireDragonFocusEffect = 10205;

    public TFireDragon(IObjFireDragonHost host) : base(host)
    {
        IsAnimal = false;
        StickMode = true;
        AntiPoison = 200;
        UnParalysis = true;
        ViewRange = 13;
        AttackTick = Host.GetTickCount();
        FixedHideMode = false;
        LightTick = Host.GetTickCount();
    }

    public uint AttackTick { get; private set; }
    public uint LightTick { get; private set; }

    public override void RecalculateAbilities()
    {
        base.RecalculateAbilities();
        StickMode = true;
        AntiPoison = 200;
        UnParalysis = true;
        FixedHideMode = false;
    }

    private bool CheckAttackTarget(int viewRange)
    {
        foreach (var visible in Host.GetVisibleActors(this))
        {
            var target = visible?.BaseObject;
            if (target is null || target.IsDead || !Host.IsProperTarget(this, target))
                continue;

            if (Math.Abs(X - target.X) <= viewRange && Math.Abs(Y - target.Y) <= viewRange)
                return true;
        }

        return false;
    }

    private int RollDragonDamage()
    {
        // ObjFireDragon.pas uses Random(DC2 - DC1) + 1 + DC1. The lower
        // bound is therefore DC1 + 1 (including when the endpoints match).
        return unchecked(Host.NextRandom(unchecked(DcMax - DcMin)) + 1 + DcMin);
    }

    private bool MagBigExplosion(int power, int x, int y, int range)
    {
        var target = CurrentTarget;
        if (target is null)
            return false;

        Direction = Host.GetNextDirection(X, Y, target.X, target.Y);
        ((IObjFireDragonHost)Host).SendTargetMessage(target, FireDragonFocusEffect,
            0, 0, 0, 83, string.Empty, 500);

        var hit = false;
        foreach (var candidate in Host.GetMapBaseObjects(this, x, y, range))
        {
            if (candidate is null || candidate.IsDead || candidate.IsGhost || !Host.IsProperTarget(this, candidate))
                continue;

            SetTargetCreat(candidate);
            candidate.SendMessage(this, FireDragonMessages.MagStruck, 0, power, 0, 0, string.Empty);
            hit = true;
        }

        return hit;
    }

    public override bool AttackTarget()
    {
        try
        {
            // Delphi checks visibility before sampling the comparison tick, then reads
            // the clock again when it stores the new light tick.
            if (Wave9_100_FireDragonLightTickPolicy.TryBeginLightSequence(
                    hasVisibleTarget: () => CheckAttackTarget(ViewRange), getTickCount: Host.GetTickCount,
                    previousLightTick: LightTick, assignLightTick: tick => LightTick = tick))
            {
                var guards = Host.GetMonsterObjects();
                if (guards.Count > 0)
                {
                    var selectedGuardOrdinal = Host.NextRandom(6);
                    var guardOrdinal = 0;

                    foreach (var candidate in guards)
                    {
                        if (candidate is not TFireDragonGuard guard || !ReferenceEquals(guard.Map, Map))
                            continue;

                        // The source stops if the previous six-guard light sequence was not consumed.
                        if (guard.IsLight || guard.CanAttack)
                            break;

                        if (guardOrdinal == selectedGuardOrdinal)
                        {
                            guard.CanAttack = true;
                            guard.LightDuration = 3_000;
                            guard.SendActorReferenceMessage(FireDragonMessages.FlyAxe, 1, guard.X, guard.Y,
                                guard, string.Empty);
                        }

                        // The original simultaneous-lighting message is commented out.
                        guard.IsLight = true;
                        guard.SearchEnemyTick = Host.GetTickCount();
                        guardOrdinal++;
                        if (guardOrdinal >= 6)
                            break;
                    }
                }
            }

            if (!CheckAttackTarget(ViewRange - 2))
                return false;

            if ((long)ObjFireDragonTickMath.TickDiff(HitTick, Host.GetTickCount()) > (long)NextHitTime + HitDelay)
            {
                HitTick = Host.GetTickCount();
                HitDelay = 0;

                if (Host.NextRandom(3) == 0)
                {
                    Host.SendAttackMessage(this, FireDragonMessages.Hit, Direction, X, Y);
                    var power = RollDragonDamage();

                    foreach (var visible in Host.GetVisibleActors(this))
                    {
                        var target = visible?.BaseObject;
                        if (target is null || target.IsDead || !Host.IsProperTarget(this, target))
                            continue;

                        if (Math.Abs(X - target.X) > ViewRange || Math.Abs(Y - target.Y) > ViewRange)
                            continue;

                        TargetFocusTick = Host.GetTickCount();
                        Host.SendDelayMessage(this, FireDragonMessages.DelayMagic, power,
                            PackedPosition(target.X, target.Y), 2, target, string.Empty, 600);
                        if (Host.NextRandom(4) == 0)
                            SetTargetCreat(target);
                    }
                }
                else if (CurrentTarget is { } target)
                {
                    var power = RollDragonDamage();
                    if (MagBigExplosion(power, target.X, target.Y, 3))
                        SendActorReferenceMessage(FireDragonMessages.Lighting, 1, X, Y, target, string.Empty);
                }
            }

            return true;
        }
        catch
        {
            Host.LogException("{异常} TFireDragon.AttackTarget");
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
                    ((IObjFireDragonHost)Host).SearchTarget(this);
                }

                if ((long)ObjFireDragonTickMath.TickDiff(WalkTick, Host.GetTickCount()) > (long)WalkSpeed + WalkDelay)
                {
                    WalkTick = Host.GetTickCount();
                    WalkDelay = 0;

                    if (Elapsed(Host.GetTickCount(), AttackTick) > 3_000)
                    {
                        if (AttackTarget())
                        {
                            Host.RunBase(this);
                            return;
                        }

                        if (Elapsed(Host.GetTickCount(), AttackTick) > 10_000)
                        {
                            Host.ClearVisibleActors(this);
                            AttackTick = Host.GetTickCount();
                        }
                    }
                }
            }
        }
        catch
        {
            Host.LogException("{异常} TFireDragon.Run");
        }

        Host.RunBase(this);
    }
}

/// <summary>Stone-guard companion that lights in a six-member cycle and attacks configured tiles.</summary>
public sealed class TFireDragonGuard : FireDragonActor
{
    public TFireDragonGuard(IObjFireDragonHost host) : base(host)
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
    public uint LightDuration { get; set; }
    public string AttackCoordinates { get; set; }

    private int RollDragonDamage()
    {
        // ObjFireDragon.pas uses Random(DC2 - DC1) + 1 + DC1. The lower
        // bound is therefore DC1 + 1 (including when the endpoints match).
        return unchecked(Host.NextRandom(unchecked(DcMax - DcMin)) + 1 + DcMin);
    }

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
        foreach (var candidate in Host.GetMapBaseObjects(this, x, y, range))
        {
            if (candidate is null || candidate.IsDead || candidate.IsGhost || !Host.IsProperTarget(this, candidate))
                continue;

            SetTargetCreat(candidate);
            candidate.SendMessage(this, FireDragonMessages.MagStruck, 0, power, 0, 0, string.Empty);
            hit = true;
        }

        return hit;
    }

    public override bool AttackTarget()
    {
        try
        {
            if ((long)ObjFireDragonTickMath.TickDiff(HitTick, Host.GetTickCount()) > (long)NextHitTime + HitDelay)
            {
                HitTick = Host.GetTickCount();
                HitDelay = 0;

                if (AttackCoordinates.Contains('|'))
                {
                    var power = RollDragonDamage();
                    foreach (var coordinate in AttackCoordinates.Split('|'))
                    {
                        if (coordinate.Length == 0)
                            continue;
                        var (x, y) = RecoveredSlices.Wave9_082_FireDragonCoordinatePolicy.Parse(coordinate);
                        MagBigExplosion(power, x, y, 1);
                    }
                }

                // Source returns true when cooldown expires even if no coordinate was configured.
                return true;
            }

            return false;
        }
        catch
        {
            Host.LogException("{异常} TFireDragonGuard.AttackTarget");
            return false;
        }
    }

    public override void Run()
    {
        try
        {
            if (!IsGhost && !IsDead && StatusTime[FireDragonMessages.PoisonStone] == 0 &&
                (long)ObjFireDragonTickMath.TickDiff(WalkTick, Host.GetTickCount()) > (long)WalkSpeed + WalkDelay)
            {
                WalkTick = Host.GetTickCount();
                WalkDelay = 0;

                if (IsLight && Elapsed(Host.GetTickCount(), SearchEnemyTick) > LightDuration)
                {
                    SearchEnemyTick = Host.GetTickCount();
                    LightDuration = 2_500;
                    IsLight = false;
                }

                if (CanAttack && !IsLight && AttackCoordinates.Length > 0 && AttackTarget())
                    CanAttack = false;
            }

            Host.RunBase(this);
        }
        catch
        {
            Host.LogException("{异常} TFireDragonGuard.Run");
        }
    }

}
