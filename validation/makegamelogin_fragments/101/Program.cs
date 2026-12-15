using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

internal static class Program
{
    private static void Main()
    {
        VerifyAcceptedSelectionCopiesNameVerbatim();
        VerifyCancelPreservesExistingText();
        VerifyDialogExceptionPropagatesAfterFilterAssignment();
        VerifySelectionPropertyFailurePropagates();
        Console.WriteLine("MakeGameLogin fragment 101 checks passed.");
    }

    private static void VerifyAcceptedSelectionCopiesNameVerbatim()
    {
        var trace = new List<string>();
        var dialog = new FakeDialog(trace) { SelectedFileName = @"D:\plugins\shield.dll", ReturnValue = true };
        var edit = new FakeEdit(trace) { TextValue = "old.dll" };
        var host = new FakeHost(dialog, edit);

        TFrmIntegrationBtnEMDDllFileButtonClick.Execute(host);

        Assert(dialog.Filter == "Dll文件(*.dll)|*.dll", "DLL filter");
        Assert(dialog.Events.SequenceEqual(["filter", "execute", "filename"]), "filter, execute, then filename order");
        Assert(trace.SequenceEqual(["filter", "execute", "filename", "set"]), "selection read precedes edit assignment");
        Assert(edit.TextValue == @"D:\plugins\shield.dll", "selected path assigned verbatim");
        Assert(edit.Events.SequenceEqual(["set"]), "one text assignment");
        Assert(host.Events.SequenceEqual(["open-dialog", "edit"]), "host dependencies acquired before use");
    }

    private static void VerifyCancelPreservesExistingText()
    {
        var trace = new List<string>();
        var dialog = new FakeDialog(trace) { SelectedFileName = "must-not-be-read.dll", ReturnValue = false };
        var edit = new FakeEdit(trace) { TextValue = "previous.dll" };
        TFrmIntegrationBtnEMDDllFileButtonClick.Execute(new FakeHost(dialog, edit));

        Assert(dialog.Filter == TFrmIntegrationBtnEMDDllFileButtonClick.DllFilter, "filter set even if canceled");
        Assert(dialog.Events.SequenceEqual(["filter", "execute"]), "cancel does not read FileName");
        Assert(edit.TextValue == "previous.dll" && edit.Events.Count == 0, "cancel preserves edit text");
    }

    private static void VerifyDialogExceptionPropagatesAfterFilterAssignment()
    {
        var trace = new List<string>();
        var dialog = new FakeDialog(trace) { ThrowOnExecute = true };
        var edit = new FakeEdit(trace) { TextValue = "previous.dll" };
        try
        {
            TFrmIntegrationBtnEMDDllFileButtonClick.Execute(new FakeHost(dialog, edit));
            throw new InvalidOperationException("dialog exception should propagate");
        }
        catch (ApplicationException ex) when (ex.Message == "dialog failed") { }

        Assert(dialog.Filter == TFrmIntegrationBtnEMDDllFileButtonClick.DllFilter, "filter already assigned before dialog exception");
        Assert(edit.TextValue == "previous.dll" && edit.Events.Count == 0, "dialog exception leaves edit unchanged");
    }

    private static void VerifySelectionPropertyFailurePropagates()
    {
        var trace = new List<string>();
        var dialog = new FakeDialog(trace) { ReturnValue = true, ThrowOnFileName = true };
        var edit = new FakeEdit(trace) { TextValue = "previous.dll" };
        try
        {
            TFrmIntegrationBtnEMDDllFileButtonClick.Execute(new FakeHost(dialog, edit));
            throw new InvalidOperationException("FileName exception should propagate");
        }
        catch (ApplicationException ex) when (ex.Message == "filename failed") { }

        Assert(dialog.Events.SequenceEqual(["filter", "execute", "filename"]), "FileName read follows successful Execute");
        Assert(edit.TextValue == "previous.dll" && edit.Events.Count == 0, "no assignment after FileName failure");
    }

    private static void Assert(bool condition, string scenario)
    {
        if (!condition) throw new InvalidOperationException(scenario);
    }

    private sealed class FakeHost(FakeDialog dialog, FakeEdit edit) : IIntegrationEmdDllButtonHost
    {
        public List<string> Events { get; } = [];
        public IIntegrationEmdDllOpenDialog OpenDialog { get { Events.Add("open-dialog"); return dialog; } }
        public IIntegrationEmdDllButtonEdit EmdDllFileEdit { get { Events.Add("edit"); return edit; } }
    }

    private sealed class FakeDialog : IIntegrationEmdDllOpenDialog
    {
        private readonly List<string> _trace;
        private string _filter = string.Empty;
        public FakeDialog(List<string> trace) => _trace = trace;
        public string SelectedFileName { get; init; } = string.Empty;
        public bool ReturnValue { get; init; }
        public bool ThrowOnExecute { get; init; }
        public bool ThrowOnFileName { get; init; }
        public List<string> Events { get; } = [];
        public string Filter
        {
            get => _filter;
            set { Events.Add("filter"); _trace.Add("filter"); _filter = value; }
        }
        public bool Execute()
        {
            Events.Add("execute");
            _trace.Add("execute");
            if (ThrowOnExecute) throw new ApplicationException("dialog failed");
            return ReturnValue;
        }
        public string FileName
        {
            get
            {
                Events.Add("filename");
                _trace.Add("filename");
                if (ThrowOnFileName) throw new ApplicationException("filename failed");
                return SelectedFileName;
            }
        }
    }

    private sealed class FakeEdit : IIntegrationEmdDllButtonEdit
    {
        private readonly List<string> _trace;
        public FakeEdit(List<string> trace) => _trace = trace;
        public string TextValue { get; set; } = string.Empty;
        public List<string> Events { get; } = [];
        public string Text { get => TextValue; set { Events.Add("set"); _trace.Add("set"); TextValue = value; } }
    }
}
