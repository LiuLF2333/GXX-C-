namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>One row from the online character list; the list key is distinct from the player object name.</summary>
public readonly record struct OnlineHumanGateEntry(string Account, string CharacterListKey, bool IsGhost);

/// <summary>
/// Explicit adapter for the two sources queried by Delphi TUserEngine.HumanIsLogined.
/// CheckHumanInSaveList must preserve the Delphi save-task comparison semantics.
/// The online-list read lock protects count and indexed reads as one operation.
/// </summary>
public interface IHumanLoginDecisionSource
{
    bool CheckHumanInSaveList(string account, string characterName);
    void LockOnlineHumansRead();
    int OnlineHumanCount { get; }
    OnlineHumanGateEntry GetOnlineHumanAt(int index);
    void UnlockOnlineHumansRead();
}

/// <summary>Discrete character login gate recovered from UsrEngn.pas.</summary>
public static class UserEngineCharacterGate
{
    /// <summary>
    /// Returns true if a matching human is queued for save, or if a matching
    /// non-ghost human is in the online list. Save-list lookup short-circuits
    /// before acquiring the online-list lock. Online account and list-key
    /// comparisons are ordinal case-insensitive, matching the source CompareText
    /// checks; the list key is compared, not a name read from the player object.
    /// </summary>
    public static bool HumanIsLogined(string account, string characterName, IHumanLoginDecisionSource source)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(characterName);
        ArgumentNullException.ThrowIfNull(source);

        if (source.CheckHumanInSaveList(account, characterName))
            return true;

        source.LockOnlineHumansRead();
        try
        {
            int count = source.OnlineHumanCount;
            for (int i = 0; i < count; i++)
            {
                OnlineHumanGateEntry entry = source.GetOnlineHumanAt(i);
                if (!string.Equals(entry.Account, account, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!string.Equals(entry.CharacterListKey, characterName, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!entry.IsGhost)
                    return true;
            }
            return false;
        }
        finally
        {
            source.UnlockOnlineHumansRead();
        }
    }
}
