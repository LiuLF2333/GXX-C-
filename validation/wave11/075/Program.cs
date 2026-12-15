using System.Reflection;
using System.Text;
using GameOfGeeM2.CSharp.MircroServer;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        string appPath = Path.Combine(Path.GetTempPath(), "mir-update-gate-load-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(appPath);
        try
        {
            File.WriteAllText(Path.Combine(appPath, "!serverinfo.txt"),
                "edge.example:9000 华东\t1" + Environment.NewLine, new UTF8Encoding(false));

            using var form = new TfrmMain(new MirUpdateGateOptions
            {
                AppPath = appPath,
                LegacyEncoding = new UTF8Encoding(false),
                GeoIpLookup = new NoopGeoIpLookup(),
            });
            using var manager = new MirUpdateServerManager(new UTF8Encoding(false));
            typeof(TfrmMain).GetField("_serverManager", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(form, manager);

            typeof(TfrmMain).GetMethod("LoadServerInfo", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(form, null);

            Check(manager.Count == 1, "LoadServerInfo adds one server record");
            MirUpdateServerRecord record = manager[0] ?? throw new InvalidOperationException("server record missing");
            Check(record.Host == "edge.example" && record.Port == 9000 && record.Group == 1,
                "LoadServerInfo parses host, port, and group");
            Check(record.Keyword == "华东", "LoadServerInfo retains the configured keyword");

            FieldInfo eventField = typeof(MirUpdateServerRecord).GetField("HeartbeatReceived",
                BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new MissingFieldException(typeof(MirUpdateServerRecord).FullName, "HeartbeatReceived");
            Delegate? handlers = eventField.GetValue(record) as Delegate;
            Check(handlers?.GetInvocationList().Length == 1,
                "LoadServerInfo subscribes its heartbeat UI handler exactly once");

            Console.WriteLine("MirUpdateGate LoadServerInfo subscription check passed.");
        }
        finally
        {
            Directory.Delete(appPath, recursive: true);
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class NoopGeoIpLookup : IGeoIpLookup
    {
        public void Initialize(string databasePath) { }
        public string Lookup(string ipAddress) => string.Empty;
    }
}
