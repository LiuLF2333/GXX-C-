using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.GameCenter;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Size<T>(int expected) where T : struct
{
    int actual = Marshal.SizeOf<T>();
    if (actual != expected) throw new InvalidOperationException($"{typeof(T).Name} size expected {expected}, got {actual}");
}

static void Offset<T>(string field, int expected) where T : struct
{
    int actual = Marshal.OffsetOf<T>(field).ToInt32();
    if (actual != expected) throw new InvalidOperationException($"{typeof(T).Name}.{field} offset expected {expected}, got {actual}");
}

Check(Grobal2.DEFBLOCKSIZE == 16 && Grobal2.BUFFERSIZE == 10000, "database buffer constants");
Check(Grobal2.SM_CERTIFICATION_SUCCESS == 502, "certification message id");
Check(Grobal2.GS_QUIT == 2000 && Grobal2.GS_USERACCOUNT == 2001 && Grobal2.GS_CHANGEACCOUNTINFO == 2002,
    "game-server message ids");
Check(Grobal2.SG_FORMHANDLE == 1000 && Grobal2.SG_STARTNOW == 1001 && Grobal2.SG_STARTOK == 1002 &&
      Grobal2.SG_USERACCOUNT == 1003 && Grobal2.SG_USERACCOUNTNOTFOUND == 1004 &&
      Grobal2.SG_USERACCOUNTCHANGESTATUS == 1005 && Grobal2.SG_CHECKCODEADDR == 1006,
    "login-server message ids");
Check(Grobal2.WM_SENDPROCMSG == 11111 && Grobal2.CM_GETGAMELIST == 2000 && Grobal2.SM_SENDGAMELIST == 5000,
    "window and game-list message ids");
Check(Grobal2.sDBHeaderDesc == "翎风游戏数据库文件 2005/04/20" &&
      Grobal2.sDBIdxHeaderDesc == "翎风游戏数据库索引文件 2005/04/20", "database header resourcestrings");

// Win32 Delphi packed database records and default-aligned protocol records.
Size<TDBHeader>(124); Offset<TDBHeader>(nameof(TDBHeader.dLastDate), 96); Offset<TDBHeader>(nameof(TDBHeader.dUpdateDate), 116);
Size<TIdxHeader>(120); Offset<TIdxHeader>(nameof(TIdxHeader.nQuickCount), 100); Offset<TIdxHeader>(nameof(TIdxHeader.dUpdateDate), 112);
Size<TRecordDeletedHeader>(28); Offset<TRecordDeletedHeader>(nameof(TRecordDeletedHeader.CreateDate), 4);
Size<TRecordHeader>(32); Offset<TRecordHeader>(nameof(TRecordHeader.sAccount), 20);
Size<TUserEntry>(148); Offset<TUserEntry>(nameof(TUserEntry.sEMail), 107);
Size<TUserEntryAdd>(101); Offset<TUserEntryAdd>(nameof(TUserEntryAdd.sMemo2), 80);
Size<TAccountDBRecord>(328); Offset<TAccountDBRecord>(nameof(TAccountDBRecord.nErrorCount), 281);
Size<TDefaultMessage>(16); Offset<TDefaultMessage>(nameof(TDefaultMessage.Ident), 8);
Size<TChrMsg>(32); Offset<TChrMsg>(nameof(TChrMsg.saying), 24); Offset<TChrMsg>(nameof(TChrMsg.sound), 28);
Size<TStdItem>(44); Offset<TStdItem>(nameof(TStdItem.Looks), 22); Offset<TStdItem>(nameof(TStdItem.Price), 40);
Size<TClientItem>(52); Offset<TClientItem>(nameof(TClientItem.MakeIndex), 44);
Size<TUserStateInfo>(524); Offset<TUserStateInfo>(nameof(TUserStateInfo.UseItems), 56);
Size<TUserCharacterInfo>(24); Size<TDropItem>(36); Offset<TDropItem>(nameof(TDropItem.BoFlash), 32);
Size<TMagic>(44); Offset<TMagic>(nameof(TMagic.MaxTrain), 28);
Size<TClientMagic>(52); Offset<TClientMagic>(nameof(TClientMagic.Key), 0); Offset<TClientMagic>(nameof(TClientMagic.Level), 2);
Offset<TClientMagic>(nameof(TClientMagic.CurTrain), 4); Offset<TClientMagic>(nameof(TClientMagic.@def), 8);
Check(typeof(TClientMagic).GetField(nameof(TClientMagic.Key))!.FieldType == typeof(ushort), "Delphi Unicode Char occupies 16 bits");
Size<TNakedAbility>(20); Offset<TNakedAbility>(nameof(TNakedAbility.Speed), 16);
Size<TAbility>(40); Size<TShortMessage>(4); Size<TMessageBodyW>(8); Size<TMessageBodyWL>(16); Size<TCharDesc>(8);
Size<TClientGoods>(20); Offset<TClientGoods>(nameof(TClientGoods.Grade), 16);

int feature = unchecked((int)0x44332211u);
Check(Grobal2Features.APPRfeature(feature) == 0x4433 && Grobal2Features.RACEfeature(feature) == 0x11 &&
      Grobal2Features.HAIRfeature(feature) == 0x33 && Grobal2Features.DRESSfeature(feature) == 0x44 &&
      Grobal2Features.WEAPONfeature(feature) == 0x22, "Delphi feature-byte extraction");

byte[] field = new byte[6];
DelphiShortString.Encode(field, "AΩBC", Encoding.ASCII);
Check(field[0] == 4 && Encoding.ASCII.GetString(field, 1, field[0]) == "A?BC", "shortstring encoded byte count and replacement fallback");
Check(DelphiShortString.Decode(field, Encoding.ASCII) == "A?BC", "shortstring length-prefixed decode");
DelphiShortString.Encode(field, "123456789", Encoding.ASCII);
Check(field[0] == field.Length - 1 && DelphiShortString.Decode(field, Encoding.ASCII) == "12345", "shortstring destination capacity truncation");

Console.WriteLine("GameCenter Grobal2 constants, Win32 layouts, feature helpers, and shortstring checks passed.");
