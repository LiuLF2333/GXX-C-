using System.Net;
using System.Net.Sockets;
using GameOfGeeM2.CSharp.M2Engine;

namespace GameOfGeeM2.CSharp.RunGate.App;

/// <summary>Process-level loopback smoke for the actual asynchronous TCP composition.</summary>
internal static class RunGateM2LinkSmoke
{
    public static async Task<bool> RunAsync()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var endpoint = (IPEndPoint)listener.LocalEndpoint;
        uint tick = 100;
        using var link = new RunGateM2Link("127.0.0.1", checked((ushort)endpoint.Port), 60, () => tick);
        var acceptedTask = listener.AcceptSocketAsync();
        link.Start();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        using Socket peer = await acceptedTask.WaitAsync(timeout.Token).ConfigureAwait(false);

        byte[] handshake = await ReadPacketAsync(peer, timeout.Token).ConfigureAwait(false);
        AssertHeader(handshake, identifier: 15, socket: RunGateM2Link.SourceVersion, gateType: 5);
        byte[] magicRequest = await ReadPacketAsync(peer, timeout.Token).ConfigureAwait(false);
        AssertHeader(magicRequest, identifier: 16, socket: 0, gateType: 0);

        int warningCount = 0;
        link.Log += message =>
        {
            if (message.Contains("M2 要求更新网关版本至 20240101", StringComparison.Ordinal))
                Interlocked.Increment(ref warningCount);
        };

        // M2 answers GM_RUN_GATE_MAGICS with an empty control frame in the current
        // source. Delphi's receiver has no case for identifier 16, so also verify
        // that a future body/list extension is consumed and ignored.
        byte[] magicResponse = RunGateWireProtocol.CreateOutgoingFrame(
            identifier: 16, socket: 0, gateSocketIndex: 0, userListIndex: 0,
            message: null, payload: new byte[] { 0x51, 0x4D, 0x00 });
        await SendAllAsync(peer, magicResponse, timeout.Token).ConfigureAwait(false);
        await WaitForPacketsAsync(link, expected: 1, timeout.Token).ConfigureAwait(false);
        if (link.ProtocolFailed || link.ReceivedPackets != 1)
            throw new InvalidOperationException("M2 magic-list response was rejected by the control link.");

        // GM_RUN_GATE_VER is warning-only in RunGateUtils.pas. It logs the same
        // warning five times but keeps the connection active for later packets.
        byte[] versionWarning = new RunGateMessageHeader(
            RunGateWireProtocol.RunGateCode, 20240101, 5, 15, 0, 0).Encode();
        await SendAllAsync(peer, versionWarning, timeout.Token).ConfigureAwait(false);
        await WaitForPacketsAsync(link, expected: 2, timeout.Token).ConfigureAwait(false);
        await WaitForWarningsAsync(() => Volatile.Read(ref warningCount), expected: 5, timeout.Token).ConfigureAwait(false);
        if (link.ProtocolFailed || !link.IsConnected || warningCount != 5)
            throw new InvalidOperationException($"M2 version warning was not Delphi-compatible (connected={link.IsConnected}, protocolFailed={link.ProtocolFailed}, warnings={warningCount}).");

        tick = unchecked(tick + 45001);
        link.Poll();
        byte[] heartbeat = await ReadPacketAsync(peer, timeout.Token).ConfigureAwait(false);
        AssertHeader(heartbeat, identifier: 4, socket: 0, gateType: 0);

        byte[] receiveOk = new RunGateMessageHeader(RunGateWireProtocol.RunGateCode, 0, 0, 7, 0, 0).Encode();
        await SendAllAsync(peer, receiveOk, timeout.Token).ConfigureAwait(false);
        byte[] acknowledgement = await ReadPacketAsync(peer, timeout.Token).ConfigureAwait(false);
        AssertHeader(acknowledgement, identifier: 7, socket: 0, gateType: 0);

        byte[] serverCheck = new RunGateMessageHeader(RunGateWireProtocol.RunGateCode, 0, 0, 3, 0, 0).Encode();
        await SendAllAsync(peer, serverCheck, timeout.Token).ConfigureAwait(false);
        await WaitForPacketsAsync(link, expected: 3, timeout.Token).ConfigureAwait(false);
        if (link.ReceivedPackets != 3 || link.ProtocolFailed)
            throw new InvalidOperationException($"M2 control packets were not all received (packets={link.ReceivedPackets}, protocolFailed={link.ProtocolFailed}).");

        link.Stop();
        Console.WriteLine("RunGate M2 loopback smoke passed: TCP connect, version handshake, magic-list request, heartbeat send, and server-check receive.");
        return true;
    }

    private static async Task<byte[]> ReadPacketAsync(Socket socket, CancellationToken token)
    {
        byte[] bytes = new byte[RunGateMessageHeader.Size];
        int offset = 0;
        while (offset < bytes.Length)
        {
            int received = await socket.ReceiveAsync(bytes.AsMemory(offset), SocketFlags.None, token).ConfigureAwait(false);
            if (received == 0) throw new EndOfStreamException("M2 link closed before a control header arrived.");
            offset += received;
        }
        return bytes;
    }

    private static async Task SendAllAsync(Socket socket, byte[] bytes, CancellationToken token)
    {
        int offset = 0;
        while (offset < bytes.Length)
            offset += await socket.SendAsync(bytes.AsMemory(offset), SocketFlags.None, token).ConfigureAwait(false);
    }

    private static async Task WaitForPacketsAsync(RunGateM2Link link, long expected, CancellationToken token)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(2);
        while (link.ReceivedPackets < expected && DateTime.UtcNow < deadline)
            await Task.Delay(10, token).ConfigureAwait(false);
    }

    private static async Task WaitForWarningsAsync(Func<int> warningCount, int expected, CancellationToken token)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(2);
        while (warningCount() < expected && DateTime.UtcNow < deadline)
            await Task.Delay(10, token).ConfigureAwait(false);
    }

    private static void AssertHeader(byte[] bytes, ushort identifier, int socket, ushort gateType)
    {
        var header = RunGateMessageHeader.Decode(bytes);
        if (header.Code != RunGateWireProtocol.RunGateCode || header.Identifier != identifier ||
            header.Socket != socket || header.GateSocketIndex != gateType || header.Length != 0)
            throw new InvalidOperationException($"Unexpected M2 control header: {Convert.ToHexString(bytes)}");
    }
}
