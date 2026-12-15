using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new Host(["alpha", "bravo", "charlie", "delta"], ["stale"]);
host.ListBox.SelectedIndices.Add(1);
host.ListBox.SelectedIndices.Add(3);
TFrmLoginConfig_ButtonDelDirectoryClick.Execute(host);
Check(host.ListBox.Items.SequenceEqual(["alpha", "charlie"]), "all selected items removed, survivors ordered");
Check(host.Directory.Values.SequenceEqual(["alpha", "charlie"]), "global list rebuilt from remaining listbox items");
Check(host.ResourcesChanged, "resources changed after successful rebuild");
Check(host.Events.SequenceEqual(["delete-selected", "global.clear", "listbox.items", "global.add-strings", "resources:true", "listbox.items"]), "operation order including the validation read");
Check(host.ConfirmationCount == 0, "handler does not request confirmation");

var noneSelected = new Host(["one", "two"], ["stale"]);
TFrmLoginConfig_ButtonDelDirectoryClick.Execute(noneSelected);
Check(noneSelected.ListBox.Items.SequenceEqual(["one", "two"]), "no selection leaves listbox unchanged");
Check(noneSelected.Directory.Values.SequenceEqual(["one", "two"]), "no selection still rebuilds shared list");

var deleteFailure = new Host(["one", "two"], ["stale"]) { ThrowAt = "delete-selected" };
deleteFailure.ListBox.SelectedIndices.Add(0);
bool deleteThrew = false;
try { TFrmLoginConfig_ButtonDelDirectoryClick.Execute(deleteFailure); }
catch (ApplicationException) { deleteThrew = true; }
Check(deleteThrew, "delete exception propagated");
Check(deleteFailure.Events.SequenceEqual(["delete-selected"]), "delete exception stops later operations");
Check(deleteFailure.Directory.Values.SequenceEqual(["stale"]) && !deleteFailure.ResourcesChanged, "delete failure preserves global state");

var clearFailure = new Host(["one", "two"], ["stale"]) { ThrowAt = "global.clear" };
bool clearThrew = false;
try { TFrmLoginConfig_ButtonDelDirectoryClick.Execute(clearFailure); }
catch (ApplicationException) { clearThrew = true; }
Check(clearThrew, "clear exception propagated");
Check(clearFailure.Events.SequenceEqual(["delete-selected", "global.clear"]), "clear exception stops before copy");
Check(!clearFailure.ResourcesChanged, "clear failure prevents changed flag");

var itemsFailure = new Host(["one", "two"], ["stale"]) { ThrowAt = "listbox.items" };
bool itemsThrew = false;
try { TFrmLoginConfig_ButtonDelDirectoryClick.Execute(itemsFailure); }
catch (ApplicationException) { itemsThrew = true; }
Check(itemsThrew, "Items getter exception propagated");
Check(itemsFailure.Events.SequenceEqual(["delete-selected", "global.clear", "listbox.items"]), "Items failure occurs after global clear");
Check(itemsFailure.Directory.Values.Count == 0 && !itemsFailure.ResourcesChanged, "Items failure leaves cleared global list and no changed flag");

var addFailure = new Host(["one", "two"], ["stale"]) { ThrowAt = "global.add-strings" };
bool addThrew = false;
try { TFrmLoginConfig_ButtonDelDirectoryClick.Execute(addFailure); }
catch (ApplicationException) { addThrew = true; }
Check(addThrew, "AddStrings exception propagated");
Check(addFailure.Events.SequenceEqual(["delete-selected", "global.clear", "listbox.items", "global.add-strings"]), "AddStrings failure precedes changed flag");
Check(!addFailure.ResourcesChanged, "AddStrings failure prevents changed flag");

Console.WriteLine("fragment 124 checks passed");

sealed class Host : ITFrmLoginConfigDeleteDirectoryHost
{
    public List<string> Events { get; } = new();
    public DirectoryListBox ListBox { get; }
    public DirectoryStrings Directory { get; }
    public string? ThrowAt { get; init; }
    public int ConfirmationCount { get; private set; }
    private bool _resourcesChanged;
    public bool ResourcesChanged
    {
        get => _resourcesChanged;
        set
        {
            Events.Add($"resources:{value.ToString().ToLowerInvariant()}");
            MaybeThrow("resources");
            _resourcesChanged = value;
        }
    }

    public Host(IEnumerable<string> listItems, IEnumerable<string> globalItems)
    {
        ListBox = new DirectoryListBox(listItems, Events, MaybeThrow);
        Directory = new DirectoryStrings(globalItems, Events, MaybeThrow);
    }

    ILoginConfigDirectoryListBox ITFrmLoginConfigDeleteDirectoryHost.ListBoxDirectory => ListBox;
    ILoginConfigDirectoryStrings ITFrmLoginConfigDeleteDirectoryHost.DirectoryList => Directory;

    private void MaybeThrow(string operation)
    {
        if (ThrowAt == operation) throw new ApplicationException($"{operation} failed");
    }

    public sealed class DirectoryListBox : ILoginConfigDirectoryListBox
    {
        private readonly List<string> _items;
        private readonly List<string> _events;
        private readonly Action<string> _maybeThrow;
        public HashSet<int> SelectedIndices { get; } = new();
        public IReadOnlyList<string> Items
        {
            get
            {
                _events.Add("listbox.items");
                _maybeThrow("listbox.items");
                return _items;
            }
        }

        public DirectoryListBox(IEnumerable<string> items, List<string> events, Action<string> maybeThrow)
        {
            _items = items.ToList();
            _events = events;
            _maybeThrow = maybeThrow;
        }

        public void DeleteSelected()
        {
            _events.Add("delete-selected");
            _maybeThrow("delete-selected");
            foreach (int index in SelectedIndices.OrderDescending())
                if ((uint)index < (uint)_items.Count) _items.RemoveAt(index);
            SelectedIndices.Clear();
        }
    }

    public sealed class DirectoryStrings : ILoginConfigDirectoryStrings
    {
        private readonly List<string> _items;
        private readonly List<string> _events;
        private readonly Action<string> _maybeThrow;
        public IReadOnlyList<string> Values => _items;

        public DirectoryStrings(IEnumerable<string> items, List<string> events, Action<string> maybeThrow)
        {
            _items = items.ToList();
            _events = events;
            _maybeThrow = maybeThrow;
        }

        public void Clear()
        {
            _events.Add("global.clear");
            _maybeThrow("global.clear");
            _items.Clear();
        }

        public void AddStrings(IReadOnlyList<string> source)
        {
            _events.Add("global.add-strings");
            _maybeThrow("global.add-strings");
            foreach (string item in source) _items.Add(item);
        }
    }
}
