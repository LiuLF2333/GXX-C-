namespace GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

/// <summary>Host operation used by Delphi Misc.KickUser/CloseIPConnect.</summary>
public interface IWave9_015_OutOfConnectionMessageHost
{
    int ServerObjectId { get; }
    void SendDefMessage(int ident, int serverObjectId, int param1, int param2, int param3, string message);
}

/// <summary>Exact SM_OUTOFCONNECTION message invocation from SelGate/Misc.pas.</summary>
public static class Wave9_015_OutOfConnectionMessagePolicy
{
    public const ushort SM_OUTOFCONNECTION = GameOfGeeM2.CSharp.Common.ServerProtocolConstants.SmOutOfConnection;

    public static void Send(IWave9_015_OutOfConnectionMessageHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.SendDefMessage(SM_OUTOFCONNECTION, host.ServerObjectId, 0, 0, 0, string.Empty);
    }
}
