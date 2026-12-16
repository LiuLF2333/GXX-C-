using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>One mutable entry in the server's character-sale list.</summary>
public sealed class SellPlayerInfo
{
    private readonly Encoding _ansi;
    private string _account = string.Empty;
    private string _player = string.Empty;
    private string _delegater = string.Empty;
    private string _setUserName = string.Empty;

    public SellPlayerInfo(string account, string player, string delegater, int sellPricesType,
        int sellPrices, DateTime sellTime, bool setUser, string setUserName, Encoding ansiEncoding, bool isBuying = false)
    {
        _ansi = ansiEncoding ?? throw new ArgumentNullException(nameof(ansiEncoding));
        Account = account;
        Player = player;
        Delegater = delegater;
        SellPricesType = sellPricesType;
        SellPrices = sellPrices;
        SellTime = sellTime;
        SetUser = setUser;
        SetUserName = setUserName;
        IsBuying = isBuying;
    }

    public string Account { get => _account; set => _account = ToShortString(value, SellPlayerList.AccountLength); }
    public string Player { get => _player; set => _player = ToShortString(value, SellPlayerList.ActorNameLength); }
    public string Delegater { get => _delegater; set => _delegater = ToShortString(value, SellPlayerList.ActorNameLength); }
    public int SellPricesType { get; set; }
    public int SellPrices { get; set; }
    public DateTime SellTime { get; set; }
    public bool SetUser { get; set; }
    public string SetUserName { get => _setUserName; set => _setUserName = ToShortString(value, SellPlayerList.ActorNameLength); }
    public bool IsBuying { get; set; }

    private string ToShortString(string value, int maximumBytes)
    {
        ArgumentNullException.ThrowIfNull(value);
        byte[] encoded = _ansi.GetBytes(value);
        if (encoded.Length > maximumBytes) encoded = encoded.AsSpan(0, maximumBytes).ToArray();
        return _ansi.GetString(encoded);
    }
}

/// <summary>TFastIniFile surface used by SellPlayer.ini.</summary>
public interface ISellPlayerIni : IDisposable
{
    int ReadInteger(string section, string key, int defaultValue);
    string ReadString(string section, string key, string defaultValue);
    DateTime ReadFixedDateTime(string section, string key, DateTime defaultValue);
    bool ReadBoolean(string section, string key, bool defaultValue);
    void WriteInteger(string section, string key, int value);
    void WriteString(string section, string key, string value);
    void WriteFixedDateTime(string section, string key, DateTime value);
    void WriteBoolean(string section, string key, bool value);
}

/// <summary>
/// Integrates the list with M2Share, UsrEngn, TFastIniFile and the optional worker lock.
/// String comparison is injectable so the server can use the same ANSI locale as Delphi.
/// </summary>
public interface ISellPlayerHost
{
    string EnvironmentDirectory { get; }
    bool FileExists(string path);
    ISellPlayerIni OpenIni(string path);
    int ComparePlayerNames(string left, string right);
    bool MultiThreadRun { get; }
    uint GetTickCount32();
    void SetStartAutoLoadSellPlayer(bool value);
    int PendingAutoLoadSellPlayerCount { get; }
    /// <summary>Acquires the sale-login queue write lock using Delphi's diagnostic LockID.</summary>
    void LockAutoLoadSellPlayerWrite(int lockId);
    void UnlockAutoLoadSellPlayerWrite();
    void AddOfflineSaleLogin(SellPlayerOfflineLoadRequest request);
    void MainOutMessage(string message);
}

/// <summary>Equivalent fields populated in TOffLineData by AutoLoadSellPlayer.</summary>
public sealed record SellPlayerOfflineLoadRequest(
    string Account,
    string CharacterName,
    bool StartLogin,
    uint StartLoginTick,
    object? SessionInfo);

/// <summary>
/// Managed port of TSellPlayerList. It preserves case-insensitive sorted insertion,
/// duplicate rejection, INI field names/validation, delegater-checked deletion, and the
/// asynchronous-sale-login queue handoff. The 10/14-byte Delphi ShortString limits are
/// applied using an explicit legacy ANSI encoding when entries are inserted or loaded.
/// </summary>
public sealed class SellPlayerList : IDisposable
{
    public const int AccountLength = 10;
    public const int ActorNameLength = 14;
    public const int MaxPersistedEntries = 100_000;

    private readonly ISellPlayerHost _host;
    private readonly Encoding _ansi;
    private readonly List<SellPlayerInfo> _items = new(300);
    private bool _disposed;

    public SellPlayerList(ISellPlayerHost host, Encoding? ansiEncoding = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _ansi = ansiEncoding ?? CreateWindowsAnsiEncoding();
        IniFileName = host.EnvironmentDirectory + "SellPlayer.ini";
    }

    public string IniFileName { get; }
    public int Count { get { ThrowIfDisposed(); return _items.Count; } }
    public SellPlayerInfo this[int index]
    {
        get
        {
            ThrowIfDisposed();
            if ((uint)index >= (uint)_items.Count) throw new ArgumentOutOfRangeException(nameof(index));
            return _items[index];
        }
    }

    public void Clear()
    {
        ThrowIfDisposed();
        _items.Clear();
    }

    /// <summary>
    /// Binary search matching the Delphi loop exactly. On success Index is the midpoint
    /// entry found; on failure it is the insertion point for a sorted list.
    /// </summary>
    public bool Search(string player, out int index)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(player);
        bool found = false;
        int low = 0;
        int high = _items.Count - 1;
        while (low <= high)
        {
            int middle = low + ((high - low) >> 1);
            int comparison = _host.ComparePlayerNames(_items[middle].Player, player);
            if (comparison < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
                if (comparison == 0)
                {
                    found = true;
                    low = middle;
                }
            }
        }
        index = low;
        return found;
    }

    /// <summary>Returns false for an existing player; new entries are inserted but not saved.</summary>
    public bool AddSellPlayer(string account, string player, string delegater, int sellPricesType,
        int sellPrices, DateTime sellTime, bool isSetUser, string setUserName)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(delegater);
        ArgumentNullException.ThrowIfNull(setUserName);
        if (Search(player, out int index)) return false;

        _items.Insert(index, new SellPlayerInfo(
            account,
            player,
            delegater,
            sellPricesType,
            sellPrices,
            sellTime,
            isSetUser,
            setUserName,
            _ansi,
            isBuying: false));
        return true;
    }

    public void DeleteByIndex(int index)
    {
        ThrowIfDisposed();
        if ((uint)index >= (uint)_items.Count) throw new ArgumentOutOfRangeException(nameof(index));
        _items.RemoveAt(index);
    }

    /// <summary>Deletes only when both player and delegater match, then persists immediately.</summary>
    public bool DeletePlayer(string player, string delegater)
    {
        ThrowIfDisposed();
        if (!Search(player, out int index)) return false;
        if (!SameText(_items[index].Delegater, delegater)) return false;
        _items.RemoveAt(index);
        SaveConfig();
        return true;
    }

    /// <summary>Unconditionally removes the matched player and persists immediately.</summary>
    public bool DeletePlayerEx(string player)
    {
        ThrowIfDisposed();
        if (!Search(player, out int index)) return false;
        _items.RemoveAt(index);
        SaveConfig();
        return true;
    }

    /// <summary>Loads validated entries from SellPlayer.ini; duplicate names keep the first row.</summary>
    public void LoadConfig()
    {
        ThrowIfDisposed();
        Clear();
        if (!_host.FileExists(IniFileName)) return;

        using ISellPlayerIni ini = _host.OpenIni(IniFileName);
        int count = ini.ReadInteger("setup", "count", 0);
        if (count > MaxPersistedEntries)
        {
            _host.LogSellPlayerWarning($"SellPlayer.ini count {count} exceeds limit {MaxPersistedEntries}; truncating read.");
            count = MaxPersistedEntries;
        }

        for (int i = 0; i < count; i++)
        {
            string section = (i + 1).ToString(CultureInfo.InvariantCulture);
            string account = ini.ReadString(section, "Account", string.Empty);
            string player = ini.ReadString(section, "Player", string.Empty);
            string delegater = ini.ReadString(section, "Delegater", string.Empty);
            int moneyType = ini.ReadInteger(section, "MoneyType", 0);
            int price = ini.ReadInteger(section, "SellPrices", 0);
            DateTime sellTime = ini.ReadFixedDateTime(section, "SellTime", DelphiDateTimeZero);
            bool setUser = ini.ReadBoolean(section, "SetUser", false);
            string setUserName = ini.ReadString(section, "SetUserName", string.Empty);

            if (player.Length > 0 && delegater.Length > 0 && moneyType is >= 0 and <= 4 && price > 0)
            {
                if (setUserName.Length == 0) setUser = false;
                _ = AddSellPlayer(account, player, delegater, moneyType, price, sellTime, setUser, setUserName);
            }
        }
    }

    /// <summary>
    /// Writes the current count and 1-based sections. Stale trailing sections are not cleared,
    /// matching the commented-out IniFile.Clear in Delphi. Write errors are swallowed.
    /// </summary>
    public void SaveConfig()
    {
        ThrowIfDisposed();
        ISellPlayerIni ini = _host.OpenIni(IniFileName);
        try
        {
            try
            {
                ini.WriteInteger("setup", "count", _items.Count);
                for (int i = 0; i < _items.Count; i++)
                {
                    SellPlayerInfo info = _items[i];
                    string section = (i + 1).ToString(CultureInfo.InvariantCulture);
                    ini.WriteString(section, "Account", info.Account);
                    ini.WriteString(section, "Player", info.Player);
                    ini.WriteString(section, "Delegater", info.Delegater);
                    ini.WriteInteger(section, "MoneyType", info.SellPricesType);
                    ini.WriteInteger(section, "SellPrices", info.SellPrices);
                    ini.WriteFixedDateTime(section, "SellTime", info.SellTime);
                    ini.WriteBoolean(section, "SetUser", info.SetUser);
                    ini.WriteString(section, "SetUserName", info.SetUserName);
                }
            }
            catch
            {
                // TFastIniFile write failures are intentionally ignored by the original unit.
            }
        }
        finally
        {
            try { ini.Dispose(); }
            catch { /* Dispose is inside the source unit's swallowed persistence block. */ }
        }
    }

    /// <summary>Enqueues each sale as an offline login request, preserving existing pending requests.</summary>
    public void AutoLoadSellPlayer()
    {
        ThrowIfDisposed();
        if (_items.Count == 0) return;

        _host.SetStartAutoLoadSellPlayer(false);
        if (_host.MultiThreadRun) _host.LockAutoLoadSellPlayerWrite(2);
        try
        {
            foreach (SellPlayerInfo info in _items)
            {
                _host.AddOfflineSaleLogin(new SellPlayerOfflineLoadRequest(
                    info.Account, info.Player, StartLogin: false,
                    StartLoginTick: _host.GetTickCount32(), SessionInfo: null));
            }
        }
        finally
        {
            if (_host.MultiThreadRun) _host.UnlockAutoLoadSellPlayerWrite();
        }

        bool shouldStart = _host.PendingAutoLoadSellPlayerCount > 0;
        _host.SetStartAutoLoadSellPlayer(shouldStart);
        if (shouldStart) _host.MainOutMessage("正在登录出售角色...");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _items.Clear();
        _disposed = true;
    }

    private bool SameText(string left, string right) => _host.ComparePlayerNames(left, right) == 0;

    private string ToShortString(string value, int maximumBytes)
    {
        byte[] encoded = _ansi.GetBytes(value);
        if (encoded.Length > maximumBytes) encoded = encoded.AsSpan(0, maximumBytes).ToArray();
        return _ansi.GetString(encoded);
    }

    public static DateTime DelphiDateTimeZero { get; } = DateTime.FromOADate(0);

    private static Encoding CreateWindowsAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        // Delphi's default AnsiString code page is the Windows system ACP, which can
        // differ from the current user's culture. Use GetACP just like the native unit.
        int codePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : 1252;
        return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}

internal static class SellPlayerHostLoggingExtensions
{
    /// <summary>Optional diagnostic hook; the core host contract does not require a logger.</summary>
    public static void LogSellPlayerWarning(this ISellPlayerHost host, string message)
    {
        if (host is ISellPlayerDiagnosticHost diagnostics) diagnostics.Log(message);
    }
}

public interface ISellPlayerDiagnosticHost
{
    void Log(string message);
}
