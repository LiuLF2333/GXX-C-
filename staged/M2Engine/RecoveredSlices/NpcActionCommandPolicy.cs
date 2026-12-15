using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>The fields consumed by the Delphi ActionOfGameGold handler.</summary>
public sealed record GameGoldActionArguments(string Param1, string Param2, string CommandLine);

/// <summary>Runtime operations invoked by ActionOfGameGold.</summary>
public interface IGameGoldActionRuntime
{
    uint CurrentGameGold { get; }
    string NpcName { get; }
    string NpcLastLabel { get; }
    string GameGoldName { get; }
    bool LogGameGoldChanges { get; }

    void ScriptActionError();
    void SetGameGold(uint value);
    void GameGoldChanged();
    void AddGameGoldChangeLog(string currencyName, string npcName, uint newValue, uint oldValue, string commandDescription);
}

/// <summary>
/// Behavior slice ported from NpcActionCmd.pas: ActionOfGameGold. Delphi's Int64 parser
/// defaults malformed text to zero, and the unsigned upper clamp occurs before negative validation.
/// </summary>
public static class NpcActionCommandPolicy
{
    public const uint MaxGameGold = uint.MaxValue;

    public static void ExecuteGameGold(GameGoldActionArguments arguments, IGameGoldActionRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(runtime);

        uint oldValue = runtime.CurrentGameGold;
        long requestedValue = ParseDelphiInt64OrDefault(arguments.Param2, 0);
        if (requestedValue > MaxGameGold)
            requestedValue = MaxGameGold;

        if (arguments.Param1.Length == 0 || requestedValue < 0)
        {
            runtime.ScriptActionError();
            return;
        }

        uint newValue = oldValue;
        switch (arguments.Param1[0])
        {
            case '=':
                if (requestedValue >= 0)
                    newValue = (uint)requestedValue;
                break;
            case '-':
                newValue = requestedValue >= oldValue ? 0 : (uint)(oldValue - requestedValue);
                break;
            case '+':
                long sum = oldValue + requestedValue;
                if (sum < 0) sum = 0;
                if (sum > MaxGameGold) sum = MaxGameGold;
                newValue = (uint)sum;
                break;
        }

        if (oldValue == newValue)
            return;

        runtime.SetGameGold(newValue);
        runtime.GameGoldChanged();
        if (runtime.LogGameGoldChanges)
        {
            string description = string.Format(
                CultureInfo.CurrentCulture,
                "[{0}]{1}",
                runtime.NpcLastLabel,
                arguments.CommandLine);
            runtime.AddGameGoldChangeLog(runtime.GameGoldName, runtime.NpcName, newValue, oldValue, description);
        }
    }

    private static long ParseDelphiInt64OrDefault(string? value, long fallback)
    {
        return long.TryParse(value, NumberStyles.Integer, CultureInfo.CurrentCulture, out long parsed)
            ? parsed
            : fallback;
    }
}
