// Port of MakeGameLogin/ports/ClientConfigDlg/TFrmClientConfigDlg.cgpClientConfigChange.pas.
// The recovered fallback handler ignores the Index/NewState event arguments and resyncs
// the whole gClientConfig array from the TRzCheckGroup's current item states.

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Delphi TRzCheckGroup item states; only Checked maps to true in the source helper.</summary>
public enum TRzCheckBoxState
{
    Unchecked = 0,
    Checked = 1,
    Grayed = 2
}

/// <summary>Read-only view of the Raize check group state needed by the recovered handler.</summary>
public interface ITRzCheckGroupState
{
    int ItemCount { get; }
    TRzCheckBoxState GetItemState(int index);
}

/// <summary>
/// Host boundary for resolving the actual Delphi sender component and exposing the shared
/// MakeGameLogin client-config array. The application shell owns both services.
/// </summary>
public interface IClientConfigChangeHost
{
    ITRzCheckGroupState? ResolveCheckGroup(object? sender);
    bool[] ClientConfigStates { get; }
}

/// <summary>Recovered fallback handler for TRzCheckGroup.OnChange.</summary>
public sealed class TFrmClientConfigDlgCgpClientConfigChange
{
    private readonly IClientConfigChangeHost _host;

    public TFrmClientConfigDlgCgpClientConfigChange(IClientConfigChangeHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    /// <summary>
    /// Equivalent to the original published three-argument event. Its historical body
    /// ignores index and newState, then copies every available current item state.
    /// </summary>
    public void CgpClientConfigChange(object? sender, int index, TRzCheckBoxState newState)
    {
        _ = index;
        _ = newState;
        SyncCheckGroupStates(_host.ResolveCheckGroup(sender), _host.ClientConfigStates);
    }

    /// <summary>
    /// Copies up to min(group item count, global array length); a null group is a no-op
    /// and entries beyond the copied prefix retain their existing values.
    /// </summary>
    public static void SyncCheckGroupStates(ITRzCheckGroupState? group, bool[] states)
    {
        ArgumentNullException.ThrowIfNull(states);
        if (group is null) return;

        var count = Math.Min(group.ItemCount, states.Length);
        for (var item = 0; item < count; item++)
            states[item] = group.GetItemState(item) == TRzCheckBoxState.Checked;
    }
}
