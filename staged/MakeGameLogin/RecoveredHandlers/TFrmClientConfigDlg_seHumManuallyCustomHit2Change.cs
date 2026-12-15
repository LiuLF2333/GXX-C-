namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Adapter for the Delphi TSpinEditEx.Value control read by this event.</summary>
public interface ISpinEditValueSource
{
    int Value { get; }
}

/// <summary>Adapter for the global gHumManuallyCustomHits integer array.</summary>
public interface IHumManuallyCustomHitSettings
{
    void SetValue(int index, int value);
}

/// <summary>
/// Behavior slice for TFrmClientConfigDlg.seHumManuallyCustomHit2Change.
/// The original handler ignores Sender and copies the spin edit's current Value
/// directly into gHumManuallyCustomHits[1], without validation or other effects.
/// </summary>
public sealed class TFrmClientConfigDlg_seHumManuallyCustomHit2Change
{
    public const int TargetArrayIndex = 1;

    private readonly ISpinEditValueSource _spinEdit;
    private readonly IHumManuallyCustomHitSettings _settings;

    public TFrmClientConfigDlg_seHumManuallyCustomHit2Change(
        ISpinEditValueSource spinEdit,
        IHumManuallyCustomHitSettings settings)
    {
        _spinEdit = spinEdit ?? throw new ArgumentNullException(nameof(spinEdit));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    public void OnChange(object? sender)
    {
        _ = sender;
        int value = _spinEdit.Value;
        _settings.SetValue(TargetArrayIndex, value);
    }
}
