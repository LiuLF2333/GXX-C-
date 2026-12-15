using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.Common;
using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var flags = Enumerable.Range(0, 96).Select(index => index == 53).ToArray();
flags[51] = false;

// The recovered JSY projection copies the complete 96-element ClientConfigs
// array, then maps persisted flag 51 into TConfigChecked.ckSceneShake (ordinal 53).
var expectedJsy = new RecordingDialog(ConfigDialogType.Jsy);
Wave9_011_JsyConfigFlagProjection.Apply(expectedJsy, flags);
Check(expectedJsy.Writes.SequenceEqual(Enumerable.Range(0, 96).Concat(new[] { 53 })),
    "JSY copies all flags then overrides the scene-shake slot");
Check(!expectedJsy.GetConfigChecked(53), "scene shake uses ClientConfigs[51]");
Check(!expectedJsy.GetConfigChecked(51), "base copy preserves the ordinary ordinal 51 value");

// The manager must mirror the Delphi special case after copying all ordinal flags:
// persisted flag 51 overrides the scene-shake dialog slot at ordinal 53.
var factory = new RecordingFactory();
var manager = new ConfigDialogManager(new Host(factory, flags));
manager.LoadPlugIn();
var actualJsy = factory.Created.Single(dialog => dialog.DialogType == ConfigDialogType.Jsy);
Check(actualJsy.Writes.SequenceEqual(expectedJsy.Writes),
    "manager copies all flags then writes the scene-shake override to ordinal 53");
Check(Enumerable.Range(0, 96).All(index =>
        actualJsy.GetConfigChecked(index) == expectedJsy.GetConfigChecked(index)),
    "manager flag values match the source-backed JSY projection");
Check(!actualJsy.GetConfigChecked(53), "manager maps ClientConfigs[51] to ckSceneShake");
Check(!actualJsy.GetConfigChecked(51), "base copy preserves the ordinary ordinal 51 value");

Console.WriteLine("Wave9/011 JSY config-flag projection checks passed.");

sealed class Host(RecordingFactory factory, IReadOnlyList<bool> flags) : IConfigDialogHost
{
    public IConfigDialogFactory DialogFactory => factory;
    public ClientGameVersion ClientVersion => ClientGameVersion.Other;
    public IReadOnlyList<bool> ClientConfigFlags => flags;
    public ConfigDialogType SelectedDialogType => ConfigDialogType.Default;
    public bool TestMode => false;
    public nint MainWindowHandle => 0;
    public int ScreenWidth => 800;
    public int ScreenHeight => 600;
    public bool WindowMode => false;
}

sealed class RecordingFactory : IConfigDialogFactory
{
    public List<RecordingDialog> Created { get; } = [];
    public IGameConfigDialog CreateJsyConfigDialog() => Add(ConfigDialogType.Jsy);
    public IGameConfigDialog CreateMirConfigDialog() => Add(ConfigDialogType.Default);
    private RecordingDialog Add(ConfigDialogType type)
    {
        var dialog = new RecordingDialog(type);
        Created.Add(dialog);
        return dialog;
    }
}

sealed class RecordingDialog(ConfigDialogType type) : IGameConfigDialog
{
    private readonly bool[] _flags = new bool[134];
    public ConfigDialogType DialogType => type;
    public List<int> Writes { get; } = [];
    public bool GetConfigChecked(int enumIndex) => _flags[enumIndex];
    public void SetConfigChecked(int enumIndex, bool value)
    {
        Writes.Add(enumIndex);
        _flags[enumIndex] = value;
    }
    public void Initialize(nint mainWindowHandle, byte screenMode, ClientGameVersion version, bool windowMode) { }
    public void FinalizeDialog() { }
    public void Dispose() { }
}
