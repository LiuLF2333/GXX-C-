// C# migration of M2Engine/Forms/GameCommand.pas.
// The original VCL/VirtualTreeView dialog edits fields in the shared command table and
// persists the same Command/Permission INI keys. Host adapters keep that table and INI store external.
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

public sealed class GameCommandSetting
{
    private string _command = string.Empty;

    public string Command
    {
        get => _command;
        set => _command = GameCommandTextPolicy.FitShortString(value);
    }

    public int PermissionMin { get; set; }
    public int PermissionMax { get; set; } = 10;
}

internal static class GameCommandTextPolicy
{
    internal const int CommandCapacityBytes = 25;

    internal static Encoding DefaultAnsiEncoding { get; } = CreateDefaultAnsiEncoding();

    internal static string Trim(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return start == 0 && end == value.Length ? value : value.Substring(start, end - start);
    }

    internal static string FitShortString(string? value, Encoding? ansiEncoding = null)
    {
        string text = value ?? string.Empty;
        // Delphi _UStrToString limits SourceLen to MaxLen UTF-16 units before conversion.
        ReadOnlySpan<char> source = text.AsSpan(0, Math.Min(text.Length, CommandCapacityBytes));
        if (source.IsEmpty) return string.Empty;

        Encoding encoding = ansiEncoding ?? DefaultAnsiEncoding;
        byte[] bytes;
        int byteCount;
        if (ansiEncoding is null && OperatingSystem.IsWindows() && encoding.CodePage > 0 &&
            TryEncodeWindowsAnsi(source.ToString(), encoding.CodePage, out byte[] nativeBytes))
        {
            bytes = nativeBytes;
            byteCount = bytes.Length;
        }
        else
        {
            bytes = new byte[encoding.GetMaxByteCount(source.Length)];
            byteCount = encoding.GetBytes(source, bytes);
        }
        int length = Math.Min(byteCount, CommandCapacityBytes);
        return encoding.GetString(bytes, 0, length);
    }

    private static bool TryEncodeWindowsAnsi(string text, int codePage, out byte[] bytes)
    {
        uint nativeCodePage = checked((uint)codePage);
        int required = WideCharToMultiByte(nativeCodePage, 0, text, text.Length, null, 0, IntPtr.Zero, IntPtr.Zero);
        if (required <= 0)
        {
            bytes = Array.Empty<byte>();
            return false;
        }

        bytes = new byte[required];
        int written = WideCharToMultiByte(nativeCodePage, 0, text, text.Length, bytes, bytes.Length, IntPtr.Zero, IntPtr.Zero);
        return written == required;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int WideCharToMultiByte(
        uint codePage,
        uint flags,
        string wideChars,
        int wideCharCount,
        [Out] byte[]? multiBytes,
        int multiByteCount,
        IntPtr defaultChar,
        IntPtr usedDefaultChar);

    // Delphi SysUtils.StrToIntDef -> Val -> _ValLong.
    internal static int StrToIntDef(string? value, int defaultValue)
    {
        ReadOnlySpan<char> numeric = (value ?? string.Empty).AsSpan();
        while (!numeric.IsEmpty && numeric[0] == ' ') numeric = numeric[1..];
        if (numeric.IsEmpty) return defaultValue;

        bool negative = false;
        if (numeric[0] is '+' or '-')
        {
            negative = numeric[0] == '-';
            numeric = numeric[1..];
            if (numeric.IsEmpty) return defaultValue;
        }

        bool hexadecimal;
        if (numeric[0] == '$')
        {
            numeric = numeric[1..];
            hexadecimal = true;
        }
        else if (numeric.Length >= 2 && numeric[0] == '0' && numeric[1] is 'x' or 'X')
        {
            numeric = numeric[2..];
            hexadecimal = true;
        }
        else if (numeric[0] is 'x' or 'X')
        {
            numeric = numeric[1..];
            hexadecimal = true;
        }
        else
        {
            hexadecimal = false;
        }

        if (hexadecimal)
        {
            if (!TryParseDelphiHex(numeric, out uint bits))
                return defaultValue;
            int signedBits = unchecked((int)bits);
            return negative ? unchecked(-signedBits) : signedBits;
        }

        if (!TryParseDelphiDecimal(numeric, negative, out int decimalValue))
            return defaultValue;
        return decimalValue;
    }

    private static bool TryParseDelphiHex(ReadOnlySpan<char> digits, out uint bits)
    {
        bits = 0;
        if (digits.IsEmpty) return false;

        bool hasDigit = false;
        foreach (char ch in digits)
        {
            if (ch == '\0' && hasDigit) return true;
            int digit;
            if (ch is >= '0' and <= '9') digit = ch - '0';
            else if (ch is >= 'A' and <= 'F') digit = ch - 'A' + 10;
            else if (ch is >= 'a' and <= 'f') digit = ch - 'a' + 10;
            else return false;

            if (bits > 0x0FFFFFFFu) return false;
            bits = unchecked((bits << 4) + (uint)digit);
            hasDigit = true;
        }
        return hasDigit;
    }

    private static bool TryParseDelphiDecimal(ReadOnlySpan<char> digits, bool negative, out int value)
    {
        value = 0;
        if (digits.IsEmpty) return false;

        ulong limit = negative ? 0x80000000UL : int.MaxValue;
        ulong magnitude = 0;
        bool hasDigit = false;
        foreach (char ch in digits)
        {
            if (ch == '\0' && hasDigit) break;
            if (ch is < '0' or > '9') return false;
            uint digit = (uint)(ch - '0');
            if (magnitude > (limit - digit) / 10) return false;
            magnitude = magnitude * 10 + digit;
            hasDigit = true;
        }
        if (!hasDigit) return false;

        value = negative ? unchecked((int)-(long)magnitude) : (int)magnitude;
        return true;
    }

    private static Encoding CreateDefaultAnsiEncoding()
    {
        if (!OperatingSystem.IsWindows())
            return Encoding.Latin1;

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(0,
            EncoderFallback.ReplacementFallback,
            DecoderFallback.ReplacementFallback);
    }
}

internal sealed class GameCommandSpinEdit : NumericUpDown
{
    internal GameCommandSpinEdit()
    {
        Minimum = 0;
        Maximum = 10;
        SetIntegerValue(10);
    }

    [AllowNull]
    public override string Text
    {
        get => base.Text;
        set
        {
            ChangingText = true;
            base.Text = value;
        }
    }

    public override void UpButton()
    {
        if (ReadOnly) return;
        SetIntegerValue(unchecked(GetDelphiValue() + 1));
    }

    public override void DownButton()
    {
        if (ReadOnly) return;
        SetIntegerValue(unchecked(GetDelphiValue() - 1));
    }

    internal int GetDelphiValue() => GameCommandTextPolicy.StrToIntDef(Text, 0);

    internal void SetIntegerValue(int value)
    {
        int checkedValue = CheckValue(value);
        base.Value = checkedValue;
        Text = checkedValue.ToString(CultureInfo.InvariantCulture);
    }

    internal void CommitEditText()
    {
        if (Text.Length == 0)
        {
            SetIntegerValue((int)Minimum);
            return;
        }

        int value = GetDelphiValue();
        int checkedValue = CheckValue(value);
        if (checkedValue != value)
            Text = checkedValue.ToString(CultureInfo.InvariantCulture);
    }

    protected override void OnTextBoxTextChanged(object? source, EventArgs e)
    {
        base.OnTextBoxTextChanged(source, e);
        // TSpinEditEx keeps raw edit text until Value is read or the control exits.
        UserEdit = false;
    }

    protected override void OnTextBoxLostFocus(object? source, EventArgs e)
    {
        CommitEditText();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        CommitEditText();
        base.OnLostFocus(e);
    }

    protected override void OnTextBoxKeyPress(object? source, KeyPressEventArgs e)
    {
        OnKeyPress(e);
        if (e.Handled) return;

        char key = e.KeyChar;
        string decimalSeparator = CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator;
        bool valid = (key is >= '0' and <= '9')
            || key is '+' or '-'
            || (key < '\u0020' && key != '\r')
            || (decimalSeparator.Length == 1 && key == decimalSeparator[0]);
        if (!valid) e.Handled = true;
    }

    protected override void ValidateEditText()
    {
        CommitEditText();
    }

    private int CheckValue(int value)
    {
        if (Maximum != Minimum)
        {
            if (value < Minimum) return (int)Minimum;
            if (value > Maximum) return (int)Maximum;
        }
        return value;
    }
}

public interface IGameCommandSettingsStore
{
    void WriteString(string section, string key, string value);
    void WriteInteger(string section, string key, int value);
}

public interface IGameCommandHost
{
    IDictionary<string, GameCommandSetting> Commands { get; }
    IGameCommandSettingsStore Configuration { get; }
}

public sealed record GameCommandRow(string Field, string Group, string Parameters, string Description, bool SupportsPermission);

public sealed class GameCommandForm : Form
{
    private readonly IGameCommandHost _host;
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly Dictionary<string, DataGridView> _grids = new();
    private readonly Dictionary<string, TextBox> _names = new();
    private readonly Dictionary<string, GameCommandSpinEdit> _permissions = new();
    private readonly Dictionary<string, Label> _descriptions = new();
    private readonly Dictionary<string, Label> _formats = new();
    private readonly Dictionary<string, Button> _applyButtons = new();
    private readonly Dictionary<string, Button> _saveButtons = new();
    private bool _suppressChange;

    private static readonly GameCommandRow[] UserRows =
    [
        new("PRVMSG", "聊天及信息", "人物名称", "禁止指定人物发的私聊信息", false),
        new("ALLOWMSG", "聊天及信息", "", "禁止别人向自己发私聊信息", false),
        new("LETSHOUT", "聊天及信息", "", "禁止接收组队聊天信息", false),
        new("BANGUILDCHAT", "聊天及信息", "", "禁止接收行会聊天信息", false),
        new("BANNATIONCHAT", "聊天及信息", "", "禁止接收国家聊天信息", false),
        new("PUBLICCHAT", "聊天及信息", "", "禁止公聊", false),
        new("CRYCHAT", "聊天及信息", "", "禁止喊话", false),
        new("LETTRADE", "其他开关", "", "禁止交易物品", false),
        new("LETCHALLENGE", "其他开关", "", "禁止挑战", false),
        new("LETNATION", "其他开关", "", "允许加入国家", false),
        new("LETGUILD", "行会相关", "", "允许加入行会", false),
        new("AUTHALLY", "行会相关", "", "允许行会进入联盟", false),
        new("AUTH", "行会相关", "", "开始进行行会联盟", false),
        new("AUTHCANCEL", "行会相关", "", "取消行会联盟关系", false),
        new("ENDGUILD", "行会相关", "", "退出当前所加入的行会", false),
        new("ALLOWGROUPCALL", "传送相关", "", "允许记忆传送", false),
        new("ALLOWMASTERRECALL", "传送相关", "", "允许师徒传送", false),
        new("ALLOWDEARRCALL", "传送相关", "", "允许夫妻传送", false),
        new("AllowGuildReCall", "传送相关", "", "允许行会传送", false),
        new("USERMOVE", "传送相关", "X Y", "传送到某坐标(需佩戴传送戒指)", false),
        new("DEARRECALL", "传送相关", "", "夫妻对方传送到身边", false),
        new("MASTERECALL", "传送相关", "", "师父将徒弟召唤到身边", false),
        new("GROUPRECALLL", "传送相关", "", "将组队人员传送到身边（需佩戴记忆全套装备）", false),
        new("GUILDRECALLL", "传送相关", "", "将行会在线成员传送到身边（需要佩戴行会传送装备）", false),
        new("Data", "查询服务", "", "查看当前服务器日期时间", false),
        new("DEAR", "查询服务", "", "查询夫妻位置", false),
        new("MASTER", "查询服务", "", "查询师徒位置", false),
        new("SEARCHING", "查询服务", "人物名称", "探测人物所在位置（需要穿戴探测装备）", false),
        new("UNLOCK", "人物操作", "", "开启登陆锁", false),
        new("LOCKLOGON", "人物操作", "", "开启/关闭登陆锁", false),
        new("SETPASSWORD", "人物操作", "", "设置仓库密码", false),
        new("CHGPASSWORD", "人物操作", "", "修改仓库密码", false),
        new("UNPASSWORD", "人物操作", "", "清除仓库密码（先开锁再清除密码）", false),
        new("Lock", "人物操作", "", "将仓库锁上", false),
        new("UNLOCKSTORAGE", "人物操作", "", "仓库解锁", false),
        new("ATTACKMODE", "人物操作", "", "改变人物攻击模式", false),
        new("RESTHERO", "人物操作", "", "改变英雄状态（跟随/休息/攻击)", false),
        new("REST", "人物操作", "", "改变下属状态（休息/攻击)", false),
        new("DISABLEHORSEINVITE", "人物操作", "", "禁止邀请上马", false),
        new("TAKEONHORSE", "人物操作", "", "戴马牌后骑上马", false),
        new("TAKEOFHORSE", "人物操作", "", "从马上下来", false),
        new("OpenSellPlayer", "人物操作", "", "允许/禁止别人角色交易时向自己发出委托申请", false),
        new("SendTopChatBoardMsg", "人物操作", "", "千里传音，传音筒命令", false),
        new("MEMBERFUNCTION", "人物操作", "", "后台管理", false),
        new("MEMBERFUNCTIONEX", "人物操作", "", "军团", false),
    ];

    private static readonly GameCommandRow[] AdminRows =
    [
        new("GAMEMASTER", "人物状态操作", "", "进入/退出管理员模式(进入模式后不会受到任何角色攻击)", true),
        new("OBSERVER", "人物状态操作", "", "进入/退出隐身模式(进入模式后别人看不到自己)", true),
        new("SUEPRMAN", "人物状态操作", "", "进入/退出无敌模式(进入模式后人物不会死亡)", true),
        new("KICK", "人物状态操作", "人物名", "将指定人物踢下线", true),
        new("ReAlive", "人物状态操作", "人物名", "将指定人物复活", true),
        new("KILL", "人物状态操作", "人物名", "将人物或怪物杀死(杀怪物时需面对怪物)", true),
        new("CHANGEJOB", "人物调整", "人物名 职业(Warr/Wizard/Taos)", "调整人物的职业", true),
        new("CHANGEGENDER", "人物调整", "人物名 性别(男/女)", "调整人物的性别", true),
        new("HAIR", "人物调整", "人物名 发型", "调整人物的发型", true),
        new("ADJUESTLEVEL", "人物调整", "人物名 等级", "调整人物的等级", true),
        new("Level", "人物调整", "", "调整自己的等级", true),
        new("NGLevel", "人物调整", "人物名 内功等级", "调整人物的内功等级", true),
        new("RENEWLEVEL", "人物调整", "人物名 点数(为空则查看)", "调整/查看人物的转生等级", true),
        new("ADJUESTEXP", "人物调整", "人物名 经验值", "调整指定人物的经验值", true),
        new("SETPERMISSION", "人物调整", "人物名 权限等级(0-10)", "调整人物的权限等级(可升GM权限)", true),
        new("Attack", "人物调整", "攻击模式", "设置自己的攻击模式", false),
        new("HUNGER", "人物调整", "人物名 能量值", "调整人物的能量值", true),
        new("PKPOINT", "人物调整", "人物名", "查看人物的PK值", true),
        new("IncPkPoint", "人物调整", "人物名 点数", "增加人物的PK值", true),
        new("FREEPENALTY", "人物调整", "人物名", "清除人物的PK值，同时清零此人英雄的PK值", true),
        new("BonusPoint", "人物调整", "人物名 属性点数", "调整人物的属性点数", true),
        new("DELBONUSPOINT", "人物调整", "人物名", "删除人物的属性点数", true),
        new("RESTBONUSPOINT", "人物调整", "人物名", "将人物的属性点数重新分配", true),
        new("CLEARMISSION", "人物调整", "人物名", "清除人物的任务标志", true),
        new("CLRPASSWORD", "人物调整", "人物名", "清除人物仓库/登录密码", true),
        new("CHANGEDEARNAME", "人物调整", "人物名 配偶名称(如果为 无 则清除)", "更改人物的配偶名称", true),
        new("CHANGEMASTERNAME", "人物调整", "人物名 师徒名称(如果为 无 则清除)", "更改人物的师徒名称", true),
        new("DelUserShop", "人物调整", "人物名", "删除人物的个人商店", true),
        new("SetUserShopName", "人物调整", "人物名 新商店名称", "修改人物的个人商店名称", true),
        new("DelSellPlayer", "人物调整", "人物名", "下架出售的角色", true),
        new("DELGOLD", "人物调整", "人物名 数量", "减少人物金币数量", true),
        new("ADDGOLD", "人物调整", "人物名 数量", "增加人物金币数量", true),
        new("GAMEGOLD", "人物调整", "人物名 控制符(+ - =) 数量", "调整人物的游戏币数量", true),
        new("GAMEPOINT", "人物调整", "人物名 控制符(+ - =) 数量", "调整人物的游戏点数量", true),
        new("CHANGEGAMEDIAMOND", "人物调整", "物名 控制符(+,-,=) 数量", "调整金刚石数量", true),
        new("CHANGEGAMEGIRD", "人物调整", "物名 控制符(+,-,=) 数量", "调整灵符数量", true),
        new("CREDITPOINT", "人物调整", "人物名 控制符(+ - =) 点数", "调整人物的声望点数", true),
        new("LUCKYPOINT", "人物调整", "物名 控制符 幸运点数", "调整人物的幸运点数", true),
        new("CHANGEGAMEGLORY", "人物调整", "物名 控制符(+,-,=) 数量", "调整荣誉值数量", true),
        new("TRAININGSKILL", "人物技能", "人物名  技能名称 修炼等级(0-3)", "增加人物的技能", true),
        new("DELETESKILL", "人物技能", "人物名 技能名称(All)", "删除人物的技能，All代表删除全部技能", true),
        new("TRAINING", "人物技能", "人物名  技能名称 修炼等级(0-3)", "调整人物的技能等级", true),
        new("POSITIONMOVE", "人物移动/传送", "地图号 X Y", "移动到地图指定坐标(小于最大权限受受禁止传送地图列表限制)", true),
        new("Move", "人物移动/传送", "地图号", "移动到地图随机坐标(小于最大权限受受禁止传送地图列表限制)", true),
        new("TING", "人物移动/传送", "人物名", "随机传送人物", true),
        new("RECALL", "人物移动/传送", "人物名", "召唤人物到身边", true),
        new("SUPERTING", "人物移动/传送", "人物名 范围大小", "将指定人物身边范围内的人物随机传送", true),
        new("MAPMOVE", "人物移动/传送", "源地图号 目标地图号", "将整个地图中的人物移动到其它地图中", true),
        new("REGOTO", "人物移动/传送", "人物名", "跟踪人物", true),
        new("MAKE", "物品操作", "物品名称 数量", "制造物品/刷物品", true),
        new("GiveMine", "物品操作", "物品名称 数量 当前持久", "制造物品/刷物品", true),
        new("SMAKE", "物品操作", "参数详见使用说明", "调整自己身上的物品属性", true),
        new("REFINEWEAPON", "物品操作", "攻击力 魔法力 道术 准确度", "调整身上武器属性", true),
        new("DELETEITEM", "物品操作", "人物名 物品名称 数量", "删除人物身上指定的物品", true),
        new("MOB", "怪物/宝宝操作", "怪物名称 数量 等级 国家代码 同国家玩家是否攻击 不同国家怪物是否PK 怪物颜色", "在身边放置怪物/刷怪", true),
        new("RECALLMOB", "怪物/宝宝操作", "怪物名称 数量 召唤等级", "召唤怪物宝宝", true),
        new("Mission", "怪物/宝宝操作", "X  Y", "设置怪物的集中点(举行怪物攻城用)", true),
        new("MobPlace", "怪物/宝宝操作", "X  Y 怪物名称 怪物数量", "在当前地图指定XY放置怪物(先必须设置怪物的集中点，放置的怪物大刀守卫不会攻击这些怪物", true),
        new("CLEARMON", "怪物/宝宝操作", "地图号(* 为所有) 怪物名称(* 为所有) 掉物品(0,1)", "清除地图中的怪物", true),
        new("SPIRIT", "怪物/宝宝操作", "时间", "祈祷生效宝宝叛变", false),
        new("SPIRITSTOP", "怪物/宝宝操作", "", "祈祷叛变已停止", false),
        new("LoyaltyPoint", "怪物/宝宝操作", "", "调整英雄忠诚度(调整点数/100，有效点数0-10000)", true),
        new("Map", "地图操作", "", "显示当前所在地图相关信息", true),
        new("SHOWMAPMODE", "地图操作", "", "显示地图模式", false),
        new("SetMapMode", "地图操作", "地图号 模式", "设置地图模式", false),
        new("MOBCOUNT", "地图操作", "地图号", "查看地图中怪物数量", true),
        new("HUMANLOCAL", "地图操作", "地图号", "查询人物IP所在地区(需加载IP地区查询插件)", true),
        new("AddGuild", "行会操作", "行会名称 掌门人", "新建一个行会", true),
        new("DELGUILD", "行会操作", "行会名称", "删除一个行会", true),
        new("CHANGESABUKLORD", "行会操作", "行会名称", "更改城堡所属行会", true),
        new("FORCEDWALLCONQUESTWAR", "行会操作", "", "强行开始/停止攻城战", true),
        new("STARTCONTEST", "行会操作", "", "开始行会争霸赛", true),
        new("CONTESTPOINT", "行会操作", "行会名称", "查看行会争霸赛得分情况", true),
        new("ENDCONTEST", "行会操作", "", "结束行会争霸赛", true),
        new("ANNOUNCEMENT", "行会操作", "", "查看行会争霸赛结果", true),
        new("WHO", "信息查看", "", "查看当前服务器在线人数", true),
        new("TOTAL", "信息查看", "", "查看所有服务器在线人数", true),
        new("INFO", "信息查看", "人物名", "看人物信息", true),
        new("VIEWWHISPER", "信息查看", "人物名", "查看指定人物的私聊信息", true),
        new("MOBLEVEL", "信息查看", "", "查看身边角色信息", true),
        new("HUMANCOUNT", "信息查看", "", "查看身边人数", true),
        new("SABUKWALLGOLD", "信息查看", "", "查看城堡金币数", true),
        new("MACHINEID", "信息查看", "", "取用户的机器码", true),
        new("DISABLESENDMSG", "发言/禁言设置", "人物名", "将指定人物加入发言过滤列表，加入列表后自己发的文字自己可以看到，其他人看不到", true),
        new("ENABLESENDMSG", "发言/禁言设置", "", "将指定人物从发言过滤列表中删除", true),
        new("DISABLESENDMSGLIST", "发言/禁言设置", "", "查看发言过滤列表中的内容", true),
        new("SHUTUP", "发言/禁言设置", "人物名", "将指定人物禁言", true),
        new("RELEASESHUTUP", "发言/禁言设置", "人物名", "将指定人物从禁言列表中删除", true),
        new("SHUTUPLIST", "发言/禁言设置", "", "查看禁言列表中的内容", true),
        new("DENYACCOUNTLOGON", "登录限制/封号", "登录帐号 是否永久封(0,1)", "将登录帐号加入禁止登录列表，此帐号登录的用户将无法进入游戏", true),
        new("DELDENYACCOUNTLOGON", "登录限制/封号", "登录帐号", "从禁止登录帐号列表中删除帐号", true),
        new("SHOWDENYACCOUNTLOGON", "登录限制/封号", "", "显示禁止登录帐号列表", true),
        new("DENYCHARNAMELOGON", "登录限制/封号", "人物名 是否永久封(0,1)", "将人物名加入禁止登录列表，此人物将无法进入游戏", true),
        new("DELDENYCHARNAMELOGON", "登录限制/封号", "人物名", "从禁止登录人物列表中删除人物", true),
        new("SHOWDENYCHARNAMELOGON", "登录限制/封号", "", "显示禁止登录人物名列表", true),
        new("DENYIPLOGON", "登录限制/封号", "IP地址 是否永久封(0,1)", "将IP加入禁止登录列表，以这些IP登录的用户将无法进入游戏", true),
        new("DELDENYIPLOGON", "登录限制/封号", "IP地址", "从禁止登录IP列表中删除IP", true),
        new("SHOWDENYIPLOGON", "登录限制/封号", "", "显示禁止登录IP列表", true),
        new("DENYIPLOCALLOGON", "登录限制/封号", "IP所在地 是否永久封(0,1)", "将IP所在地加入禁止登录列表，以这些IP所在地登录的用户将无法进入游戏", true),
        new("DELDENYIPLOCALLOGON", "登录限制/封号", "IP所在地", "从禁止登录IP所在地列表中删除IP所在地", true),
        new("SHOWDENYIPLOCALLOGON", "登录限制/封号", "", "显示禁止登录IP所在地列表", true),
        new("DENYMACHINEIDLOGON", "登录限制/封号", "机器码 是否永久封(0,1)", "将指定机器码加入禁止登录列表，以这些机器码登录的用户将无法进入游戏", true),
        new("DELMACHINEIDLOGON", "登录限制/封号", "机器码", "从禁止登录机器机列表中删除指定机器码", true),
        new("SHOWMACHINEIDLOGON", "登录限制/封号", "", "显示禁止登录机器码列表", true),
        new("STARTQUEST", "提问", "", "开始提问功能，游戏中所有人同时跳出问题窗口", true),
    ];

    private static readonly GameCommandRow[] DebugRows =
    [
        new("RELOADADMIN", "重新加载配置", "", "重新加载管理员列表", false),
        new("ReLoadNpc", "重新加载配置", "", "重新加载NPC脚本", false),
        new("RELOADMANAGE", "重新加载配置", "", "重新加载登录脚本", false),
        new("RELOADROBOTMANAGE", "重新加载配置", "", "重新加载机器人配置", false),
        new("RELOADROBOT", "重新加载配置", "", "重新加载机器人脚本", false),
        new("RELOADMONITEMS", "重新加载配置", "", "重新加载怪物爆率配置", false),
        new("RELOADDIARY", "重新加载配置", "", "未使用", false),
        new("RELOADITEMDB", "重新加载配置", "", "重新加载物品数据库", false),
        new("RELOADMAGICDB", "重新加载配置", "", "未使用", false),
        new("RELOADMONSTERDB", "重新加载配置", "", "重新加载怪物数据库", false),
        new("RELOADMINMAP", "重新加载配置", "", "重新加载小地图配置", false),
        new("RELOADGUILD", "重新加载配置", "", "", false),
        new("RELOADGUILDALL", "重新加载配置", "", "", false),
        new("RELOADLINENOTICE", "重新加载配置", "", "重新加载游戏公告信息", false),
        new("RELOADABUSE", "重新加载配置", "", "重新加载脏话过滤配置", false),
        new("SHOWFLAG", "其他", "", "", false),
        new("SETFLAG", "其他", "", "", false),
        new("SHOWOPEN", "其他", "", "", false),
        new("SETOPEN", "其他", "", "", false),
        new("SHOWUNIT", "其他", "", "", false),
        new("SETUNIT", "其他", "", "", false),
        new("MOBNPC", "其他", "", "", false),
        new("DELNPC", "其他", "", "", false),
        new("LOTTERYTICKET", "其他", "", "", false),
        new("BACKSTEP", "其他", "", "", false),
        new("RECONNECTION", "其他", "", "将指定人物重新切换网络连接", false),
        new("CHANGEGATE", "其他", "", "切换网络连接", false),
        new("DISABLEFILTER", "其他", "", "禁用脏话过滤功能", false),
        new("CHGUSERFULL", "其他", "", "", false),
        new("CHGZENFASTSTEP", "其他", "", "", false),
        new("OXQUIZROOM", "其他", "", "", false),
        new("BALL", "其他", "", "", false),
        new("FIREBURN", "其他", "", "", false),
        new("TESTFIRE", "其他", "", "", false),
        new("TESTSTATUS", "其他", "", "", false),
        new("TESTGOLDCHANGE", "其他", "", "", false),
        new("GSA", "其他", "", "", false),
        new("TESTGA", "其他", "", "", false),
        new("MAPINFO", "其他", "", "显示地图信息", false),
        new("CLEARBAG", "其他", "", "清除背包全部物品", false),
    ];

    public GameCommandForm(IGameCommandHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "游戏命令设置";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MinimizeBox = true;
        MaximizeBox = false;
        ClientSize = new Size(712, 438);
        Controls.Add(_tabs);
        AddPage("User", "普通命令", UserRows);
        AddPage("Admin", "管理员命令", AdminRows);
        AddPage("Debug", "调试命令", DebugRows);
        _tabs.SelectedIndex = 0;
    }

    public DialogResult Open(IWin32Window? owner = null)
    {
        RefreshRows("User", UserRows);
        RefreshRows("Admin", AdminRows);
        RefreshRows("Debug", DebugRows);
        return owner is null ? ShowDialog() : ShowDialog(owner);
    }

    private void AddPage(string key, string title, IReadOnlyList<GameCommandRow> rows)
    {
        var page = new TabPage(title) { Padding = new Padding(5) };
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            RowHeadersVisible = false,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
            BackgroundColor = SystemColors.Window
        };
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Index", HeaderText = "编号", Width = 45 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Command", HeaderText = "命令", Width = 115 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Permission", HeaderText = "权限", Width = 45 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Range", HeaderText = "权限范围", Width = 70 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Format", HeaderText = "命令格式", Width = 180 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Description", HeaderText = "功能说明", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        grid.SelectionChanged += (_, _) => SelectRow(key, rows);
        var panel = new Panel { Dock = DockStyle.Bottom, Height = 92 };
        var nameCaption = new Label { Text = "命令名称:", Left = 8, Top = 11, Width = 56 };
        var name = new TextBox { Left = 64, Top = 8, Width = 178 };
        var permissionCaption = new Label { Text = "所需权限:", Left = 270, Top = 11, Width = 64 };
        var permission = new GameCommandSpinEdit { Left = 340, Top = 8, Width = 55 };
        var descCaption = new Label { Text = "命令功能:", Left = 8, Top = 36, Width = 56 };
        var desc = new Label { Left = 64, Top = 34, Width = 510, Height = 20, ForeColor = Color.Blue, AutoEllipsis = true };
        var formatCaption = new Label { Text = "命令格式:", Left = 8, Top = 59, Width = 56 };
        var format = new Label { Left = 64, Top = 57, Width = 510, Height = 20, ForeColor = Color.Blue, AutoEllipsis = true };
        var apply = new Button { Text = "确定(&O)", Left = 620, Top = 7, Width = 68, Enabled = false, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        var save = new Button { Text = "保存(&S)", Left = 620, Top = 43, Width = 68, Enabled = false, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        name.TextChanged += (_, _) => Changed(key);
        permission.TextChanged += (_, _) => Changed(key);
        apply.Click += (_, _) => Apply(key, rows);
        save.Click += (_, _) => Save(key);
        panel.Controls.AddRange([nameCaption, name, permissionCaption, permission, descCaption, desc, formatCaption, format, apply, save]);
        page.Controls.Add(grid);
        page.Controls.Add(panel);
        _tabs.TabPages.Add(page);
        _grids.Add(key, grid);
        _names.Add(key, name);
        _permissions.Add(key, permission);
        _descriptions.Add(key, desc);
        _formats.Add(key, format);
        _applyButtons.Add(key, apply);
        _saveButtons.Add(key, save);
        RefreshRows(key, rows);
    }

    private void RefreshRows(string key, IReadOnlyList<GameCommandRow> rows)
    {
        var grid = _grids[key];
        grid.Rows.Clear();
        var index = 0;
        foreach (var row in rows)
        {
            if (index == 0 || !string.Equals(rows[index - 1].Group, row.Group, StringComparison.Ordinal))
            {
                var groupIndex = grid.Rows.Add("", "", "", "", "", row.Group);
                var groupRow = grid.Rows[groupIndex];
                groupRow.DefaultCellStyle.BackColor = Color.FromArgb(216, 228, 242);
                groupRow.DefaultCellStyle.ForeColor = Color.Blue;
                groupRow.DefaultCellStyle.Font = new Font(grid.Font, FontStyle.Bold);
                groupRow.Tag = null;
            }
            index++;
            _host.Commands.TryGetValue(row.Field, out var command);
            var idx = grid.Rows.Add(index, command?.Command ?? row.Field, row.SupportsPermission ? "√" : "", command is null ? "" : $"{command.PermissionMin}/{command.PermissionMax}", command is null ? $"@{row.Field} {row.Parameters}" : $"@{command.Command} {row.Parameters}", row.Description);
            grid.Rows[idx].Tag = row;
            if (index % 2 == 1) grid.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(251, 251, 251);
        }
        if (grid.Rows.Count > 0) grid.Rows[0].Selected = true;
    }

    private void SelectRow(string key, IReadOnlyList<GameCommandRow> rows)
    {
        if (_suppressChange) return;
        var grid = _grids[key];
        if (grid.CurrentRow?.Tag is not GameCommandRow row)
        {
            SetEditor(key, null, null);
            return;
        }
        _host.Commands.TryGetValue(row.Field, out var command);
        SetEditor(key, row, command);
    }

    private void SetEditor(string key, GameCommandRow? row, GameCommandSetting? command)
    {
        _suppressChange = true;
        try
        {
            _names[key].Text = row is null ? "" : (command?.Command ?? row.Field);
            _permissions[key].SetIntegerValue(command?.PermissionMin ?? 0);
            _descriptions[key].Text = row?.Description ?? "";
            _formats[key].Text = row is null ? "" : $"{(command?.Command ?? row.Field)} {row.Parameters}";
            _applyButtons[key].Enabled = false;
            _saveButtons[key].Enabled = false;
        }
        finally { _suppressChange = false; }
    }

    private void Changed(string key)
    {
        if (_suppressChange) return;
        _applyButtons[key].Enabled = true;
        _saveButtons[key].Enabled = true;
    }

    private void Apply(string key, IReadOnlyList<GameCommandRow> rows)
    {
        var grid = _grids[key];
        if (grid.CurrentRow?.Tag is not GameCommandRow row) return;
        var name = GameCommandTextPolicy.Trim(_names[key].Text);
        if (name.Length == 0)
        {
            MessageBox.Show(this, "命令名称不能为空！", "提示信息", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _names[key].Focus();
            return;
        }
        if (!_host.Commands.TryGetValue(row.Field, out var command))
        {
            MessageBox.Show(this, $"命令表中缺少字段 {row.Field}。", "命令设置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        command.Command = name;
        _permissions[key].CommitEditText();
        command.PermissionMin = _permissions[key].GetDelphiValue();
        var i = grid.CurrentRow.Index;
        grid.Rows[i].Cells["Command"].Value = command.Command;
        grid.Rows[i].Cells["Range"].Value = $"{command.PermissionMin}/{command.PermissionMax}";
        grid.Rows[i].Cells["Format"].Value = $"@{command.Command} {row.Parameters}";
        _applyButtons[key].Enabled = false;
    }

    private void WriteCommand(string key, string field)
    {
        if (_host.Commands.TryGetValue(field, out var command)) _host.Configuration.WriteString("Command", key, command.Command);
    }

    private void WritePermission(string key, string field, bool maximum = false)
    {
        if (_host.Commands.TryGetValue(field, out var command))
            _host.Configuration.WriteInteger("Permission", key, maximum ? command.PermissionMax : command.PermissionMin);
    }

    private void Save(string key)
    {
        _saveButtons[key].Enabled = false;
        if (key == "User")
        {
        WriteCommand("Date", "Data");
        WriteCommand("PrvMsg", "PRVMSG");
        WriteCommand("AllowMsg", "ALLOWMSG");
        WriteCommand("LetShout", "LETSHOUT");
        WriteCommand("LetTrade", "LETTRADE");
        WriteCommand("LetGuild", "LETGUILD");
        WriteCommand("LetChallenge", "LETCHALLENGE");
        WriteCommand("EndGuild", "ENDGUILD");
        WriteCommand("BanGuildChat", "BANGUILDCHAT");
        WriteCommand("AuthAlly", "AUTHALLY");
        WriteCommand("Auth", "AUTH");
        WriteCommand("AuthCancel", "AUTHCANCEL");
        WriteCommand("ViewDiary", "DIARY");
        WriteCommand("UserMove", "USERMOVE");
        WriteCommand("Searching", "SEARCHING");
        WriteCommand("AllowGroupCall", "ALLOWGROUPCALL");
        WriteCommand("GroupCall", "GROUPRECALLL");
        WriteCommand("AllowGuildReCall", "AllowGuildReCall");
        WriteCommand("GuildReCall", "GUILDRECALLL");
        WriteCommand("StorageUnLock", "UNLOCKSTORAGE");
        WriteCommand("PasswordUnLock", "UNLOCK");
        WriteCommand("StorageLock", "Lock");
        WriteCommand("StorageSetPassword", "SETPASSWORD");
        WriteCommand("StorageChgPassword", "CHGPASSWORD");
        WriteCommand("StorageUserClearPassword", "UNPASSWORD");
        WriteCommand("MemberFunc", "MEMBERFUNCTION");
        WriteCommand("Dear", "DEAR");
        WriteCommand("Master", "MASTER");
        WriteCommand("DearRecall", "DEARRECALL");
        WriteCommand("MasterRecall", "MASTERECALL");
        WriteCommand("AllowDearRecall", "ALLOWDEARRCALL");
        WriteCommand("AllowMasterRecall", "ALLOWMASTERRECALL");
        WriteCommand("AttackMode", "ATTACKMODE");
        WriteCommand("Rest", "REST");
        WriteCommand("TakeOnHorse", "TAKEONHORSE");
        WriteCommand("TakeOffHorse", "TAKEOFHORSE");
        WriteCommand("DisableHorseInvite", "DISABLEHORSEINVITE");
        WriteCommand("SendTopChatBoardMsg", "SendTopChatBoardMsg");
        WriteCommand("PublicChat", "PUBLICCHAT");
        WriteCommand("CryChat", "CRYCHAT");
        WriteCommand("OpenSellPlayer", "OpenSellPlayer");
        WritePermission("Date", "Data");
        WritePermission("PrvMsg", "PRVMSG");
        WritePermission("AllowMsg", "ALLOWMSG");
        }
        else if (key == "Admin")
        {
        WriteCommand("ObServer", "OBSERVER");
        WriteCommand("GameMaster", "GAMEMASTER");
        WriteCommand("SuperMan", "SUEPRMAN");
        WriteCommand("StorageClearPassword", "CLRPASSWORD");
        WriteCommand("Who", "WHO");
        WriteCommand("Total", "TOTAL");
        WriteCommand("Make", "MAKE");
        WriteCommand("PositionMove", "POSITIONMOVE");
        WriteCommand("Move", "Move");
        WriteCommand("Recall", "RECALL");
        WriteCommand("ReGoto", "REGOTO");
        WriteCommand("Ting", "TING");
        WriteCommand("SuperTing", "SUPERTING");
        WriteCommand("MapMove", "MAPMOVE");
        WriteCommand("Info", "INFO");
        WriteCommand("HumanLocal", "HUMANLOCAL");
        WriteCommand("ViewWhisper", "VIEWWHISPER");
        WriteCommand("MobLevel", "MOBLEVEL");
        WriteCommand("MobCount", "MOBCOUNT");
        WriteCommand("HumanCount", "HUMANCOUNT");
        WriteCommand("Map", "Map");
        WriteCommand("Level", "Level");
        WriteCommand("Kick", "KICK");
        WriteCommand("ReAlive", "ReAlive");
        WriteCommand("Kill", "KILL");
        WriteCommand("ChangeJob", "CHANGEJOB");
        WriteCommand("FreePenalty", "FREEPENALTY");
        WriteCommand("PkPoint", "PKPOINT");
        WriteCommand("IncPkPoint", "IncPkPoint");
        WriteCommand("ChangeGender", "CHANGEGENDER");
        WriteCommand("Hair", "HAIR");
        WriteCommand("BonusPoint", "BonusPoint");
        WriteCommand("DelBonuPoint", "DELBONUSPOINT");
        WriteCommand("RestBonuPoint", "RESTBONUSPOINT");
        WriteCommand("SetPermission", "SETPERMISSION");
        WriteCommand("ReNewLevel", "RENEWLEVEL");
        WriteCommand("DelGold", "DELGOLD");
        WriteCommand("AddGold", "ADDGOLD");
        WriteCommand("GameGold", "GAMEGOLD");
        WriteCommand("GamePoint", "GAMEPOINT");
        WriteCommand("CreditPoint", "CREDITPOINT");
        WriteCommand("RefineWeapon", "REFINEWEAPON");
        WriteCommand("AdjuestTLevel", "ADJUESTLEVEL");
        WriteCommand("AdjuestExp", "ADJUESTEXP");
        WriteCommand("ChangeDearName", "CHANGEDEARNAME");
        WriteCommand("ChangeMasterName", "CHANGEMASTERNAME");
        WriteCommand("RecallMob", "RECALLMOB");
        WriteCommand("Training", "TRAINING");
        WriteCommand("OpTraining", "TRAININGSKILL");
        WriteCommand("DeleteSkill", "DELETESKILL");
        WriteCommand("DeleteItem", "DELETEITEM");
        WriteCommand("ClearMission", "CLEARMISSION");
        WriteCommand("AddGuild", "AddGuild");
        WriteCommand("DelGuild", "DELGUILD");
        WriteCommand("ChangeSabukLord", "CHANGESABUKLORD");
        WriteCommand("ForcedWallConQuestWar", "FORCEDWALLCONQUESTWAR");
        WriteCommand("ContestPoint", "CONTESTPOINT");
        WriteCommand("StartContest", "STARTCONTEST");
        WriteCommand("EndContest", "ENDCONTEST");
        WriteCommand("Announcement", "ANNOUNCEMENT");
        WriteCommand("MobLevel", "MOBLEVEL");
        WriteCommand("Mission", "Mission");
        WriteCommand("LoyaltyPoint", "LoyaltyPoint");
        WriteCommand("MachineID", "MACHINEID");
        WriteCommand("MOB", "MOB");
        WriteCommand("MobPlace", "MobPlace");
        WriteCommand("ClearMon", "CLEARMON");
        WriteCommand("GiveMine", "GiveMine");
        WriteCommand("Supermake", "SMAKE");
        WriteCommand("DisableSendMsg", "DISABLESENDMSG");
        WriteCommand("EnableSendMsg", "ENABLESENDMSG");
        WriteCommand("DisableSendMsgList", "DISABLESENDMSGLIST");
        WriteCommand("Shutup", "SHUTUP");
        WriteCommand("ReleaseShutup", "RELEASESHUTUP");
        WriteCommand("ShutupList", "SHUTUPLIST");
        WriteCommand("SabukWallGold", "SABUKWALLGOLD");
        WriteCommand("StartQuest", "STARTQUEST");
        WriteCommand("DenyIPaddrLogon", "DENYIPLOGON");
        WriteCommand("DenyIPLocalLogon", "DENYIPLOCALLOGON");
        WriteCommand("DenyAccountLogon", "DENYACCOUNTLOGON");
        WriteCommand("DenyCharNameLogon", "DENYCHARNAMELOGON");
        WriteCommand("DenyMachineIDLogon", "DENYMACHINEIDLOGON");
        WriteCommand("DelDenyIPLogon", "DELDENYIPLOGON");
        WriteCommand("DelDenyIPLocalLogon", "DELDENYIPLOCALLOGON");
        WriteCommand("DelDenyAccountLogon", "DELDENYACCOUNTLOGON");
        WriteCommand("DelDenyCharNameLogon", "DELDENYCHARNAMELOGON");
        WriteCommand("DelMachineIDLogon", "DELMACHINEIDLOGON");
        WriteCommand("ShowDenyIPLogon", "SHOWDENYIPLOGON");
        WriteCommand("ShowDenyIPLocalLogon", "SHOWDENYIPLOCALLOGON");
        WriteCommand("ShowDenyAccountLogon", "SHOWDENYACCOUNTLOGON");
        WriteCommand("ShowDenyCharNameLogon", "SHOWDENYCHARNAMELOGON");
        WriteCommand("ShowMachineIDLogon", "SHOWMACHINEIDLOGON");
        WriteCommand("SetMapMode", "SetMapMode");
        WriteCommand("ShowMapMode", "SHOWMAPMODE");
        WriteCommand("Attack", "Attack");
        WriteCommand("LuckPoint", "LUCKYPOINT");
        WriteCommand("ChangeGameDiamond", "CHANGEGAMEDIAMOND");
        WriteCommand("ChangeGameGird", "CHANGEGAMEGIRD");
        WriteCommand("ChangeGameGlory", "CHANGEGAMEGLORY");
        WriteCommand("Hunger", "HUNGER");
        WriteCommand("SpiritStart", "SPIRIT");
        WriteCommand("SpiritStop", "SPIRITSTOP");
        WriteCommand("NGLevel", "NGLevel");
        WriteCommand("DelUserShop", "DelUserShop");
        WriteCommand("SetUserShopName", "SetUserShopName");
        WriteCommand("DelSellPlayer", "DelSellPlayer");
        WritePermission("GameMaster", "GAMEMASTER");
        WritePermission("ObServer", "OBSERVER");
        WritePermission("SuperMan", "SUEPRMAN");
        WritePermission("StorageClearPassword", "CLRPASSWORD");
        WritePermission("Who", "WHO");
        WritePermission("Total", "TOTAL");
        WritePermission("MakeMin", "MAKE");
        WritePermission("MakeMax", "MAKE", maximum: true);
        WritePermission("PositionMoveMin", "POSITIONMOVE");
        WritePermission("PositionMoveMax", "POSITIONMOVE", maximum: true);
        WritePermission("MoveMin", "Move");
        WritePermission("MoveMax", "Move", maximum: true);
        WritePermission("Recall", "RECALL");
        WritePermission("ReGoto", "REGOTO");
        WritePermission("Ting", "TING");
        WritePermission("SuperTing", "SUPERTING");
        WritePermission("MapMove", "MAPMOVE");
        WritePermission("Info", "INFO");
        WritePermission("HumanLocal", "HUMANLOCAL");
        WritePermission("ViewWhisper", "VIEWWHISPER");
        WritePermission("MobLevel", "MOBLEVEL");
        WritePermission("MobCount", "MOBCOUNT");
        WritePermission("HumanCount", "HUMANCOUNT");
        WritePermission("Map", "Map");
        WritePermission("Level", "Level");
        WritePermission("Kick", "KICK");
        WritePermission("ReAlive", "ReAlive");
        WritePermission("Kill", "KILL");
        WritePermission("ChangeJob", "CHANGEJOB");
        WritePermission("FreePenalty", "FREEPENALTY");
        WritePermission("PkPoint", "PKPOINT");
        WritePermission("IncPkPoint", "IncPkPoint");
        WritePermission("ChangeGender", "CHANGEGENDER");
        WritePermission("Hair", "HAIR");
        WritePermission("BonusPoint", "BonusPoint");
        WritePermission("DelBonuPoint", "DELBONUSPOINT");
        WritePermission("RestBonuPoint", "RESTBONUSPOINT");
        WritePermission("SetPermission", "SETPERMISSION");
        WritePermission("ReNewLevel", "RENEWLEVEL");
        WritePermission("DelGold", "DELGOLD");
        WritePermission("AddGold", "ADDGOLD");
        WritePermission("GameGold", "GAMEGOLD");
        WritePermission("GamePoint", "GAMEPOINT");
        WritePermission("CreditPoint", "CREDITPOINT");
        WritePermission("RefineWeapon", "REFINEWEAPON");
        WritePermission("AdjuestTLevel", "ADJUESTLEVEL");
        WritePermission("AdjuestExp", "ADJUESTEXP");
        WritePermission("ChangeDearName", "CHANGEDEARNAME");
        WritePermission("ChangeMasterName", "CHANGEMASTERNAME");
        WritePermission("RecallMob", "RECALLMOB");
        WritePermission("Training", "TRAINING");
        WritePermission("OpTraining", "TRAININGSKILL");
        WritePermission("DeleteSkill", "DELETESKILL");
        WritePermission("DeleteItem", "DELETEITEM");
        WritePermission("ClearMission", "CLEARMISSION");
        WritePermission("AddGuild", "AddGuild");
        WritePermission("DelGuild", "DELGUILD");
        WritePermission("ChangeSabukLord", "CHANGESABUKLORD");
        WritePermission("ForcedWallConQuestWar", "FORCEDWALLCONQUESTWAR");
        WritePermission("ContestPoint", "CONTESTPOINT");
        WritePermission("StartContest", "STARTCONTEST");
        WritePermission("EndContest", "ENDCONTEST");
        WritePermission("Announcement", "ANNOUNCEMENT");
        WritePermission("MobLevel", "MOBLEVEL");
        WritePermission("Mission", "Mission");
        WritePermission("MobPlace", "MobPlace");
        WritePermission("ClearMon", "CLEARMON");
        WritePermission("GiveMine", "GiveMine");
        WritePermission("Supermake", "SMAKE");
        WritePermission("LoyaltyPoint", "LoyaltyPoint");
        WritePermission("MachineID", "MACHINEID");
        WritePermission("MOB", "MOB");
        WritePermission("DisableSendMsg", "DISABLESENDMSG");
        WritePermission("EnableSendMsg", "ENABLESENDMSG");
        WritePermission("DisableSendMsgList", "DISABLESENDMSGLIST");
        WritePermission("Shutup", "SHUTUP");
        WritePermission("ReleaseShutup", "RELEASESHUTUP");
        WritePermission("ShutupList", "SHUTUPLIST");
        WritePermission("SabukWallGold", "SABUKWALLGOLD");
        WritePermission("StartQuest", "STARTQUEST");
        WritePermission("DenyIPaddrLogon", "DENYIPLOGON");
        WritePermission("DenyIPLocalLogon", "DENYIPLOCALLOGON");
        WritePermission("DenyAccountLogon", "DENYACCOUNTLOGON");
        WritePermission("DenyCharNameLogon", "DENYCHARNAMELOGON");
        WritePermission("DenyMachineIDLogon", "DENYMACHINEIDLOGON");
        WritePermission("DelDenyIPLogon", "DELDENYIPLOGON");
        WritePermission("DelDenyIPLocalLogon", "DELDENYIPLOCALLOGON");
        WritePermission("DelDenyAccountLogon", "DELDENYACCOUNTLOGON");
        WritePermission("DelDenyCharNameLogon", "DELDENYCHARNAMELOGON");
        WritePermission("DelMachineIDLogon", "DELMACHINEIDLOGON");
        WritePermission("ShowDenyIPLogon", "SHOWDENYIPLOGON");
        WritePermission("ShowDenyIPLocalLogon", "SHOWDENYIPLOCALLOGON");
        WritePermission("ShowDenyAccountLogon", "SHOWDENYACCOUNTLOGON");
        WritePermission("ShowDenyCharNameLogon", "SHOWDENYCHARNAMELOGON");
        WritePermission("ShowMachineIDLogon", "SHOWMACHINEIDLOGON");
        WritePermission("LuckPoint", "LUCKYPOINT");
        WritePermission("ChangeGameDiamond", "CHANGEGAMEDIAMOND");
        WritePermission("ChangeGameGird", "CHANGEGAMEGIRD");
        WritePermission("ChangeGameGlory", "CHANGEGAMEGLORY");
        WritePermission("NGLevel", "NGLevel");
        WritePermission("DelUserShop", "DelUserShop");
        WritePermission("SetUserShopName", "SetUserShopName");
        WritePermission("DelSellPlayer", "DelSellPlayer");
        }
        else
        {
        WriteCommand("SHOWFLAG", "SHOWFLAG");
        WriteCommand("SETFLAG", "SETFLAG");
        WriteCommand("SHOWOPEN", "SHOWOPEN");
        WriteCommand("SETOPEN", "SETOPEN");
        WriteCommand("SHOWUNIT", "SHOWUNIT");
        WriteCommand("SETUNIT", "SETUNIT");
        WriteCommand("MOBNPC", "MOBNPC");
        WriteCommand("DELNPC", "DELNPC");
        WriteCommand("LOTTERYTICKET", "LOTTERYTICKET");
        WriteCommand("RELOADADMIN", "RELOADADMIN");
        WriteCommand("ReLoadNpc", "ReLoadNpc");
        WriteCommand("RELOADMANAGE", "RELOADMANAGE");
        WriteCommand("RELOADROBOTMANAGE", "RELOADROBOTMANAGE");
        WriteCommand("RELOADROBOT", "RELOADROBOT");
        WriteCommand("RELOADMONITEMS", "RELOADMONITEMS");
        WriteCommand("RELOADDIARY", "RELOADDIARY");
        WriteCommand("RELOADITEMDB", "RELOADITEMDB");
        WriteCommand("RELOADMAGICDB", "RELOADMAGICDB");
        WriteCommand("RELOADMONSTERDB", "RELOADMONSTERDB");
        WriteCommand("RELOADMINMAP", "RELOADMINMAP");
        WriteCommand("RELOADGUILD", "RELOADGUILD");
        WriteCommand("RELOADGUILDALL", "RELOADGUILDALL");
        WriteCommand("RELOADLINENOTICE", "RELOADLINENOTICE");
        WriteCommand("RELOADABUSE", "RELOADABUSE");
        WriteCommand("BACKSTEP", "BACKSTEP");
        WriteCommand("RECONNECTION", "RECONNECTION");
        WriteCommand("CHANGEGATE", "CHANGEGATE");
        WriteCommand("DISABLEFILTER", "DISABLEFILTER");
        WriteCommand("CHGUSERFULL", "CHGUSERFULL");
        WriteCommand("CHGZENFASTSTEP", "CHGZENFASTSTEP");
        WriteCommand("OXQUIZROOM", "OXQUIZROOM");
        WriteCommand("BALL", "BALL");
        WriteCommand("FIREBURN", "FIREBURN");
        WriteCommand("TESTFIRE", "TESTFIRE");
        WriteCommand("TESTSTATUS", "TESTSTATUS");
        WriteCommand("TESTGOLDCHANGE", "TESTGOLDCHANGE");
        WriteCommand("GSA", "GSA");
        WriteCommand("TESTGA", "TESTGA");
        WriteCommand("MAPINFO", "MAPINFO");
        WriteCommand("CLEARBAG", "CLEARBAG");

        }
    }
}
