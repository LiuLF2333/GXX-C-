using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using GameOfGeeM2.CSharp.MircroServer;

ValidateGateCountNarrowing();
await ValidateUnknownDataTypeIsIgnored();
Console.WriteLine("MicroServer port-listener parity checks passed.");

static void ValidateGateCountNarrowing()
{
    MethodInfo addConnections = typeof(MicroPortRuntime).GetMethod(
        "AddUpdateConnection", BindingFlags.Static | BindingFlags.NonPublic)
        ?? throw new MissingMethodException("MicroPortRuntime.AddUpdateConnection");
    addConnections.Invoke(null, [65537]);
    try
    {
        GateRecord? reply = null;
        using var session = new GateProtocolSession(record => reply = record);
        byte[] request = new byte[GateRecord.Size];
        new GateRecord(GateRecord.ExpectedMagic, GateRecord.RequestIdent, 0, 0, 0).Write(request);
        session.Receive(request);
        Check(reply is { Ident: GateRecord.ReplyIdent, Count: 1 },
            "Int32 connection count narrows directly to a Delphi Word");
    }
    finally
    {
        addConnections.Invoke(null, [-65537]);
    }
}

static async Task ValidateUnknownDataTypeIsIgnored()
{
    string oldRoot = MicroPortRuntime.RootPath;
    string oldPassword = MicroPortRuntime.ServerPassword;
    string directory = Path.Combine(Path.GetTempPath(), "micro-port-listener-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    MicroPortRuntime.RootPath = directory;
    MicroPortRuntime.ServerPassword = string.Empty;
    try
    {
        var resources = new DelegateMicroResourceProvider
        {
            WholeFile = _ => MicroServeResult.Data([0x42])
        };
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        ushort port = checked((ushort)((IPEndPoint)probe.LocalEndpoint).Port);
        probe.Stop();

        await using var listener = new PortListener(resources) { Address = "127.0.0.1", Port = port };
        Check(listener.StartListen(), "test listener starts");
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port);
        NetworkStream stream = client.GetStream();

        await stream.WriteAsync(Request(MicroProtocolIds.CmSocketConnect, 0, []));
        byte[] response = new byte[MicroClientHeader.Size];
        await stream.ReadExactlyAsync(response);
        Check(BinaryPrimitives.ReadUInt16LittleEndian(response.AsSpan(8, 2)) == MicroProtocolIds.WmConnectReturn,
            "connection handshake succeeds before resource requests");

        byte[] path = "sample.dat"u8.ToArray();
        await stream.WriteAsync(Request(MicroProtocolIds.CmUpdateBuffer, byte.MaxValue, path));
        using (var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(250)))
        {
            byte[] unexpected = new byte[MicroClientHeader.Size];
            try
            {
                int read = await stream.ReadAsync(unexpected, timeout.Token);
                Check(read == 0, "unknown DataType emits no response");
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                // No response arrived within the observation window, matching Delphi's empty case arm.
            }
        }

        await stream.WriteAsync(Request(MicroProtocolIds.CmUpdateBuffer, (byte)MicroDataType.FileOther, path));
        await stream.ReadExactlyAsync(response);
        Check(BinaryPrimitives.ReadUInt16LittleEndian(response.AsSpan(8, 2)) == MicroProtocolIds.WmData &&
              BinaryPrimitives.ReadInt32LittleEndian(response.AsSpan(16, 4)) == 1,
            "listener remains usable after ignoring an unknown DataType");
        byte[] body = new byte[1];
        await stream.ReadExactlyAsync(body);
        Check(body[0] == 0x42, "known resource request still returns its payload");
    }
    finally
    {
        MicroPortRuntime.RootPath = oldRoot;
        MicroPortRuntime.ServerPassword = oldPassword;
        Directory.Delete(directory, recursive: true);
    }
}

static byte[] Request(ushort ident, byte dataType, byte[] body)
{
    byte[] frame = new byte[MicroClientHeader.Size + body.Length];
    BinaryPrimitives.WriteUInt32LittleEndian(frame, MicroClientHeader.SocketFlag);
    BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(4), 1);
    BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(8), ident);
    frame[10] = dataType;
    BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(12), 0);
    BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(16), (uint)body.Length);
    body.CopyTo(frame, MicroClientHeader.Size);
    return frame;
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}
