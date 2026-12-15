using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var host = new RecordingHost(" \t192.168.1.2\r\n");
Wave7_076_GateAddressChangePolicy.OnTextChange(host);
Check(host.Events.SequenceEqual(new[] { "read", "write:192.168.1.2" }), "source reads control text before assigning trimmed global string");
Check(host.Value == "192.168.1.2", "ASCII Delphi whitespace is removed from both ends");

var empty = new RecordingHost(" \t\r\n");
Wave7_076_GateAddressChangePolicy.OnTextChange(empty);
Check(empty.Value == string.Empty, "all six Delphi whitespace characters trim to empty");

var unicode = new RecordingHost("\u00a0 1.2.3.4 \u00a0");
Wave7_076_GateAddressChangePolicy.OnTextChange(unicode);
Check(unicode.Value == "\u00a0 1.2.3.4 \u00a0", "non-ASCII Unicode whitespace is not silently removed by ANSI Delphi Trim");

var nullText = new RecordingHost(null);
Wave7_076_GateAddressChangePolicy.OnTextChange(nullText);
Check(nullText.Value == string.Empty, "nil Delphi AnsiString is represented as empty");

var getterFailure = new RecordingHost("x") { ReadFailure = new IOException("read") };
bool readPropagated = false;
try { Wave7_076_GateAddressChangePolicy.OnTextChange(getterFailure); }
catch (IOException ex) when (ex.Message == "read") { readPropagated = true; }
Check(readPropagated && getterFailure.Events.SequenceEqual(new[] { "read" }), "read exception propagates before global assignment");

var setterFailure = new RecordingHost(" x ") { WriteFailure = new IOException("write") };
bool writePropagated = false;
try { Wave7_076_GateAddressChangePolicy.OnTextChange(setterFailure); }
catch (IOException ex) when (ex.Message == "write") { writePropagated = true; }
Check(writePropagated && setterFailure.Events.SequenceEqual(new[] { "read", "write:x" }), "assignment exception propagates after trim");

Console.WriteLine("Wave7/076 gate address change checks passed.");

sealed class RecordingHost(string? text) : IUpdateGateAddressEditHost
{
    public List<string> Events { get; } = [];
    public string Value { get; private set; } = "initial";
    public Exception? ReadFailure { get; init; }
    public Exception? WriteFailure { get; init; }
    public string? ReadGateAddressText()
    {
        Events.Add("read");
        if (ReadFailure is not null) throw ReadFailure;
        return text;
    }
    public void WriteGlobalGateAddress(string value)
    {
        Events.Add("write:" + value);
        if (WriteFailure is not null) throw WriteFailure;
        Value = value;
    }
}
