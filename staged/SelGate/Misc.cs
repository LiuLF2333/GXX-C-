using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.Common;

namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>Message identifiers and program ordinals from SelGate/Misc.pas.</summary>
public static class SelGateMiscConstants
{
    public const ushort SG_FORMHANDLE = 1000;
    public const ushort SG_STARTNOW = 1001;
    public const ushort SG_STARTOK = 1002;
    public const ushort SG_ACTIVE = 1003;
    public const ushort GS_QUIT = 2000;

    // Preserve the Delphi enum ordinals because they are packed into WM_COPYDATA wParam.
    public const ushort tDBServer = 0;
    public const ushort tLoginSrv = 1;
    public const ushort tLogServer = 2;
    public const ushort tM2Server = 3;
    public const ushort tLoginGate = 4;
    public const ushort tLoginGate1 = 5;
    public const ushort tSelGate = 6;
    public const ushort tSelGate1 = 7;
    public const ushort tRunGate = 8;
    public const ushort tRunGate1 = 9;
    public const ushort tRunGate2 = 10;
    public const ushort tRunGate3 = 11;
    public const ushort tRunGate4 = 12;
    public const ushort tRunGate5 = 13;
    public const ushort tRunGate6 = 14;
    public const ushort tRunGate7 = 15;

    public const ushort SM_OUTOFCONNECTION = ServerProtocolConstants.SmOutOfConnection;
}

/// <summary>One live SelGate session projection used by the IP moderation helpers.</summary>
public interface ISelGateMiscSession
{
    bool HasGameServer { get; }
    bool GameServerActive { get; }
    int NativeIpAddress { get; }
    int LoginHandleState { get; }
    int ServerObjectId { get; }
    bool KickPending { get; set; }
    void SendOutOfConnection(int serverObjectId);
    void CloseClientSocket();
}

/// <summary>
/// Adapter for global service/config/session state, IPAddrFilter, SHSocket and GameCenter.
/// IP integers use the exact IPv4 value stored by Delphi/WinSock (little-endian host DWORD).
/// </summary>
public interface ISelGateMiscRuntime
{
    bool ServiceStarted { get; }
    bool KickOverPacketSize { get; }
    BlockIpMethod BlockMethod { get; }
    bool NetComGate { get; }
    IReadOnlyList<ISelGateMiscSession?> Users { get; }
    Encoding LegacyEncoding { get; }
    void AddToTemporaryBlockList(int nativeIpAddress);
    void AddToPermanentBlockList(int nativeIpAddress);
    void FreeSendSocket(ISelGateMiscSession session);
    void SendCopyDataMessage(nint targetHandle, int wParam, ReadOnlyMemory<byte> payload);
    nint GameCenterHandle { get; }
}

/// <summary>
/// Port of the active helpers in SelGate/Misc.pas. GUI state, IP lists, sockets and the process
/// window handle remain host-owned. CheckAccountName intentionally preserves the source's
/// Unicode-character ranges rather than replacing them with a modern account-name policy.
/// </summary>
public static class SelGateMisc
{
    /// <summary>Closes active sessions from the supplied native-order IPv4 value.</summary>
    public static void CloseIPConnect(ISelGateMiscRuntime runtime, int remoteIp)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        if (!runtime.ServiceStarted) return;

        foreach (ISelGateMiscSession? user in runtime.Users)
        {
            if (user is null || !user.HasGameServer || !user.GameServerActive ||
                user.NativeIpAddress != remoteIp)
                continue;

            if (user.LoginHandleState >= 2)
            {
                user.SendOutOfConnection(user.ServerObjectId);
                user.KickPending = true;
            }
            else
            {
                runtime.FreeSendSocket(user);
            }
        }
    }

    /// <summary>
    /// Packet-size policy overload. Disconnect policy refuses admission without adding an IP
    /// rule; temporary/permanent policies record the address and close matching sessions.
    /// </summary>
    public static bool KickUser(ISelGateMiscRuntime runtime, int remoteIp)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        if (!runtime.KickOverPacketSize) return true;

        switch (runtime.BlockMethod)
        {
            case BlockIpMethod.Disconnect:
                return false;
            case BlockIpMethod.TemporaryBlock:
                runtime.AddToTemporaryBlockList(remoteIp);
                CloseIPConnect(runtime, remoteIp);
                return false;
            case BlockIpMethod.PermanentBlock:
                runtime.AddToPermanentBlockList(remoteIp);
                CloseIPConnect(runtime, remoteIp);
                return false;
            default:
                return true;
        }
    }

    /// <summary>Applies configured packet-size policy to one established session.</summary>
    public static void KickUser(ISelGateMiscRuntime runtime, ISelGateMiscSession user)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(user);
        if (!runtime.KickOverPacketSize) return;

        runtime.FreeSendSocket(user);
        user.KickPending = true;
        switch (runtime.BlockMethod)
        {
            case BlockIpMethod.TemporaryBlock:
                runtime.AddToTemporaryBlockList(user.NativeIpAddress);
                break;
            case BlockIpMethod.PermanentBlock:
                runtime.AddToPermanentBlockList(user.NativeIpAddress);
                break;
        }
    }

    /// <summary>Blocks one established session without closing its socket.</summary>
    public static void BlockUser(ISelGateMiscRuntime runtime, ISelGateMiscSession user)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(user);
        if (!runtime.KickOverPacketSize) return;

        user.KickPending = true;
        switch (runtime.BlockMethod)
        {
            case BlockIpMethod.TemporaryBlock:
                runtime.AddToTemporaryBlockList(user.NativeIpAddress);
                break;
            case BlockIpMethod.PermanentBlock:
                runtime.AddToPermanentBlockList(user.NativeIpAddress);
                break;
        }
    }

    /// <summary>Reverses the byte order of a DWORD IPv4 address, exactly like the Delphi helper.</summary>
    public static uint ReverseIP(uint ip) =>
        ((ip & 0x000000FFu) << 24) |
        ((ip & 0x0000FF00u) << 8) |
        ((ip & 0x00FF0000u) >> 8) |
        ((ip & 0xFF000000u) >> 24);

    /// <summary>
    /// Parses a run of ASCII decimal digits from the front of an AnsiString buffer. This mirrors
    /// Delphi's <c>var nPos</c> parameter by setting position to the consumed byte count. The span
    /// should include a terminating zero byte if it models PAnsiChar.
    /// </summary>
    public static int AnsiStrToVal(ReadOnlySpan<byte> text, ref int position)
    {
        position = 0;
        int total = 0;
        while (position < text.Length)
        {
            byte c = text[position];
            if (c < (byte)'0' || c > (byte)'9') break;
            total = unchecked(total * 10 + (c - (byte)'0'));
            position++;
        }
        return total;
    }

    /// <summary>Value-returning convenience API for callers that do not need the consumed length.</summary>
    public static (int Value, int Position) ParseAnsiStrToVal(ReadOnlySpan<byte> text)
    {
        int position = 0;
        int value = AnsiStrToVal(text, ref position);
        return (value, position);
    }

    /// <summary>
    /// Builds SelGate's WM_COPYDATA wParam and sends a NUL-terminated legacy ANSI payload through
    /// the host. Layout matches MakeLong(Word(tSelGate/tSelGate1), messageId): enum ordinal in
    /// LOWORD, message identifier in HIWORD. The native SendMessage call is host-adapted because
    /// it requires the process's live GameCenter window handle and must be synchronous.
    /// </summary>
    public static void SendGameCenterMsg(ISelGateMiscRuntime runtime, ushort ident, string message)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(message);
        ushort program = runtime.NetComGate ? SelGateMiscConstants.tSelGate1 : SelGateMiscConstants.tSelGate;
        int wParam = unchecked((int)((uint)ident << 16 | program));
        byte[] encoded = runtime.LegacyEncoding.GetBytes(message);
        byte[] payload = new byte[checked(encoded.Length + 1)];
        encoded.CopyTo(payload, 0); // final byte is the source's NUL terminator
        runtime.SendCopyDataMessage(runtime.GameCenterHandle, wParam, payload);
    }

    /// <summary>
    /// Source-compatible account-name predicate. It accepts chars in ASCII range 0..'z'; for a
    /// character in U+00B0..U+00C8 it also accepts and consumes the following U+00A1..U+00FE
    /// character as the legacy two-byte Chinese encoding pair.
    /// </summary>
    public static bool CheckAccountName(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        int i = 0;
        while (i < name.Length)
        {
            char c = name[i];
            if (c < '0' || c > 'z')
            {
                bool validPair = c >= '\u00B0' && c <= '\u00C8' &&
                                 i + 1 < name.Length && name[i + 1] >= '\u00A1' && name[i + 1] <= '\u00FE';
                if (!validPair) return false;
                i++; // the outer loop's increment consumes the second legacy code unit
            }
            i++;
        }
        return true;
    }

    /// <summary>
    /// Optional direct Win32 adapter for GameCenter copy-data delivery. Callers may instead
    /// implement ISelGateMiscRuntime.SendCopyDataMessage for testing or process separation.
    /// </summary>
    public static class Win32CopyDataAdapter
    {
        public const uint WM_COPYDATA = 0x004A;

        [StructLayout(LayoutKind.Sequential)]
        private struct CopyDataStruct
        {
            public UIntPtr DataIdentifier;
            public uint ByteCount;
            public IntPtr Data;
        }

        [DllImport("user32.dll", EntryPoint = "SendMessageW", SetLastError = true)]
        private static extern IntPtr SendMessage(IntPtr hwnd, uint message, IntPtr wParam, ref CopyDataStruct lParam);

        public static void SendCopyData(IntPtr window, int wParam, ReadOnlySpan<byte> data)
        {
            if (!OperatingSystem.IsWindows())
                throw new PlatformNotSupportedException("WM_COPYDATA is available only on Windows.");
            if (window == IntPtr.Zero) return;

            IntPtr buffer = Marshal.AllocHGlobal(data.Length);
            try
            {
                if (!data.IsEmpty) Marshal.Copy(data.ToArray(), 0, buffer, data.Length);
                var copyData = new CopyDataStruct
                {
                    DataIdentifier = UIntPtr.Zero,
                    ByteCount = checked((uint)data.Length),
                    Data = buffer
                };
                SendMessage(window, WM_COPYDATA, new IntPtr(wParam), ref copyData);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
    }
}
