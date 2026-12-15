using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new RecordingHost();
Wave7_052_IpSectionSortClick.Execute(new object(), host);
Check(host.Writes.SequenceEqual([true]), "IP-section list Sorted setter is called once with True");

host = new RecordingHost { Failure = new InvalidOperationException("sorted setter failed") };
bool propagated = false;
try { Wave7_052_IpSectionSortClick.Execute(null, host); }
catch (InvalidOperationException ex) when (ReferenceEquals(ex, host.Failure)) { propagated = true; }
Check(propagated, "Sorted setter exception propagates unchanged");

bool nullRejected = false;
try { Wave7_052_IpSectionSortClick.Execute(null, null!); }
catch (ArgumentNullException) { nullRejected = true; }
Check(nullRejected, "missing host is rejected explicitly");
Console.WriteLine("IP-section sort click checks passed.");

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed class RecordingHost : IIpSectionSortClickHost
{
    public List<bool> Writes { get; } = [];
    public InvalidOperationException? Failure { get; init; }
    public bool IpSectionListSorted
    {
        set
        {
            Writes.Add(value);
            if (Failure is not null) throw Failure;
        }
    }
}
