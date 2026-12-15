using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var success = new Fixture(executeResult: true, initialText: "old-plugin.dll");
TFrmIntegrationBtnPlugFileNameButtonClick.Execute(success.Host);
Assert(success.Dialog.FilterValue == "dll|*.dll", "The handler applies the exact source filter literal.");
Assert(success.Edit.TextValue == @"C:\plugins\Required.dll", "The selected file name is copied verbatim.");
Assert(success.Events.SequenceEqual(["Host.OpenDialog", "Dialog.Filter=dll|*.dll", "Dialog.Execute", "Dialog.FileName", "Edit.Text=C:\\plugins\\Required.dll"]),
    "Success preserves dialog and edit operation order.");

var cancelled = new Fixture(executeResult: false, initialText: "keep-current.dll");
TFrmIntegrationBtnPlugFileNameButtonClick.Execute(cancelled.Host);
Assert(cancelled.Edit.TextValue == "keep-current.dll", "Cancel keeps the existing control text.");
Assert(!cancelled.Dialog.FileNameRead && cancelled.Events.SequenceEqual([
    "Host.OpenDialog", "Dialog.Filter=dll|*.dll", "Dialog.Execute"]),
    "Cancel does not read FileName or touch the edit control.");

var filterFailure = new Fixture(executeResult: true, initialText: "unchanged") { DialogThrowOnFilterSet = true };
AssertThrows("filter failure", () => TFrmIntegrationBtnPlugFileNameButtonClick.Execute(filterFailure.Host));
Assert(filterFailure.Events.SequenceEqual(["Host.OpenDialog", "Dialog.Filter=dll|*.dll"]),
    "A filter assignment error stops before Execute.");

var executeFailure = new Fixture(executeResult: true, initialText: "unchanged") { DialogThrowOnExecute = true };
AssertThrows("execute failure", () => TFrmIntegrationBtnPlugFileNameButtonClick.Execute(executeFailure.Host));
Assert(executeFailure.Events.TakeLast(1).SequenceEqual(["Dialog.Execute"]) && !executeFailure.Dialog.FileNameRead,
    "Execute errors propagate before FileName is read.");

var fileNameFailure = new Fixture(executeResult: true, initialText: "unchanged") { DialogThrowOnFileName = true };
AssertThrows("filename failure", () => TFrmIntegrationBtnPlugFileNameButtonClick.Execute(fileNameFailure.Host));
Assert(fileNameFailure.Edit.TextValue == "unchanged" && fileNameFailure.Events[^1] == "Dialog.FileName",
    "FileName errors propagate before the text setter runs.");

var setterFailure = new Fixture(executeResult: true, initialText: "unchanged") { EditThrowOnSet = true };
AssertThrows("edit failure", () => TFrmIntegrationBtnPlugFileNameButtonClick.Execute(setterFailure.Host));
Assert(setterFailure.Events[^2..].SequenceEqual(["Dialog.FileName", "Edit.Text=C:\\plugins\\Required.dll"]),
    "A text setter error propagates after the selected name is read.");

Console.WriteLine("Fragment 110 required-plugin file picker checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void AssertThrows(string message, Action action)
{
    try { action(); }
    catch (InvalidOperationException exception) when (exception.Message == message) { return; }
    throw new InvalidOperationException($"Expected exception: {message}");
}

sealed class Fixture
{
    public Fixture(bool executeResult, string initialText)
    {
        Dialog = new DialogFake(this, executeResult);
        Edit = new EditFake(this, initialText);
        Host = new HostFake(this);
    }

    public List<string> Events { get; } = [];
    public DialogFake Dialog { get; }
    public EditFake Edit { get; }
    public HostFake Host { get; }
    public bool DialogThrowOnFilterSet { get; set; }
    public bool DialogThrowOnExecute { get; set; }
    public bool DialogThrowOnFileName { get; set; }
    public bool EditThrowOnSet { get; set; }
}

sealed class HostFake(Fixture fixture) : IIntegrationPlugFilePickerHost
{
    public IIntegrationPlugOpenDialog OpenDialog
    {
        get { fixture.Events.Add("Host.OpenDialog"); return fixture.Dialog; }
    }

    public IIntegrationPlugFileEdit RequiredPlugFileEdit => fixture.Edit;
}

sealed class DialogFake(Fixture fixture, bool executeResult) : IIntegrationPlugOpenDialog
{
    private string _filter = string.Empty;
    public bool FileNameRead { get; private set; }
    public string FilterValue => _filter;

    public string Filter
    {
        get => _filter;
        set
        {
            fixture.Events.Add("Dialog.Filter=" + value);
            if (fixture.DialogThrowOnFilterSet) throw new InvalidOperationException("filter failure");
            _filter = value;
        }
    }

    public bool Execute()
    {
        fixture.Events.Add("Dialog.Execute");
        if (fixture.DialogThrowOnExecute) throw new InvalidOperationException("execute failure");
        return executeResult;
    }

    public string FileName
    {
        get
        {
            FileNameRead = true;
            fixture.Events.Add("Dialog.FileName");
            if (fixture.DialogThrowOnFileName) throw new InvalidOperationException("filename failure");
            return @"C:\plugins\Required.dll";
        }
    }
}

sealed class EditFake(Fixture fixture, string initialText) : IIntegrationPlugFileEdit
{
    public string TextValue { get; private set; } = initialText;
    public string Text
    {
        get => TextValue;
        set
        {
            fixture.Events.Add("Edit.Text=" + value);
            if (fixture.EditThrowOnSet) throw new InvalidOperationException("edit failure");
            TextValue = value;
        }
    }
}
