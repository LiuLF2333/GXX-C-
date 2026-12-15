using System.Diagnostics;
using System.Threading;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Source-compatible packed-lock primitives from M2Locker.pas. The Delphi
/// algorithm masks with $FFFFFFFC, uses bit 0 as writer intent and increments
/// readers by two. Its mask prevents a second reader from matching a state of
/// two; its writer timeout path performs a second wait for state one while
/// retaining the failed result. These legacy outcomes are preserved for
/// differential callers.
/// </summary>
public static class DelphiPackedLockPolicy
{
    private const int WriterBit = 1;
    private const int PackedMask = unchecked((int)0xFFFFFFFC);

    public static bool BeginRead(ref int state, TimeSpan? timeout = null, Action? yield = null)
    {
        long started = Stopwatch.GetTimestamp();
        TimeSpan limit = timeout ?? TimeSpan.FromSeconds(1);
        while (true)
        {
            int currentReference = Volatile.Read(ref state) & PackedMask;
            if (Stopwatch.GetElapsedTime(started) >= limit) return false;
            if (Interlocked.CompareExchange(ref state, unchecked(currentReference + 2), currentReference) == currentReference)
                return true;
            (yield ?? (() => Thread.Yield()))();
        }
    }

    public static void EndRead(ref int state) => Interlocked.Add(ref state, -2);

    public static bool BeginWrite(ref int state, TimeSpan? timeout = null, Action? yield = null)
    {
        TimeSpan limit = timeout ?? TimeSpan.FromSeconds(1);
        Action doYield = yield ?? (() => Thread.Yield());
        long started = Stopwatch.GetTimestamp();
        bool result = true;
        while (true)
        {
            int currentReference = Volatile.Read(ref state) & PackedMask;
            if (Stopwatch.GetElapsedTime(started) >= limit)
            {
                result = false;
                break;
            }
            if (Interlocked.CompareExchange(ref state, unchecked(currentReference + WriterBit), currentReference) == currentReference)
                break;
            doYield();
        }

        if (!result)
        {
            started = Stopwatch.GetTimestamp();
            while (true)
            {
                if (Stopwatch.GetElapsedTime(started) >= limit) return false;
                if (Volatile.Read(ref state) == WriterBit) return false;
                doYield();
            }
        }
        return true;
    }

    public static void EndWrite(ref int state) => Volatile.Write(ref state, 0);
}
