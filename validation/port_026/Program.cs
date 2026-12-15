using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(Marshal.SizeOf<TMirDefaultMessage>() == 16, "Delphi default message size");
Check(Marshal.OffsetOf<TMirDefaultMessage>(nameof(TMirDefaultMessage.Ident)).ToInt32() == 8, "Ident offset");

var host = new Host();
var context = new TMirClientContext("角色甲", host);
var ordinary = new TMirDefaultMessage { Ident = 123 };
var plugin = new TMirDefaultMessage { Ident = 41002 };
Check(!context.EnqueueClientMessage(ordinary, new byte[] { 1 }, 50, true, 99, true).Enqueued, "initial delay gate");
var first = context.EnqueueClientMessage(ordinary, new byte[] { 1, 2 }, 51, true, 99, true);
Check(first.Enqueued && first.FloodCount == 1, "ordinary admission");
var second = context.EnqueueClientMessage(plugin, new byte[] { 9 }, 52, true, 99, true);
Check(second.Enqueued && second.FloodCount == 1, "anti-plug packet excluded only from count");

context.DelayClientMessage(new TMirDefaultMessage { Ident = 777 }, new byte[] { 7 }, 100, 25);
Check(context.PendingClientMessageCount == 3, "delayed insertion");
var gated = context.EnqueueClientMessage(ordinary, new byte[] { 8 }, 150, false, 1, true);
Check(!gated.Enqueued && gated.FloodCount == 0 && !gated.IsOverloaded,
    "before FDelayTick + 50, Delphi does not calculate pending packet count or overflow");
Check(context.TryDequeueClientMessage(out var delayed) && delayed!.IsDelayed && delayed.TimeTick == 125, "delayed queue head and tick");
Check(context.TryDequeueClientMessage(out var shifted) && shifted!.TimeTick == 76, "existing queued tick shifted");
context.ClearClientMessages();
Check(!context.TryDequeueClientMessage(out _), "clear queue");

context.UserListIndex = 6;
context.ContextId = 42;
context.Socket = new IntPtr(99);
var outboundHeader = new TMirDefaultMessage { Recog = 0x102030405060708, Ident = 0x1234, Param = 2, Tag = 3, Series = 4 };
context.SendMessageToServer(outboundHeader, new byte[] { 0xAA, 0xBB });
Check(host.LastPacket!.Length == 18 && host.LastPacket[8] == 0x34 && host.LastPacket[16] == 0xAA, "header + payload wire format");
Check(host.LastSendMetadata == (42, new IntPtr(99), 6), "server routing metadata");
context.SendMessageToServer(new byte[] { 5, 4, 3 });
Check(host.LastPacket!.SequenceEqual(new byte[] { 5, 4, 3 }), "raw packet forwarding");

context.Reset(false, 1234);
Check(context.SendGmClose && context.ConnectionTick == 1234 && context.UserListIndex == -1 && context.IsStartLogon, "full reset state");
context.DelayClientMessage(new TMirDefaultMessage(), new byte[] { 9 }, 1250, 100);
context.Reset(true, 1400);
Check(context.PendingClientMessageCount == 0 && context.DelayGateTick == 1350 && context.IsStartLogon, "close reset keeps delay and identity fields");

context.CharacterName = "角色甲";
context.LockUser(10, 1000);
Check(context.IsLocked && context.UnlockTick == 11000 && host.SentLockMessage!.Contains("10", StringComparison.Ordinal), "lock state and tick");
var registry = new Registry();
TMirClientContext.UpdateLockedUserList(context, registry, true, 1000);
Check(registry.Items.SequenceEqual(new[] { ("角色甲", 10) }), "active lock is persisted in seconds");
Check(TMirClientContext.GetUserLockTime(context, registry, true, 5) == 5, "lock duration cap");
context.UnlockUser(registry, 1000);
Check(!context.IsLocked && host.UnlockCalls == 1 && registry.Items.Count == 0, "unlock and remove saved lock");
TMirClientContext.UpdateLockedUserList(context, registry, false, 0);
registry.Add("stale", 5);
Check(TMirClientContext.GetUserLockTime(context, registry, false, 5) == 0 && registry.Items.Count == 0, "disabled persistence clears registry");

Check(MirClientText.SubStringOccurrences("aba", "ababaaba", true) == 2, "non-overlapping substring search");
Check(MirClientText.SubStringOccurrences("ABC", "abcabc", false) == 2, "case-insensitive substring search");
Console.WriteLine("MirClientContext checks passed.");

sealed class Host : IMirClientContextHost
{
    public bool SaveLockStatus { get; set; } = true;
    public int MaximumLockSeconds { get; set; } = 5;
    public bool ShowLockLog { get; set; } = true;
    public string LockMessageTemplate { get; set; } = "locked %d";
    public string? SentLockMessage { get; private set; }
    public int UnlockCalls { get; private set; }
    public byte[]? LastPacket { get; private set; }
    public (int, IntPtr, int) LastSendMetadata { get; private set; }
    public void SendLockState(bool locked, string? displayedMessage) { if (locked) SentLockMessage = displayedMessage; else UnlockCalls++; }
    public void WriteLockLog(string characterName, int seconds) { }
    public void SendServerData(int contextId, IntPtr socket, int userListIndex, ReadOnlyMemory<byte> packet)
    { LastSendMetadata = (contextId, socket, userListIndex); LastPacket = packet.ToArray(); }
}

sealed class Registry : ILockedUserRegistry
{
    private readonly object _sync = new();
    public List<(string, int)> Items { get; } = new();
    public void Lock() => Monitor.Enter(_sync);
    public void Unlock() => Monitor.Exit(_sync);
    public int Count => Items.Count;
    public void Clear() => Items.Clear();
    public int IndexOf(string characterName) => Items.FindIndex(x => x.Item1 == characterName);
    public int GetSecondsAt(int index) => Items[index].Item2;
    public void SetSecondsAt(int index, int seconds) => Items[index] = (Items[index].Item1, seconds);
    public void Add(string characterName, int seconds) => Items.Add((characterName, seconds));
    public void RemoveAt(int index) => Items.RemoveAt(index);
}
