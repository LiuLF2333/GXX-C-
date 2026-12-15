using System.Windows.Forms;
using GameOfGeeM2.CSharp.ClientHge;

Application.SetHighDpiMode(HighDpiMode.SystemAware);
Application.EnableVisualStyles();
Application.SetCompatibleTextRenderingDefault(false);

CheckMissingDisplayConfigDefaults();

var tempRoot = Path.Combine(Path.GetTempPath(), "login-start-flow-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tempRoot);
try
{
    File.WriteAllText(Path.Combine(tempRoot, "ServerList.ini"), """
        [0]
        ServerName=Audit Realm
        ServerAddr=203.0.113.21
        ServerPort=7100
        RunGatePassword=gate-key
        ResourceDir=Assets
        GamePlanFile=patch.pak
        MicroAddr=198.51.100.44
        MicroPort=7101
        MicroPassword=patch-key
        MicroMode=True
        ShowOpenDoor=False
        """);
    File.WriteAllText(Path.Combine(tempRoot, "Config.ini"), """
        [GameAccount]
        audit=secret

        [LastGameAccount]
        Account=audit
        """);

    var runtime = new FakeLoginRuntime { SelfResourcePath = tempRoot };
    using var form = new LoginForm(runtime, tempRoot);
    form.Show();
    Application.DoEvents();

    var startButton = FindControl<Button>(form, button => button.Text == "开始游戏");
    Check(startButton is not null, "the form exposes its start-game action");
    startButton!.PerformClick();

    Check(runtime.StartRequested, "starting the selected server marks the runtime start request");
    Check(runtime.ServerAddress == "203.0.113.21" && runtime.ServerPort == 7100,
        "the selected server address and port are copied from ServerList.ini");
    Check(runtime.ResourceDirectory == "Assets" && runtime.SelfResourcePath == Path.GetFullPath(Path.Combine(tempRoot, "Assets")),
        "the configured resource directory is copied and resolved against the executable directory");
    Check(runtime.GamePlanFile == "patch.pak" && runtime.RunGatePassword == "gate-key" && !runtime.ShowOpenDoor,
        "the selected server patch, gate password, and open-door flag are copied to the runtime");
    Check(runtime.AutoUpdate && runtime.UpdateAddress == "198.51.100.44" && runtime.UpdatePort == 7101 && runtime.UpdatePassword == "patch-key",
        "micro-update settings are copied when the selected server enables micro mode");
    Check(runtime.DefaultAccount == "audit" && runtime.DefaultAccountPassword == "secret",
        "the configured default account and its stored password reach the runtime");
}
finally
{
    Directory.Delete(tempRoot, recursive: true);
}

Console.WriteLine("Login server/account/start flow checks passed.");

static void CheckMissingDisplayConfigDefaults()
{
    var directory = Path.Combine(Path.GetTempPath(), "login-display-defaults-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        File.WriteAllText(Path.Combine(directory, "ServerList.ini"), "");
        File.WriteAllText(Path.Combine(directory, "Config.ini"), "[Setup]\r\n");
        var runtime = new LoginRuntime { SelfResourcePath = directory };
        using var form = new LoginForm(runtime, directory);
        form.Show();
        Application.DoEvents();

        Check(!runtime.VSync && runtime.BitCount == 16,
            "missing VSync/BitCount keys preserve Delphi global defaults (False and 16-bit)");
    }
    finally
    {
        Directory.Delete(directory, recursive: true);
    }
}

static T? FindControl<T>(Control parent, Predicate<T> match) where T : Control
{
    foreach (Control child in parent.Controls)
    {
        if (child is T candidate && match(candidate)) return candidate;
        var nested = FindControl(child, match);
        if (nested is not null) return nested;
    }
    return null;
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeLoginRuntime : ILoginRuntime
{
    public bool WindowMode { get; set; } = true;
    public int ScreenWidth { get; set; } = 800;
    public int ScreenHeight { get; set; } = 600;
    public int ClientVersion { get; set; } = 6;
    public int ClientLoginMode { get; set; }
    public bool VSync { get; set; } = true;
    public bool D3DFormat { get; set; }
    public int BitCount { get; set; } = 32;
    public string RunGatePassword { get; set; } = "GxxM2";
    public bool DepthStencil { get; set; } = true;
    public bool Hardware { get; set; } = true;
    public string ServerAddress { get; set; } = "";
    public uint ServerPort { get; set; }
    public string ResourceDirectory { get; set; } = "Resources";
    public string SelfResourcePath { get; set; } = AppContext.BaseDirectory;
    public bool AutoUpdate { get; set; }
    public string UpdateAddress { get; set; } = "";
    public uint UpdatePort { get; set; }
    public string UpdatePassword { get; set; } = "";
    public string GamePlanFile { get; set; } = "Newopui.pak";
    public bool ShowOpenDoor { get; set; } = true;
    public bool UseCustomUi { get; set; } = true;
    public bool ShowPropertyGroupCaption { get; set; } = true;
    public bool Show1024Ui { get; set; }
    public string DefaultAccount { get; set; } = "";
    public string DefaultAccountPassword { get; set; } = "";
    public bool StartRequested { get; set; }
}
