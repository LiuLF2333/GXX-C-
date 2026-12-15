using GameOfGeeM2.CSharp.SelGate.RecoveredSlices;
using GameOfGeeM2.CSharp.Common;
using System.Text.RegularExpressions;

string misc = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SelGateMisc.pas"));
string common = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Grobal2.pas"));
Match delphiConstant = Regex.Match(common, @"SM_OUTOFCONNECTION\s*=\s*(\d+)", RegexOptions.CultureInvariant);
Check(delphiConstant.Success, "Delphi protocol constant is defined");
Check(misc.Contains("SendDefMessage(SM_OUTOFCONNECTION", StringComparison.Ordinal),
    "Delphi handler sends the protocol constant");
string managedMisc = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Misc.cs"));
Check(managedMisc.Contains("SM_OUTOFCONNECTION = ServerProtocolConstants.SmOutOfConnection", StringComparison.Ordinal),
    "production SelGate constant delegates to the shared protocol constant");
Check(ServerProtocolConstants.SmOutOfConnection.ToString() == delphiConstant.Groups[1].Value,
    "production shared protocol constant matches the Delphi protocol value");
Check(Wave9_015_OutOfConnectionMessagePolicy.SM_OUTOFCONNECTION.ToString() == delphiConstant.Groups[1].Value,
    "recovered policy uses the Delphi protocol value");

var host = new RecordingHost(73);
Wave9_015_OutOfConnectionMessagePolicy.Send(host);
Check(host.Calls.SequenceEqual(new[] { (int.Parse(delphiConstant.Groups[1].Value), 73, 0, 0, 0, string.Empty) }),
    "message identifier, server object, zero parameters, and empty payload match Delphi");

Console.WriteLine("Wave9/015 SelGate out-of-connection message checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RecordingHost(int serverObjectId) : IWave9_015_OutOfConnectionMessageHost
{
    public int ServerObjectId { get; } = serverObjectId;
    public List<(int Ident, int ServerObjectId, int Param1, int Param2, int Param3, string Message)> Calls { get; } = [];

    public void SendDefMessage(int ident, int serverObjectId, int param1, int param2, int param3, string message) =>
        Calls.Add((ident, serverObjectId, param1, param2, param3, message));
}
