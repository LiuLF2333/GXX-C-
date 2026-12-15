namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Delphi TStrings view used by mniIpSectionDelClick.</summary>
public interface IIpSectionStrings
{
    int ItemIndex { get; }
    int Count { get; }
    object? GetObject(int index);
    void Delete(int index);
}

/// <summary>Host view of the pointer list protected by g_SafeList.</summary>
public interface IIpSectionRangeList
{
    int Count { get; }
    object? Get(int index);
    void Delete(int index);
    void Lock();
    void Unlock();
}

public interface IIpSectionDeleteHost
{
    IIpSectionStrings Strings { get; }
    IIpSectionRangeList SafeRanges { get; }
    void FreeRangeRecord(object? record);
    void SaveIpSectionList();
}

/// <summary>
/// Behavior of TFrmSafeFilter.mniIpSectionDelClick.  The source deliberately rereads
/// ItemIndex for each condition/use, removes the UI row before locking, scans the
/// protected table backwards by object identity, frees only the first matching pointer,
/// and saves the UI list even when the selection is invalid.
/// </summary>
public static class IpSectionDeletePolicy
{
    public static void DeleteSelected(IIpSectionDeleteHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        IIpSectionStrings strings = host.Strings;
        IIpSectionRangeList ranges = host.SafeRanges;

        if (strings.ItemIndex >= 0 && strings.ItemIndex < strings.Count)
        {
            object? record = strings.GetObject(strings.ItemIndex);
            strings.Delete(strings.ItemIndex);
            ranges.Lock();
            for (int i = ranges.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(ranges.Get(i), record))
                {
                    ranges.Delete(i);
                    host.FreeRangeRecord(record);
                    break;
                }
            }
            ranges.Unlock();
        }

        host.SaveIpSectionList();
    }
}
