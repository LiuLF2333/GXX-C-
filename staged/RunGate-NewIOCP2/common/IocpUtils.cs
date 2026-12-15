using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

/// <summary>
/// Testable compatibility helpers extracted from RunGate-NewIOCP2/common/IocpUtils.pas.
/// The managed IOCP context/core themselves are represented by IocpTcpServer.cs; this file
/// preserves the small source-specific policies that must remain byte/error compatible.
/// </summary>
public static class IocpUtils
{
    public const int ErrorSuccess = 0;
    public const int WsaWouldBlock = 10035;
    public const int WsaIoPending = 997;
    public const int WsaConnectionReset = 10054;
    public const int WsaNetworkReset = 10052;
    public const int ErrorNetNameDeleted = 64;
    public const int MaxSendAttempts = 2;
    public const int SendRetryDelayMilliseconds = 50;
    public const int MaxWouldBlockErrorsBeforeStop = 5;

    /// <summary>
    /// Mirrors TIocpCore.GetIsFreeIOData: buffers of the configured receive size and the
    /// configured maximum-overlapped-send size are retained by the pool; other sizes may free.
    /// maxOverlapBufferSizeKb is in KiB, matching MAX_OVERLAPPEDEX_BUFFER_SIZE shl 10.
    /// </summary>
    public static bool ShouldFreeIoData(uint allocationSizeBytes, uint maxOverlapBufferSizeKb,
        uint receiveDataDefaultSizeBytes)
    {
        uint maxSendBytes = unchecked(maxOverlapBufferSizeKb << 10);
        return allocationSizeBytes != maxSendBytes && allocationSizeBytes != receiveDataDefaultSizeBytes;
    }

    /// <summary>Partitions a pending send using the source's configured KiB-sized chunks.</summary>
    public static IEnumerable<uint> EnumerateSendChunkSizes(uint byteCount, uint maxOverlapBufferSizeKb)
    {
        if (maxOverlapBufferSizeKb == 0) throw new ArgumentOutOfRangeException(nameof(maxOverlapBufferSizeKb));
        ulong maxChunk = (ulong)maxOverlapBufferSizeKb << 10;
        ulong remaining = byteCount;
        while (remaining != 0)
        {
            uint chunk = (uint)Math.Min(remaining, maxChunk);
            yield return chunk;
            remaining -= chunk;
        }
    }

    /// <summary>
    /// Reproduces TIocpCore.PostWSASend's two attempts and persistent WSAEWOULDBLOCK count.
    /// The attempt delegate returns zero for immediate success, WSA_IO_PENDING for an accepted
    /// async operation, or the Winsock error code observed after SOCKET_ERROR. Sleep is injected
    /// so validation can assert exact retries without delaying.
    /// </summary>
    public static SendPostResult PostSendWithSourceRetryPolicy(Func<int> attempt, Action<int>? sleep,
        ref int wouldBlockErrorCount)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        int lastError = ErrorSuccess;
        int attempts = 0;
        int delays = 0;
        for (int i = 1; i <= MaxSendAttempts; i++)
        {
            attempts++;
            int result = attempt();
            if (result == ErrorSuccess || result == WsaIoPending)
                return new SendPostResult(ErrorSuccess, attempts, delays, false);

            if (result == WsaWouldBlock)
            {
                lastError = WsaWouldBlock;
                // The Pascal Exit is before its final InterlockedIncrement.
                if (wouldBlockErrorCount >= MaxWouldBlockErrorsBeforeStop)
                    return new SendPostResult(lastError, attempts, delays, true);
                (sleep ?? ThreadSleep)(SendRetryDelayMilliseconds);
                delays++;
                continue;
            }

            if (result == WsaConnectionReset || result == WsaNetworkReset)
                return new SendPostResult(result, attempts, delays, true);

            return new SendPostResult(result, attempts, delays, true);
        }

        if (lastError == WsaWouldBlock)
            System.Threading.Interlocked.Increment(ref wouldBlockErrorCount);
        return new SendPostResult(lastError, attempts, delays, lastError != ErrorSuccess);
    }

    /// <summary>
    /// The source reports a pending overlapped receive as expected and suppresses these four
    /// disconnect/invalid-socket errors; all other failed WSARecv errors are reported.
    /// </summary>
    public static bool ShouldReportReceivePostError(int errorCode) =>
        errorCode != WsaIoPending && errorCode is not (10053 or 10054 or 10058 or 10038);

    /// <summary>GQCS failure action used by ProcessIOQueued's first two special cases.</summary>
    public static QueuedFailureDisposition ClassifyQueuedFailure(int errorCode, bool isConnectOperation)
    {
        if (errorCode == ErrorNetNameDeleted) return QueuedFailureDisposition.CloseWithoutError;
        if (isConnectOperation) return QueuedFailureDisposition.CloseWithError;
        return QueuedFailureDisposition.ProcessNormally;
    }

    private static void ThreadSleep(int milliseconds) => System.Threading.Thread.Sleep(milliseconds);
}

public readonly record struct SendPostResult(int ErrorCode, int AttemptCount, int DelayCount, bool StopSending);

public enum QueuedFailureDisposition
{
    ProcessNormally,
    CloseWithoutError,
    CloseWithError
}
