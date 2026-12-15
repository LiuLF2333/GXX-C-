using System.Text;
using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

// MudUtil.pas's handwritten GetIndex and AddRecord branches use CompareText
// whenever Sorted is false. They do not consult TStringList.CaseSensitive.
using (var list = new TQuickList(caseSensitive: true))
{
    Check(list.AddRecord("alpha", 700) && list.AddRecord("Beta", 800), "case-folded insertion with CaseSensitive enabled");
    Check(list.CaseSensitive && list.GetIndex("ALPHA") == 0 && list.GetIndex("bETA") == 1,
        "unsorted GetIndex still uses source CompareText");
    Check(list.ObjectAt(0) == 700 && list.ObjectAt(1) == 800,
        "GetIndex returns the list position, while objects retain NativeInt values");
    Check(!list.AddRecord("ALPHA", 900), "unsorted duplicate rejected after list has multiple entries");
}

// Sorted branches explicitly use CompareStr. With one entry, equal AddRecord
// leaves the original data untouched and returns its initialized True result.
using (var one = new TQuickList(sorted: true))
{
    Check(one.AddRecord("same", 123), "first sorted item");
    Check(one.AddRecord("same", 456) && one.Count == 1 && one.ObjectAt(0) == 123,
        "one-entry duplicate reports true without replacing or inserting");
}

using (var sorted = new TQuickList(caseSensitive: false, sorted: true))
{
    Check(sorted.AddRecord("Alpha", 1) && sorted.AddRecord("alpha", 2),
        "sorted source CompareStr permits case-distinct names despite CaseSensitive false");
    Check(sorted.Count == 2 && sorted.GetIndex("Alpha") == 0 && sorted.GetIndex("alpha") == 1 &&
          sorted.GetIndex("ALPHA") == -1,
        "sorted lookup uses exact source CompareStr ordering");
}

// A Delphi ShortString[30] stores at most 30 encoded bytes. The account key
// remains a full string in TStringList; only the TQuickID record field shrinks.
Encoding latin1 = Encoding.Latin1;
string thirtyBytes = new string('x', 30);
string thirtyOneBytes = new string('y', 31);
var exactlyFull = new TQuickID("account", thirtyBytes, 0, 0, false, latin1);
var truncated = new TQuickID("account", thirtyOneBytes, 0, 0, false, latin1);
Check(exactlyFull.CharacterName == thirtyBytes, "30-byte ShortString retained");
Check(truncated.CharacterName == new string('y', 30), "31-byte ShortString truncated by encoded byte count");

Encoding utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);
string fitsUtf8 = new string('a', 14) + string.Concat(Enumerable.Repeat("é", 8));
string crossesUtf8Boundary = new string('a', 29) + "é";
Check(utf8.GetByteCount(fitsUtf8) == 30 &&
      new TQuickID("account", fitsUtf8, 0, 0, false, utf8).CharacterName == fitsUtf8,
    "multibyte ShortString fitting exactly 30 encoded bytes");
Check(utf8.GetByteCount(crossesUtf8Boundary) == 31 &&
      new TQuickID("account", crossesUtf8Boundary, 0, 0, false, utf8).CharacterName == new string('a', 29) + "�",
    "multibyte sequence crossing byte 30 is truncated and decoded with replacement");

using (var ids = new TQuickIDList())
{
    string fullAccount = new string('a', 31);
    ids.AddRecord(fullAccount, thirtyOneBytes, 9, 4, true, latin1);
    Check(ids.Accounts.Count == 1 && ids.Accounts[0] == fullAccount,
        "grouping key preserves the full Delphi string");
    Check(ids.GetChrList(fullAccount, out IList<TQuickID>? characters) == 0 && characters?.Count == 1,
        "full account key lookup");
    Check(characters![0].Account == new string('a', 30) && characters[0].CharacterName == new string('y', 30),
        "TQuickID record fields independently obey ShortString[30]");
    Check(ids.GetChrList(new string('a', 30), out _) == -1,
        "truncated record account is not substituted for the full TStringList key");
}

Console.WriteLine("Common MudUtil Wave14 checks passed.");
