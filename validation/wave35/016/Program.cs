using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ConfigMissionNpcPage.pas"));
Check(source.Contains("sCaption := Trim(EditMissionPage.Text);", StringComparison.Ordinal),
    "Delphi Add trims the edit text through SysUtils.Trim");

var host = new FakeHost();
var state = new MissionNpcPageEditorState(host);
string unicodeSpaceCaption = "\u3000\u00A0保留\u00A0\u3000";
state.EditText = unicodeSpaceCaption;
Check(state.Add() && state.Captions.Single() == unicodeSpaceCaption,
    "Delphi Trim preserves non-ASCII whitespace around a caption");

state.EditText = " \tPage \r\n";
Check(state.Add() && state.Captions.Last() == "Page",
    "Delphi Trim removes leading and trailing ASCII control characters and spaces");

Console.WriteLine("Mission NPC caption Delphi Trim parity checks passed.");

sealed class FakeHost : IMissionNpcPageHost
{
    public IReadOnlyList<string> GetMissionPageCaptions() => Array.Empty<string>();
    public bool ContainsMissionPageCaption(string caption) => false;
    public void SaveMissionPageCaptions(IReadOnlyList<string> captions) { }
    public void SendMissionNpc() { }
    public void ShowError(string message, string title) => throw new InvalidOperationException(message);
    public DialogResult ShowModal(IWin32Window? owner, Form dialog) => DialogResult.Cancel;
}
