using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var empty = new RecordingHost("");
TFrmMainEdtResourcesDirChange.Execute(sender: null, empty);
Check(empty.ResourcesChanged, "The changed flag is set.");
Check(empty.ResourcesDirectoryName == "Resources", "Only empty input defaults to Resources.");
Check(empty.Candidates.SequenceEqual(new[]
{
    "Data", "Map", "Wav", "登陆器目录", "Resources",
    "Resources\\Data", "Resources\\Map", "Resources\\Wav"
}), "Default candidate sequence and Chinese label match Delphi.");
Check(empty.Trace.SequenceEqual(new[]
{
    "changed:true", "read-text", "clear",
    "add:Data", "add:Map", "add:Wav", "add:登陆器目录", "add:Resources",
    "add:Resources\\Data", "add:Resources\\Map", "add:Resources\\Wav",
    "set-resource-dir:Resources"
}), "Host side effects preserve source order.");

var ordinary = new RecordingHost("Assets");
TFrmMainEdtResourcesDirChange.Execute(new object(), ordinary);
Check(ordinary.Candidates.SequenceEqual(new[]
{
    "Data", "Map", "Wav", "登陆器目录", "Assets",
    "Assets\\Data", "Assets\\Map", "Assets\\Wav"
}), "Non-empty paths are appended without normalization.");
Check(ordinary.ResourcesDirectoryName == "Assets", "Global resource name receives original text.");

var whitespace = new RecordingHost("  ");
TFrmMainEdtResourcesDirChange.Execute(sender: null, whitespace);
Check(whitespace.ResourcesDirectoryName == "  ", "Whitespace is not trimmed.");
Check(whitespace.Candidates[5] == "  \\Data", "Whitespace input is concatenated literally.");

var trailingSlash = new RecordingHost("Assets\\");
TFrmMainEdtResourcesDirChange.Execute(sender: null, trailingSlash);
Check(trailingSlash.Candidates[5] == "Assets\\\\Data", "Existing trailing separators are not collapsed.");

Console.WriteLine("TFrmMain.edtResourcesDirChange fragment checks passed.");

sealed class RecordingHost(string editText) : IMainResourcesDirectoryChangeHost
{
    public bool ResourcesChanged { get; private set; }
    public string ResourcesDirectoryName { get; private set; } = "";
    public List<string> Candidates { get; } = new();
    public List<string> Trace { get; } = new();

    public void SetResourcesChanged(bool value)
    {
        Trace.Add($"changed:{value.ToString().ToLowerInvariant()}");
        ResourcesChanged = value;
    }

    public string GetResourcesDirectoryEditText()
    {
        Trace.Add("read-text");
        return editText;
    }

    public void ClearClientSaveDirectoryCandidates()
    {
        Trace.Add("clear");
        Candidates.Clear();
    }

    public void AddClientSaveDirectoryCandidate(string value)
    {
        Trace.Add($"add:{value}");
        Candidates.Add(value);
    }

    public void SetResourcesDirectoryName(string value)
    {
        Trace.Add($"set-resource-dir:{value}");
        ResourcesDirectoryName = value;
    }
}
