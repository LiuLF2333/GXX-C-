using System.ComponentModel;
using System.Reflection;
using GameOfGeeM2.CSharp.RunGateNewIocp2;
using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

ProcessBlacklistDeletePopupState noneSelected = Wave9_016_ProcessBlacklistPopupPolicy.GetState(false, false);
Check(!noneSelected.DeleteItemVisible && !noneSelected.CancelOpening,
    "Delphi hides the item but still opens the context popup with no selection");

ProcessBlacklistDeletePopupState nilData = Wave9_016_ProcessBlacklistPopupPolicy.GetState(true, false);
Check(!nilData.DeleteItemVisible && !nilData.CancelOpening,
    "Delphi hides the item but does not cancel the popup when the selected row has nil Data");

ProcessBlacklistDeletePopupState valid = Wave9_016_ProcessBlacklistPopupPolicy.GetState(true, true);
Check(valid.DeleteItemVisible && !valid.CancelOpening,
    "a valid selected row shows the delete command and leaves the popup open");

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ProcessBlacklist.pas"));
int popupStart = pas.IndexOf("procedure TFrmProcessBlacklist.pmDeletePopup", StringComparison.Ordinal);
int deleteStart = popupStart < 0 ? -1 : pas.IndexOf(
    "procedure TFrmProcessBlacklist.mniDeleteClick", popupStart, StringComparison.Ordinal);
Check(popupStart >= 0 && deleteStart > popupStart, "Delphi popup handler is present");
string popupSource = pas[popupStart..deleteStart];
Check(popupSource.Contains("lvProcessBlacklist.Selected = nil", StringComparison.Ordinal) &&
      popupSource.Contains("lvProcessBlacklist.Selected.Data = nil", StringComparison.Ordinal) &&
      popupSource.Contains("mniDelete.Visible := False", StringComparison.Ordinal) &&
      popupSource.Contains("mniDelete.Visible := True", StringComparison.Ordinal) &&
      popupSource.Contains("Exit;", StringComparison.Ordinal),
    "Delphi hides the item for missing selection/data and exits before showing it");

// Raise the production ContextMenuStrip Opening event without showing a popup.
// Reflection is limited to retrieving the private controls and invoking the
// protected event dispatcher; the subscribed production handler makes the decision.
using var form = new TFrmProcessBlacklist(new EmptyHost());
FieldInfo listField = typeof(TFrmProcessBlacklist).GetField("_list",
    BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new InvalidOperationException("list field missing");
FieldInfo itemField = typeof(TFrmProcessBlacklist).GetField("_deleteItem",
    BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new InvalidOperationException("delete item field missing");
FieldInfo menuField = typeof(TFrmProcessBlacklist).GetField("_deleteMenu",
    BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new InvalidOperationException("delete menu field missing");
var list = (System.Windows.Forms.ListView)listField.GetValue(form)!;
var item = (System.Windows.Forms.ToolStripMenuItem)itemField.GetValue(form)!;
var menu = (System.Windows.Forms.ContextMenuStrip)menuField.GetValue(form)!;
MethodInfo onOpening = typeof(System.Windows.Forms.ToolStripDropDown).GetMethod("OnOpening",
    BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(CancelEventArgs) }, null)
    ?? throw new InvalidOperationException("ContextMenuStrip Opening dispatcher missing");
void RaiseOpening(CancelEventArgs args) => onOpening.Invoke(menu, new object?[] { args });
form.CreateControl();
list.CreateControl();
form.Show();
System.Windows.Forms.Application.DoEvents();
var noSelectionArgs = new CancelEventArgs();
RaiseOpening(noSelectionArgs);
Check(!item.Available && !noSelectionArgs.Cancel, "production handler keeps popup open with no selection");

var nilDataRow = list.Items.Add("1");
nilDataRow.Tag = null;
nilDataRow.Selected = true;
var nilDataArgs = new CancelEventArgs();
RaiseOpening(nilDataArgs);
Check(!item.Available && !nilDataArgs.Cancel, "production handler keeps popup open for nil row data");

var validRow = list.Items.Add("2");
validRow.Tag = new ProcessBlacklistEntry("game.exe", new string('A', 32));
list.SelectedItems.Clear();
validRow.Selected = true;
var validArgs = new CancelEventArgs();
RaiseOpening(validArgs);
Check(list.SelectedItems.Count == 1 && item.Available && !validArgs.Cancel,
    $"production handler shows delete for valid row (selected={list.SelectedItems.Count}, available={item.Available}, cancel={validArgs.Cancel})");

list.SelectedItems.Clear();
var hiddenAgainArgs = new CancelEventArgs();
RaiseOpening(hiddenAgainArgs);
Check(!item.Available && !hiddenAgainArgs.Cancel, "production handler hides delete again after selection clears");
form.Hide();

Console.WriteLine("Wave9/016 process blacklist popup transition checks passed.");

sealed class EmptyHost : IProcessBlacklistHost
{
    public int MaxCount => 80;
    public IReadOnlyList<ProcessBlacklistEntry> Snapshot() => Array.Empty<ProcessBlacklistEntry>();
    public bool TryAddProcess(string processName, string md5, out ProcessBlacklistEntry? added)
    {
        added = null;
        return false;
    }
    public bool DeleteProcess(ProcessBlacklistEntry entry) => false;
    public void SaveProcessBlacklist() { }
    public void RebuildProcessBlacklist() { }
}
