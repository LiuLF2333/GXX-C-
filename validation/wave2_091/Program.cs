using GameOfGeeM2.CSharp.ClientHge.GUI.Mir;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new Host();
var form = new T185Windows(host);
Check(host.ClientVersion == GuiClientVersion.Cv185, "constructor version");
using var stream = new MemoryStream(new byte[] { 1, 2, 3 });
form.LoadFromStream(stream);
Check(host.BaseLoadCalls == 1, "base stream load");
Check(!host.C("DImageButtonAccount").Visible && !host.C("DImageButtonPassWord").Visible, "account/password hidden");
Check(host.B("DLogin").ImageType == Mir185ImageType.PrguseWil && host.B("DLogin").Up == 60, "login background");
CheckButton("DLoginOK", 62, 169, 163);
CheckButton("DLoginNew", 61, 25, 207);
CheckButton("DLoginChgPw", 53, 130, 207);
Check(host.C("DLoginClose").Left == 252 && host.C("DLoginClose").Top == 28, "close position");
Check(host.C("DEdId_").Left == 98 && host.C("DEdId_").Top == 85, "account position");
Check(host.C("DEdPasswd_").Left == 98 && host.C("DEdPasswd_").Top == 117, "password position");
Check(!((Host.Tab)host.C("DStateTabSheet5")).TabVisible, "fifth state tab hidden");
foreach (string name in new[] { "DBottomLeftImageButton1", "DMerchantDlgHelp_", "DChangeState", "DSWTitleActive", "DSWTitleButton1", "DSWTitleButton2", "DSWTitleButton3", "DSWTitleButton4", "DSWTitlePageUp", "DSWTitlePageDown", "DSUSTitleActive", "DSUSTitleButton1", "DSUSTitleButton2", "DSUSTitleButton3", "DSUSTitleButton4", "DSUSTitlePageUp", "DSUSTitlePageDown", "DRecallHero", "DMyHeroState", "DMyHeroBag", "DRecallDeputyHero" })
    Check(!host.C(name).Visible, $"hidden control {name}");
Check(host.B("DUserState1").ImageType == Mir185ImageType.Prguse3Wil && host.B("DUserState1").Up == 207, "user state bg");
Check(host.B("DStateWin").ImageType == Mir185ImageType.Prguse3Wil && host.B("DStateWin").Up == 207, "state bg");
Check(host.OwnedButtons.Count == 2 && form.PreviousButton is not null && form.NextButton is not null, "arrow children created");
Check(form.PreviousButton!.Left == 7 && form.PreviousButton.Top == 128 && form.PreviousButton.Down == 373, "previous button setup");
Check(form.NextButton!.Left == 7 && form.NextButton.Top == 187 && form.NextButton.Down == 372, "next button setup");
Check(form.PreviousButton.ClickCount == Mir185ClickSound.Glass && ReferenceEquals(form.PreviousButton.OnGetImage, host.B("DStateWin").OnGetImage), "previous inherited image and sound");

var pages = (Host.Page)host.C("DStatePageControl");
pages.ActivePageIndex = 0;
form.DPrevStateClick(null, 0, 0);
Check(pages.ActivePageIndex == 3, "previous wraps at zero");
form.DNextStateClick(null, 0, 0);
Check(pages.ActivePageIndex == 0, "next wraps at three");
pages.ActivePageIndex = 1;
form.DPrevStateClick(null, 0, 0);
Check(pages.ActivePageIndex == 0, "previous decrements");
pages.ActivePageIndex = 2;
form.DNextStateClick(null, 0, 0);
Check(pages.ActivePageIndex == 3, "next increments");
pages.ActivePageIndex = 5;
form.DPrevStateClick(null, 0, 0);
Check(pages.ActivePageIndex == 4, "source preserves out-of-range previous decrement");
form.DNextStateClick(null, 0, 0);
Check(pages.ActivePageIndex == 0, "source out-of-range next wraps");

form.LoadFromStream(stream);
Check(host.OwnedButtons.Count == 4, "repeated load creates another arrow pair as Delphi does");
Console.WriteLine("Mir185 window behavior checks passed.");

void CheckButton(string name, int down, int left, int top)
{
    var button = host.B(name);
    Check(button.ImageType == Mir185ImageType.PrguseWil && button.Up == -1 && button.Down == down, $"{name} images");
    Check(button.Left == left && button.Top == top && button.OnPaint is null, $"{name} position/paint");
}

sealed class Host : IMir185Host
{
    private readonly Dictionary<string, IMir185Control> controls = new(StringComparer.Ordinal);
    public Host()
    {
        string[] buttons = { "DLogin", "DLoginOK", "DLoginNew", "DLoginChgPw", "DUserState1", "DStateWin" };
        foreach (string name in buttons) controls[name] = new Button();
        foreach (string name in new[] { "DStateTabSheet5" }) controls[name] = new Tab();
        foreach (string name in new[] { "DStatePageControl" }) controls[name] = new Page();
        foreach (string name in new[] { "DImageButtonAccount", "DImageButtonPassWord", "DLoginClose", "DEdId_", "DEdPasswd_", "DBottomLeftImageButton1", "DMerchantDlgHelp_", "DChangeState", "DSWTitleActive", "DSWTitleButton1", "DSWTitleButton2", "DSWTitleButton3", "DSWTitleButton4", "DSWTitlePageUp", "DSWTitlePageDown", "DSUSTitleActive", "DSUSTitleButton1", "DSUSTitleButton2", "DSUSTitleButton3", "DSUSTitleButton4", "DSUSTitlePageUp", "DSUSTitlePageDown", "DRecallHero", "DMyHeroState", "DMyHeroBag", "DRecallDeputyHero" })
            controls[name] = new Control();
        B("DStateWin").OnGetImage = _ => { };
        B("DLoginOK").OnPaint = _ => { };
    }
    public GuiClientVersion ClientVersion { get; set; }
    public IReadOnlyDictionary<string, IMir185Control> Controls => controls;
    public Action<object?, Mir185ClickSound>? LoginNewClickSound { get; } = (_, _) => { };
    public List<IMir185ImageButton> OwnedButtons { get; } = new();
    public int BaseLoadCalls { get; private set; }
    public IMir185Control C(string name) => controls[name];
    public Button B(string name) => (Button)controls[name];
    public void BaseLoadFromStream(Stream stream) { _ = stream.ReadByte(); BaseLoadCalls++; }
    public IMir185ImageButton CreateImageButton(IMir185ImageButton owner)
    {
        var button = new Button();
        OwnedButtons.Add(button);
        return button;
    }

    public class Control : IMir185Control { public bool Visible { get; set; } = true; public int Left { get; set; } public int Top { get; set; } }
    public sealed class Tab : Control, IMir185TabSheet { public bool TabVisible { get; set; } = true; }
    public sealed class Page : Control, IMir185PageControl { public int ActivePageIndex { get; set; } }
    public sealed class Button : Control, IMir185ImageButton
    {
        public Mir185ImageType ImageType { get; set; }
        public int Up { get; set; }
        public int Hot { get; set; }
        public int Down { get; set; }
        public int Disabled { get; set; }
        public int Checked { get; set; }
        public bool Designing { get; set; }
        public Action<IMir185ImageButton>? OnGetImage { get; set; }
        public Action<IMir185ImageButton>? OnPaint { get; set; }
        public Action<object?, int, int>? OnClick { get; set; }
        public Action<object?, Mir185ClickSound>? OnClickSound { get; set; }
        public Mir185ClickSound ClickCount { get; set; }
        public List<IMir185ImageButton> Children { get; } = new();
        public void AddOwnedButton(IMir185ImageButton button) => Children.Add(button);
    }
}
