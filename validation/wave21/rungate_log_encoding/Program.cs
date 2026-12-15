using System.Text;
using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

static class Check
{
    public static void Main()
    {
        var buffer = new RunGateDashboardLogBuffer();
        var sink = new Sink();
        var file = new FileProbe();
        buffer.EnqueueMain("中文", 0, 0, addTime: false);
        RunGateDashboardLogPolicy.Flush(buffer, sink, file, "run-gate.log");
        if (file.Encoding is null) throw new InvalidOperationException("default encoding not passed");
        if (OperatingSystem.IsWindows())
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            int acp = checked((int)GetACP());
            if (file.Encoding.CodePage != acp)
                throw new InvalidOperationException($"expected ACP {acp}, got {file.Encoding.CodePage}");
        }
        if (sink.Main.Count != 1 || sink.Main[0] != "中文") throw new InvalidOperationException("log line mismatch");
        Console.WriteLine("RunGate log ACP checks passed");
    }

    private sealed class Sink : IRunGateDashboardLogSink
    {
        public List<string> Main { get; } = new();
        public int MainLineCount => Main.Count;
        public int IocpLineCount => 0;
        public void AppendMain(string line) => Main.Add(line);
        public void AppendIocp(string line) { }
        public void ClearMain() => Main.Clear();
        public void ClearIocp() { }
        public void AppendMainError(string line) => Main.Add(line);
    }

    private sealed class FileProbe : IRunGateDashboardLogFile
    {
        public Encoding? Encoding { get; private set; }
        public bool TryAppend(string path, IReadOnlyList<string> lines, Encoding encoding)
        {
            Encoding = encoding;
            return true;
        }
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}
