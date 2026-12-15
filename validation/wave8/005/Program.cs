using GameOfGeeM2.CSharp.LoginGate;

VerifyErrorDispatch();
VerifyReceiveExceptionBoundary();
VerifySendCompletionAndPartialSend();
Console.WriteLine("Wave 8/005 AcceptEx worker policy checks passed.");

static void VerifyErrorDispatch()
{
    var events = new List<string>();
    AcceptWorkerPolicy.HandleAllError(AcceptWorkerWorkType.Accept, 123, new object(),
        key => events.Add($"accept:{key}"), user => events.Add("user:" + (user is null ? "nil" : "set")));
    Check(events.SequenceEqual(new[] { "accept:123" }), "SOCKET_ACCEPT frees accept context using IO key");

    events.Clear();
    var userObject = new object();
    AcceptWorkerPolicy.HandleAllError(AcceptWorkerWorkType.Read, 0, userObject,
        _ => events.Add("accept"), user => events.Add(ReferenceEquals(user, userObject) ? "user" : "wrong"));
    Check(events.SequenceEqual(new[] { "user" }), "SOCKET_READ deletes user");

    events.Clear();
    AcceptWorkerPolicy.HandleAllError(AcceptWorkerWorkType.Send, 0, null,
        _ => events.Add("accept"), user => events.Add(user is null ? "nil-user" : "user"));
    Check(events.SequenceEqual(new[] { "nil-user" }), "SOCKET_SEND passes AddObject through, including nil");

    events.Clear();
    AcceptWorkerPolicy.HandleAllError((AcceptWorkerWorkType)99, 0, null,
        _ => events.Add("accept"), _ => events.Add("user"));
    Check(events.Count == 0, "unknown work type has no cleanup branch");
}

static void VerifyReceiveExceptionBoundary()
{
    var events = new List<string>();
    var result = AcceptWorkerPolicy.HandleRecvEvent(
        () => events.Add("buffers"),
        () => { events.Add("read"); throw new InvalidOperationException("read failed"); },
        message => events.Add("error:" + message));
    Check(!result, "read handler exceptions become false result");
    Check(events.SequenceEqual(new[] { "buffers", "read", "error:read failed" }), "buffers are set before try, exception callback follows");

    events.Clear();
    try
    {
        AcceptWorkerPolicy.HandleRecvEvent(
            () => throw new InvalidOperationException("buffer setup failed"),
            () => { events.Add("read"); return true; },
            _ => events.Add("error"));
        throw new InvalidOperationException("expected setup failure");
    }
    catch (InvalidOperationException ex) when (ex.Message == "buffer setup failed") { }
    Check(events.Count == 0, "buffer setup is outside the Delphi try/except boundary");

    try
    {
        AcceptWorkerPolicy.HandleRecvEvent(
            () => { },
            () => throw new InvalidOperationException("read failed"),
            _ => throw new ApplicationException("logger failed"));
        throw new InvalidOperationException("expected logger failure");
    }
    catch (ApplicationException ex) when (ex.Message == "logger failed") { }
}

static void VerifySendCompletionAndPartialSend()
{
    var events = new List<string>();
    uint offset = 17;
    uint remaining = 5;
    var finished = AcceptWorkerPolicy.HandleSendEvent(5, ref offset, ref remaining,
        () => { events.Add("finished"); return true; },
        () => { events.Add("post"); return (true, 0); },
        message => events.Add("error:" + message));
    Check(finished && offset == 17 && remaining == 5, "equal send length completes without moving buffer");
    Check(events.SequenceEqual(new[] { "finished" }), "completion callback called exactly once");

    events.Clear();
    offset = 17;
    remaining = 9;
    finished = AcceptWorkerPolicy.HandleSendEvent(4, ref offset, ref remaining,
        () => { events.Add("finished"); return true; },
        () => { events.Add($"post:{offset}:{remaining}"); return (false, 10054); },
        message => events.Add("error:" + message));
    Check(!finished && offset == 21 && remaining == 5, "partial send advances pointer and reduces remaining length before repost");
    Check(events.SequenceEqual(new[] { "post:21:5", "error:Error code: 10054" }), "failed repost reports the socket error after mutation");

    offset = 1;
    remaining = 2;
    try
    {
        AcceptWorkerPolicy.HandleSendEvent(3, ref offset, ref remaining,
            () => false,
            () => throw new IOException("post failed"),
            _ => { });
        throw new InvalidOperationException("expected post failure");
    }
    catch (IOException ex) when (ex.Message == "post failed") { }
    Check(offset == 4 && remaining == uint.MaxValue, "DWORD underflow and buffer advance remain visible when repost throws");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}
