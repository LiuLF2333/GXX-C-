using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

VerifySaveOrderStatusesAndData();
VerifyPakSaveFailureStopsLaterWork();
VerifyMemoSaveFailureStopsLaterWork();
Console.WriteLine("MakeGameLogin fragment 012 checks passed.");

static void VerifySaveOrderStatusesAndData()
{
    var host = new FakeHost
    {
        ExistingFiles = new HashSet<string>(["ok.pak", "bad.pak"], StringComparer.Ordinal),
        ValidPakPasswords = new HashSet<(string, string)>([("ok.pak", "GEEM2")])
    };
    Add(host.MemoWilLines, "", "  ", "\t\r", "wil-a", "\twil-b ", "\u00A0");
    Add(host.MemoWzlLines, "wzl-a", "  ", "wzl-b");
    Add(host.MemoDataLines, "data-a", " \r\n ", "data-b");
    Add(host.MemoMapLines, "map-a", "\t", "map-b");
    Add(host.MemoWavLines, "wav-a", "", "wav-b");
    host.GridRows.Add(["index", "file", "password", "status"]);
    host.GridRows.Add(["0", "ok.pak", "", "old"]);
    host.GridRows.Add(["1", "bad.pak", "secret", "old"]);
    host.GridRows.Add(["2", "missing.pak", "", "old"]);
    host.GridRows.Add(["3", "", "ignored", "old"]);

    TFrmFilesDlg_ButtonSaveClick.Execute(host);

    Check(host.Saves.Select(x => x.Path).SequenceEqual([
        "rules/Wil.txt", "rules/Wzl.txt", "rules/Pak.txt", "rules/Data.txt", "rules/Map.txt", "rules/Wav.txt"]),
        "save path and file order");
    Check(host.Saves[0].Lines.SequenceEqual(["wil-a", "\twil-b ", "\u00A0"]),
        "Wil blank-line removal uses Delphi Trim ASCII boundary");
    Check(host.Saves[1].Lines.SequenceEqual(["wzl-a", "wzl-b"]), "Wzl blank-line removal");
    Check(host.Saves[2].Lines.SequenceEqual([
        "ok.pak|GEEM2", "bad.pak|secret", "missing.pak|"]), "Pak defaults only on successful validation");
    Check(host.Saves[3].Lines.SequenceEqual(["data-a", "data-b"]), "Data rows");
    Check(host.Saves[4].Lines.SequenceEqual(["map-a", "map-b"]), "Map rows");
    Check(host.Saves[5].Lines.SequenceEqual(["wav-a", "wav-b"]), "Wav rows");
    Check(host.SharedPakList.SequenceEqual(host.Saves[2].Lines), "shared Pak buffer replaced before extra-config reload");
    Check(host.GridRows[1][3] == "√密码正确", "valid empty password gets success status");
    Check(host.GridRows[2][3] == "×密码错误！！", "bad password status");
    Check(host.GridRows[3][3] == "×文件不存在", "missing file status");
    Check(host.GridRows[4][3] == "old", "empty path row is skipped entirely");
    Check(host.Events.SequenceEqual([
        "save:rules/Wil.txt", "save:rules/Wzl.txt", "exists:ok.pak", "pak:ok.pak:GEEM2", "cell:3:1:√密码正确",
        "exists:bad.pak", "pak:bad.pak:secret", "cell:3:2:×密码错误！！",
        "exists:missing.pak", "cell:3:3:×文件不存在", "client-list:2", "save:rules/Pak.txt", "extra",
        "save:rules/Data.txt", "save:rules/Map.txt", "save:rules/Wav.txt", "message:保存成功！"]),
        "observable event order");
}

static void VerifyPakSaveFailureStopsLaterWork()
{
    var host = new FakeHost { ThrowOnSavePath = "rules/Pak.txt" };
    Add(host.MemoWilLines, "wil");
    Add(host.MemoWzlLines, "wzl");
    Add(host.MemoDataLines, "data");
    host.GridRows.Add(["index", "file", "password", "status"]);
    host.GridRows.Add(["0", "new.pak", "", "old"]);
    host.ExistingFiles.Add("new.pak");
    host.ValidPakPasswords.Add(("new.pak", "GEEM2"));

    Expect<IOException>(() => TFrmFilesDlg_ButtonSaveClick.Execute(host), "Pak.txt save error propagates");
    Check(host.SharedPakList.SequenceEqual(["new.pak|GEEM2"]), "shared Pak list changes before its file save");
    Check(host.Events.Contains("save:rules/Wil.txt") && host.Events.Contains("save:rules/Wzl.txt"), "earlier memo saves remain");
    Check(!host.Events.Contains("extra") && !host.Events.Contains("save:rules/Data.txt") &&
          !host.Events.Any(x => x.StartsWith("message:", StringComparison.Ordinal)),
        "Pak save failure prevents reload, later files, and success message");
}

static void VerifyMemoSaveFailureStopsLaterWork()
{
    var host = new FakeHost { ThrowOnSavePath = "rules/Wzl.txt" };
    Add(host.MemoWilLines, "", " wil ");
    Add(host.MemoWzlLines, "  ", "wzl");
    host.MemoDataLines.Add("data");
    Expect<IOException>(() => TFrmFilesDlg_ButtonSaveClick.Execute(host), "Wzl save error propagates");
    Check(host.MemoWilLines.SequenceEqual([" wil "]), "earlier source memo was mutated by blank removal");
    Check(host.MemoWzlLines.SequenceEqual(["wzl"]), "failing source memo is mutated before SaveToFile");
    Check(host.Saves.Count == 1 && host.Saves[0].Path == "rules/Wil.txt", "failed file is not recorded as saved");
    Check(!host.Events.Contains("client-list:2") && !host.Events.Contains("extra"), "Pak processing has not started yet");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Add(IList<string> list, params string[] values)
{
    foreach (string value in values) list.Add(value);
}

static void Expect<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException("Expected " + typeof(T).Name + ": " + message);
}

sealed class FakeHost : ITFrmFilesDlgButtonSaveClickHost
{
    public sealed record Save(string Path, string[] Lines);

    public string RuleDirectoryPrefix => "rules/";
    public IList<string> MemoWilLines { get; } = new List<string>();
    public IList<string> MemoWzlLines { get; } = new List<string>();
    public IList<string> MemoDataLines { get; } = new List<string>();
    public IList<string> MemoMapLines { get; } = new List<string>();
    public IList<string> MemoWavLines { get; } = new List<string>();
    public List<List<string>> GridRows { get; } = [];
    public List<string> SharedPakList { get; } = [];
    public HashSet<string> ExistingFiles { get; set; } = new(StringComparer.Ordinal);
    public HashSet<(string File, string Password)> ValidPakPasswords { get; set; } = [];
    public List<Save> Saves { get; } = [];
    public List<string> Events { get; } = [];
    public string? ThrowOnSavePath { get; set; }
    public int PakGridRowCount => GridRows.Count;

    public string GetPakGridCell(int column, int row) => GridRows[row][column];
    public void SetPakGridCell(int column, int row, string value)
    {
        GridRows[row][column] = value;
        Events.Add($"cell:{column}:{row}:{value}");
    }
    public IList<string> ClientFileList(int index)
    {
        Events.Add("client-list:" + index);
        if (index != 2) throw new ArgumentOutOfRangeException(nameof(index));
        return SharedPakList;
    }
    public bool FileExists(string fileName)
    {
        Events.Add("exists:" + fileName);
        return ExistingFiles.Contains(fileName);
    }
    public bool IsPakFile(string fileName, string password)
    {
        Events.Add("pak:" + fileName + ":" + password);
        return ValidPakPasswords.Contains((fileName, password));
    }
    public void SaveLines(string fileName, IReadOnlyList<string> lines)
    {
        Events.Add("save:" + fileName);
        if (fileName == ThrowOnSavePath) throw new IOException("save failed: " + fileName);
        Saves.Add(new Save(fileName, lines.ToArray()));
    }
    public void SaveExtraConfig() => Events.Add("extra");
    public void ShowMessage(string message) => Events.Add("message:" + message);
}
