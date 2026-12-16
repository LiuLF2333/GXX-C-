using System.Drawing;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        string dfmPath = Path.Combine(AppContext.BaseDirectory, "GeneralConfig.dfm");
        string dfm = File.ReadAllText(dfmPath);
        var host = new FakeHost();
        host.Settings.MessageServerAddress = "192.0.2.77";
        host.Settings.MessageServerPort = 4901;
        host.Settings.SqliteDatabaseName = Path.Combine(Path.GetTempPath(), "GeneralConfig-check.db");

        using var form = new GeneralConfigForm(host);
        Dictionary<string, TextBox> text = GetTextControls(form);
        AssertDfmTextDefaults(dfm, text);

        InvokePrivate(form, "LoadSettings");
        Assert(text["SqliteDBName"].Text == host.Settings.SqliteDatabaseName,
            "Open-time settings replace the DFM SQLite edit default.");
        Assert(text["MsgSrvAddr"].Text == "127.0.0.1" && text["MsgSrvPort"].Text == "4900",
            "Open retains the DFM message-server values because the Pascal Open handler does not assign them.");

        var radios = GetField<Dictionary<string, RadioButton>>(form, "_radios");
        Assert(radios["BDE"].Checked && !radios["Sqlite"].Checked,
            "The default BDE setting is selected when SQLite is disabled.");
        Assert(radios["BDE"].Enabled && !radios["Sqlite"].Enabled,
            "SQLite selection remains disabled while BDE is selected.");
        Assert(text["TestLevel"].Enabled == false && text["TestGold"].Enabled == false && text["TestUserLimit"].Enabled == false,
            "Test detail edits are disabled when test mode is off.");

        Assert(form.SaveNetwork(), "Valid default network values save.");
        Assert(host.Settings.MessageServerAddress == "127.0.0.1" && host.Settings.MessageServerPort == 4900,
            "Network save persists the retained message-server edit values.");
        Assert(host.GetWrite("Server", "MsgSrvAddr") == "127.0.0.1" && host.GetWrite("Server", "MsgSrvPort") == "4900",
            "Network save writes message-server values to the Server section.");

        text["ServerIndex"].Text = "12";
        var checks = GetField<Dictionary<string, CheckBox>>(form, "_checks");
        checks["TestServer"].Checked = true;
        text["TestLevel"].Text = "1";
        text["TestGold"].Text = "2";
        text["TestUserLimit"].Text = "3";
        Assert(form.SaveServerInfo(), "Valid server settings save.");
        Assert(host.GetWrite("Server", "ServerIndex") == "7",
            "The validated ServerIndex edit is not assigned; the current global value is written, matching the commented Pascal assignment.");
        Assert(host.GetWrite("Server", "TestServer") == "-1",
            "True TestServer is written using Delphi BoolToStr numeric form.");
        Assert(host.GetWrite("Setup", "UseSqliteDB") == "False",
            "Database mode is persisted in the Setup section.");

        string tempRoot = Path.Combine(Path.GetTempPath(), "GeneralConfig-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            string[] keys = ["GuildDir", "VentureDir", "ConLogDir", "CastleDir", "EnvirDir", "MapDir", "NoticeDir", "PlugDir", "BoxsDir"];
            foreach (string key in keys)
            {
                string directory = Path.Combine(tempRoot, key);
                Directory.CreateDirectory(directory);
                text[key].Text = directory + Path.DirectorySeparatorChar;
            }

            string guildFile = Path.Combine(tempRoot, "guild.dat");
            File.WriteAllText(guildFile, "temporary validation fixture");
            text["GuildFile"].Text = guildFile;

            Assert(form.SaveDirectories(), "Temporary valid directory settings save.");
            Assert(host.GetWrite("Share", "GuildFile") == guildFile,
                "The guild file path is written to the Share section.");
            Assert(host.GetWrite("Share", "BoxsDir") == text["BoxsDir"].Text,
                "The boxes directory is written to the Share section.");
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }

        Console.WriteLine("GeneralConfig DFM defaults and runtime save checks passed.");
        return 0;
    }

    private static void AssertDfmTextDefaults(string dfm, Dictionary<string, TextBox> controls)
    {
        var controlNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["GateAddr"] = "EditGateAddr", ["GatePort"] = "EditGatePort",
            ["IDSAddr"] = "EditIDSAddr", ["IDSPort"] = "EditIDSPort",
            ["DBAddr"] = "EditDBAddr", ["DBPort"] = "EditDBPort",
            ["LogServerAddr"] = "EditLogServerAddr", ["LogServerPort"] = "EditLogServerPort",
            ["MsgSrvAddr"] = "EditMsgSrvAddr", ["MsgSrvPort"] = "EditMsgSrvPort",
            ["ServerName"] = "EditGameName", ["ServerIndex"] = "EditServerIndex",
            ["ServerNumber"] = "EditServerNumber", ["TestLevel"] = "EditTestLevel",
            ["TestGold"] = "EditTestGold", ["TestUserLimit"] = "EditTestUserLimit",
            ["UserFull"] = "EditUserFull", ["DBName"] = "EditDBName",
            ["SqliteDBName"] = "edtSqlite", ["GuildDir"] = "EditGuildDir",
            ["GuildFile"] = "EditGuildFile", ["ConLogDir"] = "EditConLogDir",
            ["CastleDir"] = "EditCastleDir", ["EnvirDir"] = "EditEnvirDir",
            ["MapDir"] = "EditMapDir", ["NoticeDir"] = "EditNoticeDir",
            ["PlugDir"] = "EditPlugDir", ["VentureDir"] = "EditVentureDir",
            ["BoxsDir"] = "edtBoxsDir"
        };

        foreach ((string key, string componentName) in controlNames)
        {
            string? expected = GetDfmText(dfm, componentName);
            Assert(expected is not null, $"DFM declares edit component {componentName}.");
            Assert(controls[key].Text == expected,
                $"{componentName} initial text matches GeneralConfig.dfm (expected '{expected}', got '{controls[key].Text}').");
        }
    }

    private static string? GetDfmText(string dfm, string componentName)
    {
        Match component = Regex.Match(dfm,
            $"(?ms)^[ \\t]*object[ \\t]+{Regex.Escape(componentName)}:[ \\t]*TEdit\\b\\r?\\n(?<body>.*?)^[ \\t]*end[ \\t]*\\r?$");
        if (!component.Success)
            return null;

        Match text = Regex.Match(component.Groups["body"].Value, "(?m)^[ \\t]*Text[ \\t]*=[ \\t]*'(?<value>[^']*)'[ \\t]*\\r?$");
        return text.Success ? text.Groups["value"].Value : string.Empty;
    }

    private static Dictionary<string, TextBox> GetTextControls(GeneralConfigForm form) =>
        GetField<Dictionary<string, TextBox>>(form, "_text");

    private static T GetField<T>(object target, string name) where T : class
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"Missing field {name}.");
        return (T)(field.GetValue(target) ?? throw new InvalidOperationException($"Field {name} is null."));
    }

    private static void InvokePrivate(object target, string name)
    {
        MethodInfo method = target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"Missing method {name}.");
        method.Invoke(target, null);
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private sealed class FakeHost : IGeneralConfigHost
    {
        private readonly Dictionary<(string Section, string Key), string> _writes = new();

        public GeneralConfigSettings Settings { get; } = new();
        public int CurrentServerIndex => 7;
        public Color HintColor { get; set; } = Color.LightGoldenrodYellow;
        public bool IsIpAddress(string value) => IPAddress.TryParse(value, out _);

        public void WriteString(string section, string key, string value) => _writes[(section, key)] = value;
        public void WriteInteger(string section, string key, int value) => _writes[(section, key)] = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        public void WriteBoolean(string section, string key, bool value) => _writes[(section, key)] = value ? "True" : "False";

        public string? GetWrite(string section, string key) => _writes.GetValueOrDefault((section, key));
    }
}
