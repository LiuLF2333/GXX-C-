using GameOfGeeM2.CSharp.M2Engine.Forms;
using System.Windows.Forms;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new FakeHost { Initial = new[] { "一页", "二页", "三页" } };
var state = new MissionNpcPageEditorState(host);
state.Open();
Require(state.Captions.SequenceEqual(new[] { "一页", "二页", "三页" }), "Open should append host captions in order");
Require(!state.DeleteEnabled && !state.SaveEnabled, "New editor state should have delete/save disabled");

state.Select(1);
Require(state.DeleteEnabled && state.EditText == "二页", "Selection should populate edit and enable delete");
state.MoveUp();
Require(state.Captions.SequenceEqual(new[] { "二页", "一页", "三页" }) && state.SelectedIndex == 0 && state.SaveEnabled,
    "Move-up should preserve selected item and mark dirty");
state.MoveUp();
Require(state.SelectedIndex == 0 && state.Captions[0] == "二页", "Move-up at first item should be a no-op");
state.MoveDown();
Require(state.SelectedIndex == 1 && state.Captions[1] == "二页", "Move-down should move selected row down");
state.MoveDown();
state.MoveDown();
Require(state.SelectedIndex == 2 && state.Captions[2] == "二页", "Move-down should stop at last item");

state.Select(-1);
Require(!state.DeleteEnabled, "Clearing selection should disable delete");
state.DeleteSelected();
Require(state.Captions.Count == 3, "Delete without selection must be a no-op");
state.Select(1);
state.DeleteSelected();
Require(state.Captions.SequenceEqual(new[] { "一页", "二页" }) && state.SelectedIndex == -1 && !state.DeleteEnabled && state.SaveEnabled,
    "Delete should remove selection, clear selection and mark dirty");

state.EditText = "  ";
Require(!state.Add() && host.Errors.Last().Message == "请输入页面名称！", "Blank addition should be rejected with source message");
state.EditText = " 已存在 ";
Require(!state.Add() && host.Errors.Last().Message == "此页面名称已经在列表中了！", "Persisted duplicate should be rejected");
state.EditText = " 新页面 ";
Require(state.Add() && state.Captions[^1] == "新页面", "New caption should be trimmed and appended");
// The Delphi handler checks the persisted global list, so an unsaved duplicate is also admitted.
state.EditText = "新页面";
Require(state.Add() && state.Captions.Count == 4, "Unsaved duplicate should follow global-list lookup semantics");
state.Save();
Require(!state.SaveEnabled && host.Saved.SequenceEqual(state.Captions), "Save should publish list and clear dirty flag");

state.SendToClient();
Require(host.SendCount == 1, "Send should invoke the engine callback once");
state.Open();
Require(state.Captions.Count == 7, "Repeated Open should append, matching AddStrings behavior");

// The list's selection event must update the editor when the user navigates
// with the keyboard, even though no Click event is raised.
var dialogHost = new FakeHost { Initial = new[] { "一页", "二页" } };
var dialog = new MissionNpcPageEditDialog(dialogHost);
dialog.Open();
var captionList = FindControl<ListBox>(dialog) ?? throw new InvalidOperationException("mission caption list was not created");
captionList.SelectedIndex = 1;
Require(dialog.EditMissionPage == "二页" && dialog.DeleteEnabled,
    "Changing list selection should refresh edit text and delete state without a click");

Console.WriteLine("mission NPC page editor behavior checks passed");

static T? FindControl<T>(Control root) where T : Control
{
    if (root is T match) return match;
    foreach (Control child in root.Controls)
    {
        T? found = FindControl<T>(child);
        if (found is not null) return found;
    }
    return null;
}

sealed class FakeHost : IMissionNpcPageHost
{
    public IReadOnlyList<string> Initial { get; set; } = Array.Empty<string>();
    public IReadOnlyList<string> Saved { get; private set; } = Array.Empty<string>();
    public List<(string Message, string Title)> Errors { get; } = new();
    public int SendCount { get; private set; }
    public IReadOnlyList<string> GetMissionPageCaptions() => Initial;
    public bool ContainsMissionPageCaption(string caption) =>
        new[] { "已存在" }.Contains(caption, StringComparer.CurrentCultureIgnoreCase);
    public void SaveMissionPageCaptions(IReadOnlyList<string> captions) => Saved = captions.ToArray();
    public void SendMissionNpc() => SendCount++;
    public void ShowError(string message, string title) => Errors.Add((message, title));
    public DialogResult ShowModal(IWin32Window? owner, Form dialog) => DialogResult.Cancel;
}
