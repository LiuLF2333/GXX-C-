using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

VerifyOrderedSearchAndDelete();
VerifyExternalFailureSkipsTheSourceTail();
Console.WriteLine("Wave7 miClearCacheClick checks passed.");

static void VerifyOrderedSearchAndDelete()
{
    var host = new TestHost
    {
        MirClientPath = "C:\\Mir\\",
        ResourcesDir = "Resources"
    };
    host.Results[("C:\\Mir\\Data\\", "*.cache", false)] = ["direct\\one.cache", "direct\\same.cache"];
    host.Results[("C:\\Mir\\Data\\ui\\", "*.*", true)] = ["ui\\a.cache", "ui\\skip.txt", "ui\\B.CACHE"];
    host.Results[("C:\\Mir\\Data\\books\\", "*.*", true)] = ["books\\book.cache"];
    host.Results[("C:\\Mir\\Data\\minimap\\", "*.*", false)] = ["minimap\\not-cache.bin", "minimap\\map.cache"];
    host.Results[("C:\\Mir\\Map\\", "*.cache", false)] = ["map\\terrain.cache"];
    host.Results[("C:\\Mir\\Wav\\", "*.cache", false)] = ["wav\\sound.cache"];
    host.Results[("C:\\Mir\\Resources\\Data\\", "*.cache", false)] = ["res-data\\one.cache"];
    host.Results[("C:\\Mir\\Resources\\Map\\", "*.cache", false)] = ["res-map\\one.cache"];
    host.Results[("C:\\Mir\\Resources\\Graphics\\", "*.cache", false)] = ["graphics\\one.cache"];
    host.Results[("C:\\Mir\\Resources\\HMapData\\", "*.*", true)] = ["hmap\\one.cache", "hmap\\no.bin"];
    host.Results[("C:\\Mir\\Resources\\Mir3MapData\\", "*.*", true)] = ["mir3\\one.cache"];
    host.DeleteResults["direct\\one.cache"] = true;
    host.DeleteResults["direct\\same.cache"] = false;
    host.DeleteResults["ui\\a.cache"] = true;
    host.DeleteResults["ui\\B.CACHE"] = true;
    host.DeleteResults["books\\book.cache"] = false;
    host.DeleteResults["minimap\\map.cache"] = true;
    host.DeleteResults["map\\terrain.cache"] = false;
    host.DeleteResults["wav\\sound.cache"] = true;
    host.DeleteResults["res-data\\one.cache"] = false;
    host.DeleteResults["res-map\\one.cache"] = true;
    host.DeleteResults["graphics\\one.cache"] = false;
    host.DeleteResults["hmap\\one.cache"] = true;
    host.DeleteResults["mir3\\one.cache"] = true;

    Wave7ClearCacheClick.Execute(host);

    var expectedEnumerations = new (string Directory, string Mask, bool Recursive)[]
    {
        ("C:\\Mir\\Data\\", "*.cache", false),
        ("C:\\Mir\\Data\\ui\\", "*.*", true),
        ("C:\\Mir\\Data\\books\\", "*.*", true),
        ("C:\\Mir\\Data\\minimap\\", "*.*", false),
        ("C:\\Mir\\Map\\", "*.cache", false),
        ("C:\\Mir\\Wav\\", "*.cache", false),
        ("C:\\Mir\\Resources\\Data\\", "*.cache", false),
        ("C:\\Mir\\Resources\\Map\\", "*.cache", false),
        ("C:\\Mir\\Resources\\Graphics\\", "*.cache", false),
        ("C:\\Mir\\Resources\\HMapData\\", "*.*", true),
        ("C:\\Mir\\Resources\\Mir3MapData\\", "*.*", true)
    };
    Check(host.Enumerations.SequenceEqual(expectedEnumerations), "all target folders, masks, and recursion flags preserve source order");

    var expectedFiles = new[]
    {
        "direct\\one.cache", "direct\\same.cache", "ui\\a.cache", "ui\\B.CACHE",
        "books\\book.cache", "minimap\\map.cache", "map\\terrain.cache", "wav\\sound.cache",
        "res-data\\one.cache", "res-map\\one.cache", "graphics\\one.cache", "hmap\\one.cache", "mir3\\one.cache"
    };
    Check(host.DeleteCalls.SequenceEqual(expectedFiles), "direct caches plus filtered recursive results are deleted in encounter order without deduplication");
    Check(host.ProcessCount == 11 + expectedFiles.Length, "message pump runs at the original discovery and per-delete points");
    Check(host.Logs.Count == 10 && host.Logs[^2].Message == "正在删除缓存文件..." &&
          host.Logs[^1].Message == "删除缓存文件完成 [13个文件; 8已删除]",
        "progress and final counts are logged with source strings");
    Check(host.Logs.All(call => call.Level == 0 && call.IncludeTime), "all log calls preserve level/time arguments");
    Check(host.CreatedLists == 2 && host.FreedLists.SequenceEqual([2, 1]), "two lists are freed in reverse creation order on normal completion");
    Check(host.Events.IndexOf("log:正在搜索Data\\...") < host.Events.IndexOf("pump") &&
          host.Events.IndexOf("enumerate:C:\\Mir\\Map\\") < host.Events.IndexOf("log:正在搜索Wav\\..."),
        "log, message pump, and enumeration callback order is preserved");
}

static void VerifyExternalFailureSkipsTheSourceTail()
{
    var host = new TestHost { MirClientPath = "M:\\", ResourcesDir = "" };
    host.ThrowOnEnumeration = 3;
    bool propagated = false;
    try { Wave7ClearCacheClick.Execute(host); }
    catch (InvalidOperationException ex) when (ex.Message == "enumeration failed") { propagated = true; }
    Check(propagated, "enumeration exception propagates unchanged");
    Check(host.FreedLists.Count == 0, "the recovered source has no finally-based list cleanup on an exception");
    Check(!host.Logs.Any(entry => entry.Message.StartsWith("删除缓存文件完成", StringComparison.Ordinal)),
        "an enumeration failure skips deletion summary logging");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class TestList(TestHost owner, int id) : IWave7CachePathList
{
    private readonly List<string> _items = [];
    public int Count => _items.Count;
    public string this[int index] => _items[index];
    public void Add(string value) => _items.Add(value);
    public void Clear() { _items.Clear(); owner.Events.Add($"clear:{id}"); }
    public void Free() { owner.FreedLists.Add(id); owner.Events.Add($"free:{id}"); }
}

sealed class TestHost : IWave7CacheClearHost
{
    public string MirClientPath { get; set; } = string.Empty;
    public string ResourcesDir { get; set; } = string.Empty;
    public Dictionary<(string Directory, string Mask, bool Recursive), string[]> Results { get; } = [];
    public Dictionary<string, bool> DeleteResults { get; } = [];
    public List<(string Directory, string Mask, bool Recursive)> Enumerations { get; } = [];
    public List<(string Message, int Level, bool IncludeTime)> Logs { get; } = [];
    public List<string> DeleteCalls { get; } = [];
    public List<int> FreedLists { get; } = [];
    public List<string> Events { get; } = [];
    public int CreatedLists { get; private set; }
    public int ProcessCount { get; private set; }
    public int ThrowOnEnumeration { get; set; } = -1;

    public string IncludeTrailingPathDelimiter(string path)
    {
        Events.Add("include-delimiter");
        return path.Length == 0 || path[^1] is not ('\\' or '/') ? path + "\\" : path;
    }

    public IWave7CachePathList CreateStringList()
    {
        CreatedLists++;
        Events.Add($"create:{CreatedLists}");
        return new TestList(this, CreatedLists);
    }

    public void Log(string message, int level, bool includeTime)
    {
        Logs.Add((message, level, includeTime));
        Events.Add("log:" + message);
    }

    public void ProcessMessages() { ProcessCount++; Events.Add("pump"); }

    public void Enumerate(string directory, string mask, bool recursive, IWave7CachePathList destination)
    {
        Enumerations.Add((directory, mask, recursive));
        Events.Add("enumerate:" + directory);
        if (Enumerations.Count == ThrowOnEnumeration) throw new InvalidOperationException("enumeration failed");
        if (Results.TryGetValue((directory, mask, recursive), out var rows))
            foreach (string row in rows) destination.Add(row);
    }

    public string ExtractFileExt(string path)
    {
        int separator = Math.Max(path.LastIndexOf('\\'), path.LastIndexOf('/'));
        int dot = path.LastIndexOf('.');
        return dot > separator ? path[dot..] : string.Empty;
    }

    public int CompareText(string left, string right) => StringComparer.OrdinalIgnoreCase.Compare(left, right);

    public bool DeleteFile(string path)
    {
        DeleteCalls.Add(path);
        Events.Add("delete:" + path);
        return DeleteResults.TryGetValue(path, out bool deleted) && deleted;
    }
}

