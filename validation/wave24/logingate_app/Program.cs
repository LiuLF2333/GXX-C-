using System.Reflection;
using GameOfGeeM2.CSharp.LoginGate.App;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException("FAILED: " + message);
}

var parse = typeof(GameOfGeeM2.CSharp.LoginGate.App.Program).GetMethod("TryParseProviderArguments", BindingFlags.Public | BindingFlags.Static)
    ?? throw new MissingMethodException("LoginGate provider argument parser is unavailable.");
var valid = new object?[] { new[] { "--host", "Deploy.LoginGate.dll", "Deploy.Provider" }, null, null, null };
Check((bool)parse.Invoke(null, valid)!, "deployment host args are accepted");
Check((string)valid[1]! == "Deploy.LoginGate.dll" && (string)valid[2]! == "Deploy.Provider", "assembly/type flow to provider loader");

var noHost = new object?[] { Array.Empty<string>(), null, null, null };
Check(!(bool)parse.Invoke(null, noHost)!, "app refuses to start with no host services");
Check(((string)noHost[3]!).Contains("requires a deployment host", StringComparison.Ordinal), "missing host error explains deployment requirement");

var malformed = new object?[] { new[] { "--host", "", "Provider" }, null, null, null };
Check(!(bool)parse.Invoke(null, malformed)!, "empty provider path is rejected");

Console.WriteLine("LoginGate app host entrypoint checks passed.");
