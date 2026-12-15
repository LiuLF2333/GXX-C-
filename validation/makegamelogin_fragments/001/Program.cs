using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

internal static class Program
{
    private static void Main()
    {
        VerifyDirectoryExtraction();
        VerifyWritesAndOrdering();
        VerifyFailureLeavesModalResultUnchanged();
        Console.WriteLine("MakeGameLogin fragment 001 checks passed.");
    }

    private static void VerifyDirectoryExtraction()
    {
        Assert(TFrmClientConfigDlgBtnOkClick.GetExecutableDirectory(@"C:\Game\MakeGameLogin.exe") == @"C:\Game\", "Windows directory with trailing slash");
        Assert(TFrmClientConfigDlgBtnOkClick.GetExecutableDirectory("/opt/game/MakeGameLogin.exe") == "/opt/game/", "slash directory with trailing slash");
        Assert(TFrmClientConfigDlgBtnOkClick.GetExecutableDirectory("MakeGameLogin.exe") == string.Empty, "relative executable has no directory");
        Assert(TFrmClientConfigDlgBtnOkClick.GetExecutableDirectory("C:MakeGameLogin.exe") == "C:", "drive-relative executable keeps drive prefix");
    }

    private static void VerifyWritesAndOrdering()
    {
        var host = new FakeHost(@"C:\Game\MakeGameLogin.exe");
        for (int i = 0; i < host.ClientConfig.Length; i++) host.ClientConfig[i] = i % 3 == 1;
        host.ClientConfigEx[0] = true;
        for (int i = 0; i < host.HumManuallyCustomHits.Length; i++) host.HumManuallyCustomHits[i] = (i - 2) * 17;

        TFrmClientConfigDlgBtnOkClick.Execute(host);

        Assert(host.CreatedPath == @"C:\Game\Config.ini", "executable-relative Config.ini path");
        Assert(host.Ini.Writes.Count == 102, "exact number of persisted keys");
        for (int i = 0; i <= 95; i++)
            Assert(host.Ini.Writes[i] == ("bool", "Setup", "Checked" + i, host.ClientConfig[i].ToString()), "Checked key sequence " + i);
        Assert(host.Ini.Writes[96] == ("bool", "Setup", "CheckedEx0", "True"), "CheckedEx key");
        for (int i = 0; i <= 4; i++)
            Assert(host.Ini.Writes[97 + i] == ("int", "Setup", "HumManuallyCustomHits" + i, host.HumManuallyCustomHits[i].ToString()), "manual hit key sequence " + i);
        Assert(host.Ini.IsDisposed, "INI disposed");
        Assert(host.ModalResultValue == TFrmClientConfigDlgBtnOkClick.MrOk, "mrOk assigned");
        Assert(host.Events.SequenceEqual(["create", "dispose", "modal:1"]), "dispose precedes mrOk");
    }

    private static void VerifyFailureLeavesModalResultUnchanged()
    {
        var host = new FakeHost("ConfigLauncher.exe");
        host.Ini.ThrowOnWriteNumber = 7;
        try
        {
            TFrmClientConfigDlgBtnOkClick.Execute(host);
            throw new InvalidOperationException("write exception should propagate");
        }
        catch (IOException ex) when (ex.Message == "write failed") { }

        Assert(host.Ini.IsDisposed, "INI disposed after a write exception");
        Assert(host.ModalResultValue == 0, "mrOk not assigned after a write exception");
        Assert(host.Events.SequenceEqual(["create", "dispose"]), "failure ordering");
    }

    private static void Assert(bool condition, string scenario)
    {
        if (!condition) throw new InvalidOperationException(scenario);
    }

    private sealed class FakeHost : IClientConfigDlgBtnOkHost
    {
        public FakeHost(string executableName)
        {
            ExecutableName = executableName;
            Ini = new FakeIni(() => Events.Add("dispose"));
        }

        public string ExecutableName { get; }
        public bool[] ClientConfig { get; } = new bool[96];
        public bool[] ClientConfigEx { get; } = new bool[1];
        public int[] HumManuallyCustomHits { get; } = new int[5];
        public FakeIni Ini { get; }
        public string? CreatedPath { get; private set; }
        public int ModalResultValue { get; private set; }
        public List<string> Events { get; } = [];

        public IClientConfigDlgIniFile CreateIniFile(string fileName)
        {
            CreatedPath = fileName;
            Events.Add("create");
            return Ini;
        }

        public int ModalResult
        {
            set
            {
                ModalResultValue = value;
                Events.Add("modal:" + value);
            }
        }
    }

    private sealed class FakeIni : IClientConfigDlgIniFile
    {
        private readonly Action _onDispose;
        public FakeIni(Action onDispose) => _onDispose = onDispose;
        public List<(string Kind, string Section, string Key, string Value)> Writes { get; } = [];
        public int? ThrowOnWriteNumber { get; set; }
        public bool IsDisposed { get; private set; }

        public void WriteBool(string section, string key, bool value) => Record("bool", section, key, value.ToString());
        public void WriteInteger(string section, string key, int value) => Record("int", section, key, value.ToString());

        private void Record(string kind, string section, string key, string value)
        {
            if (ThrowOnWriteNumber == Writes.Count + 1) throw new IOException("write failed");
            Writes.Add((kind, section, key, value));
        }

        public void Dispose()
        {
            IsDisposed = true;
            _onDispose();
        }
    }
}
