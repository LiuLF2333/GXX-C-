using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine.Forms.RecoveredSlices;

/// <summary>
/// Live g_Config values read by ConfigClient.ButtonGameAuxiliarySaveClick. Array lengths mirror
/// Length(g_Config.ClientConfigs) and Length(g_Config.ClientConfigTabSheetVisibles).
/// </summary>
public sealed record ConfigClientGameAuxiliarySettings(
    int ConfigDialogType,
    bool StartGameAuxiliary,
    bool CanOpenGameConfigDialog,
    bool NotCanUseClientConfig,
    bool GreenHintNewStyle,
    int MoveSpeed,
    int AttackSpeed,
    int SpellSpeed,
    uint PluginPickupTime,
    uint PluginMinEatItemTime,
    uint IncSpeedDecInterval,
    uint IncMoveSpeedDecInterval,
    uint IncSpellSpeedDecInterval,
    IReadOnlyList<bool> ClientConfigs,
    IReadOnlyList<bool> ClientConfigTabSheetVisibles,
    uint MoveFrameTime,
    uint HitFrameTime,
    uint MagicHitFrameTime);

/// <summary>INI and application side effects used by the recovered Game Auxiliary save event.</summary>
public interface IConfigClientGameAuxiliaryHost
{
    void WriteBool(string section, string key, bool value);
    void WriteInteger(string section, string key, int value);
    void SendServerConfig();
    void ClearConfigSaveButtons();
}

/// <summary>
/// Exact ordered mapping for TFrmConfigClient.ButtonGameAuxiliarySaveClick. Delphi LongWord values
/// passed to Config.WriteInteger retain their low 32-bit pattern, matching Delphi's Integer ABI.
/// The original handler sends server config and clears the form's save-button state after writes.
/// </summary>
public static class ConfigClientGameAuxiliarySavePolicy
{
    public static void Save(IConfigClientGameAuxiliaryHost host, ConfigClientGameAuxiliarySettings settings)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(settings.ClientConfigs);
        ArgumentNullException.ThrowIfNull(settings.ClientConfigTabSheetVisibles);

        host.WriteInteger("Setup", "PlugIn", settings.ConfigDialogType);
        host.WriteBool("Setup", "StartGameAuxiliary", settings.StartGameAuxiliary);
        host.WriteBool("Setup", "CanOpenGameConfigDlg", settings.CanOpenGameConfigDialog);
        host.WriteBool("Setup", "NotCanUseClientConfig", settings.NotCanUseClientConfig);
        host.WriteBool("Setup", "GreenHintNewStyle", settings.GreenHintNewStyle);

        host.WriteInteger("Setup", "MoveSpeed", settings.MoveSpeed);
        host.WriteInteger("Setup", "AttackSpeed", settings.AttackSpeed);
        host.WriteInteger("Setup", "SpellSpeed", settings.SpellSpeed);
        host.WriteInteger("Setup", "PluginPickupTime", unchecked((int)settings.PluginPickupTime));
        host.WriteInteger("Setup", "PluginMinEatItemTime", unchecked((int)settings.PluginMinEatItemTime));
        host.WriteInteger("Setup", "IncSpeedDecInterval", unchecked((int)settings.IncSpeedDecInterval));
        host.WriteInteger("Setup", "IncMoveSpeedDecInterval", unchecked((int)settings.IncMoveSpeedDecInterval));
        host.WriteInteger("Setup", "IncSpellSpeedDecInterval", unchecked((int)settings.IncSpellSpeedDecInterval));

        for (var i = 0; i < settings.ClientConfigs.Count; i++)
            host.WriteBool("Setup", "ClientConfig" + i, settings.ClientConfigs[i]);
        for (var i = 0; i < settings.ClientConfigTabSheetVisibles.Count; i++)
            host.WriteBool("Setup", "ClientConfigTabSheetVisible" + i, settings.ClientConfigTabSheetVisibles[i]);

        host.WriteInteger("Setup", "MoveFrameTime", unchecked((int)settings.MoveFrameTime));
        host.WriteInteger("Setup", "HitFrameTime", unchecked((int)settings.HitFrameTime));
        host.WriteInteger("Setup", "MagicHitFrameTime", unchecked((int)settings.MagicHitFrameTime));

        host.SendServerConfig();
        host.ClearConfigSaveButtons();
    }
}
