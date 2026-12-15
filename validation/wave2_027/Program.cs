using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
}

Equal("GEEM2", Grobal2.MG_EDCODE, "conditional login marker constant");
Equal(120040918, Grobal2.CLIENT_VERSION_NUMBER, "client version constant");
Equal(0xAA55AA55u, Grobal2.RUNGATECODE, "gateway code constant");
Equal(0xAA9AAA9Au, Grobal2.RUNGATECODEX, "alternate gateway code constant");
Equal(0xAABBCCDDu, Grobal2.RUN_GATE_MSG_CODE, "gateway message code constant");
Equal(3017, Grobal2.CM_SPELL, "spell command constant");
Equal(8884, Grobal2.SM_DELBUTTONEX, "H5 button command constant");
Equal(1000, Grobal2.MAXNATIONCOUNT, "max nation count");

// Shared data models are not duplicated: item layout is the already ported Common record.
Equal(329, Marshal.SizeOf<TStdItem>(), "shared TStdItem layout");
Equal(998, Marshal.SizeOf<TUserItem>(), "shared TUserItem layout");
Equal(17, Marshal.SizeOf<TCustomProperty>(), "shared TCustomProperty layout");

Equal(unchecked((long)0x12345678ABCDEF01UL), Grobal2.MakeInt64(0xABCDEF01u, 0x12345678u), "MakeInt64 low/high order");
Equal(0x12345678u, Grobal2.HiLong(unchecked((long)0x12345678ABCDEF01UL)), "HiLong");
Equal(0xABCDEF01u, Grobal2.LoLong(unchecked((long)0x12345678ABCDEF01UL)), "LoLong");

int feature = Grobal2.MakeHumanFeature(0x11, 0x44, 0x22, 0x33);
Equal(unchecked((int)0x44332211u), feature, "human feature pack");
Equal((ushort)0x4433, Grobal2.APPRfeature(feature), "appearance feature");
Equal((byte)0x11, Grobal2.RACEfeature(feature), "race feature");
Equal((byte)0x33, Grobal2.HAIRfeature(feature), "hair feature");
Equal((byte)0x44, Grobal2.DRESSfeature(feature), "dress feature");
Equal((byte)0x22, Grobal2.WEAPONfeature(feature), "weapon feature");
Equal((byte)0x11, Grobal2.Horsefeature(feature), "horse feature");
Equal((byte)0x22, Grobal2.Effectfeature(feature), "effect feature");
Equal(unchecked((int)0x44332211u), Grobal2.MakeMonsterFeature(0x11, 0x22, 0x4433), "monster feature pack");

Check(Grobal2.IsPlayer(0) && !Grobal2.IsPlayer(1), "player classification");
Check(Grobal2.IsHero(1) && Grobal2.IsMoonSprite(99) && Grobal2.IsHumMonster(150), "race classification");
Check(Grobal2.IsNpc(50) && Grobal2.IsNpc(10) && Grobal2.IsNpc(15) && !Grobal2.IsNpc(11), "NPC classification");
Check(Grobal2.IsGuard(112) && Grobal2.IsGuard(11) && Grobal2.IsGuard(142) && !Grobal2.IsGuard(12), "guard classification");
Check(Grobal2.IsTruck(128) && !Grobal2.IsSalve(23), "truck and salve classification");
Check(!Grobal2.IsMonster(0) && Grobal2.IsMonster(0, true), "player monster override");
Check(!Grobal2.IsMonster(54) && Grobal2.IsMonster(150) && Grobal2.IsMonster(200), "legacy complement monster classification");

Check(Grobal2.CheckInlaidGemstone(5) && Grobal2.CheckInlaidGemstone(75) && Grobal2.CheckInlaidGemstone(89) && Grobal2.CheckInlaidGemstone(90), "gemstone valid boundaries");
Check(!Grobal2.CheckInlaidGemstone(74) && !Grobal2.CheckInlaidGemstone(91), "gemstone invalid boundaries");
Check(Grobal2.CheckIsCustomMagic(1000) && Grobal2.CheckIsCustomMagic(1299) && !Grobal2.CheckIsCustomMagic(1300), "custom magic range");

Equal(252, Grobal2.GetItemSellPrice(101, 1, 0, 2, 4), "stackable durability price");
Equal(50, Grobal2.GetItemSellPrice(101, 1, 1, 2, 4), "non-stackable mode price");
Equal(50, Grobal2.GetItemSellPrice(101, 1, 0, 1, 4), "max durability boundary");

Equal(5381u, Grobal2.DJBHash(ReadOnlySpan<byte>.Empty), "DJB empty vector");
Equal(193485963u, Grobal2.DJBHash(Encoding.ASCII.GetBytes("abc")), "DJB abc vector");
Equal(177828u, Grobal2.DJBHash(new byte[] { 0xFF }), "DJB high byte vector");
Equal(5381u, Grobal2.DJBHash(new byte[] { 1, 2, 3 }, 0), "DJB zero length");
Equal(5381u, Grobal2.DJBHash(new byte[] { 1, 2, 3 }, -4), "DJB negative length legacy no-op");

Check(Grobal2.IsNullRect(new TLRect(2, 0, 2, 4)), "zero-width rect");
Check(Grobal2.IsNullRect(new TLRect(0, 4, 2, 4)), "zero-height rect");
Check(!Grobal2.IsNullRect(new TLRect(4, 4, 0, 0)), "inverted but nonzero rectangle is not null");
Check(Grobal2.RectEqual(new TLRect(1, 2, 3, 4), new TLRect(1, 2, 3, 4)), "rect equality");

Equal("A龙B", Grobal2.ProcessItemName("A{龙|249}B"), "custom color removal");
Equal("A{龙|999}B", Grobal2.ProcessItemName("A{龙|999}B"), "invalid custom color retained");
Equal("AB", Grobal2.ProcessItemName("A<Img:1:2:3>B"), "image tag removed");
Equal("42", Grobal2.ProcessItemName("<ImgNum:0:42>"), "ImgNum emits value");
Equal("<Unknown:x>", Grobal2.ProcessItemName("<Unknown:x>"), "unknown tag retained");

Equal("2026/12/12 12:34:56", Grobal2.GetIncMinuteTime(new DateTime(2026, 12, 12, 12, 34, 56), 0, CultureInfo.InvariantCulture), "date formatting");
Equal("2026/12/12 12:35:56", Grobal2.GetIncMinuteTime(new DateTime(2026, 12, 12, 12, 34, 56), 1, CultureInfo.InvariantCulture), "minute addition");

Console.WriteLine($"Grobal2 constants/helpers passed; {typeof(Grobal2).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static).Length} constants/helpers loaded.");
