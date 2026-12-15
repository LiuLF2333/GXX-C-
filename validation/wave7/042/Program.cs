using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new RecordingHost();
ActiveListSortClickPolicy.Apply(new object(), host);
Check(host.Writes.SequenceEqual([true]), "handler sets Active.Sorted true exactly once");

host = new RecordingHost { InitialValue = true };
ActiveListSortClickPolicy.Apply(null, host);
Check(host.Writes.SequenceEqual([true]), "already sorted still receives the True setter");

var error = new InvalidOperationException("Sorted setter failed");
host = new RecordingHost { SetterException = error };
Exception? observed = null;
try { ActiveListSortClickPolicy.Apply(null, host); }
catch (Exception ex) { observed = ex; }
Check(ReferenceEquals(error, observed), "setter exception propagates unchanged");
Check(host.Writes.SequenceEqual([true]), "no extra host operations precede or follow the setter");

Console.WriteLine("TFrmSafeFilter.mniActiveSortClick checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RecordingHost : IActiveListSortHost
{
    public bool InitialValue { get; init; }
    public Exception? SetterException { get; init; }
    public List<bool> Writes { get; } = [];
    public bool ActiveListSorted
    {
        set
        {
            Writes.Add(value);
            if (SetterException is not null) throw SetterException;
        }
    }
}
