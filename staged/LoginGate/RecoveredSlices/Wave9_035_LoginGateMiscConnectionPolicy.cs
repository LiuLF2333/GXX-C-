namespace GameOfGeeM2.CSharp.LoginGate.RecoveredSlices;

/// <summary>LoginGate's Delphi TBlockIPMethod ordinal mapping.</summary>
public enum LoginGateMiscBlockMethod : byte
{
    Disconnect = 0,
    TemporaryBlock = 1,
    PermanentBlock = 2
}

/// <summary>Session fields and operations observed by LoginGate/Misc.CloseIPConnect.</summary>
public interface ILoginGateMiscSession
{
    bool HasLastGameServer { get; }
    bool LastGameServerActive { get; }
    int NativeIpAddress { get; }
    int HandleLogin { get; }
    int ServerObjectId { get; }
    bool KickFlag { get; set; }
    void SendDefMessage(ushort messageId, int serverObjectId, int param3, int param4, int param5, string text);
    void FreeUserSocket();
}

/// <summary>Host boundary for the login gate's IP moderation helpers.</summary>
public interface ILoginGateMiscRuntime
{
    bool ServiceStarted { get; }
    bool KickOverPacketSize { get; }
    LoginGateMiscBlockMethod BlockMethod { get; }
    IReadOnlyList<ILoginGateMiscSession?> Users { get; }
    void AddToTemporaryBlockList(int nativeIpAddress);
    void AddToPermanentBlockList(int nativeIpAddress);
}

/// <summary>
/// Exact behavior slice for LoginGate/Misc's overloads and BlockUser. The session scan uses
/// the fixed-order user array, active last-game-server predicate, and per-user message/socket
/// effects in the order visible in the Delphi implementation.
/// </summary>
public static class Wave9_035_LoginGateMiscConnectionPolicy
{
    public const ushort OutOfConnectionMessage = 528;

    public static void CloseIpConnect(ILoginGateMiscRuntime runtime, int remoteIp)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        if (!runtime.ServiceStarted) return;

        foreach (ILoginGateMiscSession? user in runtime.Users)
        {
            if (user is null || !user.HasLastGameServer || !user.LastGameServerActive ||
                user.NativeIpAddress != remoteIp)
                continue;

            if (user.HandleLogin >= 2)
            {
                user.SendDefMessage(OutOfConnectionMessage, user.ServerObjectId, 0, 0, 0, string.Empty);
                user.KickFlag = true;
            }
            else
            {
                user.FreeUserSocket();
            }
        }
    }

    public static bool KickUser(ILoginGateMiscRuntime runtime, int remoteIp)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        if (!runtime.KickOverPacketSize) return true;

        switch (runtime.BlockMethod)
        {
            case LoginGateMiscBlockMethod.Disconnect:
                return false;
            case LoginGateMiscBlockMethod.TemporaryBlock:
                runtime.AddToTemporaryBlockList(remoteIp);
                CloseIpConnect(runtime, remoteIp);
                return false;
            case LoginGateMiscBlockMethod.PermanentBlock:
                runtime.AddToPermanentBlockList(remoteIp);
                CloseIpConnect(runtime, remoteIp);
                return false;
            default:
                return true;
        }
    }

    public static void KickUser(ILoginGateMiscRuntime runtime, ILoginGateMiscSession user)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(user);
        if (!runtime.KickOverPacketSize) return;

        user.FreeUserSocket();
        user.KickFlag = true;
        switch (runtime.BlockMethod)
        {
            case LoginGateMiscBlockMethod.TemporaryBlock:
                runtime.AddToTemporaryBlockList(user.NativeIpAddress);
                break;
            case LoginGateMiscBlockMethod.PermanentBlock:
                runtime.AddToPermanentBlockList(user.NativeIpAddress);
                break;
        }
    }

    public static void BlockUser(ILoginGateMiscRuntime runtime, ILoginGateMiscSession user)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(user);
        if (!runtime.KickOverPacketSize) return;

        user.KickFlag = true;
        switch (runtime.BlockMethod)
        {
            case LoginGateMiscBlockMethod.TemporaryBlock:
                runtime.AddToTemporaryBlockList(user.NativeIpAddress);
                break;
            case LoginGateMiscBlockMethod.PermanentBlock:
                runtime.AddToPermanentBlockList(user.NativeIpAddress);
                break;
        }
    }
}
