using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static class ViewListItemSourcesSmoke
{
    [STAThread]
    static void Main()
    {
        var host = new RecordingViewListHost();
        using var form = new ViewListForm(host);
        form.RefreshFromHost();

        var source = Field<ListBox>(form, "_availableItemSources");
        var selected = Field<ListBox>(form, "_selectedItemSources");
        var save = Field<Button>(form, "_saveItemSources");

        Check(source.Items.Count == 3, "all indexed source choices loaded");
        Check(source.GetItemText(source.Items[0]) == "Shared" && source.GetItemText(source.Items[1]) == "Shared",
            "duplicate item names are presented without losing choice identity");

        // Persisted list order differs from item-index order; adding the second duplicate
        // must keep its own index rather than recovering identity from its display name.
        source.SetSelected(1, true);
        Invoke(form, "CopySelectedItemSources");
        Check(selected.Items.Cast<ViewListItemSource>().Select(x => x.ItemIndex).ToHashSet().SetEquals([0, 1, 2]),
            "adding by selection does not conflate duplicate item names");
        Invoke(form, "SaveItemSources");

        var saved = host.Saved ?? throw new Exception("the indexed host save action ran");
        Check(saved.Select(x => x.ItemIndex).SequenceEqual([0, 1, 2]),
            "saved disabled item sources are sorted by original item index");
        Check(saved[0].ItemName == "Shared" && saved[1].ItemName == "Shared" && saved[2].ItemName == "Other",
            "saved names remain paired with their original indices");
        Check(!save.Enabled, "successful save clears the changed state");
        Console.WriteLine("ViewList indexed item-source validation smoke passed");
    }

    static T Field<T>(ViewListForm form, string name) where T : class =>
        (T)(typeof(ViewListForm).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(form)
            ?? throw new Exception($"Missing production field {name}"));

    static void Invoke(ViewListForm form, string method) =>
        typeof(ViewListForm).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(form, null);

    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}

sealed class RecordingViewListHost : IViewListHost
{
    public IReadOnlyList<ViewListItemSource>? Saved { get; private set; }
    public ViewListSnapshot LoadSnapshot() => new()
    {
        AvailableItemSources =
        [
            new ViewListItemSource(0, "Shared"),
            new ViewListItemSource(1, "Shared"),
            new ViewListItemSource(2, "Other")
        ],
        DisabledItemSourceRules =
        [
            new ViewListItemSource(2, "Other"),
            new ViewListItemSource(0, "Shared")
        ]
    };

    public void SaveDisabledItemSources(IReadOnlyList<ViewListItemSource> values) => Saved = values.ToArray();
    public void SaveRuleList(ViewListCategory category, IReadOnlyList<string> values) => throw new NotSupportedException();
    public void SaveBindings(ViewListBindingKind kind, IReadOnlyList<ViewListItemBinding> values) => throw new NotSupportedException();
    public void SaveMonsterDropRules(IReadOnlyList<ViewListMonsterDropRule> values) => throw new NotSupportedException();
    public void SaveAdmins(IReadOnlyList<ViewListAdmin> values) => throw new NotSupportedException();
    public void SavePreviewMonsters(IReadOnlyList<ViewListPreviewMonster> values) => throw new NotSupportedException();
    public void SaveNameFilters(IReadOnlyList<string> nameFilters, IReadOnlyList<string> inputBoxFilters) => throw new NotSupportedException();
    public void SaveVerifyCodeSettings(string characters, int length, int timeout, int refreshCount, int failCount) => throw new NotSupportedException();
    public void WriteBool(string setupKey, bool value) => throw new NotSupportedException();
    public void WriteInteger(string setupKey, int value) => throw new NotSupportedException();
}
