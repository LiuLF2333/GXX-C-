// C# migration of DBServer/RoleDB.pas.
// The Delphi unit is a synchronization/dispatch layer; concrete SQL engines and
// the packed Grobal2 records are separate units and must be integrated by the host.
using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.DBServer;

public enum TSearchMatchType { smtComplete, smtFuzzy }
public enum TDBChangeGoldType { cgtGold, cgtGameGold, cgtGamePoint, cgtGameDiamond, cgtGameGird, cgtCustomMoney }

/// <summary>
/// Adapter for Grobal2.THumData. Packed fields other than sex/job are carried by
/// Payload until the Grobal2 record port is integrated; this class is not a wire layout.
/// </summary>
public sealed class THumData
{
    public byte btSex;
    public byte btJob;
    public byte[] Payload { get; set; } = Array.Empty<byte>();
    public THumData Clone() => new() { btSex = btSex, btJob = btJob, Payload = (byte[])Payload.Clone() };
}

/// <summary>Adapter for Grobal2.THeroData; Payload is supplied by the record-layer port.</summary>
public sealed class THeroData
{
    public byte[] Payload { get; set; } = Array.Empty<byte>();
    public THeroData Clone() => new() { Payload = (byte[])Payload.Clone() };
}

public sealed class TQueryHumanData
{
    public string HumanName { get; set; } = "";
    public bool IsSelect { get; set; }
    public int Sex { get; set; }
    public int Job { get; set; }
    public int Hair { get; set; }
    public uint Level { get; set; }
    public TQueryHumanData Clone() => (TQueryHumanData)MemberwiseClone();
}

public sealed class TSerarchRoleData
{
    public string Account { get; set; } = "";
    public string RoleName { get; set; } = "";
    public int IsDelete { get; set; }
    public bool IsHero { get; set; }
    public int Sex { get; set; }
    public int Job { get; set; }
    public uint Level { get; set; }
    public TSerarchRoleData Clone() => (TSerarchRoleData)MemberwiseClone();
}

public sealed class TRoleRankData
{
    public int RankIndex { get; set; }
    public string HumanName { get; set; } = "";
    public string HeroName { get; set; } = "";
    // Delphi's variant record overlays these two 32-bit values.
    public uint Level { get; set; }
    public uint MasterCount { get => Level; set => Level = value; }
    public TRoleRankData Clone() => (TRoleRankData)MemberwiseClone();
}

/// <summary>List semantics match the Delphi pointer lists: Add stores a copy, invalid indexes return null.</summary>
public abstract class TCopyList<T> where T : class
{
    private readonly List<T> items = new();
    protected abstract T Copy(T value);
    public int Count => items.Count;
    public T? this[int index] => (uint)index < (uint)items.Count ? items[index] : null;
    public T Add(T value) { ArgumentNullException.ThrowIfNull(value); T copy = Copy(value); items.Add(copy); return copy; }
    public void Clear() => items.Clear();
    public void SetCapacity(int value) { if (value < 0) throw new ArgumentOutOfRangeException(nameof(value)); if (items.Capacity != value) items.Capacity = value; }
}
public sealed class THumanList : TCopyList<THumData> { protected override THumData Copy(THumData value) => value.Clone(); }
public sealed class TQueryHumanList : TCopyList<TQueryHumanData> { protected override TQueryHumanData Copy(TQueryHumanData value) => value.Clone(); }
public sealed class TSerarchRoleList : TCopyList<TSerarchRoleData> { protected override TSerarchRoleData Copy(TSerarchRoleData value) => value.Clone(); }
public sealed class TRoleRankList : TCopyList<TRoleRankData> { protected override TRoleRankData Copy(TRoleRankData value) => value.Clone(); }

public static class RoleDbDiagnostics
{
    /// <summary>Bind this to DBShare.MainOutMessage when integrating DBShare.cs.</summary>
    public static Action<string> MainOutMessage { get; set; } = message => System.Diagnostics.Trace.WriteLine(message);
    internal static void Report(Exception error) => MainOutMessage(error.Message);
}

public abstract class THumanDB
{
    protected THumanDB(TRoleDB owner) => Owner = owner ?? throw new ArgumentNullException(nameof(owner));
    public TRoleDB Owner { get; }
    protected abstract void DoInit(); protected abstract void DoFinal();
    protected abstract int DoGetID(string humanName);
    protected abstract bool DoCheckHumanExists(string account, string humanName);
    protected abstract int DoGetHumanCount(string account);
    protected abstract string DoGetOtherHumanName(string account, string humanName);
    protected abstract bool DoGetHumanHeroName(string account, string humanName, ref string heroName, ref string deputyHeroName);
    protected abstract bool DoGetBaseInfo(string humanName, ref int sex, ref int job, ref int level, ref int lastLogin);
    protected abstract int DoQueryHumans(string account, TQueryHumanList list);
    protected abstract int DoQueryDeleteHumans(string account, TQueryHumanList list);
    protected abstract int DoSearchByAccount(string account, TSearchMatchType matchType, TSerarchRoleList list);
    protected abstract int DoSearchByName(string humanName, TSearchMatchType matchType, TSerarchRoleList list);
    protected abstract int DoSearchByLevel(int limitCount, int minLevel, TSerarchRoleList list);
    protected abstract int DoGetMobileNumbers(bool onlyBindMobile, IList<string> mobileNumbers);
    protected abstract bool DoSelect(string account, string humanName);
    protected abstract bool DoGet(string account, string humanName, ref THumData humanData, ref int humanId);
    protected abstract bool DoAdd(string account, string humanName, bool isSelect, byte sex, byte job, byte hair);
    protected abstract bool DoDelete(string account, string humanName);
    protected abstract bool DoDeleteRestore(string account, string humanName);
    protected abstract bool DoSetEnabled(string account, string humanName, int enabled);
    protected abstract bool DoErase(string account, string humanName);
    protected abstract bool DoRecordLoginTime(string account, string humanName);
    protected abstract bool DoSave(int humanId, THumData humanData);
    protected abstract bool DoRename(string account, string humanName, int humanId, string newName);
    protected abstract bool DoChangedGold(string humanName, TDBChangeGoldType changeType, int changedValue, ref uint resultValue);
    protected abstract bool DoChangedCustomMoney(int humanId, string customMoneyName, int changedValue, ref uint resultValue);
    protected abstract void DoGetRankData(uint minLevel, uint maxLevel, uint topCount, TRoleRankList human, TRoleRankList warrior, TRoleRankList wizard, TRoleRankList taoist, TRoleRankList master);
    protected abstract bool DoBuyPlayer(string sellAccount, string sellHumanName, string buyAccount, string buyHumanName);

    internal void Initialize() => DoInit();
    internal void FinalizeBackend() => DoFinal();
    private T Guard<T>(T fallback, Func<T> operation)
    {
        lock (Owner.SyncRoot)
        {
            try { return operation(); }
            catch (Exception error) { RoleDbDiagnostics.Report(error); return fallback; }
        }
    }
    private void Guard(Action operation)
    {
        lock (Owner.SyncRoot) { try { operation(); } catch (Exception error) { RoleDbDiagnostics.Report(error); } }
    }
    // The Delphi Init/Fainal methods call their backend directly; unlike the
    // other database wrappers, they do not catch or log backend exceptions.
    public void Init() => DoInit();
    public void Fainal() => DoFinal();
    public int GetID(string humanName) => Guard(-1, () => DoGetID(humanName));
    public bool CheckHumanExists(string account, string humanName) => Guard(false, () => DoCheckHumanExists(account, humanName));
    public int GetHumanCount(string account) => Guard(0, () => DoGetHumanCount(account));
    public string GetOtherHumanName(string account, string humanName) => Guard("", () => DoGetOtherHumanName(account, humanName));
    public bool GetHumanHeroName(string account, string humanName, ref string heroName, ref string deputyHeroName) { lock (Owner.SyncRoot) { try { return DoGetHumanHeroName(account, humanName, ref heroName, ref deputyHeroName); } catch (Exception error) { RoleDbDiagnostics.Report(error); return false; } } }
    public bool GetBaseInfo(string humanName, ref int sex, ref int job, ref int level, ref int lastLogin) { lock (Owner.SyncRoot) { try { return DoGetBaseInfo(humanName, ref sex, ref job, ref level, ref lastLogin); } catch (Exception error) { RoleDbDiagnostics.Report(error); return false; } } }
    public int QueryHumans(string account, TQueryHumanList list) => Guard(0, () => DoQueryHumans(account, list));
    public int QueryDeleteHumans(string account, TQueryHumanList list) => Guard(0, () => DoQueryDeleteHumans(account, list));
    public int SearchByAccount(string account, TSearchMatchType type, TSerarchRoleList list) => Guard(0, () => DoSearchByAccount(account, type, list));
    public int SearchByName(string name, TSearchMatchType type, TSerarchRoleList list) => Guard(0, () => DoSearchByName(name, type, list));
    public int SearchByLevel(int limitCount, int minLevel, TSerarchRoleList list) => Guard(0, () => DoSearchByLevel(limitCount, minLevel, list));
    public int GetMobileNumbers(bool onlyBindMobile, IList<string> mobileNumbers) => Guard(0, () => DoGetMobileNumbers(onlyBindMobile, mobileNumbers));
    public bool Select(string account, string humanName) => Guard(false, () => DoSelect(account, humanName));
    public bool Get(string account, string humanName, ref THumData humanData, ref int humanId) { lock (Owner.SyncRoot) { try { bool ok = DoGet(account, humanName, ref humanData, ref humanId); if (ok) { if (humanData.btSex > 1) humanData.btSex = 0; if (humanData.btJob > 2) humanData.btJob = 0; } return ok; } catch (Exception error) { RoleDbDiagnostics.Report(error); return false; } } }
    public bool Add(string account, string humanName, bool isSelect, byte sex, byte job, byte hair) => Guard(false, () => DoAdd(account, humanName, isSelect, sex > 1 ? (byte)0 : sex, job > 2 ? (byte)0 : job, hair));
    public bool Delete(string account, string humanName) => Guard(false, () => DoDelete(account, humanName));
    public bool DeleteRestore(string account, string humanName) => Guard(false, () => DoDeleteRestore(account, humanName));
    public bool SetEnabled(string account, string humanName, int enabled) => Guard(false, () => DoSetEnabled(account, humanName, enabled));
    public bool Erase(string account, string humanName) => Guard(false, () => DoErase(account, humanName));
    public bool RecordLoginTime(string account, string humanName) => Guard(false, () => DoRecordLoginTime(account, humanName));
    public bool Save(int humanId, THumData humanData) => Guard(false, () => { if (humanData.btSex > 1) humanData.btSex = 0; if (humanData.btJob > 2) humanData.btJob = 0; return DoSave(humanId, humanData); });
    public bool Rename(string account, string humanName, int humanId, string newName) => Guard(false, () => DoRename(account, humanName, humanId, newName));
    public bool ChangedGold(string humanName, TDBChangeGoldType type, int changedValue, string customMoneyName, ref uint resultValue) { lock (Owner.SyncRoot) { try { if (type == TDBChangeGoldType.cgtCustomMoney) { _ = DoChangedCustomMoney(DoGetID(humanName), customMoneyName, changedValue, ref resultValue); return false; } return DoChangedGold(humanName, type, changedValue, ref resultValue); } catch (Exception error) { RoleDbDiagnostics.Report(error); return false; } } }
    public void GetRankData(uint minLevel, uint maxLevel, uint topCount, TRoleRankList human, TRoleRankList warrior, TRoleRankList wizard, TRoleRankList taoist, TRoleRankList master) => Guard(() => DoGetRankData(minLevel, maxLevel, topCount, human, warrior, wizard, taoist, master));
    public bool BuyPlayer(string sellAccount, string sellHumanName, string buyAccount, string buyHumanName) => Guard(false, () => DoBuyPlayer(sellAccount, sellHumanName, buyAccount, buyHumanName));
}

public abstract class THeroDB
{
    protected THeroDB(TRoleDB owner) => Owner = owner ?? throw new ArgumentNullException(nameof(owner));
    public TRoleDB Owner { get; }
    protected abstract void DoInit(); protected abstract void DoFinal();
    protected abstract int DoGetID(string heroName);
    protected abstract bool DoGetHumanInfo(string heroName, ref int humanId, ref string humanName);
    protected abstract int DoSearchByAccount(string account, TSearchMatchType type, TSerarchRoleList list);
    protected abstract int DoSearchByName(string heroName, TSearchMatchType type, TSerarchRoleList list);
    protected abstract bool DoGet(string heroName, ref THeroData heroData, ref int heroId);
    protected abstract bool DoAdd(string account, string humanName, int humanId, string heroName, byte sex, byte job, byte hair, bool isDeputyHero);
    protected abstract bool DoErase(string heroName);
    protected abstract bool DoSave(int heroId, THeroData heroData);
    protected abstract bool DoRename(int heroId, string heroName, string newName);
    protected abstract bool DoAssess(int heroId, string heroName, string deputyHeroName);
    protected abstract void DoGetRankData(uint minLevel, uint maxLevel, uint topCount, TRoleRankList hero, TRoleRankList warrior, TRoleRankList wizard, TRoleRankList taoist);
    internal void Initialize() => DoInit(); internal void FinalizeBackend() => DoFinal();
    private T Guard<T>(T fallback, Func<T> operation) { lock (Owner.SyncRoot) { try { return operation(); } catch (Exception error) { RoleDbDiagnostics.Report(error); return fallback; } } }
    private void Guard(Action operation) { lock (Owner.SyncRoot) { try { operation(); } catch (Exception error) { RoleDbDiagnostics.Report(error); } } }
    // Keep lifecycle exceptions visible, matching THeroDB.Init/Fainal in Delphi.
    public void Init() => DoInit(); public void Fainal() => DoFinal();
    public int GetID(string name) => Guard(-1, () => DoGetID(name));
    public int SearchByAccount(string account, TSearchMatchType type, TSerarchRoleList list) => Guard(0, () => DoSearchByAccount(account, type, list));
    public int SearchByName(string name, TSearchMatchType type, TSerarchRoleList list) => Guard(0, () => DoSearchByName(name, type, list));
    public bool Get(string name, ref THeroData data, ref int id) { lock (Owner.SyncRoot) { try { return DoGet(name, ref data, ref id); } catch (Exception error) { RoleDbDiagnostics.Report(error); return false; } } }
    public bool Add(string account, string humanName, int humanId, string heroName, byte sex, byte job, byte hair, bool deputy) => Guard(false, () => DoAdd(account, humanName, humanId, heroName, sex, job, hair, deputy));
    // Delphi's interface comments out hero delete/restore and exposes Erase only;
    // keep those unavailable instead of mapping them to a different operation.
    public bool Erase(string heroName) => Guard(false, () => DoErase(heroName));
    public bool Save(int id, THeroData data) => Guard(false, () => DoSave(id, data));
    public bool Rename(int id, string name, string newName) => Guard(false, () => DoRename(id, name, newName));
    public bool Assess(int id, string name, string deputyName) => Guard(false, () => DoAssess(id, name, deputyName));
    public void GetRankData(uint minLevel, uint maxLevel, uint topCount, TRoleRankList hero, TRoleRankList warrior, TRoleRankList wizard, TRoleRankList taoist) => Guard(() => DoGetRankData(minLevel, maxLevel, topCount, hero, warrior, wizard, taoist));
}

/// <summary>Coordinates DB backends under the same re-entrant monitor as the Delphi critical section.</summary>
public abstract class TRoleDB : IDisposable
{
    private bool disposed;
    protected TRoleDB()
    {
        HumanDB = CreateHumanDB(this) ?? throw new InvalidOperationException("CreateHumanDB returned null.");
        HeroDB = CreateHeroDB(this) ?? throw new InvalidOperationException("CreateHeroDB returned null.");
    }
    internal object SyncRoot { get; } = new();
    public THumanDB HumanDB { get; }
    public THeroDB HeroDB { get; }
    protected abstract THumanDB CreateHumanDB(TRoleDB owner);
    protected abstract THeroDB CreateHeroDB(TRoleDB owner);
    protected virtual void DoInit() { HumanDB.Initialize(); HeroDB.Initialize(); }
    protected virtual void DoFainal() { HumanDB.FinalizeBackend(); HeroDB.FinalizeBackend(); }
    public void Init() => DoInit();
    public void Fainal() => DoFainal();
    public void Lock() => System.Threading.Monitor.Enter(SyncRoot);
    public void UnLock() => System.Threading.Monitor.Exit(SyncRoot);
    public virtual void Run() { }
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        try { DoFainal(); } finally { GC.SuppressFinalize(this); }
    }
}
