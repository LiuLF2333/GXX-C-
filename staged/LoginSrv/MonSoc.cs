// Managed port of GameOfGeeM2/LoginSrv/MonSoc.pas.
// The VCL form, JSocket server, timer, and MasSock global state are injected.
// Delphi 10.3 uses Unicode strings; the monitor protocol is ASCII-compatible.
using System;
using System.Collections.Generic;
using System.Linq;

namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>Fields read from each FrmMasSoc.m_ServerList entry by MonTimerTimer.</summary>
public sealed record MonitoredServerStatus(
    string ServerName,
    int ServerIndex,
    int OnlineCount,
    uint KeepAliveTick);

/// <summary>A monitor client connection supporting the source's SendText/Close operations.</summary>
public interface IMonSocConnection
{
    void SendText(string text);
    void Close();
}

/// <summary>
/// Host-owned JSocket/FrmMasSoc bridge. SnapshotServerList must return a stable
/// list for the duration of MonTimerTimer, equivalent to the source list reads.
/// GetTickCount is the same wrapping 32-bit Windows tick source as GetTickCount.
/// </summary>
public interface IMonSocHost
{
    uint GetTickCount();
    IReadOnlyList<MonitoredServerStatus> SnapshotServerList();
    IReadOnlyList<IMonSocConnection> SnapshotMonitorConnections();
}

/// <summary>
/// Behavior slice of TFrmMonSoc. FormCreate disables the listener. StartService
/// intentionally remains a no-op because the Delphi method executes `exit;`
/// before reading configuration or setting the socket active.
/// </summary>
public sealed class TFrmMonSoc
{
    private readonly IMonSocHost _host;

    public TFrmMonSoc(IMonSocHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <summary>Matches the DFM/FormCreate state of MonSocket.Active.</summary>
    public bool MonSocketActive { get; private set; }

    /// <summary>Equivalent to FormCreate: the monitor listener starts inactive.</summary>
    public void FormCreate() => MonSocketActive = false;

    /// <summary>
    /// Kept as the exact source behavior. The statements that configure and start
    /// MonSocket occur after an unconditional Delphi `exit;` and are unreachable.
    /// </summary>
    public void StartService() { }

    /// <summary>
    /// Builds the exact semicolon/slash status line and broadcasts it to every
    /// active monitor connection. Empty server slots are encoded as -/-/-/-;.
    /// Freshness uses unsigned 32-bit tick subtraction to preserve GetTickCount
    /// wraparound behavior and the strict &lt; 30000 threshold.
    /// </summary>
    public string MonTimerTimer()
    {
        IReadOnlyList<MonitoredServerStatus> servers = _host.SnapshotServerList();
        var message = new System.Text.StringBuilder();

        foreach (MonitoredServerStatus server in servers)
        {
            if (!string.IsNullOrEmpty(server.ServerName))
            {
                message.Append(server.ServerName)
                    .Append('/').Append(server.ServerIndex)
                    .Append('/').Append(server.OnlineCount)
                    .Append('/');

                // Delphi evaluates GetTickCount in the row loop, so a scan that crosses
                // the 30-second boundary may classify adjacent servers differently.
                uint age = unchecked(_host.GetTickCount() - server.KeepAliveTick);
                message.Append(age < 30_000 ? "正常 ;" : "超时 ;");
            }
            else
            {
                // Preserve the Delphi assignment here (rather than appending): a blank
                // server slot resets previously formatted rows in this timer tick.
                message.Clear().Append("-/-/-/-;");
            }
        }

        string payload = servers.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + ";" + message;

        foreach (IMonSocConnection connection in _host.SnapshotMonitorConnections())
            connection.SendText(payload);

        return payload;
    }

    /// <summary>Matches MonSocketClientError: suppress the error and close that socket.</summary>
    public static int MonSocketClientError(IMonSocConnection socket, int errorCode)
    {
        ArgumentNullException.ThrowIfNull(socket);
        socket.Close();
        return 0;
    }
}
