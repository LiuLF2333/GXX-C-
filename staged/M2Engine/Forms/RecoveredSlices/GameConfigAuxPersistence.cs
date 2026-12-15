namespace GameOfGeeM2.CSharp.M2Engine.Forms.RecoveredSlices;

/// <summary>
/// The six fields persisted by TfrmGameConfig.ButtonPriceSaveClick. Values are
/// owned by the M2 host; this slice does not clamp or reinterpret them.
/// </summary>
public sealed record GameConfigPriceSettings(
    int BuildGuildPrice,
    int MakeDrugPrice,
    int GuildWarPrice,
    int SuperRepairPriceRate,
    int RepairItemDecDura,
    bool SellItemToNpcShopNoCalcAddProperty,
    bool ShowNewValueFromBuyNpcItem)
{
    /// <summary>Initial g_Config values from M2Share.pas.</summary>
    public static GameConfigPriceSettings DelphiDefaults { get; } = new(
        BuildGuildPrice: 1_000_000,
        MakeDrugPrice: 100,
        GuildWarPrice: 30_000,
        SuperRepairPriceRate: 3,
        RepairItemDecDura: 30,
        SellItemToNpcShopNoCalcAddProperty: false,
        ShowNewValueFromBuyNpcItem: false);
}

/// <summary>Config.ini and dirty-state operations needed by the recovered handler.</summary>
public interface IGameConfigAuxPersistenceHost
{
    void WriteInteger(string section, string key, int value);
    void WriteBoolean(string section, string key, bool value);

    /// <summary>Equivalent to the final uModValue() call after all INI writes succeed.</summary>
    void ResetModifiedState();
}

/// <summary>
/// Ordered persistence logic from TfrmGameConfig.ButtonPriceSaveClick.
/// INI write exceptions are deliberately allowed to propagate; as in Delphi,
/// later writes and uModValue() are skipped when a write fails.
/// </summary>
public static class GameConfigAuxPersistence
{
    public static void SavePriceSettings(IGameConfigAuxPersistenceHost host, GameConfigPriceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(settings);

        const string section = "Setup";
        host.WriteInteger(section, "BuildGuild", settings.BuildGuildPrice);
        host.WriteInteger(section, "MakeDurg", settings.MakeDrugPrice); // source key spelling preserved
        host.WriteInteger(section, "GuildWarFee", settings.GuildWarPrice);
        host.WriteInteger(section, "SuperRepairPriceRate", settings.SuperRepairPriceRate);
        host.WriteInteger(section, "RepairItemDecDura", settings.RepairItemDecDura);
        host.WriteBoolean(section, "SellItemToNpcShopNoCalcAddProperty", settings.SellItemToNpcShopNoCalcAddProperty);
        host.WriteBoolean(section, "ShowNewValueFromBuyNpcItem", settings.ShowNewValueFromBuyNpcItem);
        host.ResetModifiedState();
    }
}
