using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.GameCenter;

static void Equal<T>(T expected, T actual, string name) where T : IEquatable<T>
{
    if (!expected.Equals(actual)) throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
}

static int Size<T>() where T : struct => Marshal.SizeOf<T>();
static int Offset<T>(string field) where T : struct => checked((int)Marshal.OffsetOf<T>(field));

// Packed Delphi database records use one-byte packing and one-byte Delphi Boolean.
Equal(124, Size<TDBHeader>(), nameof(TDBHeader));
Equal(96, Offset<TDBHeader>(nameof(TDBHeader.nLastIndex)) + 4, "TDBHeader through date tail offset");
Equal(35, Offset<TDBHeader>(nameof(TDBHeader.n23)), "TDBHeader sDesc size");
Equal(96, Offset<TDBHeader>(nameof(TDBHeader.dLastDate)), "TDBHeader date offset");
Equal(120, Size<TIdxHeader>(), nameof(TIdxHeader));
Equal(44, Offset<TIdxHeader>(nameof(TIdxHeader.n2C)), "TIdxHeader sDesc size");
Equal(112, Offset<TIdxHeader>(nameof(TIdxHeader.dUpdateDate)), "TIdxHeader date offset");
Equal(28, Size<TRecordDeletedHeader>(), nameof(TRecordDeletedHeader));
Equal(32, Size<TRecordHeader>(), nameof(TRecordHeader));
Equal(148, Size<TUserEntry>(), nameof(TUserEntry));
Equal(101, Size<TUserEntryAdd>(), nameof(TUserEntryAdd));
Equal(328, Size<TAccountDBRecord>(), nameof(TAccountDBRecord));
Equal(32, Offset<TAccountDBRecord>(nameof(TAccountDBRecord.UserEntry)), "account UserEntry offset");
Equal(180, Offset<TAccountDBRecord>(nameof(TAccountDBRecord.UserEntryAdd)), "account UserEntryAdd offset");
Equal(281, Offset<TAccountDBRecord>(nameof(TAccountDBRecord.nErrorCount)), "account error offset");
Equal(16, Size<TDefaultMessage>(), nameof(TDefaultMessage));
Equal(32, Size<TChrMsg>(), nameof(TChrMsg));
Equal(44, Size<TStdItem>(), nameof(TStdItem));
Equal(40, Offset<TStdItem>(nameof(TStdItem.Price)), "TStdItem price offset");
Equal(52, Size<TClientItem>(), nameof(TClientItem));
Equal(524, Size<TUserStateInfo>(), nameof(TUserStateInfo));
Equal(56, Offset<TUserStateInfo>(nameof(TUserStateInfo.UseItems)), "TUserStateInfo equipment offset");
Equal(24, Size<TUserCharacterInfo>(), nameof(TUserCharacterInfo));
Equal(36, Size<TDropItem>(), nameof(TDropItem));
Equal(44, Size<TMagic>(), nameof(TMagic));
Equal(52, Size<TClientMagic>(), nameof(TClientMagic));
Equal(20, Size<TNakedAbility>(), nameof(TNakedAbility));
Equal(40, Size<TAbility>(), nameof(TAbility));
Equal(4, Size<TShortMessage>(), nameof(TShortMessage));
Equal(8, Size<TMessageBodyW>(), nameof(TMessageBodyW));
Equal(16, Size<TMessageBodyWL>(), nameof(TMessageBodyWL));
Equal(8, Size<TCharDesc>(), nameof(TCharDesc));
Equal(20, Size<TClientGoods>(), nameof(TClientGoods));

Equal(16, Grobal2.DEFBLOCKSIZE, nameof(Grobal2.DEFBLOCKSIZE));
Equal(10000, Grobal2.BUFFERSIZE, nameof(Grobal2.BUFFERSIZE));
Equal(502, Grobal2.SM_CERTIFICATION_SUCCESS, nameof(Grobal2.SM_CERTIFICATION_SUCCESS));
Equal(2000, Grobal2.GS_QUIT, nameof(Grobal2.GS_QUIT));
Equal(2001, Grobal2.GS_USERACCOUNT, nameof(Grobal2.GS_USERACCOUNT));
Equal(2002, Grobal2.GS_CHANGEACCOUNTINFO, nameof(Grobal2.GS_CHANGEACCOUNTINFO));
Equal(1003, Grobal2.SG_USERACCOUNT, nameof(Grobal2.SG_USERACCOUNT));
Equal(1004, Grobal2.SG_USERACCOUNTNOTFOUND, nameof(Grobal2.SG_USERACCOUNTNOTFOUND));
Equal(1005, Grobal2.SG_USERACCOUNTCHANGESTATUS, nameof(Grobal2.SG_USERACCOUNTCHANGESTATUS));
Equal(1006, Grobal2.SG_CHECKCODEADDR, nameof(Grobal2.SG_CHECKCODEADDR));
Equal(1000, Grobal2.SG_FORMHANDLE, nameof(Grobal2.SG_FORMHANDLE));
Equal(1001, Grobal2.SG_STARTNOW, nameof(Grobal2.SG_STARTNOW));
Equal(1002, Grobal2.SG_STARTOK, nameof(Grobal2.SG_STARTOK));
Equal(11111, Grobal2.WM_SENDPROCMSG, nameof(Grobal2.WM_SENDPROCMSG));
Equal(2000, Grobal2.CM_GETGAMELIST, nameof(Grobal2.CM_GETGAMELIST));
Equal(5000, Grobal2.SM_SENDGAMELIST, nameof(Grobal2.SM_SENDGAMELIST));

Equal((ushort)0x1234, Grobal2Features.APPRfeature(unchecked((int)0x12345678)), "APPRfeature");
Equal((byte)0x78, Grobal2Features.RACEfeature(0x12345678), "RACEfeature");
Equal((byte)0x34, Grobal2Features.HAIRfeature(0x12345678), "HAIRfeature");
Equal((byte)0x12, Grobal2Features.DRESSfeature(0x12345678), "DRESSfeature");
Equal((byte)0x56, Grobal2Features.WEAPONfeature(0x12345678), "WEAPONfeature");

byte[] shortString = new byte[15];
DelphiShortString.Encode(shortString, "武器abc", Encoding.UTF8);
Equal("武器abc", DelphiShortString.Decode(shortString, Encoding.UTF8), "shortstring UTF-8 round trip");
Equal((byte)9, shortString[0], "shortstring byte length");
byte[] truncated = new byte[5];
DelphiShortString.Encode(truncated, "中文a", Encoding.UTF8);
Equal("中", DelphiShortString.Decode(truncated, Encoding.UTF8), "shortstring avoids partial multibyte truncation");

Console.WriteLine("GameCenter Grobal2 layout and value checks passed.");
