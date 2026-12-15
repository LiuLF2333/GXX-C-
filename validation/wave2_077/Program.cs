using GameOfGeeM2.CSharp.MicroServer;

internal static class Program
{
    private static void Main()
    {
        var db = new MemoryIni();
        var factory = new Factory(db);
        using var manager = new ProtectFileManager("C:\\Update", factory);
        if (manager.IniFileName != Path.Combine("C:\\Update", "ProtectFile.ini")) throw new Exception("INI filename");
        manager.Lock();
        ProtectFile? b = manager.Add("bbb.dat");
        ProtectFile? a = manager.Add("aaa.dat");
        ProtectFile? duplicate = manager.Add("AAA.DAT");
        if (b is null || a is null || duplicate is not null) throw new Exception("sorted add and duplicate");
        if (manager.Items(0).Name != "aaa.dat" || manager.Items(1).Name != "bbb.dat") throw new Exception("sorted list");
        if (!a.AddIndex(22) || !a.AddIndex(11) || a.AddIndex(22)) throw new Exception("unique sorted indexes");
        if (!a.Indexes.SequenceEqual(new[] { 11, 22 })) throw new Exception("index sort");
        a.DelIndex(11);
        if (!a.Indexes.SequenceEqual(new[] { 22 })) throw new Exception("index delete");
        manager.Unlock();

        db.Values["unrelated"] = new Dictionary<string, string> { ["keep?"] = "no" };
        manager.Save();
        if (!db.Values.ContainsKey("setup") || db.Values["setup"]["count"] != "2" || db.Values["setup"]["file001"] != "aaa.dat") throw new Exception("setup persistence");
        if (db.Values["file001"]["1"] != "22" || db.Values.ContainsKey("file002")) throw new Exception("index section shape");
        if (db.Values.ContainsKey("unrelated")) throw new Exception("save erases all sections");
        manager.Clear();
        manager.Load();
        if (manager.Count != 2 || manager.Items(0).Name != "aaa.dat" || !manager.Items(0).Indexes.SequenceEqual(new[] { 22 })) throw new Exception("load roundtrip");

        // Missing file deliberately leaves the existing list unchanged.
        factory.Exists = false;
        manager.Clear();
        manager.Add("preserved.dat");
        manager.Load();
        if (manager.Count != 1 || manager.Items(0).Name != "preserved.dat") throw new Exception("missing-file load preserves list");
        if (!ProtectFileManager.TryStrToInt(" $2A ", out int hex) || hex != 42 || ProtectFileManager.TryStrToInt("nope", out _)) throw new Exception("TryStrToInt");
        Console.WriteLine("ProtectFileManager checks passed");
    }

    private sealed class Factory(MemoryIni ini) : IProtectFileIniFactory
    {
        public bool Exists { get; set; } = true;
        public bool FileExists(string path) => Exists;
        public IProtectFileIni Open(string path) => ini;
    }

    private sealed class MemoryIni : IProtectFileIni
    {
        public Dictionary<string, Dictionary<string, string>> Values { get; } = new(StringComparer.OrdinalIgnoreCase);
        public IReadOnlyList<string> ReadSections() => Values.Keys.ToArray();
        public void EraseSection(string section) => Values.Remove(section);
        public int ReadInteger(string section, string key, int defaultValue) => Values.TryGetValue(section, out var values) && values.TryGetValue(key, out string? value) && int.TryParse(value, out int result) ? result : defaultValue;
        public string ReadString(string section, string key, string defaultValue) => Values.TryGetValue(section, out var values) && values.TryGetValue(key, out string? value) ? value : defaultValue;
        public IReadOnlyList<KeyValuePair<string, string>> ReadSectionValues(string section) => Values.TryGetValue(section, out var values) ? values.ToArray() : Array.Empty<KeyValuePair<string, string>>();
        public void WriteInteger(string section, string key, int value) => WriteString(section, key, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        public void WriteString(string section, string key, string value)
        {
            if (!Values.TryGetValue(section, out var values)) Values[section] = values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            values[key] = value;
        }
        public void Dispose() { }
    }
}




