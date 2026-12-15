using System.Net;
using System.Net.Sockets;
using System.Text;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

using (var http = new TWinHttp())
using (HttpClientHandler handler = http.CreateHandler(isHttps: false))
{
    Check(handler.UseCookies, "HTTP should honor UseCookies=true");
}

using (var https = new TWinHttp())
using (HttpClientHandler handler = https.CreateHandler(isHttps: true))
{
    Check(!handler.UseCookies, "HTTPS must suppress cookies as in the Delphi WinInet flags");
}

await using (var server = new LocalHttpServer(redirect: false))
using (var client = new TWinHttp())
{
    TRequestStatus status = client.Get(server.Url, Stream.Null);
    Check(status == TRequestStatus.StreamFinished, "plain HTTP request did not finish");
    Check(client.RedirectUrl.Length == 0, "RedirectUrl should remain empty without a redirect");
}

await using (var server = new LocalHttpServer(redirect: true))
using (var client = new TWinHttp())
{
    TRequestStatus status = client.Get(server.Url, Stream.Null);
    Check(status == TRequestStatus.StreamFinished, "redirected HTTP request did not finish");
    Check(client.RedirectUrl == server.Url.Replace("/start", "/done", StringComparison.Ordinal),
        $"RedirectUrl should be the final redirected URL; got '{client.RedirectUrl}'");
}

Console.WriteLine("WinHttp HTTPS cookie and redirect checks passed.");

sealed class LocalHttpServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly bool _redirect;
    private readonly Task _serveTask;

    public LocalHttpServer(bool redirect)
    {
        _redirect = redirect;
        _listener.Start();
        int port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        Url = $"http://127.0.0.1:{port}/start";
        _serveTask = ServeAsync(redirect ? 2 : 1);
    }

    public string Url { get; }

    private async Task ServeAsync(int requestCount)
    {
        for (int index = 0; index < requestCount; index++)
        {
            using TcpClient client = await _listener.AcceptTcpClientAsync();
            await using NetworkStream stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            string? requestLine = await reader.ReadLineAsync();
            string? line;
            do { line = await reader.ReadLineAsync(); } while (!string.IsNullOrEmpty(line));

            bool shouldRedirect = _redirect && index == 0;
            string headers = shouldRedirect
                ? "HTTP/1.1 302 Found\r\nLocation: /done\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"
                : "HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";
            byte[] response = Encoding.ASCII.GetBytes(headers);
            await stream.WriteAsync(response);
            await stream.FlushAsync();
        }
    }

    public async ValueTask DisposeAsync()
    {
        _listener.Stop();
        await _serveTask;
    }
}
