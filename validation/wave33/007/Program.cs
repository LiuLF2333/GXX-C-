using System.Collections.Concurrent;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Locker.pas"))
    .Replace("\r\n", "\n", StringComparison.Ordinal);
string safeListSource = Slice(pascal, "procedure TSafeList.LockR", "procedure TSafeList.UnLockW");
string safeStringSource = Slice(pascal, "procedure TSafeStringList.LockR", "procedure TSafeStringList.UnLockW");
Check(safeListSource.Contains("//MainOutMessage('发现死锁:'", StringComparison.Ordinal),
    "Delphi TSafeList suppresses failed read diagnostics");
Check(safeListSource.Contains("procedure TSafeList.UnLockR;\nbegin\n{$IFDEF USE_SPINLOCK}\n  EndRead(FLocker);\n  FIsLock := False;", StringComparison.Ordinal),
    "Delphi TSafeList read unlock preserves FLockerID");
Check(safeStringSource.Contains("MainOutMessage('发现死锁:'", StringComparison.Ordinal),
    "Delphi TSafeStringList reports failed read diagnostics");
Check(safeStringSource.Contains("procedure TSafeStringList.UnLockR;\nbegin\n{$IFDEF USE_SPINLOCK}\n  EndRead(FLocker);\n  FLockerID := 0;", StringComparison.Ordinal),
    "Delphi TSafeStringList read unlock clears FLockerID");

var safeRead = new TSafeList("safe-list");
safeRead.LockR(17);
Check(safeRead.LastLockId == 17, "safe list successful read records its lock id");
safeRead.UnLockR();
Check(safeRead.LastLockId == 17, "safe list read unlock retains its lock id");
safeRead.Dispose();

var stringRead = new TSafeStringList("safe-strings");
stringRead.LockR(18);
stringRead.UnLockR();
Check(stringRead.LastLockId == 0, "safe string list read unlock clears its lock id");
stringRead.Dispose();

var criticalRead = new TM2CriticalSection("critical");
criticalRead.LockR(19);
criticalRead.UnLockR();
Check(criticalRead.LastLockId == 0, "critical-section read unlock clears its lock id");
criticalRead.Dispose();

var safeListDiagnostics = new ConcurrentQueue<string>();
using (var list = new TSafeList("safe-list-timeout", safeListDiagnostics.Enqueue))
{
    await CheckReadTimeout(list.LockW, list.LockR, list.UnLockW, list.UnLockR, () => list.LastLockId,
        safeListDiagnostics, shouldReport: false, expectedName: "safe-list-timeout", expectedOwnerId: 41);
}

var stringListDiagnostics = new ConcurrentQueue<string>();
using (var list = new TSafeStringList("safe-string-timeout", stringListDiagnostics.Enqueue))
{
    await CheckReadTimeout(list.LockW, list.LockR, list.UnLockW, list.UnLockR, () => list.LastLockId,
        stringListDiagnostics, shouldReport: true, expectedName: "safe-string-timeout", expectedOwnerId: 0);
}

var criticalDiagnostics = new ConcurrentQueue<string>();
using (var critical = new TM2CriticalSection("critical-timeout", criticalDiagnostics.Enqueue))
{
    await CheckReadTimeout(critical.LockW, critical.LockR, critical.UnLockW, critical.UnLockR,
        () => critical.LastLockId, criticalDiagnostics, shouldReport: true, expectedName: "critical-timeout", expectedOwnerId: 0);
}

Console.WriteLine("M2Locker read-lock diagnostic and owner-id checks passed.");

static string Slice(string text, string start, string end)
{
    int startIndex = text.IndexOf(start, StringComparison.Ordinal);
    int endIndex = text.IndexOf(end, startIndex + start.Length, StringComparison.Ordinal);
    Check(startIndex >= 0 && endIndex > startIndex, $"Pascal source contains {start} and {end}");
    return text[startIndex..endIndex];
}

static async Task CheckReadTimeout(Action<int> lockWrite, Action<int> lockRead,
    Action unlockWrite, Action unlockRead, Func<int> readOwnerId,
    ConcurrentQueue<string> diagnostics, bool shouldReport, string expectedName, int expectedOwnerId)
{
    using var held = new ManualResetEventSlim();
    using var release = new ManualResetEventSlim();
    Task owner = Task.Run(() =>
    {
        lockWrite(41);
        held.Set();
        release.Wait();
        unlockWrite();
    });

    try
    {
        Check(held.Wait(TimeSpan.FromSeconds(2)), $"{expectedName} writer acquired");
        Task reader = Task.Run(() =>
        {
            lockRead(42);
            unlockRead();
        });
        await reader.WaitAsync(TimeSpan.FromSeconds(3));
        Check(readOwnerId() == expectedOwnerId,
            $"{expectedName} unlock keeps Delphi owner-id policy ({expectedOwnerId})");
        Check(diagnostics.Count == (shouldReport ? 1 : 0), $"{expectedName} read-timeout diagnostic policy");
        if (shouldReport)
            Check(diagnostics.TryPeek(out string? message) && message == $"发现死锁:{expectedName}; 41, 42",
                $"{expectedName} reports prior and requested ids");
    }
    finally
    {
        release.Set();
        await owner.WaitAsync(TimeSpan.FromSeconds(2));
    }
}
