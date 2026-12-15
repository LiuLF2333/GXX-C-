using System.Collections;
using System.Drawing;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var history = new ArrayList();
TextReplaceDialog.SetHistoryText(history, "alpha\r\nbeta\ngamma\rdelta\r\n");
Require(history.Count == 4, "CR/LF splitting or trailing delimiter handling failed");
Require(TextReplaceDialog.GetHistoryText(history) == "alpha\r\nbeta\r\ngamma\r\ndelta", "History line normalization failed");

TextReplaceDialog.SetHistoryText(history, "");
Require(history.Count == 0, "Empty history should clear items");
TextReplaceDialog.SetHistoryText(history, string.Join("\r\n", Enumerable.Range(0, 12).Select(i => $"item{i}")));
var firstTen = TextReplaceDialog.GetHistoryText(history).Split("\r\n");
Require(firstTen.Length == 10 && firstTen[0] == "item0" && firstTen[9] == "item9", "History getter must return only first 10 items");

history.Clear();
history.Add("A"); history.Add("b"); history.Add("A");
TextReplaceDialog.PromoteHistory(history, "A");
Require(history.Count == 3 && Equals(history[0], "A") && Equals(history[1], "b") && Equals(history[2], "A"), "MRU promotion must remove only first exact duplicate and move it to front");
TextReplaceDialog.PromoteHistory(history, "a");
Require(history.Count == 4 && Equals(history[0], "a"), "MRU matching must remain case-sensitive");
TextReplaceDialog.PromoteHistory(history, string.Empty);
Require(history.Count == 4, "Empty entries must not enter history");
TextReplaceDialog.PromoteHistory(history, "替换🙂");
Require(Equals(history[0], "替换🙂"), "Unicode replacement text must be preserved");

Console.WriteLine("replace-dialog history boundary checks passed");

using var dialog = new TextReplaceDialog();
var comboBounds = dialog.Controls.OfType<ComboBox>()
    .Select(combo => combo.Bounds)
    .OrderBy(bounds => bounds.Top)
    .ToArray();
Require(comboBounds.Length == 2, "The replace dialog must expose search and replacement combo boxes");
Require(comboBounds[0].Location == new Point(94, 13) && comboBounds[0].Width == 228, $"Search combo position and width must match dlgReplaceText.dfm (actual {comboBounds[0]})");
Require(comboBounds[1].Location == new Point(94, 39) && comboBounds[1].Width == 228, $"Replacement combo position and width must match dlgReplaceText.dfm (actual {comboBounds[1]})");

var labelBounds = dialog.Controls.OfType<Label>()
    .Select(label => label.Bounds)
    .OrderBy(bounds => bounds.Top)
    .ToArray();
Require(labelBounds.Length == 2, "The replace dialog must expose search and replacement labels");
Require(labelBounds[0] == new Rectangle(10, 17, 84, 12), "Search label bounds must match dlgReplaceText.dfm");
Require(labelBounds[1] == new Rectangle(46, 43, 48, 12), "Replacement label bounds must match dlgReplaceText.dfm");

Console.WriteLine("replace-dialog DFM position checks passed");

using var confirmDialog = new ConfirmReplaceDialog("phrase");
var confirmButtons = confirmDialog.Controls.OfType<Button>().OrderBy(button => button.TabIndex).ToArray();
Require(confirmButtons.Select(button => button.Text).SequenceEqual(["&Yes", "&No", "Cancel", "Yes to &all"]),
    $"Confirm replacement keyboard order should match dlgConfirmReplace.dfm (actual {string.Join(", ", confirmButtons.Select(button => $"{button.Text}:{button.TabIndex}"))})");
Require(confirmButtons.Select(button => button.Bounds).SequenceEqual([
        new Rectangle(8, 67, 75, 23), new Rectangle(87, 67, 75, 23),
        new Rectangle(166, 67, 75, 23), new Rectangle(245, 67, 75, 23)]),
    "Confirm replacement buttons should match dlgConfirmReplace.dfm bounds");

Console.WriteLine("confirm-replace keyboard order and DFM checks passed");
