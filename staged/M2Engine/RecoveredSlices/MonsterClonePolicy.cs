namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Individual source fields copied by TMonster.MakeClone, in Delphi execution order.</summary>
public enum MonsterCloneField
{
    Master,
    MasterRoyaltyStartTick,
    MasterRoyaltyTime,
    SlaveMakeLevel,
    SlaveExpLevel,
    ChangeAbilityEnabled,
    ChangeAbility,
    BabyType,
    WorldAbility,
    StatusTimeArray,
    TargetCreature,
    TargetFocusTick,
    LastHitter,
    LastHitterTick,
    Direction
}

/// <summary>
/// Adapters to the live monster engine. CopyField is called once per source assignment so
/// hosts can preserve the legacy field order and expose partial mutation if a later call fails.
/// </summary>
public interface IMonsterCloneHost
{
    object? RegenMonsterByName(string mapName, int x, int y, string monsterName);
    void CopyField(object oldMonster, object clone, MonsterCloneField field);
    void CopyBabyAttributePlusValues(object oldMonster, object clone);
    void RecalculateAbilities(object clone);
    void RefreshNameColor(object clone);
    object? GetMaster(object oldMonster);
    void AddSlave(object master, object clone);
}

/// <summary>
/// Source-backed port of TMonster.MakeClone. The engine's creation, state layout, derived
/// ability calculations and owner list remain host services; this method owns their exact order.
/// </summary>
public static class MonsterClonePolicy
{
    public static object? MakeClone(
        IMonsterCloneHost host,
        string mapName,
        int currentX,
        int currentY,
        string monsterName,
        object? oldMonster)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(mapName);
        ArgumentNullException.ThrowIfNull(monsterName);

        // Delphi asks the engine to regenerate first. If no matching monster is available,
        // it returns nil without reading any field from OldMon (which may itself be nil).
        object? clone = host.RegenMonsterByName(mapName, currentX, currentY, monsterName);
        if (clone is null) return null;

        // Do not pre-read or snapshot OldMon: the source performs each assignment sequentially.
        // If OldMon is nil, the first host field access fails after regeneration, as in Delphi.
        host.CopyField(oldMonster!, clone, MonsterCloneField.Master);
        host.CopyField(oldMonster!, clone, MonsterCloneField.MasterRoyaltyStartTick);
        host.CopyField(oldMonster!, clone, MonsterCloneField.MasterRoyaltyTime);
        host.CopyField(oldMonster!, clone, MonsterCloneField.SlaveMakeLevel);
        host.CopyField(oldMonster!, clone, MonsterCloneField.SlaveExpLevel);
        host.CopyField(oldMonster!, clone, MonsterCloneField.ChangeAbilityEnabled);
        host.CopyField(oldMonster!, clone, MonsterCloneField.ChangeAbility);
        host.CopyField(oldMonster!, clone, MonsterCloneField.BabyType);
        host.CopyBabyAttributePlusValues(oldMonster!, clone);
        host.RecalculateAbilities(clone);
        host.RefreshNameColor(clone);

        // Delphi reads m_Master again here rather than using a cached value.
        object? master = host.GetMaster(oldMonster!);
        if (master is not null) host.AddSlave(master, clone);

        host.CopyField(oldMonster!, clone, MonsterCloneField.WorldAbility);
        host.CopyField(oldMonster!, clone, MonsterCloneField.StatusTimeArray);
        host.CopyField(oldMonster!, clone, MonsterCloneField.TargetCreature);
        host.CopyField(oldMonster!, clone, MonsterCloneField.TargetFocusTick);
        host.CopyField(oldMonster!, clone, MonsterCloneField.LastHitter);
        host.CopyField(oldMonster!, clone, MonsterCloneField.LastHitterTick);
        host.CopyField(oldMonster!, clone, MonsterCloneField.Direction);
        return clone;
    }
}
