using GameOfGeeM2.CSharp.M2Engine.Forms;
using System.Windows.Forms;

Application.SetHighDpiMode(HighDpiMode.SystemAware);
Application.EnableVisualStyles();
Application.SetCompatibleTextRenderingDefault(false);
var host = new FakeHost();
var dialog = new ItemSetController(host);
host.OnModal = current =>
{
    if (!current.IsOpened || current.IsModified || current.BasicSaveEnabled)
        throw new Exception("Open should load values and clear dirty buttons.");
    if (host.Reads < 900)
        throw new Exception("Open did not read scalar values and full new ability matrix.");

    if (!current.ChangeControl("EditItemExpRate", 9) || !Equals(host.Config["nItemExpRate"], 9))
        throw new Exception("Scalar edit did not update global config immediately.");
    if (!current.BasicSaveEnabled || !current.AddedValuesSaveEnabled || !current.UnknownItemsSaveEnabled || !current.NewAbilitiesSaveEnabled)
        throw new Exception("A change should enable all four save buttons.");
    current.Save(ItemSetSaveGroup.Basic);
    if (!host.Writes.Any(x => x.Key == "ItemExpRate" && x.Value == 9 && !x.IsBool))
        throw new Exception("Basic save mapping failed.");
    if (host.Writes.Single(x => x.Key == "GroupRecallTime").Value != 17)
        throw new Exception("Legacy GroupRecallTime mapping was not preserved.");
    if (host.ServerSends != 0)
        throw new Exception("Normal setting changes must not request a server config refresh.");

    current.ChangeControl("seItemFluteStoneCount", 4);
    current.Save(ItemSetSaveGroup.AddedValues);
    if (host.ServerSends != 0 || !current.ServerConfigPending)
        throw new Exception("Server refresh must remain pending until Basic or NewAbilities save.");
    current.Save(ItemSetSaveGroup.Basic);
    if (host.ServerSends != 1 || current.ServerConfigPending)
        throw new Exception("Basic save must flush pending server refresh.");

    current.SelectNewAbilityType(24);
    if (!current.ChangeNewAbilityAttribute(25, true))
        throw new Exception("Selected new-ability attribute should accept edits.");
    current.ChangeNewAbilityValue("AddValueMaxLimit2", 22);
    current.Save(ItemSetSaveGroup.NewAbilities);
    if (host.Writes.Count(x => x.Key.StartsWith("ItemNewAbil", StringComparison.Ordinal) && x.Key.Contains('-', StringComparison.Ordinal)) != 650)
        throw new Exception("New ability save should emit all 25 x 26 attribute booleans.");
    if (host.Writes.Count(x => x.Key.StartsWith("ItemNewAbilAddRate", StringComparison.Ordinal)) != 25)
        throw new Exception("New ability save should emit each type's numeric values.");
    if (!Equals(host.Config["ItemNewAbil[24][25]"], true) || !Equals(host.Config["ItemNewAbilAddValueMaxLimit2[24]"], 22))
        throw new Exception("New ability values were not written to their selected config slot.");

    var enabled = Enumerable.Repeat(true, 26).ToArray();
    current.ChangeNewAbilityAttributeEnablement(true, enabled);
    if (enabled.Take(25).Any(x => x) || !enabled[^1])
        throw new Exception("Random-one attribute must disable the other 25 attributes only.");

    current.SelectNewAbilityType(-1);
    if (current.ChangeNewAbilityAttribute(0, true) || host.Warnings != 1)
        throw new Exception("Missing equipment type should prompt and reject change.");

    var form = current.CreateForm();
    if (form.ClientSize.Width != 478 || form.ClientSize.Height != 367 || form.Controls.OfType<TabControl>().Single().TabPages.Count != 4)
        throw new Exception("WinForms form layout groups changed.");
    form.Dispose();
};
dialog.Open();
if (dialog.IsOpened || host.ModalCount != 1)
    throw new Exception("Open should return from the modal host and close the dialog state.");
Console.WriteLine("ItemSet compatibility checks passed.");

sealed class FakeHost : IItemSetHost
{
    public readonly Dictionary<string, object> Config = new(StringComparer.Ordinal);
    public readonly List<(string Key, int Value, bool IsBool)> Writes = new();
    public Action<ItemSetController>? OnModal;
    public int ModalCount;
    public int Reads;
    public int ServerSends;
    public int Warnings;
    public object? ReadConfigField(string fieldName)
    {
        Reads++;
        if (Config.TryGetValue(fieldName, out var value)) return value;
        if (fieldName == "nAttackPosionRate") return 17;
        if (fieldName.StartsWith("ItemNewAbil[", StringComparison.Ordinal)) return false;
        return fieldName.StartsWith("bo", StringComparison.Ordinal) ? false : 0;
    }
    public void WriteConfigField(string fieldName, object value) => Config[fieldName] = value;
    public void WriteSetupInteger(string key, int value) => Writes.Add((key, value, false));
    public void WriteSetupBoolean(string key, bool value) => Writes.Add((key, value ? 1 : 0, true));
    public void SendServerConfig() => ServerSends++;
    public void ShowWarning(string message, string caption) => Warnings++;
    public void ShowModal(ItemSetController dialog) { ModalCount++; OnModal?.Invoke(dialog); }
}
