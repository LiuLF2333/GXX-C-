// Staged managed port of the reusable definitions and collection helpers in
// GameOfGeeM2/M2Engine/M2Definition.pas.  Delphi records containing VCL object
// references, dynamic strings, TList pointers, or host-owned globals are not
// native-layout compatible managed types; those remain represented by the
// consuming engine adapters until their owning subsystems are ported.
using System.Text;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Small state and enumeration definitions shared by M2Engine units.</summary>
public static class M2DefinitionConstants
{
    public const int POISON_DECHEALTH = 0;
    public const int POISON_DAMAGEARMOR = 1;
    public const int POISON_LOCKSPELL = 2;
    public const int POISON_DONTMOVE = 4;
    public const int POISON_STONE = 5;

    public const int STATE_TRANSPARENT = 8;
    public const int STATE_DEFENCEUP = 9;
    public const int STATE_MAGDEFENCEUP = 10;
    public const int STATE_BUBBLEDEFENCEUP = 11;
    public const int STATE_FROZEN = 12;
    public const int STATE_NEWHITBUBBLEDEFENCEUP = 13;
    public const int STATE_NEWMAGBUBBLEDEFENCEUP = 14;
    public const int STATE_CONTINUOUSMAGICLOCK = 15;
    public const int STATE_16 = 16;
    public const int STATE_NEW_CURSE = 17;
}

// M2Server.cfg selects Delphi's $Z1 enum size, so every represented enum uses
// the same one-byte ordinal storage (and retains the source declaration order).
public enum TUseItemFrom : byte { uitHumBag, uitHeroBag, uitPetBag }
public enum TGamePetAddMagicResultType : byte { gpr_OK, gpr_Fail, gpr_Break }
public enum TFilterItemType : byte { i_All, i_Other, i_HPMPDurg, i_Dress, i_Weapon, i_Jewelry, i_Decoration, i_Decorate }
public enum TMsgColor : byte { c_Red, c_Green, c_Blue, c_White }
public enum TMsgType : byte { t_Notice, t_Hint, t_System, t_Say, t_Mon, t_GM, t_Cust, t_Castle, t_Char }
public enum TMsgFrom : byte { mfOther, mfDropItem, mfSendCenterMsg, mfSendMsg }
// M2Server.cfg selects Delphi's $Z1 enum representation; these two packed-record
// fields therefore occupy one byte each, rather than the C# default four bytes.
public enum TVarType : byte { vNone, vInteger, vString }
public enum TVarAttr : byte { aNone, aFixVar, aDynamic, aConst }
public enum TMonStatus : byte { s_KillHuman, s_UnderFire, s_Die, s_MonGen }
public enum TMapNotifyEvent : byte { meDropItem, mePickUpItem, meMine, meWalk, meRun, meScatterItem, meHorseWalk, meHorseRun, meDoMine }
public enum TCompareType : byte { ctFail, ctLess, ctEqual, ctGreater, ctLessEqual, ctGreaterEqual, ctNotEqual }

/// <summary>Managed model; Delphi's dynamic string and Boolean fields are not an ABI record.</summary>
public sealed record TFilterItem(
    string sItemName,
    TFilterItemType ItemType,
    bool boHintMsg,
    bool boPickup,
    bool boShowName,
    bool boShowSpecial,
    bool boAutoMove,
    byte btGroupIndex);

/// <summary>The source packed record contains only two Delphi enums.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 2)]
public struct TVarInfo
{
    public TVarType VarType;
    public TVarAttr VarAttr;
}

/// <summary>Managed model of TQuestInfo; use an explicit codec for file or wire layouts.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4, Size = 8)]
public struct TQuestInfo
{
    public ushort wFlag;
    public byte btValue;
    public int nRandRage;
}

public readonly record struct TClientBufInfo(int ClientBufID, int Time, uint StartTick);
public readonly record struct TArrBufInfo(int ClientBufID, int Time, uint StartTick);
[StructLayout(LayoutKind.Sequential, Pack = 4, Size = 12)]
public struct TCustomMagicStatus
{
    public byte MagicLevel;
    public ushort MagicID;
    public ushort EffectiveTime;
    public uint StartTick;
}

[StructLayout(LayoutKind.Sequential, Pack = 4, Size = 20)]
public struct TProtectHPInfo
{
    [MarshalAs(UnmanagedType.I1)] public bool IsOpen;
    [MarshalAs(UnmanagedType.I1)] public bool IsPercentage;
    public uint dwCheckValue;
    public uint dwProtectValue;
    public uint dwEffectiveTime;
    public uint dwStartTick;
}
public readonly record struct TFoundryNeedItem(string sItemName, int nItemCount, byte btDelete);

/// <summary>
/// Native-sized key/value pair corresponding to TKeyItem. Item is an opaque
/// host-owned pointer; the collection never dereferences or frees it.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct TKeyItem
{
    public nint Key;
    public nint Item;

    public TKeyItem(nint key, nint item) { Key = key; Item = item; }
}

/// <summary>
/// Port of M2Definition.TKeyItemList's sorted pointer list. Duplicate keys are
/// rejected by default; when enabled, Add inserts at the lower-bound position.
/// </summary>
public class TKeyItemList : IDisposable
{
    // Delphi stores PKeyItem pointers in TList. Count growth creates nil slots;
    // Add allocates a separately owned record. A cell preserves writable record
    // access while the nullable list entry preserves those nil pointer slots.
    public sealed class KeyItemCell
    {
        public TKeyItem Value;
        internal KeyItemCell(TKeyItem value) => Value = value;
    }

    private readonly List<KeyItemCell?> _items;
    private readonly object _sync = new();
    private bool _disposed;

    public TKeyItemList(int capacity = 0)
    {
        if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        _items = new List<KeyItemCell?>(capacity);
    }

    public bool Duplicates { get; set; }
    public int Capacity { get => _items.Capacity; set => _items.Capacity = value; }
    public int Count
    {
        get => _items.Count;
        set
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
            if (value < _items.Count) _items.RemoveRange(value, _items.Count - value);
            else if (value > _items.Count)
            {
                int add = value - _items.Count;
                for (int i = 0; i < add; i++) _items.Add(null);
            }
        }
    }

    /// <summary>Returns the source PKeyItem slot; Count-grown slots are null.</summary>
    public KeyItemCell? this[int index] => _items[index];

    public void Lock()
    {
        ThrowIfDisposed();
        Monitor.Enter(_sync);
    }

    public void UnLock()
    {
        ThrowIfDisposed();
        Monitor.Exit(_sync);
    }

    public void Add(nint key, nint item)
    {
        ThrowIfDisposed();
        bool found = Search(key, out int index);
        if (!found || Duplicates) _items.Insert(index, new KeyItemCell(new TKeyItem(key, item)));
    }

    public bool Search(nint key, out int index)
    {
        ThrowIfDisposed();
        int low = 0;
        int high = _items.Count - 1;
        bool found = false;
        while (low <= high)
        {
            int middle = low + ((high - low) >> 1);
            nint existing = (_items[middle] ?? throw new NullReferenceException("TKeyItemList contains a nil PKeyItem slot.")).Value.Key;
            nint comparison = unchecked(existing - key);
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
                    if (!Duplicates) low = middle;
                }
            }
        }
        index = low;
        return found;
    }

    public int IndexOf(nint key)
    {
        if (!Search(key, out int index)) return -1;
        if (Duplicates)
            while (index < _items.Count && (_items[index] ?? throw new NullReferenceException("TKeyItemList contains a nil PKeyItem slot.")).Value.Key != key) index++;
        return index < _items.Count ? index : -1;
    }

    public nint GetItemByKey(nint key)
    {
        int index = IndexOf(key);
        return index >= 0 ? (_items[index] ?? throw new NullReferenceException("TKeyItemList contains a nil PKeyItem slot.")).Value.Item : 0;
    }

    public void Delete(int index)
    {
        if ((uint)index < (uint)_items.Count) _items.RemoveAt(index);
    }

    public void Clear() => _items.Clear();

    public void Dispose()
    {
        if (_disposed) return;
        _items.Clear();
        _disposed = true;
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}

/// <summary>
/// UTF-8-BOM-aware string-list loader corresponding to TStringListEx. Without
/// a BOM, bytes use the supplied legacy encoding (Windows ANSI by default).
/// </summary>
public sealed class TStringListEx : List<string>
{
    public TStringListEx(Encoding? legacyEncoding = null) => LegacyEncoding = legacyEncoding ?? GetWindowsAnsiEncoding();

    public Encoding LegacyEncoding { get; set; }

    public void LoadFromStream(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var reader = new StreamReader(stream, LegacyEncoding, detectEncodingFromByteOrderMarks: true, bufferSize: 1024, leaveOpen: true);
        string text = reader.ReadToEnd();
        Clear();
        using var lines = new StringReader(text);
        string? line;
        while ((line = lines.ReadLine()) is not null) Add(line);
    }

    private static Encoding GetWindowsAnsiEncoding()
    {
        if (OperatingSystem.IsWindows())
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            int codePage = checked((int)GetACP());
            try { return Encoding.GetEncoding(codePage); }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException) { }
        }
        return Encoding.Default;
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetACP();
}
