using GameOfGeeM2.CSharp.M2Engine.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static class Program
{
    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    [STAThread]
    static void Main()
    {
        VerifyItemRuleRefreshOrderingAndAssociation();
        VerifyMessageFilterRefreshRetainsSelection();
        VerifyEmptyLists();
        Console.WriteLine("M2Engine slice 010 refresh checks passed.");
    }

    static void VerifyItemRuleRefreshOrderingAndAssociation()
    {
    var firstRule = new object();
    var secondRule = new object();
    var host = new RuleHost(new[]
    {
        new ViewList2ItemRuleRow("Zeta", firstRule),
        new ViewList2ItemRuleRow("Alpha", secondRule)
    });
    using var list = new ListBox();
    var view = new ViewList2ItemRuleRefreshView(host, list);
    list.CreateControl();

    view.RefItemRuleList();
    Require(list.Items.Count == 2, "rule refresh adds each source item");
    Require(list.Items[0].ToString() == "Zeta" && list.Items[1].ToString() == "Alpha",
        "rule refresh preserves source order instead of sorting");
    Require(ReferenceEquals(((ViewList2ItemRuleRow)list.Items[0]!).Rule, firstRule) &&
            ReferenceEquals(((ViewList2ItemRuleRow)list.Items[1]!).Rule, secondRule),
        "each displayed name keeps its source rule object association");

    list.SelectedIndex = 1;
    Require(ReferenceEquals(view.SelectedRule?.Rule, secondRule), "selected list item resolves to its source rule");

    host.ItemRules = new[]
    {
        new ViewList2ItemRuleRow("Beta", secondRule),
        new ViewList2ItemRuleRow("Gamma", firstRule)
    };
    view.RefItemRuleList();
    Require(list.Items[0].ToString() == "Beta" && list.Items[1].ToString() == "Gamma",
        "subsequent refresh uses the current source ordering");
    Require(list.SelectedIndex == -1 && view.SelectedRule is null,
        "RefItemRuleList clears selection when it clears and repopulates the list");
    }

    static void VerifyMessageFilterRefreshRetainsSelection()
    {
    var host = new MessageHost(new List<ViewList2FilterMessage>
    {
        new() { Message = "first", Replacement = "one" },
        new() { Message = "second", Replacement = "two" },
        new() { Message = "third", Replacement = "three" }
    });
    using var page = new ViewList2MessageFilterPage(host);
    page.CreateControl();
    page.MessageList.CreateControl();
    page.MessageList.Items[1].Selected = true;
    Require(page.SelectedIndex == 1, "test selects the middle message filter");

    host.Messages = new List<ViewList2FilterMessage>
    {
        new() { Message = "new first", Replacement = "a" },
        new() { Message = "new second", Replacement = "b" },
        new() { Message = "new third", Replacement = "c" }
    };
    page.RefreshList();
    Require(page.SelectedIndex == 1, "RefFilterMsgList refresh retains the selected row index");
    Require(page.MessageList.Items[0].Text == "new first" && page.MessageList.Items[1].Text == "new second",
        "message-filter refresh preserves source ordering");
    Require(page.FilterMessageEdit.Text == "new second" && page.ReplacementEdit.Text == "b",
        "retained selection refreshes the edit controls from the replacement row");
    }

    static void VerifyEmptyLists()
    {
    var ruleHost = new RuleHost(Array.Empty<ViewList2ItemRuleRow>());
    using var rules = new ListBox();
    var ruleView = new ViewList2ItemRuleRefreshView(ruleHost, rules);
    rules.CreateControl();
    rules.Items.Add("stale");
    rules.SelectedIndex = 0;
    ruleView.RefItemRuleList();
    Require(rules.Items.Count == 0 && rules.SelectedIndex == -1 && ruleView.SelectedRule is null,
        "empty item-rule refresh removes stale rows and selection");

    var messageHost = new MessageHost(new List<ViewList2FilterMessage> { new() { Message = "stale" } });
    using var page = new ViewList2MessageFilterPage(messageHost);
    page.CreateControl();
    page.MessageList.CreateControl();
    page.MessageList.Items[0].Selected = true;
    messageHost.Messages.Clear();
    page.RefreshList();
    Require(page.MessageList.Items.Count == 0 && page.SelectedIndex == -1,
        "empty message-filter refresh clears rows and invalid prior selection");
    }

    sealed class RuleHost(IReadOnlyList<ViewList2ItemRuleRow> items) : IViewList2ItemRuleRefreshHost
    {
        public IReadOnlyList<ViewList2ItemRuleRow> ItemRules { get; set; } = items;
    }

    sealed class MessageHost(IList<ViewList2FilterMessage> messages) : IViewList2MessageFilterHost
    {
        public IList<ViewList2FilterMessage> Messages { get; set; } = messages;
        public bool CanFilterMessage(string message) => true;
        public void SaveMessages() { }
        public void ShowError(string message) => throw new InvalidOperationException(message);
    }
}
