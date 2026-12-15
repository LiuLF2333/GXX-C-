using GameOfGeeM2.CSharp.M2Engine.Forms;
using System.Windows.Forms;

ApplicationConfiguration.Initialize();
var loaded = new FakePlugin("loaded", false, "菜单1\n\t菜单子项");
var system = new FakePlugin("sys", true, "");
var host = new FakeHost(new[]
{
    new PlugManagerEntry(0, "missing.dll", null),
    new PlugManagerEntry(1, "loaded.dll", loaded),
    new PlugManagerEntry(2, "system.dll", system)
});
using var form = new TFrmPlugManager(host);
if (form.ClientSize.Width != 699 || form.ClientSize.Height != 449) throw new Exception("DFM client dimensions");
if (form.PluginList.Items.Count != 3 || form.PluginList.Items[0].SubItems[1].Text != "missing.dll") throw new Exception("configured list");
form.FocusPlugin(null);
if (form.LoadButton.Enabled || form.UnloadButton.Enabled) throw new Exception("no-selection actions should be disabled");
form.FocusPlugin(0);
if (!form.LoadButton.Enabled || form.UnloadButton.Enabled) throw new Exception("unloaded row actions");
host.NextLoad = new FakePlugin("loaded dynamically", false, "新菜单");
if (!form.LoadSelectedPlugin()) throw new Exception("load should install plugin");
IPlugManagerPlugin loadedDynamically = host.Entries[0].Plugin!;
if (host.SetCalls[^1].Index != 0 || !ReferenceEquals(host.SetCalls[^1].Plugin, loadedDynamically)) throw new Exception("plugin slot writeback after load");
if (!form.UnloadButton.Enabled || !form.PluginInfo.Text.Contains("新菜单")) throw new Exception("newly loaded plugin detail refresh");
if (!form.UnloadSelectedPlugin() || !host.Removed.SequenceEqual(new[] { loadedDynamically }) || !((FakePlugin)loadedDynamically).Disposed) throw new Exception("new plugin unload");
if (host.SetCalls[^1].Plugin is not null || !form.LoadButton.Enabled) throw new Exception("clear plugin slot after unload");
host.NextLoad = null;
if (form.LoadSelectedPlugin()) throw new Exception("failed load must stay unloaded");
if (host.SetCalls[^1].Index != 0 || host.SetCalls[^1].Plugin is not null) throw new Exception("plugin slot writeback on failed load");
form.FocusPlugin(1);
if (form.LoadButton.Enabled || !form.UnloadButton.Enabled) throw new Exception("loaded row actions");
if (!form.PluginInfo.Text.Contains("菜单1")) throw new Exception("registered menus");
if (!form.PluginInfo.Text.Contains("自定义NPC检测命令:") || !form.PluginInfo.Text.Contains("COND_A")) throw new Exception("condition command section");
if (!form.PluginInfo.Text.Contains("自定义NPC执行命令:") || !form.PluginInfo.Text.Contains("ACT_A")) throw new Exception("action command section");
if (form.UnloadSelectedPlugin() is false || !host.Removed.Contains(loaded) || !loaded.Disposed) throw new Exception("unload order/lifetime");
if (host.SetCalls[^1].Plugin is not null || !form.LoadButton.Enabled || form.UnloadButton.Enabled) throw new Exception("unloaded state");
form.FocusPlugin(2);
if (form.UnloadButton.Enabled || form.LoadButton.Enabled) throw new Exception("system plugin protections");
if (form.UnloadSelectedPlugin()) throw new Exception("system plugin cannot unload");
Console.WriteLine("PlugManager behavior checks passed.");

sealed class FakePlugin(string description, bool systemDefined, string menus) : IPlugManagerPlugin
{
    public string Description { get; } = description;
    public bool IsSystemDefined { get; } = systemDefined;
    public bool Disposed { get; private set; }
    public string GetRegisteredMenus() => menus;
    public void Dispose() => Disposed = true;
}

sealed class FakeHost : IPlugManagerHost
{
    public FakeHost(IEnumerable<PlugManagerEntry> entries) => Entries = entries.ToList();
    public List<PlugManagerEntry> Entries { get; }
    public List<(int Index, IPlugManagerPlugin? Plugin)> SetCalls { get; } = new();
    public List<IPlugManagerPlugin> Removed { get; } = new();
    public IPlugManagerPlugin? NextLoad { get; set; }
    public IReadOnlyList<PlugManagerEntry> GetConfiguredPlugins() => Entries;
    public IPlugManagerPlugin? LoadPlugin(int configuredIndex) => NextLoad;
    public void SetConfiguredPlugin(int configuredIndex, IPlugManagerPlugin? plugin)
    {
        SetCalls.Add((configuredIndex, plugin));
        Entries[configuredIndex].Plugin = plugin;
    }
    public void Remove(IPlugManagerPlugin plugin) => Removed.Add(plugin);
    public string GetHookConditionCommandList(IPlugManagerPlugin plugin) => "COND_A\nCOND_B";
    public string GetHookActionCommandList(IPlugManagerPlugin plugin) => "ACT_A";
}


