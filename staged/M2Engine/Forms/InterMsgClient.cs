namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Values read from the M2 message-server configuration.</summary>
public interface IInterMsgClientHost
{
    string MessageServerAddress { get; }
    int MessageServerPort { get; }
    uint GetTickCount();
    bool IsDebuggerPresent { get; }
    void TerminateApplication();
    string DecodeString(string encoded);
    void WriteLog(string message);
}

/// <summary>Adapter for the non-blocking Delphi TClientSocket component.</summary>
public interface IInterMsgClientTransport
{
    bool Connected { get; }
    string Address { get; set; }
    int Port { get; set; }
    bool Active { get; set; }
    void SendText(string text);
    void Close();
}

/// <summary>Fields decoded from one complete parenthesized message frame.</summary>
public sealed record InterMsgDecodedFrame(int MessageType, string EncodedValue,
    int DecodedValue, string RemainingFields);

/// <summary>
/// C# port of the active behavior in M2Engine/Forms/InterMsgClient.pas.
/// Connect/retry and parenthesis framing are retained. The Delphi message-type
/// case arms are all empty, so decoded frames are intentionally not acted on.
/// Socket and application globals are supplied by narrow host interfaces.
/// </summary>
public sealed class InterMsgClient
{
    private readonly IInterMsgClientHost _host;
    private readonly IInterMsgClientTransport _socket;
    private uint _lastConnectTick;
    private string _receiveText = string.Empty;

    public InterMsgClient(IInterMsgClientHost host, IInterMsgClientTransport socket)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _socket = socket ?? throw new ArgumentNullException(nameof(socket));
    }

    public string PendingText => _receiveText;
    public uint LastConnectTick => _lastConnectTick;

    /// <summary>Deactivates the old socket and snapshots the configured endpoint.</summary>
    public void ConnectMsgServer()
    {
        _socket.Active = false;
        _socket.Address = _host.MessageServerAddress;
        _socket.Port = _host.MessageServerPort;
        _lastConnectTick = _host.GetTickCount();
    }

    /// <summary>Runs one Delphi timer tick, including the 20-second reconnect rule.</summary>
    public void Run()
    {
        if (_socket.Connected)
        {
            DecodeSocStr();
        }
        else
        {
            uint now = _host.GetTickCount();
            if (unchecked(now - _lastConnectTick) > 20_000)
            {
                // The Delphi source samples the clock again when it records the
                // reconnect attempt (`MyGetTickCount` appears twice). Keep those
                // calls distinct so a host whose clock advances between reads
                // preserves the same timestamp semantics.
                _lastConnectTick = _host.GetTickCount();
                _socket.Active = true;
            }
        }

        if (_host.IsDebuggerPresent)
            _host.TerminateApplication();
    }

    /// <summary>Delphi OnConnect handler.</summary>
    public void OnConnect() => _receiveText = string.Empty;

    /// <summary>Delphi OnRead handler; fragments remain buffered until complete.</summary>
    public void OnRead(string receivedText) => _receiveText += receivedText ?? string.Empty;

    /// <summary>Delphi OnError handler: close the socket and suppress the VCL error.</summary>
    public void OnError(ref int errorCode)
    {
        _socket.Close();
        errorCode = 0;
    }

    /// <summary>Sends the source protocol's parenthesized message only while connected.</summary>
    public void SendSocket(string message)
    {
        if (_socket.Connected)
            _socket.SendText("(" + (message ?? string.Empty) + ")");
    }

    /// <summary>
    /// Consumes complete frames just as DecodeSocStr did. The original switch has
    /// empty branches for SS_200 through SS_214, so valid frames are parsed then ignored.
    /// The source clears its receive buffer before parsing. A malformed decode or
    /// parse input therefore logs the same marker without restoring the consumed data.
    /// </summary>
    public void DecodeSocStr()
    {
        if (!_receiveText.Contains(')')) return;

        try
        {
            string buffered = _receiveText;
            _receiveText = string.Empty; // Delphi clears sRecvMsg before parsing.
            var frames = ParseCompleteFrames(buffered, _host.DecodeString, out _);
            // Deliberately no switch side effects: every source SS_* branch is empty.
            _ = frames;
        }
        catch
        {
            _host.WriteLog("[Exception] FrmIdSoc.DecodeSocStr");
        }
    }

    /// <summary>
    /// Parses complete `(...)` messages and preserves incomplete suffix data. This
    /// helper also makes the source's empty message dispatch independently testable.
    /// </summary>
    public static IReadOnlyList<InterMsgDecodedFrame> ParseCompleteFrames(
        string input, Func<string, string> decodeString, out string remainder)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(decodeString);

        var result = new List<InterMsgDecodedFrame>();
        string pending = input;
        while (TryTakeFrame(ref pending, out string body))
        {
            if (body.Length == 0) break; // Delphi exits its loop when ArrestStringEx returns an empty frame.
            string cursor = body;
            string typeText = TakeToken(ref cursor, '/');
            // Delphi calls GetValidStr3 twice: the first field is the message
            // code, the second is decoded. Any remaining slash-delimited tail
            // is returned in s14 and ignored by every empty case branch.
            string encoded = TakeToken(ref cursor, '/');
            int messageType = ParseInt(typeText, 0);
            string decodedText = decodeString(encoded);
            int decodedValue = ParseInt(decodedText, -1);
            result.Add(new InterMsgDecodedFrame(messageType, encoded, decodedValue, cursor));
        }
        remainder = pending;
        return result;
    }

    private static bool TryTakeFrame(ref string pending, out string body)
    {
        int start = pending.IndexOf('(');
        if (start < 0)
        {
            body = string.Empty;
            return false;
        }
        int end = pending.IndexOf(')', start + 1);
        if (end < 0)
        {
            body = string.Empty;
            return false;
        }

        body = pending.Substring(start + 1, end - start - 1);
        pending = pending[(end + 1)..];
        return true;
    }

    // HUtil32.GetValidStr3 drops leading repeated delimiters, then returns the
    // first non-empty token and the text following its delimiter.
    private static string TakeToken(ref string text, char delimiter)
    {
        int start = 0;
        while (start < text.Length && text[start] == delimiter) start++;
        int end = text.IndexOf(delimiter, start);
        if (end < 0)
        {
            string last = text[start..];
            text = string.Empty;
            return last;
        }

        string token = text.Substring(start, end - start);
        text = text[(end + 1)..];
        return token;
    }

    private static int ParseInt(string text, int defaultValue)
    {
        if (text.Length == 0) return defaultValue;
        char first = text[0];
        if (!(first is >= '0' and <= '9' or '+' or '-')) return defaultValue;
        return int.TryParse(text, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out int value) ? value : defaultValue;
    }
}
