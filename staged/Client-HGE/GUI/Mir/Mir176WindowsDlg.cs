using System.Globalization;
using System.Text;

namespace GameOfGeeM2.CSharp.Client.GUI.Mir;

/// <summary>State of one custom DirectX control exposed by the legacy window host.</summary>
public sealed class Mir176Control
{
    public bool Visible { get; set; } = true;
    public bool Designing { get; set; }
    public int Left { get; set; }
    public int Top { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public int ActivePageIndex { get; set; }
    public bool UseSetting2 { get; set; }
    public bool IsMale { get; set; }
    public string Caption { get; set; } = string.Empty;
    public Mir176ImageIndex ImageIndex { get; } = new();
    public Mir176ColorStates CaptionColor { get; } = new();
    public Action<int, int>? Click { get; set; }
    public Action? OnGetImage { get; set; }
    public Action? OnPaint { get; set; }
    public string ClickSound { get; set; } = string.Empty;
    public string ClickCount { get; set; } = string.Empty;
}

public sealed class Mir176ImageIndex
{
    public string ImageType { get; set; } = string.Empty;
    public int Up { get; set; } = -1;
    public int Down { get; set; } = -1;
}

public sealed class Mir176ColorStates
{
    public uint Up { get; set; }
    public uint Hot { get; set; }
    public uint Down { get; set; }
    public uint Disabled { get; set; }
}

public sealed record Mir176Ability(
    int Ac1, int Ac2, int Mac1, int Mac2, int Dc1, int Dc2, int Mc1, int Mc2, int Sc1, int Sc2,
    int Hp, int MaxHp, int Mp, int MaxMp, long Exp, long MaxExp,
    int Weight, int MaxWeight, int WearWeight, int MaxWearWeight,
    int HandWeight, int MaxHandWeight);

public sealed record Mir176SelfState(int Sex, Mir176Ability Ability);
public sealed record Mir176ItemDescription(string Text, uint Color);
public sealed record Mir176ItemHint(
    string Name, string Line1, string Line2, string Line3,
    bool Line2Usable, bool Line3Usable, string DbName, string ItemName);

/// <summary>Host services and game state used by the 176 serial window variant.</summary>
public interface IMir176WindowsHost
{
    IDictionary<string, Mir176Control> Controls { get; }
    string PrguseWilImageType { get; }
    string GlassClickCount { get; }
    string LoginNewClickSound { get; }
    int StatePageIndex { get; set; }
    int MagicIndex { get; set; }
    int MagicCount { get; }
    Mir176SelfState? Self { get; }
    byte UserStateGender { get; }
    bool UserStateVisible { get; set; }
    int MyHitPoint { get; }
    int MySpeedPoint { get; }
    int MyAntiMagic { get; }
    int MyAntiPoison { get; }
    int MyPoisonRecover { get; }
    int MyHealthRecover { get; }
    int MySpellRecover { get; }
    bool ShowBagInfo { get; }
    int SuspensionShowItem { get; }
    string GoldText { get; }
    Mir176ItemHint? MouseItem { get; }
    bool DescriptionSupportsRenamedItems { get; }
    bool ReadDefaultDescriptionWhenRenameMissing { get; }

    void BaseLoadFromStream(Stream stream);
    void BaseOpenUserState();
    Mir176Control CreateImageButton(string name, Mir176Control parent);
    void DrawText(int x, int y, string text, uint color);
    Mir176ItemHint? GetMouseItemInfo(bool legacyMode);
    IReadOnlyList<Mir176ItemDescription>? GetItemDescription(Mir176ItemHint item, string lookupName);
    int DrawItemHintOldStyle(int x, int y, string text, uint? color = null);
    /// <summary>Draws image 383 over the memo's virtual rect when the texture is available.</summary>
    bool DrawStateMemoBackground(int virtualLeft, int virtualTop, int imageIndex);
}

/// <summary>
/// Port of the active behavior in T176Windows. DirectX widgets and game globals
/// remain an explicit adapter boundary; state changes and formatting are migrated here.
/// </summary>
public sealed class Mir176WindowsDlg
{
    private const uint Red = 0x000000FF;
    private const uint Yellow = 0x0000FFFF;
    private static readonly Encoding LegacyAnsiEncoding = CreateLegacyAnsiEncoding();
    private readonly IMir176WindowsHost host;
    private Mir176ColorStates stateWeightColor = new();
    private Mir176ColorStates stateWearWeightColor = new();
    private Mir176ColorStates stateHandWeightColor = new();

    public Mir176WindowsDlg(IMir176WindowsHost host)
    {
        this.host = host ?? throw new ArgumentNullException(nameof(host));
        ClientVersion = "cv176";
    }

    public string ClientVersion { get; }

    public void LoadFromStream(Stream memoryStream)
    {
        ArgumentNullException.ThrowIfNull(memoryStream);
        host.BaseLoadFromStream(memoryStream);

        Hide("DImageButtonAccount", "DImageButtonPassWord", "DItemBagUpgrade", "DOpenShop",
            "DMerchantDlgHelp", "DStateGameTimeGirdLabel", "DBottomLeftImageButton1", "DChangeState",
            "DSWTitleActive", "DSWTitleButton1", "DSWTitleButton2", "DSWTitleButton3", "DSWTitleButton4",
            "DSWTitlePageUp", "DSWTitlePageDown", "DMerchantDlgHelp_", "DSWBujuk", "DSWBelt", "DSWBoots", "DSWCharm",
            "DSUSTitleActive", "DSUSTitleButton1", "DSUSTitleButton2", "DSUSTitleButton3", "DSUSTitleButton4",
            "DSUSTitlePageUp", "DSUSTitlePageDown", "DBujukUS1", "DBeltUS1", "DBootsUS1", "DCharmUS1",
            "DRecallHero", "DMyHeroState", "DMyHeroBag", "DRecallDeputyHero", "DStMagBack6");

        Image("DLogin", up: 60);
        Image("DLoginOK", up: -1, down: 62);
        var loginOk = Get("DLoginOK"); loginOk.OnPaint = null; loginOk.Left = 169; loginOk.Top = 163;
        Image("DLoginNew", up: -1, down: 61);
        var loginNew = Get("DLoginNew"); loginNew.OnPaint = null; loginNew.Left = 25; loginNew.Top = 207;
        Image("DLoginChgPw", up: -1, down: 53);
        var loginPw = Get("DLoginChgPw"); loginPw.OnPaint = null; loginPw.Left = 130; loginPw.Top = 207;
        Position("DLoginClose", 252, 28);
        Position("DEdId_", 98, 85); Position("DEdPasswd_", 98, 117);
        Image("DItemBag", up: 3);
        Position("DItemGrid", 20, 14); Position("DGold", 10, 190); Position("DCloseBag", 310, 203);
        Image("DUserState1", up: 370); Image("DStateWin", up: 370);

        var stateWindow = Get("DStateWin");
        var previous = host.CreateImageButton("DPrevState", stateWindow);
        var next = host.CreateImageButton("DNextState", stateWindow);
        host.Controls["DPrevState"] = previous; host.Controls["DNextState"] = next;
        ConfigureStateButton(previous, down: 373, top: 128, host.GlassClickCount, host.LoginNewClickSound, PrevStateClick);
        ConfigureStateButton(next, down: 372, top: 187, host.GlassClickCount, host.LoginNewClickSound, NextStateClick);

        Set("DStateTabSheet5", c => c.Visible = false);
        Set("DStateForm1", c => c.UseSetting2 = true);
        Image("DStateForm2", up: -1);
        Set("DStateMemo3", c => c.Height = 234);
        Set("DUserStateForm1", c => c.UseSetting2 = true);
        Set("DStateMemo4", c => { c.Width = 168; c.Height = 199; });
        for (int i = 1; i <= 5; i++)
            Set($"DStMagBack{i}", c => { c.Left++; c.Top += 2; });

        stateWeightColor = CopyColors(Get("DStateWeightLabel").CaptionColor);
        stateWearWeightColor = CopyColors(Get("DStateWearWeightLabel").CaptionColor);
        stateHandWeightColor = CopyColors(Get("DStateHandWeightLabel").CaptionColor);
    }

    public void OpenUserState()
    {
        host.BaseOpenUserState();
        Get("DUserStateForm1").IsMale = host.UserStateGender == 0;
        host.UserStateVisible = true;
        Get("DUserState1").Visible = true;
    }

    public void MySelfAbilChange()
    {
        Mir176SelfState? self = host.Self;
        if (self is null) return;
        Mir176Ability a = self.Ability;
        Get("DStateForm1").IsMale = self.Sex == 0;
        Caption("DStateLabelAC", Pair(a.Ac1, a.Ac2));
        Caption("DStateLabelMAC", Pair(a.Mac1, a.Mac2));
        Caption("DStateLabelDC", Pair(a.Dc1, a.Dc2));
        Caption("DStateLabelMC", Pair(a.Mc1, a.Mc2));
        Caption("DStateLabelSC", Pair(a.Sc1, a.Sc2));
        Caption("DStateLabelHP", Num(a.Hp) + "/" + Num(a.MaxHp));
        Caption("DStateLabelMP", Num(a.Mp) + "/" + Num(a.MaxMp));
        Caption("DStateExpLabel", AddSpace("当前经验") + Num(a.Exp));
        Caption("DStateMaxExpLabel", AddSpace("升级经验") + Num(a.MaxExp));

        SetWeight("DStateWeightLabel", "背包重量", a.Weight, a.MaxWeight, stateWeightColor);
        SetWeight("DStateWearWeightLabel", "穿戴重量", a.WearWeight, a.MaxWearWeight, stateWearWeightColor);
        SetWeight("DStateHandWeightLabel", "腕力", a.HandWeight, a.MaxHandWeight, stateHandWeightColor);
        Caption("DStateHitPointLabel", AddSpace("精确度") + Num(host.MyHitPoint));
        Caption("DStateSpeedPointLabel", AddSpace("敏捷度") + Num(host.MySpeedPoint));
        Caption("DStateAntiMagicLabel", AddSpace("魔法躲避") + Percent(host.MyAntiMagic));
        Caption("DStateAntiPoisonLabel", AddSpace("毒物躲避") + Percent(host.MyAntiPoison));
        Caption("DStatePoisonRecoverLabel", AddSpace("中毒恢复") + "+" + Percent(host.MyPoisonRecover));
        Caption("DStateHealthRecoverLabel", AddSpace("体力恢复") + "+" + Percent(host.MyHealthRecover));
        Caption("DStateSpellRecoverLabel", AddSpace("魔法恢复") + "+" + Percent(host.MySpellRecover));
        Hide("DStateGameDiamondLabel", "DStateGameGirdLabel", "DStateGameGoldLabel", "DStateGameTimeGirdLabel");
    }

    public void PrevStateClick()
    {
        host.StatePageIndex = host.StatePageIndex <= 0 ? 3 : host.StatePageIndex - 1;
    }

    public void NextStateClick()
    {
        host.StatePageIndex = host.StatePageIndex >= 3 ? 0 : host.StatePageIndex + 1;
    }

    public void StPageUpClick(bool previous)
    {
        if (previous)
        {
            if (host.MagicIndex > 0) host.MagicIndex = Math.Max(0, host.MagicIndex - 5);
        }
        else if (host.MagicIndex + 5 < host.MagicCount)
        {
            host.MagicIndex += 5;
        }
    }

    public void StateMemo4DirectPaint(int virtualLeft, int virtualTop) =>
        host.DrawStateMemoBackground(virtualLeft, virtualTop, imageIndex: 383);

    public void ItemBagDirectPaint(int virtualLeft, int virtualTop)
    {
        if (host.Self is null) return;
        host.DrawText(virtualLeft + 62, virtualTop + 183, host.GoldText, 0x00FFFFFF);
        if (host.SuspensionShowItem != 0 || host.MouseItem is not { Name.Length: > 0 } || !host.ShowBagInfo)
            return;

        Mir176ItemHint? hint = host.GetMouseItemInfo(legacyMode: true);
        if (hint is null || hint.Name.Length == 0) return;
        int x = virtualLeft + 68;
        int y = virtualTop + 214;
        int nextLine = string.IsNullOrEmpty(hint.Line2) ? y : y + 14;
        if (!string.IsNullOrEmpty(hint.Line3)) nextLine = y + 28;
        int nameWidth = host.DrawItemHintOldStyle(x, y, hint.Name, Yellow);
        host.DrawItemHintOldStyle(x + nameWidth, y, hint.Line1);
        host.DrawItemHintOldStyle(x, y + 14, hint.Line2, hint.Line2Usable ? null : Red);
        host.DrawItemHintOldStyle(x, y + 28, hint.Line3, hint.Line3Usable ? null : Red);

        IReadOnlyList<Mir176ItemDescription>? desc;
        if (!host.DescriptionSupportsRenamedItems)
        {
            desc = host.GetItemDescription(hint, hint.DbName);
        }
        else
        {
            desc = host.GetItemDescription(hint, hint.ItemName);
            if (host.ReadDefaultDescriptionWhenRenameMissing && (desc is null || desc.Count == 0))
                desc = host.GetItemDescription(hint, hint.DbName);
        }
        if (desc is null) return;
        for (int i = 0; i < desc.Count; i++)
            host.DrawText(x, nextLine + 14 * (i + 1), desc[i].Text, desc[i].Color);
    }

    private void ConfigureStateButton(Mir176Control button, int down, int top, string clickCount, string sound, Action click)
    {
        button.Designing = false;
        button.OnGetImage = Get("DStateWin").OnGetImage;
        button.ImageIndex.ImageType = host.PrguseWilImageType;
        button.ImageIndex.Down = down;
        button.Left = 7; button.Top = top;
        button.Click = (_, _) => click();
        button.ClickSound = sound;
        button.ClickCount = clickCount;
    }

    private void SetWeight(string control, string title, int value, int maximum, Mir176ColorStates saved)
    {
        var c = Get(control);
        c.Caption = AddSpace(title) + Num(value) + "/" + Num(maximum);
        if (value > maximum)
        {
            c.CaptionColor.Up = Red; c.CaptionColor.Hot = Red; c.CaptionColor.Down = Red;
        }
        else
        {
            c.CaptionColor.Up = saved.Up; c.CaptionColor.Hot = saved.Hot;
            c.CaptionColor.Down = saved.Down; c.CaptionColor.Disabled = saved.Disabled;
        }
    }

    private void Hide(params string[] controls) { foreach (string name in controls) Set(name, c => c.Visible = false); }
    private void Position(string name, int left, int top) => Set(name, c => { c.Left = left; c.Top = top; });
    private void Caption(string name, string value) => Set(name, c => c.Caption = value);
    private void Image(string name, int up, int? down = null) => Set(name, c =>
    {
        c.ImageIndex.ImageType = host.PrguseWilImageType;
        c.ImageIndex.Up = up;
        if (down.HasValue) c.ImageIndex.Down = down.Value;
    });
    private void Set(string name, Action<Mir176Control> update) => update(Get(name));
    private Mir176Control Get(string name) => host.Controls.TryGetValue(name, out var control) ? control : throw new InvalidOperationException($"Required control '{name}' is missing from the Mir176 host.");
    private static Mir176ColorStates CopyColors(Mir176ColorStates value) => new() { Up = value.Up, Hot = value.Hot, Down = value.Down, Disabled = value.Disabled };
    private static string Pair(int x, int y) => Num(x) + "-" + Num(y);
    private static string Num(long value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Percent(int value) => Num(unchecked(value * 10)) + "%";
    private static string AddSpace(string value)
    {
        // Delphi's Length(Str) counts bytes in this ANSI build (CP936), not Unicode characters.
        // Keep appending one ASCII space until the encoded caption reaches the 12-byte field width.
        while (LegacyAnsiEncoding.GetByteCount(value) < 12)
            value += ' ';
        return value;
    }

    private static Encoding CreateLegacyAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }
}
