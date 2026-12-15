namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Host operations used by the reconstructed uMirUpdateGate port.</summary>
public interface IGatePortChangeHost
{
    /// <summary>Reads edtGatePort.Text once, without applying Trim.</summary>
    string? GatePortText { get; }

    /// <summary>Delphi SysUtils.StrToInt-compatible conversion; conversion errors propagate.</summary>
    int StrToInt(string value);

    /// <summary>Writes the g_GatePort global only after conversion succeeds.</summary>
    void SetGatePort(int value);
}

/// <summary>Exact behavior of TfrmMain.edtGatePortChange.</summary>
public static class GatePortChangePolicy
{
    public static void Handle(IGatePortChangeHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        string text = host.GatePortText ?? string.Empty;
        int port = host.StrToInt(text);
        host.SetGatePort(port);
    }
}
