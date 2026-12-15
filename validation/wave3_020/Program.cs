using GameOfGeeM2.CSharp.MakeGameLogin;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        string root = Path.Combine(Path.GetTempPath(), "plug-client-config-check");
        Directory.CreateDirectory(root);
        string exe = Path.Combine(root, "MakeGameLogin.exe");
        string expectedFolder = Path.Combine(root, "补丁文件夹", "Plugin");

        Equal(expectedFolder, PlugClientConfigRules.GetPluginFolder(exe), "plugin path next to executable");
        Assert(PlugClientConfigRules.IsPluginDllEntry("alpha.dll", false), "dll file accepted");
        Assert(!PlugClientConfigRules.IsPluginDllEntry("alpha.dll", true), "dll-named directory rejected");
        Assert(!PlugClientConfigRules.IsPluginDllEntry(".", false), "dot rejected");
        Assert(!PlugClientConfigRules.IsPluginDllEntry("..", false), "dot-dot rejected");

        var host = new FakeHost(exe);
        host.PluginPaths.Add("old-plugin.dll");
        var form = new TFrmPlugClient(host);
        Equal(630, form.ClientSize.Width, "DFM width");
        Equal(295, form.ClientSize.Height, "DFM height");
        Equal("客户端插件", form.Text, "DFM title");
        form.LoadCurrentPluginList();
        Equal("old-plugin.dll", form.DisplayedPlugins.Single(), "display existing shared paths without scanning");
        Equal(0, host.Enumerations, "display entry does not trigger rescan");
        form.Dispose();

        host.Entries = Enumerable.Range(0, 205)
            .Select(i => new PluginDirectoryEntry($"plugin{i}.dll", false))
            .Prepend(new PluginDirectoryEntry("ignored.dll", true))
            .Prepend(new PluginDirectoryEntry(".", false))
            .Prepend(new PluginDirectoryEntry("..", false))
            .ToArray();
        TFrmPlugClient.ReloadPluginList(host);
        Equal(205, host.PluginPaths.Count, "directories and dot entries excluded");
        Equal(Path.Combine(expectedFolder, "plugin0.dll"), host.PluginPaths[0], "stores full paths");
        Equal(Path.Combine(expectedFolder, "plugin204.dll"), host.PluginPaths[^1], "preserves enumeration order");
        Equal(2, host.ProcessMessageCalls, "processes messages after each 100 search entries");
        Equal(expectedFolder, host.LastFolder, "enumerates expected folder");
        Equal("*.dll", host.LastWildcard, "uses dll wildcard");

        host.Entries = [new PluginDirectoryEntry("kept1.dll", false), new PluginDirectoryEntry("kept2.dll", false)];
        host.EnumerationFailure = new IOException("FindNext-style enumeration failure");
        TFrmPlugClient.ReloadPluginList(host);
        Equal(2, host.PluginPaths.Count, "FindNext failure ends scan without discarding previously found entries");
        Equal(Path.Combine(expectedFolder, "kept2.dll"), host.PluginPaths[^1], "partial results preserve enumeration order");
        host.EnumerationFailure = null;

        host.Entries = null;
        host.PluginPaths.Add("stale.dll");
        TFrmPlugClient.ReloadPluginList(host);
        Equal(0, host.PluginPaths.Count, "failed FindFirst leaves cleared list empty");
        Console.WriteLine("wave3_020: plugin path, filtering, refresh and modal-list behavior passed.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
    }

    private sealed class FakeHost(string executablePath) : IPlugClientConfigHost
    {
        public string ExecutablePath { get; } = executablePath;
        public IList<string> PluginPaths { get; } = new List<string>();
        public IReadOnlyList<PluginDirectoryEntry>? Entries { get; set; } = Array.Empty<PluginDirectoryEntry>();
        public int Enumerations { get; private set; }
        public int ProcessMessageCalls { get; private set; }
        public string? LastFolder { get; private set; }
        public string? LastWildcard { get; private set; }
        public Exception? EnumerationFailure { get; set; }

        public IEnumerable<PluginDirectoryEntry> EnumerateEntries(string folder, string wildcard)
        {
            Enumerations++;
            LastFolder = folder;
            LastWildcard = wildcard;
            if (Entries is null) throw new DirectoryNotFoundException(folder);
            foreach (PluginDirectoryEntry entry in Entries)
                yield return entry;
            if (EnumerationFailure is not null)
                throw EnumerationFailure;
        }

        public void ProcessMessages() => ProcessMessageCalls++;
    }
}
