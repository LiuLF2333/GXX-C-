using GameOfGeeM2.CSharp.DBServer.RecoveredHandlers;

var calls = new List<string>();
var output = new List<string>();
Action<string, Func<string, (string GameGateIp, int Port)>, Action<string>> result =
    Wave8_019_TestSelGateButtonTestPolicy.ButtonTestClick;

result("\0\t 10.2.3.4 \u001f", ip =>
{
    calls.Add("resolve:" + ip);
    return ("10.2.3.99", 5101);
}, text =>
{
    calls.Add("write:" + text);
    output.Add(text);
});

Require(calls.SequenceEqual(["resolve:10.2.3.4", "write:10.2.3.99:5101"]), "trim, route and write order");

calls.Clear();
result("\u0001", ip =>
{
    calls.Add("resolve:" + ip);
    return (string.Empty, 0);
}, text =>
{
    calls.Add("write:" + text);
    output.Add(text);
});
Require(calls.SequenceEqual(["resolve:", "write:无此网关设置"]), "empty result message order");

// Delphi's Trim only removes code units <= U+0020; .NET string.Trim also removes NBSP.
Require(Wave8_019_TestSelGateButtonTestPolicy.TrimDelphi("\u00a0 10.2.3.4 \u00a0") == "\u00a0 10.2.3.4 \u00a0", "NBSP is retained");
Require(Wave8_019_TestSelGateButtonTestPolicy.TrimDelphi("\0\u001f") == string.Empty, "control edge range trims to empty");

var failingCalls = 0;
try
{
    result(" 10.2.3.4 ", _ => throw new InvalidOperationException("route failure"), _ => failingCalls++);
    throw new InvalidOperationException("expected route failure");
}
catch (InvalidOperationException exception) when (exception.Message == "route failure")
{
    Require(failingCalls == 0, "failed resolution must not write output");
}

Console.WriteLine("Wave8/019 TestSelGate ButtonTest policy checks passed.");

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
