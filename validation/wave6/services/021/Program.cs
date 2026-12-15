using GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static GeneralGateEndpoint[] Entries() =>
[
    new("127.0.0.1", 5100, 7100),
    new("10.0.0.2", 5200, 7200)
];

var gates = Entries();
var result = GeneralGateEditPolicy.Apply(false, 1, gates, "192.0.2.1", "6000", "7000");
Check(!result.IndexAccepted && gates[0] == new GeneralGateEndpoint("127.0.0.1", 5100, 7100),
    "hidden form exits without changes");
result = GeneralGateEditPolicy.Apply(true, 0, gates, "192.0.2.1", "6000", "7000");
Check(!result.IndexAccepted && gates[0].ServerPort == 5100, "Delphi one-based low bound is enforced");
result = GeneralGateEditPolicy.Apply(true, 3, gates, "192.0.2.1", "6000", "7000");
Check(!result.IndexAccepted && gates[1].ServerPort == 5200, "Delphi one-based high bound is enforced");

result = GeneralGateEditPolicy.Apply(true, 1, gates, " 192.0.2.9 ", " 6001 ", " 7001 ");
Check(result == new GeneralGateEditResult(true, true, true, true), "valid fields report all changes");
Check(gates[0] == new GeneralGateEndpoint("192.0.2.9", 6001, 7001), "trimmed valid fields update target gate");
Check(gates[1] == new GeneralGateEndpoint("10.0.0.2", 5200, 7200), "one-based selection does not edit adjacent gate");

result = GeneralGateEditPolicy.Apply(true, 2, gates, "hostname", "0", "65536");
Check(result == new GeneralGateEditResult(true, false, false, false), "invalid independent values are rejected");
Check(gates[1] == new GeneralGateEndpoint("10.0.0.2", 5200, 7200), "invalid address and port inputs preserve old values");

result = GeneralGateEditPolicy.Apply(true, 1, gates, "192.0.2.10", "not-a-number", "7102");
Check(result == new GeneralGateEditResult(true, true, false, true), "one invalid port does not suppress other field updates");
Check(gates[0] == new GeneralGateEndpoint("192.0.2.10", 6001, 7102), "address then server port then gate port are independent");

foreach (string accepted in new[] { "0xC0000201", "0300.0000.0002", "192.0.2.1", "192.0.513" })
{
    gates = Entries();
    result = GeneralGateEditPolicy.Apply(true, 1, gates, accepted, "1", "65535");
    Check(result.AddressChanged, $"legacy inet_addr accepts {accepted}");
}
foreach (string rejected in new[] { "255.255.255.255", "256.0.0.1", "192.0.2.1.9", "08.0.0.1", "2001:db8::1", "host" })
{
    gates = Entries();
    result = GeneralGateEditPolicy.Apply(true, 1, gates, rejected, "1", "65535");
    Check(!result.AddressChanged, $"legacy inet_addr rejects {rejected}");
}

foreach (string rejectedPort in new[] { "0", "65536", "-1", "2147483648", "invalid", "" })
{
    gates = Entries();
    result = GeneralGateEditPolicy.Apply(true, 1, gates, "127.0.0.1", rejectedPort, rejectedPort);
    Check(!result.ServerPortChanged && !result.GatePortChanged, $"ports reject {rejectedPort}");
    Check(gates[0].ServerPort == 5100 && gates[0].GatePort == 7100, "port rejection leaves old values");
}

// HUtil32.Str_ToInt first checks that the leading character is a decimal digit or sign.
// Consequently StrToInt64's native '$' hexadecimal form is unreachable from GeneralConfig.
gates = Entries();
result = GeneralGateEditPolicy.Apply(true, 1, gates, "127.0.0.1", "$1F40", "0x1F40");
Check(!result.ServerPortChanged && !result.GatePortChanged,
    "GeneralConfig rejects hex-prefixed ports before StrToInt64");

gates = Entries();
result = GeneralGateEditPolicy.Apply(true, 1, gates, "127.0.0.1", "\u00A06001", "\u00A07001");
Check(!result.ServerPortChanged && !result.GatePortChanged,
    "Delphi Trim does not remove non-breaking spaces from numeric input");

gates = Entries();
result = GeneralGateEditPolicy.Apply(true, 1, gates, "\u00A0192.0.2.1", "\u00016001\u001F", "\u00017001\u001F");
Check(!result.AddressChanged && result.ServerPortChanged && result.GatePortChanged,
    "Delphi Trim removes boundary control characters but preserves NBSP");
Check(gates[0] == new GeneralGateEndpoint("127.0.0.1", 6001, 7001),
    "Delphi-compatible trim applies only ASCII control boundaries");

Console.WriteLine("GeneralGateEditPolicy checks passed.");
