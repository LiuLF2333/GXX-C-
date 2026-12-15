using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new RecordingHost();
var list = new AddressListPolicy(host);
var first = list.Add("10.0.0.1");
var second = list.Add("10.0.0.2");
Check(first is not null && second is not null, "valid addresses are added");
Check(list.Count == 2, "valid adds append records");
Check(ReferenceEquals(list[0], first) && ReferenceEquals(list[1], second), "source preserves insertion order rather than sorting");
Check(first!.IpAddress == 0x0100000Au,
    "comparison value matches WinSock inet_addr native ULONG layout");
Check(first.Count == 0 && first.IpCountTick1 == 0 && first.IpDenyCount == 0, "new Delphi record fields are zero initialized");

var duplicateAlias = list.Add("10.0.1");
Check(ReferenceEquals(duplicateAlias, first), "duplicate numeric address returns the existing first record");
Check(list.Count == 2 && first.Ip == "10.0.0.1", "duplicate does not append or replace original spelling");
Check(ReferenceEquals(list.Find("10.0.0.1"), first), "Find compares numeric addresses and returns the first match");

var beforeInvalid = host.Events.Count;
Check(list.Add("") is null, "empty Add is rejected");
Check(list.Add("not-an-ip") is null, "invalid Add is rejected");
Check(list.Add("255.255.255.255") is null, "INADDR_NONE sentinel is rejected by Add");
Check(list.Find("not-an-ip") is null, "invalid Find returns no result");
Check(list.Count == 2, "invalid inputs do not change the collection");
Check(host.Events.Skip(beforeInvalid).Contains("lock") && host.Events.Skip(beforeInvalid).Contains("unlock"),
    "even rejected operations release the injected lock");

var sameIpDifferentObject = new AddressInfo { IpAddress = first.IpAddress, Ip = first.Ip };
Check(!list.Delete(sameIpDifferentObject), "Delete uses object identity, not equal IP contents");
Check(list.Delete(first), "Delete removes the exact record instance");
Check(list.Count == 1 && ReferenceEquals(list[0], second), "delete preserves the remaining insertion order");
Check(list.Find("10.0.0.1") is null, "deleted address is no longer found");

var lockHost = new RecordingHost { FailNextParse = true };
var lockList = new AddressListPolicy(lockHost);
try { lockList.Add("10.0.0.3"); throw new InvalidOperationException("parser exception expected"); }
catch (FormatException) { }
Check(lockHost.Events.SequenceEqual(new[] { "lock", "parse", "unlock" }), "lock is acquired before parsing and released after a parser exception");

var defaultHost = new WinSockInAddrPolicyHost();
var defaultList = new AddressListPolicy(defaultHost);
Check(defaultList.Add("192.0.2.9") is not null && defaultList.Find("192.0.2.9") is not null,
    "default managed WinSock-compatible adapter supports standard IPv4 addresses");
Console.WriteLine("GateShare address-list policy checks passed.");

sealed class RecordingHost : IAddressListPolicyHost
{
    public List<string> Events { get; } = [];
    public bool FailNextParse { get; set; }
    private readonly WinSockInAddrPolicyHost _parser = new();

    public bool TryParseInAddr(string address, out uint inAddr)
    {
        Events.Add("parse");
        if (FailNextParse)
        {
            FailNextParse = false;
            throw new FormatException("injected parser error");
        }

        return _parser.TryParseInAddr(address, out inAddr);
    }

    public void Lock() => Events.Add("lock");
    public void Unlock() => Events.Add("unlock");
}
