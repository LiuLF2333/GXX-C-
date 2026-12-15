using GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// Allocation retention/free threshold vectors from TIocpCore.GetIsFreeIOData.
Check(!IocpUtils.ShouldFreeIoData(8192, 5, 8192), "receive-sized buffer stays pooled");
Check(!IocpUtils.ShouldFreeIoData(5120, 5, 8192), "max-overlapped send buffer stays pooled");
Check(IocpUtils.ShouldFreeIoData(5121, 5, 8192), "other allocation size may be freed");
Check(IocpUtils.ShouldFreeIoData(uint.MaxValue, 5, 8192), "large noncanonical allocation is freeable");
Check(!IocpUtils.ShouldFreeIoData(0, 1u << 22, 8192), "Delphi LongWord shift wraps at 32 bits");

// Chunking vectors include exact multiple, remainder and the empty-send boundary.
Check(IocpUtils.EnumerateSendChunkSizes(0, 5).SequenceEqual(Array.Empty<uint>()), "empty payload has no chunks");
Check(IocpUtils.EnumerateSendChunkSizes(5120, 5).SequenceEqual(new uint[] { 5120 }), "one exact chunk");
Check(IocpUtils.EnumerateSendChunkSizes(10241, 5).SequenceEqual(new uint[] { 5120, 5120, 1 }), "split at 5 KiB with exact remainder");
bool rejectedZeroChunk = false;
try { _ = IocpUtils.EnumerateSendChunkSizes(1, 0).ToArray(); }
catch (ArgumentOutOfRangeException) { rejectedZeroChunk = true; }
Check(rejectedZeroChunk, "zero KiB maximum is rejected instead of hanging");

int sleeps = 0;
int wouldBlockCount = 0;
int[] outcomes = { IocpUtils.WsaWouldBlock, IocpUtils.ErrorSuccess };
int cursor = 0;
var retried = IocpUtils.PostSendWithSourceRetryPolicy(() => outcomes[cursor++], _ => sleeps++, ref wouldBlockCount);
Check(retried.ErrorCode == 0 && retried.AttemptCount == 2 && retried.DelayCount == 1 && sleeps == 1 && wouldBlockCount == 0,
    "WOULDBLOCK followed by success retries once and does not increment persistent count");

outcomes = new[] { IocpUtils.WsaWouldBlock, IocpUtils.WsaWouldBlock }; cursor = 0; sleeps = 0; wouldBlockCount = 0;
var exhausted = IocpUtils.PostSendWithSourceRetryPolicy(() => outcomes[cursor++], _ => sleeps++, ref wouldBlockCount);
Check(exhausted.ErrorCode == IocpUtils.WsaWouldBlock && exhausted.AttemptCount == 2 && sleeps == 2 && wouldBlockCount == 1,
    "two would-block attempts sleep twice and increment only once after exhausting retries");

outcomes = new[] { IocpUtils.WsaWouldBlock }; cursor = 0; sleeps = 0; wouldBlockCount = 5;
var capped = IocpUtils.PostSendWithSourceRetryPolicy(() => outcomes[cursor++], _ => sleeps++, ref wouldBlockCount);
Check(capped.AttemptCount == 1 && capped.DelayCount == 0 && wouldBlockCount == 5,
    "count five exits immediately without sleeping or incrementing");

outcomes = new[] { IocpUtils.WsaIoPending }; cursor = 0; wouldBlockCount = 0;
var pending = IocpUtils.PostSendWithSourceRetryPolicy(() => outcomes[cursor++], _ => throw new Exception("unexpected sleep"), ref wouldBlockCount);
Check(pending.ErrorCode == 0 && pending.AttemptCount == 1 && !pending.StopSending,
    "IO_PENDING counts as accepted overlapped send");

outcomes = new[] { IocpUtils.WsaConnectionReset }; cursor = 0; wouldBlockCount = 0;
var reset = IocpUtils.PostSendWithSourceRetryPolicy(() => outcomes[cursor++], _ => throw new Exception("unexpected sleep"), ref wouldBlockCount);
Check(reset.ErrorCode == IocpUtils.WsaConnectionReset && reset.AttemptCount == 1 && reset.StopSending,
    "connection reset is returned immediately");
outcomes = new[] { IocpUtils.WsaNetworkReset }; cursor = 0;
var netReset = IocpUtils.PostSendWithSourceRetryPolicy(() => outcomes[cursor++], _ => throw new Exception("unexpected sleep"), ref wouldBlockCount);
Check(netReset.ErrorCode == IocpUtils.WsaNetworkReset && netReset.AttemptCount == 1,
    "network reset preserves WSAENETRESET code");
outcomes = new[] { 10014 }; cursor = 0;
var otherError = IocpUtils.PostSendWithSourceRetryPolicy(() => outcomes[cursor++], _ => throw new Exception("unexpected sleep"), ref wouldBlockCount);
Check(otherError.ErrorCode == 10014 && otherError.AttemptCount == 1,
    "unmapped socket error passes through unchanged");

Check(!IocpUtils.ShouldReportReceivePostError(IocpUtils.WsaIoPending), "pending receive is normal");
foreach (int expected in new[] { 10053, 10054, 10058, 10038 })
    Check(!IocpUtils.ShouldReportReceivePostError(expected), $"disconnect receive error {expected} is suppressed");
Check(IocpUtils.ShouldReportReceivePostError(10014), "unlisted receive error remains reportable");

Check(IocpUtils.ClassifyQueuedFailure(IocpUtils.ErrorNetNameDeleted, false) == QueuedFailureDisposition.CloseWithoutError,
    "ERROR_NETNAME_DELETED closes quietly");
Check(IocpUtils.ClassifyQueuedFailure(10061, true) == QueuedFailureDisposition.CloseWithError,
    "failed connect completion closes with its error");
Check(IocpUtils.ClassifyQueuedFailure(10061, false) == QueuedFailureDisposition.ProcessNormally,
    "other completion failures go through normal processing");

Console.WriteLine("IocpUtils compatibility vectors passed.");
