using GameOfGeeM2.CSharp.SelGate;

var delays = new List<int>();
var manager = new TGameServerManager(() => new TClientThread(), ms => delays.Add(ms));
var server = new TIOCPServer(new ManagedIOCPServerPlatform(), new ManagedIOCPWorkerFactory());
using (var composition = new ManagedSelGateServerComposition(manager, server))
{
    var connection = composition.GameServerManager.InitGameServer(5101, "127.0.0.1");
    composition.RunServerManager.InitServer(7101, connection);
    if (composition.ServerStack.Accepter.ServerInfo.Count != 1)
        throw new Exception("listener was not registered");
    if (composition.ServerStack.Accepter.Active)
        throw new Exception("transport must remain inactive before explicit StartService");
    composition.GameServerManager.CloseAllGameServers();
    if (delays.Count != 1 || delays[0] != 50)
        throw new Exception("CloseAllGameServer did not preserve Delphi delay");
    if (connection.Active)
        throw new Exception("CloseAllGameServer did not deactivate the client");
}
// Dispose is intentionally idempotent at each underlying manager boundary.
manager.Dispose();
server.Dispose();
Console.WriteLine("SelGate transport lifecycle checks passed");
