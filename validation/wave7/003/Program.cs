using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

static void Sequence<T>(IEnumerable<T> expected, IEnumerable<T> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]");
}

// Empty tree exits before ending an edit or allocating a dialog.
var empty = new FakeHost([], null);
Check(!LoadPakPasswordsHandler.Execute(empty), "empty tree reports no changed passwords");
Check(empty.Events.Count == 0 && empty.DialogCreateCount == 0, "empty tree has no side effects");

// Cancellation frees only the outer dialog and skips list creation, invalidation, and save enabling.
var canceledDialog = new FakeDialog(executeResult: false);
var canceled = new FakeHost([new Node("x.pak")], null) { Dialog = canceledDialog };
Check(!LoadPakPasswordsHandler.Execute(canceled), "cancel returns unchanged");
Sequence(["end-edit", "create-dialog", "title", "filter", "execute", "dialog-dispose"], canceled.Events,
    "cancel order and disposal");
Check(canceled.LoadCount == 0 && canceled.InvalidateCount == 0 && canceled.EnableSaveCount == 0,
    "cancel does not construct lines or update the view");
Check(canceledDialog.SeenTitle == LoadPakPasswordsHandler.DialogTitle &&
      canceledDialog.SeenFilter == LoadPakPasswordsHandler.DialogFilter && canceledDialog.SeenHandle == 0x1234,
    "dialog strings and owner handle match Delphi");

// First case-insensitive basename match wins even when invalid; a later duplicate is not attempted.
var n1 = new Node(@"C:\packs\Alpha.PAK");
var n2 = new Node("folder/beta.pak");
var n3 = new Node("gamma.pak");
var rows = new RecordingLines([
    @"C:\export\alpha.pak|wrong",
    "ALPHA.PAK|later-valid",
    "folder/BETA.PAK|  secret|tail ",
    "gamma.pak|"
]);
var successful = new FakeHost([n1, n2, n3], rows)
{
    Dialog = new FakeDialog(executeResult: true),
    PasswordResults = new Dictionary<(string Path, string Password), bool>
    {
        [(n1.Path, "wrong")] = false,
        [(n2.Path, "  secret|tail ")] = true,
        [(n3.Path, "GEEM2")] = true
    }
};
Check(LoadPakPasswordsHandler.Execute(successful), "valid passwords mark the operation changed");
Check(successful.Verifications.Count == 3, "one match maximum is attempted per node");
Sequence([(n1.Path, "wrong"), (n2.Path, "  secret|tail "), (n3.Path, "GEEM2")],
    successful.Verifications, "first match, exact password suffix, and default password");
Check(n1.Password is null && n1.ValidationFlag == 0, "bad first password leaves its node untouched");
Check(n2.Password == "  secret|tail " && n2.ValidationFlag == 1, "valid password preserves spaces and later delimiters");
Check(n3.Password == "GEEM2" && n3.ValidationFlag == 1, "empty password uses the literal default");
Check(successful.Lines!.CountReads == 3, "for-loop upper bound is read once per node");
Check(successful.FirstIncludeHidden == false && successful.NextIncludeHidden.All(v => v == false),
    "tree iteration excludes hidden nodes");
Check(successful.InvalidateCount == 1 && successful.EnableSaveCount == 1,
    "normal completion invalidates and enables save only after successful assignments");
Check(successful.Lines.DisposeCount == 1 && successful.Dialog!.DisposeCount == 1,
    "line list and dialog are both released");
Check(successful.Events.IndexOf("lines-dispose") < successful.Events.IndexOf("dialog-dispose"),
    "inner TStringList is freed before outer dialog");

// A matching row with a rejected password still invalidates the tree, but does not enable Save.
var rejectedNode = new Node("only.pak");
var rejected = new FakeHost([rejectedNode], new RecordingLines(["only.pak|bad"]))
{
    Dialog = new FakeDialog(executeResult: true),
    PasswordResults = new Dictionary<(string Path, string Password), bool> { [(rejectedNode.Path, "bad")] = false }
};
Check(!LoadPakPasswordsHandler.Execute(rejected), "no validated passwords returns unchanged");
Check(rejected.InvalidateCount == 1 && rejected.EnableSaveCount == 0,
    "unmatched or rejected entries still invalidate, but do not enable save");

// Exceptions preserve Delphi finally cleanup order and skip post-try invalidation.
var loadFailure = new FakeHost([new Node("x.pak")], null)
{
    Dialog = new FakeDialog(executeResult: true),
    LoadException = new IOException("load failed")
};
bool propagated = false;
try { LoadPakPasswordsHandler.Execute(loadFailure); }
catch (IOException ex) when (ex.Message == "load failed") { propagated = true; }
Check(propagated, "file loading exception propagates unchanged");
Check(loadFailure.Dialog!.DisposeCount == 1 && loadFailure.InvalidateCount == 0,
    "dialog is disposed and invalidation is skipped when list loading throws");

Check(LoadPakPasswordsHandler.ExtractFileName(@"D:\\a\\b.pak") == "b.pak" &&
      LoadPakPasswordsHandler.ExtractFileName("/a/b.pak") == "b.pak" &&
      LoadPakPasswordsHandler.ExtractFileName("bare.pak") == "bare.pak",
    "file name extraction handles Delphi path separators");

Console.WriteLine("Wave7 MicroServer load-password handler checks passed.");

sealed class Node(string path)
{
    public string Path { get; } = path;
    public string? Password { get; set; }
    public byte ValidationFlag { get; set; }
}

sealed class FakeDialog(bool executeResult) : IPakPasswordImportDialog
{
    public string? SeenTitle { get; private set; }
    public string? SeenFilter { get; private set; }
    public nint SeenHandle { get; private set; }
    public int DisposeCount { get; private set; }
    public string Title { set { SeenTitle = value; } }
    public string Filter { set { SeenFilter = value; } }
    public string FileName => "pak.txt";
    public bool Execute(nint ownerHandle) { SeenHandle = ownerHandle; return executeResult; }
    public void Dispose() => DisposeCount++;
}

sealed class RecordingLines(IReadOnlyList<string> rows) : IPakPasswordImportLines
{
    public int CountReads { get; private set; }
    public int DisposeCount { get; private set; }
    public int Count { get { CountReads++; return rows.Count; } }
    public string GetLine(int index) => rows[index];
    public void Dispose() => DisposeCount++;
}

sealed class FakeHost : IPakPasswordImportHost
{
    private readonly IReadOnlyList<Node> _nodes;
    private readonly RecordingLines? _providedLines;
    private int _nextIndex;

    public FakeHost(IReadOnlyList<Node> nodes, RecordingLines? lines)
    {
        _nodes = nodes;
        _providedLines = lines;
        Lines = lines;
    }
    public List<string> Events { get; } = [];
    public FakeDialog? Dialog { get; set; }
    public RecordingLines? Lines { get; private set; }
    public Exception? LoadException { get; set; }
    public int DialogCreateCount { get; private set; }
    public int LoadCount { get; private set; }
    public int InvalidateCount { get; private set; }
    public int EnableSaveCount { get; private set; }
    public bool? FirstIncludeHidden { get; private set; }
    public List<bool> NextIncludeHidden { get; } = [];
    public List<(string Path, string Password)> Verifications { get; } = [];
    public Dictionary<(string Path, string Password), bool> PasswordResults { get; set; } = [];
    public int RootNodeCount => _nodes.Count;
    public nint OwnerHandle => 0x1234;

    public void EndEditNode() => Events.Add("end-edit");
    public IPakPasswordImportDialog CreateOpenDialog()
    {
        DialogCreateCount++;
        Events.Add("create-dialog");
        var dialog = Dialog ?? new FakeDialog(executeResult: false);
        Dialog = dialog;
        return new RecordingDialog(dialog, Events);
    }
    public IPakPasswordImportLines LoadTextLines(string path)
    {
        LoadCount++;
        Events.Add("load-lines");
        if (LoadException is not null) throw LoadException;
        Lines ??= _providedLines ?? throw new InvalidOperationException("No lines supplied");
        return new RecordingLineView(Lines, Events);
    }
    public object? GetFirstNode(bool includeHidden)
    {
        FirstIncludeHidden = includeHidden;
        _nextIndex = 0;
        Events.Add("first-node");
        return _nodes.Count == 0 ? null : _nodes[_nextIndex++];
    }
    public object? GetNextNode(object node, bool includeHidden)
    {
        NextIncludeHidden.Add(includeHidden);
        Events.Add("next-node");
        return _nextIndex < _nodes.Count ? _nodes[_nextIndex++] : null;
    }
    public string GetArchivePath(object node) => ((Node)node).Path;
    public bool DelphiCompareTextEquals(string left, string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    public bool VerifyPakPassword(string archivePath, string password)
    {
        Events.Add("verify");
        Verifications.Add((archivePath, password));
        return PasswordResults.TryGetValue((archivePath, password), out bool valid) && valid;
    }
    public void SetNodePassword(object node, string password) => ((Node)node).Password = password;
    public void SetNodeValidationFlag(object node, byte value) => ((Node)node).ValidationFlag = value;
    public void InvalidatePakTree() { InvalidateCount++; Events.Add("invalidate"); }
    public void EnableSaveButton() { EnableSaveCount++; Events.Add("enable-save"); }

    private sealed class RecordingDialog(FakeDialog inner, List<string> events) : IPakPasswordImportDialog
    {
        public string Title { set { events.Add("title"); inner.Title = value; } }
        public string Filter { set { events.Add("filter"); inner.Filter = value; } }
        public string FileName => inner.FileName;
        public bool Execute(nint ownerHandle) { events.Add("execute"); return inner.Execute(ownerHandle); }
        public void Dispose() { events.Add("dialog-dispose"); inner.Dispose(); }
    }

    private sealed class RecordingLineView(RecordingLines inner, List<string> events) : IPakPasswordImportLines
    {
        public int Count => inner.Count;
        public string GetLine(int index) => inner.GetLine(index);
        public void Dispose() { events.Add("lines-dispose"); inner.Dispose(); }
    }
}


