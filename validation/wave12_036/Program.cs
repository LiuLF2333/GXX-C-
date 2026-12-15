const string delphiFile = "SelGateSendQueue.pas";
const string managedFile = "SelGateAcceptExWorkedThread.cs";

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, delphiFile));
string managed = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, managedFile));
string delphiGetBuffer = ExtractBetween(
    delphi,
    "function TSendQueue.GetBuffer(ComOBJ: PIOCPCommObj): Boolean;",
    "function TSendQueue.GetSendQueue");
string managedWriter = ExtractBetween(
    managed,
    "public sealed class TIOCPWriter",
    "/// <summary>Framed receive loop");

Require(delphiGetBuffer.Contains("Result := False;", StringComparison.Ordinal),
    "SelGate Delphi GetBuffer initializes idle/failure result to false");
Require(delphiGetBuffer.Contains("if InSend then", StringComparison.Ordinal),
    "SelGate Delphi GetBuffer only processes send completions while InSend");
Require(delphiGetBuffer.Contains("Result := True;", StringComparison.Ordinal)
        && delphiGetBuffer.Contains("InSend := False;", StringComparison.Ordinal),
    "a drained SelGate send resets InSend and reports success");
Require(delphiGetBuffer.Contains("DynPacket := GetDynPacket(ComOBJ);", StringComparison.Ordinal)
        && delphiGetBuffer.Contains("Result := AddBuffer2(ComOBJ, pInBuffer, nSize);", StringComparison.Ordinal),
    "a completed fixed buffer promotes its next dynamic packet");
Require(!delphiGetBuffer.Contains("IsFreed", StringComparison.Ordinal)
        && !delphiGetBuffer.Contains("Freed", StringComparison.Ordinal),
    "SelGate Delphi GetBuffer has no freed-queue short circuit");

// SelGate's staged writer has a different, channel-driven contract from LoginGate's
// TSendQueue: it waits for packets and owns partial Socket.SendAsync retries inside
// its worker. There is no completion callback when the queue is idle, and deleting
// a user removes/completes the channel rather than retaining a freed queue node.
Require(managedWriter.Contains("Channel.CreateUnbounded<byte[]>", StringComparison.Ordinal)
        && managedWriter.Contains("await foreach (var packet in Queue.Reader.ReadAllAsync(User.Lifetime.Token)", StringComparison.Ordinal),
    "SelGate managed send path waits on its per-user channel");
Require(managedWriter.Contains("while (offset < packet.Length)", StringComparison.Ordinal)
        && managedWriter.Contains("Socket.SendAsync(packet.AsMemory(offset)", StringComparison.Ordinal),
    "SelGate managed send path completes partial socket writes within its worker");
Require(managedWriter.Contains("TryWrite(bytes)", StringComparison.Ordinal)
        && managedWriter.Contains("state.Queue.Writer.TryComplete()", StringComparison.Ordinal),
    "SelGate managed send path enqueues packets and completes the queue on removal");
Require(!managedWriter.Contains("GetBuffer(", StringComparison.Ordinal)
        && !managedWriter.Contains("InSend", StringComparison.Ordinal)
        && !managedWriter.Contains("IsFreed", StringComparison.Ordinal),
    "SelGate staged writer does not expose LoginGate's completion/freed-node API");

Console.WriteLine("Wave12/036 SelGate send-queue mapping checks passed.");

static string ExtractBetween(string source, string start, string end)
{
    int startIndex = source.IndexOf(start, StringComparison.Ordinal);
    if (startIndex < 0) throw new InvalidOperationException($"Missing source anchor: {start}");
    int endIndex = source.IndexOf(end, startIndex + start.Length, StringComparison.Ordinal);
    if (endIndex < 0) throw new InvalidOperationException($"Missing source anchor: {end}");
    return source[startIndex..endIndex];
}

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
