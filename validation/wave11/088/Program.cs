using System.Net.Sockets;
using System.Text;
using GameOfGeeM2.CSharp.TcpListServer;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(!TfrmMain.ShouldClearLog(500), "exactly 500 log lines are retained");
Check(TfrmMain.ShouldClearLog(501), "the 501st log line triggers clearing");

Check(TfrmMain.TryGetDoubleClickRow(2, 4, out int clickedRow) && clickedRow == 2,
    "the row under the double-click is returned");
Check(!TfrmMain.TryGetDoubleClickRow(-1, 4, out _), "blank-space hit does not return a selected row");
Check(!TfrmMain.TryGetDoubleClickRow(4, 4, out _), "out-of-range hit does not return a row");

Check(TfrmMain.IsStartRequested(["-Start"]), "single Delphi -Start argument is accepted");
Check(TfrmMain.IsStartRequested(["-sTaRt"]), "startup argument comparison is case-insensitive");
Check(!TfrmMain.IsStartRequested([]), "no startup argument is ignored");
Check(!TfrmMain.IsStartRequested(["-Start", "extra"]), "extra arguments suppress startup");
Check(!TfrmMain.IsStartRequested(["other", "-Start"]), "startup argument must be the only argument");

using (var listener = new TcpListListener(0, () => null, _ => { }))
{
    Check(listener.Start(), "ephemeral listener starts");
    using var client = new TcpClient();
    await client.ConnectAsync("127.0.0.1", listener.BoundPort);
    using var stream = client.GetStream();
    await stream.WriteAsync(Request("missing.txt"));
    await stream.FlushAsync();

    await Task.Delay(100);
    Check(client.Connected, "missing list request leaves the connection open");
    Check(!(client.Client.Poll(0, SelectMode.SelectRead) && client.Client.Available == 0),
        "missing list request does not produce a disconnect");
    Check(client.Client.Available == 0, "missing list request sends no response bytes");

    // A subsequent malformed request is rejected and closes the connection, proving
    // the first empty response did not already terminate its request loop.
    byte[] badMagic = BitConverter.GetBytes(0u).Concat(BitConverter.GetBytes(1)).Concat(new byte[] { (byte)'x' }).ToArray();
    await stream.WriteAsync(badMagic);
    await stream.FlushAsync();
    var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(3);
    bool closed = false;
    while (DateTime.UtcNow < deadline)
    {
        if (client.Client.Poll(100_000, SelectMode.SelectRead) && client.Client.Available == 0)
        {
            closed = true;
            break;
        }
    }
    Check(closed, "subsequent malformed request closes the connection");
}

Console.WriteLine("TcpListServer task 088 checks passed.");

static byte[] Request(string name)
{
    byte[] payload = Encoding.ASCII.GetBytes(name);
    return BitConverter.GetBytes(0x5676CF96u)
        .Concat(BitConverter.GetBytes(payload.Length))
        .Concat(payload)
        .ToArray();
}
