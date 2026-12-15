using GameOfGeeM2.CSharp.LogDataServer;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var host = new FakeHost();
        using var form = new RemoteQuerySettingsForm(host);
        Assert(form.PortEditor.Value == 9527, "port initialized");
        Assert(form.PasswordEditor.Text == "secret", "password initialized");
        Assert(form.AllowedIpList.Items.Count == 1 && (string)form.AllowedIpList.Items[0]! == "127.0.0.1", "locked initial snapshot");

        Assert(RemoteQuerySettingsForm.IsLegacyIpAddress("202.103.100.20"), "valid IPv4");
        Assert(!RemoteQuerySettingsForm.IsLegacyIpAddress("256.1.2.3"), "component range");
        Assert(!RemoteQuerySettingsForm.IsLegacyIpAddress("1.2.3"), "component count");

        Assert(form.TryAddAddress("202.103.100.20"), "add address");
        Assert(host.SaveIpCount == 1, "add saves while lock held");
        Assert(host.SaveObservedWithLock, "add persistence remains under lock");
        Assert(!form.TryAddAddress("202.103.100.20"), "duplicate ignored");
        Assert(host.SaveIpCount == 1, "duplicate does not save");

        form.AllowedIpList.SelectedIndex = 0;
        Assert(form.DeleteSelectedAddress(), "delete selected row");
        Assert(host.ControlIpList.SequenceEqual(["202.103.100.20"]), "delete shared row");
        Assert(host.SaveIpCount == 2, "delete saves");

        form.ClearAddresses();
        Assert(host.ControlIpList.Count == 0 && form.AllowedIpList.Items.Count == 0, "clear both lists");
        Assert(host.SaveIpCount == 3, "clear saves");

        host.DeleteEvents.Clear();
        host.ControlIpList.Add("10.0.0.1");
        host.ControlIpList.Add("10.0.0.2");
        form.AllowedIpList.Items.Add("10.0.0.1");
        form.AllowedIpList.Items.Add("10.0.0.2");
        form.AllowedIpList.SelectedIndex = 0;
        host.OnLock = () => form.AllowedIpList.SelectedIndex = 1;
        host.OnUnlock = () => form.AllowedIpList.SelectedIndex = 0;
        Assert(form.DeleteSelectedAddress(), "production handler rereads selection inside lock");
        Assert(host.ControlIpList.SequenceEqual(["10.0.0.1"]), "live selection selects global deletion index");
        Assert(form.AllowedIpList.Items.Count == 1 && (string)form.AllowedIpList.Items[0]! == "10.0.0.2",
            "visible deletion rereads selection after unlock");
        Assert(host.DeleteEvents.SequenceEqual(["lock", "delete-global:1", "unlock", "save"]),
            "production handler preserves global-delete, unlock, and save order");

        host.DeleteEvents.Clear();
        host.ControlIpList.Add("10.0.0.2");
        form.AllowedIpList.Items.Add("10.0.0.2");
        form.AllowedIpList.SelectedIndex = 0;
        host.OnLock = null;
        host.OnUnlock = null;
        host.RemoveFailure = new InvalidOperationException("delete failed");
        var saveCount = host.SaveIpCount;
        try
        {
            form.DeleteSelectedAddress();
            throw new InvalidOperationException("expected global deletion failure");
        }
        catch (InvalidOperationException ex) when (ex.Message == "delete failed") { }
        Assert(host.DeleteEvents.SequenceEqual(["lock", "delete-global:0", "unlock"]),
            "production handler unlocks after deletion exception and skips later operations");
        Assert(host.SaveIpCount == saveCount, "failed deletion does not save");
        host.RemoveFailure = null;
        Console.WriteLine("remote query settings smoke checks passed");
    }

    private static void Assert(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
    }

    private sealed class FakeHost : IRemoteQuerySettingsHost
    {
        private readonly object _gate = new();
        public List<string> DeleteEvents { get; } = [];
        public int ControlPort { get; set; } = 9527;
        public string ControlPassword { get; set; } = "secret";
        public string ControlIpFile { get; } = "ControlIP.txt";
        public IList<string> ControlIpList { get; }
        public int SaveIpCount { get; private set; }
        public bool SaveObservedWithLock { get; private set; }
        public Action? OnLock { get; set; }
        public Action? OnUnlock { get; set; }
        public Exception? RemoveFailure
        {
            get => ((RecordingList)ControlIpList).RemoveFailure;
            set => ((RecordingList)ControlIpList).RemoveFailure = value;
        }

        public FakeHost()
        {
            ControlIpList = new RecordingList(DeleteEvents) { "127.0.0.1" };
        }

        public IDisposable LockAllowedControlIps()
        {
            Monitor.Enter(_gate);
            DeleteEvents.Add("lock");
            OnLock?.Invoke();
            return new LockLease(_gate, () => { DeleteEvents.Add("unlock"); OnUnlock?.Invoke(); });
        }

        public void SaveAllowedControlIps(string path)
        {
            DeleteEvents.Add("save");
            SaveObservedWithLock = Monitor.IsEntered(_gate);
            SaveIpCount++;
        }
        public void SaveSetupValues(string iniPath, int port, string password)
        {
            if (iniPath != @".\LogData.ini" || port < 0 || port > 65535) throw new InvalidOperationException("settings");
        }
        private sealed class LockLease(object gate, Action onDispose) : IDisposable
        {
            public void Dispose()
            {
                Monitor.Exit(gate);
                onDispose();
            }
        }

        private sealed class RecordingList(List<string> events) : System.Collections.ObjectModel.Collection<string>
        {
            public Exception? RemoveFailure { get; set; }

            protected override void RemoveItem(int index)
            {
                events.Add($"delete-global:{index}");
                if (RemoveFailure is not null) throw RemoveFailure;
                base.RemoveItem(index);
            }
        }
    }
}
