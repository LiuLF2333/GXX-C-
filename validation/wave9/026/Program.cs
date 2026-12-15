using GameOfGeeM2.CSharp.M2Engine.Forms;

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmPlugManager.pas"));
string csharp = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmPlugManager.cs"));
string delphiHelper = Extract(delphi, "procedure TFrmPlugManager.RefreshPlugInfo", "procedure TFrmPlugManager.vstPlugBeforeItemErase");
string csharpHelper = Extract(csharp, "public void RefreshPluginInfo", "private void PopulateList");

Check(!delphiHelper.Contains("mmoPlugInfo.Clear", StringComparison.Ordinal),
    "Delphi RefreshPlugInfo appends and does not clear the memo");
Check(!csharpHelper.Contains("_info.Clear()", StringComparison.Ordinal),
    "staged RefreshPluginInfo appends and does not clear the memo");
Check(csharpHelper.Contains("_info.AppendText(details + Environment.NewLine)", StringComparison.Ordinal),
    "staged RefreshPluginInfo writes generated details by appending");

var menuPlugin = new FakePlugin("plugin description", "menu entry");
var host = new FakeHost("condition", "action");
using var form = new TFrmPlugManager(host);
form.PluginInfo.Text = "existing memo content";
form.RefreshPluginInfo(menuPlugin);
string expectedFirstAppend = JoinSections(
    "existing memo content", "plugin description", BlankLines(), Separator(), "注册菜单:", "menu entry",
    BlankLines(), Separator(), "自定义NPC检测命令:", "condition", BlankLines(), Separator(), "自定义NPC执行命令:", "action");
expectedFirstAppend += Environment.NewLine;
Check(form.PluginInfo.Text == expectedFirstAppend,
    "RefreshPluginInfo appends all populated sections to existing text in Delphi order");

form.RefreshPluginInfo(new FakePlugin("second description", string.Empty));
string expectedSecondAppend = expectedFirstAppend + JoinSections(
    "second description", BlankLines(), Separator(), "自定义NPC检测命令:", "condition",
    BlankLines(), Separator(), "自定义NPC执行命令:", "action") + Environment.NewLine;
Check(form.PluginInfo.Text == expectedSecondAppend,
    "repeated RefreshPluginInfo preserves earlier text and appends a new plugin description");

var sparseHost = new FakeHost(string.Empty, "sparse action");
using var sparseForm = new TFrmPlugManager(sparseHost);
sparseForm.PluginInfo.Text = "seed";
sparseForm.RefreshPluginInfo(new FakePlugin("sparse description", string.Empty));
Check(sparseForm.PluginInfo.Text == JoinSections("seed", "sparse description", BlankLines(), Separator(), "自定义NPC执行命令:", "sparse action") + Environment.NewLine,
    "empty plugin sections are skipped independently");

var loadPlugin = new FakePlugin("loaded description", "loaded menu");
var configuredEntry = new PlugManagerEntry(0, "configured", null);
var loadHost = new FakeHost("", "", [configuredEntry], loadPlugin);
using var loadForm = new TFrmPlugManager(loadHost);
loadForm.FocusPlugin(0);
Check(loadForm.LoadSelectedPlugin(), "configured unloaded plugin loads successfully");
string loadedDetails = JoinSections("loaded description", BlankLines(), Separator(), "注册菜单:", "loaded menu") + Environment.NewLine;
Check(loadForm.PluginInfo.Text == loadedDetails,
    "load handler clears via UpdateSelection and appends the newly loaded plugin details once");

Console.WriteLine("Wave9/026 PlugInfo append compatibility checks passed.");

static string Separator() => "--------------------------------------------------------------";
static string BlankLines() => Environment.NewLine + Environment.NewLine;

static string JoinSections(params string[] values) => string.Join(Environment.NewLine, values);

static string Extract(string source, string startMarker, string endMarker)
{
    int start = source.IndexOf(startMarker, StringComparison.Ordinal);
    int end = source.IndexOf(endMarker, start + startMarker.Length, StringComparison.Ordinal);
    Check(start >= 0 && end > start, $"source contains helper markers: {startMarker}");
    return source[start..end];
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakePlugin(string description, string menus) : IPlugManagerPlugin
{
    public string Description { get; } = description;
    public bool IsSystemDefined => false;
    public string GetRegisteredMenus() => menus;
    public void Dispose() { }
}

sealed class FakeHost(
    string conditions,
    string actions,
    IReadOnlyList<PlugManagerEntry>? entries = null,
    IPlugManagerPlugin? pluginToLoad = null) : IPlugManagerHost
{
    private readonly IReadOnlyList<PlugManagerEntry> _entries = entries ?? Array.Empty<PlugManagerEntry>();
    public IReadOnlyList<PlugManagerEntry> GetConfiguredPlugins() => _entries;
    public IPlugManagerPlugin? LoadPlugin(int configuredIndex) => pluginToLoad;
    public void SetConfiguredPlugin(int configuredIndex, IPlugManagerPlugin? plugin)
    {
        PlugManagerEntry entry = _entries.Single(item => item.Id == configuredIndex);
        entry.Plugin = plugin;
    }
    public void Remove(IPlugManagerPlugin plugin) { }
    public string GetHookConditionCommandList(IPlugManagerPlugin plugin) => conditions;
    public string GetHookActionCommandList(IPlugManagerPlugin plugin) => actions;
}
