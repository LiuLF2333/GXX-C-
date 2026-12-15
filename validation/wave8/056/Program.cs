using GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
}

var trace = new List<string>();
GeneralConfigHandlersPolicy.FormCreate(value => trace.Add($"shown:{value}"));
Equal("shown:False", trace.Single(), "FormCreate sets the reentrancy guard false");

trace.Clear();
GeneralConfigHandlersPolicy.SaveClick(value => trace.Add($"save:{value}"), () => trace.Add("close"));
Check(trace.SequenceEqual(["save:0", "close"]), "SaveClick saves profile zero before closing");
trace.Clear();
var saveFailure = new ApplicationException("save failed");
try
{
    GeneralConfigHandlersPolicy.SaveClick(_ => throw saveFailure, () => trace.Add("close"));
    throw new InvalidOperationException("save exception was swallowed");
}
catch (ApplicationException exception) when (ReferenceEquals(exception, saveFailure))
{
    Check(trace.Count == 0, "Close is skipped when SaveConfig throws");
}

int titleReads = 0;
GeneralConfigHandlersPolicy.TitleChanged(false, () => { titleReads++; return "hidden"; }, _ => throw new InvalidOperationException());
Equal(0, titleReads, "hidden title handler exits before reading the edit");
GeneralConfigHandlersPolicy.TitleChanged(true, () => { titleReads++; return "login"; }, value => trace.Add($"title:{value}"));
Equal(1, titleReads, "visible title is read once");
Equal("title:login", trace.Single(), "visible title is copied verbatim");

trace.Clear();
int[] senderValues = [4, 3, 2];
int senderReads = 0;
GeneralConfigHandlersPolicy.GateCountChanged(
    true,
    () => { trace.Add("sender"); return senderValues[senderReads++]; },
    value => trace.Add($"count:{value}"),
    () => { trace.Add("index"); return 5; },
    value => trace.Add($"set-index:{value}"));
Check(trace.SequenceEqual(["sender", "count:4", "index", "sender", "sender", "set-index:2"]),
    "gate count reads Sender.Value three times and clamps the current index after storing count");
Equal(3, senderReads, "Sender.Value is not cached across the source expressions");
trace.Clear();
GeneralConfigHandlersPolicy.GateCountChanged(false, () => throw new InvalidOperationException(), _ => throw new InvalidOperationException(),
    () => throw new InvalidOperationException(), _ => throw new InvalidOperationException());
Check(trace.Count == 0, "hidden gate count handler has no effects");

var gates = new Dictionary<int, GeneralGateEndpoint>
{
    [1] = new("10.0.0.1", 5101, 7101),
    [2] = new("10.0.0.2", 5102, 7102),
    [3] = new("10.0.0.3", 5103, 7103)
};
trace.Clear();
int[] indexReads = [5, 3];
int indexReadAt = 0;
int[] countReads = [4, 4];
int countReadAt = 0;
GeneralConfigHandlersPolicy.GateIndexChanged(
    true,
    value => trace.Add($"shown:{value}"),
    () => { trace.Add("read-index"); return indexReads[indexReadAt++]; },
    () => { trace.Add("read-count"); return countReads[countReadAt++]; },
    value => trace.Add($"write-index:{value}"),
    index => { trace.Add($"read-gate:{index}"); return gates[index]; },
    value => trace.Add($"address:{value}"),
    value => trace.Add($"server-port:{value}"),
    value => trace.Add($"gate-port:{value}"),
    gateArrayLength: 3);
Check(trace.SequenceEqual([
    "shown:False", "read-index", "read-count", "read-count", "write-index:4", "read-index", "read-gate:3",
    "address:10.0.0.3", "server-port:5103", "gate-port:7103", "shown:True"
]), "gate index handler clamps, populates controls in order, and restores guard");

trace.Clear();
var populateFailure = new ApplicationException("control setter failed");
try
{
    GeneralConfigHandlersPolicy.GateIndexChanged(true, value => trace.Add($"shown:{value}"), () => 1, () => 1,
        _ => { }, _ => gates[1], _ => throw populateFailure, _ => { }, _ => { }, 3);
    throw new InvalidOperationException("control failure was swallowed");
}
catch (ApplicationException exception) when (ReferenceEquals(exception, populateFailure))
{
    Check(trace.SequenceEqual(["shown:False", "shown:True"]), "finally restores the guard while propagating control errors");
}

trace.Clear();
GeneralConfigHandlersPolicy.GateIndexChanged(false, _ => throw new InvalidOperationException(),
    () => throw new InvalidOperationException(), () => throw new InvalidOperationException(), _ => throw new InvalidOperationException(),
    _ => throw new InvalidOperationException(), _ => throw new InvalidOperationException(), _ => throw new InvalidOperationException(),
    _ => throw new InvalidOperationException(), 3);
Check(trace.Count == 0, "hidden gate index handler exits before side effects");

trace.Clear();
int exchangeValue = 0;
GeneralConfigHandlersPolicy.TrackBarLogLevelChanged(
    () => { trace.Add("position"); return 6; },
    value => { trace.Add($"exchange:{value}"); exchangeValue = value; },
    () => { trace.Add("read-level"); return exchangeValue; },
    value => trace.Add($"caption:{value}"));
Check(trace.SequenceEqual(["position", "exchange:6", "read-level", "caption:显示日志等级: 6"]),
    "track bar exchanges first and formats the subsequent shared-level read");

Console.WriteLine("Wave8/056 GeneralConfig handler checks passed.");
