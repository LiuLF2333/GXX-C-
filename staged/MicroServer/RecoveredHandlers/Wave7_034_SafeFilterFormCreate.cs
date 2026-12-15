namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Pointer-like integer stored in one of the legacy address-list TLists.</summary>
public interface ISafeFilterIntegerCell
{
    int Value { get; }
}

public interface ISafeFilterAddressList
{
    void Lock();
    int Count { get; }
    ISafeFilterIntegerCell Get(int index);
    void Unlock();
}

public interface ISafeFilterStringList
{
    void Clear();
    void Add(string value);
    void AddObject(string value, object item);
}

public interface ISafeFilterContextList
{
    int Count { get; }
    object Get(int index);
}

public interface ISafeFilterRangeRecord
{
    int StartAddress { get; }
    int EndAddress { get; }
}

public interface ISafeFilterRangeList
{
    void Lock();
    int Count { get; }
    ISafeFilterRangeRecord Get(int index);
    void Unlock();
}

public enum SafeFilterRadio { Disconnect, AddTemporary, AddBlocked }

/// <summary>Values read from the Delphi g_SafeConfig packed record.</summary>
public readonly record struct SafeFilterConfig(
    int MaxContext,
    int CountLimitTime01,
    int CountLimit01,
    int CountLimitTime02,
    int CountLimit02,
    byte AddMode,
    byte CheckClient,
    int ClientFailMode);

/// <summary>
/// Required VCL/global operations used by TFrmSafeFilter.FormCreate. The methods
/// deliberately expose individual reads and writes so order and partial state on
/// exceptions remain observable.
/// </summary>
public interface ISafeFilterFormCreateHost
{
    ISafeFilterStringList ActiveItems { get; }
    ISafeFilterStringList TemporaryItems { get; }
    ISafeFilterStringList BlockedItems { get; }
    ISafeFilterStringList IpSectionItems { get; }
    ISafeFilterAddressList AddressList1 { get; }
    ISafeFilterAddressList AddressList2 { get; }
    ISafeFilterRangeList SafeRanges { get; }

    ISafeFilterContextList CreateOnlineContextSnapshot();
    object GetOnlineContext(ISafeFilterContextList snapshot, int index);
    string? GetOnlineContextDisplayName(object context);
    void FreeOnlineContextSnapshot(ISafeFilterContextList snapshot);

    string FormatIpAddress(int address);
    void AddIpSectionItem(string displayText, object rangeRecord);
    SafeFilterConfig ReadSafeConfig();
    void SetSpinValue(string control, int value);
    void SetRadioChecked(SafeFilterRadio radio, bool value);
    void SetCheckClient(bool value);
    void SetClientFailMode(int index);
}

/// <summary>
/// Behavioral port of TFrmSafeFilter.FormCreate. It does not substitute for VCL;
/// the host must implement the real controls, global lists, lock primitives and
/// IP formatter. No finally blocks are added where the Delphi handler has none.
/// </summary>
public static class SafeFilterFormCreatePolicy
{
    public static void Run(ISafeFilterFormCreateHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.ActiveItems.Clear();
        host.TemporaryItems.Clear();
        host.BlockedItems.Clear();
        host.IpSectionItems.Clear();

        PopulateAddressList(host.AddressList1, host.TemporaryItems, host);
        PopulateAddressList(host.AddressList2, host.BlockedItems, host);

        ISafeFilterContextList online = host.CreateOnlineContextSnapshot();
        int onlineLast = online.Count - 1;
        for (int index = onlineLast; index >= 0; index--)
        {
            object firstRead = host.GetOnlineContext(online, index);
            string? displayName = host.GetOnlineContextDisplayName(firstRead);
            if (!string.IsNullOrEmpty(displayName))
            {
                object item = host.GetOnlineContext(online, index);
                host.ActiveItems.AddObject(displayName, item);
            }
        }
        host.FreeOnlineContextSnapshot(online);

        ISafeFilterRangeList ranges = host.SafeRanges;
        ranges.Lock();
        int rangeCount = ranges.Count;
        for (int index = 0; index < rangeCount; index++)
        {
            ISafeFilterRangeRecord range = ranges.Get(index);
            string start = host.FormatIpAddress(range.StartAddress);
            string end = host.FormatIpAddress(range.EndAddress);
            host.AddIpSectionItem(string.Concat(start, " - ", end), range);
        }
        ranges.Unlock();

        SafeFilterConfig config = host.ReadSafeConfig();
        host.SetSpinValue("seIPMaxContext", config.MaxContext);
        host.SetSpinValue("seIPCountLimitTime01", config.CountLimitTime01);
        host.SetSpinValue("seIPCountLimit01", config.CountLimit01);
        host.SetSpinValue("seIPCountLimitTime02", config.CountLimitTime02);
        host.SetSpinValue("seIPCountLimit02", config.CountLimit02);

        switch (config.AddMode)
        {
            case 0: host.SetRadioChecked(SafeFilterRadio.Disconnect, true); break;
            case 1: host.SetRadioChecked(SafeFilterRadio.AddTemporary, true); break;
            case 2: host.SetRadioChecked(SafeFilterRadio.AddBlocked, true); break;
        }

        host.SetCheckClient(config.CheckClient != 0);
        host.SetClientFailMode(config.ClientFailMode);
    }

    private static void PopulateAddressList(
        ISafeFilterAddressList source,
        ISafeFilterStringList destination,
        ISafeFilterFormCreateHost host)
    {
        source.Lock();
        int count = source.Count;
        for (int index = 0; index < count; index++)
        {
            ISafeFilterIntegerCell cell = source.Get(index);
            int address = cell.Value;
            destination.Add(host.FormatIpAddress(address));
        }
        source.Unlock();
    }
}
