using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new Host();
var editor = new ConfigClientEditor(host);
editor.Open();
Check(editor.IsOpen && editor.ActivePageIndex == 0 && host.ModalCount == 1, "Open lifecycle and first tab");
Check(!editor.HasUnsavedConfigChanges && !editor.ProgramUseSaveEnabled, "open-time refresh is not dirty");
Check(editor.BrightnessRows.Select(x => x.Text).SequenceEqual(["0点  日出", "1点  白天", "2点  傍晚", "3点  黑夜"]), "brightness row labels");

Check(editor.SetLiveSetting("boShowFog", true, sendServerConfig: true), "live edit accepted while open");
Check(editor.HasUnsavedConfigChanges && editor.NeedsServerConfig && editor.GameAuxiliarySave2Enabled, "live edit dirties save groups");
host.AllowDiscard = false;
Check(!editor.TryChangePage(1) && editor.ActivePageIndex == 0 && editor.HasUnsavedConfigChanges, "declined discard cancels tab change");
host.AllowDiscard = true;
Check(editor.TryChangePage(1) && editor.ActivePageIndex == 1 && !editor.HasUnsavedConfigChanges, "accepted discard clears dirty state");
Check(editor.SetLiveSetting("secondary", 1, false) && editor.HasUnsavedConfigChanges && !editor.NeedsServerConfig,
    "live edits update the correct dirty state");

Check(editor.AddClientItemName("  Potion  ") == ConfigClientEditResult.Applied, "trimmed item name added");
Check(editor.AddClientItemName("pOTION") == ConfigClientEditResult.DuplicateName, "item duplicate is case insensitive");
Check(editor.AddClientItemName("   ") == ConfigClientEditResult.EmptyName, "empty item rejected");
editor.SelectClientItemName(1);
Check(editor.ItemNameMoveUpEnabled && !editor.ItemNameMoveDownEnabled && editor.MoveClientItemNameUp(), "selected item moves up");
Check(editor.ClientItemNames.SequenceEqual(["Potion", "Elixir"]) && editor.SelectedItemNameIndex == 0, "item order is retained");
Check(editor.DeleteSelectedClientItemName() && editor.ClientItemNames.SequenceEqual(["Elixir"]), "selected item deletion");
editor.SaveClientItemNames();
Check(host.SavedItemNames.SequenceEqual(["Elixir"]) && host.ServerConfigSends == 1, "item list save and server sync");
Check(editor.ClientItemNamesSaveEnabled, "item save does not clear general dirty groups per Delphi handler");

Check(editor.AddSpecialCommand("Open shop", "@shop") == ConfigClientEditResult.Applied, "special command added");
Check(editor.AddSpecialCommand("Alias", "@SHOP") == ConfigClientEditResult.DuplicateCommand, "command uniqueness ignores case");
Check(editor.AddSpecialCommand("", "@other") == ConfigClientEditResult.EmptyCaption, "special command requires caption");
editor.SelectSpecialCommand(0);
Check(editor.ChangeSelectedSpecialCommand("Changed caption", "@SHOP") == ConfigClientEditResult.DuplicateCommand &&
      editor.SpecialCommands[0] == new ConfigClientSpecialCommand("Open shop", "@shop"),
    "case-only command edit is rejected and original command remains unchanged");
editor.SelectSpecialCommand(0);
Check(editor.ChangeSelectedSpecialCommand("Shop", "@shop") == ConfigClientEditResult.Applied, "selected command edited");
Check(editor.AddSpecialCommand("Empty command", "") == ConfigClientEditResult.Applied, "empty command is allowed");
editor.SelectSpecialCommand(0);
Check(editor.DeleteSelectedSpecialCommand(), "selected command deleted");
editor.SaveSpecialCommands();
Check(host.SavedCommands.SequenceEqual([new ConfigClientSpecialCommand("Empty command", "")]), "special commands saved");
Check(!editor.SpecialCommandsSaveEnabled && host.SpecialCommandSends == 1, "special command save resets only its own save button and sends");

editor.SelectBrightnessRow(1);
Check(editor.SelectedBrightness == 1, "brightness row selection");
editor.ChangeSelectedBrightness(3);
Check(editor.BrightnessRows[1].Text == "1点  黑夜" && editor.WeatherSaveEnabled, "brightness selection edits row text");
editor.SaveWeather(viewFog: true);
Check(host.Writes.Contains("bool:Setup:ViewFog:True") && host.Writes.Contains("int:Setup:BrightConfig1:3"), "weather settings persisted");
Check(host.ServerConfigSends == 2 && !editor.WeatherSaveEnabled, "weather save syncs and clears dirty groups");

var programSettings = new Dictionary<string, object>
{
    ["StartGameAuxiliary"] = true,
    ["HomePage"] = "https://example.invalid/",
    ["DBotFuncs0"] = true,
    ["ViewFog"] = true,
    ["GemUpgrade"] = false
};
var firstProgramUseWrite = host.Writes.Count;
editor.SaveProgramUse(programSettings);
Check(host.Writes[firstProgramUseWrite] == "bool:Setup:StartGameAuxiliary:True", "program-use write begins in source order");
Check(host.Writes.Contains("string:Setup:HomePage:https://example.invalid/"), "home page string persisted");
Check(host.Writes.Contains("bool:Setup:DBotFuncs5:False"), "all six DBot flags persisted with absent values false");
Check(host.ServerConfigSends == 3 && !editor.HasUnsavedConfigChanges, "program-use save syncs and resets dirty state");

Console.WriteLine("ConfigClient live-edit, persistence, command, item-order, and brightness checks passed.");

sealed class Host : IConfigClientHost
{
    public bool AllowDiscard { get; set; }
    public int ModalCount { get; private set; }
    public int ServerConfigSends { get; private set; }
    public int SpecialCommandSends { get; private set; }
    public List<string> Writes { get; } = new();
    public string[] SavedItemNames { get; private set; } = [];
    public ConfigClientSpecialCommand[] SavedCommands { get; private set; } = [];
    public void RefreshClientConfigControls() { }
    public bool ConfirmDiscardChanges() => AllowDiscard;
    public void ShowModal() => ModalCount++;
    public void SetLiveConfigValue(string fieldName, object value) { }
    public IReadOnlyList<string> ReadClientItemNames() => ["Elixir"];
    public void SaveClientItemNames(IReadOnlyList<string> names) => SavedItemNames = names.ToArray();
    public IReadOnlyList<ConfigClientSpecialCommand> ReadSpecialCommands() => [];
    public void SaveSpecialCommands(IReadOnlyList<ConfigClientSpecialCommand> commands) => SavedCommands = commands.ToArray();
    public IReadOnlyList<int> ReadBrightnessConfig() => [0, 1, 2, 3];
    public void WriteBool(string section, string key, bool value) => Writes.Add($"bool:{section}:{key}:{value}");
    public void WriteString(string section, string key, string value) => Writes.Add($"string:{section}:{key}:{value}");
    public void WriteInteger(string section, string key, int value) => Writes.Add($"int:{section}:{key}:{value}");
    public void SendServerConfig() => ServerConfigSends++;
    public void SendSpecialCommandList() => SpecialCommandSends++;
}
