using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var log = new List<string>();
var expected = new EditLink();
var host = new RecordingHost(log) { Created = expected };
FileListCreateEditorHandler.CreateEditor(new object(), new object(), 123, host, out IPropertyEditLink? result);
Check(ReferenceEquals(result, expected), "the exact host-created TPropertyEditLink interface is assigned");
Check(log.SequenceEqual(["create"]), "sender, node, and column are ignored; exactly one constructor runs");

var nilHost = new RecordingHost(new List<string>()) { Created = null };
FileListCreateEditorHandler.CreateEditor(null, null, -1, nilHost, out result);
Check(result is null, "a nil Delphi constructor result remains nil in the out interface");

var failure = new InvalidOperationException("constructor failed");
var failingHost = new RecordingHost(new List<string>()) { Failure = failure };
result = expected;
bool propagated = false;
try { FileListCreateEditorHandler.CreateEditor(null, null, 0, failingHost, out result); }
catch (InvalidOperationException ex) when (ReferenceEquals(ex, failure)) { propagated = true; }
Check(propagated, "constructor exception propagates unchanged");
Check(result is null, "out interface is cleared before constructor failure");
Check(failingHost.Events.SequenceEqual(["create"]), "failed construction is attempted exactly once");

result = expected;
bool nullHostRejected = false;
try { FileListCreateEditorHandler.CreateEditor(null, null, 0, null!, out result); }
catch (ArgumentNullException ex) when (ex.ParamName == "host") { nullHostRejected = true; }
Check(nullHostRejected && result is null, "host adapter failure is explicit after out initialization");

Console.WriteLine("TFrmFileList.vstPakCreateEditor checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class EditLink : IPropertyEditLink;

sealed class RecordingHost(List<string> events) : IFileListEditLinkHost
{
    public IPropertyEditLink? Created { get; set; }
    public Exception? Failure { get; set; }
    public List<string> Events => events;

    public IPropertyEditLink? CreatePropertyEditLink()
    {
        events.Add("create");
        if (Failure is not null) throw Failure;
        return Created;
    }
}
