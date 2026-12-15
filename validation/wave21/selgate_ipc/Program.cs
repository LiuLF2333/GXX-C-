using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.SelGate;

sealed class Program
{
    static void Main()
    {
        nint handle = new(42);
        int seenWParam = 0;
        ReadOnlyMemory<byte> seenPayload = default;
        var adapter = new SelGateGameCenterIpcAdapter(handle,
            (target, wParam, payload) =>
            {
                if (target != handle) throw new Exception("target handle mismatch");
                seenWParam = wParam;
                seenPayload = payload;
            }, netComGate: true, legacyEncoding: Encoding.ASCII);

        adapter.SendGameCenterMessage(SelGateMiscConstants.SG_STARTOK, "hello");
        int expected = unchecked((SelGateMiscConstants.SG_STARTOK << 16) | SelGateMiscConstants.tSelGate1);
        if (seenWParam != expected) throw new Exception("wParam mismatch");
        byte[] expectedPayload = Encoding.ASCII.GetBytes("hello\0");
        if (!seenPayload.Span.SequenceEqual(expectedPayload)) throw new Exception("payload mismatch");

        // With no injected codec the adapter must use the process ACP, which
        // is Delphi's AnsiString code page for WM_COPYDATA.
        var defaultAdapter = new SelGateGameCenterIpcAdapter(handle,
            static (_, _, _) => { });
        int expectedCodePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : Encoding.Default.CodePage;
        if (defaultAdapter.LegacyEncoding.CodePage != expectedCodePage)
            throw new Exception("default ACP mismatch");

        // Embedded NUL bytes belong to the Delphi AnsiString payload; only the
        // extra terminator appended by SendGameCenterMsg is synthetic.
        adapter.SendGameCenterMessage(SelGateMiscConstants.SG_STARTOK, "a\0b");
        if (!seenPayload.Span.SequenceEqual(new byte[] { (byte)'a', 0, (byte)'b', 0 }))
            throw new Exception("embedded NUL payload mismatch");
        Console.WriteLine("SelGate GameCenter IPC checks passed");
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}
