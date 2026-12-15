namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Map-name and count fields read by NpcConditionCmd.ConditionOfCheckMonMapCount.</summary>
public sealed record CheckMonMapCountArguments(
    bool CompleteFormat1,
    bool FirstParameterIsFixedVariable,
    string RawMapToken,
    string ResolvedMapName,
    int RequiredCount,
    bool ExcludeBoundMonsters);

/// <summary>The subset of a world object used by the source monster filtering predicate.</summary>
public sealed record CheckMonMapObject(int RaceServer, bool HasMaster);

/// <summary>Minimal world-query/error boundary needed by the Delphi condition handler.</summary>
public interface ICheckMonMapCountHost
{
    object? FindMap(string mapName);
    IReadOnlyList<CheckMonMapObject> GetMapMonsters(object environment);
    void ScriptConditionError(object? baseObject, CheckMonMapCountArguments arguments);
}

/// <summary>
/// Behavior slice for M2Engine/NpcConditionCmd.pas: ConditionOfCheckMonMapCount.
/// The map lookup happens before the base-object null check; a fixed variable's raw
/// token is tried first only outside complete format 1, then the parsed map name is used.
/// </summary>
public static class NpcCommandRule68
{
    public const int RacePeaceNpc = 15;
    public const int RaceNpc = 10;
    public const int RaceAnimal = 50;
    public const int RaceArcherGuard = 112;

    public static bool CheckMonMapCount(
        CheckMonMapCountArguments arguments,
        object? baseObject,
        int baseObjectRace,
        ICheckMonMapCountHost host)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(host);

        object? environment = null;
        if (!arguments.CompleteFormat1 && arguments.FirstParameterIsFixedVariable)
            environment = host.FindMap(arguments.RawMapToken);
        if (environment is null)
            environment = host.FindMap(arguments.ResolvedMapName);

        int requiredCount = arguments.RequiredCount;
        bool excludeBoundMonsters = arguments.ExcludeBoundMonsters;

        // Source does this after map lookup but before reporting a map/count error.
        if (baseObject is null)
            return false;

        if (environment is null || requiredCount < 0)
        {
            host.ScriptConditionError(baseObject, arguments);
            return false;
        }

        IReadOnlyList<CheckMonMapObject> monsters = host.GetMapMonsters(environment);
        int matchingCount = 0;
        for (int i = monsters.Count - 1; i >= 0; i--)
        {
            CheckMonMapObject monster = monsters[i];
            if (monster.RaceServer < RaceAnimal ||
                monster.RaceServer == RaceArcherGuard ||
                monster.HasMaster ||
                monster.RaceServer == RaceNpc ||
                baseObjectRace == RacePeaceNpc)
            {
                continue;
            }

            // The Delphi source repeats the HasMaster test here, after already filtering
            // every mastered object above. Preserve its effective behavior and flag read.
            if (excludeBoundMonsters && monster.HasMaster)
                continue;

            matchingCount++;
        }

        return matchingCount >= requiredCount;
    }
}
