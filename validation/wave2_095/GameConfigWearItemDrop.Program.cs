using GameOfGeeM2.CSharp.M2Engine.Forms;

var host = new Host();
var editor = new GameConfigWearItemDropEditor(host);
var defaults = new GameConfigWearItemDropSettings();
if (defaults.DropUseItem || defaults.DieRedDropUseItemOneRate != 20 || defaults.DieDropUseItemRates.Length != 30 ||
    defaults.DieDropUseItemRates.Any(rate => rate != 30))
    throw new InvalidOperationException("The original global defaults are false, 20, and thirty rates of 30.");
var rates = Enumerable.Range(0, GameConfigWearItemDropSettings.WearItemCount).ToArray();
var settings = new GameConfigWearItemDropSettings { DropUseItem = true, DieRedDropUseItemOneRate = 7, DieDropUseItemRates = rates };

editor.Open(settings);
if (editor.VisibleSliders().Count != 19 || editor.VisibleSliders()[0] != new GameConfigRateSlider(0, 1, 1000, 1) ||
    editor.VisibleSliders()[18] != new GameConfigRateSlider(18, 1, 1000, 18))
    throw new InvalidOperationException("DFM-backed visible range and slider limits differ.");
if (editor.IsDirty || settings.DieDropUseItemRates[0] != 0)
    throw new InvalidOperationException("Opening loads controls without applying change handlers.");

editor.SetRate(4, 333);
if (!editor.IsDirty || settings.DieDropUseItemRates[4] != 333 || editor.SliderText[4] != "333")
    throw new InvalidOperationException("A visible slider change updates text, config and dirty state.");
try
{
    editor.SetRate(19, 1);
    throw new InvalidOperationException("A tag without a visible slider should fail.");
}
catch (ArgumentOutOfRangeException) { }

settings.DieDropUseItemRates[29] = 987;
host.Reset();
editor.Save();
if (editor.IsDirty || host.Writes.Count != 32 || host.Writes[0].Kind != "bool" || host.Writes[0].Key != "DropUseItem" || !Equals(host.Writes[0].Value, true) ||
    host.Writes[1].Kind != "int" || host.Writes[1].Key != "DieRedDropUseItemOneRate" || !Equals(host.Writes[1].Value, 7) ||
    host.Writes[2].Kind != "int" || host.Writes[2].Key != "DieDropUseItemRates0" || !Equals(host.Writes[2].Value, 0) ||
    host.Writes[^1].Kind != "int" || host.Writes[^1].Key != "DieDropUseItemRates29" || !Equals(host.Writes[^1].Value, 987))
    throw new InvalidOperationException("Save order or 30-entry config array differs.");

Console.WriteLine("GameConfig wear-item drop behavior checks passed.");

sealed class Host : IGameConfigWearItemDropHost
{
    public List<(string Kind, string Key, object Value)> Writes { get; } = new();
    public void WriteBool(string section, string key, bool value) => Writes.Add(("bool", key, value));
    public void WriteInteger(string section, string key, int value) => Writes.Add(("int", key, value));
    public void Reset() => Writes.Clear();
}
