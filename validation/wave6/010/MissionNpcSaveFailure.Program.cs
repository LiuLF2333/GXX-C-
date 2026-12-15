using GameOfGeeM2.CSharp.M2Engine.Forms;
using System.Windows.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var persisted = new List<string> { "第一", "第二" };
var host = new SaveHost(persisted) { SaveFailure = new IOException("disk full") };
var state = new MissionNpcPageEditorState(host);
state.Open();
state.Select(1);
state.MoveUp();
Check(state.SaveEnabled, "move operation marks the list dirty");
Check(state.Captions.SequenceEqual(["第二", "第一"]), "local ordering is updated before save");

bool propagated = false;
try { state.Save(); }
catch (IOException ex) when (ex.Message == "disk full") { propagated = true; }
Check(propagated, "save exception propagates unchanged");
Check(state.SaveEnabled, "failed persistence leaves save enabled for retry");
Check(host.SaveAttempts == 1, "save callback ran exactly once");
Check(persisted.SequenceEqual(["第一", "第二"]), "host persisted state is unchanged on failed save");
Check(state.Captions.SequenceEqual(["第二", "第一"]), "edited local order remains available for retry");

host.SaveFailure = null;
state.Save();
Check(!state.SaveEnabled, "successful retry clears dirty state");
Check(persisted.SequenceEqual(["第二", "第一"]), "successful retry persists the reordered list");
Check(host.SaveAttempts == 2, "successful retry invokes persistence once more");

Console.WriteLine("mission NPC page save failure/retry checks passed");

sealed class SaveHost(List<string> persisted) : IMissionNpcPageHost
{
    public IOException? SaveFailure { get; set; }
    public int SaveAttempts { get; private set; }
    public IReadOnlyList<string> GetMissionPageCaptions() => persisted.ToArray();
    public bool ContainsMissionPageCaption(string caption) => persisted.Contains(caption, StringComparer.Ordinal);
    public void SaveMissionPageCaptions(IReadOnlyList<string> captions)
    {
        SaveAttempts++;
        if (SaveFailure is not null) throw SaveFailure;
        persisted.Clear();
        persisted.AddRange(captions);
    }
    public void SendMissionNpc() { }
    public void ShowError(string message, string title) { }
    public DialogResult ShowModal(IWin32Window? owner, Form dialog) => DialogResult.Cancel;
}
