using System;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>Modal dialog factories supplied by the executable host.</summary>
public interface ISelGateDialogHost
{
    void ShowGeneralOptions(IWin32Window owner);
    void ShowPacketRules(IWin32Window owner);
}

/// <summary>
/// Composes the two SelGate option dialogs with the main-form owner.  Delphi keeps
/// both forms alive for the process lifetime; the managed port creates a fresh modal
/// instance per invocation and disposes it after ShowDialog returns.  The packet-rule
/// factory is injectable so a host can supply a subclass or a test double.
/// </summary>
public sealed class SelGateDialogHostAdapter : ISelGateDialogHost
{
    private readonly IPacketRuleConfigHost _packetHost;
    private readonly Func<IWin32Window, Form>? _generalFactory;
    private readonly Func<IPacketRuleConfigHost, Form> _packetFactory;

    public SelGateDialogHostAdapter(
        IPacketRuleConfigHost packetHost,
        Func<IWin32Window, Form>? generalFactory = null,
        Func<IPacketRuleConfigHost, Form>? packetFactory = null)
    {
        _packetHost = packetHost ?? throw new ArgumentNullException(nameof(packetHost));
        _generalFactory = generalFactory;
        _packetFactory = packetFactory ?? (host => new PacketRuleConfigForm(host));
    }

    public void ShowGeneralOptions(IWin32Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (_generalFactory is null) return;
        using Form dialog = _generalFactory(owner) ?? throw new InvalidOperationException("General options factory returned null.");
        dialog.ShowDialog(owner);
    }

    public void ShowPacketRules(IWin32Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        using Form dialog = _packetFactory(_packetHost) ?? throw new InvalidOperationException("Packet rules factory returned null.");
        dialog.ShowDialog(owner);
    }

    /// <summary>Creates hooks suitable for <see cref="SelGateRuntimeComposition"/>.</summary>
    public SelGateRuntimeHooks CreateRuntimeHooks(SelGateRuntimeHooks? baseHooks = null)
    {
        return new SelGateRuntimeHooks
        {
            InitializeLoggingDirectory = baseHooks?.InitializeLoggingDirectory,
            InitializeGlobalLogLock = baseHooks?.InitializeGlobalLogLock,
            DeleteGlobalLogLock = baseHooks?.DeleteGlobalLogLock,
            SetMainWindowHandle = baseHooks?.SetMainWindowHandle,
            SetGameCenterHandle = baseHooks?.SetGameCenterHandle,
            GetCommandLineInteger = baseHooks?.GetCommandLineInteger,
            GetCommandLineString = baseHooks?.GetCommandLineString,
            SetNetworkCompatibilityMode = baseHooks?.SetNetworkCompatibilityMode,
            InitializeMessageProcessor = baseHooks?.InitializeMessageProcessor,
            DestroyMessageProcessor = baseHooks?.DestroyMessageProcessor,
            SetMessageProcessorEnabled = baseHooks?.SetMessageProcessorEnabled,
            CreateConfigAndLog = baseHooks?.CreateConfigAndLog,
            DestroyConfigAndLog = baseHooks?.DestroyConfigAndLog,
            SendGameCenterMessage = baseHooks?.SendGameCenterMessage,
            LoadBlockedIpList = baseHooks?.LoadBlockedIpList,
            LoadBlockedIpAreaList = baseHooks?.LoadBlockedIpAreaList,
            SaveBlockedIpList = baseHooks?.SaveBlockedIpList,
            SaveBlockedIpAreaList = baseHooks?.SaveBlockedIpAreaList,
            ClearIpConnectionCounters = baseHooks?.ClearIpConnectionCounters,
            KickUser = baseHooks?.KickUser,
            ShowGeneralOptions = ShowGeneralOptions,
            ShowPacketRules = ShowPacketRules
        };
    }
}
