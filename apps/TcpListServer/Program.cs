using GameOfGeeM2.CSharp.TcpListServer;
using System.Net;

namespace GameOfGeeM2.CSharp.TcpListServer.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        // The app target is intended for local protocol/client testing. The
        // reusable staged form retains Delphi's Any-interface default.
        Application.Run(new TfrmMain(IPAddress.Loopback));
    }
}
