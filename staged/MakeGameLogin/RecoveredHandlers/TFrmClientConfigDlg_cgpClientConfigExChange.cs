// C# translation of MakeGameLogin/ports/ClientConfigDlg/
// TFrmClientConfigDlg.cgpClientConfigExChange.pas.
// The original handler delegates to SyncCheckGroupStates, which recomputes the
// whole global extension array from the check group's current ItemState values.

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Raize TCheckBoxState ordinal values used by TRzCheckGroup.ItemState.</summary>
public enum RzCheckBoxState
{
    Unchecked = 0,
    Checked = 1,
    Grayed = 2
}

/// <summary>
/// Host adapter for the sender's TRzCheckGroup Items.Count and indexed ItemState
/// property. A host bound to the actual UI control should read current state,
/// not the event's NewState argument.
/// </summary>
public interface IClientConfigExCheckGroup
{
    int ItemCount { get; }
    RzCheckBoxState GetItemState(int index);
}

/// <summary>
/// ABI-correct three-argument TStateChangeEvent behavior for the extended
/// client-config group. Index/NewState are intentionally ignored: the legacy
/// fallback synchronizes every available item in the group.
/// </summary>
public sealed class TFrmClientConfigDlg_cgpClientConfigExChange
{
    private readonly IList<bool> _clientConfigEx;

    /// <param name="clientConfigEx">
    /// Mutable host-owned array/list corresponding to Delphi gClientConfigEx.
    /// The normal application declaration contains one Boolean.
    /// </param>
    public TFrmClientConfigDlg_cgpClientConfigExChange(IList<bool> clientConfigEx)
    {
        _clientConfigEx = clientConfigEx ?? throw new ArgumentNullException(nameof(clientConfigEx));
    }

    public void Handle(object? sender, int index, RzCheckBoxState newState)
    {
        // Delphi's SyncCheckGroupStates exits for nil, then casts/dereferences
        // any non-nil sender as TRzCheckGroup.
        if (sender is null) return;
        if (sender is not IClientConfigExCheckGroup group)
            throw new InvalidCastException("The event sender must adapt a TRzCheckGroup.");

        int count = Math.Min(group.ItemCount, _clientConfigEx.Count);
        for (int i = 0; i < count; i++)
            _clientConfigEx[i] = group.GetItemState(i) == RzCheckBoxState.Checked;
    }
}
