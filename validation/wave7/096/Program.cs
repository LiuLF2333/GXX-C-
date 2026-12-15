using GameOfGeeM2.CSharp.TcpListServer.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var inputs = new (string? Text, ushort Expected, string Name)[]
{
    ("1923", 1923, "DFM default decimal"),
    (" \t1923\r\n", 1923, "Delphi Trim removes ASCII control/space edges"),
    ("\u000b+42\f", 42, "Delphi Trim includes vertical-tab and form-feed"),
    ("$1234", 0x1234, "dollar hexadecimal"),
    ("+$FFFF", ushort.MaxValue, "positive signed hex"),
    ("-$1", ushort.MaxValue, "negative signed hex narrows to Word"),
    ("65536", 0, "positive decimal Word narrowing wraps"),
    ("-1", ushort.MaxValue, "negative decimal Word narrowing wraps"),
    ("bad", 1923, "invalid text uses StrToIntDef default"),
    ("", 1923, "empty text uses default"),
    ("2147483648", 1923, "decimal Integer overflow uses default"),
    ("$FFFFFFFF", 1923, "positive hex beyond signed Integer uses default"),
    ("-$80000000", 0, "Int32 minimum narrows to Word zero"),
    ("\u00a01923\u00a0", 1923, "NBSP is not removed by Delphi Trim and therefore falls back")
};

foreach (var (text, expected, name) in inputs)
{
    int reads = 0;
    var writes = new List<ushort>();
    ushort result = Wave7ServerPortChangePolicy.Apply(() => { reads++; return text; }, writes.Add);
    Check(reads == 1, name + ": edit text read once");
    Check(result == expected, name + ": returned narrowed Word value");
    Check(writes.SequenceEqual([expected]), name + ": single field write after conversion");
}

Check(Wave7ServerPortChangePolicy.DelphiTrim("\u001f value \u001f") == "value", "Trim removes all boundary UTF-16 code units <= U+0020");
Check(Wave7ServerPortChangePolicy.DelphiTrim("\u00a0value\u00a0") == "\u00a0value\u00a0", "Trim preserves Unicode NBSP");

var order = new List<string>();
ushort applied = Wave7ServerPortChangePolicy.Apply(() => { order.Add("get-text"); return "$1F90"; }, port => { order.Add("set-word"); applied = port; });
Check(applied == 8080 && order.SequenceEqual(["get-text", "set-word"]), "read/convert/write source order");

bool readFailure = false;
try { Wave7ServerPortChangePolicy.Apply(() => throw new IOException("read"), _ => throw new Exception("must not write")); }
catch (IOException ex) when (ex.Message == "read") { readFailure = true; }
Check(readFailure, "text getter exception propagates before assignment");

bool writeFailure = false;
try { Wave7ServerPortChangePolicy.Apply(() => "1234", _ => throw new IOException("write")); }
catch (IOException ex) when (ex.Message == "write") { writeFailure = true; }
Check(writeFailure, "port setter exception propagates");

Console.WriteLine("Wave7 server port handler compatibility checks passed.");
