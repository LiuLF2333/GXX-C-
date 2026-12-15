using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new RecordingHost("8000");
GatePortChangePolicy.Handle(host);
Check(host.Events.SequenceEqual(new[] { "read", "parse:8000", "write:8000" }),
    "handler reads text, converts the exact value, then writes the global");
Check(host.Value == 8000, "valid port is assigned unchanged as a Delphi Integer");

var whitespaceFailure = new FormatException("test parser rejects this exact string");
host = new RecordingHost(" 8000 ") { ParseFailure = whitespaceFailure };
Exception? observed = null;
try { GatePortChangePolicy.Handle(host); }
catch (Exception ex) { observed = ex; }
Check(ReferenceEquals(whitespaceFailure, observed), "parser exception propagates for the unmodified input");
Check(host.Events.SequenceEqual(new[] { "read", "parse: 8000 " }),
    "the exact text reaches StrToInt; the handler does not call Trim");
Check(host.Value == -1, "failed conversion leaves previous global value untouched");

host = new RecordingHost("2147483648") { ParseFailure = new OverflowException("integer overflow") };
var rangeFailure = host.ParseFailure;
observed = null;
try { GatePortChangePolicy.Handle(host); }
catch (Exception ex) { observed = ex; }
Check(ReferenceEquals(rangeFailure, observed), "parser exception propagates unchanged");
Check(host.Events.SequenceEqual(new[] { "read", "parse:2147483648" }),
    "parser exception prevents global assignment");

host = new RecordingHost(null);
observed = null;
try { GatePortChangePolicy.Handle(host); }
catch (FormatException ex) { observed = ex; }
Check(observed is FormatException, "nil/empty text follows Delphi StrToInt failure path");
Check(host.Events.SequenceEqual(new[] { "read", "parse:" }), "empty conversion failure prevents global assignment");
Check(host.Value == -1, "nil text does not mutate the global port");

host = new RecordingHost("-1");
GatePortChangePolicy.Handle(host);
Check(host.Value == -1 && host.Events.SequenceEqual(new[] { "read", "parse:-1", "write:-1" }),
    "the handler itself imposes no port range restriction");

host = new RecordingHost("42") { WriteFailure = new ApplicationException("global setter") };
var writeFailure = host.WriteFailure;
observed = null;
try { GatePortChangePolicy.Handle(host); }
catch (Exception ex) { observed = ex; }
Check(ReferenceEquals(writeFailure, observed), "global setter exception propagates unchanged");
Check(host.Events.SequenceEqual(new[] { "read", "parse:42", "write:42" }),
    "setter is invoked after conversion and its exception is not swallowed");

Console.WriteLine("Wave7 077 gate port change checks passed.");

sealed class RecordingHost(string? text) : IGatePortChangeHost
{
    private int _value = -1;
    public List<string> Events { get; } = [];
    public Exception? ParseFailure { get; set; }
    public Exception? WriteFailure { get; set; }
    public int Value => _value;
    public string? GatePortText { get { Events.Add("read"); return text; } }
    public int StrToInt(string value)
    {
        Events.Add("parse:" + value);
        if (ParseFailure is not null) throw ParseFailure;
        return int.Parse(value, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture);
    }
    public void SetGatePort(int value)
    {
        Events.Add("write:" + value);
        if (WriteFailure is not null) throw WriteFailure;
        _value = value;
    }
}
