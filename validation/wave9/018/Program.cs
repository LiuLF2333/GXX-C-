using GameOfGeeM2.CSharp.LoginSrv.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(Wave9_018_FindAccountInputPolicy.TrimAccount(" \t\r\n\0id\u001fid\0 ") == "id\u001fid",
    "Delphi Trim removes leading/trailing code units <= U+0020");
Check(Wave9_018_FindAccountInputPolicy.TrimAccount("\u00A0account\u00A0") == "\u00A0account\u00A0",
    "Delphi Trim retains NBSP even though .NET Trim would remove it");
Check(Wave9_018_FindAccountInputPolicy.TrimAccount("\u2003account\u2003") == "\u2003account\u2003",
    "Delphi Trim retains em-space");

var calls = new List<string>();
Wave9_018_FindAccountInputPolicy.SearchPrefix(" \t ",
    () => calls.Add("clear"), _ => { calls.Add("find"); return Array.Empty<object>(); },
    _ => calls.Add("row"), _ => calls.Add("error"));
Check(calls.Count == 0, "empty button-search input preserves rows and makes no DB call");

Wave9_018_FindAccountInputPolicy.SearchPrefix(" \u00A0acct\u00A0 ",
    () => calls.Add("clear"), value => { calls.Add("find:" + value); return new object[] { "row" }; },
    _ => calls.Add("row"), message => calls.Add("error:" + message));
Check(calls.SequenceEqual(new[] { "clear", "find:\u00A0acct\u00A0", "row" }),
    "button search trims in Delphi order, then clears and appends matches");

calls.Clear();
Wave9_018_FindAccountInputPolicy.SearchPrefix("prefix", () => calls.Add("clear"),
    _ => throw new InvalidOperationException("DB failure"), _ => calls.Add("row"),
    message => calls.Add("error:" + message));
Check(calls.SequenceEqual(new[] { "clear", "error:TFrmFindUserId.BtnFindAllClick" }),
    "button search catches failures and reports the recovered source message");

calls.Clear();
Wave9_018_FindAccountInputPolicy.SearchExact(false, "unused", () => calls.Add("clear"),
    value => calls.Add("exact:" + value));
Check(calls.Count == 0, "non-Enter key does nothing");
Wave9_018_FindAccountInputPolicy.SearchExact(true, " \u00A0id\u00A0 ",
    () => calls.Add("clear"), value => calls.Add("exact:" + value));
Check(calls.SequenceEqual(new[] { "clear", "exact:\u00A0id\u00A0" }),
    "Enter path clears first and performs exact lookup with Delphi-trimmed input");

calls.Clear();
try
{
    Wave9_018_FindAccountInputPolicy.SearchExact(true, "id", () => calls.Add("clear"),
        _ => throw new InvalidOperationException("lookup"));
    throw new Exception("expected exact lookup exception");
}
catch (InvalidOperationException ex) when (ex.Message == "lookup") { }
Check(calls.SequenceEqual(new[] { "clear" }), "Enter lookup exception propagates after clearing rows");

Console.WriteLine("Wave9/018 FindAccount input checks passed.");
