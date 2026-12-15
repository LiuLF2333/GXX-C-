using GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

var events = new List<string>();
ViewFileListModalPolicy.Execute(new FakeFactory(events));
Check(events.SequenceEqual(["create:nil-owner", "show-modal", "free"]),
    "successful click constructs with nil owner, displays modally, then frees");

events.Clear();
var modalFailure = new FakeFactory(events) { ShowFailure = new InvalidOperationException("modal") };
try { ViewFileListModalPolicy.Execute(modalFailure); throw new Exception("expected modal failure"); }
catch (InvalidOperationException ex) when (ex.Message == "modal") { }
Check(events.SequenceEqual(["create:nil-owner", "show-modal", "free"]),
    "form is freed when modal display throws");

events.Clear();
var constructorFailure = new FakeFactory(events) { CreateFailure = new InvalidOperationException("create") };
try { ViewFileListModalPolicy.Execute(constructorFailure); throw new Exception("expected constructor failure"); }
catch (InvalidOperationException ex) when (ex.Message == "create") { }
Check(events.SequenceEqual(["create:nil-owner"]),
    "failed constructor propagates before the try/finally and is not freed");

events.Clear();
var disposeFailure = new FakeFactory(events)
{
    ShowFailure = new InvalidOperationException("modal"),
    DisposeFailure = new InvalidOperationException("dispose")
};
string? observed = null;
try { ViewFileListModalPolicy.Execute(disposeFailure); }
catch (InvalidOperationException ex) { observed = ex.Message; }
Check(observed == "dispose", "dispose exception masks a pending modal exception");
Check(events.SequenceEqual(["create:nil-owner", "show-modal", "free"]),
    "free runs during exception unwinding and its exception masks the modal exception");

Console.WriteLine("Wave7 view-file-list modal lifecycle checks passed.");

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed class FakeFactory(List<string> events) : IFileListModalFactory
{
    public Exception? CreateFailure { get; init; }
    public Exception? ShowFailure { get; init; }
    public Exception? DisposeFailure { get; init; }

    public IFileListModalForm CreateWithNilOwner()
    {
        events.Add("create:nil-owner");
        if (CreateFailure is not null) throw CreateFailure;
        return new FakeForm(events, ShowFailure, DisposeFailure);
    }
}

sealed class FakeForm(List<string> events, Exception? showFailure, Exception? disposeFailure) : IFileListModalForm
{
    public void ShowModal()
    {
        events.Add("show-modal");
        if (showFailure is not null) throw showFailure;
    }

    public void Dispose()
    {
        events.Add("free");
        if (disposeFailure is not null) throw disposeFailure;
    }
}
