// C# port of GameOfGeeM2/RunGate-NewIOCP2/WinHttp.pas.
//
// The request/status/range/download behavior is retained with HttpClient.  This is not a
// WinINet ABI wrapper: proxy, cache, callback timing, credential negotiation and TLS policy
// are provided by .NET.  In particular, the Delphi source ignored HTTPS certificate-name
// and certificate-date errors.  This port deliberately leaves the platform's normal
// certificate validation enabled instead of silently weakening TLS validation.
//
// Response text is represented as .NET strings. When AutoDecoding is requested, valid UTF-8
// bytes are decoded as UTF-8; otherwise bytes use LegacyEncoding (default Latin-1). Set that
// property to the source process's active ANSI code page (commonly CP936) for old AnsiString
// consumers. WinINet's disk cache is not reproduced; UseCache=false emits no-cache headers.

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>Request lifecycle states from the Delphi TRequestStatus enumeration.</summary>
public enum TRequestStatus
{
    ReadyToConnect = 0,
    Connected = 1,
    DoRequest = 2,
    ResponseOK = 3,
    StreamBreak = 4,
    StreamFinished = 5
}

public delegate void TWorkBeginEvent(object sender, string fileUrl, long currentSize, long totalSize);

/// <summary>Return set <paramref name="breaked"/> to true to stop the current response stream.</summary>
public delegate void TWorkEvent(object sender, string fileUrl, long currentSize, long totalSize, ref bool breaked);

/// <summary>
/// Managed counterpart to WinInet-backed Delphi TWinHttp. Request methods are synchronous,
/// like the original API, and use HttpClient internally with ConfigureAwait(false).
/// </summary>
public sealed class TWinHttp : IDisposable
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private readonly object _requestLock = new();
    private readonly CookieContainer _cookieContainer = new();
    private bool _disposed;
    private bool _isDownloadFile;
    private string _localFile = string.Empty;
    private string _localFileCfg = string.Empty;

    public TWinHttp()
    {
        UseCookies = true;
        UseCache = false;
        AcceptTypes = "text/html, */*";
        Agent = "Mozilla/4.0 (compatible; MSIE 6.0; Windows NT 5.1)";
        TimeOut = 0;
        StartRange = 0;
        EndRange = 0;
        LegacyEncoding = Encoding.Latin1;
        Status = TRequestStatus.ReadyToConnect;
    }

    public uint TimeOut { get; set; }
    public bool UseCache { get; set; }
    public bool UseCookies { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string Agent { get; set; }
    public string AcceptTypes { get; set; }
    public string AcceptLanguage { get; set; } = string.Empty;
    public string AcceptEncoding { get; set; } = string.Empty;
    public string Referer { get; set; } = string.Empty;
    public int StartRange { get; set; }
    public int EndRange { get; set; }
    public Encoding LegacyEncoding { get; set; }

    public string HostName { get; private set; } = string.Empty;
    public string Action { get; private set; } = string.Empty;
    public ushort Port { get; private set; }
    public string Charset { get; private set; } = string.Empty;
    public string RedirectUrl { get; private set; } = string.Empty;
    public long TotalSize { get; private set; }
    public string LastModified { get; private set; } = string.Empty;
    public long ResponseSize { get; private set; }
    public DateTime ResponseDateTime { get; private set; }
    public long ResponseStartRange { get; private set; }
    public TRequestStatus Status { get; private set; }
    public event TWorkBeginEvent? OnWorkBegin;
    public event TWorkEvent? OnWork;

    /// <summary>Validates the URL and issues a GET request, as the original method did.</summary>
    public bool CheckUrlValid(string url) => DoRequest(url, Stream.Null, isGet: true, onlyCheckUrlValid: true)
        == TRequestStatus.ResponseOK;

    public string Get(string url, bool autoDecoding = false)
    {
        TryGet(url, out string response, autoDecoding);
        return response;
    }

    public string Post(string url, bool autoDecoding = false)
    {
        TryPost(url, out string response, autoDecoding);
        return response;
    }

    public bool TryGet(string url, out string response, bool autoDecoding = false)
    {
        using var stream = new MemoryStream();
        bool ok = DoRequest(url, stream, isGet: true) == TRequestStatus.StreamFinished;
        response = ok ? DecodeResponse(stream.ToArray(), autoDecoding) : string.Empty;
        return ok;
    }

    public bool TryPost(string url, out string response, bool autoDecoding = false)
    {
        using var stream = new MemoryStream();
        bool ok = DoRequest(url, stream, isGet: false) == TRequestStatus.StreamFinished;
        response = ok ? DecodeResponse(stream.ToArray(), autoDecoding) : string.Empty;
        return ok;
    }

    /// <summary>Delphi Get(URL, var RequestStatus) equivalent.</summary>
    public string Get(string url, out TRequestStatus requestStatus, bool autoDecoding = false)
    {
        using var stream = new MemoryStream();
        requestStatus = DoRequest(url, stream, isGet: true);
        return requestStatus == TRequestStatus.StreamFinished
            ? DecodeResponse(stream.ToArray(), autoDecoding)
            : string.Empty;
    }

    public TRequestStatus Get(string url, Stream streamOut) => DoRequest(url, streamOut, isGet: true);
    public TRequestStatus Post(string url, Stream streamOut) => DoRequest(url, streamOut, isGet: false);

    /// <summary>
    /// Downloads a resource with the original sidecar Last-Modified check and byte-range resume
    /// behavior. A failed/mismatched partial response is retried from byte zero.
    /// </summary>
    public TRequestStatus DownloadFile(string url, string localFile, string localFileCfg)
    {
        ArgumentException.ThrowIfNullOrEmpty(localFile);
        ArgumentException.ThrowIfNullOrEmpty(localFileCfg);
        _isDownloadFile = true;
        _localFile = localFile;
        _localFileCfg = localFileCfg;

        FileMode mode = FileMode.Create;
        if (File.Exists(localFileCfg) && File.Exists(localFile))
        {
            string modified = ReadFirstLine(localFileCfg);
            if (modified.Length > 0)
                mode = FileMode.Open;
        }

        EndRange = 0;
        TRequestStatus requestStatus;
        long resultSize;
        using (var output = new FileStream(localFile, mode, FileAccess.ReadWrite, FileShare.Read))
        {
            StartRange = checked((int)Math.Min(output.Length, int.MaxValue));
            output.Seek(0, SeekOrigin.End);
            requestStatus = DoRequest(url, output, isGet: true);
            resultSize = output.Length;
        }

        // The source retries a full download when response headers are valid but don't
        // constitute a finished stream (typically a server that refused Range).
        if (requestStatus == TRequestStatus.ResponseOK)
        {
            StartRange = 0;
            using var output = new FileStream(localFile, FileMode.Create, FileAccess.ReadWrite, FileShare.Read);
            requestStatus = DoRequest(url, output, isGet: true);
            resultSize = output.Length;
        }

        if (requestStatus == TRequestStatus.StreamFinished && TotalSize != 0 && TotalSize != resultSize)
            requestStatus = TRequestStatus.StreamBreak;

        Status = requestStatus;
        _isDownloadFile = false;
        return requestStatus;
    }

    private TRequestStatus DoRequest(string url, Stream streamOut, bool isGet, bool onlyCheckUrlValid = false)
    {
        ArgumentNullException.ThrowIfNull(streamOut);
        lock (_requestLock)
        {
            ThrowIfDisposed();
            ResetResponseMetadata();
            Status = TRequestStatus.ReadyToConnect;

            if (!TryParseUrl(url, out Uri? uri, out string action, out bool isHttps))
                return Status;

            Uri requestUri = uri!;

            HostName = requestUri.Host;
            Action = action;
            Port = checked((ushort)requestUri.Port);

            using var handler = CreateHandler(isHttps);
            using var client = new HttpClient(handler, disposeHandler: false)
            {
                Timeout = System.Threading.Timeout.InfiniteTimeSpan
            };
            using var request = CreateRequest(requestUri, isGet, isHttps, action);
            string originalRequestUri = request.RequestUri?.ToString() ?? string.Empty;
            using var timeout = TimeOut == 0 ? null : new CancellationTokenSource(TimeSpan.FromMilliseconds(TimeOut));

            Status = TRequestStatus.Connected;
            Status = TRequestStatus.DoRequest;

            try
            {
                using HttpResponseMessage response = client.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    timeout?.Token ?? CancellationToken.None).ConfigureAwait(false).GetAwaiter().GetResult();

                Uri? responseUri = response.RequestMessage?.RequestUri;
                if (responseUri is not null && !string.Equals(
                    responseUri.ToString(), originalRequestUri, StringComparison.OrdinalIgnoreCase))
                    RedirectUrl = responseUri.ToString();
                if (response.StatusCode is not HttpStatusCode.OK and not HttpStatusCode.PartialContent)
                    return Status;

                Status = TRequestStatus.ResponseOK;
                ReadResponseMetadata(response);
                if (onlyCheckUrlValid)
                    return Status;

                if (!ValidateDownloadResume(streamOut))
                    return Status;

                long currentSize = GetStreamSize(streamOut);
                OnWorkBegin?.Invoke(this, url, currentSize, TotalSize);
                using Stream input = response.Content.ReadAsStreamAsync().ConfigureAwait(false).GetAwaiter().GetResult();
                byte[] buffer = new byte[4096];
                bool breaked = false;
                while (true)
                {
                    int read = input.Read(buffer, 0, buffer.Length);
                    if (read <= 0) break;
                    streamOut.Write(buffer, 0, read);
                    OnWork?.Invoke(this, url, GetStreamSize(streamOut), TotalSize, ref breaked);
                    if (breaked)
                    {
                        Status = TRequestStatus.StreamBreak;
                        return Status;
                    }
                }

                Status = TRequestStatus.StreamFinished;
                return Status;
            }
            catch (OperationCanceledException)
            {
                return Status;
            }
            catch (HttpRequestException)
            {
                return Status;
            }
            catch (IOException)
            {
                return Status;
            }
        }
    }

    internal HttpClientHandler CreateHandler(bool isHttps)
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = true,
            // WinInet's HTTPS flag always included INTERNET_FLAG_NO_COOKIES, even
            // when the UseCookies property was enabled.
            UseCookies = UseCookies && !isHttps,
            CookieContainer = _cookieContainer,
            UseProxy = true,
            AutomaticDecompression = DecompressionMethods.None
        };

        if (!string.IsNullOrEmpty(UserName))
            handler.Credentials = new NetworkCredential(UserName, Password ?? string.Empty);

        return handler;
    }

    private HttpRequestMessage CreateRequest(Uri uri, bool isGet, bool isHttps, string action)
    {
        Uri requestUri = uri;
        HttpRequestMessage request;
        if (isGet)
        {
            request = new HttpRequestMessage(HttpMethod.Get, requestUri);
        }
        else
        {
            // Legacy behavior takes the query portion out of the path and sends it as an
            // application/x-www-form-urlencoded POST body.
            int question = action.IndexOf('?');
            string path = question >= 0 ? action[..question] : action;
            string postData = question >= 0 ? action[(question + 1)..] : string.Empty;
            var builder = new UriBuilder(uri) { Path = path, Query = string.Empty };
            requestUri = builder.Uri;
            request = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new ByteArrayContent(LegacyEncoding.GetBytes(postData))
            };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/x-www-form-urlencoded");
        }

        if (!string.IsNullOrWhiteSpace(Agent))
            request.Headers.TryAddWithoutValidation("User-Agent", Agent);
        if (!string.IsNullOrWhiteSpace(Referer))
            request.Headers.Referrer = Uri.TryCreate(Referer, UriKind.Absolute, out Uri? referer) ? referer : null;
        if (!string.IsNullOrWhiteSpace(AcceptTypes))
        {
            foreach (string value in AcceptTypes.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                request.Headers.Accept.ParseAdd(value);
        }
        if (!string.IsNullOrEmpty(AcceptLanguage))
            request.Headers.TryAddWithoutValidation("Accept-Language", AcceptLanguage);
        if (!string.IsNullOrEmpty(AcceptEncoding))
            request.Headers.TryAddWithoutValidation("Accept-Encoding", AcceptEncoding);
        if (!UseCache)
        {
            request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
        }

        if (StartRange > 0 || EndRange > 0)
        {
            long? end = EndRange >= StartRange ? EndRange : null;
            request.Headers.Range = new RangeHeaderValue(Math.Max(0, StartRange), end);
        }

        return request;
    }

    private bool ValidateDownloadResume(Stream streamOut)
    {
        if (!_isDownloadFile) return true;

        if (!streamOut.CanSeek || streamOut.Length != ResponseStartRange)
            return false;

        if (ResponseStartRange > 0)
        {
            string current = ReadFirstLine(_localFileCfg);
            if (current.Length == 0 || !string.Equals(current, LastModified, StringComparison.OrdinalIgnoreCase))
                return false;
        }
        else
        {
            string current = ReadFirstLine(_localFileCfg);
            if (current.Length == 0 || !string.Equals(current, LastModified, StringComparison.OrdinalIgnoreCase))
                WriteFirstLine(_localFileCfg, LastModified);
        }

        return true;
    }

    private void ReadResponseMetadata(HttpResponseMessage response)
    {
        LastModified = response.Content.Headers.LastModified?.ToString("R", CultureInfo.InvariantCulture) ?? string.Empty;
        TotalSize = 0;
        ResponseSize = response.Content.Headers.ContentLength ?? 0;
        ResponseStartRange = 0;
        ResponseDateTime = default;

        if (response.Content.Headers.ContentRange is { } range)
        {
            ResponseStartRange = range.From ?? 0;
            TotalSize = range.Length ?? 0;
            if (range.Length is null && ResponseSize > 0)
                TotalSize = ResponseStartRange + ResponseSize;
        }
        else if (response.Content.Headers.ContentLength is long length)
        {
            TotalSize = length;
            ResponseSize = length;
        }

        if (response.Headers.Date is DateTimeOffset date)
            ResponseDateTime = date.UtcDateTime.AddHours(8);

        Charset = string.Empty;
        string? contentType = response.Content.Headers.ContentType?.ToString();
        if (!string.IsNullOrEmpty(contentType))
        {
            int index = contentType.IndexOf("charset=", StringComparison.OrdinalIgnoreCase);
            if (index >= 0)
            {
                string value = contentType[(index + 8)..];
                int semicolon = value.IndexOf(';');
                Charset = (semicolon >= 0 ? value[..semicolon] : value).Trim().Trim('"').ToLowerInvariant();
            }
        }
    }

    private static bool TryParseUrl(string value, out Uri? uri, out string action, out bool isHttps)
    {
        uri = null;
        action = string.Empty;
        isHttps = false;
        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? parsed) ||
            (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps))
            return false;

        uri = parsed;
        isHttps = parsed.Scheme == Uri.UriSchemeHttps;
        action = parsed.PathAndQuery;
        return true;
    }

    private string DecodeResponse(byte[] bytes, bool autoDecoding)
    {
        if (bytes.Length == 0) return string.Empty;
        if (autoDecoding)
        {
            try { return StrictUtf8.GetString(bytes); }
            catch (DecoderFallbackException) { /* Keep the legacy ANSI fallback below. */ }
        }
        return LegacyEncoding.GetString(bytes);
    }

    private void ResetResponseMetadata()
    {
        Charset = string.Empty;
        TotalSize = 0;
        LastModified = string.Empty;
        ResponseSize = 0;
        ResponseDateTime = default;
        ResponseStartRange = 0;
        RedirectUrl = string.Empty;
    }

    private static long GetStreamSize(Stream stream) => stream.CanSeek ? stream.Length : 0;

    private string ReadFirstLine(string path)
    {
        if (!File.Exists(path)) return string.Empty;
        try
        {
            using var reader = new StreamReader(path, LegacyEncoding, detectEncodingFromByteOrderMarks: false);
            return reader.ReadLine() ?? string.Empty;
        }
        catch (IOException) { return string.Empty; }
        catch (UnauthorizedAccessException) { return string.Empty; }
    }

    private void WriteFirstLine(string path, string value)
    {
        try { File.WriteAllText(path, value + Environment.NewLine, LegacyEncoding); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    public void Dispose()
    {
        _disposed = true;
    }
}
