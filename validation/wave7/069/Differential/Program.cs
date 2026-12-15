using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;
using GameOfGeeM2.CSharp.MircroServer;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// Compare the isolated call-site policy with the staged WinForms event handler.
// The actual folder-dialog helper is a required host boundary, so both adapters
// return the same captured result and output without inventing its internals.
foreach (var scenario in new[]
{
    new Scenario(false, @"C:\\old", "cancel"),
    new Scenario(true, @"D:\\MirClient", "selected"),
    new Scenario(true, string.Empty, "empty accepted")
})
{
    var policyHost = new PolicyHost { Result = scenario.Result, Output = scenario.Output };
    bool policyResult = SetMirClientPathBrowseHandler.Execute(policyHost);

    var dialogHost = new DialogHost { Result = scenario.Result, Output = scenario.Output };
    using var form = new FrmSetMirClientPath(dialogHost);
    var handler = typeof(FrmSetMirClientPath).GetMethod("btnBrowserClick", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("staged click handler missing");
    handler.Invoke(form, new object?[] { new object(), EventArgs.Empty });

    Check(policyResult == scenario.Result, $"{scenario.Name}: policy Boolean result");
    Check(dialogHost.Calls == 1 && policyHost.Calls == 1, $"{scenario.Name}: one picker call");
    Check(dialogHost.Caption == SetMirClientPathBrowseHandler.Caption && policyHost.Caption == SetMirClientPathBrowseHandler.Caption,
        $"{scenario.Name}: caption");
    Check(dialogHost.Root == string.Empty && policyHost.Root is null,
        $"{scenario.Name}: source's nil root maps to the staged empty initial-directory convention");
    Check(dialogHost.Options == 0x0C && policyHost.Options == 0x0C, $"{scenario.Name}: option byte");
    Check(ReferenceEquals(dialogHost.Owner, form) && ReferenceEquals(policyHost.Owner, policyHost.ExpectedOwner),
        $"{scenario.Name}: actual form owner and explicit policy owner");
    string expected = scenario.Result ? scenario.Output : string.Empty;
    Check(form.ClientPath == expected, $"{scenario.Name}: staged form text");
    Check(policyHost.TextWrites.SequenceEqual(scenario.Result ? new[] { scenario.Output } : Array.Empty<string>()),
        $"{scenario.Name}: policy text writes");
}

// Exceptions from the helper and text setter propagate without later write-back.
var pickerFailure = new DialogHost { PickerFailure = new ApplicationException("picker") };
using (var form = new FrmSetMirClientPath(pickerFailure))
{
    var handler = typeof(FrmSetMirClientPath).GetMethod("btnBrowserClick", BindingFlags.Instance | BindingFlags.NonPublic)!;
    try { handler.Invoke(form, new object?[] { null, EventArgs.Empty }); throw new InvalidOperationException("picker exception expected"); }
    catch (TargetInvocationException ex) when (ex.InnerException is ApplicationException app && app.Message == "picker") { }
    Check(form.ClientPath.Length == 0, "picker exception leaves staged edit unchanged");
}

Console.WriteLine("SetMirClientPath btnBrowserClick differential checks passed.");

sealed record Scenario(bool Result, string Output, string Name);

sealed class PolicyHost : ISetMirClientPathBrowseHost
{
    public object ExpectedOwner { get; } = new();
    public object FormInstance => ExpectedOwner;
    public bool Result { get; init; }
    public string Output { get; init; } = string.Empty;
    public int Calls { get; private set; }
    public string? Caption { get; private set; }
    public string? Root { get; private set; }
    public byte Options { get; private set; }
    public object? Owner { get; private set; }
    public List<string> TextWrites { get; } = [];
    public bool InvokeDirectoryPicker749340(string caption, string? rootDirectory, ref string selectedDirectory, byte options, object owner)
    {
        Calls++; Caption = caption; Root = rootDirectory; Options = options; Owner = owner; selectedDirectory = Output; return Result;
    }
    public void SetClientPathText(string text) => TextWrites.Add(text);
}

sealed class DialogHost : IMirClientPathDialogHost
{
    public bool Result { get; init; }
    public string Output { get; init; } = string.Empty;
    public Exception? PickerFailure { get; init; }
    public int Calls { get; private set; }
    public string? Caption { get; private set; }
    public string? Root { get; private set; }
    public int Options { get; private set; }
    public IWin32Window? Owner { get; private set; }
    public bool SelectDirectory(IWin32Window? owner, string caption, string initialDirectory, int legacyOptions, out string selectedDirectory)
    {
        Calls++; Owner = owner; Caption = caption; Root = initialDirectory; Options = legacyOptions;
        selectedDirectory = Output;
        if (PickerFailure is not null) throw PickerFailure;
        return Result;
    }
    public void ShowValidationError(IWin32Window? owner, string message, string caption, int legacyFlags) { }
}
