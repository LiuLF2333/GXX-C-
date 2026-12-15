// C# port of GameOfGeeM2/DBServer/uRunGateList.pas.
// This Delphi unit is a pointer-owning list only: it does not read INI files or call
// the database. DBShare loads/saves the INI sections, and RouteEdit binds the mutable
// records to a VCL VirtualTree. The managed list keeps the source data/sort views and
// exposes a narrow adapter for those host responsibilities.
using System;
using System.Collections.Generic;
using System.Text;

namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>
/// DBShare.cs supplies the managed representation of Delphi's record. IP is limited to the source's
/// ShortString[15] byte capacity using the configured legacy ANSI encoding.
/// </summary>
public static class RunGateInfoShortString
{
    public static string TruncateIp(string? value, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        string candidate = value ?? string.Empty;
        // Delphi string[15] stores no more than 15 encoded bytes. Truncate at a
        // complete character boundary so a multibyte ANSI character is not split.
        var builder = new StringBuilder();
        int byteCount = 0;
        foreach (Rune rune in candidate.EnumerateRunes())
        {
            string scalar = rune.ToString();
            int scalarBytes = encoding.GetByteCount(scalar);
            if (byteCount + scalarBytes > 15) break;
            builder.Append(scalar);
            byteCount += scalarBytes;
        }
        return builder.ToString();
    }
}

/// <summary>
/// Adapter-backed implementation of TRunGateList. The default clock is Environment.TickCount
/// interpreted as unsigned 32-bit milliseconds, matching Win32 GetTickCount wraparound.
/// </summary>
public sealed class TRunGateList : IDisposable
{
    private readonly List<RunGateInfo> _items;
    private readonly List<RunGateInfo> _sortItems = new();
    private readonly Func<uint> _tickCount;
    private readonly Encoding _legacyEncoding;
    private bool _disposed;

    public TRunGateList(Func<uint>? tickCount = null, Encoding? legacyEncoding = null,
        List<RunGateInfo>? backingList = null)
    {
        _tickCount = tickCount ?? (() => unchecked((uint)Environment.TickCount));
        _legacyEncoding = legacyEncoding ?? Encoding.Latin1;
        // Optional shared storage lets the migrated DBShare/RouteEdit wrappers reuse
        // RouteInfo.RunGate2List while preserving TRunGateList's sorted pointer view.
        _items = backingList ?? new List<RunGateInfo>();
    }

    public int Count => _items.Count;

    /// <summary>Returns null for an out-of-range index, matching Delphi GetItems.</summary>
    public RunGateInfo? Items(int index) => index >= 0 && index < _items.Count ? _items[index] : null;

    /// <summary>Returns null for an out-of-range sorted index, matching Delphi GetSortItems.</summary>
    public RunGateInfo? SortItems(int index) => index >= 0 && index < _sortItems.Count ? _sortItems[index] : null;

    /// <summary>
    /// Adds a mutable gate row to the original list and returns the same row object.
    /// IP receives Delphi ShortString[15] byte-cap behavior. IsConnect defaults false,
    /// as the Delphi record's zeroed Boolean allocation does.
    /// </summary>
    public RunGateInfo Add(bool enabled, string ip, ushort port, ushort dbPort, int level)
    {
        ThrowIfDisposed();
        var info = new RunGateInfo
        {
            Enabled = enabled,
            Port = port,
            DBPort = dbPort,
            Level = level,
            LastResponseTick = _tickCount(),
            IsConnect = false
        };
        info.IP = RunGateInfoShortString.TruncateIp(ip, _legacyEncoding);
        _items.Add(info);
        return info;
    }

    /// <summary>
    /// Deletes every row and clears the sorted view. Existing references returned by
    /// Items/Add remain ordinary managed objects but are detached from this list.
    /// </summary>
    public void Clear()
    {
        ThrowIfDisposed();
        _items.Clear();
        _sortItems.Clear();
    }

    /// <summary>
    /// Makes a pointer-sharing snapshot and sorts it by descending Level, matching the
    /// Delphi quicksort (including its unstable ordering for equal levels). For zero or
    /// one row, the original method leaves the prior sort view untouched.
    /// </summary>
    public void DoSort()
    {
        ThrowIfDisposed();
        if (_items.Count <= 1) return;
        _sortItems.Clear();
        _sortItems.AddRange(_items);
        QuickSort(0, _sortItems.Count - 1);
    }

    /// <summary>Replace the sort view with the source list without applying level order.</summary>
    public void ResetSortView()
    {
        ThrowIfDisposed();
        _sortItems.Clear();
        _sortItems.AddRange(_items);
    }

    public IReadOnlyList<RunGateInfo> SnapshotItems() => _items.ToArray();
    public IReadOnlyList<RunGateInfo> SnapshotSortedItems() => _sortItems.ToArray();

    private void QuickSort(int left, int right)
    {
        // Keep the Delphi partition and recursive/tail-recursive structure so equal-level
        // rows are reordered the same way as TList.Exchange in the original implementation.
        int l = left, r = right;
        while (true)
        {
            int i = l, j = r;
            int pivot = _sortItems[l + ((r - l) / 2)].Level;
            do
            {
                while (_sortItems[i].Level > pivot) i++;
                while (_sortItems[j].Level < pivot) j--;
                if (i <= j)
                {
                    (_sortItems[i], _sortItems[j]) = (_sortItems[j], _sortItems[i]);
                    i++;
                    j--;
                }
            } while (i <= j);

            if (l < j) QuickSort(l, j);
            l = i;
            if (i >= r) break;
        }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    public void Dispose()
    {
        if (_disposed) return;
        _items.Clear();
        _sortItems.Clear();
        _disposed = true;
    }
}

/// <summary>
/// Adapter used by DBShare/RouteEdit ports to preserve the INI list contract. A host
/// passes its existing INI reader/writer; this type deliberately does not own DB state.
/// </summary>
public interface IRunGateListIni
{
    void EraseSection(string section);
    void WriteString(string section, string key, string value);
    IEnumerable<KeyValuePair<string, string>> ReadSectionValues(string section);
}

public static class RunGateListIniAdapter
{
    public static void Save(TRunGateList list, IRunGateListIni ini, int routeIndex)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(ini);
        string section = "list" + routeIndex;
        ini.EraseSection(section);
        for (int i = 0; i < list.Count; i++)
        {
            RunGateInfo? gate = list.Items(i);
            if (gate is null) continue;
            ini.WriteString(section, i.ToString(System.Globalization.CultureInfo.InvariantCulture),
                $"{(gate.Enabled ? 1 : 0)}\t{gate.IP}\t{gate.Port}\t{gate.Level}\t{gate.DBPort}");
        }
    }

    public static void Load(TRunGateList list, IRunGateListIni ini, int routeIndex,
        Func<string, bool> isIpAddress)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(ini);
        ArgumentNullException.ThrowIfNull(isIpAddress);
        list.Clear();
        foreach (KeyValuePair<string, string> entry in ini.ReadSectionValues("list" + routeIndex))
        {
            string value = entry.Value;
            if (value.Length == 0 || value[0] == ';') continue;
            string[] parts = SplitLegacyTokens(value);
            if (parts.Length < 5 || !isIpAddress(parts[1]) ||
                !ushort.TryParse(parts[2], System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out ushort port) || port == 0)
                continue;

            _ = int.TryParse(parts[0], out int enabled);
            _ = ushort.TryParse(parts[4], out ushort dbPort);
            _ = int.TryParse(parts[3], out int level);
            list.Add(enabled > 0, parts[1], port, dbPort, level);
        }
        list.DoSort();
    }

    private static string[] SplitLegacyTokens(string value)
    {
        // GetValidStr3 uses space and TAB as separators and skips leading/repeated
        // separators. This mirrors its non-empty-token behavior for the persisted row.
        return value.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
    }
}
