namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>Runtime boundary used by GMain.CheckBoxRunGateClick.</summary>
public interface IRunGateStartToggleHost
{
    bool IsOpen { get; }
    void SetStart(int tag, bool value);
    void GenerateRunGateConfig();
    void GenerateDbServerConfig();
}

/// <summary>Ports the source-order behavior of TfrmMain.CheckBoxRunGateClick.</summary>
public static class RunGateStartTogglePolicy
{
    /// <summary>
    /// Closed form: no state reads or side effects. Open form: assign the sender's value,
    /// then regenerate RunGate followed by DBServer config. Out-of-range tags propagate
    /// the host's indexed assignment exception before mutation.
    /// </summary>
    public static void OnClick(IRunGateStartToggleHost host, int tag, bool isChecked)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (!host.IsOpen) return;

        host.SetStart(tag, isChecked);
        host.GenerateRunGateConfig();
        host.GenerateDbServerConfig();
    }
}
