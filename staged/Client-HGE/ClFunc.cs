using System;
using System.Globalization;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// C# port of the deterministic helpers from Client-HGE/ClFunc.pas.
/// Inventory operations depend on the original client globals and Delphi record
/// types (ClMain, MShare, SDK and Grobal2); those need a separate state-model
/// port before they can be moved here without changing behavior.
/// </summary>
public static class ClFunc
{
    public const int DR_0 = 0, DR_1 = 1, DR_2 = 2, DR_3 = 3;
    public const int DR_4 = 4, DR_5 = 5, DR_6 = 6, DR_7 = 7;
    public const int DR_8 = 8, DR_9 = 9, DR_10 = 10, DR_11 = 11;
    public const int DR_12 = 12, DR_13 = 13, DR_14 = 14, DR_15 = 15;

    public const int DR_UP = 0, DR_UPRIGHT = 1, DR_RIGHT = 2, DR_DOWNRIGHT = 3;
    public const int DR_DOWN = 4, DR_DOWNLEFT = 5, DR_LEFT = 6, DR_UPLEFT = 7;

    public const int U_DRESS = 0, U_WEAPON = 1, U_RIGHTHAND = 2, U_NECKLACE = 3;
    public const int U_HELMET = 4, U_ARMRINGL = 5, U_ARMRINGR = 6, U_RINGL = 7;
    public const int U_RINGR = 8, U_BUJUK = 9, U_BELT = 10, U_BOOTS = 11;
    public const int U_CHARM = 12, U_HAT = 13, U_DRUM = 14, U_HORSE = 15;
    public const int U_SHIELD = 16, U_JADE = 17, U_FASHIONDRESS = 18, U_FASHIONWEAPON = 19;
    public const int U_FASHIONNECKLACE = 20, U_FASHIONHELMET = 21;
    public const int U_FASHIONARMRINGL = 22, U_FASHIONARMRINGR = 23;
    public const int U_FASHIONRINGL = 24, U_FASHIONRINGR = 25;
    public const int U_FASHIONRIGHTHAND = 26, U_FASHIONBELT = 27;
    public const int U_FASHIONBOOTS = 28, U_FASHIONCHARM = 29;

    /// <summary>
    /// Comparison fields consumed by the Delphi CheckItemNeed/CompareItem
    /// routines. The integration port should map TClientItem.S into this view.
    /// </summary>
    public sealed record ItemProfile(
        string Name,
        uint NeedLevel = 0,
        int Need = 0,
        int Weight = 0,
        int Dc1 = 0, int Dc2 = 0,
        int Mc1 = 0, int Mc2 = 0,
        int Sc1 = 0, int Sc2 = 0,
        int Ac1 = 0, int Ac2 = 0);

    public readonly record struct CharacterRequirements(
        int Level,
        int Dc2,
        int Mc2,
        int Sc2,
        int CreditPoint,
        int ReLevel,
        int Job);

    private const int VkKeyPressed = 0x80;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetKeyboardState(byte[] keyState);

    /// <summary>Matches Delphi's Str + ' ' followed by padding to the requested width.</summary>
    public static string Fmstr(string str, int len)
    {
        str ??= string.Empty;
        return str + new string(' ', Math.Max(1, len - str.Length));
    }

    /// <summary>Formats the unsigned 32-bit game currency value with groups of three digits.</summary>
    public static string GetGoldStr(uint gold) => gold.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>Validates the same 11-character numeric mobile-number shape as the Delphi client.</summary>
    public static bool IsMobileNumber(string? num)
    {
        string source = num ?? string.Empty;
        string trimmed = source.Trim();
        return trimmed.Length == 11 && source.Length > 0 && source[0] == '1' && long.TryParse(source, NumberStyles.Integer,
            CultureInfo.InvariantCulture, out long value) && value != 0;
    }

    /// <summary>Evaluates Delphi item requirement codes against the player's current attributes.</summary>
    public static bool CheckItemNeed(ItemProfile item, CharacterRequirements player)
    {
        ArgumentNullException.ThrowIfNull(item);
        int low = (int)(item.NeedLevel & 0xffff);
        int high = (int)(item.NeedLevel >> 16);
        int needLevel = unchecked((int)item.NeedLevel);
        return item.Need switch
        {
            0 or 18 or 22 => player.Level >= needLevel,
            14 => player.Level == needLevel,
            1 or 19 or 23 => player.Dc2 >= needLevel,
            2 or 20 or 24 => player.Mc2 >= needLevel,
            3 or 21 or 25 => player.Sc2 >= needLevel,
            4 => player.ReLevel >= needLevel,
            40 => player.ReLevel >= low && player.Level >= high,
            41 => player.ReLevel >= low && player.Dc2 >= high,
            42 => player.ReLevel >= low && player.Mc2 >= high,
            43 => player.ReLevel >= low && player.Sc2 >= high,
            44 => player.ReLevel >= low && player.CreditPoint >= high,
            5 => player.CreditPoint >= needLevel,
            50 => player.Level >= low && player.CreditPoint >= high,
            51 => player.Dc2 >= low && player.CreditPoint >= high,
            52 => player.Mc2 >= low && player.CreditPoint >= high,
            53 => player.Sc2 >= low && player.CreditPoint >= high,
            10 => player.Job == low && player.Level >= high,
            11 => player.Job == low && player.Dc2 >= high,
            12 => player.Job == low && player.Mc2 >= high,
            13 => player.Job == low && player.Sc2 >= high,
            _ => false
        };
    }

    /// <summary>Applies the original quick comparison modes and job-specific item-stat ordering.</summary>
    public static bool CompareItem(ItemProfile bagItem, ItemProfile useItem, byte job, int compareMode)
    {
        ArgumentNullException.ThrowIfNull(bagItem);
        ArgumentNullException.ThrowIfNull(useItem);
        if (useItem.Name.Length == 0) return true;
        if (compareMode == 1) return bagItem.NeedLevel > useItem.NeedLevel;
        if (compareMode == 2) return bagItem.Weight > useItem.Weight;

        int bagMain1 = job == 0 ? bagItem.Dc1 : job == 1 ? bagItem.Mc1 : bagItem.Sc1;
        int bagMain2 = job == 0 ? bagItem.Dc2 : job == 1 ? bagItem.Mc2 : bagItem.Sc2;
        int useMain1 = job == 0 ? useItem.Dc1 : job == 1 ? useItem.Mc1 : useItem.Sc1;
        int useMain2 = job == 0 ? useItem.Dc2 : job == 1 ? useItem.Mc2 : useItem.Sc2;

        bool betterMain = bagMain2 > useMain2 ||
                          (bagMain1 == useMain1 && bagMain2 > useMain2) ||
                          (bagMain1 > useMain1 && bagMain2 == useMain2) ||
                          (bagMain1 > useMain1 && bagMain2 > useMain2);
        if (betterMain) return true;

        // Preserve the source's job-zero AC comparison, which requires an exact
        // match in both main-stat components before AC can decide the result.
        return bagMain1 == useMain1 && bagMain2 == useMain2 &&
               ((bagItem.Ac1 == useItem.Ac1 && bagItem.Ac2 > useItem.Ac2) ||
                (bagItem.Ac1 > useItem.Ac1 && (job == 0
                    ? bagItem.Ac2 >= useItem.Ac2
                    : bagItem.Ac2 == useItem.Ac2 || bagItem.Ac2 > useItem.Ac2)));
    }

    public static int GetDistance(int sx, int sy, int dx, int dy) => Math.Max(Math.Abs(sx - dx), Math.Abs(sy - dy));

    public static void GetNextPosXY(byte dir, ref int x, ref int y) => OffsetDirection(dir, 1, ref x, ref y);

    /// <summary>Uses the client-configured two/three-tile run step.</summary>
    public static void GetNextRunXY(byte dir, bool ridingHorse, bool horseRun3Grid, ref int x, ref int y) =>
        OffsetDirection(dir, ridingHorse && horseRun3Grid ? 3 : 2, ref x, ref y);

    public static void GetNextHorseRunXY(byte dir, ref int x, ref int y) => OffsetDirection(dir, 3, ref x, ref y);

    private static void OffsetDirection(int dir, int step, ref int x, ref int y)
    {
        switch (dir)
        {
            case DR_UP: y -= step; break;
            case DR_UPRIGHT: x += step; y -= step; break;
            case DR_RIGHT: x += step; break;
            case DR_DOWNRIGHT: x += step; y += step; break;
            case DR_DOWN: y += step; break;
            case DR_DOWNLEFT: x -= step; y += step; break;
            case DR_LEFT: x -= step; break;
            case DR_UPLEFT: x -= step; y -= step; break;
        }
    }

    public static byte GetNextDirection(int sx, int sy, int dx, int dy)
    {
        // The Delphi source compares coordinates directly. Subtracting first can
        // overflow for distant Int32 coordinates and reverse the resulting direction.
        int flagX = sx < dx ? 1 : sx == dx ? 0 : -1;
        int flagY = sy < dy ? 1 : sy == dy ? 0 : -1;
        // Delphi compiles integer overflow checks off by default. Keep both the
        // subtraction and Abs(Int32.MinValue) behavior in that unchecked domain.
        if (AbsUnchecked(unchecked(sy - dy)) > 2 && sx >= unchecked(dx - 1) && sx <= unchecked(dx + 1)) flagX = 0;
        if (AbsUnchecked(unchecked(sx - dx)) > 2 && sy > unchecked(dy - 1) && sy <= unchecked(dy + 1)) flagY = 0;
        return (byte)((flagX, flagY) switch
        {
            (0, -1) => DR_UP,
            (1, -1) => DR_UPRIGHT,
            (1, 0) => DR_RIGHT,
            (1, 1) => DR_DOWNRIGHT,
            (0, 1) => DR_DOWN,
            (-1, 1) => DR_DOWNLEFT,
            (-1, 0) => DR_LEFT,
            (-1, -1) => DR_UPLEFT,
            _ => DR_DOWN
        });
    }

    private static int AbsUnchecked(int value) => value < 0 ? unchecked(-value) : value;

    public static int GetBack(int dir) => dir switch
    {
        DR_UP => DR_DOWN, DR_DOWN => DR_UP, DR_LEFT => DR_RIGHT, DR_RIGHT => DR_LEFT,
        DR_UPLEFT => DR_DOWNRIGHT, DR_UPRIGHT => DR_DOWNLEFT,
        DR_DOWNLEFT => DR_UPRIGHT, DR_DOWNRIGHT => DR_UPLEFT, _ => DR_UP
    };

    public static void GetBackPosition(int sx, int sy, int dir, out int newX, out int newY)
    {
        newX = sx; newY = sy;
        switch (dir)
        {
            case DR_UP: newY++; break;
            case DR_DOWN: newY--; break;
            case DR_LEFT: newX++; break;
            case DR_RIGHT: newX--; break;
            case DR_UPLEFT: newX++; newY++; break;
            case DR_UPRIGHT: newX--; newY++; break;
            case DR_DOWNLEFT: newX++; newY--; break;
            case DR_DOWNRIGHT: newX--; newY--; break;
        }
    }

    public static void GetFrontPosition(int sx, int sy, int dir, out int newX, out int newY) =>
        GetFrontPosition(sx, sy, dir, 1, out newX, out newY);

    public static void GetFrontPosition(int sx, int sy, int dir, int flag, out int newX, out int newY)
    {
        newX = sx; newY = sy;
        switch (dir)
        {
            case DR_UP: newY -= flag; break;
            case DR_DOWN: newY += flag; break;
            case DR_LEFT: newX -= flag; break;
            case DR_RIGHT: newX += flag; break;
            case DR_UPLEFT: newX -= flag; newY -= flag; break;
            case DR_UPRIGHT: newX += flag; newY -= flag; break;
            case DR_DOWNLEFT: newX -= flag; newY += flag; break;
            case DR_DOWNRIGHT: newX += flag; newY += flag; break;
        }
    }

    public static int GetFlyDirection(int sx, int sy, int targetX, int targetY)
    {
        double fx = targetX - sx, fy = targetY - sy;
        if (fx == 0) return fy < 0 ? DR_UP : DR_DOWN;
        if (fy == 0) return fx < 0 ? DR_LEFT : DR_RIGHT;
        if (fx > 0 && fy < 0) return -fy > fx * 2.5 ? DR_UP : -fy < fx / 3 ? DR_RIGHT : DR_UPRIGHT;
        if (fx > 0 && fy > 0) return fy < fx / 3 ? DR_RIGHT : fy > fx * 2.5 ? DR_DOWN : DR_DOWNRIGHT;
        if (fx < 0 && fy > 0) return fy < -fx / 3 ? DR_LEFT : fy > -fx * 2.5 ? DR_DOWN : DR_DOWNLEFT;
        if (fx < 0 && fy < 0) return -fy > -fx * 2.5 ? DR_UP : -fy < -fx / 3 ? DR_LEFT : DR_UPLEFT;
        return DR_DOWN;
    }

    public static int GetFlyDirection16(int sx, int sy, int targetX, int targetY)
    {
        double fx = targetX - sx, fy = targetY - sy;
        if (fx == 0) return fy < 0 ? 0 : 8;
        if (fy == 0) return fx < 0 ? 12 : 4;
        if (fx > 0 && fy < 0)
        {
            int result = 4;
            if (-fy > fx / 4) result = 3;
            if (-fy > fx / 1.9) result = 2;
            if (-fy > fx * 1.4) result = 1;
            if (-fy > fx * 4) result = 0;
            return result;
        }
        if (fx > 0 && fy > 0)
        {
            int result = 4;
            if (fy > fx / 4) result = 5;
            if (fy > fx / 1.9) result = 6;
            if (fy > fx * 1.4) result = 7;
            if (fy > fx * 4) result = 8;
            return result;
        }
        if (fx < 0 && fy > 0)
        {
            int result = 12;
            if (fy > -fx / 4) result = 11;
            if (fy > -fx / 1.9) result = 10;
            if (fy > -fx * 1.4) result = 9;
            if (fy > -fx * 4) result = 8;
            return result;
        }
        if (fx < 0 && fy < 0)
        {
            int result = 12;
            if (-fy > -fx / 4) result = 13;
            if (-fy > -fx / 1.9) result = 14;
            if (-fy > -fx * 1.4) result = 15;
            if (-fy > -fx * 4) result = 0;
            return result;
        }
        return 0;
    }

    public static int PrivDir(int dir) => dir - 1 < 0 ? 7 : dir - 1;
    public static int NextDir(int dir) => dir + 1 > 7 ? 0 : dir + 1;

    /// <summary>
    /// Maps a standard item mode to the equipment slot. clientVersion follows
    /// Common.pas TClientUIType order: cv176=0, cv185=1, cvHero=2, cvSerial=3,
    /// cvMirSequel=4, cvMirs=5, cvMirReturn=6. Newer client enum values also qualify.
    /// </summary>
    public static int GetTakeOnPosition(int stdMode, int shape, int clientVersion)
    {
        _ = shape; // Source unit accepts Shape but does not inspect it.
        return stdMode switch
        {
            5 or 6 => U_WEAPON,
            10 or 11 => U_DRESS,
            15 => U_HELMET,
            19 or 20 or 21 => U_NECKLACE,
            22 or 23 => U_RINGL,
            24 or 26 => U_ARMRINGR,
            29 or 30 => U_RIGHTHAND,
            25 or 51 or 96 or 97 => clientVersion > 0 ? U_BUJUK : U_ARMRINGL,
            52 or 62 => clientVersion > 0 ? U_BOOTS : -1,
            7 or 53 or 63 or 94 => clientVersion > 0 ? U_CHARM : U_ARMRINGL,
            54 or 64 => clientVersion > 0 ? U_BELT : -1,
            16 => U_HAT,
            65 => U_DRUM,
            28 => clientVersion > 0 ? U_HORSE : -1,
            12 => U_SHIELD,
            66 or 67 => U_FASHIONDRESS,
            68 or 69 => U_FASHIONWEAPON,
            75 or 76 or 77 => U_FASHIONNECKLACE,
            78 => U_FASHIONHELMET,
            79 or 80 => U_FASHIONARMRINGL,
            81 or 82 => U_FASHIONRINGL,
            83 => U_FASHIONRIGHTHAND,
            84 or 85 => U_FASHIONBELT,
            86 or 87 => U_FASHIONBOOTS,
            88 or 89 => U_FASHIONCHARM,
            90 => U_JADE,
            _ => -1
        };
    }

    public static bool IsKeyPressed(byte key)
    {
        byte[] state = new byte[256];
        return OperatingSystem.IsWindows() && GetKeyboardState(state) && (state[key] & VkKeyPressed) != 0;
    }

    /// <summary>Minimal adapter for the original THGEFont.TextOut rendering calls.</summary>
    public interface IHgeFont
    {
        void TextOut(int x, int y, string text, int color, int effect, byte alpha);
    }

    public static void BoldTextOut(IHgeFont font, int x, int y, string text, int foreground,
        int background = 0, byte alpha = 255)
    {
        ArgumentNullException.ThrowIfNull(font);
        font.TextOut(x - 1, y, text, background, 2, alpha);
        font.TextOut(x + 1, y, text, background, 2, alpha);
        font.TextOut(x, y - 1, text, background, 2, alpha);
        font.TextOut(x, y + 1, text, background, 2, alpha);
        font.TextOut(x, y, text, foreground, 2, alpha);
    }

    public static void BoldTextOutEx(IHgeFont font, int x, int y, string text, int foreground,
        int background = 0, byte alpha = 255)
    {
        ArgumentNullException.ThrowIfNull(font);
        font.TextOut(x, y, text, background, 2, alpha);
        font.TextOut(x, y, text, foreground, 2, alpha);
    }
}
