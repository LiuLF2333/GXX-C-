using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var owner = new object();
var accepted = new RecordingHost(owner) { ChosenDirectory = @"C:\Games\GeeM2" };
Check(ClientDirectoryBrowsePolicy.Execute(accepted), "accepted directory returns true");
Check(accepted.Events.SequenceEqual(new[] { "select", @"text:C:\Games\GeeM2\", "enabled:True" }),
    "success applies path before enabling the settings button");
Check(accepted.Caption == "指定游戏客户端路径" && accepted.Root == string.Empty &&
      accepted.InitialDirectory == string.Empty && accepted.Options == 12 &&
      ReferenceEquals(accepted.Owner, owner), "picker receives exact caption, empty root/path, flags, and form owner");

var canceled = new RecordingHost(owner)
{
    SelectResult = false,
    ChosenDirectory = @"C:\ignored"
};
Check(!ClientDirectoryBrowsePolicy.Execute(canceled), "cancel returns false");
Check(canceled.Events.SequenceEqual(new[] { "select" }), "cancel does not assign text or enable the button");
Check(canceled.InitialDirectory == string.Empty, "each invocation begins with a fresh empty local directory");

foreach (string path in new[] { @"C:\Games\", @"C:\Games/", "/mnt/game/" })
    Check(ClientDirectoryBrowsePolicy.IncludeTrailingPathDelimiter(path) == path,
        "existing Windows/alternate trailing delimiter is preserved");
Check(ClientDirectoryBrowsePolicy.IncludeTrailingPathDelimiter(@"C:\Games") == @"C:\Games\",
    "missing delimiter gets one Windows delimiter");
Check(ClientDirectoryBrowsePolicy.IncludeTrailingPathDelimiter(string.Empty) == "\\",
    "empty chosen directory follows Windows PathDelim behavior");

var textFailure = new RecordingHost(owner)
{
    ChosenDirectory = @"D:\Client",
    TextException = new InvalidOperationException("text event")
};
Expect<InvalidOperationException>(() => ClientDirectoryBrowsePolicy.Execute(textFailure), "text setter failure propagates");
Check(textFailure.Events.SequenceEqual(new[] { "select", @"text:D:\Client\" }),
    "button is not enabled if text assignment/OnChange throws");

var pickerFailure = new RecordingHost(owner)
{
    SelectException = new IOException("picker")
};
Expect<IOException>(() => ClientDirectoryBrowsePolicy.Execute(pickerFailure), "picker failure propagates");
Check(pickerFailure.Events.SequenceEqual(new[] { "select" }), "picker failure prevents all later writes");

Console.WriteLine("Wave 7 client directory browse checks passed.");

static void Check(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException(detail);
}

static void Expect<T>(Action action, string detail) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException("Expected " + typeof(T).Name + ": " + detail);
}

sealed class RecordingHost(object owner) : IClientDirectoryBrowseHost
{
    public string ChosenDirectory { get; init; } = string.Empty;
    public bool SelectResult { get; init; } = true;
    public Exception? SelectException { get; init; }
    public Exception? TextException { get; init; }
    public List<string> Events { get; } = [];
    public string? Caption { get; private set; }
    public string? Root { get; private set; }
    public string? InitialDirectory { get; private set; }
    public byte Options { get; private set; }
    public object? Owner { get; private set; }
    public object BrowserOwner => owner;

    public bool SelectDirectory(string caption, string rootDirectory, ref string directory, byte options, object parent)
    {
        Events.Add("select");
        Caption = caption;
        Root = rootDirectory;
        InitialDirectory = directory;
        Options = options;
        Owner = parent;
        if (SelectException is not null) throw SelectException;
        directory = ChosenDirectory;
        return SelectResult;
    }

    public void SetClientDirectoryText(string value)
    {
        Events.Add("text:" + value);
        if (TextException is not null) throw TextException;
    }

    public void SetSettingsButtonEnabled(bool enabled) => Events.Add("enabled:" + enabled);
}
