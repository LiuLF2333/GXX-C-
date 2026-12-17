using System.Collections.Concurrent;
using System.Diagnostics;
using GameOfGeeM2.CSharp.M2Engine;

internal static class Program
{
    private static int Main()
    {
        CheckSourceAnchors();
        CheckPackedState();
        CheckReadLocksAndDiagnostics();
        CheckWriteTimeoutsAndUnconditionalRelease();
        CheckStringListLockIds();
        CheckCrossThreadReleaseAndExceptionCleanup();
        CheckDisposal();

        Console.WriteLine("Wave 39 / 021 M2Locker parity checks passed.");
        return 0;
    }

    private static void CheckSourceAnchors()
    {
        string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Locker.pas"))
            .Replace("\r\n", "\n", StringComparison.Ordinal);

        Check(source.Contains("{$DEFINE USE_SPINLOCK}", StringComparison.Ordinal),
            "Delphi builds M2Locker with the packed spin-lock implementation");
        Check(source.Contains("CurrentReference := Target and $FFFFFFFC;", StringComparison.Ordinal),
            "Delphi masks the packed state with $FFFFFFFC");
        Check(source.Contains(
                "until InterlockedCompareExchange(Target, CurrentReference + 2, CurrentReference) = CurrentReference;",
                StringComparison.Ordinal),
            "Delphi reader acquisition adds two through a compare-exchange");
        Check(source.Contains("InterlockedExchangeAdd(Target, -2);", StringComparison.Ordinal),
            "EndRead subtracts two unconditionally");
        Check(source.Contains("Target := 0;", StringComparison.Ordinal),
            "EndWrite clears the packed state unconditionally");

        string safeList = Slice(source, "procedure TSafeList.LockR", "procedure TSafeList.UnLockW");
        Check(safeList.Contains("//MainOutMessage('发现死锁:'", StringComparison.Ordinal),
            "TSafeList suppresses failed-read diagnostics");
        Check(safeList.Contains(
                "procedure TSafeList.UnLockR;\nbegin\n{$IFDEF USE_SPINLOCK}\n  EndRead(FLocker);\n  FIsLock := False;",
                StringComparison.Ordinal),
            "TSafeList retains FLockerID after a read unlock");

        string safeStrings = Slice(source, "procedure TSafeStringList.LockR", "procedure TSafeStringList.UnLockW");
        Check(safeStrings.Contains("MainOutMessage('发现死锁:'", StringComparison.Ordinal) &&
              safeStrings.Contains(
                  "procedure TSafeStringList.UnLockR;\nbegin\n{$IFDEF USE_SPINLOCK}\n  EndRead(FLocker);\n  FLockerID := 0;",
                  StringComparison.Ordinal),
            "TSafeStringList diagnoses read timeouts and clears FLockerID on read unlock");

        string critical = Slice(source, "procedure TM2CriticalSection.LockR", "procedure TM2CriticalSection.UnLockW");
        Check(critical.Contains("MainOutMessage('发现死锁:'", StringComparison.Ordinal) &&
              critical.Contains(
                  "procedure TM2CriticalSection.UnLockR;\nbegin\n{$IFDEF USE_SPINLOCK}\n  EndRead(FSection);\n  FLockerID := 0;",
                  StringComparison.Ordinal),
            "TM2CriticalSection diagnoses read timeouts and clears FLockerID on read unlock");
    }

    private static void CheckPackedState()
    {
        int state = 0;
        Check(M2Locker.BeginRead(ref state, TimeSpan.FromMilliseconds(30)) && state == 2,
            "first reader enters and adds two");
        Check(!M2Locker.BeginRead(ref state, TimeSpan.FromMilliseconds(20)) && state == 2,
            "the Delphi mask rejects a second reader while state is two");
        M2Locker.EndRead(ref state);
        Check(state == 0, "EndRead returns the single-reader state to zero");

        Check(M2Locker.BeginWrite(ref state, TimeSpan.FromMilliseconds(30)) && state == 1,
            "writer enters an empty packed state and sets bit zero");
        Check(!M2Locker.BeginWrite(ref state, TimeSpan.FromMilliseconds(20)) && state == 1,
            "writer re-entry times out without changing the writer bit");
        Check(!M2Locker.BeginRead(ref state, TimeSpan.FromMilliseconds(20)) && state == 1,
            "reader cannot enter while bit zero is set");
        M2Locker.EndWrite(ref state);
        Check(state == 0, "EndWrite clears the packed state");

        state = 4;
        Check(M2Locker.BeginRead(ref state, TimeSpan.FromMilliseconds(30)) && state == 6,
            "the source mask permits a reader CAS from synthetic state four to six");
        Check(!M2Locker.BeginRead(ref state, TimeSpan.FromMilliseconds(20)) && state == 6,
            "reader waits when state six masks to four");
        M2Locker.EndRead(ref state);
        M2Locker.EndRead(ref state);
        M2Locker.EndRead(ref state);
        Check(state == 0, "reader decrements follow unchecked packed counts back to zero");

        state = 4;
        Check(M2Locker.BeginWrite(ref state, TimeSpan.FromMilliseconds(30)) && state == 5,
            "writer CAS follows the Delphi source from synthetic state four");
        M2Locker.EndWrite(ref state);
        Check(state == 0, "EndWrite clears arbitrary non-writer state");

        state = 2;
        Check(!M2Locker.BeginWrite(ref state, TimeSpan.FromMilliseconds(20)) && state == 2,
            "timed-out writer leaves an active reader count intact");
        M2Locker.EndRead(ref state);
        Check(state == 0, "reader still releases after a writer timeout");

        state = 1;
        var timeout = Stopwatch.StartNew();
        bool entered = M2Locker.BeginRead(ref state, TimeSpan.FromMilliseconds(40));
        timeout.Stop();
        Check(!entered && state == 1 && timeout.Elapsed >= TimeSpan.FromMilliseconds(25),
            "BeginRead honors its timeout while preserving the writer state");

        state = 2;
        timeout.Restart();
        entered = M2Locker.BeginWrite(ref state, TimeSpan.FromMilliseconds(20));
        timeout.Stop();
        Check(!entered && state == 2 && timeout.Elapsed >= TimeSpan.FromMilliseconds(30),
            "BeginWrite performs its source second wait after the first timeout");

        state = 0;
        Check(M2Locker.SpinLock(ref state, "spin", TimeSpan.FromMilliseconds(40)) && state == 1,
            "SpinLock sets the writer value");
        Check(!M2Locker.SpinLock(ref state, "spin", TimeSpan.FromMilliseconds(20)) && state == 1,
            "contended SpinLock times out without changing state");
        Check(M2Locker.SpinUnLock(ref state, "spin", TimeSpan.FromMilliseconds(40)) && state == 0,
            "SpinUnLock resets state one to zero");
        state = 2;
        Check(!M2Locker.SpinUnLock(ref state, "spin", TimeSpan.FromMilliseconds(20)) && state == 2,
            "SpinUnLock rejects a non-writer packed state");
        M2Locker.EndRead(ref state);
    }

    private static void CheckReadLocksAndDiagnostics()
    {
        var diagnostics = new ConcurrentQueue<string>();
        using (var gate = new TM2CriticalSection("critical-read", diagnostics.Enqueue))
        {
            gate.LockR(11);
            Check(gate.PackedState == 2 && gate.LastLockId == 11 &&
                  gate.IsReadLockHeld && !gate.IsWriteLockHeld,
                "critical read acquisition records packed state and lock id");

            var timeout = Stopwatch.StartNew();
            gate.LockR(12);
            timeout.Stop();
            Check(timeout.Elapsed >= TimeSpan.FromMilliseconds(750),
                "wrapper read acquisition waits for the one-second Delphi diagnostic interval");
            Check(gate.PackedState == 2 && gate.LastLockId == 11,
                "failed re-entrant read preserves the prior packed state and lock id");
            CheckSingleDiagnostic(diagnostics, "发现死锁:critical-read; 11, 12",
                "critical read timeout diagnostic");

            gate.UnLockR();
            Check(gate.PackedState == 0 && gate.LastLockId == 0 && !gate.IsReadLockHeld,
                "critical read unlock decrements packed state and clears the lock id");
        }

        var safeListDiagnostics = new ConcurrentQueue<string>();
        using (var list = new TSafeList("safe-list-read", safeListDiagnostics.Enqueue))
        {
            list.Add(10);
            list.LockR(21);
            list.LockR(22);
            Check(list.PackedState == 2 && list.LastLockId == 21 &&
                  safeListDiagnostics.IsEmpty,
                "TSafeList suppresses a failed-read diagnostic and keeps the first owner id");
            list.UnLockR();
            Check(list.PackedState == 0 && list.LastLockId == 21,
                "TSafeList read unlock retains FLockerID");

            list.LockW(23);
            list.LockW(24);
            Check(list.PackedState == 1 && list.LastLockId == 23,
                "failed TSafeList write re-entry keeps the prior state and owner id");
            CheckSingleDiagnostic(safeListDiagnostics, "发现死锁:safe-list-read; 23, 24",
                "TSafeList write timeout diagnostic");
            list.UnLockW();
            Check(list.PackedState == 0 && list.LastLockId == 0,
                "TSafeList write unlock clears packed state and FLockerID");
        }
    }

    private static void CheckWriteTimeoutsAndUnconditionalRelease()
    {
        var diagnostics = new ConcurrentQueue<string>();
        using (var gate = new TM2CriticalSection("writer-behind-reader", diagnostics.Enqueue))
        {
            gate.LockR(51);
            var timeout = Stopwatch.StartNew();
            gate.LockW(52);
            timeout.Stop();
            Check(timeout.Elapsed >= TimeSpan.FromMilliseconds(1500),
                "failed wrapper write observes both Delphi one-second waits");
            Check(gate.PackedState == 2 && gate.LastLockId == 51,
                "failed write behind a reader preserves the reader state and owner id");
            CheckSingleDiagnostic(diagnostics, "发现死锁:writer-behind-reader; 51, 52",
                "write timeout diagnostic");

            gate.UnLockW();
            Check(gate.PackedState == 0 && gate.LastLockId == 0,
                "unconditional write unlock clears an unacquired writer over an active reader");
        }

        var readDiagnostics = new ConcurrentQueue<string>();
        var crossThread = new TM2CriticalSection("cross-thread-read", readDiagnostics.Enqueue);
        try
        {
            crossThread.LockW(41);
            Task worker = Task.Run(() =>
            {
                crossThread.LockR(42);
                crossThread.UnLockR();
            });
            WaitForTask(worker, "failed reader and unconditional read unlock complete");
            Check(crossThread.PackedState == unchecked(-1) && crossThread.LastLockId == 0,
                "failed read followed by EndRead subtracts two from the writer bit");
            CheckSingleDiagnostic(readDiagnostics, "发现死锁:cross-thread-read; 41, 42",
                "cross-thread read timeout diagnostic");

            crossThread.UnLockW();
            Check(crossThread.PackedState == 0,
                "later EndWrite recovers the wrapped negative packed state");
        }
        finally
        {
            crossThread.Dispose();
        }
    }

    private static void CheckStringListLockIds()
    {
        var readDiagnostics = new ConcurrentQueue<string>();
        using (var contended = new TSafeStringList("safe-strings-read", readDiagnostics.Enqueue))
        {
            contended.LockR(31);
            contended.LockR(32);
            Check(contended.PackedState == 2 && contended.LastLockId == 31,
                "failed TSafeStringList read timeout keeps the first owner id until unlock");
            CheckSingleDiagnostic(readDiagnostics, "发现死锁:safe-strings-read; 31, 32",
                "TSafeStringList read timeout diagnostic");
            contended.UnLockR();
            Check(contended.PackedState == 0 && contended.LastLockId == 0,
                "TSafeStringList failed read unlock still decrements state and clears the id");
        }

        using var strings = new TSafeStringList("safe-strings");
        strings.Add("alpha");
        strings.Add("beta");

        strings.LockR(31);
        Check(strings.PackedState == 2 && strings.LastLockId == 31,
            "TSafeStringList read acquisition records state and owner");
        strings.UnLockR();
        Check(strings.PackedState == 0 && strings.LastLockId == 0,
            "TSafeStringList read unlock clears FLockerID");

        strings.LockW(32);
        strings.Insert(1, "middle");
        Check(strings.PackedState == 1 && strings.LastLockId == 32 && strings.Count == 3,
            "write lock permits collection mutation");
        strings.UnLockW();
        Check(strings.PackedState == 0 && strings.LastLockId == 0,
            "write unlock clears TSafeStringList state and owner");
    }

    private static void CheckCrossThreadReleaseAndExceptionCleanup()
    {
        using (var gate = new TM2CriticalSection("cross-thread-release"))
        {
            gate.LockW(61);
            WaitForTask(Task.Run(gate.UnLockW), "cross-thread write unlock completes");
            Check(gate.PackedState == 0 && gate.LastLockId == 0,
                "Delphi packed locks permit cross-thread release without ownership checking");
        }

        using (var gate = new TM2CriticalSection(
                   "throwing-diagnostic",
                   _ => throw new InvalidOperationException("diagnostic-fault")))
        {
            gate.LockW(71);
            bool diagnosticThrew = false;
            try
            {
                gate.LockR(72);
            }
            catch (InvalidOperationException ex)
            {
                Check(ex.Message == "diagnostic-fault", "diagnostic exception is propagated");
                diagnosticThrew = true;
            }

            Check(diagnosticThrew && gate.PackedState == 1 && gate.LastLockId == 71 &&
                  gate.ActiveOperationCount == 0,
                "throwing diagnostic does not leak active-operation count or alter lock state");
            gate.UnLockW();
            Check(gate.PackedState == 0 && gate.LastLockId == 0,
                "owner can clean up after a diagnostic exception");
        }

        using (var gate = new TM2CriticalSection("caller-finally"))
        {
            bool bodyThrew = false;
            try
            {
                gate.LockW(73);
                try
                {
                    throw new ApplicationException("body-fault");
                }
                finally
                {
                    gate.UnLockW();
                }
            }
            catch (ApplicationException ex)
            {
                Check(ex.Message == "body-fault", "protected-body exception is preserved");
                bodyThrew = true;
            }

            Check(bodyThrew && gate.PackedState == 0 && gate.LastLockId == 0,
                "finally cleanup returns packed state and owner id to zero");
            gate.LockW(74);
            Check(gate.PackedState == 1 && gate.LastLockId == 74,
                "lock is reusable after exception cleanup");
            gate.UnLockW();
        }
    }

    private static void CheckDisposal()
    {
        var critical = new TM2CriticalSection("dispose-race");
        critical.LockR(81);
        RunConcurrent(8, critical.Dispose);
        Check(critical.PackedState == 0,
            "concurrent idempotent Dispose resets the packed state after all callers finish");
        CheckThrows<ObjectDisposedException>(() => critical.LockW(82),
            "disposed critical section rejects later write acquisition");
        CheckThrows<ObjectDisposedException>(critical.UnLockR,
            "disposed critical section rejects later read unlock");
        critical.Dispose();

        var list = new TSafeList("dispose-list");
        list.Add(1);
        RunConcurrent(8, list.Dispose);
        Check(list.Count == 0 && list.PackedState == 0,
            "concurrent TSafeList Dispose clears contents and packed state");
        CheckThrows<ObjectDisposedException>(() => list.LockR(83),
            "disposed TSafeList rejects later acquisition");

        var strings = new TSafeStringList("dispose-strings");
        strings.Add("alpha");
        RunConcurrent(8, strings.Dispose);
        Check(strings.Count == 0 && strings.PackedState == 0,
            "concurrent TSafeStringList Dispose clears contents and packed state");
        CheckThrows<ObjectDisposedException>(() => strings.LockW(84),
            "disposed TSafeStringList rejects later acquisition");

        var inFlight = new TM2CriticalSection("dispose-inflight");
        try
        {
            inFlight.LockW(91);
            Task waitingReader = Task.Run(() => inFlight.LockR(92));
            WaitForActiveOperation(inFlight);

            var wait = Stopwatch.StartNew();
            inFlight.Dispose();
            wait.Stop();
            WaitForTask(waitingReader, "in-flight reader finishes during Dispose");

            Check(wait.Elapsed >= TimeSpan.FromMilliseconds(750),
                "Dispose drains an in-flight acquisition before clearing packed state");
            Check(inFlight.PackedState == 0 && inFlight.ActiveOperationCount == 0,
                "in-flight acquisition cannot repopulate state after Dispose completes");
            CheckThrows<ObjectDisposedException>(() => inFlight.LockR(93),
                "lock remains disposed after draining an in-flight operation");
        }
        finally
        {
            inFlight.Dispose();
        }
    }

    private static string Slice(string text, string start, string end)
    {
        int startIndex = text.IndexOf(start, StringComparison.Ordinal);
        Check(startIndex >= 0, $"Delphi source contains {start}");
        int endIndex = text.IndexOf(end, startIndex + start.Length, StringComparison.Ordinal);
        Check(endIndex > startIndex, $"Delphi source contains {end} after {start}");
        return text[startIndex..endIndex];
    }

    private static void CheckSingleDiagnostic(ConcurrentQueue<string> diagnostics, string expected, string label)
    {
        Check(diagnostics.Count == 1 && diagnostics.TryPeek(out string? message) && message == expected,
            $"{label}: expected '{expected}', got '{string.Join(" | ", diagnostics)}'");
    }

    private static void WaitForActiveOperation(TM2ReadWriteLock gate)
    {
        var timeout = Stopwatch.StartNew();
        var spin = new SpinWait();
        while (gate.ActiveOperationCount == 0)
        {
            if (timeout.Elapsed >= TimeSpan.FromSeconds(3))
                throw new TimeoutException("FAILED: in-flight lock operation did not start");
            spin.SpinOnce();
        }
    }

    private static void WaitForTask(Task task, string label)
    {
        if (!task.Wait(TimeSpan.FromSeconds(5)))
            throw new TimeoutException("FAILED: " + label);
    }

    private static void RunConcurrent(int count, Action action)
    {
        using var start = new ManualResetEventSlim(false);
        var tasks = new Task[count];
        for (int i = 0; i < tasks.Length; i++)
            tasks[i] = Task.Run(() =>
            {
                start.Wait();
                action();
            });

        start.Set();
        if (!Task.WaitAll(tasks, TimeSpan.FromSeconds(5)))
            throw new TimeoutException("FAILED: concurrent action timed out");
    }

    private static void CheckThrows<TException>(Action action, string message)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }

        throw new InvalidOperationException("FAILED: " + message);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("FAILED: " + message);
    }
}
