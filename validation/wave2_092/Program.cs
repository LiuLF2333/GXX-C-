using GameOfGeeM2.CSharp.Client.GUI.Mir;
using System.Text;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding legacyAnsi = Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
Check(legacyAnsi.GetByteCount("当前经验") == 8, "the source label is 8 bytes in legacy CP936");
string delphiSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Mir176WindowsDlg.pas"));
Check(delphiSource.Contains("if Length(Result) < 12 then", StringComparison.Ordinal),
    "Delphi's AddSpace pads to the 12-byte ANSI length");

var host = new FakeHost();
host.Controls["DLogin"].ImageIndex.Down = 701;
host.Controls["DItemBag"].ImageIndex.Down = 702;
host.Controls["DUserState1"].ImageIndex.Down = 703;
host.Controls["DStateWin"].ImageIndex.Down = 704;
host.Controls["DStateForm2"].ImageIndex.Down = 705;
var port = new Mir176WindowsDlg(host);
port.LoadFromStream(new MemoryStream());
Check(port.ClientVersion == "cv176", "version");
Check(!host.Controls["DImageButtonAccount"].Visible && !host.Controls["DStateTabSheet5"].Visible, "hidden legacy controls");
Check(host.Controls["DLoginOK"].Left == 169 && host.Controls["DLoginOK"].ImageIndex.Down == 62, "login button config");
Check(host.Controls["DLogin"].ImageIndex.Up == 60 && host.Controls["DLogin"].ImageIndex.Down == 701 &&
      host.Controls["DItemBag"].ImageIndex.Up == 3 && host.Controls["DItemBag"].ImageIndex.Down == 702 &&
      host.Controls["DUserState1"].ImageIndex.Up == 370 && host.Controls["DUserState1"].ImageIndex.Down == 703 &&
      host.Controls["DStateWin"].ImageIndex.Up == 370 && host.Controls["DStateWin"].ImageIndex.Down == 704 &&
      host.Controls["DStateForm2"].ImageIndex.Up == -1 && host.Controls["DStateForm2"].ImageIndex.Down == 705,
    "call sites that only assign Up preserve inherited Down image indices");
Check(host.Controls["DPrevState"].Top == 128 && host.Controls["DNextState"].ImageIndex.Down == 372, "state controls");
int firstMagicBackLeft = host.Controls["DStMagBack1"].Left;
int firstMagicBackTop = host.Controls["DStMagBack1"].Top;
port.LoadFromStream(new MemoryStream());
Check(host.Controls["DStMagBack1"].Left == firstMagicBackLeft + 1 &&
      host.Controls["DStMagBack1"].Top == firstMagicBackTop + 2,
      "legacy repeated-load coordinate increments accumulate");
port.PrevStateClick(); Check(host.StatePageIndex == 3, "previous wraps to page 3");
port.NextStateClick(); Check(host.StatePageIndex == 0, "next wraps to page 0");
host.StatePageIndex = 2; port.NextStateClick(); Check(host.StatePageIndex == 3, "next advances");
host.StatePageIndex = 3; port.NextStateClick(); Check(host.StatePageIndex == 0, "next wraps");
host.MagicIndex = 0; port.StPageUpClick(true); Check(host.MagicIndex == 0, "magic previous lower bound");
port.StPageUpClick(false); Check(host.MagicIndex == 5, "magic next page");
host.MagicCount = 9; port.StPageUpClick(false); Check(host.MagicIndex == 5, "magic next only while items remain");
port.OpenUserState(); Check(host.Controls["DUserStateForm1"].IsMale && host.Controls["DUserState1"].Visible, "user state gender/show");
port.StateMemo4DirectPaint(41, 73);
Check(host.StateMemoPaintRequests.SequenceEqual(new[] { (41, 73, 383) }), "state memo background image and virtual coordinates");
port.MySelfAbilChange();
Check(host.Controls["DStateLabelAC"].Caption == "1-2", "AC formatting");
Check(host.Controls["DStateLabelHP"].Caption == "35/100", "HP formatting");
Check(host.Controls["DStateExpLabel"].Caption == "当前经验    12345", "experience label spacing uses Delphi CP936 byte width");
Check(host.Controls["DStateWeightLabel"].Caption == "背包重量    12/10", "weight format uses Delphi CP936 byte width");
Check(host.Controls["DStateMaxExpLabel"].Caption == "升级经验    23456", "maximum experience label uses Delphi CP936 byte width");
Check(host.Controls["DStateWearWeightLabel"].Caption == "穿戴重量    4/10", "wear weight label uses Delphi CP936 byte width");
Check(host.Controls["DStateHandWeightLabel"].Caption == "腕力        8/20", "short hand-weight label pads to 12 encoded bytes");
Check(host.Controls["DStateHitPointLabel"].Caption == "精确度      5", "accuracy label pads by encoded byte length");
Check(host.Controls["DStateSpeedPointLabel"].Caption == "敏捷度      6", "agility label pads by encoded byte length");
Check(host.Controls["DStateAntiPoisonLabel"].Caption == "毒物躲避    40%", "anti-poison label uses Delphi CP936 byte width");
Check(host.Controls["DStatePoisonRecoverLabel"].Caption == "中毒恢复    +50%", "poison recovery label uses Delphi CP936 byte width");
Check(host.Controls["DStateHealthRecoverLabel"].Caption == "体力恢复    +60%", "health recovery label uses Delphi CP936 byte width");
Check(host.Controls["DStateSpellRecoverLabel"].Caption == "魔法恢复    +70%", "spell recovery label uses Delphi CP936 byte width");
Check(host.Controls["DStateWeightLabel"].CaptionColor.Up == 0xFF, "overweight red color");
Check(host.Controls["DStateWearWeightLabel"].CaptionColor.Up == 0x222222, "normal color restored");
Check(host.Controls["DStateAntiMagicLabel"].Caption.EndsWith("30%"), "avoidance conversion");
Check(!host.Controls["DStateGameGoldLabel"].Visible, "currency hidden");
port.ItemBagDirectPaint(100, 200);
Check(host.Draws.Any(x => x.Text == "123 gold" && x.X == 162 && x.Y == 383), "bag gold display");
Check(host.Draws.Any(x => x.Text == "item" && x.X == 168 && x.Y == 414), "item hint position");
Check(host.Draws.Any(x => x.Text == "Description" && x.X == 168 && x.Y == 456), "description line position");
Check(host.DescriptionLookups.SequenceEqual(new[] { "renamed", "database" }), "renamed-item description fallback");
host.Self = null; host.Draws.Clear(); port.ItemBagDirectPaint(0, 0); Check(host.Draws.Count == 0, "bag skips when player missing");
Console.WriteLine("Mir176WindowsDlg compatibility checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost : IMir176WindowsHost
{
    private static readonly string[] Names = {
        "DImageButtonAccount","DImageButtonPassWord","DItemBagUpgrade","DOpenShop","DMerchantDlgHelp",
        "DStateGameTimeGirdLabel","DBottomLeftImageButton1","DChangeState","DSWTitleActive","DSWTitleButton1",
        "DSWTitleButton2","DSWTitleButton3","DSWTitleButton4","DSWTitlePageUp","DSWTitlePageDown","DMerchantDlgHelp_",
        "DSWBujuk","DSWBelt","DSWBoots","DSWCharm","DSUSTitleActive","DSUSTitleButton1","DSUSTitleButton2",
        "DSUSTitleButton3","DSUSTitleButton4","DSUSTitlePageUp","DSUSTitlePageDown","DBujukUS1","DBeltUS1",
        "DBootsUS1","DCharmUS1","DRecallHero","DMyHeroState","DMyHeroBag","DRecallDeputyHero","DStMagBack6",
        "DStateGameDiamondLabel","DStateGameGirdLabel","DStateGameGoldLabel","DLogin","DLoginOK","DLoginNew",
        "DLoginChgPw","DLoginClose","DEdId_","DEdPasswd_","DItemBag","DItemGrid","DGold","DCloseBag",
        "DUserState1","DStateWin","DPrevState","DNextState","DStateTabSheet5","DStateForm1","DStateForm2",
        "DStateMemo3","DUserStateForm1","DStateMemo4","DStMagBack1","DStMagBack2","DStMagBack3","DStMagBack4","DStMagBack5","DStateWeightLabel","DStateWearWeightLabel","DStateHandWeightLabel",
        "DStateLabelAC","DStateLabelMAC","DStateLabelDC","DStateLabelMC","DStateLabelSC","DStateLabelHP","DStateLabelMP",
        "DStateExpLabel","DStateMaxExpLabel","DStateHitPointLabel","DStateSpeedPointLabel","DStateAntiMagicLabel",
        "DStateAntiPoisonLabel","DStatePoisonRecoverLabel","DStateHealthRecoverLabel","DStateSpellRecoverLabel"
    };
    public IDictionary<string, Mir176Control> Controls { get; } = Names.ToDictionary(n => n, _ => new Mir176Control());
    public string PrguseWilImageType => "Prguse_wil";
    public string GlassClickCount => "csGlass";
    public string LoginNewClickSound => "click";
    public int StatePageIndex { get; set; }
    public int MagicIndex { get; set; }
    public int MagicCount { get; set; } = 20;
    public Mir176SelfState? Self { get; set; } = new(0, new(1,2,3,4,5,6,7,8,9,10,35,100,4,20,12345,23456,12,10,4,10,8,20));
    public byte UserStateGender => 0;
    public bool UserStateVisible { get; set; }
    public int MyHitPoint => 5;
    public int MySpeedPoint => 6;
    public int MyAntiMagic => 3;
    public int MyAntiPoison => 4;
    public int MyPoisonRecover => 5;
    public int MyHealthRecover => 6;
    public int MySpellRecover => 7;
    public bool ShowBagInfo => true;
    public int SuspensionShowItem => 0;
    public string GoldText => "123 gold";
    public Mir176ItemHint? MouseItem => new("item", "line1", "bad2", "bad3", false, true, "database", "renamed");
    public bool DescriptionSupportsRenamedItems => true;
    public bool ReadDefaultDescriptionWhenRenameMissing => true;
    public List<(int X, int Y, string Text, uint? Color)> Draws { get; } = new();
    public List<string> DescriptionLookups { get; } = new();
    public List<(int Left, int Top, int Image)> StateMemoPaintRequests { get; } = new();
    public FakeHost()
    {
        Controls["DStateWeightLabel"].CaptionColor.Up = 0x111111;
        Controls["DStateWeightLabel"].CaptionColor.Hot = 0x111112;
        Controls["DStateWeightLabel"].CaptionColor.Down = 0x111113;
        Controls["DStateWeightLabel"].CaptionColor.Disabled = 0x111114;
        Controls["DStateWearWeightLabel"].CaptionColor.Up = 0x222222;
        Controls["DStateHandWeightLabel"].CaptionColor.Up = 0x333333;
    }
    public void BaseLoadFromStream(Stream stream) { }
    public void BaseOpenUserState() { }
    public Mir176Control CreateImageButton(string name, Mir176Control parent) => new();
    public void DrawText(int x, int y, string text, uint color) => Draws.Add((x,y,text,color));
    public Mir176ItemHint? GetMouseItemInfo(bool legacyMode) => MouseItem;
    public IReadOnlyList<Mir176ItemDescription>? GetItemDescription(Mir176ItemHint item, string lookupName)
    {
        DescriptionLookups.Add(lookupName);
        return lookupName == "database" ? new[] { new Mir176ItemDescription("Description", 0xFFFFFF) } : Array.Empty<Mir176ItemDescription>();
    }
    public int DrawItemHintOldStyle(int x, int y, string text, uint? color = null)
    {
        Draws.Add((x,y,text,color)); return text.Length * 8;
    }
    public bool DrawStateMemoBackground(int virtualLeft, int virtualTop, int imageIndex)
    {
        StateMemoPaintRequests.Add((virtualLeft, virtualTop, imageIndex));
        return true;
    }
}






