using GameOfGeeM2.CSharp.MicroServer;
using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// Modal cancellation performs no manager, list, refresh, or dirty-state operations.
var host = new FakeHost { PromptProtectFileResult = false };
ProtectFileCommands.Dispatch(ProtectFileCommand.AddProtectFile, host);
Seq(["prompt-file:"], host.Events, "cancel exits before any manager or UI mutation");
Check(host.PromptedProtectFile == string.Empty, "protect-file prompt starts with empty S_File");

// Add duplicate still closes the explicit manager update before the message and exits before UI changes.
host = new FakeHost { PromptProtectFileResult = true, FileName = "Data\\Foo.PAK", Duplicate = true };
ProtectFileCommands.Dispatch(ProtectFileCommand.AddProtectFile, host);
Seq(["prompt-file:", "manager-begin", "manager-add:Data\\Foo.PAK", "manager-end", "message:" + ProtectFileCommands.DuplicateMessage], host.Events,
    "duplicate add preserves lock/message order and early exit");

// Successful add inserts the same object in the list, refreshes button state, then marks settings dirty.
host = new FakeHost { PromptProtectFileResult = true, FileName = "foo.wzl", AddedProtectFile = new ProtectFile("foo.wzl") };
ProtectFileCommands.Dispatch(ProtectFileCommand.AddProtectFile, host);
Seq(["prompt-file:", "manager-begin", "manager-add:foo.wzl", "manager-end", "file-row-add:foo.wzl", "refresh", "settings:True"], host.Events,
    "successful add ordering");
Check(ReferenceEquals(host.LastRowObject, host.AddedProtectFile), "list row owns the manager record identity");

// Protect-file deletion reads the selected row object, frees/removes it under manager update,
// then re-reads ItemIndex for TStrings.Delete; it clears the image list but does not refresh buttons.
var protectRecord = new ProtectFile("remove.me");
host = new FakeHost { ProtectObjects = [null, null, protectRecord], ProtectSelectionReads = new Queue<int>([2, 2, 1]) };
ProtectFileCommands.Dispatch(ProtectFileCommand.DeleteProtectFile, host);
Seq(["file-index:2", "file-index:2", "file-object:2", "manager-begin", "manager-remove:remove.me", "manager-end", "file-index:1", "file-row-delete:1", "index-rows-clear", "settings:True"], host.Events,
    "delete uses a second selected-index read and omits button refresh");

// Clear protect files always clears both list controls after manager clear, then refreshes and dirties.
host = new FakeHost();
ProtectFileCommands.Dispatch(ProtectFileCommand.ClearProtectFiles, host);
Seq(["manager-begin", "manager-clear-files", "manager-end", "file-rows-clear", "index-rows-clear", "refresh", "settings:True"], host.Events,
    "clear-protect branch ordering");

// Adding image indexes narrows NativeInt to Integer for the manager but displays the full NativeInt.
protectRecord = new ProtectFile("with.indexes");
host = new FakeHost
{
    ProtectObjects = [protectRecord],
    PromptIndexesResult = true,
    PromptIndexes = [5, 5, unchecked((nint)4294967297L)]
};
ProtectFileCommands.Dispatch(ProtectFileCommand.AddImageIndexes, host);
Seq(["file-index:0", "file-index:0", "file-object:0", "prompt-indexes:with.indexes", "manager-begin", "index-add:5", "index-row-add:5", "index-add:5", "index-add:1", "index-row-add:4294967297", "manager-end", "refresh", "settings:True"], host.Events,
    "add-image-index dedupes per manager result and preserves NativeInt display versus Integer call narrowing");
Check(host.IndexRows.SequenceEqual(["5", "4294967297"]), "only indexes reported newly added are displayed");

// Deleting an image index reads its selected string, StrToIntDef-falls back to -1,
// removes the UI row at a second ItemIndex read, then refreshes and marks dirty.
protectRecord = new ProtectFile("with.bad.index");
host = new FakeHost
{
    ProtectObjects = [protectRecord],
    ImageSelectionReads = new Queue<int>([0, 0, 1]),
    IndexRows = ["not-an-integer"]
};
ProtectFileCommands.Dispatch(ProtectFileCommand.DeleteImageIndex, host);
Seq(["file-index:0", "file-index:0", "file-object:0", "image-index:0", "image-index:0", "image-text:0", "manager-begin", "index-delete:-1", "manager-end", "image-index:1", "index-row-delete:1", "refresh", "settings:True"], host.Events,
    "invalid displayed index still calls manager delete with StrToIntDef fallback before deleting selected UI row");

// Clearing image indexes is conditional on both a selected file and a nonempty right list.
protectRecord = new ProtectFile("has.indexes");
host = new FakeHost { ProtectObjects = [protectRecord], ImageCount = 0 };
ProtectFileCommands.Dispatch(ProtectFileCommand.ClearImageIndexes, host);
Seq(["file-index:0", "file-index:0", "file-object:0", "image-count:0"], host.Events, "empty image list short-circuits before manager lock");
host = new FakeHost { ProtectObjects = [protectRecord], ImageCount = 2 };
ProtectFileCommands.Dispatch(ProtectFileCommand.ClearImageIndexes, host);
Seq(["file-index:0", "file-index:0", "file-object:0", "image-count:2", "manager-begin", "index-clear", "manager-end", "index-rows-clear", "refresh", "settings:True"], host.Events,
    "clear-image-index ordering");

// A manager exception propagates and, because Delphi uses no finally, does not call EndUpdate.
host = new FakeHost { PromptProtectFileResult = true, FileName = "throws.pak", ThrowOnAdd = true };
bool propagated = false;
try { ProtectFileCommands.Dispatch(ProtectFileCommand.AddProtectFile, host); }
catch (ApplicationException ex) when (ex.Message == "manager add") { propagated = true; }
Check(propagated, "manager add error propagates unchanged");
Seq(["prompt-file:", "manager-begin", "manager-add:throws.pak"], host.Events, "exception stops source sequence without synthesized finally");

Console.WriteLine("Wave 7 protect-file command checks passed.");

static void Seq(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: expected [{string.Join(",", expected)}], got [{string.Join(",", actual)}]");
}

sealed class FakeHost : IProtectFileCommandHost
{
    public List<string> Events { get; } = [];
    public string FileName { get; set; } = string.Empty;
    public bool PromptProtectFileResult { get; set; }
    public string PromptedProtectFile { get; private set; } = "unset";
    public bool PromptIndexesResult { get; set; }
    public nint[] PromptIndexes { get; set; } = [];
    public int ImageCount { get; set; }
    public bool Duplicate { get; set; }
    public bool ThrowOnAdd { get; set; }
    public ProtectFile? AddedProtectFile { get; set; }
    public object? LastRowObject { get; private set; }
    public List<string> IndexRows { get; set; } = [];
    public List<object?> ProtectObjects { get; set; } = [];
    public Queue<int> ProtectSelectionReads { get; set; } = new([0]);
    public Queue<int> ImageSelectionReads { get; set; } = new([0]);
    private int _lastProtectSelection;
    private int _lastImageSelection;
    public int ProtectFileItemIndex { get { if (ProtectSelectionReads.Count > 0) _lastProtectSelection = ProtectSelectionReads.Dequeue(); Events.Add($"file-index:{_lastProtectSelection}"); return _lastProtectSelection; } }
    public int ImageIndexItemIndex { get { if (ImageSelectionReads.Count > 0) _lastImageSelection = ImageSelectionReads.Dequeue(); Events.Add($"image-index:{_lastImageSelection}"); return _lastImageSelection; } }
    public int ImageIndexCount { get { Events.Add($"image-count:{ImageCount}"); return ImageCount; } }
    public object? GetProtectFileObject(int index) { Events.Add($"file-object:{index}"); return ProtectObjects.ElementAtOrDefault(index); }
    public string GetImageIndexText(int index) { Events.Add($"image-text:{index}"); return IndexRows.ElementAtOrDefault(index) ?? string.Empty; }
    public bool TryPromptProtectFile(ref string fileName)
    {
        PromptedProtectFile = fileName;
        Events.Add("prompt-file:");
        if (PromptProtectFileResult) fileName = FileName;
        return PromptProtectFileResult;
    }
    public bool TryPromptImageIndexes(string protectFileName, ref nint[] indexes)
    {
        Events.Add("prompt-indexes:" + protectFileName);
        if (PromptIndexesResult) indexes = PromptIndexes;
        return PromptIndexesResult;
    }
    public void BeginManagerUpdate() => Events.Add("manager-begin");
    public void EndManagerUpdate() => Events.Add("manager-end");
    public ProtectFile? AddProtectFile(string name)
    {
        Events.Add("manager-add:" + name);
        if (ThrowOnAdd) throw new ApplicationException("manager add");
        return Duplicate ? null : AddedProtectFile;
    }
    public void RemoveProtectFile(ProtectFile? protectFile) => Events.Add("manager-remove:" + (protectFile?.Name ?? "<nil>"));
    public void ClearProtectFiles() => Events.Add("manager-clear-files");
    public bool AddImageIndex(ProtectFile protectFile, int index)
    {
        Events.Add("index-add:" + index);
        return index != 5 || !IndexRows.Contains("5");
    }
    public void DeleteImageIndex(ProtectFile protectFile, int index) => Events.Add("index-delete:" + index);
    public void ClearImageIndexes(ProtectFile protectFile) => Events.Add("index-clear");
    public void AddProtectFileRow(string name, object protectFile) { Events.Add("file-row-add:" + name); LastRowObject = protectFile; }
    public void DeleteProtectFileRow(int index) => Events.Add("file-row-delete:" + index);
    public void ClearProtectFileRows() => Events.Add("file-rows-clear");
    public void ClearImageIndexRows() => Events.Add("index-rows-clear");
    public void AddImageIndexRow(string index) { Events.Add("index-row-add:" + index); IndexRows.Add(index); }
    public void DeleteImageIndexRow(int index) => Events.Add("index-row-delete:" + index);
    public void RefreshProtectFileButtons() => Events.Add("refresh");
    public void SetSettingsEnabled(bool enabled) => Events.Add("settings:" + enabled);
    public void ShowDuplicateProtectFileMessage(string message) => Events.Add("message:" + message);
}




