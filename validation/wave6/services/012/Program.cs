using GameOfGeeM2.CSharp.TcpListServer.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

Check(TcpListServerPortPolicy.ParseServerPort("1923") == 1923, "normal port");
Check(TcpListServerPortPolicy.ParseServerPort("  1923\t") == 1923, "Trim follows Delphi");
Check(TcpListServerPortPolicy.ParseServerPort(string.Empty) == 1923, "empty falls back");
Check(TcpListServerPortPolicy.ParseServerPort("bad") == 1923, "invalid falls back");
Check(TcpListServerPortPolicy.ParseServerPort(null) == 1923, "null falls back");
Check(TcpListServerPortPolicy.ParseServerPort("65535") == ushort.MaxValue, "upper Word boundary");
Check(TcpListServerPortPolicy.ParseServerPort("65536") == 0, "Word narrowing is preserved");
Check(TcpListServerPortPolicy.ParseServerPort("-1") == ushort.MaxValue, "negative Word narrowing");
Check(TcpListServerPortPolicy.ParseServerPort("2147483647") == ushort.MaxValue, "Integer max narrows");
Console.WriteLine("TcpListServerPortPolicy checks passed.");
