using System;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Explicit state consumed by the first-pass TMonster targeting and duplicate-tile
/// behavior port. It intentionally does not pretend to model the full TAnimalObject:
/// status arrays, map identity and host-owned runtime state stay outside this class.
/// </summary>
public sealed class MonsterTargetState
{
    private MonsterTargetState? _master;

    public MonsterTargetState? Target { get; set; }

    /// <summary>
    /// Direct m_Master storage. Delphi's public Master property resolves the root of
    /// this chain through GetMaster, while several TMonster checks inspect m_Master.
    /// </summary>
    public MonsterTargetState? DirectMaster
    {
        get => _master;
        set => _master = value;
    }

    /// <summary>Delphi TBaseObject.Master: follows m_Master links to the root owner.</summary>
    public MonsterTargetState? Master
    {
        get
        {
            MonsterTargetState? root = _master;
            while (root?._master is not null)
                root = root._master;
            return root;
        }
        set => _master = value;
    }

    public byte RaceServer { get; set; } = ObjMonRules.MonsterRaceServer;
    public int Appearance { get; set; }
    public string MapName { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int TargetX { get; set; } = -1;
    public int TargetY { get; set; } = -1;
    public bool Dead { get; set; }
    public bool Ghost { get; set; }
    public bool InSafeZone { get; set; }
    public bool DuplicateTileMode { get; set; }
    public uint ThinkTick { get; set; }
    public uint HitTick { get; set; }
    public uint TargetFocusTick { get; set; }
    public int NextHitTime { get; set; } = ObjMonRules.DefaultNextHitTime;
    public int HitDelay { get; set; }
    public int SlaveAttackHumanPowerRate { get; set; } = ObjMonRules.DefaultSlaveAttackHumanPowerRate;
}

/// <summary>
/// Runtime effects required by the TMonster rules. Map mutation, attack, poison and
/// random choices stay in the server host so a caller cannot mistake this rules slice
/// for a complete monster implementation.
/// </summary>
public interface IMonsterTargetRuntime
{
    uint TickCount { get; }
    int PlayerRaceServer { get; }
    /// <summary>Retained host hook; TMonster.AttackTarget uses fixed POISON_STONE = 5.</summary>
    int StonePoisonType { get; }
    bool IsProperTarget(MonsterTargetState monster, MonsterTargetState? target);
    bool AreOnSameMap(MonsterTargetState first, MonsterTargetState second);
    int GetObjectCountAt(MonsterTargetState monster, int x, int y);
    int GetNpcObjectCountAt(MonsterTargetState monster, int x, int y);
    int NextRandom(int exclusiveUpperBound);
    bool WalkTo(MonsterTargetState monster, int direction, bool allowOccupied);
    bool TryGetAttackDirection(MonsterTargetState monster, MonsterTargetState target, out byte direction);
    /// <summary>
    /// Clears TBaseObject.m_TargetCret. The rules layer applies the additional
    /// TAnimalObject.DelTargetCreat coordinate reset after this call.
    /// </summary>
    void ClearTarget(MonsterTargetState monster);
    void SetTargetPosition(MonsterTargetState monster, int x, int y);
    void Attack(MonsterTargetState monster, MonsterTargetState target, byte direction);
    void BreakHolySeizeMode(MonsterTargetState monster);
    void ApplyPoison(MonsterTargetState target, int poisonType, int seconds, int power);
}

/// <summary>
/// Behavioral slice of M2Engine/ObjMon.pas. The source unit contains over 9,500 lines
/// of subclass-specific combat and run loops; only TMonster.Think and the shared
/// TMonster.AttackTarget rule are covered here. Subclass magic, full Run movement, spawning,
/// damage calculation, serialization, and the full TAnimalObject hierarchy remain
/// outside this port.
/// </summary>
public static class ObjMonRules
{
    public const int ThinkIntervalMilliseconds = 3_000;
    public const byte MonsterRaceServer = 80;
    public const int DefaultNextHitTime = 2_000;
    public const int DefaultSlaveAttackHumanPowerRate = 100;
    public const int PoisonStoneAppearance = 622;
    public const int StonePoisonType = 5;

    /// <summary>Delphi Cardinal subtraction wraps, including across tick rollover.</summary>
    public static uint Elapsed(uint then, uint now) => unchecked(now - then);

    /// <summary>
    /// Ports M2Share.tick_diff, used by TMonster.AttackTarget. Its wrap branch is
    /// High(Cardinal) - start + end, which is one less than ordinary unsigned subtraction.
    /// TMonster.Think uses direct Cardinal subtraction and continues to use Elapsed.
    /// </summary>
    public static uint TickDiff(uint then, uint now) =>
        unchecked(now >= then ? now - then : uint.MaxValue - then + now);

    /// <summary>
    /// Delphi widens tick_diff's Cardinal and the Integer sum m_nNextHitTime +
    /// m_nHitDelay to a signed 64-bit comparison. M2Server.cfg disables overflow
    /// checking (-$Q-), so the 32-bit sum wraps before it is sign-extended. In
    /// particular, the negative initial HitDelay intentionally bypasses cooldown.
    /// </summary>
    public static bool HasAttackCooldownElapsed(
        uint hitTick, uint now, int nextHitTime, int hitDelay)
    {
        uint elapsed = TickDiff(hitTick, now);
        int threshold = unchecked(nextHitTime + hitDelay);
        return (long)elapsed > threshold;
    }

    private static void DeleteTarget(MonsterTargetState monster, IMonsterTargetRuntime runtime)
    {
        runtime.ClearTarget(monster);
        monster.TargetX = -1;
        monster.TargetY = -1;
    }

    /// <summary>
    /// Port of TMonster.Think: periodically detect stacked actors/NPCs, drop an invalid
    /// target, and attempt one random walk direction while duplicate-tile mode is set.
    /// </summary>
    public static bool Think(MonsterTargetState monster, IMonsterTargetRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(monster);
        ArgumentNullException.ThrowIfNull(runtime);

        if (Elapsed(monster.ThinkTick, runtime.TickCount) > ThinkIntervalMilliseconds)
        {
            monster.ThinkTick = runtime.TickCount;
            bool masterAbsentOrNotPlayer = monster.DirectMaster is null || !monster.InSafeZone ||
                monster.Master?.RaceServer != runtime.PlayerRaceServer;

            if (masterAbsentOrNotPlayer)
            {
                if (runtime.GetObjectCountAt(monster, monster.X, monster.Y) >= 2)
                    monster.DuplicateTileMode = true;
            }
            else if (runtime.GetNpcObjectCountAt(monster, monster.X, monster.Y) >= 1)
            {
                monster.DuplicateTileMode = true;
            }

            if (!runtime.IsProperTarget(monster, monster.Target))
                DeleteTarget(monster, runtime);
        }

        if (!monster.DuplicateTileMode)
            return false;

        int oldX = monster.X;
        int oldY = monster.Y;
        runtime.WalkTo(monster, runtime.NextRandom(8), allowOccupied: false);
        if (oldX == monster.X && oldY == monster.Y)
            return false;

        monster.DuplicateTileMode = false;
        return true;
    }

    /// <summary>
    /// Port of shared TMonster.AttackTarget. The cooldown comparison is strict (&gt;),
    /// and a valid adjacent target returns true even when the cooldown has not expired.
    /// </summary>
    public static bool AttackTarget(MonsterTargetState monster, IMonsterTargetRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(monster);
        ArgumentNullException.ThrowIfNull(runtime);

        MonsterTargetState? target = monster.Target;
        if (target is null || target.Dead || target.Ghost)
            return false;

        if (monster.SlaveAttackHumanPowerRate == 0 && monster.Master is not null &&
            target.RaceServer == runtime.PlayerRaceServer)
        {
            DeleteTarget(monster, runtime);
            return false;
        }

        if (runtime.TryGetAttackDirection(monster, target, out byte direction))
        {
            if (HasAttackCooldownElapsed(
                    monster.HitTick, runtime.TickCount, monster.NextHitTime, monster.HitDelay))
            {
                monster.HitTick = runtime.TickCount;
                monster.HitDelay = 0;
                monster.TargetFocusTick = runtime.TickCount;
                runtime.Attack(monster, target, direction);
                runtime.BreakHolySeizeMode(monster);

                if (monster.Appearance == PoisonStoneAppearance && runtime.NextRandom(10) == 0)
                    runtime.ApplyPoison(target, StonePoisonType, runtime.NextRandom(3) + 2, 0);
            }

            return true;
        }

        if (runtime.AreOnSameMap(target, monster))
            runtime.SetTargetPosition(monster, target.X, target.Y);
        else
            DeleteTarget(monster, runtime);
        return false;
    }
}
