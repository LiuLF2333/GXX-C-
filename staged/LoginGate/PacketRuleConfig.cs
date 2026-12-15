using System.Buffers.Binary;
using System.Net;
using System.Text;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>Configuration enum from LoginGate/Protocol.pas (Delphi enum ordinals are 0, 1, 2).</summary>
public enum BlockIpMethod
{
    Disconnect = 0,
    TemporaryBlock = 1,
    PermanentBlock = 2
}

/// <summary>The packed Delphi TIPArea is exactly two little-endian DWORD values (8 bytes).</summary>
public readonly record struct IpArea(uint Low, uint High)
{
    public const int PackedSize = 8;

    public void WriteTo(Span<byte> destination)
    {
        if (destination.Length < PackedSize) throw new ArgumentException("Destination is too small.", nameof(destination));
        BinaryPrimitives.WriteUInt32LittleEndian(destination, Low);
        BinaryPrimitives.WriteUInt32LittleEndian(destination[4..], High);
    }

    public static IpArea ReadFrom(ReadOnlySpan<byte> source)
    {
        if (source.Length < PackedSize) throw new ArgumentException("Source is too small.", nameof(source));
        return new IpArea(BinaryPrimitives.ReadUInt32LittleEndian(source), BinaryPrimitives.ReadUInt32LittleEndian(source[4..]));
    }

    public bool Contains(uint networkOrderedAddress) => networkOrderedAddress >= Low && networkOrderedAddress <= High;
}

/// <summary>A string/object pair mirroring Delphi TStringList.Items + Objects.</summary>
public sealed record PacketRuleListItem(string Text, object? Value = null);

/// <summary>Live user/session facts read by the Active list and kick actions.</summary>
public sealed record PacketRuleSession(
    string IpText,
    int IpAddress,
    bool HasGameServer,
    bool GameServerActive,
    bool KickFlag,
    int HandleLogin,
    object? UserSocket,
    object? SessionToken = null)
{
    // Keep the positional constructor and deconstructor compatible while allowing the
    // kick action to update the same session object held by the Active list.
    public bool KickFlag { get; set; } = KickFlag;
}

/// <summary>
/// Adapter for LoginGate globals (g_pConfig, g_UserList, IPAddrFilter lists, Misc.CloseIPConnect,
/// SHSocket.FreeSocket and Main's save routines). Integer config fields are updated atomically to
/// preserve the InterlockedExchange behavior of the Delphi event handlers.
/// </summary>
public interface IPacketRuleConfigHost
{
    bool ServiceStarted { get; }
    int UserArrayCount { get; }
    PacketRuleSession? GetUser(int index);
    int MaxConnectOfIp { get; }
    int ClientTimeoutMilliseconds { get; }
    int NormalPacketSize { get; }
    int MaxClientPacketCount { get; }
    int NewIdLimitLevel { get; }
    bool CheckNewIdOfIp { get; }
    bool CheckNullSession { get; }
    bool KickOverPacketSize { get; }
    bool DefenceCcPacket { get; }
    BlockIpMethod BlockMethod { get; }
    void ExchangeMaxConnectOfIp(int value);
    void ExchangeClientTimeoutMilliseconds(int value);
    void ExchangeNormalPacketSize(int value);
    void ExchangeMaxClientPacketCount(int value);
    void ExchangeNewIdLimitLevel(int value);
    void ExchangeCheckNewIdOfIp(bool value);
    void ExchangeCheckNullSession(bool value);
    void ExchangeKickOverPacketSize(bool value);
    void ExchangeDefenceCcPacket(bool value);
    void SetBlockMethod(BlockIpMethod value);
    void CloseIpConnections(int ipAddress);
    void SendOutOfConnection(PacketRuleSession session);
    void FreeUserSocket(PacketRuleSession session);
    bool Confirm(string prompt);
    void SaveConfig(int type);
    void SavePermanentIpList(IReadOnlyList<PacketRuleListItem> items);
    void SaveIpAreaList(IReadOnlyList<(string Text, IpArea Area)> items);
    void ReplaceTemporaryIpList(IReadOnlyList<PacketRuleListItem> items);
    void ReplacePermanentIpList(IReadOnlyList<PacketRuleListItem> items);
    void ReplaceIpAreaList(IReadOnlyList<(string Text, IpArea Area)> items);
}

/// <summary>
/// Managed port of the packet-rule form's state and event behavior. A host supplies the VCL,
/// session, INI and file-list glue. List ordering and boxed 32-bit IP object values follow Delphi.
/// </summary>
public sealed class PacketRuleConfig
{
    public const int InAddressNone = -1;
    private readonly IPacketRuleConfigHost _host;
    private readonly List<PacketRuleListItem> _active = new();
    private readonly List<PacketRuleListItem> _temporary = new();
    private readonly List<PacketRuleListItem> _permanent = new();
    private readonly List<PacketRuleListItem> _ipAreas = new();
    private readonly List<(string Text, IpArea Area)> _globalIpAreas = new();

    public PacketRuleConfig(IPacketRuleConfigHost host) => _host = host ?? throw new ArgumentNullException(nameof(host));

    public IReadOnlyList<PacketRuleListItem> ActiveList => _active;
    public IReadOnlyList<PacketRuleListItem> TemporaryList => _temporary;
    public IReadOnlyList<PacketRuleListItem> PermanentList => _permanent;
    public IReadOnlyList<PacketRuleListItem> IpAreaList => _ipAreas;
    public bool ShowOpen { get; private set; }
    public bool SaveEnabled { get; private set; }
    public int SelectedActiveIndex { get; set; } = -1;
    public int SelectedTemporaryIndex { get; set; } = -1;
    public int SelectedPermanentIndex { get; set; } = -1;
    public int SelectedIpAreaIndex { get; set; } = -1;

    /// <summary>Copies global config/list state into the form, matching AppMain.FormShow ordering.</summary>
    public void Open(
        IEnumerable<PacketRuleListItem> temporary,
        IEnumerable<PacketRuleListItem> permanent,
        IEnumerable<(string Text, IpArea Area)> areas)
    {
        ShowOpen = false;
        SaveEnabled = false;
        _active.Clear();
        _temporary.Clear();
        _permanent.Clear();
        _ipAreas.Clear();
        _globalIpAreas.Clear();
        _temporary.AddRange(temporary);
        _permanent.AddRange(permanent);
        foreach (var entry in areas)
        {
            _ipAreas.Add(new PacketRuleListItem(entry.Text, entry.Area));
            _globalIpAreas.Add(entry);
        }
        SelectedActiveIndex = SelectedTemporaryIndex = SelectedPermanentIndex = SelectedIpAreaIndex = -1;
        SyncTemporary();
        SyncPermanent();
        SyncIpAreas();
        ShowOpen = true;
    }

    public void Close() => ShowOpen = false;

    public void Save()
    {
        SaveEnabled = false;
        _host.SaveConfig(1);
        _host.SavePermanentIpList(_permanent.ToArray());
        _host.SaveIpAreaList(_globalIpAreas.ToArray());
        SyncTemporary();
        SyncPermanent();
        SyncIpAreas();
    }

    /// <summary>Tag mapping from cbAllowGetBackChrClick: 24, 120, 121, 122.</summary>
    public void SetSwitch(int tag, bool value)
    {
        switch (tag)
        {
            case 24: _host.ExchangeCheckNewIdOfIp(value); break;
            case 120: _host.ExchangeCheckNullSession(value); break;
            case 121: _host.ExchangeKickOverPacketSize(value); break;
            case 122: _host.ExchangeDefenceCcPacket(value); break;
            default: return;
        }
        SaveEnabled = true;
    }

    /// <summary>Tag mapping from etMaxConnectOfIPChange; timeout input is seconds.</summary>
    public void SetInteger(int tag, int value)
    {
        if (!ShowOpen) return;
        switch (tag)
        {
            case 20: _host.ExchangeMaxConnectOfIp(value); break;
            case 21: _host.ExchangeClientTimeoutMilliseconds(unchecked(value * 1000)); break;
            case 22: _host.ExchangeNormalPacketSize(value); break;
            case 24: _host.ExchangeMaxClientPacketCount(value); break;
            default: return;
        }
        SaveEnabled = true;
    }

    public void SetNewIdLimitLevel(int value)
    {
        _host.ExchangeNewIdLimitLevel(value);
        SaveEnabled = true;
    }

    public void SetBlockMethod(BlockIpMethod method)
    {
        if (!Enum.IsDefined(method)) throw new ArgumentOutOfRangeException(nameof(method));
        if (_host.BlockMethod == method) return;
        _host.SetBlockMethod(method);
        SaveEnabled = true;
    }

    public bool RefreshActiveList()
    {
        if (!_host.ServiceStarted) return false;
        _active.Clear();
        for (int i = 0; i < _host.UserArrayCount; i++)
        {
            PacketRuleSession? session = _host.GetUser(i);
            if (session is null || !session.HasGameServer || !session.GameServerActive || session.KickFlag) continue;
            _active.Add(new PacketRuleListItem(session.IpText.Trim(), session));
        }
        SelectedActiveIndex = -1;
        return true;
    }

    public void ReloadTemporaryList(IEnumerable<PacketRuleListItem> globalList)
    {
        _temporary.Clear();
        _temporary.AddRange(globalList);
        SelectedTemporaryIndex = -1;
    }

    public void ReloadPermanentList(IEnumerable<PacketRuleListItem> globalList)
    {
        _permanent.Clear();
        _permanent.AddRange(globalList);
        SelectedPermanentIndex = -1;
    }

    public void SortActive() => SortList(_active);
    public void SortTemporary() => SortList(_temporary);
    public void SortPermanent() => SortList(_permanent);

    /// <summary>Add a parsed IPv4 address to the temporary list; the UI's confirmation belongs to the host.</summary>
    public bool AddTemporaryIp(string address, bool confirmed = true)
    {
        if (!confirmed || !TryParseInetAddress(address, out int nativeIp)) return false;
        var entry = new PacketRuleListItem(address, nativeIp);
        _temporary.Add(entry);
        SyncTemporary();
        _host.CloseIpConnections(nativeIp);
        SaveEnabled = true;
        return true;
    }

    public bool AddPermanentIp(string address, bool confirmed = true)
    {
        if (!confirmed || !TryParseInetAddress(address, out int nativeIp)) return false;
        _permanent.Add(new PacketRuleListItem(address, nativeIp));
        SyncPermanent();
        _host.CloseIpConnections(nativeIp);
        SaveEnabled = true;
        return true;
    }

    public bool AddTemporaryFromActive(bool confirmed = true) => AddActiveToList(_temporary, temporary: true, confirmed);
    public bool AddPermanentFromActive(bool confirmed = true) => AddActiveToList(_permanent, temporary: false, confirmed);

    /// <summary>Promotes a selected temporary row to permanent while retaining the Delphi Objects value.</summary>
    public bool PromoteTemporary(int index)
    {
        if (!ValidIndex(_temporary, index)) return false;
        PacketRuleListItem row = _temporary[index];
        // The source removes the selected TStringList row and transfers its Objects value.
        _temporary.RemoveAt(index);
        _permanent.Add(row);
        SyncTemporary();
        SyncPermanent();
        SelectedTemporaryIndex = -1;
        SaveEnabled = true;
        return true;
    }

    public bool MovePermanentToTemporary(int index)
    {
        if (!ValidIndex(_permanent, index)) return false;
        PacketRuleListItem row = _permanent[index];
        _permanent.RemoveAt(index);
        _temporary.Add(row);
        SyncTemporary();
        SyncPermanent();
        SelectedPermanentIndex = -1;
        SaveEnabled = true;
        return true;
    }

    public int MoveAllPermanentToTemporary()
    {
        int count = _permanent.Count;
        foreach (PacketRuleListItem item in _permanent.ToArray())
            if (!ContainsText(_temporary, item.Text)) _temporary.Add(item);
        _permanent.Clear();
        SyncTemporary();
        SyncPermanent();
        SelectedPermanentIndex = -1;
        return count;
    }

    /// <summary>
    /// Mirrors TPOPMENU_ALLTOBLOCKLISTClick.  The Delphi handler copies every
    /// temporary row whose text is absent from the permanent TStringList (whose
    /// default CaseSensitive=false), then clears the temporary list.  It does
    /// not toggle the Save button; the source form only marks dirty from the
    /// explicit edit handlers.
    /// </summary>
    public int MoveAllTemporaryToPermanent()
    {
        int count = _temporary.Count;
        foreach (PacketRuleListItem item in _temporary.ToArray())
            if (!ContainsText(_permanent, item.Text)) _permanent.Add(item);
        _temporary.Clear();
        SyncTemporary();
        SyncPermanent();
        SelectedTemporaryIndex = -1;
        return count;
    }

    /// <summary>
    /// Mirrors APOPMENU_AllToTempBLOCKLISTClick: its duplicate scan accidentally checks the permanent list,
    /// so repeated temporary rows may be appended. The source quirk is retained for compatibility.
    /// </summary>
    public int MoveAllActiveToTemporary(bool confirmed = true)
    {
        if (!confirmed) return 0;
        int added = 0;
        foreach (PacketRuleListItem item in _active)
        {
            if (item.Value is not PacketRuleSession session || !session.HasGameServer || !session.GameServerActive) continue;
            bool alreadyPermanent = _permanent.Any(existing => ObjectIp(existing.Value) == session.IpAddress);
            if (!alreadyPermanent)
            {
                _temporary.Add(new PacketRuleListItem(FirstTokenOrWhole(item.Text), session.IpAddress));
                added++;
            }
            _host.CloseIpConnections(session.IpAddress);
        }
        RefreshActiveList();
        SyncTemporary();
        if (added > 0) SaveEnabled = true;
        return added;
    }

    public int MoveAllActiveToPermanent(bool confirmed = true)
    {
        if (!confirmed) return 0;
        int added = 0;
        foreach (PacketRuleListItem item in _active)
        {
            if (item.Value is not PacketRuleSession session || !session.HasGameServer || !session.GameServerActive) continue;
            if (!_permanent.Any(existing => ObjectIp(existing.Value) == session.IpAddress))
            {
                _permanent.Add(new PacketRuleListItem(FirstTokenOrWhole(item.Text), session.IpAddress));
                added++;
            }
            // Delphi closes each active connection even when its IP was already blocked.
            _host.CloseIpConnections(session.IpAddress);
        }
        RefreshActiveList();
        SyncPermanent();
        if (added > 0) SaveEnabled = true;
        return added;
    }

    public bool KickActive(int index, bool confirmed = true)
    {
        if (!confirmed || !ValidIndex(_active, index) || _active[index].Value is not PacketRuleSession session) return false;
        if (session.GameServerActive && !session.KickFlag)
        {
            if (session.HandleLogin >= 2)
            {
                _host.SendOutOfConnection(session);
                session.KickFlag = true;
            }
            else _host.FreeUserSocket(session);
        }
        RefreshActiveList();
        return true;
    }

    public bool DeleteTemporary(int index)
    {
        if (!ValidIndex(_temporary, index)) return false;
        _temporary.RemoveAt(index);
        SyncTemporary();
        SelectedTemporaryIndex = -1;
        SaveEnabled = true;
        return true;
    }

    public int DeleteAllTemporary()
    {
        int count = _temporary.Count;
        _temporary.Clear();
        SyncTemporary();
        SelectedTemporaryIndex = -1;
        if (count > 0) SaveEnabled = true;
        return count;
    }

    public bool DeletePermanent(int index)
    {
        if (!ValidIndex(_permanent, index)) return false;
        _permanent.RemoveAt(index);
        SyncPermanent();
        SelectedPermanentIndex = -1;
        SaveEnabled = true;
        return true;
    }

    public int DeleteAllPermanent()
    {
        int count = _permanent.Count;
        _permanent.Clear();
        SyncPermanent();
        SelectedPermanentIndex = -1;
        if (count > 0) SaveEnabled = true;
        return count;
    }

    public bool AddIpArea(string text, out string error)
    {
        if (!TryParseIpArea(text, out IpArea area, out error)) return false;
        if (_globalIpAreas.Any(entry => entry.Area == area))
        {
            error = "The IP range already exists.";
            return false;
        }
        var item = new PacketRuleListItem(text, area);
        _ipAreas.Add(item);
        _globalIpAreas.Add((text, area));
        SyncIpAreas();
        SelectedIpAreaIndex = _ipAreas.Count - 1;
        SaveEnabled = true;
        error = string.Empty;
        return true;
    }

    public bool ModifyIpArea(int index, string text, out string error)
    {
        if (!ValidIndex(_ipAreas, index)) { error = "No IP range is selected."; return false; }
        if (!TryParseIpArea(text, out IpArea area, out error)) return false;
        PacketRuleListItem old = _ipAreas[index];
        int globalIndex = FindAreaReference(old.Value);
        if (globalIndex < 0) globalIndex = _globalIpAreas.FindIndex(entry => entry.Area == old.Value as IpArea?);
        _ipAreas[index] = new PacketRuleListItem(text, area);
        if (globalIndex >= 0) _globalIpAreas[globalIndex] = (text, area);
        else _globalIpAreas.Add((text, area));
        SyncIpAreas();
        SaveEnabled = true;
        error = string.Empty;
        return true;
    }

    public bool DeleteIpArea(int index)
    {
        if (!ValidIndex(_ipAreas, index)) return false;
        object? value = _ipAreas[index].Value;
        _ipAreas.RemoveAt(index);
        int globalIndex = FindAreaReference(value);
        if (globalIndex >= 0) _globalIpAreas.RemoveAt(globalIndex);
        else if (index < _globalIpAreas.Count) _globalIpAreas.RemoveAt(index);
        SyncIpAreas();
        SelectedIpAreaIndex = -1;
        SaveEnabled = true;
        return true;
    }

    public int DeleteAllIpAreas()
    {
        int count = _ipAreas.Count;
        _ipAreas.Clear();
        _globalIpAreas.Clear();
        SyncIpAreas();
        SelectedIpAreaIndex = -1;
        SaveEnabled = true;
        return count;
    }

    public bool IsBlockedByArea(string address)
    {
        if (!TryParseNetworkOrderedAddress(address, out uint value)) return false;
        return _globalIpAreas.Any(entry => entry.Area.Contains(value));
    }

    /// <summary>Loads the same UTF-8/ANSI-selected newline file used by the host IPAddrFilter unit.</summary>
    public void LoadPermanentList(string path, Encoding legacyEncoding)
    {
        if (!File.Exists(path)) File.WriteAllText(path, string.Empty, legacyEncoding);
        _permanent.Clear();
        foreach (string line in File.ReadAllLines(path, legacyEncoding))
        {
            if (line.Length == 0 || !TryParseInetAddress(line, out int ip)) continue;
            _permanent.Add(new PacketRuleListItem(line, ip));
        }
        SyncPermanent();
    }

    public void SavePermanentList(string path, Encoding legacyEncoding) =>
        File.WriteAllLines(path, _permanent.Where(item => item.Text.Length > 0).Select(item => item.Text), legacyEncoding);

    public void LoadIpAreas(string path, Encoding legacyEncoding)
    {
        if (!File.Exists(path)) File.WriteAllText(path, string.Empty, legacyEncoding);
        _ipAreas.Clear();
        _globalIpAreas.Clear();
        foreach (string line in File.ReadAllLines(path, legacyEncoding))
        {
            if (line.Length == 0 || !TryParseIpArea(line, out IpArea area, out _)) continue;
            _ipAreas.Add(new PacketRuleListItem(line, area));
            _globalIpAreas.Add((line, area));
        }
        SyncIpAreas();
    }

    public void SaveIpAreas(string path, Encoding legacyEncoding) =>
        File.WriteAllLines(path, _globalIpAreas.Where(entry => entry.Text.Length > 0).Select(entry => entry.Text), legacyEncoding);

    public static bool TryParseInetAddress(string text, out int nativeAddress)
    {
        nativeAddress = InAddressNone;
        if (!IPAddress.TryParse(text.Trim(), out IPAddress? ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return false;
        byte[] bytes = ip.GetAddressBytes();
        int native = BinaryPrimitives.ReadInt32LittleEndian(bytes); // WinSock inet_addr/TObject 32-bit value on Win32.
        if (native == InAddressNone) return false; // inet_addr treats 255.255.255.255 as INADDR_NONE.
        nativeAddress = native;
        return true;
    }

    public static bool TryParseIpArea(string text, out IpArea area, out string error)
    {
        area = default;
        string[] parts = text.Split('-', 2);
        if (parts.Length != 2)
        {
            error = "Expected an IPv4 range in the form 192.168.1.1-192.168.1.255.";
            return false;
        }
        if (!TryParseNetworkOrderedAddress(parts[0].Trim(), out uint low))
        {
            error = "Invalid lower IPv4 address.";
            return false;
        }
        if (!TryParseNetworkOrderedAddress(parts[1].Trim(), out uint high))
        {
            error = "Invalid upper IPv4 address.";
            return false;
        }
        if (low > high) (low, high) = (high, low);
        area = new IpArea(low, high);
        error = string.Empty;
        return true;
    }

    public static bool TryParseNetworkOrderedAddress(string text, out uint value)
    {
        value = 0;
        if (!IPAddress.TryParse(text, out IPAddress? ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return false;
        byte[] bytes = ip.GetAddressBytes();
        uint parsed = BinaryPrimitives.ReadUInt32BigEndian(bytes);
        if (parsed == uint.MaxValue) return false;
        value = parsed;
        return true;
    }

    public static byte[] SerializeIpArea(IpArea area)
    {
        byte[] bytes = new byte[IpArea.PackedSize];
        area.WriteTo(bytes);
        return bytes;
    }

    private bool AddActiveToList(List<PacketRuleListItem> destination, bool temporary, bool confirmed)
    {
        int index = SelectedActiveIndex;
        if (!confirmed || !ValidIndex(_active, index) || _active[index].Value is not PacketRuleSession session) return false;
        if (!session.GameServerActive) return false;
        string address = FirstTokenOrWhole(_active[index].Text);
        if (!TryParseInetAddress(address, out int parsed)) parsed = session.IpAddress;
        bool duplicate = destination.Any(item => ObjectIp(item.Value) == parsed);
        if (!duplicate) destination.Add(new PacketRuleListItem(address, parsed));
        if (temporary) SyncTemporary(); else SyncPermanent();
        _host.CloseIpConnections(parsed);
        RefreshActiveList();
        if (!duplicate) SaveEnabled = true;
        return !duplicate;
    }

    private int FindAreaReference(object? value)
    {
        if (value is not IpArea area) return -1;
        return _globalIpAreas.FindIndex(entry => entry.Area == area);
    }

    private void SyncTemporary() => _host.ReplaceTemporaryIpList(_temporary.ToArray());
    private void SyncPermanent() => _host.ReplacePermanentIpList(_permanent.ToArray());
    private void SyncIpAreas() => _host.ReplaceIpAreaList(_globalIpAreas.ToArray());

    private static int ObjectIp(object? value) => value is int ip ? ip : InAddressNone;
    private static bool ContainsText(IEnumerable<PacketRuleListItem> list, string text) =>
        list.Any(existing => string.Equals(existing.Text, text, StringComparison.OrdinalIgnoreCase));
    private static bool ValidIndex<T>(IReadOnlyList<T> list, int index) => (uint)index < (uint)list.Count;
    private static void SortList(List<PacketRuleListItem> list) => list.Sort((a, b) => StringComparer.CurrentCulture.Compare(a.Text, b.Text));

    private static string FirstTokenOrWhole(string value)
    {
        int separator = value.IndexOf(' ');
        if (separator < 0) return value.Trim();
        string first = value[..separator].Trim();
        string remainder = value[(separator + 1)..];
        return first.Length == 0 || first == ((char)15).ToString() ? remainder.Trim() : first;
    }

}
