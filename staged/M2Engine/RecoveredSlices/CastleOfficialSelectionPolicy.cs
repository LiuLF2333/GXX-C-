using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public enum CastleHireKind { Guard, Archer }

public enum CastleOfficialSelectionOutcome
{
    Ignored,
    NoCastle,
    NoPermission,
    EmptySendMessage,
    LabelCannotJump,
    OtherLabel,
    HireCompleted,
    ExceptionReported
}

public enum CastleHireOutcome
{
    NoCastle,
    InsufficientFunds,
    InvalidIndex,
    AlreadyHired,
    UnderWar,
    SpawnFailed,
    Hired
}

/// <summary>Player-side callbacks used by TCastleOfficial.UserSelect.</summary>
public interface ICastleOfficialSelectionPlayer
{
    void InheritedUserSelect(string selectionData);
    bool IsMasterGuildMember { get; }
    bool IsGuildMaster { get; }
    void SetScriptLabel(string originalSelectionData);
    void SetInputData(string inputData);
    bool LabelIsCanJump(string label);
    void GotoLabel(string label, bool force);
    void SendMenuOk(string message);
    void SendSystemMessage(string text, bool error);
}

/// <summary>Castle and hired-unit callbacks used by the selected UserSelect branch.</summary>
public interface ICastleOfficialSelectionCastle
{
    bool HasCastle { get; }
    int TotalGold { get; }
    int GuardFee { get; }
    int ArcherFee { get; }
    bool UnderWar { get; }
    /// <summary>Exact SysUtils.StrToIntDef conversion used by the Delphi host.</summary>
    int ParseIntegerOrDefault(string value, int defaultValue);
    bool IsSlotOccupied(CastleHireKind kind, int zeroBasedIndex);
    bool Spawn(CastleHireKind kind, int zeroBasedIndex);
    void DeductGold(int amount);
    void AttachCastle(CastleHireKind kind, int zeroBasedIndex);
    bool SpawnedUnitIsGuard(CastleHireKind kind, int zeroBasedIndex);
    void SetDirection(CastleHireKind kind, int zeroBasedIndex, int direction);
}

/// <summary>Diagnostics callback corresponding to the source UserSelect exception handler.</summary>
public interface ICastleOfficialSelectionDiagnostics
{
    void Report(string prefix, Exception exception);
}

/// <summary>
/// One exact selection branch from ObjNpc.TCastleOfficial.UserSelect, including the guard and
/// archer hire actions. It intentionally leaves the rest of the 4k-line NPC unit to other slices.
/// </summary>
public static class CastleOfficialSelectionPolicy
{
    public const int MaxCastleGuard = 4;
    public const int MaxCastleArcher = 12;
    public const int GuardDirection = 3;
    public const string NoCastleMessage = "NPC不属于城堡！";
    public const string NoPermissionMessage = "你没有权利使用";
    public const string InvalidIndexMessage = "指令错误！";
    public const string InsufficientFundsMessage = "城内资金不足！";
    public const string AlreadyHiredMessage = "早已雇佣！";
    public const string UnderWarMessage = "现在无法雇佣！";
    public const string HiredMessage = "雇佣成功.";
    public const string NoCastleExceptionPrefix = "[Exception] TCastleManager.UserSelect... ";
    public const string SendMessageLabel = "@@sendmsg";
    public const string HireGuardLabel = "@@hireguardnow";
    public const string HireArcherLabel = "@@hirearchernow";
    public const string MainLabel = "@main";

    public static CastleOfficialSelectionOutcome UserSelect(string? selectionData,
        ICastleOfficialSelectionPlayer player, ICastleOfficialSelectionCastle castle,
        ICastleOfficialSelectionDiagnostics diagnostics)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(castle);
        ArgumentNullException.ThrowIfNull(diagnostics);

        // The inherited call precedes the source's try/except and therefore propagates errors.
        player.InheritedUserSelect(selectionData ?? string.Empty);
        try
        {
            if (!castle.HasCastle)
            {
                player.SendSystemMessage(NoCastleMessage, error: true);
                return CastleOfficialSelectionOutcome.NoCastle;
            }

            string original = selectionData ?? string.Empty;
            if (original.Length == 0 || original[0] != '@')
                return CastleOfficialSelectionOutcome.Ignored;

            // GetValidStr3_Ex(data, sLabel, #13): first CR separates label and input; the
            // original full selection is stored in m_sScriptLable before permission checks.
            SplitSelection(original, out string label, out string inputData);
            player.SetScriptLabel(original);
            player.SetInputData(inputData);

            if (!player.IsMasterGuildMember || !player.IsGuildMaster)
            {
                player.SendMenuOk(NoPermissionMessage);
                return CastleOfficialSelectionOutcome.NoPermission;
            }

            bool canJump = player.LabelIsCanJump(label);
            if (label.Equals(SendMessageLabel, StringComparison.CurrentCultureIgnoreCase) && inputData.Length == 0)
                return CastleOfficialSelectionOutcome.EmptySendMessage;

            // GotoLable is called before the CanJump branch dispatch, with force = not boCanJmp.
            player.GotoLabel(label, force: !canJump);
            if (!canJump)
                return CastleOfficialSelectionOutcome.LabelCannotJump;

            if (TryMatchPrefix(label, HireGuardLabel, out string guardIndex))
            {
                _ = Hire(CastleHireKind.Guard, guardIndex, castle, player);
                player.SendMenuOk(string.Empty);
                return CastleOfficialSelectionOutcome.HireCompleted;
            }

            if (TryMatchPrefix(label, HireArcherLabel, out string archerIndex))
            {
                _ = Hire(CastleHireKind.Archer, archerIndex, castle, player);
                player.SendMenuOk(string.Empty);
                return CastleOfficialSelectionOutcome.HireCompleted;
            }

            return CastleOfficialSelectionOutcome.OtherLabel;
        }
        catch (Exception exception)
        {
            diagnostics.Report(NoCastleExceptionPrefix, exception);
            return CastleOfficialSelectionOutcome.ExceptionReported;
        }
    }

    /// <summary>Exposed so hosts can test or reuse the source's case-insensitive prefix selection.</summary>
    public static bool TryMatchPrefix(string label, string prefix, out string suffix)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(prefix);
        if (label.Length >= prefix.Length &&
            CultureInfo.CurrentCulture.CompareInfo.Compare(label[..prefix.Length], prefix,
                CompareOptions.IgnoreCase) == 0)
        {
            suffix = label[prefix.Length..];
            return true;
        }
        suffix = string.Empty;
        return false;
    }

    /// <summary>One-based script label index becomes the source's zero-based castle array index.</summary>
    public static int ParseUnitIndex(string? text, ICastleOfficialSelectionCastle castle)
    {
        ArgumentNullException.ThrowIfNull(castle);
        return unchecked(castle.ParseIntegerOrDefault(text ?? string.Empty, 0) - 1);
    }

    private static CastleHireOutcome Hire(CastleHireKind kind, string rawIndex,
        ICastleOfficialSelectionCastle castle, ICastleOfficialSelectionPlayer player)
    {
        if (!castle.HasCastle)
        {
            player.SendSystemMessage(NoCastleMessage, error: true);
            return CastleHireOutcome.NoCastle;
        }

        int totalGold = castle.TotalGold;
        int fee = kind == CastleHireKind.Guard ? castle.GuardFee : castle.ArcherFee;
        if (totalGold < fee)
        {
            player.SendSystemMessage(InsufficientFundsMessage, error: true);
            return CastleHireOutcome.InsufficientFunds;
        }

        int zeroBasedIndex = ParseUnitIndex(rawIndex, castle);
        int slotCount = kind == CastleHireKind.Guard ? MaxCastleGuard : MaxCastleArcher;
        // Castle.pas declares zero-based arrays with MAX elements, so the only valid
        // indices are [0, MAX). Reject the StrToIntDef fallback (-1) as well as
        // the one-past-end suffix (MAX + 1).
        if (zeroBasedIndex < 0 || zeroBasedIndex >= slotCount)
        {
            player.SendSystemMessage(InvalidIndexMessage, error: true);
            return CastleHireOutcome.InvalidIndex;
        }

        if (castle.IsSlotOccupied(kind, zeroBasedIndex))
        {
            player.SendSystemMessage(AlreadyHiredMessage, error: true);
            return CastleHireOutcome.AlreadyHired;
        }
        if (castle.UnderWar)
        {
            player.SendSystemMessage(UnderWarMessage, error: true);
            return CastleHireOutcome.UnderWar;
        }
        if (!castle.Spawn(kind, zeroBasedIndex))
            return CastleHireOutcome.SpawnFailed;

        // The source reads the configured fee again when deducting, after monster creation.
        castle.DeductGold(kind == CastleHireKind.Guard ? castle.GuardFee : castle.ArcherFee);
        castle.AttachCastle(kind, zeroBasedIndex);
        if (castle.SpawnedUnitIsGuard(kind, zeroBasedIndex))
            castle.SetDirection(kind, zeroBasedIndex, GuardDirection);
        player.SendSystemMessage(HiredMessage, error: false);
        return CastleHireOutcome.Hired;
    }

    private static void SplitSelection(string source, out string label, out string inputData)
    {
        int separator = source.IndexOf('\r');
        if (separator < 0)
        {
            label = source;
            inputData = string.Empty;
            return;
        }
        label = source[..separator];
        inputData = source[(separator + 1)..];
    }

}
