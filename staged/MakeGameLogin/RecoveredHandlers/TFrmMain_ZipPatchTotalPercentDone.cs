namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host view of the TProgressBar fields and VCL calls used by ZipPatchTotalPercentDone.
/// The native control call must issue PBM_SETPOS with the supplied wParam and zero lParam.
/// </summary>
public interface IZipPatchProgressBarHost
{
    /// <summary>Whether the VCL byte at progress-bar offset +0x250 skips range validation.</summary>
    bool SkipPositionRangeValidation { get; }

    /// <summary>Equivalent to TWinControl.HandleAllocated.</summary>
    bool HandleAllocated { get; }

    /// <summary>Stores the backing FPosition when the native handle has not been created.</summary>
    void StoreUnallocatedPosition(int position);

    /// <summary>Equivalent to TControl.Perform(message, wParam, lParam).</summary>
    void Perform(uint message, nint wParam, nint lParam);
}

/// <summary>
/// Translation of MakeGameLogin/ports/Main/TFrmMain.ZipPatchTotalPercentDone.pas.
/// Sender is intentionally ignored, as the Delphi body only assigns ProgressBar.Position.
/// </summary>
public static class TFrmMainZipPatchTotalPercentDone
{
    public const uint ProgressBarSetPositionMessage = 0x0402; // PBM_SETPOS
    public const int MinimumPosition = 0;
    public const int MaximumPosition = ushort.MaxValue;

    public static void Handle(object? sender, int percent, IZipPatchProgressBarHost progressBar)
    {
        ArgumentNullException.ThrowIfNull(progressBar);

        if (!progressBar.SkipPositionRangeValidation &&
            (percent < MinimumPosition || percent > MaximumPosition))
        {
            throw new InvalidOperationException("Progress bar position must be between 0 and 65535.");
        }

        if (progressBar.HandleAllocated)
        {
            progressBar.Perform(ProgressBarSetPositionMessage, (nint)percent, 0);
        }
        else
        {
            progressBar.StoreUnallocatedPosition(percent);
        }
    }
}
