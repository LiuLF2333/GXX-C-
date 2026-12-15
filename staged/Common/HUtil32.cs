// C# migration of the first-party Common/HUtil32.pas helpers.
// Delphi source is retained unchanged. String parsing and arithmetic helpers
// are ported directly; native pointer functions require caller-owned buffers.
// Delphi ANSI overloads are represented by byte-oriented APIs so callers can
// apply the same code page as their original Delphi build.

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.Common;

public readonly record struct TLRect(int Left, int Top, int Right, int Bottom);
public readonly record struct TyNameTable(string Name, int Varl);

public static unsafe class HUtil32
{
    public const int MAXDEFCOLOR = 16;
    public const int MAXLISTMARKER = 3;
    public const int MAXPREDEFINE = 3;

    public static readonly TyNameTable[] ColorNames =
    [
        new("BLACK", 0x000000), new("BROWN", 0x000080), new("MARGENTA", 0xFF00FF),
        new("GREEN", 0x008000), new("LTGREEN", 0x008080), new("BLUE", 0x800000),
        new("LTBLUE", 0xFF0000), new("PURPLE", 0x800080), new("CYAN", 0x808000),
        new("LTCYAN", 0xFFFF00), new("GRAY", 0x808080), new("LTGRAY", 0xC0C0C0),
        new("YELLOW", 0x00FFFF), new("LIME", 0x00FF00), new("WHITE", 0xFFFFFF),
        new("RED", 0x0000FF)
    ];

    public static readonly TyNameTable[] LiMarkerNames =
    [new("DISC", 0), new("CIRCLE", 1), new("SQUARE", 2)];
    public static readonly TyNameTable[] PreDefineNames =
    [new("LEFT", 0), new("RIGHT", 1), new("CENTER", 2)];

    // Delphi strings and Copy/Pos use 1-based indices. These helpers preserve
    // the legacy tokenization rule: repeated leading delimiters are skipped.
    public static string GetValidStr3(string str, out string dest, params char[] divider)
    {
        dest = str;
        if (string.IsNullOrEmpty(str) || divider.Length == 0) return string.Empty;
        int start = 0;
        while (start < str.Length && divider.Contains(str[start])) start++;
        if (start == str.Length) return string.Empty;
        int end = str.IndexOfAny(divider, start);
        if (end < 0) { dest = str[start..]; return string.Empty; }
        dest = str[start..end];
        return end + 1 < str.Length ? str[(end + 1)..] : string.Empty;
    }

    public static string GetValidStr3_Ex(string str, out string dest, char divider)
    {
        dest = str;
        if (string.IsNullOrEmpty(str)) return string.Empty;
        int start = 0;
        while (start < str.Length && str[start] == divider) start++;
        if (start == str.Length) { dest = string.Empty; return string.Empty; }
        int end = str.IndexOf(divider, start);
        if (end < 0) { dest = str[start..]; return string.Empty; }
        dest = str[start..end];
        return end + 1 < str.Length ? str[(end + 1)..] : string.Empty;
    }

    public static byte[] GetValidStr3(ReadOnlySpan<byte> str, out byte[] dest, params byte[] divider)
    {
        dest = str.ToArray();
        if (str.IsEmpty || divider.Length == 0) return [];
        int start = 0;
        while (start < str.Length && divider.Contains(str[start])) start++;
        if (start == str.Length) return [];
        int end = -1;
        for (int i = start; i < str.Length; i++)
            if (divider.Contains(str[i])) { end = i; break; }
        if (end < 0) { dest = str[start..].ToArray(); return []; }
        dest = str[start..end].ToArray();
        return end + 1 < str.Length ? str[(end + 1)..].ToArray() : [];
    }

    public static byte[] GetValidStr3_Ex(ReadOnlySpan<byte> str, out byte[] dest, byte divider)
    {
        dest = str.ToArray();
        if (str.IsEmpty) return [];
        int start = 0;
        while (start < str.Length && str[start] == divider) start++;
        if (start == str.Length)
        {
            // Delphi clears Dest when every input byte is a leading delimiter.
            dest = [];
            return [];
        }
        int end = str[start..].IndexOf(divider);
        if (end < 0) { dest = str[start..].ToArray(); return []; }
        end += start;
        dest = str[start..end].ToArray();
        return end + 1 < str.Length ? str[(end + 1)..].ToArray() : [];
    }

    public static string GetValidStrCap(string str, out string dest, params char[] divider)
    {
        str = str.TrimStart();
        if (str.Length == 0) { dest = string.Empty; return string.Empty; }
        return str[0] == '"' ? CaptureString(str, out dest) : GetValidStr3(str, out dest, divider);
    }

    public static string CaptureString(string source, out string captured)
    {
        captured = string.Empty;
        if (string.IsNullOrEmpty(source)) return string.Empty;
        int start = 0;
        while (start < source.Length - 1 && source[start] == ' ') start++;
        if (source[start] == '"' && start < source.Length - 1)
        {
            int close = source.IndexOf('"', start + 1);
            if (close < 0) close = source.Length;
            captured = source.Substring(start + 1, close - start - 1);
            return close + 1 < source.Length ? source[(close + 1)..] : string.Empty;
        }
        int end = source.IndexOf(' ', start);
        if (end < 0) end = source.Length;
        captured = source[start..end];
        return end < source.Length ? source[(end + 1)..] : string.Empty;
    }

    public static string ArrestString(string source, string searchAfter, string arrestBefore,
        out string captured, params string[] dropTags)
    {
        captured = string.Empty;
        if (source.Length > 32767) return string.Empty;
        int begin = string.IsNullOrEmpty(searchAfter) ? 0 : source.IndexOf(searchAfter, StringComparison.OrdinalIgnoreCase);
        if (begin < 0) return string.Empty;
        begin += searchAfter.Length;
        string tail = source[begin..];
        int stop = string.IsNullOrEmpty(arrestBefore) ? -1 : tail.IndexOf(arrestBefore, StringComparison.OrdinalIgnoreCase);
        if (stop < 0) stop = tail.Length;
        captured = tail[..stop];
        foreach (string tag in dropTags)
            if (!string.IsNullOrEmpty(tag)) captured = captured.Replace(tag, string.Empty, StringComparison.OrdinalIgnoreCase);
        int consumed = begin + stop + (stop < tail.Length ? arrestBefore.Length : 0);
        return consumed < source.Length ? source[consumed..] : string.Empty;
    }

    public static int ArrestVariable(string source, char left, char center, char right, int startPos, out string captured)
    {
        captured = string.Empty;
        int start = Math.Max(startPos - 1, 0);
        for (int i = start; i + 2 < source.Length; i++)
        {
            if (source[i] == left && source[i + 1] == center)
            {
                int close = source.IndexOf(right, i + 2);
                if (close >= 0) { captured = source[(i + 1)..close]; return i + 1; }
            }
        }
        return 0;
    }

    public static int ArrestStringEx2(string source, char left, char center, char right, out string captured)
        => ArrestVariable(source, left, center, right, 1, out captured);

    public static string ArrestStringEx(string source, char searchStart, char searchEnd, out string captured)
        => ArrestBetween(source, searchStart, searchEnd, out captured);
    public static string ArrestStringEx_Ansi(string source, char searchStart, char searchEnd, out string captured)
        => ArrestBetween(source, searchStart, searchEnd, out captured);
    private static string ArrestBetween(string source, char open, char close, out string captured)
    {
        captured = string.Empty;
        int start = source.IndexOf(open);
        if (start < 0) return source;
        int end = source.IndexOf(close, start + 1);
        if (end < 0) return source;
        captured = source[(start + 1)..end];
        return source[(end + 1)..];
    }

    public static string CombineDirFile(string sourceDir, string targetName)
    {
        if (sourceDir.Length == 0 || targetName.Length == 0) return sourceDir + targetName;
        return sourceDir.EndsWith('\\') ? sourceDir + targetName : sourceDir + "\\" + targetName;
    }

    public static bool CompareLStr(string source, string target, int count) =>
        count > 0 && source.Length >= count && target.Length >= count &&
        string.Compare(source, 0, target, 0, count, true, CultureInfo.InvariantCulture) == 0;
    public static bool CompareBackLStr(string source, string target, int count) =>
        count > 0 && source.Length >= count && target.Length >= count &&
        string.Compare(source, source.Length - count, target, target.Length - count, count, true, CultureInfo.InvariantCulture) == 0;
    public static bool CompareBuffer(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, int length) =>
        length <= 0 || first.Length >= length && second.Length >= length && first[..length].SequenceEqual(second[..length]);

    // This helper uses the original Delphi 1-based string position.
    public static bool IsInB(string source, int position, string target)
    {
        if (position < 1 || source.Length < position + target.Length) return false;
        return source.AsSpan(position - 1, target.Length).Equals(target.AsSpan(), StringComparison.OrdinalIgnoreCase);
    }
    public static bool IsInRect(int x, int y, TLRect rect) => x >= rect.Left && x <= rect.Right && y >= rect.Top && y <= rect.Bottom;
    public static bool IsInRect(int x, int y, System.Drawing.Rectangle rect) => x >= rect.Left && x <= rect.Right && y >= rect.Top && y <= rect.Bottom;
    public static bool IsEnglish(char c) => c is >= 'A' and <= 'Z' or >= 'a' and <= 'z';
    public static bool IsEngNumeric(char c) => IsEnglish(c) || c is >= '0' and <= '9';
    public static bool IsStringNumber(string value) => value.All(c => c is >= '0' and <= '9');
    public static bool IsNumber(string value) => value.Length > 0 && (value[0] == '-' ? value[1..].All(char.IsAsciiDigit) : value.All(char.IsAsciiDigit));
    public static bool IsFloatNumeric(string value) => double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out _);
    public static bool IsUniformStr(string source, char ch) => !source.Contains(ch);
    public static bool IsVarNumber(string value) => CompareLStr(value, "HUMAN", 5) || CompareLStr(value, "GUILD", 5) || CompareLStr(value, "GLOBAL", 6);

    public static int GetSpaceCount(string value) => value.Count(c => c == ' ');
    public static string RemoveSpace(string value) => value.Replace(" ", string.Empty, StringComparison.Ordinal);
    public static int KillFirstSpace(ref string value)
    {
        int i = 0;
        while (i < value.Length && value[i] == ' ') i++;
        // Delphi's loop only assigns Str after finding a non-space character.
        // An all-space string therefore stays unchanged and returns the
        // initialized result (zero).
        if (i < value.Length)
        {
            value = value[i..];
            return i;
        }
        return 0;
    }
    public static void KillGabageSpace(ref string value)
    {
        if (value.Any(c => c != ' ')) value = value.Trim(' ');
    }
    public static string GetFirstWord(string value, out string word, out int frontSpace)
    {
        frontSpace = value.TakeWhile(c => c == ' ').Count();
        string rest = value[frontSpace..];
        int end = rest.IndexOf(' ');
        if (end < 0) { word = rest; return string.Empty; }
        word = rest[..end];
        return rest[end..];
    }

    public static int HexToIntEx(string value) => HexToInt(value.Length == 0 ? string.Empty : value[1..]);
    public static int HexToInt(string value)
    {
        uint result = 0;
        foreach (char c in value)
        {
            int digit = c is >= '0' and <= '9' ? c - '0' : c is >= 'A' and <= 'F' ? c - 'A' + 10 : c is >= 'a' and <= 'f' ? c - 'a' + 10 : 0;
            result = unchecked(result * 16 + (uint)digit);
        }
        return unchecked((int)result);
    }
    public static int Str_ToInt(string value, int defaultValue)
    {
        if (value.Length == 0 || !(char.IsAsciiDigit(value[0]) || value[0] is '+' or '-')) return defaultValue;
        // Delphi parses through Int64 and assigns to LongInt with range
        // checking disabled, so a successful Int64 parse narrows modulo 2^32.
        return long.TryParse(value, NumberStyles.Integer, CultureInfo.CurrentCulture, out long parsed)
            ? unchecked((int)parsed) : defaultValue;
    }
    public static DateTime Str_ToDate(string value) => string.IsNullOrWhiteSpace(value) ? DateTime.Today : DateTime.Parse(value, CultureInfo.CurrentCulture).Date;
    public static DateTime Str_ToTime(string value) => string.IsNullOrWhiteSpace(value) ? DateTime.Now : DateTime.Today.Add(TimeSpan.Parse(value, CultureInfo.CurrentCulture));
    public static double Str_ToFloat(string value) => double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out double parsed) ? parsed : 0;
    public static string FloatToString(double value) => FloatToStrFixFmt(value, 5, 2);
    public static string FloatToStrFixFmt(double value, int precision, int digits)
    {
        string s = value.ToString("G15", CultureInfo.CurrentCulture);
        string sep = CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator;
        int decimalAt = s.IndexOf(sep, StringComparison.Ordinal);
        if (decimalAt < 0) return s.Length > precision ? s[..Math.Max(0, precision)] : s;
        var result = new StringBuilder();
        int beforeCount = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (i == decimalAt)
            {
                result.Append(sep);
                for (int j = decimalAt + sep.Length, emitted = 0; j < s.Length && emitted < digits; j++, emitted++) result.Append(s[j]);
                break;
            }
            if (beforeCount < precision) result.Append(s[i]);
            beforeCount++;
        }
        return result.ToString();
    }
    public static string IntToStr2(int value) => value < 10 ? "0" + value.ToString(CultureInfo.InvariantCulture) : value.ToString(CultureInfo.InvariantCulture);
    public static string IntToStrFill(int value, int length, char fill) => new string(fill, Math.Max(0, length - value.ToString(CultureInfo.InvariantCulture).Length)) + value.ToString(CultureInfo.InvariantCulture);

    public static bool IsIPaddr(string value)
    {
        if (value.Length == 0) return false;
        string[] nodes = value.Split('.');
        return nodes.Length == 4 && nodes.All(n => TryDelphiInt(n, out int octet) && octet is >= 0 and <= 255);
    }
    private static bool TryDelphiInt(string value, out int parsed)
    {
        if (value.StartsWith('$'))
            return int.TryParse(value.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out parsed);
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.CurrentCulture, out parsed);
    }
    public static TLRect GetStrToCoords(string value)
    {
        var fields = new int[4];
        for (int i = 0; i < fields.Length; i++) { value = GetValidStr3(value, out string token, ',', ' '); fields[i] = Str_ToInt(token, 0); }
        return new(fields[0], fields[1], fields[2], fields[3]);
    }

    public static string SkipStr(string source, params char[] skips)
    {
        int i = 0;
        while (i < source.Length && skips.Contains(source[i])) i++;
        return source[i..];
    }
    public static string ReplaceChar(string source, char from, char to) => source.Replace(from, to);
    public static int TagCount(string source, char tag) => source.Count(c => c == tag);
    public static string CatchString(string source, char cap, out string caught)
    {
        caught = string.Empty;
        if (source.Length < 2) return source;
        if (source[0] == cap && source.Length > 1 && source[1] == cap) source = source[1..];
        int first = source.IndexOf(cap);
        if (first < 0) return source;
        int second = source.IndexOf(cap, first + 1);
        if (second < 0) return source;
        caught = source[(first + 1)..second];
        return source[(second + 1)..];
    }
    public static string DivString(string source, char cap, out string selected)
    {
        int i = source.IndexOf(cap);
        if (i < 0) { selected = source; return string.Empty; }
        selected = source[..i]; return source[(i + 1)..];
    }
    public static string DivTailString(string source, char cap, out string selected)
    {
        int i = source.LastIndexOf(cap);
        if (i < 0) { selected = string.Empty; return source; }
        selected = source[(i + 1)..]; return source[..i];
    }
    public static int SPos(string substring, string source)
    {
        int index = source.IndexOf(substring, StringComparison.Ordinal);
        return index < 0 ? -1 : index + 1;
    }
    public static int NumCopy(string source)
    {
        int i = 0; while (i < source.Length && char.IsAsciiDigit(source[i])) i++;
        return Str_ToInt(source[..i], 0);
    }
    public static string GetMonDay(DateTime? now = null) => (now ?? DateTime.Today).ToString("yyyyMMdd", CultureInfo.InvariantCulture);

    public static string BoolToStr(bool value) => value ? "TRUE" : "FALSE";
    public static string BoolToStr2(bool value) => value ? "1" : "0";
    public static string BooleanToStr(bool value) => value ? "是" : "否";
    public static string BoolToIntStr(bool value) => value ? "1" : "0";
    public static string BoolToCStr(bool value) => BooleanToStr(value);
    public static int BoolToInt(bool value) => value ? 1 : 0;
    public static bool StrToBool(string value) => Str_ToInt(value, 0) != 0;
    public static int GetDayCount(DateTime maxDate, DateTime minDate) => Math.Max((maxDate.Date - minDate.Date).Days, 0);
    public static int GetCodeMsgSize(double x) => Math.Floor(x) < x ? unchecked((int)Math.Truncate(x) + 1) : (int)Math.Truncate(x);
    public static string IntToSex(byte value) => value switch { 0 => "男", 1 => "女", _ => "未知" };
    public static string IntToJob(byte value) => value switch { 0 => "战士", 1 => "法师", 2 => "道士", _ => "未知" };
    public static int MakeHumanFeature(byte raceImage, byte dress, byte weapon, byte hair) =>
        unchecked((raceImage | (weapon << 8)) | ((hair | (dress << 8)) << 16));
    public static int MakeMonsterFeature(byte raceImage, byte weapon, ushort appearance) =>
        unchecked((raceImage | (weapon << 8)) | (appearance << 16));
    public static int _MIN(int a, int b) => Math.Min(a, b);
    public static int _MAX(int a, int b) => Math.Max(a, b);
    public static uint _MinLong(uint a, uint b) => Math.Min(a, b);
    public static uint _MaxLong(uint a, uint b) => Math.Max(a, b);

    public static int GetDefColorByName(string name)
    {
        string key = name.ToUpperInvariant();
        return ColorNames.FirstOrDefault(x => x.Name == key).Varl;
    }
    public static int GetULMarkerType(string name)
    {
        TyNameTable found = LiMarkerNames.FirstOrDefault(x => x.Name == name.ToUpperInvariant());
        return LiMarkerNames.Any(x => x.Name == name.ToUpperInvariant()) ? found.Varl : 1;
    }
    public static int GetDefines(string name)
    {
        TyNameTable found = PreDefineNames.FirstOrDefault(x => x.Name == name.ToUpperInvariant());
        return PreDefineNames.Any(x => x.Name == name.ToUpperInvariant()) ? found.Varl : -1;
    }
    public static int ColorIndexToTColor(byte index)
    {
        ReadOnlySpan<int> palette =
        [
            0x000000, 0x000080, 0x008000, 0x008080, 0x800000, 0x800080, 0x808000, 0xC0C0C0,
            0x978055, 0xC8B99D, 0x73737B, 0x29292D, 0x52525A, 0x5A5A63, 0x393942, 0x18181D,
            0x101018, 0x181829, 0x080810, 0x7179F2, 0x5F67E1, 0x5A5AFF, 0x3131FF, 0x525AD6,
            0x001094, 0x182994, 0x000839, 0x001073, 0x0018B5, 0x5263BD, 0x101842, 0x99AAFF,
            0x00105A, 0x293973, 0x314AA5, 0x737B94, 0x3152BD, 0x102152, 0x18317B, 0x10182D,
            0x314A8C, 0x002994, 0x0031BD, 0x5273C6, 0x18316B, 0x426BC6, 0x004ACE, 0x3963A5,
            0x18315A, 0x00102A, 0x000815, 0x00183A, 0x000008, 0x000029, 0x00004A, 0x00009D,
            0x0000DC, 0x0000DE, 0x0000FB, 0x52739C, 0x4A6B94, 0x294A73, 0x183152, 0x184A8C,
            0x114488, 0x00214A, 0x101821, 0x5A94D6, 0x216BC6, 0x006BEF, 0x0077FF, 0x8494A5,
            0x213142, 0x081018, 0x081829, 0x001021, 0x182939, 0x39638C, 0x102942, 0x18426B,
            0x184A7B, 0x004A94, 0x7B848C, 0x5A636B, 0x39424A, 0x182129, 0x293946, 0x94A5B5,
            0x5A6B7B, 0x94B1CE, 0x738CA5, 0x5A738C, 0x7394B5, 0x73A5D6, 0x4AA5EF, 0x8CC6EF,
            0x42637B, 0x39566B, 0x5A94BD, 0x003963, 0xADC6D6, 0x294252, 0x186394, 0xADD6EF,
            0x638CA5, 0x4A5A63, 0x7BA5BD, 0x18425A, 0x318CBD, 0x293135, 0x638494, 0x4A6B7B,
            0x5A8CA5, 0x294A5A, 0x397B9C, 0x103142, 0x21ADEF, 0x001018, 0x002129, 0x006B9C,
            0x5A8494, 0x184252, 0x295A6B, 0x21637B, 0x217B9C, 0x00A5DE, 0x39525A, 0x102931,
            0x7BBDCE, 0x395A63, 0x4A8494, 0x29A5C6, 0x189C10, 0x4A8C42, 0x428C31, 0x299410,
            0x101808, 0x181808, 0x102908, 0x294218, 0xADB5A5, 0x73736B, 0x292918, 0x4A4218,
            0x4A4231, 0xDEC663, 0xFFDD44, 0xEFD68C, 0x396B73, 0x39DEF7, 0x8CEFF7, 0x00E7F7,
            0x5A6B6B, 0xA58C5A, 0xEFB539, 0xCE9C4A, 0xB58431, 0x6B5231, 0xD6DEDE, 0xB5BDBD,
            0x848C8C, 0xDEF7F7, 0x180800, 0x391808, 0x291008, 0x001808, 0x002908, 0xA55200,
            0xDE7B00, 0x4A2910, 0x6B3910, 0x8C5210, 0xA55A21, 0x5A3110, 0x844210, 0x845231,
            0x312118, 0x7B5A4A, 0xA56B52, 0x633929, 0xDE4A10, 0x212929, 0x394A4A, 0x182929,
            0x294A4A, 0x427B7B, 0x4A9C9C, 0x295A5A, 0x144242, 0x003939, 0x005959, 0x2C35CA,
            0x21736B, 0x003129, 0x103931, 0x183931, 0x004A42, 0x186352, 0x29735A, 0x184A31,
            0x002118, 0x003118, 0x103918, 0x4A8463, 0x4ABD6B, 0x4AB563, 0x4ABD63, 0x4A9C5A,
            0x398C4A, 0x4AC663, 0x4AD663, 0x4A8452, 0x297331, 0x5AC663, 0x4ABD52, 0x00FF10,
            0x182918, 0x4A884A, 0x4AE74A, 0x005A00, 0x008800, 0x009400, 0x00DE00, 0x00EE00,
            0x00FB00, 0x945A4A, 0xB57363, 0xD68C7B, 0xD67B6B, 0xFF8877, 0xCEC6C6, 0x9C9494,
            0xC6949C, 0x393131, 0x841829, 0x840018, 0x52424A, 0x7B4252, 0x735A63, 0xF7B5CE,
            0x9C7B8C, 0xCC2277, 0xFFAADD, 0x2AB4F0, 0x9F00DF, 0xB317E3, 0xF0FBFF, 0xA4A0A0,
            0x808080, 0x0000FF, 0x00FF00, 0x00FFFF, 0xFF0000, 0xFF00FF, 0xFFFF00, 0xFFFFFF
        ];
        return index < palette.Length ? palette[index] : 0;
    }

    public static long FileSize(string fileName) => File.Exists(fileName) ? new FileInfo(fileName).Length : -1;
    public static bool FileCopy(string source, string destination) => CopyFile(source, destination, 2048);
    public static bool FileCopyEx(string source, string destination) => CopyFile(source, destination, 512000);
    private static bool CopyFile(string source, string destination, int bufferSize)
    {
        if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase) || !File.Exists(source)) return false;
        try
        {
            using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, bufferSize, FileOptions.SequentialScan);
            using var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize, FileOptions.SequentialScan);
            input.CopyTo(output, bufferSize);
            output.Close();
            File.SetLastWriteTime(destination, File.GetLastWriteTime(source));
            try { File.SetAttributes(destination, File.GetAttributes(source)); } catch { }
            return true;
        }
        catch { return false; }
    }
    public static void GetDirList(string path, System.Collections.Generic.List<(string Name, int DosTime)> list)
    {
        foreach (string entry in Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(path) is { Length: > 0 } d ? d : ".", Path.GetFileName(path)))
        {
            var info = Directory.Exists(entry) ? (FileSystemInfo)new DirectoryInfo(entry) : new FileInfo(entry);
            list.Add((Path.GetFileName(entry), ToDosDateTime(info.LastWriteTime)));
        }
    }
    public static int GetFileDate(string path) => File.Exists(path) || Directory.Exists(path) ? ToDosDateTime(File.GetLastWriteTime(path)) : 0;
    private static int ToDosDateTime(DateTime value) =>
        ((value.Year - 1980) << 25) | (value.Month << 21) | (value.Day << 16) | (value.Hour << 11) | (value.Minute << 5) | (value.Second / 2);

    // Pointer APIs are byte-preserving Unicode-char buffer operations. The
    // caller must provide sufficient writable storage and valid native addresses.
    public static void MemPCopy(char* destination, string source)
    {
        for (int i = 0; i < source.Length; i++) destination[i] = source[i];
    }
    public static void MemCpy(char* destination, char* source, int count)
    {
        if (count <= 0) return;
        Buffer.MemoryCopy(source, destination, count * sizeof(char), count * sizeof(char));
    }
    public static void MemCpy(IntPtr destination, IntPtr source, int byteCount)
    {
        if (byteCount > 0) Buffer.MemoryCopy((void*)source, (void*)destination, byteCount, byteCount);
    }
    public static void memcpy2(IntPtr targetAddress, IntPtr sourceAddress, int count) => MemCpy(targetAddress, sourceAddress, count);
    public static void memset(char* buffer, char value, int count) { for (int i = 0; i < count; i++) buffer[i] = value; }
    public static void PCharSet(char* buffer, int count, char value) => memset(buffer, value, count);
    public static void DisPoseAndNil<T>(ref T? value) where T : class, IDisposable
    {
        T? owned = value;
        value = null;
        owned?.Dispose();
    }
    public static void Str256PCopy(char* dest, string source) => Str_PCopyEx(dest, source, 255);
    public static int Str_PCopy(char* dest, string source) => Str_PCopyEx(dest, source, source.Length);
    public static int Str_PCopyEx(char* dest, string source, int bufferLength)
    {
        int length = Math.Min(source.Length, Math.Max(bufferLength, 0));
        source.AsSpan(0, length).CopyTo(new Span<char>(dest, length));
        dest[length] = '\0';
        return length;
    }
    public static string _StrPas(char* source)
    {
        if (source == null) return string.Empty;
        int length = 0; while (source[length] != '\0') length++;
        return new string(source, 0, length);
    }
    public static void ShlStr(char* source, int count)
    {
        int len = 0; while (source[len] != '\0') len++;
        while (count-- > 0 && len > 0) { for (int i = 0; i < len - 1; i++) source[i] = source[i + 1]; source[--len] = '\0'; }
    }
    public static void ShrStr(char* source, int count)
    {
        int len = 0; while (source[len] != '\0') len++;
        while (count-- > 0) { for (int i = len; i >= 0; i--) source[i + 1] = source[i]; source[0] = '\0'; len++; }
    }
    public static IntPtr InString(string value)
    {
        int bytes = Encoding.Unicode.GetByteCount(value);
        IntPtr ptr = Marshal.AllocHGlobal(sizeof(int) + bytes + sizeof(char));
        Marshal.WriteInt32(ptr, value.Length + 1);
        char* chars = (char*)((byte*)ptr + sizeof(int));
        value.AsSpan().CopyTo(new Span<char>(chars, value.Length));
        chars[value.Length] = '\0';
        return ptr;
    }
    public static string OutString(IntPtr data)
    {
        if (data == IntPtr.Zero) return string.Empty;
        int length = Marshal.ReadInt32(data);
        try { return length <= 1 ? string.Empty : new string((char*)((byte*)data + sizeof(int)), 0, length - 1); }
        finally { Marshal.FreeHGlobal(data); }
    }
    public static void SafeFillChar(ref byte[] value, int count, byte fill)
    {
        if (count < 0 || count > value.Length) throw new ArgumentOutOfRangeException(nameof(count));
        Array.Fill(value, fill, 0, count);
    }
    public static void SafeFillChar(ref byte[] value, int count, char fill)
    {
        if (count < 0 || count > value.Length) throw new ArgumentOutOfRangeException(nameof(count));
        Array.Fill(value, unchecked((byte)fill), 0, count);
    }
    public static void SafeFillChar(Span<byte> value, int count, byte fill)
    {
        if (count < 0 || count > value.Length) throw new ArgumentOutOfRangeException(nameof(count));
        value[..count].Fill(fill);
    }
    public static void SafeFillChar(Span<byte> value, int count, char fill) => SafeFillChar(value, count, unchecked((byte)fill));
    public static void SafeFillChar<T>(ref T value, int count, byte fill) where T : unmanaged
    {
        int size = sizeof(T);
        if (count < 0 || count > size) throw new ArgumentOutOfRangeException(nameof(count));
        fixed (T* address = &value)
        {
            Span<byte> bytes = new(address, size);
            bytes[..count].Fill(fill);
        }
    }
    public static void SafeFillChar<T>(ref T value, int count, char fill) where T : unmanaged => SafeFillChar(ref value, count, unchecked((byte)fill));
    public static TLRect LRect(int left, int top, int right, int bottom) => new(left, top, right, bottom);

    public static string Trim_R(string value) => value.TrimEnd(' ');
    public static string TrimEx(string value) => TrimLeftEx(TrimRightEx(value));
    public static string TrimLeftEx(string value)
    {
        int i = 0; while (i < value.Length && (value[i] <= ' ' || value[i] > '\u00FF')) i++;
        return value[i..];
    }
    public static string TrimRightEx(string value)
    {
        int i = value.Length; while (i > 0 && (value[i - 1] <= ' ' || value[i - 1] > '\u00FF')) i--;
        return value[..i];
    }
    public static bool IsEqualFont(System.Drawing.Font source, System.Drawing.Font target) =>
        source.Name == target.Name && source.Size == target.Size && source.Style == target.Style;
    public static string CutHalfCode(string value)
    {
        var result = new StringBuilder(value.Length);
        for (int i = 0; i < value.Length; i++)
        {
            if (value[i] <= 127) result.Append(value[i]);
            else if (i + 1 < value.Length && value[i + 1] > 127) { result.Append(value[i]).Append(value[++i]); }
        }
        return result.ToString();
    }
    public static string ConvertToShortName(Func<string, int> textWidth, string source, int wantedWidth)
    {
        if (source.Length <= 3 || textWidth(source) <= wantedWidth) return source;
        for (int i = 1; i <= source.Length; i++)
        {
            string candidate = source[..(source.Length - i)] + "..";
            if (textWidth(candidate) < wantedWidth - 4) return CutHalfCode(candidate);
        }
        return CutHalfCode(source[..Math.Min(2, source.Length)]) + "..";
    }
    public static int TagCount(ReadOnlySpan<char> source, char tag)
    {
        int count = 0; foreach (char c in source) if (c == tag) count++; return count;
    }
    public static int Str_ToDateTimeDos(DateTime value) => ToDosDateTime(value);

    // Drawing methods were thin wrappers around VCL/GDI handles. Adapters use
    // these delegates instead of pretending a System.Drawing object is a Delphi
    // TCanvas. The original native drawing path remains Windows-only.
    public static void DrawTileImage(Action<int, int> drawTile, int left, int top, int right, int bottom, int tileWidth, int tileHeight)
    {
        if (tileWidth <= 0 || tileHeight <= 0) return;
        for (int y = top; y < bottom; y += tileHeight)
            for (int x = left; x < right; x += tileWidth) drawTile(x, y);
    }
    public static void TiledImage(Action<int, int> drawTile, TLRect rect, int tileWidth, int tileHeight) =>
        DrawTileImage(drawTile, rect.Left, rect.Top, rect.Right, rect.Bottom, tileWidth, tileHeight);
    public static void ClearWindow(Action<TLRect, int> clear, int left, int top, int right, int bottom, int color) => clear(new TLRect(0, 0, right - left, bottom - top), color);
    public static void DrawTileImage(Action<int, int, int, int> drawTile, TLRect rectangle, int tileWidth, int tileHeight)
    {
        if (tileWidth <= 0 || tileHeight <= 0) return;
        for (int y = rectangle.Top; y < rectangle.Bottom; y += tileHeight)
            for (int x = rectangle.Left; x < rectangle.Right; x += tileWidth)
                drawTile(x, y, Math.Min(tileWidth, rectangle.Right - x), Math.Min(tileHeight, rectangle.Bottom - y));
    }

    public static string CreateMask(char* source, int targetPosition) => CreateMask(_StrPas(source), targetPosition);
    public static string GetValueFromMask(char* source, string mask) => GetValueFromMask(_StrPas(source), mask);
    public static string CreateMask(string source, int targetPosition)
    {
        bool inNumericRun = false;
        int digitCount = 0;
        for (int i = 0; i < source.Length; i++)
        {
            char c = source[i];
            if (c == ' ') continue;
            if (char.IsAsciiDigit(c))
            {
                if (!inNumericRun) { inNumericRun = true; digitCount = 0; }
                digitCount++;
            }
            else if (inNumericRun && !IsNumericContinuation(source, i)) inNumericRun = false;
            if (inNumericRun && i >= targetPosition) return "%" + digitCount.ToString(CultureInfo.InvariantCulture);
        }
        return string.Empty;
    }
    public static string GetValueFromMask(string source, string mask)
    {
        if (mask.Length == 0) mask = "%1";
        int target = Str_ToInt(mask.Length > 1 ? mask[1..] : string.Empty, 1);
        if (target <= 0) target = 1;
        int run = 0;
        for (int i = 0; i < source.Length;)
        {
            if (!char.IsAsciiDigit(source[i])) { i++; continue; }
            run++;
            int start = i++;
            while (i < source.Length && (char.IsAsciiDigit(source[i]) || IsNumericContinuation(source, i))) i++;
            if (run == target) return source[start..i].TrimEnd('.', '+', '-', 'E', 'e');
        }
        return string.Empty;
    }
    private static bool IsNumericContinuation(string source, int index)
    {
        char c = source[index];
        if (c is '.' or 'E' or 'e') return index > 0 && index + 1 < source.Length && char.IsAsciiDigit(source[index - 1]) &&
            (char.IsAsciiDigit(source[index + 1]) || (c is 'E' or 'e' && index + 2 < source.Length && source[index + 1] == '+' && char.IsAsciiDigit(source[index + 2])));
        if (c is '+' or '-') return index > 1 && index + 1 < source.Length && source[index - 1] is 'E' or 'e' && char.IsAsciiDigit(source[index + 1]);
        return false;
    }
    public static void SpliteBitmap(IntPtr dc, int x, int y, System.Drawing.Bitmap bitmap, int transparencyColor) =>
        throw new PlatformNotSupportedException("SpliteBitmap depends on Win32 compatible DC and raster operations; integrate through the Windows renderer adapter.");
    public static void DrawingGhost(System.Drawing.Rectangle rect) =>
        throw new PlatformNotSupportedException("DrawingGhost toggles a desktop XOR focus rectangle through Win32 GDI.");
    public static int CountGarbage(Func<string, int> textWidth, string source, int targetWidth)
    {
        int trailingSpaces = source.Length - source.TrimEnd(' ').Length;
        int destWidth = textWidth(source) - trailingSpaces;
        return targetWidth - destWidth + trailingSpaces * textWidth(" ");
    }

    public static string sub_49ADB8(int position, string message, string source, string replacement)
    {
        int start = position > 0 ? position - 1 : message.IndexOf(source, StringComparison.Ordinal);
        if (start < 0) return message;
        int remove = position > 0 ? source.Length : source.Length;
        return message[..start] + replacement + message[Math.Min(message.Length, start + remove)..];
    }
}
