using GameOfGeeM2.CSharp.M2Engine.Forms.RecoveredSlices;

var defaults = GameConfigPriceSettings.DelphiDefaults;
if (defaults != new GameConfigPriceSettings(1_000_000, 100, 30_000, 3, 30, false, false))
    throw new InvalidOperationException("Default g_Config price settings differ from M2Share.pas.");

var settings = new GameConfigPriceSettings(
    BuildGuildPrice: 12_345,
    MakeDrugPrice: 678,
    GuildWarPrice: 9_876,
    SuperRepairPriceRate: 4,
    RepairItemDecDura: 27,
    SellItemToNpcShopNoCalcAddProperty: true,
    ShowNewValueFromBuyNpcItem: true);
var host = new RecordingHost();
GameConfigAuxPersistence.SavePriceSettings(host, settings);

var expected = new (string Kind, string Section, string Key, object Value)[]
{
    ("int", "Setup", "BuildGuild", 12_345),
    ("int", "Setup", "MakeDurg", 678),
    ("int", "Setup", "GuildWarFee", 9_876),
    ("int", "Setup", "SuperRepairPriceRate", 4),
    ("int", "Setup", "RepairItemDecDura", 27),
    ("bool", "Setup", "SellItemToNpcShopNoCalcAddProperty", true),
    ("bool", "Setup", "ShowNewValueFromBuyNpcItem", true)
};
if (!host.Operations.SequenceEqual(expected) || host.ResetCalls != 1)
    throw new InvalidOperationException("INI mapping/order or final clean-state callback differs.");

var failing = new RecordingHost { ThrowOnOperation = 4 };
try
{
    GameConfigAuxPersistence.SavePriceSettings(failing, settings);
    throw new InvalidOperationException("A failed Config.Write call must propagate.");
}
catch (IOException ex) when (ex.Message == "injected write failure")
{
    if (failing.AttemptedOperations.Count != 4 || failing.ResetCalls != 0)
        throw new InvalidOperationException("Failure must stop later writes and skip uModValue().");
}

Console.WriteLine("GameConfig auxiliary persistence checks passed.");

sealed class RecordingHost : IGameConfigAuxPersistenceHost
{
    public int? ThrowOnOperation { get; init; }
    public int ResetCalls { get; private set; }
    public List<(string Kind, string Section, string Key, object Value)> Operations { get; } = new();
    public List<(string Kind, string Section, string Key, object Value)> AttemptedOperations { get; } = new();

    public void WriteInteger(string section, string key, int value) => Write("int", section, key, value);
    public void WriteBoolean(string section, string key, bool value) => Write("bool", section, key, value);

    public void ResetModifiedState() => ResetCalls++;

    private void Write(string kind, string section, string key, object value)
    {
        var operation = (kind, section, key, value);
        AttemptedOperations.Add(operation);
        if (AttemptedOperations.Count == ThrowOnOperation)
            throw new IOException("injected write failure");
        Operations.Add(operation);
    }
}
