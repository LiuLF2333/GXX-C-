using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.ClientHge.GameConfig.Common;

/// <summary>
/// C# port of the client configuration helpers in ConfigShare.pas. Inventory state and the
/// unbind-item table belong to the game client; they are supplied by <see cref="IConfigShareContext"/>
/// so this unit does not duplicate or guess the still-Delphi-owned runtime globals.
/// </summary>
public static class ConfigShare
{
    public static string g_sPlugServerName = "";
    public static string g_sPlugUserName = "";
    public static ShortcutKey[] g_ShortcutKeys = new ShortcutKey[16];
    public const string CONFIGFILE = @"Config\%s.%s.set";
    public const string BOSSCONFIGFILE = @"Config\%s.%s.Boss.set";
    public const string GJMONCONFIGFILE = @"Config\%s.%s.GjMon.set";
    public const string GJNAGICCONFIGFILE1 = @"Config\%s.%s.GjMagic1.set";
    public const string GJNAGICCONFIGFILE2 = @"Config\%s.%s.GjMagic2.set";
    public const string GJNAGICCONFIGFILE3 = @"Config\%s.%s.GjMagic3.set";
    public const string MAGIC_ICONS_INI_FILE = @"Config\%s.%s.MagicIcons";
    public const string NOTESFILE = @"Config\%s.%s.notes";

    /// <summary>Formats virtual-key codes using the same key labels and modifier precedence as Delphi.</summary>
    public static string GetKeyDownStr(ushort key, ShiftState shift, bool includeFunctionKeys = false)
    {
        var functionKey = key is >= 0x70 and <= 0x7B;
        var eligible = key != 0x12 && key != 0x11 && key != 0x10 && key != 0x09 && key != 0x91 &&
            ((key is >= 48 and <= 57) || (key is >= 65 and <= 90) || (key is >= 96 and <= 105) ||
             (functionKey && includeFunctionKeys) || (key is >= 186 and <= 222));

        string prefix = "";
        if (eligible)
        {
            if (shift.HasFlag(ShiftState.Shift)) prefix = "Shift+";
            else if (shift.HasFlag(ShiftState.Alt)) prefix = "Alt+";
            else if (shift.HasFlag(ShiftState.Ctrl)) prefix = "Ctrl+";
            else if (shift.HasFlag(ShiftState.Left)) prefix = "Left+";
            else if (shift.HasFlag(ShiftState.Right)) prefix = "Right+";
            else if (shift.HasFlag(ShiftState.Middle)) prefix = "Middle+";
            else if (shift.HasFlag(ShiftState.Double)) prefix = "Double+";
        }
        return prefix + GetKey(key);
    }

    private static string GetKey(ushort key)
    {
        if ((key is >= 48 and <= 57) || (key is >= 65 and <= 90) || (key is >= 96 and <= 105))
            return ((char)key).ToString();
        if (key == 9) return "Tab";
        if (key == 0x91) return "Scroll";
        if (key is >= 0x70 and <= 0x7B) return "F" + (key - 0x6F).ToString();
        return key switch
        {
            186 => ";", 187 => "=", 188 => ",", 189 => "-", 190 => ".", 191 => "/", 192 => "`",
            219 => "[", 220 => "\\", 221 => "]", 222 => ((char)27).ToString(),
            8 => "退格", 13 => "Enter", 32 => "空格", 33 => "PageUp", 34 => "PageDown",
            35 => "End", 36 => "Home", 45 => "Insert", 46 => "Delete", _ => ""
        };
    }

    public static int FindBagItemName(IConfigShareContext c, string itemName) => FindByName(c.HumanItems, 0, c.GetMaxBagCount(), itemName);
    public static int FindHeroBagItemName(IConfigShareContext c, string itemName) => FindByName(c.HeroItems, 0, c.HeroItems.Count, itemName);

    public static int FindHumBindHPItemIndex(IConfigShareContext c) => FindHumanBind(c, UnbindType.Hp, null);
    public static int FindHumBindHPItemIndex(IConfigShareContext c, string itemName) => FindHumanBind(c, UnbindType.Hp, itemName);
    public static int FindHeroBindHPItemIndex(IConfigShareContext c) => FindHeroBind(c, UnbindType.Hp, null);
    public static int FindHeroBindHPItemIndex(IConfigShareContext c, string itemName) => FindHeroBind(c, UnbindType.Hp, itemName);
    public static int FindHumBindMPItemIndex(IConfigShareContext c) => FindHumanBind(c, UnbindType.Mp, null);
    public static int FindHumBindMPItemIndex(IConfigShareContext c, string itemName) => FindHumanBind(c, UnbindType.Mp, itemName);
    public static int FindHeroBindMPItemIndex(IConfigShareContext c) => FindHeroBind(c, UnbindType.Mp, null);
    public static int FindHeroBindMPItemIndex(IConfigShareContext c, string itemName) => FindHeroBind(c, UnbindType.Mp, itemName);
    public static int FindHumBindSpecialItemIndex(IConfigShareContext c) => FindHumanBind(c, UnbindType.Special, null);
    public static int FindHumBindSpecialItemIndex(IConfigShareContext c, string itemName) => FindHumanBind(c, UnbindType.Special, itemName);
    public static int FindHeroBindSpecialItemIndex(IConfigShareContext c) => FindHeroBind(c, UnbindType.Special, null);
    public static int FindHeroBindSpecialItemIndex(IConfigShareContext c, string itemName) => FindHeroBind(c, UnbindType.Special, itemName);

    public static int FindHumUnBindHPItemIndex(IConfigShareContext c) => FindHumanUnbound(c, UnboundKind.Hp, null, false);
    public static int FindHumUnBindHPItemIndex(IConfigShareContext c, string itemName, bool onEqualName = false) => FindHumanUnbound(c, UnboundKind.Hp, itemName, onEqualName);
    public static int FindHeroUnBindHPItemIndex(IConfigShareContext c) => FindHeroUnbound(c, UnboundKind.Hp, null);
    public static int FindHeroUnBindHPItemIndex(IConfigShareContext c, string itemName) => FindHeroUnbound(c, UnboundKind.Hp, itemName);
    public static int FindHumUnBindSpecialItemIndex(IConfigShareContext c) => FindHumanUnbound(c, UnboundKind.Special, null, false);
    public static int FindHumUnBindSpecialItemIndex(IConfigShareContext c, string itemName, bool onEqualName = false) => FindHumanUnbound(c, UnboundKind.Special, itemName, onEqualName);
    public static int FindHeroUnBindSpecialItemIndex(IConfigShareContext c) => FindHeroUnbound(c, UnboundKind.Special, null);
    public static int FindHeroUnBindSpecialItemIndex(IConfigShareContext c, string itemName) => FindHeroUnbound(c, UnboundKind.Special, itemName);
    public static int FindHumUnBindMPItemIndex(IConfigShareContext c) => FindHumanUnbound(c, UnboundKind.Mp, null, false);
    public static int FindHumUnBindMPItemIndex(IConfigShareContext c, string itemName, bool onEqualName = false) => FindHumanUnbound(c, UnboundKind.Mp, itemName, onEqualName);
    public static int FindHeroUnBindMPItemIndex(IConfigShareContext c) => FindHeroUnbound(c, UnboundKind.Mp, null);
    public static int FindHeroUnBindMPItemIndex(IConfigShareContext c, string itemName) => FindHeroUnbound(c, UnboundKind.Mp, itemName);

    public static int FindHumUnBindBookItemIndex(IConfigShareContext c, string itemName) => FindHumanBook(c, itemName);
    public static int FindHumBindBookItemIndex(IConfigShareContext c, string itemName) => FindHumanBind(c, null, itemName);
    public static int FindHumBindItemIndex(IConfigShareContext c, string itemName) => FindHumanBind(c, null, itemName);
    public static int FindHeroBindItemIndex(IConfigShareContext c, string itemName) => FindHeroBind(c, null, itemName);

    public static int FindHumHPItemIndex(IConfigShareContext c) => FirstPositive(FindHumUnBindHPItemIndex(c), () => FindHumBindHPItemIndex(c));
    public static int FindHumHPItemIndex(IConfigShareContext c, string itemName, bool onEqualName = false) => FirstPositive(FindHumUnBindHPItemIndex(c, itemName, onEqualName), () => FindHumBindHPItemIndex(c, itemName));
    public static int FindHumMPItemIndex(IConfigShareContext c) => FirstPositive(FindHumUnBindMPItemIndex(c), () => FindHumBindMPItemIndex(c));
    // The original composite MP lookup passes the default OnEqualName=False even though its
    // overload accepts the parameter; preserve that source behavior.
    public static int FindHumMPItemIndex(IConfigShareContext c, string itemName, bool onEqualName = false) => FirstPositive(FindHumUnBindMPItemIndex(c, itemName), () => FindHumBindMPItemIndex(c, itemName));
    public static int FindHeroHPItemIndex(IConfigShareContext c) => FirstPositive(FindHeroUnBindHPItemIndex(c), () => FindHeroBindHPItemIndex(c));
    public static int FindHeroHPItemIndex(IConfigShareContext c, string itemName) => FirstPositive(FindHeroUnBindHPItemIndex(c, itemName), () => FindHeroBindHPItemIndex(c, itemName));
    public static int FindHeroMPItemIndex(IConfigShareContext c) => FirstPositive(FindHeroUnBindMPItemIndex(c), () => FindHeroBindMPItemIndex(c));
    public static int FindHeroMPItemIndex(IConfigShareContext c, string itemName) => FirstPositive(FindHeroUnBindMPItemIndex(c, itemName), () => FindHeroBindMPItemIndex(c, itemName));
    public static int FindHumSpecialItemIndex(IConfigShareContext c) => FirstPositive(FindHumUnBindSpecialItemIndex(c), () => FindHumBindSpecialItemIndex(c));
    public static int FindHumSpecialItemIndex(IConfigShareContext c, string itemName, bool onEqualName = false) => FirstPositive(FindHumUnBindSpecialItemIndex(c, itemName, onEqualName), () => FindHumBindSpecialItemIndex(c, itemName));
    public static int FindHeroSpecialItemIndex(IConfigShareContext c) => FirstPositive(FindHeroUnBindSpecialItemIndex(c), () => FindHeroBindSpecialItemIndex(c));
    public static int FindHeroSpecialItemIndex(IConfigShareContext c, string itemName) => FirstPositive(FindHeroUnBindSpecialItemIndex(c, itemName), () => FindHeroBindSpecialItemIndex(c, itemName));
    public static int FindHumBookItemIndex(IConfigShareContext c, string itemName) => FirstPositive(FindHumanBook(c, itemName), () => FindHumBindBookItemIndex(c, itemName));

    private static int FindHumanBind(IConfigShareContext c, UnbindType? type, string? itemName)
    {
        if (c.HumanUnusedItemCount <= 6) return -1;
        int start = 6, end = Math.Min(c.GetMaxBagCount(), c.HumanItems.Count);
        if (itemName is null)
        {
            for (int i = start; i < end; i++)
            {
                var item = c.HumanItems[i];
                if (!IsScrollCandidate(item, requireUnreserved: true)) continue;
                foreach (var entry in c.UnbindItems)
                    if ((!type.HasValue || entry.Type == type.Value) && item.Shape == entry.Shape) return i;
            }
            return -1;
        }
        foreach (var entry in c.UnbindItems)
        {
            if (!Eq(entry.ItemName, itemName)) continue;
            for (int i = start; i < end; i++)
            {
                var item = c.HumanItems[i];
                if (!IsScrollCandidate(item, requireUnreserved: type == UnbindType.Hp) || item.Shape != entry.Shape) continue;
                if (!type.HasValue || entry.Type == type.Value) return i;
            }
            return -1;
        }
        return -1;
    }

    private static int FindHeroBind(IConfigShareContext c, UnbindType? type, string? itemName)
    {
        if (!c.HasHero || c.HeroBagCapacity - c.HeroBagItemCount < 6) return -1;
        if (itemName is null)
        {
            for (int i = 0; i < c.HeroItems.Count; i++)
            {
                var item = c.HeroItems[i];
                if (!IsScrollCandidate(item, requireUnreserved: false)) continue;
                foreach (var entry in c.UnbindItems)
                    if ((!type.HasValue || entry.Type == type.Value) && item.Shape == entry.Shape) return i;
            }
            return -1;
        }
        foreach (var entry in c.UnbindItems)
        {
            if (!Eq(entry.ItemName, itemName)) continue;
            for (int i = 0; i < c.HeroItems.Count; i++)
            {
                var item = c.HeroItems[i];
                if (IsScrollCandidate(item, requireUnreserved: false) && item.Shape == entry.Shape &&
                    (!type.HasValue || entry.Type == type.Value)) return i;
            }
            return -1;
        }
        return -1;
    }

    private static bool IsScrollCandidate(ClientItem item, bool requireUnreserved) =>
        !string.IsNullOrEmpty(item.Name) && item.StdMode == 31 && !ExcludedScrollShape(item.Shape) && (!requireUnreserved || item.Reserved == 0);

    private static bool ExcludedScrollShape(int shape) => shape is 0 or 1 or (>= 15 and <= 51);

    private static int FindHumanUnbound(IConfigShareContext c, UnboundKind kind, string? itemName, bool onEqualName)
    {
        int end = Math.Min(c.GetMaxBagCount(), c.HumanItems.Count);
        // Delphi searches the non-equipment portion (slot 6 onwards) first, then slots 0..5.
        int result = FindHumanRange(c.HumanItems, 6, end, kind, itemName, onEqualName, humanBagRange: true);
        return result >= 0 ? result : FindHumanRange(c.HumanItems, 0, Math.Min(6, end), kind, itemName, onEqualName, humanBagRange: false);
    }

    private static int FindHumanRange(IReadOnlyList<ClientItem> bag, int start, int end, UnboundKind kind, string? name, bool onEqualName, bool humanBagRange)
    {
        for (int i = start; i < end; i++)
        {
            var x = bag[i];
            if (name is null && string.IsNullOrEmpty(x.Name)) continue;
            if (name is not null && !Eq(x.Name, name)) continue;
            if (name is not null && onEqualName) return i;
            if (MatchesUnbound(x, kind, allowShapeOneHp: humanBagRange)) return i;
        }
        return -1;
    }

    private static int FindHeroUnbound(IConfigShareContext c, UnboundKind kind, string? itemName)
    {
        for (int i = 0; i < c.HeroItems.Count; i++)
        {
            var x = c.HeroItems[i];
            if (string.IsNullOrEmpty(x.Name) || (itemName is not null && !Eq(x.Name, itemName))) continue;
            if (MatchesUnbound(x, kind)) return i;
        }
        return -1;
    }

    private static bool MatchesUnbound(ClientItem x, UnboundKind kind, bool allowShapeOneHp = false) => x.StdMode == 0 && kind switch
    {
        UnboundKind.Hp => (x.Shape == 0 || (allowShapeOneHp && x.Shape == 1)) && x.Ac1 > 0 && x.Mac1 == 0,
        UnboundKind.Mp => x.Shape == 0 && x.Ac1 == 0 && x.Mac1 > 0,
        UnboundKind.Special => x.Shape > 0 && x.Ac1 > 0 && x.Mac1 > 0,
        _ => false
    };

    private static int FindHumanBook(IConfigShareContext c, string itemName)
    {
        int end = Math.Min(c.GetMaxBagCount(), c.HumanItems.Count);
        int index = FindByName(c.HumanItems, 6, end, itemName);
        return index >= 0 ? index : FindByName(c.HumanItems, 0, Math.Min(6, end), itemName);
    }

    private static int FindByName(IReadOnlyList<ClientItem> bag, int start, int end, string name)
    {
        for (int i = start; i < end; i++)
            if (!string.IsNullOrEmpty(bag[i].Name) && Eq(bag[i].Name, name)) return i;
        return -1;
    }

    private static bool Eq(string? left, string? right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    private static int FirstPositive(int value, Func<int> next) => value >= 0 ? value : next();

    private enum UnboundKind { Hp, Mp, Special }
}

[Flags]
public enum ShiftState { None = 0, Shift = 1, Alt = 2, Ctrl = 4, Left = 8, Right = 16, Middle = 32, Double = 64 }
public enum UnbindType { Unknown = 0, Hp = 1, Mp = 2, Special = 3, Book = 4, Poison = 5, Bujuk = 6 }
public sealed record ClientItem(string Name, int StdMode, int Shape, int Reserved, int Ac1, int Mac1);
public sealed record UnbindItem(string ItemName, int StdMode, int Shape, UnbindType Type, int Count = 0);

/// <summary>Adapter for MShare/Grobal2 inventory globals and hero state used by ConfigShare.pas.</summary>
public interface IConfigShareContext
{
    IReadOnlyList<ClientItem> HumanItems { get; }
    IReadOnlyList<ClientItem> HeroItems { get; }
    IReadOnlyList<UnbindItem> UnbindItems { get; }
    int HumanUnusedItemCount { get; }
    int HeroBagItemCount { get; }
    int HeroBagCapacity { get; }
    bool HasHero { get; }
    int GetMaxBagCount();
}

public struct ShortcutKey
{
    public bool Use;
    public ushort Key;
    public ShiftState Shift;
}
