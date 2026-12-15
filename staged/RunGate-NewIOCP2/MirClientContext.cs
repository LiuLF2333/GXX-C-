using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>
/// The message header shared with the Delphi RunGate context. Delphi lays this
/// record out as a 64-bit Recog followed by four 16-bit words (16 bytes total).
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TMirDefaultMessage
{
    public long Recog;
    public ushort Ident;
    public ushort Param;
    public ushort Tag;
    public ushort Series;
}

/// <summary>A dequeued client packet, including its original DWORD tick semantics.</summary>
public sealed record TProcessMsg(TMirDefaultMessage DefMessage, uint TimeTick, bool IsDelayed, byte[] Data);

/// <summary>
/// Injectable counterpart to the Delphi global locked-user list. Seconds are
/// stored as integer values, matching TObject(nTime) in the original unit.
/// Implementations must make each operation safe when called inside a lock.
/// </summary>
public interface ILockedUserRegistry
{
    void Lock();
    void Unlock();
    int Count { get; }
    void Clear();
    int IndexOf(string characterName);
    int GetSecondsAt(int index);
    void SetSecondsAt(int index, int seconds);
    void Add(string characterName, int seconds);
    void RemoveAt(int index);
}

public interface IMirClientContextHost
{
    bool SaveLockStatus { get; }
    int MaximumLockSeconds { get; }
    bool ShowLockLog { get; }
    string LockMessageTemplate { get; }
    void SendLockState(bool locked, string? displayedMessage);
    void WriteLockLog(string characterName, int seconds);
    void SendServerData(int contextId, IntPtr socket, int userListIndex, ReadOnlyMemory<byte> packet);
}

/// <summary>
/// Managed behavior slice of Delphi TMirClientContext. It ports the session's
/// client-message queue and lock-user bookkeeping. The original unit is an
/// 11k-line IOCP handler; socket/IOCP dispatch, gameplay packet handlers,
/// verification, anti-plug streaming, and VCL/global services remain host work
/// and are intentionally not represented by no-op methods here.
/// </summary>
public sealed class TMirClientContext
{
    private sealed record QueuedClientMessage(TMirDefaultMessage Header, uint Tick, bool Delayed, byte[] Data);

    private readonly object _messageSync = new();
    private readonly List<QueuedClientMessage?> _clientMessages = new();
    private readonly IMirClientContextHost _host;
    private uint _delayTick;

    public TMirClientContext(string characterName, IMirClientContextHost host)
    {
        CharacterName = characterName ?? throw new ArgumentNullException(nameof(characterName));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        LastAction = MirClientBaseAction.Other;
    }

    public string CharacterName { get; set; }
    public string Account { get; set; } = string.Empty;
    public string LogFileCharacterName { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string MachineId { get; set; } = string.Empty;
    public string MapName { get; set; } = string.Empty;
    public bool IsOldClient { get; set; } = true;
    public bool IsStartLogon { get; set; } = true;
    public bool LoginNoticeSent { get; set; }
    public uint SendDateToClientTick { get; set; }
    public bool IsLocked { get; private set; }
    public uint UnlockTick { get; private set; }
    public int UserListIndex { get; set; } = -1;
    public int PacketIndex { get; set; } = -1;
    public int PacketErrorCount { get; set; }
    public int MoveSpeed { get; set; }
    public int AttackSpeed { get; set; }
    public int SpellSpeed { get; set; }
    public long RecogId { get; set; }
    public MirClientBaseAction LastAction { get; set; }
    public bool IsChangeMap { get; set; }
    public byte Job { get; set; }
    public byte HeroJob { get; set; }
    public bool IsFirstBagQuery { get; set; }
    public bool IsClientSoftClose { get; set; }
    public int ClientLogoutDelay { get; set; }
    public bool IsDelayedLogout { get; set; }
    public uint DelayedLogoutTick { get; set; }
    public bool IsValidClose { get; set; }
    public int ClientCloseDelay { get; set; }
    public bool IsDelayedClose { get; set; }
    public uint DelayedCloseTick { get; set; }
    public bool SendGmClose { get; private set; }
    public uint ConnectionTick { get; private set; }
    public uint DelayGateTick => _delayTick;
    public int ContextId { get; set; }
    public IntPtr Socket { get; set; }

    public int PendingClientMessageCount
    {
        get { lock (_messageSync) return _clientMessages.Count; }
    }

    /// <summary>
    /// Ports ProcessClientMessage's queue admission condition. The source only
    /// admits ordinary client packets when now is strictly greater than the
    /// delay gate plus 50 ms. Ident 41002 is excluded from the optional flood
    /// count, but is still enqueued.
    /// </summary>
    public ClientMessageAdmission EnqueueClientMessage(
        TMirDefaultMessage header,
        ReadOnlySpan<byte> data,
        uint now,
        bool antiPlugEnabled,
        int maximumPacketCount,
        bool kickOverPacketLimit)
    {
        lock (_messageSync)
        {
            if (now <= unchecked(_delayTick + 50U))
                return new ClientMessageAdmission(false, 0, false);

            _clientMessages.Add(new QueuedClientMessage(header, now, false, data.ToArray()));
            int packetCount = CountForFloodCheck(antiPlugEnabled);
            bool overloaded = kickOverPacketLimit && packetCount >= maximumPacketCount;
            return new ClientMessageAdmission(true, packetCount, overloaded);
        }
    }

    /// <summary>
    /// Ports DelayClientMessage: advances every queued packet's tick, inserts
    /// the delayed message at the head, and moves the admission gate forward.
    /// All arithmetic is unchecked to retain DWORD wrap behavior.
    /// </summary>
    public void DelayClientMessage(TMirDefaultMessage header, ReadOnlySpan<byte> data, uint now, uint delayMilliseconds)
    {
        lock (_messageSync)
        {
            for (int i = 0; i < _clientMessages.Count; i++)
            {
                if (_clientMessages[i] is { } queued)
                    _clientMessages[i] = queued with { Tick = unchecked(queued.Tick + delayMilliseconds) };
            }

            _clientMessages.Insert(0, new QueuedClientMessage(
                header, unchecked(now + delayMilliseconds), true, data.ToArray()));
            _delayTick = unchecked(now + delayMilliseconds);
        }
    }

    public bool TryDequeueClientMessage(out TProcessMsg? message)
    {
        lock (_messageSync)
        {
            while (_clientMessages.Count > 0)
            {
                QueuedClientMessage? queued = _clientMessages[0];
                _clientMessages.RemoveAt(0);
                if (queued is null)
                    continue;

                message = new TProcessMsg(queued.Header, queued.Tick, queued.Delayed, queued.Data);
                return true;
            }
        }

        message = null;
        return false;
    }

    public void ClearClientMessages()
    {
        lock (_messageSync)
            _clientMessages.Clear();
    }

    /// <summary>Send the 16-byte Delphi TDefaultMessage followed by ANSI payload bytes.</summary>
    public void SendMessageToServer(TMirDefaultMessage header, ReadOnlySpan<byte> payload)
    {
        byte[] packet = new byte[16 + payload.Length];
        MemoryMarshal.Write(packet.AsSpan(0, 16), in header);
        payload.CopyTo(packet.AsSpan(16));
        _host.SendServerData(ContextId, Socket, UserListIndex, packet);
    }

    /// <summary>Send a raw already-encoded packet to the server unchanged.</summary>
    public void SendMessageToServer(ReadOnlySpan<byte> packet)
        => _host.SendServerData(ContextId, Socket, UserListIndex, packet.ToArray());

    /// <summary>
    /// Ports the session-state portion of DoReset. As in Delphi, IsClose only
    /// suppresses the identity/login/anti-plug timing reset. Queue/session
    /// cleanup and SendGmClose happen either way, and the delay gate is left
    /// untouched because the source does not reset FDelayTick here.
    /// </summary>
    public void Reset(bool isClose, uint now)
    {
        if (!isClose)
        {
            ConnectionTick = now;
            UserListIndex = -1;
            PacketIndex = -1;
            PacketErrorCount = 0;
            IsStartLogon = true;
            LoginNoticeSent = false;
            SendDateToClientTick = 0;
            Account = string.Empty;
            CharacterName = string.Empty;
            LogFileCharacterName = string.Empty;
            Version = string.Empty;
            MachineId = string.Empty;
            MapName = string.Empty;
            IsOldClient = true;
            MoveSpeed = AttackSpeed = SpellSpeed = 0;
            RecogId = 0;
            IsChangeMap = false;
            Job = HeroJob = 0;
            IsLocked = false;
            UnlockTick = 0;
            IsFirstBagQuery = false;
            IsClientSoftClose = false;
            ClientLogoutDelay = 0;
            IsDelayedLogout = false;
            DelayedLogoutTick = now;
            IsValidClose = false;
            ClientCloseDelay = 0;
            IsDelayedClose = false;
            DelayedCloseTick = now;
            LastAction = MirClientBaseAction.Other;
        }

        SendGmClose = true;
        ClearClientMessages();
    }

    /// <summary>Lock user and preserve the Delphi zero-only early return.</summary>
    public void LockUser(int seconds, uint now)
    {
        if (seconds == 0)
            return;

        string displayed = _host.LockMessageTemplate.Replace("%d", seconds.ToString(), StringComparison.Ordinal);
        _host.SendLockState(true, displayed);
        if (_host.ShowLockLog)
            _host.WriteLockLog(CharacterName, seconds);

        UnlockTick = unchecked(now + (uint)(seconds * 1000));
        IsLocked = true;
    }

    public void UnlockUser(ILockedUserRegistry registry, uint now)
    {
        ArgumentNullException.ThrowIfNull(registry);
        if (!IsLocked)
            return;

        IsLocked = false;
        _host.SendLockState(false, null);
        UpdateLockedUserList(this, registry, _host.SaveLockStatus, now);
    }

    private int CountForFloodCheck(bool antiPlugEnabled)
        => antiPlugEnabled ? _clientMessages.Count(x => x is not null && x.Header.Ident != 41002) : _clientMessages.Count;

    /// <summary>Exact behavior of the Delphi global UpdateLockUserList helper.</summary>
    public static void UpdateLockedUserList(TMirClientContext context, ILockedUserRegistry registry, bool saveLockStatus, uint now)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(registry);
        registry.Lock();
        try
        {
            if (!saveLockStatus)
            {
                if (registry.Count > 0)
                    registry.Clear();
                return;
            }

            int index = registry.IndexOf(context.CharacterName);
            bool activeLock = context.IsLocked && context.UnlockTick > now;
            if (index >= 0)
            {
                if (activeLock)
                    registry.SetSecondsAt(index, (int)((context.UnlockTick - now) / 1000U));
                else
                    registry.RemoveAt(index);
            }
            else if (activeLock)
            {
                registry.Add(context.CharacterName, (int)((context.UnlockTick - now) / 1000U));
            }
        }
        finally
        {
            registry.Unlock();
        }
    }

    /// <summary>Exact behavior of the Delphi global GetUserLockTime helper.</summary>
    public static int GetUserLockTime(TMirClientContext context, ILockedUserRegistry registry, bool saveLockStatus, int configuredLockSeconds)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(registry);
        registry.Lock();
        try
        {
            if (!saveLockStatus)
            {
                if (registry.Count > 0)
                    registry.Clear();
                return 0;
            }

            int index = registry.IndexOf(context.CharacterName);
            if (index < 0)
                return 0;
            int seconds = registry.GetSecondsAt(index);
            return seconds > 0 ? Math.Min(seconds, configuredLockSeconds) : 0;
        }
        finally
        {
            registry.Unlock();
        }
    }

}

public enum MirClientBaseAction : byte { Other, Hit, Spell, Walk, Run, Turn, CutMeat }

public readonly record struct ClientMessageAdmission(bool Enqueued, int FloodCount, bool IsOverloaded);

/// <summary>Delphi SubStringOccurences, including its non-overlapping match rule.</summary>
public static class MirClientText
{
    public static int SubStringOccurrences(string substring, string source, bool caseSensitive)
    {
        ArgumentNullException.ThrowIfNull(substring);
        ArgumentNullException.ThrowIfNull(source);
        if (substring.Length == 0)
            return 0;

        StringComparison comparison = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        int count = 0;
        int start = 0;
        while (start <= source.Length - substring.Length)
        {
            int found = source.IndexOf(substring, start, comparison);
            if (found < 0)
                break;
            count++;
            start = found + substring.Length;
        }
        return count;
    }
}
