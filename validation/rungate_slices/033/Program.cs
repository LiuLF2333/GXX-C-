using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

var host = new FakeHost();
var policy = new MirClientInputPolicy(host);
var state = new MirClientSayState();

// The Delphi project is DCC Unicode; say length uses UTF-16 code units, while packet sizes
// arrive as AnsiString byte counts. A multibyte ANSI payload can therefore have a different limit.
var truncated = policy.FilterSay("甲乙丙丁", 10_000, state,
    new SayControlSettings(true, 3, 3_000, 2, 10, "禁言", "禁言%d秒"),
    new SayFilterSettings(false, false, SayFilterMode.DisableMessage, "", '*', false));
Check(truncated.Message == "甲乙丙" && !truncated.IsBlocked, "maximum chat length must count Delphi UTF-16 code units");
Check(state.LastSayTick == 10_000 && state.SayCount == 0, "first say must reset interval count and update tick");

var blockedByRate = policy.FilterSay("second", 11_000, state,
    new SayControlSettings(true, 70, 3_000, 0, 10, "禁言", "too fast %D sec"),
    new SayFilterSettings(false, false, SayFilterMode.DisableMessage, "", '*', false));
Check(blockedByRate.IsBlocked && blockedByRate.Message.Length == 0, "rate limit should block after max count");
Check(state.DisabledUntilTick == 21_000 && host.Warnings[^1] == "too fast 10 sec", "disable timer and case-insensitive %d format must match source");

var stillMuted = policy.FilterSay("third", 20_999, state,
    new SayControlSettings(true, 70, 3_000, 1, 10, "muted", "mute %d"),
    new SayFilterSettings(false, false, SayFilterMode.DisableMessage, "", '*', false));
Check(stillMuted.IsBlocked && host.Warnings[^1] == "muted", "muted window is strict CurTick < DisabledUntilTick");
var unmuted = policy.FilterSay("third", 21_000, state,
    new SayControlSettings(true, 70, 3_000, 1, 10, "muted", "mute %d"),
    new SayFilterSettings(false, false, SayFilterMode.DisableMessage, "", '*', false));
Check(!unmuted.IsBlocked, "mute expires at the exact DWORD deadline");

host.Filters.AddRange(new[] { "bad", "evil" });
host.Whitelist = false;
var replaced = policy.FilterSay("BAD bad evil", 22_000, new MirClientSayState(),
    new SayControlSettings(false, 70, 3_000, 2, 10, "muted", "mute %d"),
    new SayFilterSettings(true, false, SayFilterMode.ReplaceSelf, "warning", '*', true));
Check(replaced.Message == "*** *** ****" && host.ScriptTriggers == 2, "filter iteration, replacement and per-match trigger order mismatch");

host.ScriptTriggers = 0;
var blocked = policy.FilterSay("contains BAD", 22_000, new MirClientSayState(),
    new SayControlSettings(false, 70, 3_000, 2, 10, "muted", "mute %d"),
    new SayFilterSettings(true, false, SayFilterMode.BlockAll, "", '*', true));
Check(blocked.IsBlocked && blocked.Message == "" && host.ScriptTriggers == 1, "all-block empty warning should discard message");
var replacedWithWarning = policy.FilterSay("bad", 22_000, new MirClientSayState(),
    new SayControlSettings(false, 70, 3_000, 2, 10, "muted", "mute %d"),
    new SayFilterSettings(true, false, SayFilterMode.BlockAll, "warning", '*', false));
Check(!replacedWithWarning.IsBlocked && replacedWithWarning.Message == "warning", "all-block with warning text forwards substituted text");

host.Warnings.Clear();
var discardAndWarn = policy.FilterSay("evil", 22_000, new MirClientSayState(),
    new SayControlSettings(false, 70, 3_000, 2, 10, "muted", "mute %d"),
    new SayFilterSettings(true, false, SayFilterMode.DisableMessageAndWarn, "警告", '*', true));
Check(discardAndWarn.IsBlocked && discardAndWarn.Message == "" && host.Warnings.SequenceEqual(new[] { "警告" }), "disable-and-warn policy mismatch");
Check(host.ScriptTriggers == 2, "script triggering must occur once before each non-close matching mode");

host.Warnings.Clear();
var close = policy.FilterSay("bad", 22_000, new MirClientSayState(),
    new SayControlSettings(false, 70, 3_000, 2, 10, "muted", "mute %d"),
    new SayFilterSettings(true, false, SayFilterMode.CloseConnection, "warning", '*', true));
Check(close.IsBlocked && host.Closed == 1 && host.ScriptTriggers == 2, "close mode closes immediately without script trigger");

var utf8Packet = System.Text.Encoding.UTF8.GetBytes("你好");
var equal = policy.CheckPacketBytes(utf8Packet, utf8Packet.Length, 44, true, InputBlockMethod.PermanentBlock, "hero", "1.2.3.4");
Check(equal.IsAccepted && host.PermanentBlocks == 0, "packet exactly at maximum must be accepted");
var over = policy.CheckPacketBytes(utf8Packet, utf8Packet.Length - 1, 45, true, InputBlockMethod.TemporaryBlock, "hero", "1.2.3.4");
Check(!over.IsAccepted && over.ByteLength == 6 && host.TempBlocks.SequenceEqual(new[] { "1.2.3.4" }), "packet threshold is strict and must use UTF-8/Ansi bytes, not char count");
Check(host.LastLog == (6, "hero", "1.2.3.4", 45) && host.DelayCloses.SequenceEqual(new uint[] { 100 }), "oversized packet must log and delay close 100ms");
var noKick = policy.CheckPacketLength(100, 1, 46, false, InputBlockMethod.PermanentBlock, "hero", "2.3.4.5");
Check(noKick.IsAccepted && host.PermanentBlocks == 0 && host.DelayCloses.Count == 1, "disabled kick leaves oversized packets accepted");
var disconnect = policy.CheckPacketLength(11, 10, 47, true, InputBlockMethod.Disconnect, "hero", "3.4.5.6");
Check(!disconnect.IsAccepted && host.TempBlocks.Count == 1 && host.PermanentBlocks == 0 && host.LastLog.Item4 == 47, "disconnect mode should only log and delay close");
var permanent = policy.CheckPacketLength(11, 10, 48, true, InputBlockMethod.PermanentBlock, "hero", "4.5.6.7");
Check(!permanent.IsAccepted && host.PermanentBlocks == 1 && host.LastLog.Item4 == 48, "permanent block policy mismatch");
Console.WriteLine("RunGate input policy compatibility checks passed.");

static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }

sealed class FakeHost : IMirClientInputHost
{
    public List<string> Filters { get; } = new();
    public List<string> Warnings { get; } = new();
    public List<string> TempBlocks { get; } = new();
    public List<uint> DelayCloses { get; } = new();
    public bool Whitelist { get; set; }
    public int ScriptTriggers { get; set; }
    public int Closed { get; set; }
    public int PermanentBlocks { get; set; }
    public (int, string, string, int) LastLog { get; set; }
    public IReadOnlyList<string> SnapshotWordFilters() => Filters.ToArray();
    public bool IsSayWhitelisted(string message) => Whitelist;
    public void SendWarning(string message) => Warnings.Add(message);
    public void TriggerFilteredSayScript() => ScriptTriggers++;
    public void CloseSocket() => Closed++;
    public void DelayClose(uint milliseconds) => DelayCloses.Add(milliseconds);
    public void AddTemporaryBlock(string remoteAddress) => TempBlocks.Add(remoteAddress);
    public void AddPermanentBlock(string remoteAddress) => PermanentBlocks++;
    public void LogOversizedPacket(int byteLength, string characterName, string remoteAddress, int messageIdent)
        => LastLog = (byteLength, characterName, remoteAddress, messageIdent);
}

