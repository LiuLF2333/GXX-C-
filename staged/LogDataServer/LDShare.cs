// First-party C# port of GameOfGeeM2/LogDataServer/LDShare.pas.
// The packed records have explicit byte codecs so their Delphi wire layout does
// not depend on CLR struct marshalling, host endianness, or runtime string layout.

using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using System.Globalization;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.LogDataServer;

public static class LDShare
{
    static LDShare() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public const uint ControlMsgHeaderIdent = 0x422C9CD1;

    public const uint CMSG_HEARTBEAT = 1000;
    public const uint CMSG_CHECK_PASSWORD = 1001;
    public const uint CMSG_SEARCH_LOG = 1002;

    public const uint SMSG_HEARTBEAT = 1000;
    public const uint SMSG_CHECK_PASSWORD_OK = 1001;
    public const uint SMSG_CHECK_PASSWORD_FAIL = 1002;
    public const uint SMSG_SEARCH_START = 1003;
    public const uint SMSG_SEARCH_LOG = 1004;
    public const uint SMSG_SEARCH_LOG_END = 1005;

    public const int MaxControlSessions = 30;
    public const int ControlMessageHeaderSize = 12;
    public const int ControlSearchInfoSize = 456;
    public const int ControlLogDataSize = 305;
    public const int tLogServer = 2;

    private static readonly string[] ActorNames = ["-", "人物", "假人", "英雄", "假人英雄", "人形怪", "怪物"];

    public static string[] LogActorTypeNames => (string[])ActorNames.Clone();

    public static string GetLogActorTypeName(TLogActorType actorType)
    {
        var index = (int)actorType;
        if ((uint)index >= (uint)ActorNames.Length)
            throw new ArgumentOutOfRangeException(nameof(actorType));
        return ActorNames[index];
    }

    // Preserves the original `if nInt < 10 then '0' + IntToStr(nInt)` rule,
    // including its result for negative values.
    public static string IntToString(int value) => value < 10
        ? "0" + value.ToString(System.Globalization.CultureInfo.InvariantCulture)
        : value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    // The Delphi routine omitted the +1 normally used in unsigned tick wrap
    // arithmetic. Keep that boundary behavior for protocol/UI compatibility.
    public static uint tick_diff(uint tickStart, uint tickEnd) => tickEnd >= tickStart
        ? tickEnd - tickStart
        : unchecked(uint.MaxValue - tickStart + tickEnd);

    public static Encoding DefaultAnsiEncoding
    {
        get
        {
            // Delphi AnsiString uses the process Windows ACP. Do not derive
            // this from the current .NET culture, which callers may change at
            // runtime and which can differ from the machine ACP.
            var codePage = GetACP();
            try { return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback); }
            catch (ArgumentException) { return Encoding.Latin1; }
        }
    }

    [DllImport("kernel32.dll")]
    private static extern int GetACP();

    internal static byte[] EncodeShortString(string? value, int maxBytes, Encoding encoding)
    {
        var result = new byte[maxBytes + 1];
        var bytes = encoding.GetBytes(value ?? string.Empty);
        var count = Math.Min(bytes.Length, maxBytes);
        result[0] = checked((byte)count);
        bytes.AsSpan(0, count).CopyTo(result.AsSpan(1));
        return result;
    }

    internal static string DecodeShortString(ReadOnlySpan<byte> bytes, int maxBytes, Encoding encoding)
    {
        if (bytes.Length < maxBytes + 1)
            throw new ArgumentException("ShortString field is truncated.", nameof(bytes));
        var count = Math.Min(bytes[0], maxBytes);
        return encoding.GetString(bytes.Slice(1, count));
    }
}

public enum TLogActorType : byte
{
    latNone = 0,
    latHuman = 1,
    latDummyHuman = 2,
    latHero = 3,
    latDummyHero = 4,
    latPlayMonster = 5,
    latMonster = 6
}

public sealed record TCmd(int Cmd, bool Check, string Text);
public sealed record TLogAction(int Action, string Text);

/// <summary>In-memory form of the server-side, non-packed Delphi TLogData record.</summary>
public sealed record TLogData(
    int nIndx,
    int nServerNumber,
    int nServerIndex,
    uint nAct,
    string sMapName,
    int nX,
    int nY,
    string sObjectName,
    TLogActorType ObjectType,
    string sItemName,
    int nItemIndex,
    string sActObjectName,
    int nData1,
    int nData2,
    string LogDesc,
    DateTime Date);

/// <summary>Filter sent by a remote log-query client (456-byte packed Delphi record).</summary>
public sealed class TControlSearchInfo
{
    public int SearchStartDay { get; set; }
    public int SearchEndDay { get; set; }
    public bool[] SearchActions { get; set; } = new bool[256];
    public int SearchWhere { get; set; }
    public string SearchObjName { get; set; } = string.Empty;
    public string SearchActObjName { get; set; } = string.Empty;
    public int SearchActObjType { get; set; }
    public string SearchItemName { get; set; } = string.Empty;
    public int SearchItemID { get; set; }

    public static TControlSearchInfo Decode(ReadOnlySpan<byte> source, Encoding? ansiEncoding = null)
    {
        if (source.Length != LDShare.ControlSearchInfoSize)
            throw new ArgumentException($"Expected {LDShare.ControlSearchInfoSize} bytes.", nameof(source));

        var encoding = ansiEncoding ?? LDShare.DefaultAnsiEncoding;
        var info = new TControlSearchInfo
        {
            SearchStartDay = BinaryPrimitives.ReadInt32LittleEndian(source),
            SearchEndDay = BinaryPrimitives.ReadInt32LittleEndian(source[4..]),
            SearchActions = new bool[256],
            SearchWhere = BinaryPrimitives.ReadInt32LittleEndian(source[264..]),
            SearchObjName = LDShare.DecodeShortString(source[268..328], 59, encoding),
            SearchActObjName = LDShare.DecodeShortString(source[328..388], 59, encoding),
            SearchActObjType = BinaryPrimitives.ReadInt32LittleEndian(source[388..]),
            SearchItemName = LDShare.DecodeShortString(source[392..452], 59, encoding),
            SearchItemID = BinaryPrimitives.ReadInt32LittleEndian(source[452..])
        };
        for (var i = 0; i < info.SearchActions.Length; i++)
            info.SearchActions[i] = source[8 + i] != 0;
        return info;
    }

    public byte[] Encode(Encoding? ansiEncoding = null)
    {
        if (SearchActions is null || SearchActions.Length != 256)
            throw new InvalidOperationException("SearchActions must contain exactly 256 entries.");

        var encoding = ansiEncoding ?? LDShare.DefaultAnsiEncoding;
        var result = new byte[LDShare.ControlSearchInfoSize];
        BinaryPrimitives.WriteInt32LittleEndian(result, SearchStartDay);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(4), SearchEndDay);
        for (var i = 0; i < SearchActions.Length; i++) result[8 + i] = SearchActions[i] ? (byte)1 : (byte)0;
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(264), SearchWhere);
        LDShare.EncodeShortString(SearchObjName, 59, encoding).CopyTo(result, 268);
        LDShare.EncodeShortString(SearchActObjName, 59, encoding).CopyTo(result, 328);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(388), SearchActObjType);
        LDShare.EncodeShortString(SearchItemName, 59, encoding).CopyTo(result, 392);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(452), SearchItemID);
        return result;
    }
}

/// <summary>A single result row in the 305-byte packed Delphi response record.</summary>
public sealed record TControlLogData(
    int nIndx,
    int nServerNumber,
    int nServerIndex,
    uint nAct,
    string sMapName,
    int nX,
    int nY,
    string sObjectName,
    TLogActorType ObjectType,
    string sItemName,
    int nItemIndex,
    string sActObjectName,
    int nData1,
    int nData2,
    string LogDesc,
    DateTime Date)
{
    public static TControlLogData Decode(ReadOnlySpan<byte> source, Encoding? ansiEncoding = null)
    {
        if (source.Length != LDShare.ControlLogDataSize)
            throw new ArgumentException($"Expected {LDShare.ControlLogDataSize} bytes.", nameof(source));
        var encoding = ansiEncoding ?? LDShare.DefaultAnsiEncoding;
        return new TControlLogData(
            BinaryPrimitives.ReadInt32LittleEndian(source),
            BinaryPrimitives.ReadInt32LittleEndian(source[4..]),
            BinaryPrimitives.ReadInt32LittleEndian(source[8..]),
            BinaryPrimitives.ReadUInt32LittleEndian(source[12..]),
            LDShare.DecodeShortString(source[16..56], 39, encoding),
            BinaryPrimitives.ReadInt32LittleEndian(source[56..]),
            BinaryPrimitives.ReadInt32LittleEndian(source[60..]),
            LDShare.DecodeShortString(source[64..104], 39, encoding),
            (TLogActorType)source[104],
            LDShare.DecodeShortString(source[105..145], 39, encoding),
            BinaryPrimitives.ReadInt32LittleEndian(source[145..]),
            LDShare.DecodeShortString(source[149..189], 39, encoding),
            BinaryPrimitives.ReadInt32LittleEndian(source[189..]),
            BinaryPrimitives.ReadInt32LittleEndian(source[193..]),
            LDShare.DecodeShortString(source[197..297], 99, encoding),
            DateTime.FromOADate(BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(source[297..]))));
    }

    public byte[] Encode(Encoding? ansiEncoding = null)
    {
        var encoding = ansiEncoding ?? LDShare.DefaultAnsiEncoding;
        var result = new byte[LDShare.ControlLogDataSize];
        BinaryPrimitives.WriteInt32LittleEndian(result, nIndx);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(4), nServerNumber);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8), nServerIndex);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(12), nAct);
        LDShare.EncodeShortString(sMapName, 39, encoding).CopyTo(result, 16);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(56), nX);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(60), nY);
        LDShare.EncodeShortString(sObjectName, 39, encoding).CopyTo(result, 64);
        result[104] = (byte)ObjectType;
        LDShare.EncodeShortString(sItemName, 39, encoding).CopyTo(result, 105);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(145), nItemIndex);
        LDShare.EncodeShortString(sActObjectName, 39, encoding).CopyTo(result, 149);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(189), nData1);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(193), nData2);
        LDShare.EncodeShortString(LogDesc, 99, encoding).CopyTo(result, 197);
        BinaryPrimitives.WriteInt64LittleEndian(result.AsSpan(297), BitConverter.DoubleToInt64Bits(Date.ToOADate()));
        return result;
    }
}

public sealed record TControlMsgHeader(uint dwCode, uint dwCmd, uint nLength)
{
    public byte[] Encode()
    {
        var bytes = new byte[LDShare.ControlMessageHeaderSize];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, dwCode);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), dwCmd);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), nLength);
        return bytes;
    }

    public static TControlMsgHeader Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < LDShare.ControlMessageHeaderSize)
            throw new ArgumentException("Control message header is truncated.", nameof(bytes));
        return new TControlMsgHeader(
            BinaryPrimitives.ReadUInt32LittleEndian(bytes),
            BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..]),
            BinaryPrimitives.ReadUInt32LittleEndian(bytes[8..]));
    }
}

/// <summary>Transport adapter for Delphi's WM_COPYDATA notification path.</summary>
public interface IGameCenterMessageTransport
{
    void SendCopyData(nint targetWindow, uint from, ReadOnlyMemory<byte> nullTerminatedAnsiText);
}

/// <summary>Transport adapter for the legacy TCP control-message protocol.</summary>
public interface IControlMessageSocket
{
    int Send(ReadOnlySpan<byte> data);
}

public static class LDShareMessages
{
    public static void SendGameCenterMsg(
        IGameCenterMessageTransport transport,
        nint gameCenterHandle,
        ushort wIdent,
        string sendMessage,
        Encoding? ansiEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(sendMessage);
        var encoding = ansiEncoding ?? LDShare.DefaultAnsiEncoding;
        var text = encoding.GetBytes(sendMessage);
        var payload = new byte[text.Length + 1];
        text.CopyTo(payload, 0);
        var from = ((uint)wIdent << 16) | (ushort)LDShare.tLogServer;
        transport.SendCopyData(gameCenterHandle, from, payload);
    }

    public static void SendControlMsg(Socket socket, uint command, ReadOnlySpan<byte> payload)
    {
        ArgumentNullException.ThrowIfNull(socket);
        SendControlMsg(new SocketControlMessageAdapter(socket), command, payload);
    }

    public static void SendControlMsg(IControlMessageSocket socket, uint command, ReadOnlySpan<byte> payload)
    {
        ArgumentNullException.ThrowIfNull(socket);
        var header = new TControlMsgHeader(LDShare.ControlMsgHeaderIdent, command, checked((uint)payload.Length)).Encode();
        var frame = new byte[header.Length + payload.Length];
        header.CopyTo(frame, 0);
        payload.CopyTo(frame.AsSpan(header.Length));

        var sent = 0;
        while (sent < frame.Length)
        {
            var count = socket.Send(frame.AsSpan(sent));
            if (count <= 0) throw new SocketException((int)SocketError.ConnectionReset);
            sent += count;
        }
    }

    private sealed class SocketControlMessageAdapter(Socket socket) : IControlMessageSocket
    {
        public int Send(ReadOnlySpan<byte> data) => socket.Send(data, SocketFlags.None);
    }
}

/// <summary>String-list subset used by the original INI/IP and per-session queues.</summary>
public class TLockStringList : IDisposable, IReadOnlyList<string>
{
    private readonly object _gate = new();
    private readonly List<string> _items = new();
    private readonly Encoding _encoding;
    private bool _disposed;

    public TLockStringList(Encoding? encoding = null) => _encoding = encoding ?? LDShare.DefaultAnsiEncoding;

    public int Count { get { lock (_gate) { ThrowIfDisposed(); return _items.Count; } } }
    public string this[int index] { get { lock (_gate) { ThrowIfDisposed(); return _items[index]; } } }
    public string Strings(int index) => this[index];

    public int Add(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        lock (_gate) { ThrowIfDisposed(); _items.Add(value); return _items.Count - 1; }
    }

    public void Delete(int index) { lock (_gate) { ThrowIfDisposed(); _items.RemoveAt(index); } }
    public void Clear() { lock (_gate) { ThrowIfDisposed(); _items.Clear(); } }
    public int IndexOf(string value) { lock (_gate) { ThrowIfDisposed(); return _items.FindIndex(x => string.Equals(x, value, StringComparison.OrdinalIgnoreCase)); } }

    public void Lock()
    {
        Monitor.Enter(_gate);
        try { ThrowIfDisposed(); }
        catch { Monitor.Exit(_gate); throw; }
    }
    public void UnLock() => Monitor.Exit(_gate);

    public void LoadFromFile(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var loaded = File.ReadAllLines(path, _encoding);
        lock (_gate) { ThrowIfDisposed(); _items.Clear(); _items.AddRange(loaded); }
    }

    public void SaveToFile(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        string[] snapshot;
        lock (_gate) { ThrowIfDisposed(); snapshot = _items.ToArray(); }
        File.WriteAllText(path, string.Join("\r\n", snapshot) + (snapshot.Length == 0 ? string.Empty : "\r\n"), _encoding);
    }

    public IEnumerator<string> GetEnumerator()
    {
        lock (_gate) { ThrowIfDisposed(); return _items.ToArray().AsEnumerable().GetEnumerator(); }
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    public void Dispose()
    {
        lock (_gate) { _items.Clear(); _disposed = true; }
    }

    protected void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}

/// <summary>Case-insensitive TStringList behavior with the explicit lock used by Delphi callers.</summary>
public sealed class TSafeHashStringList(Encoding? encoding = null) : TLockStringList(encoding);

/// <summary>In-memory session state; socket lifetime remains owned by the host server.</summary>
public sealed class TControlSessionInfo
{
    public Socket? Socket { get; set; }
    public uint ConnectTick { get; set; }
    public string RecvText { get; set; } = string.Empty;
    public uint RecvTick { get; set; }
    public uint SendHeartbeatTick { get; set; }
    public bool IsPasswordOK { get; set; }
    public bool DelayClose { get; set; }
    public uint DelayCloseTick { get; set; }
    public TLockStringList MsgList { get; set; } = new();
    public bool IsRunning { get; set; }
}

public static class LDShareDefaults
{
    public const string BaseDir = @".\BaseDir";
    public const string Caption = "LogDataSrv";
    public const int ServerPort = 10000;
    public const int MaxControlSessions = LDShare.MaxControlSessions;
}

/// <summary>
/// Per-process equivalent of the mutable Delphi unit globals. The host owns one
/// instance and passes it to UI/server components, avoiding hidden static state.
/// </summary>
public sealed class LogDataServerSharedState : IDisposable
{
    public string sBaseDir { get; set; } = LDShareDefaults.BaseDir;
    public string sServerName { get; set; } = string.Empty;
    public string sCaption { get; set; } = LDShareDefaults.Caption;
    public int nServerPort { get; set; } = LDShareDefaults.ServerPort;
    public nint g_dwGameCenterHandle { get; set; }
    public ushort g_nControlPort { get; set; }
    public string g_sControlPassword { get; set; } = string.Empty;
    public string g_ControlIPFile { get; set; } = string.Empty;
    public TSafeHashStringList g_ControlIPList { get; }
    public TControlSessionInfo[] g_ControlSessionArray { get; }
    public object g_ControlSessionCS { get; } = new();

    public LogDataServerSharedState(Encoding? ansiEncoding = null)
    {
        g_ControlIPList = new TSafeHashStringList(ansiEncoding);
        g_ControlSessionArray = Enumerable.Range(0, LDShare.MaxControlSessions)
            .Select(_ => new TControlSessionInfo()).ToArray();
    }

    public void Dispose()
    {
        g_ControlIPList.Dispose();
        foreach (var session in g_ControlSessionArray) session.MsgList.Dispose();
    }
}
