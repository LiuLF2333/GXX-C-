using System.Collections;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var history = new ArrayList();
TextSearchDialog.SetHistoryText(history, "alpha\r\nbeta\ngamma\rdelta\r\n");
Require(history.Count == 4, "CR/LF splitting or final delimiter handling failed");
Require(TextSearchDialog.GetHistoryText(history) == "alpha\r\nbeta\r\ngamma\r\ndelta", "History getter must normalize to CRLF");

TextSearchDialog.SetHistoryText(history, "");
Require(history.Count == 0, "Empty history should clear items");
TextSearchDialog.SetHistoryText(history, string.Join("\r\n", Enumerable.Range(0, 12).Select(i => $"item{i}")));
var firstTen = TextSearchDialog.GetHistoryText(history).Split("\r\n");
Require(firstTen.Length == 10 && firstTen[0] == "item0" && firstTen[9] == "item9", "History getter must return only the first ten items");

history.Clear();
history.Add("A"); history.Add("b"); history.Add("A");
TextSearchDialog.PromoteHistory(history, "A");
Require(history.Count == 3 && Equals(history[0], "A") && Equals(history[1], "b") && Equals(history[2], "A"), "Promotion must remove only the first exact duplicate");
TextSearchDialog.PromoteHistory(history, "a");
Require(history.Count == 4 && Equals(history[0], "a"), "History matching must remain case-sensitive");
TextSearchDialog.PromoteHistory(history, "");
Require(history.Count == 4, "Empty search must not enter history");
TextSearchDialog.PromoteHistory(history, "搜索🙂");
Require(Equals(history[0], "搜索🙂"), "Unicode text must be preserved");

var options = new TextSearchOptions("needle", true, true, false, true, true, false, "old");
Require(options.SearchText == "needle" && options.SearchBackwards && options.SearchCaseSensitive &&
        !options.SearchFromCursor && options.SearchInSelectionOnly && options.SearchWholeWords &&
        !options.SearchRegularExpression && options.SearchTextHistory == "old", "Search option record mapping failed");

using (var dialog = new TextSearchDialog())
{
    var searchLabel = dialog.Controls.OfType<System.Windows.Forms.Label>().Single();
    Require(searchLabel.Left == 10 && searchLabel.Top == 15 && searchLabel.Width == 84 && searchLabel.Height == 12,
        "Search target label should match dlgSearchText.dfm bounds");
}

Console.WriteLine("search-dialog history and options checks passed");
