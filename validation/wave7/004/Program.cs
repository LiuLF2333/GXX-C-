using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var rows = new[]
{
    new MicroPakPasswordRow("a.pak", "plainA", "stale"),
    new MicroPakPasswordRow("b.pak", "", "cipherB"),
    new MicroPakPasswordRow("c.pak", "", ""),
    new MicroPakPasswordRow("d.pak", "", "brokenCipher"),
    new MicroPakPasswordRow("e.pak", "explode", "")
};
var host = new FakeHost(rows) { AppPath = "C:\\Game" };
host.LineList.Events = host.Events;
host.Encrypt = (plain, key) => plain == "explode" ? throw new IOException("encode") : key == "CHINA" ? "enc:" + plain : throw new InvalidOperationException("key");
host.Decrypt = (cipher, key) => cipher == "brokenCipher"
    ? throw new FormatException("bad cipher")
    : key == "CHINA" ? "dec:" + cipher : throw new InvalidOperationException("key");
host.Check = (name, plain) => name switch
{
    "a.pak" => plain == "plainA",
    "b.pak" => plain == "dec:cipherB",
    _ => plain == "GEEM2"
};

MicroServerPakPasswordSavePolicy.Save(host);
Check(host.Events[0] == "end-edit" && host.Events[1] == "dictionary-clear" && host.Events[2] == "list-create",
    "end current edit, clear the dictionary, and create TStringList in source order");
Check(host.Flags.SequenceEqual(new byte[] { 1, 1, 1, 1, 1 }), "each row writes one byte password validity result");
Check(host.Dictionary.SequenceEqual(new[]
{
    new KeyValuePair<string, string>("a.pak", "enc:plainA"),
    new KeyValuePair<string, string>("b.pak", "cipherB"),
    new KeyValuePair<string, string>("c.pak", ""),
    new KeyValuePair<string, string>("d.pak", "brokenCipher"),
    new KeyValuePair<string, string>("e.pak", "")
}), "dictionary is rewritten for every row, including empty and failed password cases");
Check(host.LineList.Lines.SequenceEqual(new[] { "a.pak|enc:plainA", "b.pak|cipherB", "d.pak|brokenCipher" }),
    "only non-empty ciphertexts become filename|cipher lines");
Check(host.LineList.SavedPath == "C:\\Gamepak.txt", "path concatenates app path and pak.txt without separator normalization");
Check(host.LineList.FreeCount == 1 && host.Invalidated && host.SaveButtonEnabled == false,
    "normal completion saves, frees, invalidates, then disables save");
Check(host.TransformCalls.SequenceEqual(new[] { "encrypt:plainA:CHINA", "decrypt:cipherB:CHINA", "decrypt:brokenCipher:CHINA", "encrypt:explode:CHINA" }),
    "transform choice and order follow plain-first, else-cipher behavior");
Check(host.Events.IndexOf("list-save:C:\\Gamepak.txt") < host.Events.IndexOf("list-free") &&
      host.Events.IndexOf("list-free") < host.Events.IndexOf("invalidate") &&
      host.Events.IndexOf("invalidate") < host.Events.IndexOf("button:false"),
    "save/free/invalidate/button order");

var failing = new FakeHost([new MicroPakPasswordRow("only.pak", "x", "")]) { AppPath = "root/" };
failing.LineList.Events = failing.Events;
failing.LineList.SaveFailure = new IOException("disk full");
bool propagated = false;
try { MicroServerPakPasswordSavePolicy.Save(failing); }
catch (IOException ex) when (ex.Message == "disk full") { propagated = true; }
Check(propagated, "file save failure propagates unchanged");
Check(failing.LineList.FreeCount == 0 && !failing.Invalidated && failing.SaveButtonEnabled,
    "save failure skips free, invalidate, and button disable (source has no finally)");

var startFailure = new FakeHost(rows) { AppPath = "", EndEditFailure = new InvalidOperationException("end") };
bool endPropagated = false;
try { MicroServerPakPasswordSavePolicy.Save(startFailure); }
catch (InvalidOperationException ex) when (ex.Message == "end") { endPropagated = true; }
Check(endPropagated && !startFailure.DictionaryCleared && startFailure.CreateListCalls == 0,
    "EndEditNode exception aborts before dictionary clear and list creation");

Console.WriteLine("MicroServer btnSaveClick checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost(IReadOnlyList<MicroPakPasswordRow> rows) : IMicroServerPakPasswordSaveHost
{
    private int _index = -1;
    public string AppPath { get; set; } = "";
    public Func<string, string, string> Encrypt { get; set; } = (_, _) => "";
    public Func<string, string, string> Decrypt { get; set; } = (_, _) => "";
    public Func<string, string, bool> Check { get; set; } = (_, _) => false;
    public Exception? EndEditFailure { get; set; }
    public List<string> Events { get; } = [];
    public List<string> TransformCalls { get; } = [];
    public List<KeyValuePair<string, string>> Dictionary { get; } = [];
    public List<byte> Flags { get; } = [];
    public FakeLineList LineList { get; } = new();
    public bool DictionaryCleared { get; private set; }
    public bool Invalidated { get; private set; }
    public bool SaveButtonEnabled { get; private set; } = true;
    public int CreateListCalls { get; private set; }

    public void EndEditNode() { Events.Add("end-edit"); if (EndEditFailure is not null) throw EndEditFailure; }
    public void ClearSharedPasswordDictionary() { DictionaryCleared = true; Dictionary.Clear(); Events.Add("dictionary-clear"); }
    public IMicroServerPakPasswordLineList CreateLineList() { CreateListCalls++; Events.Add("list-create"); return LineList; }
    public object? GetFirstNode(bool includeHidden) { CheckFlag(includeHidden); _index = 0; Events.Add($"first:{includeHidden}"); return _index < rows.Count ? _index : null; }
    public object? GetNextNode(object node, bool includeHidden) { CheckFlag(includeHidden); Events.Add($"next:{node}:{includeHidden}"); _index = Convert.ToInt32(node) + 1; return _index < rows.Count ? _index : null; }
    public MicroPakPasswordRow GetNodeData(object node) => rows[Convert.ToInt32(node)];
    public string EncryptPassword(string plainPassword, string key) { TransformCalls.Add($"encrypt:{plainPassword}:{key}"); return Encrypt(plainPassword, key); }
    public string DecryptPassword(string cipherPassword, string key) { TransformCalls.Add($"decrypt:{cipherPassword}:{key}"); return Decrypt(cipherPassword, key); }
    public bool CheckPakPassword(string fileName, string plainPassword) => Check(fileName, plainPassword);
    public void SetNodePasswordCheckFlag(object node, byte flag) => Flags.Add(flag);
    public void SetSharedPassword(string fileName, string cipherPassword) => Dictionary.Add(new(fileName, cipherPassword));
    public void InvalidatePakTree() { Invalidated = true; Events.Add("invalidate"); }
    public void SetSaveButtonEnabled(bool enabled) { SaveButtonEnabled = enabled; Events.Add($"button:{enabled.ToString().ToLowerInvariant()}"); }
    private static void CheckFlag(bool includeHidden) { if (includeHidden) throw new InvalidOperationException("expected GetFirst/GetNext(false)"); }
}

sealed class FakeLineList : IMicroServerPakPasswordLineList
{
    public List<string> Lines { get; } = [];
    public List<string>? Events { get; set; }
    public string? SavedPath { get; private set; }
    public int FreeCount { get; private set; }
    public Exception? SaveFailure { get; set; }
    public void Add(string line) => Lines.Add(line);
    public void SaveToFile(string path) { SavedPath = path; Events?.Add($"list-save:{path}"); if (SaveFailure is not null) throw SaveFailure; }
    public void Free() { FreeCount++; Events?.Add("list-free"); }
}

