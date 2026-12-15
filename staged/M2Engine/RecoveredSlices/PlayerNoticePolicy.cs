namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public enum PlayerNoticeMessageId : ushort
{
    LoginNoticeOk = 1018,
    ClientDataFile = 5120
}

/// <summary>Message fields consumed by TPlayObject.RunNotice.</summary>
public readonly record struct PlayerNoticeMessage(
    ushort Ident,
    int Param1,
    int Param2,
    int Param3,
    nuint WParam,
    string Text);

/// <summary>Persistent RunNotice fields not covered by the host's live status service.</summary>
public sealed class PlayerNoticeState
{
    public bool NoticeSent { get; set; }
    public uint WaitLoginNoticeOkTick { get; set; }
    public bool EmergencyClose { get; set; }
    public bool IsSendRunNotice { get; set; }
    public uint SendClientDataFileTick { get; set; }
    public uint ReceivedNoticeCode { get; set; }
    public bool IsMobile { get; set; }
    public int ViewRange { get; set; }
    public ushort ScreenWidth { get; set; }
    public ushort ScreenHeight { get; set; }
    public byte ClientUiType { get; set; }
    public byte ClientViewRange { get; set; }
    public bool LoginNoticeOk { get; set; }
    public uint ClientTick { get; set; }
    public int ViewRangeExtY { get; set; }
}

/// <summary>
/// Explicit boundary for the legacy player status, wraparound clock, queued process
/// messages, network sends, ghost transition, and exception logging.
/// </summary>
public interface IPlayerNoticeHost
{
    bool KickFlag { get; }
    bool SoftClose { get; }
    uint TickCount { get; }
    int ViewRangeExtY { get; }
    int GlobalSendRefreshMessageRange { get; set; }
    void SendOutOfConnection();
    void MakeGhost();
    void SendNotice(bool realNotice);
    bool TryGetMessage(out PlayerNoticeMessage message);
    void SendClientDataFile(string fileName);
    void LogMainOutMessage(string message);
}

public enum PlayerNoticeTickResult
{
    SentInitialNotice,
    WaitingForMessages,
    LoginNoticeAccepted,
    Ghosted,
    ExceptionLogged
}

/// <summary>
/// Exact state and message ordering slice from TPlayObject.RunNotice in ObjPlayer.pas.
/// It covers connection-close precedence, first notice delivery, the strict 60-second
/// timeout, the 500ms delayed real notice, CM_CLIENTDATAFILE keepalive refresh, and
/// CM_LOGINNOTICEOK code validation/view-range setup. Notice contents and socket framing
/// remain owned by the client host.
/// </summary>
public static class PlayerNoticePolicy
{
    public const uint LoginNoticeTimeoutMilliseconds = 60_000;
    public const uint RunNoticeDelayMilliseconds = 500;
    public const string ExceptionMessage = "[Exception] TPlayObject.RunNotice";

    /// <summary>Runs one legacy RunNotice call and reports the control-flow exit taken.</summary>
    public static PlayerNoticeTickResult RunTick(PlayerNoticeState state, IPlayerNoticeHost host)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(host);

        // The source close branch is outside its try/except. Preserve both ordering
        // and exception propagation for the disconnect send / ghost transition.
        if (state.EmergencyClose || host.KickFlag || host.SoftClose)
        {
            if (host.KickFlag) host.SendOutOfConnection();
            host.MakeGhost();
            return PlayerNoticeTickResult.Ghosted;
        }

        try
        {
            if (!state.NoticeSent)
            {
                host.SendNotice(realNotice: false);
                state.NoticeSent = true;
                state.WaitLoginNoticeOkTick = host.TickCount;
                // Initial send always ends this invocation: no timeout, delayed real
                // notice, or queued message processing is performed on this pass.
                return PlayerNoticeTickResult.SentInitialNotice;
            }

            uint now = host.TickCount;
            if (unchecked(now - state.WaitLoginNoticeOkTick) > LoginNoticeTimeoutMilliseconds)
                state.EmergencyClose = true;

            if (!state.IsSendRunNotice && state.SendClientDataFileTick != 0 &&
                unchecked(host.TickCount - state.SendClientDataFileTick) >= RunNoticeDelayMilliseconds)
            {
                host.SendNotice(realNotice: true);
                state.IsSendRunNotice = true;
            }

            while (host.TryGetMessage(out var message))
            {
                if (message.Ident == (ushort)PlayerNoticeMessageId.ClientDataFile)
                {
                    if (message.Param1 == 0)
                        host.SendClientDataFile(message.Text);
                    // The timestamp refresh occurs even when Param1 suppresses file send,
                    // and after SendClientDataFile if the callback was needed.
                    state.WaitLoginNoticeOkTick = host.TickCount;
                }
                else if (message.Ident == (ushort)PlayerNoticeMessageId.LoginNoticeOk)
                {
                    uint receivedCode = unchecked((ushort)message.Param2) |
                        ((uint)unchecked((ushort)message.Param3) << 16);
                    if (receivedCode != state.ReceivedNoticeCode)
                    {
                        host.MakeGhost();
                        return PlayerNoticeTickResult.Ghosted;
                    }

                    state.IsMobile = message.Text.Length != 0;
                    state.ScreenWidth = unchecked((ushort)message.Param1);
                    state.ScreenHeight = unchecked((ushort)((uint)message.Param1 >> 16));
                    state.ClientUiType = unchecked((byte)message.WParam);
                    state.ClientViewRange = unchecked((byte)(message.WParam >> 8));
                    int viewRange = state.ClientViewRange;
                    if (viewRange <= 0) viewRange = 12;
                    if (state.ScreenWidth <= 800 && state.ScreenHeight <= 600)
                    {
                        if (viewRange < 12) viewRange = 12;
                    }
                    else
                    {
                        viewRange = unchecked(viewRange + 1);
                    }
                    if (viewRange > 40) viewRange = 40;
                    state.ViewRange = viewRange;
                    if (host.GlobalSendRefreshMessageRange < viewRange)
                        host.GlobalSendRefreshMessageRange = viewRange;
                    state.ViewRangeExtY = host.ViewRangeExtY;
                    state.LoginNoticeOk = true;
                    state.ClientTick = unchecked((uint)message.Param1);
                    return PlayerNoticeTickResult.LoginNoticeAccepted;
                }
            }

            return PlayerNoticeTickResult.WaitingForMessages;
        }
        catch
        {
            host.LogMainOutMessage(ExceptionMessage);
            return PlayerNoticeTickResult.ExceptionLogged;
        }
    }
}
