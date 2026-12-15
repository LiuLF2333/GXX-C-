using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new RecordingHost(true);
Wave7_024_LogIpDataCheckboxPolicy.OnClick(host);
Check(host.Events.SequenceEqual(new[]
{
    "read:true", "ip:true",
    "read:true", "file-type:true",
    "read:true", "image-type:true",
    "read:true", "index-type:true",
    "read:true", "filter-file:true",
    "settings:true"
}), "reads and five enable assignments must follow Delphi order, then enable settings unconditionally");

var changing = new RecordingHost(true);
changing.OnSet = name => { if (name == "ip") changing.Checked = false; };
Wave7_024_LogIpDataCheckboxPolicy.OnClick(changing);
Check(changing.Events.SequenceEqual(new[]
{
    "read:true", "ip:true",
    "read:false", "file-type:false",
    "read:false", "image-type:false",
    "read:false", "index-type:false",
    "read:false", "filter-file:false",
    "settings:true"
}), "the Checked property is read separately for each assignment, not cached");

var failure = new RecordingHost(true) { ThrowOnSet = "image-type" };
bool propagated = false;
try { Wave7_024_LogIpDataCheckboxPolicy.OnClick(failure); }
catch (InvalidOperationException ex) when (ex.Message == "setter:image-type") { propagated = true; }
Check(propagated, "setter exception propagates unchanged");
Check(failure.Events.SequenceEqual(new[]
{
    "read:true", "ip:true", "read:true", "file-type:true", "read:true", "image-type:true"
}), "failure stops later assignments, with no finally-side effects");

Console.WriteLine("Wave7_024 LogIP checkbox policy checks passed.");

sealed class RecordingHost(bool initialChecked) : ILogIpDataCheckboxHost
{
    public bool Checked { get; set; } = initialChecked;
    public List<string> Events { get; } = [];
    public string? ThrowOnSet { get; set; }
    public Action<string>? OnSet { get; set; }

    public bool ReadLogIpDataChecked()
    {
        Events.Add($"read:{Checked.ToString().ToLowerInvariant()}");
        return Checked;
    }

    public void SetLogDataIpEnabled(bool enabled) => Set("ip", enabled);
    public void SetLogDataFileTypeEnabled(bool enabled) => Set("file-type", enabled);
    public void SetLogDataImageTypeEnabled(bool enabled) => Set("image-type", enabled);
    public void SetLogDataIndexTypeEnabled(bool enabled) => Set("index-type", enabled);
    public void SetLogDataFilterFileEnabled(bool enabled) => Set("filter-file", enabled);
    public void SetSettingsButtonEnabled(bool enabled) => Set("settings", enabled);

    private void Set(string name, bool enabled)
    {
        Events.Add($"{name}:{enabled.ToString().ToLowerInvariant()}");
        OnSet?.Invoke(name);
        if (ThrowOnSet == name) throw new InvalidOperationException($"setter:{name}");
    }
}
