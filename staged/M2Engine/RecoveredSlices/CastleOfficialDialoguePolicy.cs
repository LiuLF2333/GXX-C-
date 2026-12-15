using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public interface ICastleOfficialDialoguePlayer
{
    /// <summary>Runs TMerchant/TNormNpc variable resolution before castle-specific tokens.</summary>
    bool TryGetInheritedVariable(string variable, ref string message, ref bool breakParse, int position);
}

public interface ICastleOfficialMainDoor
{
    bool IsDead { get; }
    bool IsOpen { get; }
}

/// <summary>Castle and configuration state used by TCastleOfficial.GetVariableText.</summary>
public interface ICastleOfficialDialogueHost
{
    bool HasCastle { get; }
    int TotalGold { get; }
    int TodayIncome { get; }
    ICastleOfficialMainDoor MainDoor { get; }
    int RepairDoorGold { get; }
    int RepairWallGold { get; }
    int GuardFee { get; }
    int ArcherFee { get; }
}

/// <summary>
/// Castle-official NPC dialogue-variable policy from ObjNpc.pas. The full NPC/player/castle
/// hierarchy remains host-owned; this slice keeps the inherited-first dispatch and exact
/// token-replacement semantics used by the recovered function.
/// </summary>
public static class CastleOfficialDialoguePolicy
{
    public const string NoCastleText = "????";

    /// <returns>True when either inherited or castle-specific resolution handled the variable.</returns>
    public static bool TryGetVariableText(ICastleOfficialDialoguePlayer player,
        ICastleOfficialDialogueHost castleHost, ref string message, string variable,
        ref bool breakParse, int position = 0)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(castleHost);
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(variable);

        // The Delphi override always delegates first. A parent-handled token must bypass both
        // the nil-castle fallback and the castle-specific variable-name chain.
        if (player.TryGetInheritedVariable(variable, ref message, ref breakParse, position))
            return true;

        string normalized = variable.ToUpperInvariant();
        if (!castleHost.HasCastle)
        {
            // Source ordering is significant: without a castle, even an unknown variable is
            // considered handled and replaces the whole message with four question marks.
            message = NoCastleText;
            return true;
        }

        string? value;
        switch (normalized)
        {
            case "$CASTLEGOLD":
                value = castleHost.TotalGold.ToString(CultureInfo.InvariantCulture);
                break;
            case "$TODAYINCOME":
                value = castleHost.TodayIncome.ToString(CultureInfo.InvariantCulture);
                break;
            case "$CASTLEDOORSTATE":
                ICastleOfficialMainDoor door = castleHost.MainDoor;
                // Preserve the Delphi if/else order: death wins over open when both flags are set.
                value = door.IsDead ? "损坏" : door.IsOpen ? "开启" : "关闭";
                break;
            case "$REPAIRDOORGOLD":
                value = castleHost.RepairDoorGold.ToString(CultureInfo.InvariantCulture);
                break;
            case "$REPAIRWALLGOLD":
                value = castleHost.RepairWallGold.ToString(CultureInfo.InvariantCulture);
                break;
            case "$GUARDFEE":
                value = castleHost.GuardFee.ToString(CultureInfo.InvariantCulture);
                break;
            case "$ARCHERFEE":
                value = castleHost.ArcherFee.ToString(CultureInfo.InvariantCulture);
                break;
            case "$GUARDRULE":
                value = "无效";
                break;
            default:
                return false;
        }

        message = ReplaceTokenAtPositionOrFirstOccurrence(message, "<" + normalized + ">", value, position);
        return true;
    }

    /// <summary>
    /// Equivalent to HUtil32.sub_49ADB8: a positive nPos is a 1-based position and replaces
    /// token-length characters there; otherwise only the first case-sensitive token occurrence
    /// is replaced. If no token exists at a nonpositive position, the message is unchanged.
    /// </summary>
    public static string ReplaceTokenAtPositionOrFirstOccurrence(string message, string token,
        string replacement, int position)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(token);
        ArgumentNullException.ThrowIfNull(replacement);

        if (position > 0)
        {
            int leftLength = Math.Min(position - 1, message.Length);
            int rightStart = position - 1 + token.Length;
            string left = message[..leftLength];
            string right = rightStart >= message.Length ? string.Empty : message[rightStart..];
            return left + replacement + right;
        }

        int found = message.IndexOf(token, StringComparison.Ordinal);
        if (found < 0)
            return message;
        return message[..found] + replacement + message[(found + token.Length)..];
    }
}
