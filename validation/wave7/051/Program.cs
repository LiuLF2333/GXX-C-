using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

// Delphi guards with two independent property reads. A negative first index
// short-circuits before Count; an out-of-range positive index reads Count.
var invalid = new FakeHost { Index = -1, Count = 2 };
ActiveAddToTempPolicy.Handle(new object(), invalid);
Sequence(["index:-1"], invalid.Events, "negative index short-circuits");

var pastEnd = new FakeHost { Index = 2, Count = 2 };
ActiveAddToTempPolicy.Handle(null, pastEnd);
Sequence(["index:2", "index:2", "count:2"], pastEnd.Events, "upper-bound guard independently re-reads ItemIndex before Count");

var cancelled = new FakeHost { Index = 0, Count = 1, Ip = "192.0.2.1", MessageResult = 2 };
ActiveAddToTempPolicy.Handle("sender", cancelled);
Sequence(["index:0", "index:0", "count:1", "index:0", "text:0", "message", "message-result:2"],
    cancelled.Events, "cancel performs no list mutation, disconnect, or refresh");
Equal(ActiveAddToTempPolicy.ConfirmationText, cancelled.MessageText, "exact confirmation text");
Equal("确认信息 - 192.0.2.1", cancelled.MessageCaption, "caption includes selected IP");
Equal(0x21, cancelled.MessageFlags, "message box uses MB_OKCANCEL | MB_ICONQUESTION");

var connectedItem = new object();
var accepted = new FakeHost { Index = 0, Count = 1, Ip = "192.0.2.1", Item = connectedItem,
    ContextIp = "192.0.2.1", MessageResult = ActiveAddToTempPolicy.IdOk };
ActiveAddToTempPolicy.Handle("sender", accepted);
Sequence(["index:0", "index:0", "count:1", "index:0", "text:0", "message", "message-result:1",
    "add-temp:192.0.2.1", "add-global:192.0.2.1", "index:0", "object:0", "context:136",
    "compare:192.0.2.1|192.0.2.1", "disconnect", "refresh"], accepted.Events,
    "accepted flow preserves source order and disconnects only matching context");
Check(ReferenceEquals(accepted.DisconnectedItem, connectedItem), "the selected object is forwarded to disconnect");
Check(ReferenceEquals(accepted.RefreshedSender, "sender"), "original Sender is forwarded to refresh");

// AddGlobalTemporaryAddress may mutate the list selection. Delphi reads the
// ItemIndex again after this callback when resolving Items.Objects[ItemIndex].
var changed = new FakeHost { Index = 0, Count = 2, Ip = "first", MessageResult = 1,
    Item = new object(), ContextIp = "other", IndexAfterGlobalAdd = 1 };
ActiveAddToTempPolicy.Handle(null, changed);
Check(changed.Events.Contains("object:1"), "selected object uses fresh ItemIndex after list callbacks");

var mismatch = new FakeHost { Index = 0, Count = 1, Ip = "a", MessageResult = 1, ContextIp = "b" };
ActiveAddToTempPolicy.Handle(null, mismatch);
Check(!mismatch.Events.Contains("disconnect"), "non-matching context is not disconnected");
Check(mismatch.Events[^1] == "refresh", "refresh follows successful accepted processing");

var failure = new FakeHost { Index = 0, Count = 1, Ip = "x", MessageResult = 1,
    ThrowAt = "add-global" };
Expect<InvalidOperationException>(() => ActiveAddToTempPolicy.Handle(null, failure), "host exception propagates");
Check(failure.Events[^1] == "add-global:x" && !failure.Events.Contains("object:0") &&
    !failure.Events.Contains("refresh"), "callback failure prevents later source operations");

var comparisonFailure = new FakeHost { Index = 0, Count = 1, Ip = "x", MessageResult = 1,
    ThrowAt = "compare" };
Expect<InvalidOperationException>(() => ActiveAddToTempPolicy.Handle(null, comparisonFailure),
    "comparison exception propagates");
Check(!comparisonFailure.Events.Contains("disconnect") && !comparisonFailure.Events.Contains("refresh"),
    "comparison failure skips disconnect and refresh");

Console.WriteLine("TFrmSafeFilter.mniActiveAddToTempClick differential checks passed.");

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]");
}

static void Expect<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException(message);
}

sealed class FakeHost : IActiveAddToTempHost
{
    private int _index;
    public int Index { get => _index; set => _index = value; }
    public int? IndexAfterGlobalAdd { get; set; }
    public int Count { get; set; }
    public string Ip { get; set; } = "";
    public object? Item { get; set; }
    public string ContextIp { get; set; } = "";
    public int MessageResult { get; set; }
    public string MessageText { get; private set; } = "";
    public string MessageCaption { get; private set; } = "";
    public int MessageFlags { get; private set; }
    public object? DisconnectedItem { get; private set; }
    public object? RefreshedSender { get; private set; }
    public string? ThrowAt { get; set; }
    public List<string> Events { get; } = [];

    public int ActiveItemIndex { get { Events.Add($"index:{_index}"); return _index; } }
    public int ActiveItemCount { get { Events.Add($"count:{Count}"); return Count; } }
    public string GetActiveItemText(int index)
    {
        Events.Add($"text:{index}");
        return Ip;
    }
    public object? GetActiveItemObject(int index)
    {
        Events.Add($"object:{index}");
        return Item;
    }
    public int ShowPCharMessageBox(string text, string caption, int flags)
    {
        Events.Add("message");
        MessageText = text;
        MessageCaption = caption;
        MessageFlags = flags;
        Events.Add($"message-result:{MessageResult}");
        return MessageResult;
    }
    public void AddTemporaryListItem(string ip)
    {
        Events.Add($"add-temp:{ip}");
        if (ThrowAt == "add-temp") throw new InvalidOperationException("host failure");
    }
    public void AddGlobalTemporaryAddress(string ip)
    {
        Events.Add($"add-global:{ip}");
        if (IndexAfterGlobalAdd is int next) _index = next;
        if (ThrowAt == "add-global") throw new InvalidOperationException("host failure");
    }
    public string ReadContextString(object? item, int offset)
    {
        Events.Add($"context:{offset}");
        if (ThrowAt == "context") throw new InvalidOperationException("host failure");
        return ContextIp;
    }
    public int CompareText(string left, string right)
    {
        Events.Add($"compare:{left}|{right}");
        if (ThrowAt == "compare") throw new InvalidOperationException("host failure");
        return string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
    }
    public void DisconnectContext(object? item)
    {
        Events.Add("disconnect");
        DisconnectedItem = item;
        if (ThrowAt == "disconnect") throw new InvalidOperationException("host failure");
    }
    public void RefreshActiveList(object? sender)
    {
        Events.Add("refresh");
        RefreshedSender = sender;
        if (ThrowAt == "refresh") throw new InvalidOperationException("host failure");
    }
}
