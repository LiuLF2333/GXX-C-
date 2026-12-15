using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

if (TFrmMainFormCloseQuery.IdYes != 6 || TFrmMainFormCloseQuery.IdNo != 7) throw new Exception("native MessageBox result constants");
if (TFrmMainFormCloseQuery.MessageBoxYesNoQuestion != 0x24) throw new Exception("MB_YESNO | MB_ICONQUESTION flags");
if (TFrmMainFormCloseQuery.PromptCaption != "确认信息" || TFrmMainFormCloseQuery.PromptText != "配置信息已经被修改，是否要重新保存配置信息？") throw new Exception("prompt literals");

var clean = new FakeHost(false, TFrmMainFormCloseQuery.IdYes);
bool canClose = false;
TFrmMainFormCloseQuery.Handle(clean, ref canClose);
Assert(!canClose, "clean close-query keeps incoming CanClose");
Assert(clean.Events.Count == 0, "clean path does not prompt, save, or write dirty state");

var accepted = new FakeHost(true, TFrmMainFormCloseQuery.IdYes);
canClose = false;
TFrmMainFormCloseQuery.Handle(accepted, ref canClose);
Assert(!canClose, "yes path preserves CanClose");
Assert(accepted.Events.SequenceEqual(["ask", "save", "dirty:false"]), "yes path ordering");
Assert(!accepted.ResourcesChanged, "yes path clears dirty flag after saving");

var declined = new FakeHost(true, TFrmMainFormCloseQuery.IdNo);
canClose = true;
TFrmMainFormCloseQuery.Handle(declined, ref canClose);
Assert(canClose, "no path preserves CanClose");
Assert(declined.Events.SequenceEqual(["ask", "dirty:false"]), "no path prompts, skips save, then clears flag");
Assert(!declined.ResourcesChanged, "no path still clears dirty flag");

var unexpectedResult = new FakeHost(true, 0);
canClose = false;
TFrmMainFormCloseQuery.Handle(unexpectedResult, ref canClose);
Assert(unexpectedResult.Events.SequenceEqual(["ask", "dirty:false"]), "only IDYES saves");
Assert(!unexpectedResult.ResourcesChanged && !canClose, "other dialog result still clears flag and preserves close output");

var saveFailure = new FakeHost(true, TFrmMainFormCloseQuery.IdYes, throwOnSave: true);
canClose = true;
try
{
    TFrmMainFormCloseQuery.Handle(saveFailure, ref canClose);
    throw new Exception("SaveAllConfig exception should propagate");
}
catch (InvalidOperationException ex) when (ex.Message == "save failed") { }
Assert(saveFailure.Events.SequenceEqual(["ask", "save"]), "save exception aborts before dirty reset");
Assert(saveFailure.ResourcesChanged && canClose, "exception preserves flag and incoming CanClose");

Console.WriteLine("FormCloseQuery behavior checks passed");

static void Assert(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

sealed class FakeHost : IFormCloseQueryHost
{
    private bool _resourcesChanged;
    public FakeHost(bool resourcesChanged, int answer, bool throwOnSave = false)
    {
        _resourcesChanged = resourcesChanged;
        Answer = answer;
        ThrowOnSave = throwOnSave;
    }

    public bool ResourcesChanged
    {
        get => _resourcesChanged;
        set { _resourcesChanged = value; Events.Add($"dirty:{value.ToString().ToLowerInvariant()}"); }
    }
    public int Answer { get; }
    public bool ThrowOnSave { get; }
    public List<string> Events { get; } = [];

    public int AskSaveOnClose()
    {
        Events.Add("ask");
        return Answer;
    }

    public void SaveAllConfig()
    {
        Events.Add("save");
        if (ThrowOnSave) throw new InvalidOperationException("save failed");
    }
}
