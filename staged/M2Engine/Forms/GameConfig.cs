namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>
/// Host-owned subset used by the game-speed page in GameConfig.pas. This is a
/// deliberate behavior slice; the original form also edits many unrelated
/// server settings and is not represented as fully migrated here.
/// </summary>
public sealed class GameSpeedSettings
{
    public bool SpeedControl { get; set; }
    public int HitIntervalTime { get; set; }
    public int MagicHitIntervalTime { get; set; }
    public int RunIntervalTime { get; set; }
    public int WalkIntervalTime { get; set; }
    public int TurnIntervalTime { get; set; }
    public int DigUpIntervalTime { get; set; }
    public int MaxHitMsgCount { get; set; }
    public int MaxSpellMsgCount { get; set; }
    public int MaxRunMsgCount { get; set; }
    public int MaxWalkMsgCount { get; set; }
    public int MaxTurnMsgCount { get; set; }
    public int MaxSitDownMsgCount { get; set; }
    public int MaxDigUpMsgCount { get; set; }
    public int OverSpeedKickCount { get; set; }
    public bool KickOverSpeed { get; set; }
    public bool SpellSendUpdateMsg { get; set; }
    public bool ActionSendActionMsg { get; set; }
    public int DropOverSpeed { get; set; }
    public bool DisableStruck { get; set; }
    public bool DisableSelfStruck { get; set; }
    public bool MagicshieldStruck { get; set; }
    public int StruckTime { get; set; }
    public byte SpeedControlMode { get; set; }
    public bool SendUpdateMsg { get; set; }
    public int MaxHitDeliveryTime { get; set; }
    public int MaxMagicHitDeliveryTime { get; set; }
    public int MaxRunDeliveryTime { get; set; }
    public int MaxWalkDeliveryTime { get; set; }
    public int MaxTurnDeliveryTime { get; set; }
    public int MaxDigUpDeliveryTime { get; set; }
    public bool HorseRun3Grid { get; set; }

    public GameSpeedSettings Copy() => (GameSpeedSettings)MemberwiseClone();

    public static GameSpeedSettings DelphiDefaults() => new()
    {
        HitIntervalTime = 700,
        MagicHitIntervalTime = 450,
        RunIntervalTime = 400,
        WalkIntervalTime = 400,
        TurnIntervalTime = 100,
        DigUpIntervalTime = 100,
        MaxHitMsgCount = 1,
        MaxSpellMsgCount = 1,
        MaxRunMsgCount = 1,
        MaxWalkMsgCount = 1,
        MaxTurnMsgCount = 1,
        MaxDigUpMsgCount = 1,
        OverSpeedKickCount = 2,
        DropOverSpeed = 200,
        KickOverSpeed = true,
        DisableSelfStruck = true,
        StruckTime = 300,
        SpellSendUpdateMsg = true,
        ActionSendActionMsg = true,
        SpeedControlMode = 0,
        MaxHitDeliveryTime = 100,
        MaxMagicHitDeliveryTime = 100,
        MaxRunDeliveryTime = 100,
        MaxWalkDeliveryTime = 100,
        MaxTurnDeliveryTime = 100,
        MaxDigUpDeliveryTime = 100
    };
}

public interface IGameSpeedConfigHost
{
    /// <summary>Equivalent to TIniFile.WriteBool('Setup', key, value).</summary>
    void WriteBool(string section, string key, bool value);
    /// <summary>Equivalent to TIniFile.WriteInteger('Setup', key, value).</summary>
    void WriteInteger(string section, string key, int value);
    bool ConfirmRestoreDefaults();
    void SendServerConfig();
}

/// <summary>
/// Behavior slice for TfrmGameConfig's GameSpeed page: direct edits update
/// shared settings, only selected edits request a server-config broadcast, and
/// saving persists the source unit's exact key order and quirks.
/// </summary>
public sealed class GameSpeedConfigEditor
{
    private readonly IGameSpeedConfigHost _host;

    public GameSpeedConfigEditor(IGameSpeedConfigHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    public GameSpeedSettings Settings { get; private set; } = new();
    public bool IsOpen { get; private set; }
    public bool IsDirty { get; private set; }
    public bool ShouldSendServerConfig { get; private set; }

    // The Delphi RefGlobalSpeedCtrl implementation exits before changing any
    // controls. The Kick count field has its own separate enable expression.
    public bool OverSpeedKickCountEnabled => Settings.KickOverSpeed && Settings.SpeedControl;

    public void Open(GameSpeedSettings current)
    {
        // g_Config is mutated by OnChange handlers immediately. Keep the host's
        // object live so a page-change discard only clears dirty flags; it does
        // not roll values back to the pre-edit snapshot.
        Settings = current ?? throw new ArgumentNullException(nameof(current));
        IsOpen = false;
        ResetDirtyState();
        // During form population, Change handlers see boOpened=False.
        IsOpen = true;
    }

    public void SetSpeedControl(bool value)
    {
        if (!IsOpen) return;
        Settings.SpeedControl = value;
        ShouldSendServerConfig = true;
        MarkDirty();
        // RefGlobalSpeedCtrl itself is a no-op in the Delphi source (early Exit).
    }

    public void SetHitInterval(int value) => SetServerBroadcastValue(() => Settings.HitIntervalTime = value);
    public void SetMagicHitInterval(int value) => SetServerBroadcastValue(() => Settings.MagicHitIntervalTime = value);
    public void SetRunInterval(int value) => SetServerBroadcastValue(() => Settings.RunIntervalTime = value);
    public void SetWalkInterval(int value) => SetServerBroadcastValue(() => Settings.WalkIntervalTime = value);
    public void SetTurnInterval(int value) => SetServerBroadcastValue(() => Settings.TurnIntervalTime = value);
    public void SetDigUpInterval(int value) => SetServerBroadcastValue(() => Settings.DigUpIntervalTime = value);

    public void SetMaxHitMsgCount(int value) => SetLocalValue(() => Settings.MaxHitMsgCount = value);
    public void SetMaxSpellMsgCount(int value) => SetLocalValue(() => Settings.MaxSpellMsgCount = value);
    public void SetMaxRunMsgCount(int value) => SetLocalValue(() => Settings.MaxRunMsgCount = value);
    public void SetMaxWalkMsgCount(int value) => SetLocalValue(() => Settings.MaxWalkMsgCount = value);
    public void SetMaxTurnMsgCount(int value) => SetLocalValue(() => Settings.MaxTurnMsgCount = value);
    public void SetMaxDigUpMsgCount(int value) => SetLocalValue(() => Settings.MaxDigUpMsgCount = value);
    public void SetOverSpeedKickCount(int value) => SetLocalValue(() => Settings.OverSpeedKickCount = value);
    public void SetKickOverSpeed(bool value) => SetLocalValue(() => Settings.KickOverSpeed = value);
    public void SetSpellSendUpdateMsg(bool value) => SetLocalValue(() => Settings.SpellSendUpdateMsg = value);
    public void SetActionSendActionMsg(bool value) => SetLocalValue(() => Settings.ActionSendActionMsg = value);
    public void SetDropOverSpeed(int value) => SetLocalValue(() => Settings.DropOverSpeed = value);
    public void SetDisableStruck(bool value) => SetServerBroadcastValue(() => Settings.DisableStruck = value);
    public void SetDisableSelfStruck(bool value) => SetServerBroadcastValue(() => Settings.DisableSelfStruck = value);
    public void SetMagicshieldStruck(bool value) => SetLocalValue(() => Settings.MagicshieldStruck = value);
    public void SetStruckTime(int value) => SetLocalValue(() => Settings.StruckTime = value);
    public void SetSpeedControlMode(byte value) => SetLocalValue(() => Settings.SpeedControlMode = value);
    public void SetSendUpdateMsg(bool value) => SetLocalValue(() => Settings.SendUpdateMsg = value);
    public void SetMaxHitDeliveryTime(int value) => SetLocalValue(() => Settings.MaxHitDeliveryTime = value);
    public void SetMaxMagicHitDeliveryTime(int value) => SetLocalValue(() => Settings.MaxMagicHitDeliveryTime = value);
    public void SetMaxRunDeliveryTime(int value) => SetLocalValue(() => Settings.MaxRunDeliveryTime = value);
    public void SetMaxWalkDeliveryTime(int value) => SetLocalValue(() => Settings.MaxWalkDeliveryTime = value);
    public void SetMaxTurnDeliveryTime(int value) => SetLocalValue(() => Settings.MaxTurnDeliveryTime = value);
    public void SetMaxDigUpDeliveryTime(int value) => SetLocalValue(() => Settings.MaxDigUpDeliveryTime = value);
    public void SetHorseRun3Grid(bool value) => SetLocalValue(() => Settings.HorseRun3Grid = value);

    public bool RestoreDefaults()
    {
        if (!IsOpen || !_host.ConfirmRestoreDefaults()) return false;

        var current = Settings;
        var defaults = GameSpeedSettings.DelphiDefaults();
        bool intervalChanged = current.HitIntervalTime != defaults.HitIntervalTime ||
            current.MagicHitIntervalTime != defaults.MagicHitIntervalTime ||
            current.RunIntervalTime != defaults.RunIntervalTime ||
            current.WalkIntervalTime != defaults.WalkIntervalTime ||
            current.TurnIntervalTime != defaults.TurnIntervalTime ||
            current.DigUpIntervalTime != defaults.DigUpIntervalTime;

        // Delphi resets fields on the shared g_Config instance. Keep that
        // identity so other host code sees the reset immediately.
        current.HitIntervalTime = defaults.HitIntervalTime;
        current.MagicHitIntervalTime = defaults.MagicHitIntervalTime;
        current.RunIntervalTime = defaults.RunIntervalTime;
        current.WalkIntervalTime = defaults.WalkIntervalTime;
        current.TurnIntervalTime = defaults.TurnIntervalTime;
        current.DigUpIntervalTime = defaults.DigUpIntervalTime;
        current.MaxHitMsgCount = defaults.MaxHitMsgCount;
        current.MaxSpellMsgCount = defaults.MaxSpellMsgCount;
        current.MaxRunMsgCount = defaults.MaxRunMsgCount;
        current.MaxWalkMsgCount = defaults.MaxWalkMsgCount;
        current.MaxTurnMsgCount = defaults.MaxTurnMsgCount;
        // The Delphi reset handler does not assign MaxSitDonwMsgCount.
        current.MaxDigUpMsgCount = defaults.MaxDigUpMsgCount;
        current.OverSpeedKickCount = defaults.OverSpeedKickCount;
        current.KickOverSpeed = defaults.KickOverSpeed;
        current.SpellSendUpdateMsg = defaults.SpellSendUpdateMsg;
        current.ActionSendActionMsg = defaults.ActionSendActionMsg;
        current.DropOverSpeed = defaults.DropOverSpeed;
        current.DisableStruck = defaults.DisableStruck;
        current.DisableSelfStruck = defaults.DisableSelfStruck;
        current.MagicshieldStruck = defaults.MagicshieldStruck;
        current.StruckTime = defaults.StruckTime;
        current.SpeedControlMode = defaults.SpeedControlMode;
        current.SendUpdateMsg = defaults.SendUpdateMsg;
        current.MaxHitDeliveryTime = defaults.MaxHitDeliveryTime;
        current.MaxMagicHitDeliveryTime = defaults.MaxMagicHitDeliveryTime;
        current.MaxRunDeliveryTime = defaults.MaxRunDeliveryTime;
        current.MaxWalkDeliveryTime = defaults.MaxWalkDeliveryTime;
        current.MaxTurnDeliveryTime = defaults.MaxTurnDeliveryTime;
        current.MaxDigUpDeliveryTime = defaults.MaxDigUpDeliveryTime;
        current.HorseRun3Grid = defaults.HorseRun3Grid;
        // The Delphi reset handler assigns individual fields. SpeedControl and
        // MaxSitDonwMsgCount are not among them and therefore remain unchanged.
        // Assigning the Delphi controls raises their change handlers. The six
        // interval edits request a server refresh only when their values differ.
        // The reset itself calls ModValue even when all settings already match.
        ShouldSendServerConfig |= intervalChanged;
        MarkDirty();
        return true;
    }

    public void Save()
    {
        if (!IsOpen) return;
        var s = Settings;
        const string section = "Setup";
        _host.WriteBool(section, "SpeedControl", s.SpeedControl);
        _host.WriteInteger(section, "HitIntervalTime", s.HitIntervalTime);
        _host.WriteInteger(section, "MagicHitIntervalTime", s.MagicHitIntervalTime);
        _host.WriteInteger(section, "RunIntervalTime", s.RunIntervalTime);
        _host.WriteInteger(section, "WalkIntervalTime", s.WalkIntervalTime);
        _host.WriteInteger(section, "TurnIntervalTime", s.TurnIntervalTime);
        _host.WriteInteger(section, "DigUpIntervalTime", s.DigUpIntervalTime);
        _host.WriteInteger(section, "MaxHitMsgCount", s.MaxHitMsgCount);
        _host.WriteInteger(section, "MaxSpellMsgCount", s.MaxSpellMsgCount);
        _host.WriteInteger(section, "MaxRunMsgCount", s.MaxRunMsgCount);
        _host.WriteInteger(section, "MaxWalkMsgCount", s.MaxWalkMsgCount);
        _host.WriteInteger(section, "MaxTurnMsgCount", s.MaxTurnMsgCount);
        _host.WriteInteger(section, "MaxSitDonwMsgCount", s.MaxSitDownMsgCount); // source spelling preserved
        _host.WriteInteger(section, "MaxDigUpMsgCount", s.MaxDigUpMsgCount);
        _host.WriteInteger(section, "OverSpeedKickCount", s.OverSpeedKickCount);
        _host.WriteBool(section, "KickOverSpeed", s.KickOverSpeed);
        _host.WriteBool(section, "SpellSendUpdateMsg", s.SpellSendUpdateMsg);
        _host.WriteBool(section, "ActionSendActionMsg", s.ActionSendActionMsg);
        _host.WriteInteger(section, "DropOverSpeed", s.DropOverSpeed);
        _host.WriteBool(section, "DisableStruck", s.DisableStruck);
        _host.WriteBool(section, "DisableSelfStruck", s.DisableSelfStruck);
        _host.WriteBool(section, "MagicshieldStruck", s.MagicshieldStruck);
        _host.WriteInteger(section, "StruckTime", s.StruckTime);
        _host.WriteInteger(section, "SpeedControlMode", s.SpeedControlMode);
        _host.WriteBool(section, "SendUpdateMsg", s.SendUpdateMsg);
        _host.WriteInteger(section, "MaxHitDeliveryTime", s.MaxHitDeliveryTime);
        _host.WriteInteger(section, "MaxMagicHitDeliveryTime", s.MaxMagicHitDeliveryTime);
        _host.WriteInteger(section, "MaxRunDeliveryTime", s.MaxRunDeliveryTime);
        _host.WriteInteger(section, "MaxWalkDeliveryTime", s.MaxWalkDeliveryTime);
        _host.WriteInteger(section, "MaxWalkDeliveryTime", s.MaxWalkDeliveryTime); // duplicated in Delphi source
        _host.WriteInteger(section, "MaxTurnDeliveryTime", s.MaxTurnDeliveryTime);
        _host.WriteInteger(section, "MaxDigUpDeliveryTime", s.MaxDigUpDeliveryTime);
        _host.WriteBool(section, "HorseRun3Grid", s.HorseRun3Grid);

        if (ShouldSendServerConfig) _host.SendServerConfig();
        ResetDirtyState();
    }

    /// <summary>Matches page-change confirmation: accept discard resets dirty state.</summary>
    public bool TryLeavePage(bool discardChanges)
    {
        if (!IsDirty) return true;
        if (!discardChanges) return false;
        ResetDirtyState();
        return true;
    }

    private void SetServerBroadcastValue(Action update)
    {
        if (!IsOpen) return;
        update();
        ShouldSendServerConfig = true;
        MarkDirty();
    }

    private void SetLocalValue(Action update)
    {
        if (!IsOpen) return;
        update();
        MarkDirty();
    }

    private void MarkDirty() => IsDirty = true;

    private void ResetDirtyState()
    {
        IsDirty = false;
        ShouldSendServerConfig = false;
    }
}
