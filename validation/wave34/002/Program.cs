using System.Globalization;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ItemDropLimit.pas"));
int loadStart = source.IndexOf("procedure TDropLimitItem.Load", StringComparison.Ordinal);
int removeStart = source.IndexOf("function TDropLimitManager.Remove(", StringComparison.Ordinal);
int loadConfigStart = source.IndexOf("procedure TDropLimitManager.LoadConfig", removeStart, StringComparison.Ordinal);
int lockStart = source.IndexOf("procedure TDropLimitManager.Lock", loadConfigStart, StringComparison.Ordinal);
Check(loadStart >= 0 && removeStart > loadStart && loadConfigStart > removeStart,
    "Delphi Load and Remove source ranges exist");
string loadSource = source[loadStart..removeStart];
int disabledGuard = loadSource.IndexOf("if g_nKey_DropLimitExt = 0 then Exit", StringComparison.Ordinal);
int clearRules = loadSource.IndexOf("Clear;", StringComparison.Ordinal);
Check(disabledGuard >= 0 && clearRules > disabledGuard &&
      loadSource.Contains("StrToIntDef(S2, 0)", StringComparison.Ordinal),
    "Delphi Load exits before clearing when disabled and parses rule fields with StrToIntDef");
string removeSource = source[removeStart..loadConfigStart];
Check(removeSource.Contains("FItems.Delete(Index)", StringComparison.Ordinal) &&
      removeSource.Contains("Item.Free", StringComparison.Ordinal) &&
      removeSource.Contains("FIniFile.ClearSection(ItemName)", StringComparison.Ordinal) &&
      removeSource.Contains("FIniFile.UpdateFile", StringComparison.Ordinal) &&
      !removeSource.Contains("try", StringComparison.OrdinalIgnoreCase),
    "Delphi removes and frees the item before allowing INI persistence errors to propagate");
int iniFree = source.IndexOf("FIniFile.Free", loadConfigStart, StringComparison.Ordinal);
int clearIniReference = source.IndexOf("FIniFile := nil", loadConfigStart, StringComparison.Ordinal);
int openIni = source.IndexOf("TFastIniFile.Create", loadConfigStart, StringComparison.Ordinal);
Check(lockStart > loadConfigStart && iniFree < clearIniReference && clearIniReference < openIni,
    "Delphi clears the disposed INI reference before attempting to reopen it");

string root = Path.Combine(Path.GetTempPath(), "wave34-item-drop-remove-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
var ini = new FailingIni();
var runtime = new FakeRuntime(root, ini);
try
{
    using var manager = new TDropLimitManager(runtime);
    manager.LoadConfig();

    TDropLimitItem retained = manager.AddItem("Retained") ?? throw new InvalidOperationException("Enabled manager rejected item.");
    retained.Add(new TDropItemRule { MapName = "MapA", LimitCount = 4 });
    runtime.DropLimitEnabled = false;
    retained.Load();
    Check(retained.Count == 1 && retained[0]?.LimitCount == 4,
        "Load called after the feature is disabled leaves existing rules intact");
    runtime.DropLimitEnabled = true;

    TDropLimitItem item = manager.AddItem("Sword") ?? throw new InvalidOperationException("Enabled manager rejected item.");

    bool threw = false;
    try { manager.Remove(item); }
    catch (IOException ex) when (ex.Message == "fixture UpdateFile failure") { threw = true; }

    Check(threw, "an INI write failure escapes Remove like the Delphi method");
    Check(manager.Count == 1 && !manager.Search("Sword", out _),
        "the item is already removed before persistence fails");
    Check(runtime.Errors.Count == 0, "Remove does not translate the persistence failure into a log-and-success result");
}
finally
{
    if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
}

string hexRoot = Path.Combine(Path.GetTempPath(), "wave34-item-drop-hex-" + Guid.NewGuid().ToString("N"));
CultureInfo previousCulture = CultureInfo.CurrentCulture;
try
{
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
    var hexRuntime = new FakeRuntime(hexRoot, new HexRuleIni());
    using var manager = new TDropLimitManager(hexRuntime);
    manager.LoadConfig();
    TDropLimitItem parsed = manager[0] ?? throw new InvalidOperationException("Hex rule fixture was not loaded.");
    TDropItemRule rule = parsed[0] ?? throw new InvalidOperationException("Hex rule entry was not parsed.");
    Check(rule.ClearInterval == int.MinValue && rule.LimitCount == 1 && rule.DropedCount == int.MaxValue &&
          rule.DropInterval == -5 && rule.AllDropedCount == 256 && rule.IntervalType == TDropIntervalType.Minute,
        "legacy StrToIntDef fields preserve signed, overflowing Delphi dollar-prefixed hexadecimal values");
    Check(rule.LastClearDate == new DateTime(2025, 1, 1, 12, 34, 56),
        "the date and time fields remain decoded after hexadecimal numeric parsing");
    Check(rule.LastDropTime == DateTime.FromOADate(0.5),
        "nonnumeric date parsing continues to use the current culture decimal separator");
}
finally
{
    CultureInfo.CurrentCulture = previousCulture;
    if (Directory.Exists(hexRoot)) Directory.Delete(hexRoot, recursive: true);
}

string reloadRoot = Path.Combine(Path.GetTempPath(), "wave34-item-drop-reload-" + Guid.NewGuid().ToString("N"));
try
{
    var reloadRuntime = new FakeRuntime(reloadRoot, new FailingIni(failUpdate: false));
    using var manager = new TDropLimitManager(reloadRuntime);
    manager.LoadConfig();
    TDropLimitItem retained = manager.AddItem("Retained") ?? throw new InvalidOperationException("Enabled manager rejected item.");
    reloadRuntime.IniFactory = _ => throw new IOException("fixture INI open failure");

    bool threw = false;
    try { manager.LoadConfig(); }
    catch (IOException ex) when (ex.Message == "fixture INI open failure") { threw = true; }
    Check(threw && manager.Count == 1, "failed reload leaves the prior items in memory");

    retained.Save();
    Check(reloadRuntime.Errors.Count == 0,
        "after reopen failure the disposed INI is not retained and subsequent Save remains silently disabled");
}
finally
{
    if (Directory.Exists(reloadRoot)) Directory.Delete(reloadRoot, recursive: true);
}

Console.WriteLine("ItemDropLimit source-boundary checks passed.");

sealed class FakeRuntime(string root, IDropLimitIni ini) : IDropLimitRuntime
{
    public bool DropLimitEnabled { get; set; } = true;
    public string ConfigDirectory => Path.Combine(root, "config");
    public string LogDirectory => Path.Combine(root, "logs");
    public DateTime Now => new(2025, 1, 1);
    public Encoding LegacyEncoding => Encoding.UTF8;
    public List<string> Errors { get; } = [];
    public Func<string, IDropLimitIni> IniFactory { get; set; } = _ => ini;
    public IDropLimitIni OpenIni(string path) => IniFactory(path);
    public void WriteLogError(string message) => Errors.Add(message);
}

sealed class FailingIni(bool failUpdate = true) : IDropLimitIni
{
    private bool _disposed;
    public IReadOnlyList<string> ReadSections() => Array.Empty<string>();
    public string ReadString(string section, string key, string defaultValue = "") => defaultValue;
    public bool ReadBoolean(string section, string key, bool defaultValue = false) => defaultValue;
    public void WriteString(string section, string key, string value) => ThrowIfDisposed();
    public void WriteBoolean(string section, string key, bool value) => ThrowIfDisposed();
    public void ClearSection(string section) => ThrowIfDisposed();
    public void EraseSection(string section) => ThrowIfDisposed();
    public void UpdateFile()
    {
        ThrowIfDisposed();
        if (failUpdate) throw new IOException("fixture UpdateFile failure");
    }
    public void Dispose() => _disposed = true;
    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(FailingIni));
    }
}

sealed class HexRuleIni : IDropLimitIni
{
    public IReadOnlyList<string> ReadSections() => ["HexItem"];
    public string ReadString(string section, string key, string defaultValue = "") =>
        key == "0" ? "MapA\t  -$80000000\t-$FFFFFFFF\t+$7FFFFFFF\t20250101\t123456\t-$5\t2\t$100\t0,5" : defaultValue;
    public bool ReadBoolean(string section, string key, bool defaultValue = false) => defaultValue;
    public void WriteString(string section, string key, string value) { }
    public void WriteBoolean(string section, string key, bool value) { }
    public void ClearSection(string section) { }
    public void EraseSection(string section) { }
    public void UpdateFile() { }
    public void Dispose() { }
}
