using GameOfGeeM2.CSharp.LoginGate;

using var composition = new LoginGateIocpComposition(new Host());
if (composition.GatewayCount != 0 || composition.IsStarted)
    throw new InvalidOperationException("fresh composition state mismatch");
var readSet = false;
composition.ConfigureReader((TUserObj user, ReadOnlyMemory<byte> data, ref int consumed) =>
{
    readSet = true;
    consumed = 0;
    return true;
});
if (composition.GateServers.IOCPServer.Reader.OnReadEvent is null)
    throw new InvalidOperationException("reader callback was not composed");
try
{
    composition.Start();
    throw new InvalidOperationException("empty composition started");
}
catch (InvalidOperationException ex) when (ex.Message.Contains("监听端口")) { }
if (readSet) throw new InvalidOperationException("reader callback executed during setup");
var source = File.ReadAllText(Path.Combine("GameOfGeeM2", "CSharpPort", "staged", "LoginGate", "RecoveredSlices", "LoginGateIocpComposition.cs"));
if (!source.Contains("InitGameServer", StringComparison.Ordinal) ||
    !source.Contains("InitServer", StringComparison.Ordinal) ||
    !source.Contains("CloseAllGameServer", StringComparison.Ordinal) ||
    !source.Contains("_delay(80)", StringComparison.Ordinal) ||
    !source.Contains("_delay(20)", StringComparison.Ordinal))
    throw new InvalidOperationException("Delphi server-list lifecycle anchors missing");
Console.WriteLine("LoginGate IOCP composition checks passed");
