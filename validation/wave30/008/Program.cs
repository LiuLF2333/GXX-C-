using System.Reflection;
using GameOfGeeM2.CSharp.ClientHge;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pascalSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ClMain.pas"));
Require(pascalSource.Contains("if (Msg.wParam = SC_RESTORE) then begin", StringComparison.Ordinal),
    "Delphi restores the device only for the exact SC_RESTORE command value");

var recorder = DispatchProxy.Create<IClientMainHost, RecordingHost>();
var host = (RecordingHost)(object)recorder;
var client = new ClMain(recorder);
MethodInfo appMessage = typeof(ClMain).GetMethod("AppMessage", BindingFlags.Instance | BindingFlags.NonPublic)
    ?? throw new MissingMethodException(typeof(ClMain).FullName, "AppMessage");

Invoke(appMessage, client, 0x0112u, (nuint)0xF120u);
Require(host.Calls.SequenceEqual(new[]
    {
        nameof(IClientMainHost.RestoreScreenMode),
        nameof(IClientMainHost.RestoreCanvasDevice)
    }), "SC_RESTORE forwards the display and device restore callbacks in source order");

host.Calls.Clear();
Invoke(appMessage, client, 0x0112u, (nuint)0xF121u);
Require(host.Calls.Count == 0, "a neighboring system command does not trigger SC_RESTORE handling");

host.Calls.Clear();
Invoke(appMessage, client, 0x0112u, (nuint)0xF12Fu);
Require(host.Calls.Count == 0, "a system command sharing the upper bits does not trigger SC_RESTORE handling");

host.Calls.Clear();
Invoke(appMessage, client, 0x0111u, (nuint)0xF120u);
Require(host.Calls.Count == 0, "SC_RESTORE in a different Windows message does not trigger restore handling");

Console.WriteLine("ClMain SC_RESTORE exact-match checks passed.");

static void Invoke(MethodInfo appMessage, ClMain client, uint message, nuint wParam)
{
    _ = appMessage.Invoke(client, new object?[] { message, wParam, (nint)0 });
}

public class RecordingHost : DispatchProxy
{
    public List<string> Calls { get; } = new();

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);
        Calls.Add(targetMethod.Name);
        if (targetMethod.ReturnType == typeof(void))
            return null;
        return targetMethod.ReturnType == typeof(bool) ? false :
            targetMethod.ReturnType.IsValueType ? Activator.CreateInstance(targetMethod.ReturnType) : null;
    }
}
