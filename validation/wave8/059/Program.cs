using GameOfGeeM2.CSharp.LoginSrv;

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
}

const string message = "Exception] loading on IDStrList.";
var events = new List<string>();

Wave8_059_FeedPathExceptionPolicy.LoadIfPresent(
    () => { events.Add("path"); throw new IOException("configuration read failed"); },
    _ => { events.Add("exists"); return true; },
    _ => events.Add("load"),
    text => events.Add("log:" + text),
    message);
Check(events.SequenceEqual(new[] { "path", "log:" + message }),
    "path lookup exceptions must be caught by the same boundary as feed loading");

events.Clear();
Wave8_059_FeedPathExceptionPolicy.LoadIfPresent(
    () => { events.Add("path"); return "feed.txt"; },
    path => { events.Add("exists:" + path); return false; },
    _ => events.Add("load"),
    text => events.Add("log:" + text),
    message);
Check(events.SequenceEqual(new[] { "path", "exists:feed.txt" }),
    "missing files leave the cached list alone and do not log");

events.Clear();
Wave8_059_FeedPathExceptionPolicy.LoadIfPresent(
    () => { events.Add("path"); return "feed.txt"; },
    _ => { events.Add("exists"); return true; },
    _ => { events.Add("load"); throw new FormatException("bad feed"); },
    text => events.Add("log:" + text),
    message);
Check(events.SequenceEqual(new[] { "path", "exists", "load", "log:" + message }),
    "load exceptions retain the existing Delphi diagnostic path");

Console.WriteLine("Wave8/059 feed-path exception boundary checks passed.");
