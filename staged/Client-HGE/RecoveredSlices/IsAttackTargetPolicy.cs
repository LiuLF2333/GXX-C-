namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Client actor fields read by TfrmMain.IsAttackTarget.</summary>
public sealed record AttackTargetActor(bool IsDead, bool IsGhost, int Race, string UserName);

/// <summary>
/// Ports the deterministic candidate filter from Client-HGE/ClMain.pas.
/// Locale-sensitive Delphi CompareText is supplied by the caller.
/// </summary>
public static class IsAttackTargetPolicy
{
    public const int MerchantRace = 50;
    public const int ExcludedRace = 50;

    public static bool IsTarget(
        AttackTargetActor actor,
        AttackTargetActor? hero,
        string playerUserName,
        Func<string, string, bool> compareText)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(playerUserName);
        ArgumentNullException.ThrowIfNull(compareText);

        if (actor.IsDead || actor.IsGhost)
            return false;

        if (actor.Race == MerchantRace || ReferenceEquals(actor, hero) || actor.Race == ExcludedRace)
            return false;

        if (!actor.UserName.Contains('('))
            return true;

        ExtractFirstParenthesizedValue(actor.UserName, out string captured);
        if (compareText(captured, playerUserName))
            return false;

        if (hero is not null && compareText(captured, hero.UserName))
            return false;

        return true;
    }

    /// <summary>Matches HUtil32.ArrestStringEx's first-pair extraction and output remainder.</summary>
    public static string ExtractFirstParenthesizedValue(string source, out string captured)
    {
        ArgumentNullException.ThrowIfNull(source);
        captured = string.Empty;
        if (source.Length == 0)
            return string.Empty;

        int open = source.IndexOf('(');
        if (open < 0)
            return source;
        int close = source.IndexOf(')', open + 1);
        if (close < 0)
            return source;

        captured = source[(open + 1)..close];
        return source[(close + 1)..];
    }
}
