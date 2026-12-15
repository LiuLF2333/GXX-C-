namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required host effects for the reconstructed uMirUpdateGate save handler.</summary>
public interface IWave7_074_SaveConfigClickHost
{
    void SaveConfigurationFile();
    bool ServerSocketActive { get; }
    int CheckTime { get; }
    uint CheckTimerInterval { get; set; }
    bool CheckTimerEnabled { get; set; }
    void ShowMessage(string message);
}

/// <summary>
/// Ports TfrmMain.btnSaveConfigClick. The private Config.ini writer runs first;
/// an active server's timer is updated using the original signed/unsigned 64-bit
/// comparison and disable-change-enable sequence. The success dialog is unconditional
/// after a successful write, including when the socket is inactive or settings match.
/// </summary>
public static class Wave7_074_SaveConfigClick
{
    public const string SuccessMessage = "保存成功！";

    public static void Handle(IWave7_074_SaveConfigClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.SaveConfigurationFile();

        if (host.ServerSocketActive)
        {
            // Delphi sign-extends Integer CheckTime and zero-extends Cardinal Interval
            // into a 64-bit comparison. Negative CheckTime therefore never matches an
            // unsigned interval, even when their low 32-bit patterns are identical.
            int comparisonCheckTime = host.CheckTime;
            uint currentInterval = host.CheckTimerInterval;
            if ((long)currentInterval != (long)comparisonCheckTime)
            {
                host.CheckTimerEnabled = false;
                // Read the global a second time after disabling, as the Delphi code does.
                host.CheckTimerInterval = unchecked((uint)host.CheckTime);
                host.CheckTimerEnabled = true;
            }
        }

        host.ShowMessage(SuccessMessage);
    }
}
