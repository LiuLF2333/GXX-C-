using GameOfGeeM2.CSharp.TcpListServer.RecoveredHandlers;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var events = new List<string>();
int stored = 0;
MaxSilenceTimeChangePolicy.Apply(
    () => { events.Add("read"); return " \t30\r\n"; },
    value => { events.Add("write:" + value); stored = value; });
Check(stored == 30, "trimmed decimal input is assigned as Delphi Integer");
Check(events.SequenceEqual(["read", "write:30"]), "read precedes single assignment");

foreach (string input in new[] { "", "bad", "2147483648", "-2147483649", "\v\f" })
{
    int? actual = null;
    MaxSilenceTimeChangePolicy.Apply(() => input, value => actual = value);
    Check(actual == 5, $"StrToIntDef fallback for '{input}'");
}

foreach (var (input, expected) in new[] { ("$10", 16), ("0x10", 16), ("-$1", -1), ("-$80000000", int.MinValue) })
{
    int? actual = null;
    MaxSilenceTimeChangePolicy.Apply(() => input, value => actual = value);
    Check(actual == expected, $"Delphi hexadecimal StrToIntDef form {input}");
}

Check(MaxSilenceTimeChangePolicy.TrimDelphi("\t 5 \r") == "5", "six Delphi trim characters are removed");
Check(MaxSilenceTimeChangePolicy.TrimDelphi("\u00A0 5 \u00A0") == "\u00A0 5 \u00A0", "Unicode NBSP is not treated as Delphi Trim whitespace");

var readFailure = new IOException("read");
var trace = new List<string>();
Exception? caught = null;
try { MaxSilenceTimeChangePolicy.Apply(() => { trace.Add("read"); throw readFailure; }, _ => trace.Add("write")); }
catch (Exception ex) { caught = ex; }
Check(ReferenceEquals(caught, readFailure) && trace.SequenceEqual(["read"]), "read failure propagates and skips assignment");

var writeFailure = new IOException("write");
caught = null;
try { MaxSilenceTimeChangePolicy.Apply(() => "bad", _ => throw writeFailure); }
catch (Exception ex) { caught = ex; }
Check(ReferenceEquals(caught, writeFailure), "assignment failure propagates unchanged");

Console.WriteLine("MaxSilenceTimeChangePolicy checks passed.");
