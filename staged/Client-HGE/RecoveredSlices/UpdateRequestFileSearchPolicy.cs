namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>The identity fields used by TUpdateEngine.FindRequestFile.</summary>
public readonly record struct UpdateRequestFileKey(int DataType, string FileName);

/// <summary>A caller-owned Delphi TSafeList-like list, with each operation explicit for ordering checks.</summary>
public interface IUpdateRequestFileList
{
    void Lock();
    void Unlock();
    int Count { get; }
    UpdateRequestFileKey GetAt(int index);
}

/// <summary>The three request lists consulted for each update thread.</summary>
public interface IUpdateRequestFileThread
{
    IUpdateRequestFileList Requested { get; }
    IUpdateRequestFileList TimedOut { get; }
}

/// <summary>Engine state needed by the source-backed request search.</summary>
public interface IUpdateRequestFileSearchHost
{
    IUpdateRequestFileList MapRequests { get; }
    int UpdateThreadCount { get; }
    IUpdateRequestFileThread GetUpdateThread(int index);
    bool SameText(string left, string right);
}

/// <summary>
/// Ports TUpdateEngine.FindRequestFile from UpdateEngine.pas. Map requests are
/// checked first only for udtFileMap; then each thread's requested list precedes
/// its timeout list. Every list remains locked across the scan and is unlocked
/// even when a match returns immediately or an adapter operation throws.
/// </summary>
public static class UpdateRequestFileSearchPolicy
{
    public static bool Find(
        string fileName,
        int dataType,
        int fileMapDataType,
        IUpdateRequestFileSearchHost host)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(host);

        if (dataType == fileMapDataType)
        {
            IUpdateRequestFileList mapRequests = host.MapRequests;
            mapRequests.Lock();
            try
            {
                for (int i = 0; i < mapRequests.Count; i++)
                {
                    UpdateRequestFileKey request = mapRequests.GetAt(i);
                    if (request.DataType == dataType && host.SameText(request.FileName, fileName))
                        return true;
                }
            }
            finally
            {
                mapRequests.Unlock();
            }
        }

        for (int i = 0; i < host.UpdateThreadCount; i++)
        {
            IUpdateRequestFileThread thread = host.GetUpdateThread(i);
            IUpdateRequestFileList requested = thread.Requested;
            requested.Lock();
            try
            {
                for (int ii = 0; ii < requested.Count; ii++)
                {
                    UpdateRequestFileKey request = requested.GetAt(ii);
                    if (request.DataType == dataType && host.SameText(request.FileName, fileName))
                        return true;
                }
            }
            finally
            {
                requested.Unlock();
            }

            IUpdateRequestFileList timedOut = thread.TimedOut;
            timedOut.Lock();
            try
            {
                for (int ii = 0; ii < timedOut.Count; ii++)
                {
                    UpdateRequestFileKey request = timedOut.GetAt(ii);
                    if (request.DataType == dataType && host.SameText(request.FileName, fileName))
                        return true;
                }
            }
            finally
            {
                timedOut.Unlock();
            }
        }

        return false;
    }
}
