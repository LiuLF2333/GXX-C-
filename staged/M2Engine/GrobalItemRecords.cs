using System;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Binary-compatible subset of Common/Grobal2.pas required by M2DataCommon.
/// These Delphi records are declared <c>packed</c>, so their offsets do not
/// depend on the DBServer project's general $A8 alignment setting. All strings
/// below retain Delphi ShortString's one-byte length prefix and fixed payload.
/// </summary>
public static class GrobalShortString
{
    public static void Write(string? value, Span<byte> destination, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        if (destination.Length < 1) throw new ArgumentException("A ShortString field needs a length byte.", nameof(destination));
        int payloadCapacity = destination.Length - 1;
        byte[] bytes = encoding.GetBytes(value ?? string.Empty);
        // Delphi ShortString stores its payload length in one byte, so even
        // an unusually large destination can hold at most 255 payload bytes.
        int length = Math.Min(Math.Min(bytes.Length, payloadCapacity), byte.MaxValue);
        destination[0] = checked((byte)length);
        destination.Slice(1, payloadCapacity).Clear();
        bytes.AsSpan(0, length).CopyTo(destination[1..]);
    }

    public static string Read(ReadOnlySpan<byte> source, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        if (source.IsEmpty) return string.Empty;
        int length = Math.Min(source[0], source.Length - 1);
        return encoding.GetString(source.Slice(1, length));
    }
}

/// <summary>Delphi Grobal2.TStdItemEffect: packed, 14 bytes.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 14)]
public struct TStdItemEffect
{
    public short FileIndex;
    public ushort ImageStart;
    public byte ImageCount;
    [MarshalAs(UnmanagedType.I1)] public bool IsDrawCenter;
    [MarshalAs(UnmanagedType.I1)] public bool IsDrawNoBlend;
    [MarshalAs(UnmanagedType.I1)] public bool IsDrawBelow;
    public short OffsetX;
    public short OffsetY;
    public ushort Time;
}

/// <summary>Delphi Grobal2.TStdItem: packed, 329 bytes in the current source.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 329)]
public struct TStdItem
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 61, ArraySubType = UnmanagedType.U1)] public byte[] Name;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 61, ArraySubType = UnmanagedType.U1)] public byte[] DBName;
    public byte StdMode;
    public ushort Shape;
    public byte Weight;
    public ushort AniCount;
    public int Source;
    public byte Reserved;
    public byte NeedIdentify;
    public ushort Looks;
    public ushort DuraMax;
    public ushort Reserved1;
    public int HP;
    public int MP;
    public int AC1;
    public int AC2;
    public int MAC1;
    public int MAC2;
    public int DC1;
    public int DC2;
    public int MC1;
    public int MC2;
    public int SC1;
    public int SC2;
    public int Need;
    public int NeedLevel;
    public int Price;
    public ushort OverLap;
    public byte Color;
    public int Stock;
    public int Light;
    public int Horse;
    public int Expand1;
    public int Expand2;
    public int Expand3;
    public int Expand4;
    public int Expand5;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 25, ArraySubType = UnmanagedType.U2)] public ushort[] Elements;
    public int InsuranceCurrency;
    public int InsuranceGold;
    public TStdItemEffect BagEffect;
    public TStdItemEffect BodyEffect;
    // The Delphi declaration was changed to Int64 for the 64-bit client build.
    public long Effect;

    /// <summary>Copies the packed record and its managed fixed-array payloads.</summary>
    public TStdItem Clone()
    {
        TStdItem copy = this;
        if (copy.Name is not null) copy.Name = (byte[])copy.Name.Clone();
        if (copy.DBName is not null) copy.DBName = (byte[])copy.DBName.Clone();
        if (copy.Elements is not null) copy.Elements = (ushort[])copy.Elements.Clone();
        return copy;
    }
}

/// <summary>Delphi TCustomProperty, packed record: 17 bytes.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 17)]
public struct TCustomProperty
{
    public byte Color;
    public byte BindType;
    public byte ShowFlag;
    public byte Percent;
    public byte HintModule;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 3, ArraySubType = UnmanagedType.I4)] public int[] Values;

    public TCustomProperty Clone()
    {
        TCustomProperty copy = this;
        if (copy.Values is not null) copy.Values = (int[])copy.Values.Clone();
        return copy;
    }
}

/// <summary>Delphi TUserItemProgress, packed record: 42 bytes.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 42)]
public struct TUserItemProgress
{
    [MarshalAs(UnmanagedType.I1)] public bool Open;
    public byte NameColor;
    public byte Count;
    public byte ShowType;
    public ushort Max;
    public ushort Value;
    public ushort Level;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32, ArraySubType = UnmanagedType.U1)] public byte[] Name;

    public TUserItemProgress Clone()
    {
        TUserItemProgress copy = this;
        if (copy.Name is not null) copy.Name = (byte[])copy.Name.Clone();
        return copy;
    }
}

/// <summary>Delphi TUserItemProperty, packed record: 470 bytes.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 470)]
public struct TUserItemProperty
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 129, ArraySubType = UnmanagedType.U1)] public byte[] Text;
    public byte TextColor;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 20, ArraySubType = UnmanagedType.Struct)] public TCustomProperty[] Properties;

    public TUserItemProperty Clone()
    {
        TUserItemProperty copy = this;
        if (copy.Text is not null) copy.Text = (byte[])copy.Text.Clone();
        if (copy.Properties is not null)
        {
            copy.Properties = (TCustomProperty[])copy.Properties.Clone();
            for (int i = 0; i < copy.Properties.Length; i++)
                copy.Properties[i] = copy.Properties[i].Clone();
        }
        return copy;
    }
}

/// <summary>Delphi TItemFormType is a one-byte enum in DBServer.cfg (-$Z1).</summary>
public enum TItemFormType : byte
{
    Unknown = 0,
    GM = 1,
    Script = 2,
    ShopBuy = 3,
    MonsterDrop = 4,
    SystemGive = 5,
    Mining = 6,
    BoxGive = 7,
    Butcher = 8,
    CaptureMonster = 9
}

/// <summary>Delphi TUserItemFrom, packed record: 96 bytes.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 96)]
public struct TUserItemFrom
{
    public TItemFormType ItemForm;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 31, ArraySubType = UnmanagedType.U1)] public byte[] MapName;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 41, ArraySubType = UnmanagedType.U1)] public byte[] MonsterName;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 15, ArraySubType = UnmanagedType.U1)] public byte[] MakerName;
    /// <summary>Delphi TDateTime: IEEE-754 double days from 1899-12-30.</summary>
    public double DateTime;

    public TUserItemFrom Clone()
    {
        TUserItemFrom copy = this;
        if (copy.MapName is not null) copy.MapName = (byte[])copy.MapName.Clone();
        if (copy.MonsterName is not null) copy.MonsterName = (byte[])copy.MonsterName.Clone();
        if (copy.MakerName is not null) copy.MakerName = (byte[])copy.MakerName.Clone();
        return copy;
    }
}

/// <summary>Delphi TFluteInfo, packed record: four bytes.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 4)]
public struct TFluteInfo
{
    public ushort GemIndex;
    public ushort GemCount;
}

/// <summary>Delphi Grobal2.TUserItem: current packed size is 998 bytes.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 998)]
public struct TUserItem
{
    public const int AddDataTextCount = 2;
    public const int AddDataTextLength = 20;
    public const int AddDataTextSlotSize = AddDataTextLength + 1;

    public int MakeIndex;
    public ushort wIndex;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 61, ArraySubType = UnmanagedType.U1)] public byte[] Name;
    public ushort Dura;
    public ushort DuraMax;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 14, ArraySubType = UnmanagedType.I4)] public int[] btValue;
    public uint dwHeroM2DressEffect;
    public byte btUpgradeCount;
    [MarshalAs(UnmanagedType.I1)] public bool boStartTime;
    public int nLimitTime;
    public byte btHeroM2Light;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 30, ArraySubType = UnmanagedType.U2)] public ushort[] btNewValue;
    public byte btColor;
    [MarshalAs(UnmanagedType.I1)] public bool boIsBind;
    public byte btBindOption;
    public ushort wEffect;
    public byte btFluteCount;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8, ArraySubType = UnmanagedType.Struct)] public TFluteInfo[] Flutes;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 2, ArraySubType = UnmanagedType.Struct)] public TUserItemProgress[] Progress;
    public TUserItemProperty CustomProperty;
    public TUserItemFrom ItemFrom;
    public ushort wInsuranceCount;
    public ushort wNewLooks;
    public ushort wNewShape;
    public ushort wNewExpand3;
    public ushort wNewExpand4;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 20, ArraySubType = UnmanagedType.U1)] public byte[] btAddDataByte;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 10, ArraySubType = UnmanagedType.I4)] public int[] nAddDataInt;
    // Two inline ShortString[20] values; use one flat 42-byte payload to avoid managed jagged arrays.
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 42, ArraySubType = UnmanagedType.U1)] public byte[] sAddDataText;

    /// <summary>Copies the packed record and every nested managed array.</summary>
    public TUserItem Clone()
    {
        TUserItem copy = this;
        if (copy.Name is not null) copy.Name = (byte[])copy.Name.Clone();
        if (copy.btValue is not null) copy.btValue = (int[])copy.btValue.Clone();
        if (copy.btNewValue is not null) copy.btNewValue = (ushort[])copy.btNewValue.Clone();
        if (copy.Flutes is not null) copy.Flutes = (TFluteInfo[])copy.Flutes.Clone();
        if (copy.Progress is not null)
        {
            copy.Progress = (TUserItemProgress[])copy.Progress.Clone();
            for (int i = 0; i < copy.Progress.Length; i++)
                copy.Progress[i] = copy.Progress[i].Clone();
        }
        copy.CustomProperty = copy.CustomProperty.Clone();
        copy.ItemFrom = copy.ItemFrom.Clone();
        if (copy.btAddDataByte is not null) copy.btAddDataByte = (byte[])copy.btAddDataByte.Clone();
        if (copy.nAddDataInt is not null) copy.nAddDataInt = (int[])copy.nAddDataInt.Clone();
        if (copy.sAddDataText is not null) copy.sAddDataText = (byte[])copy.sAddDataText.Clone();
        return copy;
    }

    /// <summary>Reads one of the two inline ShortString[20] slots.</summary>
    public string GetAddDataText(int index, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        ValidateAddDataTextIndex(index);
        if (sAddDataText is null) return string.Empty;
        if (sAddDataText.Length != AddDataTextCount * AddDataTextSlotSize)
            throw new InvalidOperationException("sAddDataText must contain exactly 42 bytes.");
        return GrobalShortString.Read(
            sAddDataText.AsSpan(index * AddDataTextSlotSize, AddDataTextSlotSize), encoding);
    }

    /// <summary>Writes one of the two inline ShortString[20] slots.</summary>
    public void SetAddDataText(int index, string? value, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        ValidateAddDataTextIndex(index);
        sAddDataText ??= new byte[AddDataTextCount * AddDataTextSlotSize];
        if (sAddDataText.Length != AddDataTextCount * AddDataTextSlotSize)
            throw new InvalidOperationException("sAddDataText must contain exactly 42 bytes.");
        GrobalShortString.Write(
            value, sAddDataText.AsSpan(index * AddDataTextSlotSize, AddDataTextSlotSize), encoding);
    }

    private static void ValidateAddDataTextIndex(int index)
    {
        if ((uint)index >= AddDataTextCount) throw new ArgumentOutOfRangeException(nameof(index));
    }
}

/// <summary>
/// Managed replacement for ^TUserItem. Holding this object models a Delphi var parameter:
/// mutations are written back to Value and are visible to every holder of this wrapper.
/// </summary>
public sealed class PTUserItem
{
    public PTUserItem(TUserItem value) => Value = value.Clone();
    public TUserItem Value;
}

/// <summary>Managed reference wrapper corresponding to ^TStdItem.</summary>
public sealed class PTStdItem
{
    public PTStdItem(TStdItem value) => Value = value.Clone();
    public TStdItem Value;
}

/// <summary>Delphi TItemGroup; explicitly byte-sized per DBServer.cfg (-$Z1).</summary>
public enum TItemGroup : byte
{
    All = 0,
    Weapon = 1,
    Dress = 2,
    Helmet = 3,
    Necklace = 4,
    ArmRing = 5,
    Ring = 6,
    Belt = 7,
    Boots = 8,
    Fashion = 9,
    Drug = 10,
    Special = 11,
    Other = 12
}
