namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Pure policy slice reconstructed from TBaseObject.GetCharStatus in ObjBase.pas.
/// Runtime-owned status arrays, race/hide state and configuration switches are explicit
/// inputs so this policy can be checked without fabricating a game object or globals.
/// </summary>
public static class BaseObjectStatePolicy
{
    public const int MaximumStatusAttributes = 18;
    public const int TransparentStatusIndex = 8;
    public const int BubbleDefenseStatusIndex = 11;
    public const int LevelFourBubbleDefenseStatusIndex = 16;
    public const byte PlayerRace = 0;
    public const byte HeroRace = 1;
    private const int ExtendedStatusMask = 0x000F_FFFF;

    /// <summary>
    /// Builds the legacy character-status bit field. For each status index I, the source
    /// sets ($80000000 shr I) when its remaining duration or status-power duration is nonzero.
    /// Player/hero extended hide mode additionally forces transparency. Skill 31's legacy
    /// effect adds status 16 only when bubble-defense status 11 is already active.
    /// </summary>
    public static int CalculateCharacterStatus(
        ReadOnlySpan<int> remainingStatusSeconds,
        ReadOnlySpan<int> remainingStatusPowerSeconds,
        int extendedStatus,
        byte race,
        bool hideModeExtended,
        bool skill31UsesLegacyEffect,
        int newMagicBubbleDefenseLevel,
        int magicBubbleDefenseLevel)
    {
        if (remainingStatusSeconds.Length < MaximumStatusAttributes)
            throw new ArgumentException($"At least {MaximumStatusAttributes} status durations are required.", nameof(remainingStatusSeconds));
        if (remainingStatusPowerSeconds.Length < MaximumStatusAttributes)
            throw new ArgumentException($"At least {MaximumStatusAttributes} status-power durations are required.", nameof(remainingStatusPowerSeconds));

        uint status = 0;
        for (int index = 0; index < MaximumStatusAttributes; index++)
        {
            bool forceTransparent = index == TransparentStatusIndex &&
                (race is PlayerRace or HeroRace) && hideModeExtended;
            if (forceTransparent || remainingStatusSeconds[index] > 0 || remainingStatusPowerSeconds[index] > 0)
                status |= 0x8000_0000u >> index;
        }

        bool bubbleDefenseActive = (status & (0x8000_0000u >> BubbleDefenseStatusIndex)) != 0;
        if (skill31UsesLegacyEffect && bubbleDefenseActive &&
            (newMagicBubbleDefenseLevel > 0 || magicBubbleDefenseLevel > 3))
        {
            status |= 0x8000_0000u >> LevelFourBubbleDefenseStatusIndex;
        }

        // Delphi Integer is a signed 32-bit value; retain all wire bits when returning it.
        return unchecked((int)((uint)(extendedStatus & ExtendedStatusMask) | status));
    }
}
