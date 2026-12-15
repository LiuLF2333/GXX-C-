namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Observable constructor fields initialized directly by TMonster.Create.</summary>
public sealed class MonsterInitializationState
{
    public bool DuplicateTileMode { get; set; } = true;
    public bool Unknown554 { get; set; } = true;
    public uint ThinkTick { get; set; }
    public int ViewRange { get; set; }
    public int RunTime { get; set; }
    public int SearchTime { get; set; }
    public uint SearchTick { get; set; }
    public byte RaceServer { get; set; }
}

/// <summary>Required inherited-engine and Delphi runtime services for TMonster.Create.</summary>
public interface IMonsterInitializationHost
{
    void InitializeAnimalObject();
    uint MyGetTickCount();
    int Random(int exclusiveUpperBound);
}

/// <summary>
/// Ports the explicit assignments in ObjMon.pas TMonster.Create, preserving the
/// inherited call and two tick reads around its random search-delay initialization.
/// </summary>
public static class MonsterInitializationPolicy
{
    public static void Initialize(MonsterInitializationState state, IMonsterInitializationHost host)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(host);

        host.InitializeAnimalObject();
        state.DuplicateTileMode = false;
        state.Unknown554 = false;
        state.ThinkTick = host.MyGetTickCount();
        state.ViewRange = 5;
        state.RunTime = 250;
        state.SearchTime = unchecked(3_000 + host.Random(2_000));
        state.SearchTick = host.MyGetTickCount();
        state.RaceServer = 80;
    }
}
