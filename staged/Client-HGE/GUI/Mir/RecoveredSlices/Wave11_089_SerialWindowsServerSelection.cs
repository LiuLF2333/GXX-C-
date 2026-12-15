namespace GameOfGeeM2.CSharp.ClientHge.GUI.Mir.RecoveredSlices;

/// <summary>
/// Adapter boundary for SerialWindowsDlg.pas DServerDlgKeyDown and DSServer1Click.
/// The existing form owns the six controls, server-list indexing, and main-form
/// packet send; this policy only reproduces the selection and ordered side effects.
/// </summary>
public interface ISerialWindowsServerSelectionHost
{
    bool IsServerButtonVisible(int slot);
    string GetServerName(int listIndex);

    void SetMiniServerName(string name);
    void SendSelectServer(string name);
    void SetServerDialogVisible(bool visible);
    void SetServerCloseVisible(bool visible);
    void SetServerName(string name);
}

/// <summary>
/// Behavior slice for Delphi's six-slot server selection handlers. It deliberately
/// leaves rendering, button construction, and transport packet formatting to the host.
/// </summary>
public sealed class Wave11_089_SerialWindowsServerSelection
{
    public const ushort DelphiVirtualKeyReturn = 13;
    public const int ServerSlotCount = 6;

    private readonly ISerialWindowsServerSelectionHost _host;

    public Wave11_089_SerialWindowsServerSelection(ISerialWindowsServerSelectionHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    /// <summary>
    /// Mirrors DServerDlgKeyDown. Only Enter is handled; every visible button is
    /// scanned in slot order, so the last visible slot supplies the selected name.
    /// </summary>
    public void ServerDialogKeyDown(ushort key)
    {
        if (key != DelphiVirtualKeyReturn)
            return;

        string serverName = string.Empty;
        for (int slot = 0; slot < ServerSlotCount; slot++)
        {
            if (!_host.IsServerButtonVisible(slot))
                continue;

            serverName = _host.GetServerName(slot);
            _host.SetMiniServerName(serverName);
        }

        if (serverName.Length != 0)
            CompleteSelection(serverName);
    }

    /// <summary>
    /// Mirrors DSServer1Click for the sender's zero-based button slot. A sender
    /// outside the six Delphi controls matches none of the source's branches.
    /// </summary>
    public void ServerButtonClick(int senderSlot)
    {
        if ((uint)senderSlot >= ServerSlotCount)
            return;

        string serverName = _host.GetServerName(senderSlot);
        _host.SetMiniServerName(serverName);
        if (serverName.Length != 0)
            CompleteSelection(serverName);
    }

    private void CompleteSelection(string serverName)
    {
        _host.SendSelectServer(serverName);
        _host.SetServerDialogVisible(false);
        _host.SetServerCloseVisible(false);
        _host.SetServerName(serverName);
    }
}
