using System.Text;
using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

static class Check
{
    static void Ensure(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void Main()
    {
        var timer = new TimerProbe();
        RunGateDashboardTimerPolicy.ApplyInitialState(timer);
        Ensure(timer.StartTimerIntervalMilliseconds == 500, "tmrStart interval");
        Ensure(timer.RefreshInfoTimerIntervalMilliseconds == 1000, "tmrRefreshInfo default interval");
        Ensure(timer.RefreshLogTimerIntervalMilliseconds == 500, "tmrRefreshLog interval");
        Ensure(timer.StartTimerEnabled && timer.RefreshLogTimerEnabled, "startup timers enabled");
        Ensure(!timer.RefreshInfoTimerEnabled, "refresh-info starts disabled");

        var buffer = new RunGateDashboardLogBuffer();
        var sink = new SinkProbe();
        var file = new FileProbe { Succeeds = false };
        buffer.EnqueueMain("hidden", 4, 3, addTime: false);
        buffer.EnqueueMain("shown", 2, 3, addTime: false);
        buffer.EnqueueIocp("iocp", new DateTime(2026, 12, 14, 9, 8, 7));
        RunGateDashboardLogPolicy.Flush(buffer, sink, file, "run-gate.log", Encoding.UTF8);
        Ensure(sink.Main.Count == 2, "main error plus visible line");
        Ensure(sink.Main[0] == RunGateDashboardLogPolicy.FileWriteErrorMessage, "file error line");
        Ensure(sink.Main[1] == "shown", "level filtering");
        Ensure(sink.Iocp.Single().EndsWith(" iocp", StringComparison.Ordinal), "iocp timestamp");
        Ensure(file.Paths.Single() == "run-gate.log", "file path");

        var capSink = new SinkProbe();
        var capBuffer = new RunGateDashboardLogBuffer();
        for (int i = 0; i < 501; i++) capBuffer.EnqueueIocp(i.ToString(), DateTime.UnixEpoch);
        RunGateDashboardLogPolicy.Flush(capBuffer, capSink, new FileProbe(), "ignored");
        Ensure(capSink.Iocp.Count == 1 && capSink.Iocp[0].EndsWith(" 500", StringComparison.Ordinal), "500-line rolling cap");
        Console.WriteLine("RunGate dashboard timer/log checks passed");
    }

    private sealed class TimerProbe : IRunGateDashboardTimerHost
    {
        public int StartTimerIntervalMilliseconds { get; set; }
        public int RefreshInfoTimerIntervalMilliseconds { get; set; }
        public int RefreshLogTimerIntervalMilliseconds { get; set; }
        public bool StartTimerEnabled { get; set; }
        public bool RefreshInfoTimerEnabled { get; set; }
        public bool RefreshLogTimerEnabled { get; set; }
    }

    private sealed class FileProbe : IRunGateDashboardLogFile
    {
        public bool Succeeds { get; set; } = true;
        public List<string> Paths { get; } = new();
        public bool TryAppend(string path, IReadOnlyList<string> lines, Encoding encoding)
        {
            Paths.Add(path);
            return Succeeds;
        }
    }

    private sealed class SinkProbe : IRunGateDashboardLogSink
    {
        public List<string> Main { get; } = new();
        public List<string> Iocp { get; } = new();
        public int MainLineCount => Main.Count;
        public int IocpLineCount => Iocp.Count;
        public void AppendMain(string line) => Main.Add(line);
        public void AppendIocp(string line) => Iocp.Add(line);
        public void ClearMain() => Main.Clear();
        public void ClearIocp() => Iocp.Clear();
        public void AppendMainError(string line) => Main.Add(line);
    }
}
