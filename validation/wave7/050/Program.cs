using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var item = new Context("10.0.0.1");
var host = new RecordingHost { ActiveIndex = 1, Active = ["a", "10.0.0.1", "c"], SelectedObject = item };
object sender = new();
Wave7_038_ActiveAddToPermanentBlock.OnClick(sender, host);
Check(host.Calls.SequenceEqual(["index:1", "index:1", "count:3", "index:1", "ip:1", "confirm", "append", "add-permanent", "index:1", "object:1", "object-ip", "compare", "disconnect", "refresh", "persist"]),
    "selected-item guards, confirmation, append, disconnect and persistence are source ordered");
Check(host.Title == "确认信息 - 10.0.0.1" && host.Message == Wave7_038_ActiveAddToPermanentBlock.ConfirmationMessage,
    "confirmation carries the exact source message and selected IP");
Check(ReferenceEquals(host.RefreshedSender, sender), "refresh receives the original event sender");

var invalidNegative = new RecordingHost { ActiveIndex = -1, Active = ["x"] };
Wave7_038_ActiveAddToPermanentBlock.OnClick(null, invalidNegative);
Check(invalidNegative.Calls.SequenceEqual(["index:-1"]), "negative selection exits before count or other access");
var invalidHigh = new RecordingHost { ActiveIndex = 2, Active = ["x"] };
Wave7_038_ActiveAddToPermanentBlock.OnClick(null, invalidHigh);
Check(invalidHigh.Calls.SequenceEqual(["index:2", "index:2", "count:1"]), "selection at Count exits before item lookup");

var rejected = new RecordingHost { ActiveIndex = 0, Active = ["x"], Confirm = false };
Wave7_038_ActiveAddToPermanentBlock.OnClick(null, rejected);
Check(rejected.Calls[^1] == "confirm" && rejected.Calls.All(c => c is not ("append" or "add-permanent" or "persist")),
    "cancel performs no list mutation, refresh, disconnect or persistence");

var nonMatching = new RecordingHost { ActiveIndex = 0, Active = ["a"], SelectedObject = new Context("b") };
Wave7_038_ActiveAddToPermanentBlock.OnClick(null, nonMatching);
Check(!nonMatching.Calls.Contains("disconnect"), "connection is disconnected only when object IP matches selected IP");

var invalidObject = new RecordingHost { ActiveIndex = 0, Active = ["a"], SelectedObject = null };
bool nullDereferencePropagated = false;
try { Wave7_038_ActiveAddToPermanentBlock.OnClick(null, invalidObject); }
catch (InvalidOperationException ex) when (ex.Message == "null object IP") { nullDereferencePropagated = true; }
Check(nullDereferencePropagated && invalidObject.Calls.Contains("append") && invalidObject.Calls.Contains("add-permanent") &&
      !invalidObject.Calls.Contains("refresh"), "object IP access failure propagates after both list mutations and before refresh");

var saveFailure = new RecordingHost { ActiveIndex = 0, Active = ["a"], SelectedObject = new Context("other"), PersistException = new IOException("save") };
bool savePropagated = false;
try { Wave7_038_ActiveAddToPermanentBlock.OnClick(null, saveFailure); }
catch (IOException ex) when (ex.Message == "save") { savePropagated = true; }
Check(savePropagated && saveFailure.Calls.TakeLast(2).SequenceEqual(["refresh", "persist"]),
    "refresh happens before persistence and persistence exceptions propagate");

Console.WriteLine("Wave7 permanent block item click checks passed.");

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed record Context(string Ip);

sealed class RecordingHost : IWave7PermanentBlockHost
{
    public int ActiveIndex { get; init; }
    public IReadOnlyList<string> Active { get; init; } = [];
    public object? SelectedObject { get; init; }
    public bool Confirm { get; init; } = true;
    public Exception? PersistException { get; init; }
    public List<string> Calls { get; } = [];
    public string? Message { get; private set; }
    public string? Title { get; private set; }
    public object? RefreshedSender { get; private set; }
    public int ReadActiveItemIndex() { Calls.Add($"index:{ActiveIndex}"); return ActiveIndex; }
    public int ReadActiveCount() { Calls.Add($"count:{Active.Count}"); return Active.Count; }
    public string ReadActiveIp(int index) { Calls.Add($"ip:{index}"); return Active[index]; }
    public bool ConfirmPermanentBlock(string message, string title) { Calls.Add("confirm"); Message = message; Title = title; return Confirm; }
    public void AppendBlockList(string ip) { Calls.Add("append"); }
    public void AddPermanentAddress(string ip) { Calls.Add("add-permanent"); }
    public object? ReadActiveObject(int index) { Calls.Add($"object:{index}"); return SelectedObject; }
    public string ReadObjectIp(object? item) { Calls.Add("object-ip"); return item is Context context ? context.Ip : throw new InvalidOperationException("null object IP"); }
    public int CompareText(string left, string right) { Calls.Add("compare"); return StringComparer.OrdinalIgnoreCase.Compare(left, right); }
    public void Disconnect(object? item) { Calls.Add("disconnect"); }
    public void RefreshActiveList(object? sender) { Calls.Add("refresh"); RefreshedSender = sender; }
    public void PersistPermanentBlockList() { Calls.Add("persist"); if (PersistException is not null) throw PersistException; }
}
