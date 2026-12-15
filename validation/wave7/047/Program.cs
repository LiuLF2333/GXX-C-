using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new Host { Answers = [false] };
ushort key = 0x46;
ListBoxFindIpPolicy.OnKeyDown(new object(), ref key, 1 << 2, host);
Check(host.Events.Count == 1 && host.Events[0] == "is-list", "non-listbox Sender exits before Shift or InputQuery");

host = new Host();
key = 0x46;
ListBoxFindIpPolicy.OnKeyDown(host.List, ref key, 0, host);
Check(host.Events.SequenceEqual(["is-list", "as-list"]), "sender is checked then cast before modifier test");

host = new Host { Answers = [false] };
key = 0x46;
ListBoxFindIpPolicy.OnKeyDown(host.List, ref key, 1 << 2, host);
Check(host.Events.SequenceEqual(["is-list", "as-list", "query:输入IP|请输入要查找的IP地址"]), "InputQuery happens only for Ctrl+F and cancel skips search");

host = new Host { Values = ["1.2.3.4", "EXAMPLE", "Example"], SearchInput = "example", Answers = [true] };
key = 0x46;
ListBoxFindIpPolicy.OnKeyDown(host.List, ref key, (1 << 2) | (1 << 0), host);
Check(host.Selected == 1, "case-insensitive search selects first match even with extra Shift state");
Check(host.Events.IndexOf("count") < host.Events.IndexOf("item:0") &&
      host.Events.Contains("select:1") && host.Events.Last() == "select:1", "count captured before indexed scan and first match wins");
Check(key == 0x46, "handler leaves by-ref key untouched");

host = new Host { Values = ["one", "two"], SearchInput = "missing", Answers = [true] };
key = 0x46;
ListBoxFindIpPolicy.OnKeyDown(host.List, ref key, 1 << 2, host);
Check(host.Selected == -1 && host.Events.Count(e => e.StartsWith("compare:", StringComparison.Ordinal)) == 2, "not-found search leaves current selection unchanged");

host = new Host { Values = ["only"], SearchInput = "only", Answers = [true], OnSet = () => throw new InvalidOperationException("setter") };
key = 0x46;
try { ListBoxFindIpPolicy.OnKeyDown(host.List, ref key, 1 << 2, host); throw new Exception("expected setter error"); }
catch (InvalidOperationException ex) when (ex.Message == "setter") { }
Check(host.Events.Last() == "select:0", "selection setter called after CompareText match and its exception propagates");

Console.WriteLine("lstActiveKeyDown differential checks passed.");

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed class Host : IListBoxFindIpHost, IListBoxFindIpList
{
    public IListBoxFindIpList List => this;
    public List<string> Events { get; } = [];
    public List<string> Values { get; set; } = [];
    public List<bool> Answers { get; set; } = [];
    public string SearchInput { get; set; } = "";
    public int Selected { get; private set; } = -1;
    public Action? OnSet { get; set; }
    public bool SenderIsListBox(object? sender) { Events.Add("is-list"); return ReferenceEquals(sender, this); }
    public IListBoxFindIpList AsListBox(object sender) { Events.Add("as-list"); if (!ReferenceEquals(sender, this)) throw new InvalidCastException(); return this; }
    public bool InputQuery(string caption, string prompt, ref string value)
    {
        Events.Add($"query:{caption}|{prompt}");
        value = SearchInput;
        return Answers.Count > 0 && Answers[0];
    }
    public int CompareText(string left, string right)
    {
        Events.Add($"compare:{left}|{right}");
        return StringComparer.OrdinalIgnoreCase.Compare(left, right);
    }
    public int ItemsCount { get { Events.Add("count"); return Values.Count; } }
    public string GetItem(int index) { Events.Add($"item:{index}"); return Values[index]; }
    public void SetItemIndex(int index) { Events.Add($"select:{index}"); OnSet?.Invoke(); Selected = index; }
}
