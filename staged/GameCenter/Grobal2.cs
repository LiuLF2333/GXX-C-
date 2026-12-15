using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>Protocol/database constants and record layouts from GameCenter/Grobal2.pas.</summary>
public static class Grobal2
{
    public const int DEFBLOCKSIZE = 16;
    public const int BUFFERSIZE = 10000;

    public const int SM_CERTIFICATION_SUCCESS = 502;

    public const int GS_QUIT = 2000;
    public const int GS_USERACCOUNT = 2001;
    public const int GS_CHANGEACCOUNTINFO = 2002;

    public const int SG_USERACCOUNT = 1003;
    public const int SG_USERACCOUNTNOTFOUND = 1004;
    public const int SG_USERACCOUNTCHANGESTATUS = 1005;
    public const int SG_CHECKCODEADDR = 1006;

    public const int SG_FORMHANDLE = 1000;
    public const int SG_STARTNOW = 1001;
    public const int SG_STARTOK = 1002;

    public const int WM_SENDPROCMSG = 11111;
    public const int CM_GETGAMELIST = 2000;
    public const int SM_SENDGAMELIST = 5000;

    public const string sDBHeaderDesc = "翎风游戏数据库文件 2005/04/20";
    public const string sDBIdxHeaderDesc = "翎风游戏数据库索引文件 2005/04/20";
}

/// <summary>
/// Delphi shortstrings are length-prefixed bytes. Inline fields include the length byte;
/// string[14], for example, occupies 15 bytes. Text encoding is supplied by the file/API.
/// </summary>
public static class DelphiShortString
{
    public static string Decode(ReadOnlySpan<byte> field, System.Text.Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        if (field.IsEmpty) return string.Empty;
        int length = Math.Min(field[0], field.Length - 1);
        return encoding.GetString(field.Slice(1, length));
    }

    public static void Encode(Span<byte> field, string value, System.Text.Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(encoding);
        if (field.IsEmpty) throw new ArgumentException("A shortstring field must include its length byte.", nameof(field));
        field.Clear();
        int count = Math.Min(encoding.GetByteCount(value), Math.Min(255, field.Length - 1));
        int chars = value.Length;
        while (chars > 0 && encoding.GetByteCount(value.AsSpan(0, chars)) > count) chars--;
        count = encoding.GetBytes(value.AsSpan(0, chars), field[1..]);
        field[0] = checked((byte)count);
    }
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TDBHeader
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 35, ArraySubType = UnmanagedType.U1)] public byte[] sDesc;
    public int n23, n28, n2C, n30, n34, n38, n3C, n40, n44, n48;
    public byte n4B;
    public int n4C, n50, n54, n58, nLastIndex;
    public double dLastDate;
    public int nIDCount, n6C, nDeletedIdx;
    public double dUpdateDate;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TIdxHeader
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 44, ArraySubType = UnmanagedType.U1)] public byte[] sDesc;
    public int n2C, n30, n34, n38, n3C, n40, n44, n48, n4C, n50, n54, n58, n5C, n60;
    public int nQuickCount, nIDCount, nLastIndex;
    public double dUpdateDate;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TRecordDeletedHeader
{
    [MarshalAs(UnmanagedType.I1)] public bool boDeleted;
    public byte bt1, bt2, bt3;
    public double CreateDate;
    public double LastLoginDate;
    public int n14;
    public int nNextDeletedIdx;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TRecordHeader
{
    [MarshalAs(UnmanagedType.I1)] public bool boDeleted;
    public byte bt1, bt2, bt3;
    public double CreateDate;
    public double UpdateDate;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 12, ArraySubType = UnmanagedType.U1)] public byte[] sAccount;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TUserEntry
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 11, ArraySubType = UnmanagedType.U1)] public byte[] sAccount;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 11, ArraySubType = UnmanagedType.U1)] public byte[] sPassword;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 21, ArraySubType = UnmanagedType.U1)] public byte[] sUserName;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 15, ArraySubType = UnmanagedType.U1)] public byte[] sSSNo;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 15, ArraySubType = UnmanagedType.U1)] public byte[] sPhone;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 21, ArraySubType = UnmanagedType.U1)] public byte[] sQuiz;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 13, ArraySubType = UnmanagedType.U1)] public byte[] sAnswer;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 41, ArraySubType = UnmanagedType.U1)] public byte[] sEMail;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TUserEntryAdd
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 21, ArraySubType = UnmanagedType.U1)] public byte[] sQuiz2;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 13, ArraySubType = UnmanagedType.U1)] public byte[] sAnswer2;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 11, ArraySubType = UnmanagedType.U1)] public byte[] sBirthDay;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 14, ArraySubType = UnmanagedType.U1)] public byte[] sMobilePhone;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 21, ArraySubType = UnmanagedType.U1)] public byte[] sMemo;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 21, ArraySubType = UnmanagedType.U1)] public byte[] sMemo2;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TAccountDBRecord
{
    public TRecordHeader Header;
    public TUserEntry UserEntry;
    public TUserEntryAdd UserEntryAdd;
    public int nErrorCount;
    public uint dwActionTick;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 39, ArraySubType = UnmanagedType.U1)] public byte[] n;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TDefaultMessage
{
    public long Recog;
    public ushort Ident, Param, tag, Series;
}

/// <summary>Win32 ABI view. `saying` is an opaque 32-bit Delphi UnicodeString reference.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TChrMsg
{
    public int Ident, X, Y, Dir, State, feature;
    public uint saying;
    public int sound;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TStdItem
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 15, ArraySubType = UnmanagedType.U1)] public byte[] Name;
    public byte StdMode, Shape, Weight, AniCount, Source, Reserved, NeedIdentify;
    public ushort Looks, DuraMax, AC, MAC, DC, MC, SC;
    public byte Need, NeedLevel;
    public uint Price;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TClientItem
{
    public TStdItem S;
    public int MakeIndex;
    public ushort Dura, DuraMax;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TUserStateInfo
{
    public int feature;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 20, ArraySubType = UnmanagedType.U1)] public byte[] Username;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 15, ArraySubType = UnmanagedType.U1)] public byte[] GuildName;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 15, ArraySubType = UnmanagedType.U1)] public byte[] GuildRankName;
    public ushort NameColor;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 9, ArraySubType = UnmanagedType.Struct)] public TClientItem[] UseItems;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TUserCharacterInfo
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 20, ArraySubType = UnmanagedType.U1)] public byte[] Name;
    public byte Job, Hair, Level, m_btSex;
}

/// <summary>Win32 ABI view. Name is an opaque 32-bit Delphi UnicodeString reference.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TDropItem
{
    public int X, Y, Id, Looks;
    public uint Name;
    public uint FlashTime, FlashStepTime;
    public int FlashStep;
    [MarshalAs(UnmanagedType.I1)] public bool BoFlash;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TMagic
{
    public ushort MagicId;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 13, ArraySubType = UnmanagedType.U1)] public byte[] MagicName;
    public byte EffectType, Effect, xx;
    public ushort Spell, DefSpell;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 3, ArraySubType = UnmanagedType.U1)] public byte[] TrainLevel;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 3, ArraySubType = UnmanagedType.U1)] public byte[] TrainLeveX;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 3, ArraySubType = UnmanagedType.I4)] public int[] MaxTrain;
    public int DelayTime;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TClientMagic
{
    public ushort Key;
    public byte Level;
    public int CurTrain;
    public TMagic @def;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TNakedAbility
{
    public ushort DC, MC, SC, AC, MAC, HP, MP;
    public byte Hit;
    public int Speed;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TAbility
{
    public ushort Level, AC, MAC, DC, MC, SC, HP, MP, MaxHP, MaxMP;
    public uint dw1AC, Exp, MaxExp;
    public ushort Weight, MaxWeight;
    public byte WearWeight, MaxWearWeight, HandWeight, MaxHandWeight;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TShortMessage { public ushort Ident, wMsg; }

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TMessageBodyW { public ushort Param1, Param2, Tag1, Tag2; }

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TMessageBodyWL { public int lParam1, lParam2, lTag1, lTag2; }

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TCharDesc { public int feature, Status; }

/// <summary>Win32 ABI view. Name is an opaque 32-bit Delphi UnicodeString reference.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TClientGoods
{
    public uint Name;
    public int SubMenu, Price, Stock, Grade;
}

/// <summary>Delphi feature byte/word extraction helpers.</summary>
public static class Grobal2Features
{
    public static ushort APPRfeature(int cfeature) => (ushort)((uint)cfeature >> 16);
    public static byte RACEfeature(int cfeature) => (byte)cfeature;
    public static byte HAIRfeature(int cfeature) => (byte)((uint)cfeature >> 16);
    public static byte DRESSfeature(int cfeature) => (byte)((uint)cfeature >> 24);
    public static byte WEAPONfeature(int cfeature) => (byte)((uint)cfeature >> 8);
}
