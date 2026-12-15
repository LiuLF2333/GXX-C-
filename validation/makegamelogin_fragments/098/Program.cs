using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var globalPlugins = new List<string> { "old.dll" };
var displayed = new List<string> { "stale.dll", "stale2.dll" };
var events = new List<string>();
var adapter = new PlugClientButtonRefClickHostAdapter(
    reloadPlugInList: () =>
    {
        events.Add("reload");
        globalPlugins.Clear();
        globalPlugins.AddRange(["C:\\Patch\\Plugin\\a.dll", "C:\\Patch\\Plugin\\b.dll", "C:\\Patch\\Plugin\\a.dll"]);
    },
    globalPluginList: globalPlugins,
    listBoxPluginItems: new ObservableList(displayed, events));

TFrmPlugClient_ButtonRefClick.Handle(sender: new object(), adapter);

Check(events.SequenceEqual(["reload", "clear", "add:C:\\Patch\\Plugin\\a.dll", "add:C:\\Patch\\Plugin\\b.dll", "add:C:\\Patch\\Plugin\\a.dll"]),
    "refresh, clear, and AddStrings operation order");
Check(displayed.SequenceEqual(["C:\\Patch\\Plugin\\a.dll", "C:\\Patch\\Plugin\\b.dll", "C:\\Patch\\Plugin\\a.dll"]),
    "the list box contains the refreshed shared list in order, including duplicates");

// If the source reload fails, Delphi exits at that call: the existing list-box state remains intact.
events.Clear();
displayed.Clear();
displayed.Add("keep-until-reload-succeeds.dll");
var failing = new PlugClientButtonRefClickHostAdapter(
    () => { events.Add("reload"); throw new IOException("scan failed"); },
    globalPlugins,
    new ObservableList(displayed, events));
try
{
    TFrmPlugClient_ButtonRefClick.Handle(null, failing);
    throw new InvalidOperationException("Expected reload failure to propagate.");
}
catch (IOException exception) when (exception.Message == "scan failed")
{
    Check(events.SequenceEqual(["reload"]), "failure stops before list-box clear and repopulation");
    Check(displayed.SequenceEqual(["keep-until-reload-succeeds.dll"]), "failed reload preserves prior list-box state");
}

Console.WriteLine("ButtonRefClick fragment checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException($"Failed: {message}");
}

sealed class ObservableList(List<string> inner, IList<string> events) : IList<string>
{
    public string this[int index] { get => inner[index]; set => inner[index] = value; }
    public int Count => inner.Count;
    public bool IsReadOnly => false;
    public void Add(string item) { inner.Add(item); events.Add($"add:{item}"); }
    public void Clear() { inner.Clear(); events.Add("clear"); }
    public bool Contains(string item) => inner.Contains(item);
    public void CopyTo(string[] array, int arrayIndex) => inner.CopyTo(array, arrayIndex);
    public IEnumerator<string> GetEnumerator() => inner.GetEnumerator();
    public int IndexOf(string item) => inner.IndexOf(item);
    public void Insert(int index, string item) => inner.Insert(index, item);
    public bool Remove(string item) => inner.Remove(item);
    public void RemoveAt(int index) => inner.RemoveAt(index);
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
