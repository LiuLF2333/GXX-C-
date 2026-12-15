using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var owner = new object();
var cancelled = new PickerHost(owner) { Result = false, PickerOutput = @"C:\Old" };
Check(!SetMirClientPathBrowseHandler.Execute(cancelled), "cancel returns false");
Check(cancelled.TextWrites.Count == 0, "cancel leaves the edit control untouched");
Check(cancelled.Events.SequenceEqual(new[] { "owner", "picker" }), "cancel reads owner and calls picker only");
Check(cancelled.CapturedCaption == SetMirClientPathBrowseHandler.Caption, "caption is preserved");
Check(cancelled.CapturedRoot is null, "root argument is nil");
Check(cancelled.CapturedOptions == 0x0C, "picker option byte is preserved");
Check(ReferenceEquals(cancelled.CapturedOwner, owner), "form instance is passed as owner");
Check(cancelled.InputDirectory == string.Empty, "selected-directory local starts empty");

var accepted = new PickerHost(owner) { Result = true, PickerOutput = @"D:\MirClient" };
Check(SetMirClientPathBrowseHandler.Execute(accepted), "selected directory returns true");
Check(accepted.TextWrites.SequenceEqual(new[] { @"D:\MirClient" }),
    "selected path is copied exactly without adding a delimiter");
Check(accepted.Events.SequenceEqual(new[] { "owner", "picker", "text" }),
    "text assignment follows successful picker return");

var emptyAccepted = new PickerHost(owner) { Result = true, PickerOutput = string.Empty };
Check(SetMirClientPathBrowseHandler.Execute(emptyAccepted), "the caller trusts helper's Boolean result");
Check(emptyAccepted.TextWrites.SequenceEqual(new[] { string.Empty }),
    "caller copies helper output verbatim even when empty");

var pickerFailure = new PickerHost(owner) { PickerFailure = new ApplicationException("picker") };
try
{
    SetMirClientPathBrowseHandler.Execute(pickerFailure);
    throw new InvalidOperationException("picker failure should propagate");
}
catch (ApplicationException exception) when (exception.Message == "picker") { }
Check(pickerFailure.TextWrites.Count == 0, "picker exception skips edit assignment");

var textFailure = new PickerHost(owner)
{
    Result = true,
    PickerOutput = "relative/path",
    TextFailure = new ApplicationException("text")
};
try
{
    SetMirClientPathBrowseHandler.Execute(textFailure);
    throw new InvalidOperationException("text setter failure should propagate");
}
catch (ApplicationException exception) when (exception.Message == "text") { }
Check(textFailure.Events.SequenceEqual(new[] { "owner", "picker", "text" }),
    "text setter failure propagates after the picker");

Console.WriteLine("SetMirClientPathBrowse handler checks passed.");

sealed class PickerHost(object owner) : ISetMirClientPathBrowseHost
{
    public bool Result { get; set; }
    public string PickerOutput { get; set; } = string.Empty;
    public Exception? PickerFailure { get; set; }
    public Exception? TextFailure { get; set; }
    public List<string> Events { get; } = [];
    public List<string> TextWrites { get; } = [];
    public string? CapturedCaption { get; private set; }
    public string? CapturedRoot { get; private set; }
    public string InputDirectory { get; private set; } = "<unassigned>";
    public byte CapturedOptions { get; private set; }
    public object? CapturedOwner { get; private set; }
    public object FormInstance { get { Events.Add("owner"); return owner; } }

    public bool InvokeDirectoryPicker749340(
        string caption,
        string? rootDirectory,
        ref string selectedDirectory,
        byte options,
        object pickerOwner)
    {
        Events.Add("picker");
        CapturedCaption = caption;
        CapturedRoot = rootDirectory;
        InputDirectory = selectedDirectory;
        CapturedOptions = options;
        CapturedOwner = pickerOwner;
        if (PickerFailure is not null) throw PickerFailure;
        selectedDirectory = PickerOutput;
        return Result;
    }

    public void SetClientPathText(string text)
    {
        Events.Add("text");
        if (TextFailure is not null) throw TextFailure;
        TextWrites.Add(text);
    }
}
