using System.Reflection;
using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static class Program
{
    [STAThread]
    private static int Main()
    {
        static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "OnlineMsg.pas"));
        string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "OnlineMsg.dfm"));
        int create = pas.IndexOf("procedure TfrmOnlineMsg.FormCreate", StringComparison.Ordinal);
        int add = pas.IndexOf("procedure TfrmOnlineMsg.ButtonAddClick", create, StringComparison.Ordinal);
        string createSource = pas[create..add];
        Check(create >= 0 && add > create && createSource.Contains("StrList.LoadFromFile(StrListFile)", StringComparison.Ordinal) &&
              createSource.Contains("StrList.SaveToFile(StrListFile)", StringComparison.Ordinal) &&
              !createSource.Contains("try", StringComparison.OrdinalIgnoreCase),
            "Delphi FormCreate allows message-list load and initial save failures to propagate");
        Check(pas.Contains("ComboBoxMsg.Items.IndexOf(Msg)", StringComparison.Ordinal) &&
              dfm.Contains("Style = csSimple", StringComparison.Ordinal),
            "Delphi send button uses exact combo item lookup on a simple-style combo box");

        string root = Path.Combine(Path.GetTempPath(), "wave35-online-msg-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            string blockedSavePath = Path.Combine(root, "not-a-file");
            Directory.CreateDirectory(blockedSavePath);
            bool saveFailed = false;
            try { using var ignored = new OnlineMsgForm(new FakeHost(), blockedSavePath); }
            catch (IOException) { saveFailed = true; }
            catch (UnauthorizedAccessException) { saveFailed = true; }
            Check(saveFailed, "initial message-list save failure reaches the constructor caller");

            string lockedFile = Path.Combine(root, "locked.txt");
            File.WriteAllText(lockedFile, "persisted", Encoding.UTF8);
            bool readFailed = false;
            using (new FileStream(lockedFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                try { using var ignored = new OnlineMsgForm(new FakeHost(), lockedFile); }
                catch (IOException) { readFailed = true; }
                catch (UnauthorizedAccessException) { readFailed = true; }
            }
            Check(readFailed, "message-list read failure reaches the constructor caller");

            string successFile = Path.Combine(root, "messages.txt");
            File.WriteAllText(successFile, "Notice\r\n", Encoding.UTF8);
            using (var form = new OnlineMsgForm(new FakeHost(), successFile))
            {
                var combo = GetField<ComboBox>(form, "_message");
                combo.Items.Add("Notice");
                combo.Text = "notice";
                Invoke(form, "SendFromButton");
                Check(combo.Items.Count == 1 && combo.SelectedIndex == 0,
                    "case-insensitive Delphi exact IndexOf reuses the existing message");
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }

        Console.WriteLine("OnlineMsg Delphi file and item-search boundaries passed.");
        return 0;
    }

    private static T GetField<T>(object target, string name) where T : class =>
        (T)(target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target)
            ?? throw new InvalidOperationException($"Field {name} was not found."));

    private static void Invoke(object target, string name)
    {
        var method = target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"Method {name} was not found.");
        method.Invoke(target, null);
    }
}

sealed class FakeHost : IOnlineMessageHost
{
    public OnlineMessageRestrictions Restrictions { get; } = new();
    public string SystemMessagePrefix => string.Empty;
    public Encoding MessageListEncoding => new UTF8Encoding(false, true);
    public void SendBroadcast(string message, OnlineMessageType type) { }
    public void WriteConfigBoolean(string section, string key, bool value) { }
}
