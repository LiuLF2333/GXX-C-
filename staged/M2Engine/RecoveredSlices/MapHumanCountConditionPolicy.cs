namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Only the fields read by NpcConditionCmd.ConditionOfCheckMapHumanCount.</summary>
public sealed record MapHumanCountCondition(
    int RequiredCount,
    string? Comparison,
    bool CompleteFormat1,
    bool FirstParameterIsFixedVariable,
    string? RawMapToken,
    string? ResolvedMapName);

/// <summary>World queries and script diagnostics supplied by the M2Engine host.</summary>
public interface IMapHumanCountConditionHost
{
    object? FindMap(string mapName);
    int GetMapHumanCount(object environment);
    void ScriptConditionError(object? baseObject, MapHumanCountCondition condition);
}

/// <summary>Ports the ordered checks and comparison switch in ConditionOfCheckMapHumanCount.</summary>
public static class MapHumanCountConditionPolicy
{
    public static bool Evaluate(
        MapHumanCountCondition condition,
        object? baseObject,
        IMapHumanCountConditionHost host)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(host);

        int required = condition.RequiredCount;
        if (string.IsNullOrEmpty(condition.Comparison) || required < 0)
        {
            host.ScriptConditionError(baseObject, condition);
            return false;
        }

        object? environment = null;
        if (!condition.CompleteFormat1 && condition.FirstParameterIsFixedVariable)
            environment = host.FindMap(condition.RawMapToken ?? string.Empty);
        environment ??= host.FindMap(condition.ResolvedMapName ?? string.Empty);
        if (environment is null)
            return false;

        int actual = host.GetMapHumanCount(environment);
        return condition.Comparison![0] switch
        {
            '=' => actual == required,
            '>' => actual > required,
            '<' => actual < required,
            _ => actual >= required
        };
    }
}
