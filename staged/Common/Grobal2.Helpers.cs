using System.Globalization;
using System.Text;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>Stateless Common/Grobal2 helpers; packed item records are shared from GrobalItemRecords.</summary>
public static partial class Grobal2
{
    public static long MakeInt64(uint low, uint high) => unchecked((long)(((ulong)high << 32) | low));
    public static uint HiLong(long value) => unchecked((uint)((ulong)value >> 32));
    public static uint LoLong(long value) => unchecked((uint)value);

    /// <summary>Delphi IsNullRect returns true for any zero-width or zero-height rectangle.</summary>
    public static bool IsNullRect(TLRect rect) => rect.Left == rect.Right || rect.Top == rect.Bottom;
    public static bool RectEqual(TLRect left, TLRect right) => left == right;

    public static ushort APPRfeature(int feature) => unchecked((ushort)((uint)feature >> 16));
    public static byte RACEfeature(int feature) => unchecked((byte)feature);
    public static byte HAIRfeature(int feature) => unchecked((byte)((uint)feature >> 16));
    public static byte DRESSfeature(int feature) => unchecked((byte)((uint)feature >> 24));
    public static byte WEAPONfeature(int feature) => unchecked((byte)((uint)feature >> 8));
    public static byte Horsefeature(int feature) => unchecked((byte)feature);
    public static byte Effectfeature(int feature) => unchecked((byte)((uint)feature >> 8));

    /// <summary>Reuse the canonical feature packers already ported in HUtil32.</summary>
    public static int MakeHumanFeature(byte raceImage, byte dress, byte weapon, byte hair) =>
        HUtil32.MakeHumanFeature(raceImage, dress, weapon, hair);
    public static int MakeMonsterFeature(byte raceImage, byte weapon, ushort appearance) =>
        HUtil32.MakeMonsterFeature(raceImage, weapon, appearance);

    public static bool IsPlayer(byte race) => race == RC_PLAYOBJECT;
    public static bool IsHero(byte race) => race == RC_HEROOBJECT;
    public static bool IsSalve(byte race) => false;
    public static bool IsMoonSprite(byte race) => race == RC_MOONOBJECT;
    public static bool IsNpc(byte race) => race is RC_ANIMAL or RC_NPC or RC_PEACENPC;
    public static bool IsHumMonster(byte race) => race == RC_PLAYMOSTER;
    public static bool IsGuard(byte race) => race is RC_ARCHERGUARD or RC_GUARD or RC_MOVE_ARCHERGUARD;
    public static bool IsTruck(byte race) => race == RC_TRUCKOBJECT;

    /// <summary>Preserves source's complement-style classification, including unknown race values.</summary>
    public static bool IsMonster(byte race, bool humanMonster = false)
    {
        if (race == RC_PLAYOBJECT) return humanMonster;
        return race is not (RC_HEROOBJECT or RC_NPC or RC_GUARD or RC_GUARD2 or RC_PEACENPC or RC_ANIMAL or
            RC_MOONOBJECT or RC_ARCHERGUARD or RC_TRUCKOBJECT or RC_MOVE_ARCHERGUARD or 23 or 54);
    }

    public static bool CheckInlaidGemstone(int standardMode) => standardMode is
        5 or 6 or 10 or 11 or 12 or 15 or 16 or 19 or 20 or 21 or 22 or 23 or 24 or 26 or 28 or 29 or 30 or
        52 or 53 or 54 or 62 or 63 or 64 or 65 or 66 or 67 or 68 or 69 or 70 or 71 or 72 or 73 or >= 75 and <= 89 or 90;

    public static bool CheckIsCustomMagic(ushort magicId) =>
        magicId >= CUSTOM_MAGIC_START_ID && magicId < CUSTOM_MAGIC_START_ID + CUSTOM_MAGIC_COUNT;

    /// <summary>Price rule using existing record fields without redeclaring a packed item record.</summary>
    public static int GetItemSellPrice(int price, ushort overlap, byte standardMode, ushort duraMax, ushort dura)
    {
        int result = price;
        if (overlap > 0 && standardMode is 0 or 2 or 3 or 31 or 40 or 41 or 42 or 46 or 47 && duraMax > 1)
            result = unchecked(result * (dura + 1));
        return result / 2;
    }

    /// <summary>Byte-oriented version of the packed Delphi DJBHash function.</summary>
    public static uint DJBHash(ReadOnlySpan<byte> buffer, int length)
    {
        // The Delphi `for i := 0 to BufLen - 1` loop performs no work for a
        // negative length as well as zero.
        if (length <= 0) return 5381;
        if (length > buffer.Length) throw new ArgumentException("Length exceeds the source buffer.", nameof(length));
        uint hash = 5381;
        unchecked { for (int i = 0; i < length; i++) hash = (hash << 5) + hash + buffer[i]; }
        return hash;
    }

    public static uint DJBHash(ReadOnlySpan<byte> buffer) => DJBHash(buffer, buffer.Length);

    public static string GetIncMinuteTime(DateTime value, int addMinute, CultureInfo? culture = null) =>
        value.AddMinutes(addMinute).ToString("yyyy/MM/dd HH:mm:ss", culture ?? CultureInfo.CurrentCulture);

    public static string ProcessItemName(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!value.Contains('<')) return ProcessColorText(value);

        var result = new StringBuilder();
        string pending = string.Empty;
        string rest = value;
        while (rest.Length > 0)
        {
            int open = rest.IndexOf('<');
            if (open < 0)
            {
                result.Append(ProcessColorText(pending + rest));
                pending = string.Empty;
                break;
            }
            pending += rest[..open];
            rest = rest[open..];
            int close = rest.IndexOf('>');
            if (close < 0)
            {
                result.Append(ProcessColorText(pending + rest));
                pending = string.Empty;
                break;
            }

            string element = rest[..(close + 1)];
            if (!TryProcessElement(element, out string shown)) pending += element;
            else
            {
                if (pending.Length > 0) result.Append(ProcessColorText(pending));
                result.Append(shown);
                pending = string.Empty;
            }
            rest = rest[(close + 1)..];
        }
        if (pending.Length > 0) result.Append(ProcessColorText(pending));
        return result.ToString();
    }

    private static string ProcessColorText(string text)
    {
        var result = new StringBuilder();
        string rest = text;
        while (rest.Length > 0)
        {
            int open = rest.IndexOf('{');
            if (open < 0) { result.Append(rest); break; }
            int close = rest.IndexOf('}', open + 1);
            if (close < 0) { result.Append(rest); break; }

            result.Append(rest[..open]);
            string content = rest[(open + 1)..close];
            int separator = content.IndexOf('|');
            bool valid = separator >= 0 && TryParseDelphiInteger(content[(separator + 1)..], out int color) && color is >= 0 and <= 255;
            result.Append(valid ? content[..separator] : "{" + content + "}");
            rest = rest[(close + 1)..];
        }
        return result.ToString();
    }

    private static bool TryProcessElement(string element, out string shown)
    {
        shown = string.Empty;
        if (element.Length <= 2) return false;
        string fields = element[1..^1];
        string name = NextDelimitedToken(ref fields);
        string f1 = NextDelimitedToken(ref fields);
        string f2 = NextDelimitedToken(ref fields);
        _ = NextDelimitedToken(ref fields); _ = NextDelimitedToken(ref fields); _ = NextDelimitedToken(ref fields);
        _ = NextDelimitedToken(ref fields); _ = NextDelimitedToken(ref fields);
        string f8 = NextDelimitedToken(ref fields);

        bool n1 = TryParseDelphiInteger(f1, out int i1);
        bool n2 = TryParseDelphiInteger(f2, out int i2);
        if (name.Equals("Img", StringComparison.OrdinalIgnoreCase) && n1 && i1 >= 0 && n2 && i2 >= 0) return true;
        if ((name.Equals("Looks", StringComparison.OrdinalIgnoreCase) || name.Equals("DnItems", StringComparison.OrdinalIgnoreCase) || name.Equals("StateItem", StringComparison.OrdinalIgnoreCase)) && n1 && i1 >= 0) return true;
        if (name.Equals("NewopPlayImg", StringComparison.OrdinalIgnoreCase) && n2 && i2 >= 0) return true;
        if (name.Equals("NewopUI", StringComparison.OrdinalIgnoreCase) && n1 && i1 >= 0) return true;
        if (name.Equals("PlayImg", StringComparison.OrdinalIgnoreCase) && n1 && i1 >= 0 && n2 && i2 >= 0) return true;
        if (name.Equals("ItemProgress", StringComparison.OrdinalIgnoreCase) && n1 && i1 >= 0 && n2 && i2 >= 0)
        {
            shown = f8;
            return true;
        }
        if (name.Equals("ImgNum", StringComparison.OrdinalIgnoreCase) && n1 && i1 is >= 0 and <= 9 && n2 && i2 > 0)
        {
            shown = i2.ToString(CultureInfo.InvariantCulture);
            return true;
        }
        return name.Equals("Countdown", StringComparison.OrdinalIgnoreCase) && n1 && i1 >= 0;
    }

    private static string NextDelimitedToken(ref string source)
    {
        string remainder = HUtil32.GetValidStr3_Ex(source, out string token, ':');
        source = remainder;
        return token;
    }

    private static bool TryParseDelphiInteger(string text, out int value)
    {
        text = text.Trim();
        if (text.Length > 0)
        {
            bool negative = text[0] == '-';
            bool sign = negative || text[0] == '+';
            string unsigned = sign ? text[1..] : text;
            if (unsigned.Length > 0 && unsigned[0] == '$' && uint.TryParse(unsigned.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint hex))
            {
                long signed = negative ? -(long)hex : hex;
                if (signed is >= int.MinValue and <= int.MaxValue) { value = (int)signed; return true; }
                value = 0;
                return false;
            }
        }
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }
}
