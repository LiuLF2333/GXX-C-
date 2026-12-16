using System.Drawing;
using System.Windows.Forms;

#pragma warning disable WFO1000 // Public properties mirror the Delphi form API.
namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Application services used by the mission-NPC page editor.</summary>
public interface IMissionNpcPageHost
{
    IReadOnlyList<string> GetMissionPageCaptions();
    /// <summary>Matches M2Share.GetMissionPageCaption against the persisted global list.</summary>
    bool ContainsMissionPageCaption(string caption);
    void SaveMissionPageCaptions(IReadOnlyList<string> captions);
    void SendMissionNpc();
    void ShowError(string message, string title);
    DialogResult ShowModal(IWin32Window? owner, Form dialog);
}

/// <summary>Delphi-equivalent editor state, separated so all list operations can be tested without a UI.</summary>
public sealed class MissionNpcPageEditorState
{
    private readonly IMissionNpcPageHost _host;
    private readonly List<string> _captions = new();

    public MissionNpcPageEditorState(IMissionNpcPageHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    public IReadOnlyList<string> Captions => _captions;
    public int SelectedIndex { get; private set; } = -1;
    public string EditText { get; set; } = string.Empty;
    public bool DeleteEnabled { get; private set; }
    public bool SaveEnabled { get; private set; }

    /// <summary>Matches Open: AddStrings is called, so repeated calls append to the local list.</summary>
    public void Open()
    {
        _captions.AddRange(_host.GetMissionPageCaptions());
    }

    public void Select(int index)
    {
        SelectedIndex = index >= 0 && index < _captions.Count ? index : -1;
        if (SelectedIndex >= 0)
        {
            EditText = _captions[SelectedIndex];
            DeleteEnabled = true;
        }
        else
        {
            DeleteEnabled = false;
        }
    }

    public void DeleteSelected()
    {
        if (SelectedIndex < 0 || SelectedIndex >= _captions.Count) return;
        _captions.RemoveAt(SelectedIndex);
        SelectedIndex = -1;
        DeleteEnabled = false;
        SaveEnabled = true;
    }

    public bool Add()
    {
        string caption = TrimDelphiWhitespace(EditText);
        if (caption.Length == 0)
        {
            _host.ShowError("请输入页面名称！", "错误信息");
            return false;
        }

        // Deliberately checks the host's persisted list, as the original calls
        // GetMissionPageCaption rather than searching this unsaved list box.
        if (_host.ContainsMissionPageCaption(caption))
        {
            _host.ShowError("此页面名称已经在列表中了！", "错误信息");
            return false;
        }

        _captions.Add(caption);
        SaveEnabled = true;
        return true;
    }

    // System.SysUtils.Trim removes ASCII control characters and space (U+0000..U+0020).
    // .NET string.Trim also removes Unicode whitespace such as NBSP and ideographic space.
    private static string TrimDelphiWhitespace(string value)
    {
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= ' ') start++;
        while (end > start && value[end - 1] <= ' ') end--;
        return value[start..end];
    }

    public void Save()
    {
        _host.SaveMissionPageCaptions(_captions.ToArray());
        SaveEnabled = false;
    }

    public void MoveUp()
    {
        int index = SelectedIndex;
        if (index <= 0 || index >= _captions.Count) return;
        string caption = _captions[index];
        _captions.RemoveAt(index);
        _captions.Insert(index - 1, caption);
        SelectedIndex = index - 1;
        SaveEnabled = true;
    }

    public void MoveDown()
    {
        int index = SelectedIndex;
        if (index < 0 || index >= _captions.Count - 1) return;
        string caption = _captions[index];
        _captions.RemoveAt(index);
        _captions.Insert(index + 1, caption);
        SelectedIndex = index + 1;
        SaveEnabled = true;
    }

    public void SendToClient() => _host.SendMissionNpc();
}

/// <summary>WinForms migration of TFrmMissionNpcPageEditDlg.</summary>
public sealed class MissionNpcPageEditDialog : Form
{
    private readonly IMissionNpcPageHost _host;
    private readonly MissionNpcPageEditorState _state;
    private readonly ListBox _captions = new();
    private readonly TextBox _edit = new();
    private readonly Button _add = new();
    private readonly Button _delete = new();
    private readonly Button _save = new();
    private readonly Button _send = new();
    private readonly Button _up = new();
    private readonly Button _down = new();
    private bool _syncingState;

    public MissionNpcPageEditDialog(IMissionNpcPageHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _state = new MissionNpcPageEditorState(host);

        Text = "任务NPC页面编辑";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = true;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(317, 209);
        Font = new Font("Microsoft Sans Serif", 8.25F, FontStyle.Regular, GraphicsUnit.Point);

        var group = new GroupBox { Text = "任务NPC页面", Bounds = new Rectangle(8, 4, 177, 197), TabIndex = 0 };
        _captions.SetBounds(8, 16, 161, 169);
        _captions.IntegralHeight = false;
        _captions.TabIndex = 0;
        _captions.SelectedIndexChanged += (_, _) =>
        {
            if (_syncingState) return;
            _state.Select(_captions.SelectedIndex);
            SyncState();
        };
        group.Controls.Add(_captions);
        Controls.Add(group);

        _add = MakeButton("增加(&A)", 192, 98, 73, 25, 1, (_, _) => AddCaption());
        _delete = MakeButton("删除(&D)", 192, 124, 73, 25, 2, (_, _) => { _state.Select(_captions.SelectedIndex); _state.DeleteSelected(); SyncState(); });
        _save = MakeButton("保存(&S)", 192, 150, 73, 25, 3, (_, _) => SaveCaptions());
        _edit.SetBounds(192, 16, 121, 21);
        _edit.TabIndex = 4;
        _edit.TextChanged += (_, _) => _state.EditText = _edit.Text;
        Controls.Add(_edit);
        _send = MakeButton("更新到客户端(&R)", 192, 176, 129, 25, 5, (_, _) => _state.SendToClient());
        _up = MakeButton("↑", 192, 42, 33, 25, 6, (_, _) => { _state.Select(_captions.SelectedIndex); _state.MoveUp(); SyncState(); });
        _down = MakeButton("↓", 192, 68, 33, 25, 7, (_, _) => { _state.Select(_captions.SelectedIndex); _state.MoveDown(); SyncState(); });
        SyncState();
    }

    public IReadOnlyList<string> MissionPageCaptions => _state.Captions;
    public string EditMissionPage { get => _edit.Text; set => _edit.Text = value ?? string.Empty; }
    public bool DeleteEnabled => _delete.Enabled;
    public bool SaveEnabled => _save.Enabled;

    public DialogResult Open(IWin32Window? owner = null)
    {
        _state.Open();
        SyncState();
        return _host.ShowModal(owner, this);
    }

    public void SelectCaption(int index)
    {
        _captions.SelectedIndex = index >= 0 && index < _captions.Items.Count ? index : -1;
        _state.Select(_captions.SelectedIndex);
        SyncState();
    }

    public bool AddCaption() { _state.EditText = _edit.Text; bool added = _state.Add(); SyncState(); return added; }
    public void DeleteCaption() { _state.Select(_captions.SelectedIndex); _state.DeleteSelected(); SyncState(); }
    public void SaveCaptions() { _state.Save(); SyncState(); }
    public void MoveCaptionUp() { _state.Select(_captions.SelectedIndex); _state.MoveUp(); SyncState(); }
    public void MoveCaptionDown() { _state.Select(_captions.SelectedIndex); _state.MoveDown(); SyncState(); }
    public void SendMissionNpc() => _state.SendToClient();

    private Button MakeButton(string text, int left, int top, int width, int height, int tabIndex, EventHandler click)
    {
        var button = new Button { Text = text, Bounds = new Rectangle(left, top, width, height), TabIndex = tabIndex };
        if (text.StartsWith("删除", StringComparison.Ordinal)) button.Enabled = false;
        if (text.StartsWith("保存", StringComparison.Ordinal)) button.Enabled = false;
        button.Click += click;
        Controls.Add(button);
        return button;
    }

    private void SyncState()
    {
        _syncingState = true;
        try
        {
            _captions.BeginUpdate();
            _captions.Items.Clear();
            foreach (string caption in _state.Captions) _captions.Items.Add(caption);
            _captions.SelectedIndex = _state.SelectedIndex;
            _captions.EndUpdate();

            if (_edit.Text != _state.EditText) _edit.Text = _state.EditText;
            _delete.Enabled = _state.DeleteEnabled;
            _save.Enabled = _state.SaveEnabled;
        }
        finally
        {
            _syncingState = false;
        }
    }
}
