using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

public sealed class ViewList2FilterMessage
{
    public string Message { get; set; } = string.Empty;
    public string Replacement { get; set; } = string.Empty;
}

/// <summary>Host bridge for ViewList2's message-filter page and g_FilterTexts.</summary>
public interface IViewList2MessageFilterHost
{
    IList<ViewList2FilterMessage> Messages { get; }
    bool CanFilterMessage(string message);
    void SaveMessages();
    void ShowError(string message);
}

/// <summary>
/// Independent migration slice for the message-filter page in ViewList2.pas.
/// Records stay in insertion order, as TFilterTexts and RefFilterMsgList do.
/// </summary>
public sealed class ViewList2MessageFilterPage : UserControl
{
    private readonly IViewList2MessageFilterHost host;
    public ListView MessageList { get; }
    public TextBox FilterMessageEdit { get; }
    public TextBox ReplacementEdit { get; }
    public Button AddButton { get; }
    public Button DeleteButton { get; }
    public Button ChangeButton { get; }
    public Button SaveButton { get; }

    public ViewList2MessageFilterPage(IViewList2MessageFilterHost host)
    {
        this.host = host ?? throw new ArgumentNullException(nameof(host));
        Size = new Size(793, 436);
        var listGroup = new GroupBox { Text = "消息过滤列表", Location = new Point(8, 4), Size = new Size(777, 313) };
        MessageList = new ListView
        {
            Location = new Point(8, 16),
            Size = new Size(761, 289),
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            MultiSelect = false,
            HideSelection = false
        };
        MessageList.Columns.Add("过滤消息", 300);
        MessageList.Columns.Add("替换消息", 300);
        MessageList.SelectedIndexChanged += (_, _) => OnSelectionChanged();
        listGroup.Controls.Add(MessageList);
        Controls.Add(listGroup);

        var editGroup = new GroupBox { Text = "消息过滤列表编辑", Location = new Point(8, 328), Size = new Size(777, 73) };
        editGroup.Controls.Add(new Label { Text = "过滤消息：", Location = new Point(8, 24), AutoSize = true });
        editGroup.Controls.Add(new Label { Text = "替换消息：", Location = new Point(8, 48), AutoSize = true });
        FilterMessageEdit = new TextBox { Location = new Point(72, 20), Size = new Size(698, 20), MaxLength = 255 };
        ReplacementEdit = new TextBox { Location = new Point(72, 44), Size = new Size(698, 20), MaxLength = 255 };
        editGroup.Controls.Add(FilterMessageEdit);
        editGroup.Controls.Add(ReplacementEdit);
        Controls.Add(editGroup);

        AddButton = MakeButton("增加(&A)", 376, () => AddFilter());
        DeleteButton = MakeButton("删除(&D)", 480, () => DeleteSelected());
        ChangeButton = MakeButton("修改(&C)", 584, () => ChangeSelected());
        SaveButton = MakeButton("保存(&S)", 688, Save);
        DeleteButton.Enabled = false;
        ChangeButton.Enabled = false;
        SaveButton.Enabled = false;
        Controls.Add(AddButton);
        Controls.Add(DeleteButton);
        Controls.Add(ChangeButton);
        Controls.Add(SaveButton);
        RefreshList();
    }

    public void RefreshList()
    {
        int oldIndex = SelectedIndex;
        MessageList.BeginUpdate();
        try
        {
            MessageList.Items.Clear();
            foreach (ViewList2FilterMessage record in host.Messages)
            {
                var row = new ListViewItem(record.Message) { Tag = record };
                row.SubItems.Add(record.Replacement);
                MessageList.Items.Add(row);
            }
            if (oldIndex >= 0 && oldIndex < MessageList.Items.Count)
            {
                MessageList.Items[oldIndex].Selected = true;
                MessageList.Items[oldIndex].Focused = true;
            }
        }
        finally
        {
            MessageList.EndUpdate();
        }
    }

    public bool AddFilter()
    {
        string filter = FilterMessageEdit.Text.Trim();
        string replacement = ReplacementEdit.Text.Trim();
        if (filter.Length == 0)
        {
            host.ShowError("请输入过滤消息！");
            FilterMessageEdit.Focus();
            return false;
        }

        string normalized = TrimAll(filter);
        if (host.Messages.Any(item => string.Equals(TrimAll(item.Message), normalized, StringComparison.OrdinalIgnoreCase)))
        {
            host.ShowError("此过滤消息已经存在！");
            FilterMessageEdit.Focus();
            return false;
        }
        if (!host.CanFilterMessage(normalized))
        {
            host.ShowError("增加失败！");
            return false;
        }

        host.Messages.Add(new ViewList2FilterMessage { Message = normalized, Replacement = replacement });
        RefreshList();
        SaveButton.Enabled = true;
        return true;
    }

    public bool DeleteSelected()
    {
        ViewList2FilterMessage? record = SelectedRecord;
        if (record is null) return false;
        int index = host.Messages.IndexOf(record);
        if (index < 0 || !host.Messages.Remove(record))
        {
            host.ShowError("删除失败！");
            return false;
        }
        RefreshList();
        ChangeButton.Enabled = false;
        DeleteButton.Enabled = false;
        SaveButton.Enabled = true;
        return true;
    }

    public bool ChangeSelected()
    {
        string filter = TrimAll(FilterMessageEdit.Text.Trim());
        string replacement = ReplacementEdit.Text.Trim();
        // Preserve Delphi's Find(input) guard: it does not compare that input with
        // the selected row before changing the selected row's replacement text.
        if (!host.Messages.Any(item => string.Equals(item.Message, filter, StringComparison.OrdinalIgnoreCase)))
            return false;
        ViewList2FilterMessage? selected = SelectedRecord;
        if (selected is null) return false;
        selected.Replacement = replacement;
        RefreshList();
        SaveButton.Enabled = true;
        return true;
    }

    public void Save()
    {
        host.SaveMessages();
        SaveButton.Enabled = false;
    }

    public void OnSelectionChanged()
    {
        ViewList2FilterMessage? record = SelectedRecord;
        if (record is not null)
        {
            FilterMessageEdit.Text = record.Message;
            ReplacementEdit.Text = record.Replacement;
            ChangeButton.Enabled = true;
            DeleteButton.Enabled = true;
        }
        else
        {
            ChangeButton.Enabled = false;
            DeleteButton.Enabled = false;
        }
    }

    public int SelectedIndex => MessageList.SelectedIndices.Count > 0 ? MessageList.SelectedIndices[0] : -1;

    private ViewList2FilterMessage? SelectedRecord => MessageList.SelectedItems.Count > 0
        ? MessageList.SelectedItems[0].Tag as ViewList2FilterMessage
        : null;

    private Button MakeButton(string text, int x, Action action)
    {
        var button = new Button { Text = text, Location = new Point(x, 408), Size = new Size(97, 25) };
        button.Click += (_, _) => action();
        return button;
    }

    private static string TrimAll(string value)
    {
        string trimmed = value.Trim();
        return new string(trimmed.Where(character => character >= '\u0020' && character <= '\u00ff').ToArray());
    }
}
