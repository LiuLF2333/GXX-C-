using System.Reflection;
using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.LoginSrv;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        CheckSourceButtonAndIntegerSemantics();
        var defaults = new LSShare.TConfig();
        using (var defaultForm = new GateSetForm(defaults, () => { }))
        {
            TextBox[] addresses = Field<TextBox[]>(defaultForm, "_gateAddresses");
            CheckBox[] enabled = Field<CheckBox[]>(defaultForm, "_gateEnabled");
            Require(addresses[0].Text == "210.121.143.202", "DFM first gate default");
            Require(addresses[1].Text == "210.121.143.203", "DFM second gate default");
            Require(enabled.All(check => check.Checked), "DFM enable defaults");
        }

        var config = new LSShare.TConfig { nRouteCount = 1 };
        LSShare.TGateRoute route = config.GateRoute[0];
        route.sServerName = "GameA";
        route.sTitle = "Main";
        route.sRemoteAddr = "10.0.0.1";
        route.sPublicAddr = "203.0.113.1";
        int saveCount = 0;
        using var form = new GateSetForm(config, () => saveCount++);
        Require(form.AcceptButton is null && form.CancelButton is null,
            "DFM does not assign Enter/Escape defaults");
        form.RefRouteList();
        TextBox[] gateAddresses = Field<TextBox[]>(form, "_gateAddresses");
        CheckBox[] gateEnabled = Field<CheckBox[]>(form, "_gateEnabled");
        for (int i = 0; i < 10; i++)
        {
            gateAddresses[i].Text = $"10.1.0.{i + 1}:500{i}";
            gateEnabled[i].Checked = i % 2 == 0;
        }
        Field<TextBox>(form, "_privateAddress").Text = "10.0.0.2";
        Field<TextBox>(form, "_publicAddress").Text = "203.0.113.2";
        Require(form.TrySaveSelectedRoute(out _), "valid route save");
        Require(saveCount == 1 && route.sRemoteAddr == "10.0.0.2", "host persistence and remote address");
        Require(route.Gate[9].sIPaddr == "10.1.0.10", "last gate IP: " + route.Gate[9].sIPaddr);
        Require(route.Gate[9].nPort == 5009, "last gate port: " + route.Gate[9].nPort);
        Require(!route.Gate[9].boEnable, "last gate enable: " + route.Gate[9].boEnable);

        gateAddresses[4].Text = "10.1.0.5:0";
        Require(!form.TrySaveSelectedRoute(out string error) && error.Length > 0, "reject zero port");
        Require(saveCount == 1, "invalid route is not persisted");

        for (int i = 0; i < gateAddresses.Length; i++)
            gateAddresses[i].Text = $"10.1.0.{i + 1}:{(i == 0 ? "$1388" : (5000 + i).ToString())}";
        Require(form.TrySaveSelectedRoute(out _) && route.Gate[0].nPort == 5000,
            "Delphi StrToIntDef accepts dollar-prefixed hexadecimal ports");
        Require(saveCount == 2, "hex-port route save persists once");

        for (int i = 0; i < gateAddresses.Length; i++)
            gateAddresses[i].Text = $"10.1.0.{i + 1}:{(i == 0 ? "0x1388" : (5000 + i).ToString())}";
        Require(!form.TrySaveSelectedRoute(out _) && route.Gate[0].nPort == 5000,
            "Delphi integer parser rejects 0x-prefixed ports without mutating the route");
        Require(saveCount == 2, "invalid 0x port does not persist");
        Console.WriteLine("GateSet smoke tests passed.");
    }

    private static void CheckSourceButtonAndIntegerSemantics()
    {
        string dfm = Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "GateSet.dfm")));
        Require(!dfm.Contains("Default", StringComparison.Ordinal) &&
                !dfm.Contains("Cancel = True", StringComparison.Ordinal),
            "GateSet DFM declares no default Enter or Escape button");
        string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GateSet.pas"));
        Require(pas.Contains("StrToIntDef(sPort, 0)", StringComparison.Ordinal),
            "Delphi GateSet parses ports with StrToIntDef");
    }

    private static T Field<T>(object instance, string name) =>
        (T)(instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(instance)
            ?? throw new InvalidOperationException("Missing field " + name));

    private static void Require(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException("Failed: " + name);
    }
}
