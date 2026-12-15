namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>The six editable time intervals wired to change handlers in GameConfig.pas.</summary>
public enum GameConfigInterval
{
    Hit,
    MagicHit,
    Run,
    Walk,
    Turn,
    DigUp
}

/// <summary>
/// Explicit host boundary for the shared g_Config assignments and the two state
/// mutations performed by ModValue/change handlers.
/// </summary>
public interface IGameConfigIntervalHost
{
    bool IsOpened { get; }
    void SetInterval(GameConfigInterval interval, int value);
    void RequestServerConfig();
    void MarkModified();
}

/// <summary>
/// Change policy for the six DFM TSpinEditEx interval controls. Their DFM declarations
/// specify MinValue=0 and MaxValue=2000. The Delphi event handlers themselves read the
/// already-constrained control Value, update the corresponding config field, set
/// boSendServerConfig, and call ModValue in that order.
/// </summary>
public static class GameConfigIntervalPolicy
{
    public const int MinimumValue = 0;
    public const int MaximumValue = 2000;

    /// <summary>
    /// Applies a proposed spin-edit value. Closed-form changes return before state access,
    /// matching <c>if not boOpened then Exit</c>. Once open, values are constrained using
    /// the DFM's inclusive range, then the config write, send flag, and dirty notification
    /// happen in source order. Repeated equal values still execute all three operations:
    /// Delphi's event handlers do not compare against the previous value.
    /// </summary>
    public static bool ApplyChange(IGameConfigIntervalHost host, GameConfigInterval interval, int proposedValue)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (!host.IsOpened) return false;
        if (!Enum.IsDefined(interval)) throw new ArgumentOutOfRangeException(nameof(interval));

        int value = proposedValue < MinimumValue
            ? MinimumValue
            : proposedValue > MaximumValue ? MaximumValue : proposedValue;

        host.SetInterval(interval, value);
        host.RequestServerConfig();
        host.MarkModified();
        return true;
    }
}
