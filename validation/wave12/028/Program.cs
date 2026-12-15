using GameOfGeeM2.CSharp.M2Engine.Forms;

CheckSuccess(changedCrc: true, throwAfterCrcUpdate: false, expectedSend: true);
CheckSuccess(changedCrc: false, throwAfterCrcUpdate: false, expectedSend: false);
// Delphi updates the compressed payload and CRC before SaveToFile, inside a swallowed exception
// handler. A file error therefore still leaves a changed CRC that the UI handler sends.
CheckSuccess(changedCrc: true, throwAfterCrcUpdate: true, expectedSend: true);

var sendFailure = new RecordingHost { TextVariableListCrcValue = 40, ThrowOnSend = true };
using (var form = new uFrmCustomItemProperty(sendFailure))
{
    form.Show();
    var (tabs, editor, save) = GetTextTab(form);
    tabs.SelectedTab = editor.Parent as TabPage;
    editor.Text = "line one\r\nline two";
    var text = editor.Text;
    Check(save.Enabled, "editing text enables its save button");
    sendFailure.Events.Clear();
    try
    {
        save.PerformClick();
        throw new InvalidOperationException("expected send failure");
    }
    catch (IOException ex) when (ex.Message == "send") { }

    Check(sendFailure.Events.SequenceEqual(new[]
    {
        $"text-set:{text}", "crc-read:40", "save", "crc-read:41", "send"
    }), "send exception follows save and CRC comparison, without later button disable");
    Check(save.Enabled, "send exception propagates and leaves the button enabled");
}

Console.WriteLine("Wave12/028 custom item text-variable save checks passed.");

static void CheckSuccess(bool changedCrc, bool throwAfterCrcUpdate, bool expectedSend)
{
    var host = new RecordingHost
    {
        TextVariableListCrcValue = 40,
        ChangeCrcOnSave = changedCrc,
        ThrowAfterCrcUpdate = throwAfterCrcUpdate
    };
    using var form = new uFrmCustomItemProperty(host);
    form.Show();
    var (tabs, editor, save) = GetTextTab(form);
    tabs.SelectedTab = editor.Parent as TabPage;
    editor.Text = "alpha\r\nbeta";
    var text = editor.Text;
    Check(save.Enabled, "editing text enables its save button");
    host.Events.Clear();

    save.PerformClick();

    var expected = new List<string>
    {
        $"text-set:{text}", "crc-read:40", "save", $"crc-read:{(changedCrc ? 41 : 40)}"
    };
    if (expectedSend) expected.Add("send");
    Check(host.Events.SequenceEqual(expected),
        $"save order and CRC send decision (changed={changedCrc}, throws={throwAfterCrcUpdate}): {string.Join(" | ", host.Events)}");
    Check(host.TextVariableListText == text, "edited text is copied to host before saving");
    Check(!save.Enabled, "successful or swallowed-save-error path disables the button");
}

static (TabControl Tabs, RichTextBox Editor, Button Save) GetTextTab(uFrmCustomItemProperty form)
{
    var tabs = form.Controls.OfType<TabControl>().Single();
    var textTab = tabs.TabPages.Cast<TabPage>().Single(page => page.Text == "Text变量");
    var editor = textTab.Controls.OfType<RichTextBox>().Single();
    var footer = textTab.Controls.OfType<Panel>().Single(panel => panel.Dock == DockStyle.Bottom);
    var save = footer.Controls.OfType<Button>().Single();
    return (tabs, editor, save);
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RecordingHost : ICustomItemPropertyHost
{
    private string _text = string.Empty;
    private uint _crc;

    public List<string> Events { get; } = [];
    public bool ChangeCrcOnSave { get; init; } = true;
    public bool ThrowAfterCrcUpdate { get; init; }
    public bool ThrowOnSend { get; init; }
    public bool IsStartReady => true;

    public uint TextVariableListCrcValue
    {
        get => _crc;
        init => _crc = value;
    }

    public string TextVariableListText
    {
        get => _text;
        set
        {
            _text = value;
            Events.Add($"text-set:{value}");
        }
    }

    public uint TextVariableListCrc
    {
        get
        {
            Events.Add($"crc-read:{_crc}");
            return _crc;
        }
    }

    public bool GetPropertyCheck(int oneBasedIndex) => false;
    public void SetPropertyCheck(int oneBasedIndex, bool value) { }
    public string GetPropertyBindName(int oneBasedIndex) => string.Empty;
    public void SetPropertyBindName(int oneBasedIndex, string value) { }
    public void WriteSetupBoolean(string key, bool value) { }
    public void WriteSetupString(string key, string value) { }
    public uint CustomPropertyConfigCrc => 0;
    public void RebuildCustomItemPropertyConfig() { }
    public void SendCustomItemPropertyConfig() { }

    public void SaveCustomItemPropertyTextVariableList()
    {
        Events.Add("save");
        if (ChangeCrcOnSave) _crc++;
        if (ThrowAfterCrcUpdate) throw new IOException("file save");
    }

    public void SendCustomItemPropertyTextVariableList()
    {
        Events.Add("send");
        if (ThrowOnSend) throw new IOException("send");
    }
}
