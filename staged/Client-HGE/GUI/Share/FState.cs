using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge.State;

/// <summary>Layout constants and shared model behavior from Client-HGE/GUI/Share/FState.pas.</summary>
public static class FStateLayout
{
    public const int BottomBoard800 = 371;
    public const int BottomBoard1024 = 2;
    public const int ViewChatLine = 9;
    public const int MaxStatePage = 4;
    public const int ListLineHeight = 13;
    public const int MaxMenu = 10;
    public const int MinMapRectSize = 2;
    public const int MinMapRectSize2 = 3;
    public const int HintWindowMin = 0;
    public const int HintWindowMax = 2;

    public static readonly string[] AdjustAbilityHints =
    [
        "攻击力", "魔法(魔法师)", "道术(道士)", "防御", "魔法防御",
        "生命值", "魔法值", "准确", "敏捷"
    ];

    /// <summary>FState clamps invalid hint-window ordinals to HINT_WIN_MIN.</summary>
    public static int NormalizeHintWindow(int index) =>
        index is >= HintWindowMin and <= HintWindowMax ? index : HintWindowMin;

    public static Encoding GetAnsiEncoding(int codePage = 936)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }
}

public enum SpotDialogMode
{
    Sell = 0,
    Repair = 1,
    Storage = 2,
    Upgrade = 3,
    PleaseDrink = 4
}

/// <summary>FState.TDiceInfo; Delphi record offsets are preserved as a packed 28-byte layout.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct DiceInfo
{
    public int DicePoint;
    public int PlayPoint;
    public int X;
    public int Y;
    public int RunIndex;
    public int RunCount;
    public uint PlayTick;
}

public sealed class GuildGroup(int id, string name)
{
    public int Id { get; } = id;
    public string Name { get; set; } = name ?? throw new ArgumentNullException(nameof(name));
    public List<string> Members { get; } = [];
}

/// <summary>Ordered guild group collection matching TGuildGroupList's invalid-index and name lookup behavior.</summary>
public sealed class GuildGroupList
{
    private readonly List<GuildGroup> _items = [];
    public int Count => _items.Count;
    public GuildGroup? this[int index] => index >= 0 && index < _items.Count ? _items[index] : null;

    public GuildGroup Add(int id, string name)
    {
        var group = new GuildGroup(id, name);
        _items.Add(group);
        return group;
    }

    public void Clear() => _items.Clear();

    public int FindGroupIndex(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        for (int i = 0; i < _items.Count; i++)
            if (string.Equals(_items[i].Name, name, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    public GuildGroup? FindGroup(string name)
    {
        int index = FindGroupIndex(name);
        return index < 0 ? null : _items[index];
    }

    public bool DeleteGroupByName(string name)
    {
        int index = FindGroupIndex(name);
        return index >= 0 && DeleteGroupByIndex(index);
    }

    public bool DeleteGroupByIndex(int index)
    {
        if (index < 0 || index >= _items.Count) return false;
        _items.RemoveAt(index);
        return true;
    }

    public IReadOnlyList<GuildGroup> Snapshot() => _items.ToArray();
}

public sealed record ShowGuildInfo(string GuildName, int OnlineCount, int Count);

/// <summary>Guild summaries with FState's in-place quicksort order: online descending, then total descending.</summary>
public sealed class ShowGuildList
{
    private readonly List<ShowGuildInfo> _items = [];
    public int Count => _items.Count;
    public ShowGuildInfo? this[int index] => index >= 0 && index < _items.Count ? _items[index] : null;

    public ShowGuildInfo Add(string name, int onlineCount, int count)
    {
        var item = new ShowGuildInfo(name ?? throw new ArgumentNullException(nameof(name)), onlineCount, count);
        _items.Add(item);
        return item;
    }

    public void Clear() => _items.Clear();
    public IReadOnlyList<ShowGuildInfo> Snapshot() => _items.ToArray();

    // Mirrors the original midpoint-pivot quicksort, including swaps for equal keys.
    public void DoSort()
    {
        if (_items.Count > 1) QuickSort(0, _items.Count - 1);
    }

    private void QuickSort(int left, int right)
    {
        int l = left;
        int r = right;
        while (true)
        {
            int i = l;
            int j = r;
            ShowGuildInfo pivot = _items[l + (r - l) / 2];
            do
            {
                while (Compare(_items[i], pivot) > 0) i++;
                while (Compare(_items[j], pivot) < 0) j--;
                if (i <= j)
                {
                    (_items[i], _items[j]) = (_items[j], _items[i]);
                    i++;
                    j--;
                }
            } while (i <= j);

            if (l < j) QuickSort(l, j);
            l = i;
            if (l >= r) return;
        }
    }

    private static int Compare(ShowGuildInfo left, ShowGuildInfo right)
    {
        int online = left.OnlineCount.CompareTo(right.OnlineCount);
        return online != 0 ? online : left.Count.CompareTo(right.Count);
    }
}

/// <summary>ANSI shortstring and packed-record model for the Delphi 36-byte TGuildJoinUser.</summary>
public sealed record GuildJoinUser(string UserName, byte Sex, byte Job, bool Online, uint Level, double DelphiLastLogin);

public static class GuildJoinUserCodec
{
    public const int RecordSize = 36;
    public const int UserNameMaxBytes = 20;
    public const int SexOffset = 21;
    public const int JobOffset = 22;
    public const int OnlineOffset = 23;
    public const int LevelOffset = 24;
    public const int LastLoginOffset = 28;

    public static byte[] Encode(GuildJoinUser user, Encoding ansiEncoding)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(ansiEncoding);
        byte[] result = new byte[RecordSize];
        byte[] name = ansiEncoding.GetBytes(user.UserName);
        int nameLength = Math.Min(name.Length, UserNameMaxBytes);
        result[0] = (byte)nameLength;
        name.AsSpan(0, nameLength).CopyTo(result.AsSpan(1, nameLength));
        result[SexOffset] = user.Sex;
        result[JobOffset] = user.Job;
        result[OnlineOffset] = user.Online ? (byte)1 : (byte)0;
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(LevelOffset), user.Level);
        BinaryPrimitives.WriteInt64LittleEndian(result.AsSpan(LastLoginOffset), BitConverter.DoubleToInt64Bits(user.DelphiLastLogin));
        return result;
    }

    public static GuildJoinUser Decode(ReadOnlySpan<byte> data, Encoding ansiEncoding)
    {
        ArgumentNullException.ThrowIfNull(ansiEncoding);
        if (data.Length < RecordSize) throw new ArgumentException("Guild join user record is truncated.", nameof(data));
        int nameLength = Math.Min((int)data[0], UserNameMaxBytes);
        string name = ansiEncoding.GetString(data.Slice(1, nameLength));
        return new GuildJoinUser(name, data[SexOffset], data[JobOffset], data[OnlineOffset] != 0,
            BinaryPrimitives.ReadUInt32LittleEndian(data[LevelOffset..]),
            BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(data[LastLoginOffset..])));
    }

    public static byte[] EncodeMany(IEnumerable<GuildJoinUser> users, Encoding ansiEncoding)
    {
        ArgumentNullException.ThrowIfNull(users);
        GuildJoinUser[] materialized = users.ToArray();
        byte[] result = new byte[checked(materialized.Length * RecordSize)];
        for (int i = 0; i < materialized.Length; i++)
            Encode(materialized[i], ansiEncoding).CopyTo(result, i * RecordSize);
        return result;
    }

    public static IReadOnlyList<GuildJoinUser> DecodeMany(ReadOnlySpan<byte> data, Encoding ansiEncoding)
    {
        if (data.Length % RecordSize != 0) throw new ArgumentException("Guild join user data has a partial record.", nameof(data));
        var result = new GuildJoinUser[data.Length / RecordSize];
        for (int i = 0; i < result.Length; i++) result[i] = Decode(data.Slice(i * RecordSize, RecordSize), ansiEncoding);
        return result;
    }
}

/// <summary>Owned value list matching TGuildJoinUserList pointer-copy semantics.</summary>
public sealed class GuildJoinUserList
{
    private readonly List<GuildJoinUser> _items = [];
    public int Count => _items.Count;
    public GuildJoinUser? this[int index] => index >= 0 && index < _items.Count ? _items[index] : null;
    public GuildJoinUser Add(GuildJoinUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        // Records are copied into owned storage by value in Delphi.
        var copy = user with { };
        _items.Add(copy);
        return copy;
    }
    public void Clear() => _items.Clear();
    public IReadOnlyList<GuildJoinUser> Snapshot() => _items.ToArray();
}

public readonly record struct GuildPageSlice(int RequestedPage, int Page, int PageCount, int MaxPage, int StartIndex, int EndIndex, int Count)
{
    public bool IsEmpty => Count == 0;
    public static string StatusText(ShowGuildInfo guild) => guild.Count == 0 ? "-/-" : $"{guild.OnlineCount}/{guild.Count}";
}

public static class GuildListAggregation
{
    /// <summary>
    /// Follows TSerialWindows.RefreshShowGuildList: empty collections exit before page
    /// clamping; page size <= 0 falls back to nine; the requested page is clamped into range.
    /// </summary>
    public static GuildPageSlice GetPage(ShowGuildList guilds, int requestedPage, int pageCount)
    {
        ArgumentNullException.ThrowIfNull(guilds);
        if (guilds.Count == 0) return new GuildPageSlice(requestedPage, requestedPage, pageCount, -1, 0, -1, 0);
        if (pageCount <= 0) pageCount = 9;

        int maxPage = (guilds.Count + pageCount - 1) / pageCount - 1;
        int page = requestedPage < 0 ? 0 : requestedPage >= maxPage ? maxPage : requestedPage;
        int start = checked(page * pageCount);
        int end = Math.Min(start + pageCount - 1, guilds.Count - 1);
        return new GuildPageSlice(requestedPage, page, pageCount, maxPage, start, end, end - start + 1);
    }

    public static IReadOnlyList<ShowGuildInfo> GetPageItems(ShowGuildList guilds, int requestedPage, int pageCount, out GuildPageSlice slice)
    {
        slice = GetPage(guilds, requestedPage, pageCount);
        if (slice.IsEmpty) return Array.Empty<ShowGuildInfo>();
        var items = new ShowGuildInfo[slice.Count];
        for (int i = 0; i < items.Length; i++) items[i] = guilds[slice.StartIndex + i]!;
        return items;
    }
}
