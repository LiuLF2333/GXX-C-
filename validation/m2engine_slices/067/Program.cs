using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

VerifyInitialNoticePrecedesEverything();
VerifyNoticeEligibilityTimingAndMessageOrder();
VerifyStrictTimeoutContinuesCurrentPass();
VerifyLoginNoticeAckAndViewRangePolicy();
VerifyEarlyCloseAndExceptionPaths();
Console.WriteLine("M2Engine slice 067 checks passed.");

static void VerifyInitialNoticePrecedesEverything()
{
    var state = new PlayerNoticeState { SendClientDataFileTick = 100 };
    var host = new FakeHost { Now = 1_000 };
    host.Messages.Enqueue(new PlayerNoticeMessage((ushort)PlayerNoticeMessageId.ClientDataFile, 0, 0, 0, 0, "file.dat"));

    var result = PlayerNoticePolicy.RunTick(state, host);

    Check(result == PlayerNoticeTickResult.SentInitialNotice, "initial notice result");
    Check(host.Events.SequenceEqual(["notice:initial", "tick:1000"]), "first pass only sends initial notice then records tick");
    Check(state.NoticeSent && state.WaitLoginNoticeOkTick == 1_000, "initial notice flags and timer");
    Check(host.Messages.Count == 1 && host.ClientFiles.Count == 0, "initial pass leaves queued messages unread");
}

static void VerifyNoticeEligibilityTimingAndMessageOrder()
{
    // Delay starts at 500ms exactly, is gated by nonzero start tick and the sent flag.
    var state = new PlayerNoticeState
    {
        NoticeSent = true,
        WaitLoginNoticeOkTick = 9_000,
        SendClientDataFileTick = 500,
        ReceivedNoticeCode = 0x12345678
    };
    var host = new FakeHost { Now = 1_000, ViewRangeExtY = 7 };
    host.Messages.Enqueue(new PlayerNoticeMessage((ushort)PlayerNoticeMessageId.ClientDataFile, 0, 0, 0, 0, "client.dat"));
    host.Messages.Enqueue(new PlayerNoticeMessage((ushort)PlayerNoticeMessageId.LoginNoticeOk, PackWords(1024, 768), 0x5678, 0x1234, PackBytes(2, 15), "mobile"));
    host.Messages.Enqueue(new PlayerNoticeMessage(77, 0, 0, 0, 0, "ignored-after-ack"));

    var result = PlayerNoticePolicy.RunTick(state, host);

    Check(result == PlayerNoticeTickResult.LoginNoticeAccepted, "valid login ack exits as accepted");
    Check(host.Events.SequenceEqual(["tick:1000", "tick:1000", "notice:real", "dequeue:5120", "send-file:client.dat", "tick:1000", "dequeue:1018"]),
        "real notice eligibility precedes FIFO message handling");
    Check(state.IsSendRunNotice, "successful real notice suppresses later sends");
    Check(state.WaitLoginNoticeOkTick == 1_000, "client data request refreshes login timeout tick");
    Check(host.Messages.Count == 1, "valid ack breaks before later messages");
    Check(state.IsMobile && state.LoginNoticeOk, "ack sets mobile and login-ok state");
    Check(state.ScreenWidth == 1024 && state.ScreenHeight == 768 && state.ClientTick == (uint)PackWords(1024, 768), "ack screen/client tick unpacking");
    Check(state.ClientUiType == 2 && state.ClientViewRange == 15, "ack wParam byte fields");
    Check(state.ViewRange == 16 && host.GlobalSendRefreshMessageRange == 16 && state.ViewRangeExtY == 7, "large-screen view range increment and global maximum");

    var exactBoundary = new PlayerNoticeState { NoticeSent = true, IsSendRunNotice = true, SendClientDataFileTick = 500 };
    var boundaryHost = new FakeHost { Now = 999 };
    Check(PlayerNoticePolicy.RunTick(exactBoundary, boundaryHost) == PlayerNoticeTickResult.WaitingForMessages,
        "499 ms does not send delayed notice");
    Check(!boundaryHost.Events.Contains("notice:real"), "notice not sent before 500ms");

    var zeroStart = new PlayerNoticeState { NoticeSent = true, SendClientDataFileTick = 0 };
    var zeroStartHost = new FakeHost { Now = 1_000 };
    PlayerNoticePolicy.RunTick(zeroStart, zeroStartHost);
    Check(!zeroStartHost.Events.Contains("notice:real"), "zero client-file tick disables delayed notice even after 500ms");
}

static void VerifyStrictTimeoutContinuesCurrentPass()
{
    var state = new PlayerNoticeState { NoticeSent = true, WaitLoginNoticeOkTick = 10 };
    var host = new FakeHost { Now = 60_010 };

    var exact = PlayerNoticePolicy.RunTick(state, host);
    Check(exact == PlayerNoticeTickResult.WaitingForMessages && !state.EmergencyClose, "timeout is strict greater-than 60 seconds");

    host.Now = 60_011;
    host.Messages.Enqueue(new PlayerNoticeMessage((ushort)PlayerNoticeMessageId.ClientDataFile, 1, 0, 0, 0, "suppressed.dat"));
    var over = PlayerNoticePolicy.RunTick(state, host);
    Check(over == PlayerNoticeTickResult.WaitingForMessages && state.EmergencyClose, "timeout sets emergency-close state");
    Check(state.WaitLoginNoticeOkTick == 60_011 && host.ClientFiles.Count == 0, "suppressed data request still refreshes wait tick without sending file");
    Check(PlayerNoticePolicy.RunTick(state, host) == PlayerNoticeTickResult.Ghosted, "emergency close takes effect on next tick");
    Check(host.Events.Last() == "ghost" && !host.Events.Contains("out-of-connection?"), "non-kick emergency close ghosts without disconnect packet");
}

static void VerifyLoginNoticeAckAndViewRangePolicy()
{
    static (PlayerNoticeState State, FakeHost Host) Ack(int width, int height, byte clientRange)
    {
        var state = new PlayerNoticeState { NoticeSent = true, ReceivedNoticeCode = 55 };
        var host = new FakeHost { Now = 1, ViewRangeExtY = 9 };
        host.Messages.Enqueue(new PlayerNoticeMessage((ushort)PlayerNoticeMessageId.LoginNoticeOk,
            PackWords(unchecked((ushort)width), unchecked((ushort)height)), 55, 0, PackBytes(3, clientRange), ""));
        Check(PlayerNoticePolicy.RunTick(state, host) == PlayerNoticeTickResult.LoginNoticeAccepted, "valid ack should be accepted");
        return (state, host);
    }

    var tiny = Ack(800, 600, 3);
    Check(tiny.State.ViewRange == 12, "small-resolution view range minimum 12");
    Check(!tiny.State.IsMobile, "empty ack message is not mobile");

    var desktop = Ack(801, 600, 0);
    Check(desktop.State.ViewRange == 13, "non-small resolution applies default 12 then increments by one");

    var capped = Ack(1280, 720, 255);
    Check(capped.State.ViewRange == 40, "view range capped at 40 after desktop increment");

    var wrongCodeState = new PlayerNoticeState { NoticeSent = true, ReceivedNoticeCode = 0xAABBCCDD };
    var wrongCodeHost = new FakeHost { Now = 10 };
    wrongCodeHost.Messages.Enqueue(new PlayerNoticeMessage((ushort)PlayerNoticeMessageId.LoginNoticeOk, 0, 0xCCDD, 0xAABB, 0, ""));
    Check(PlayerNoticePolicy.RunTick(wrongCodeState, wrongCodeHost) == PlayerNoticeTickResult.LoginNoticeAccepted, "matching checksum accepted across signed source fields");

    var mismatchState = new PlayerNoticeState { NoticeSent = true, ReceivedNoticeCode = 1 };
    var mismatchHost = new FakeHost { Now = 10 };
    mismatchHost.Messages.Enqueue(new PlayerNoticeMessage((ushort)PlayerNoticeMessageId.LoginNoticeOk, 0, 2, 0, 0, ""));
    mismatchHost.Messages.Enqueue(new PlayerNoticeMessage((ushort)PlayerNoticeMessageId.ClientDataFile, 0, 0, 0, 0, "should-remain"));
    Check(PlayerNoticePolicy.RunTick(mismatchState, mismatchHost) == PlayerNoticeTickResult.Ghosted, "wrong code ghosts immediately");
    Check(mismatchHost.Events.Last() == "ghost" && mismatchHost.Messages.Count == 1, "wrong ack stops FIFO processing after ghost");
}

static void VerifyEarlyCloseAndExceptionPaths()
{
    var kickState = new PlayerNoticeState { NoticeSent = false };
    var kickHost = new FakeHost { KickFlag = true };
    Check(PlayerNoticePolicy.RunTick(kickState, kickHost) == PlayerNoticeTickResult.Ghosted, "kick early close");
    Check(kickHost.Events.SequenceEqual(["out-of-connection?", "ghost"]), "kick sends disconnect before ghost; no notice");

    var softState = new PlayerNoticeState { NoticeSent = false };
    var softHost = new FakeHost { SoftClose = true };
    Check(PlayerNoticePolicy.RunTick(softState, softHost) == PlayerNoticeTickResult.Ghosted, "soft close early close");
    Check(softHost.Events.SequenceEqual(["ghost"]), "soft close does not send disconnect packet");

    var sendFailureState = new PlayerNoticeState { NoticeSent = false };
    var sendFailureHost = new FakeHost { ThrowOnInitialNotice = true, Now = 25 };
    Check(PlayerNoticePolicy.RunTick(sendFailureState, sendFailureHost) == PlayerNoticeTickResult.ExceptionLogged, "in-try send errors are logged");
    Check(!sendFailureState.NoticeSent && sendFailureState.WaitLoginNoticeOkTick == 0, "failed initial send does not advance flags/timer");
    Check(sendFailureHost.Events.SequenceEqual(["notice:initial", "log:[Exception] TPlayObject.RunNotice"]), "exception log follows failed send");

    var kickFailureHost = new FakeHost { KickFlag = true, ThrowOnDisconnect = true };
    CheckThrows<IOException>(() => PlayerNoticePolicy.RunTick(new PlayerNoticeState(), kickFailureHost), "early close branch is outside source try/except");
    Check(!kickFailureHost.Events.Contains("ghost"), "failed disconnect send prevents MakeGhost");
}

static int PackWords(ushort low, ushort high) => unchecked((int)((uint)low | ((uint)high << 16)));
static nuint PackBytes(byte low, byte high) => (nuint)(low | (high << 8));

static void CheckThrows<TException>(Action action, string description) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException(description);
}

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
}

sealed class FakeHost : IPlayerNoticeHost
{
    public Queue<PlayerNoticeMessage> Messages { get; } = new();
    public List<string> Events { get; } = [];
    public List<string> ClientFiles { get; } = [];
    public uint Now { get; set; }
    public bool KickFlag { get; set; }
    public bool SoftClose { get; set; }
    public int ViewRangeExtY { get; set; }
    public int GlobalSendRefreshMessageRange { get; set; }
    public bool ThrowOnInitialNotice { get; set; }
    public bool ThrowOnDisconnect { get; set; }
    public uint TickCount { get { Events.Add("tick:" + Now); return Now; } }
    public void SendOutOfConnection()
    {
        Events.Add("out-of-connection?");
        if (ThrowOnDisconnect) throw new IOException("disconnect send failed");
    }
    public void MakeGhost() => Events.Add("ghost");
    public void SendNotice(bool realNotice)
    {
        Events.Add(realNotice ? "notice:real" : "notice:initial");
        if (!realNotice && ThrowOnInitialNotice) throw new IOException("initial send failed");
    }
    public bool TryGetMessage(out PlayerNoticeMessage message)
    {
        if (Messages.Count == 0) { message = default; return false; }
        message = Messages.Dequeue();
        Events.Add("dequeue:" + message.Ident);
        return true;
    }
    public void SendClientDataFile(string fileName)
    {
        Events.Add("send-file:" + fileName);
        ClientFiles.Add(fileName);
    }
    public void LogMainOutMessage(string message) => Events.Add("log:" + message);
}
