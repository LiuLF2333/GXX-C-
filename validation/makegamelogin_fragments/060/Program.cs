using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// Exactly one page before the final page: the setter raises OnChange, then the
// Delphi handler explicitly calls UpdateConfigPage again.
var next = new FakeUi(activePageIndex: 2, pageCount: 4);
next.OnPageChanged = () =>
{
    next.Events.Add("OnChange");
    next.UpdateConfigPage();
};
TFrmMainBtnNextClick.Invoke(next);
Check(next.ActivePageIndex == 3, "next page index");
Check(next.Events.SequenceEqual(new[] { "set:3", "OnChange", "update", "update" }), "page setter and explicit update ordering");
Check(!next.Events.Contains("dialog") && !next.Events.Contains("save") && !next.Events.Contains("message"), "non-final page does not save");

// Final page initializes the dialog filename from the URL's final slash segment.
var last = new FakeUi(activePageIndex: 3, pageCount: 4)
{
    ConfigUrlText = "https://example.test/channel/servers.json",
    DialogAccepted = true
};
TFrmMainBtnNextClick.Invoke(last);
Check(last.ActivePageIndex == 3, "last page index is not changed");
Check(last.SaveDialogFileName == "servers.txt", "URL basename extension replaced");
Check(last.Events.SequenceEqual(new[] { "dialog", "save:servers.txt", "message" }), "save and notification ordering");
Check(last.SuccessMessage == TFrmMainBtnNextClick.SuccessMessage, "success message text");
Check(last.SuccessCaption == TFrmMainBtnNextClick.SuccessCaption, "success caption text");
Check(last.SuccessFlags == TFrmMainBtnNextClick.MessageBoxIconAsterisk, "success message icon");

var canceled = new FakeUi(activePageIndex: 1, pageCount: 2)
{
    ConfigUrlText = "https://example.test/a/old.cfg",
    DialogAccepted = false
};
TFrmMainBtnNextClick.Invoke(canceled);
Check(canceled.SaveDialogFileName == "old.txt", "dialog filename set before execution");
Check(canceled.Events.SequenceEqual(new[] { "dialog" }), "cancel has no save or message side effects");

var emptyUrl = new FakeUi(activePageIndex: 0, pageCount: 1) { ConfigUrlText = string.Empty };
TFrmMainBtnNextClick.Invoke(emptyUrl);
Check(emptyUrl.SaveDialogFileName == "config.txt", "empty URL default filename");
Check(emptyUrl.Events.SequenceEqual(new[] { "dialog" }), "default path still executes dialog");

var bareName = new FakeUi(activePageIndex: 0, pageCount: 1) { ConfigUrlText = "servers.json" };
TFrmMainBtnNextClick.Invoke(bareName);
Check(bareName.SaveDialogFileName == ".txt", "source helper returns empty when URL contains no slash");

var backslashPath = new FakeUi(activePageIndex: 0, pageCount: 1) { ConfigUrlText = @"C:\servers\current.json" };
TFrmMainBtnNextClick.Invoke(backslashPath);
Check(backslashPath.SaveDialogFileName == ".txt", "source helper does not recognize backslash");

var trailingSlash = new FakeUi(activePageIndex: 0, pageCount: 1) { ConfigUrlText = "https://example.test/path/" };
TFrmMainBtnNextClick.Invoke(trailingSlash);
Check(trailingSlash.SaveDialogFileName == ".txt", "trailing slash yields empty segment then ChangeFileExt");

// ExtractLastPathSegment only treats '/' as a separator. A backslash can therefore
// remain in the extracted suffix; SysUtils.ChangeFileExt must then ignore a dot in
// the preceding backslash-delimited component.
var mixedSeparators = new FakeUi(activePageIndex: 0, pageCount: 1)
{
    ConfigUrlText = "https://example.test/path.name\\server"
};
TFrmMainBtnNextClick.Invoke(mixedSeparators);
Check(mixedSeparators.SaveDialogFileName == "path.name\\server.txt",
    "ChangeFileExt ignores dots before the final backslash component");

// Out-of-range page values follow the source comparison as-is; they are not clamped.
var beyondLast = new FakeUi(activePageIndex: 6, pageCount: 4) { DialogAccepted = false };
TFrmMainBtnNextClick.Invoke(beyondLast);
Check(beyondLast.ActivePageIndex == 6 && beyondLast.Events.SequenceEqual(new[] { "dialog" }), "index beyond last page follows final-page branch");

var noPages = new FakeUi(activePageIndex: -1, pageCount: 0) { DialogAccepted = false };
TFrmMainBtnNextClick.Invoke(noPages);
Check(noPages.Events.SequenceEqual(new[] { "dialog" }), "zero-page boundary follows source final branch");

Console.WriteLine("MGL fragment 060 behavior checks passed.");

sealed class FakeUi(int activePageIndex, int pageCount) : IBtnNextClickUi
{
    public int ActivePageIndex { get; private set; } = activePageIndex;
    public int PageCount { get; } = pageCount;
    public string ConfigUrlText { get; set; } = string.Empty;
    public string SaveDialogFileName { get; set; } = string.Empty;
    public bool DialogAccepted { get; set; }
    public Action? OnPageChanged { get; set; }
    public List<string> Events { get; } = [];
    public string? SuccessMessage { get; private set; }
    public string? SuccessCaption { get; private set; }
    public uint SuccessFlags { get; private set; }

    public void SetActivePageIndex(int pageIndex)
    {
        ActivePageIndex = pageIndex;
        Events.Add($"set:{pageIndex}");
        OnPageChanged?.Invoke();
    }

    public bool ExecuteSaveDialog()
    {
        Events.Add("dialog");
        return DialogAccepted;
    }

    public void SaveServerListConfig(string fileName) => Events.Add($"save:{fileName}");
    public void UpdateConfigPage() => Events.Add("update");

    public void ShowSaveSuccess(string message, string caption, uint iconFlags)
    {
        Events.Add("message");
        SuccessMessage = message;
        SuccessCaption = caption;
        SuccessFlags = iconFlags;
    }
}
