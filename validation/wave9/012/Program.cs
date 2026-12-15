using GameOfGeeM2.CSharp.ClientHge.DxComponent;
using GameOfGeeM2.CSharp.ClientHge.GUI.Mir;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new Host();
var form = new T185Windows(host);
Check(host.ClientVersion == GuiClientVersion.Cv185, "constructor selects client version 185");

using var stream = new MemoryStream([1, 2, 3]);
form.LoadFromStream(stream);
Check(ReferenceEquals(stream, host.LoadedStream) && host.BaseLoadCalls == 1,
    "inherited stream loader runs first and receives the same stream");

foreach (string name in new[]
{
    "DImageButtonAccount", "DImageButtonPassWord", "DBottomLeftImageButton1", "DMerchantDlgHelp_",
    "DChangeState", "DSWTitleActive", "DSWTitleButton1", "DSWTitleButton2", "DSWTitleButton3",
    "DSWTitleButton4", "DSWTitlePageUp", "DSWTitlePageDown", "DSUSTitleActive", "DSUSTitleButton1",
    "DSUSTitleButton2", "DSUSTitleButton3", "DSUSTitleButton4", "DSUSTitlePageUp", "DSUSTitlePageDown",
    "DRecallHero", "DMyHeroState", "DMyHeroBag", "DRecallDeputyHero"
})
    Check(!host.Control(name).Visible, $"{name} is hidden");

Check(host.Button("DLogin").ImageType == Mir185ImageType.PrguseWil && host.Button("DLogin").Up == 60,
    "login button image");
CheckButton("DLoginOK", 62, 169, 163);
CheckButton("DLoginNew", 61, 25, 207);
CheckButton("DLoginChgPw", 53, 130, 207);
Check(host.Button("DLoginOK").OnPaint is null && host.Button("DLoginNew").OnPaint is null &&
      host.Button("DLoginChgPw").OnPaint is null, "pressed button paint handlers cleared");
Check(host.Control("DLoginClose").Left == 252 && host.Control("DLoginClose").Top == 28,
    "close button location");
Check(host.Control("DEdId_").Left == 98 && host.Control("DEdId_").Top == 85 &&
      host.Control("DEdPasswd_").Left == 98 && host.Control("DEdPasswd_").Top == 117,
    "credential edit locations");
Check(host.Button("DUserState1").ImageType == Mir185ImageType.Prguse3Wil && host.Button("DUserState1").Up == 207,
    "user-state image");
Check(host.Button("DStateWin").ImageType == Mir185ImageType.Prguse3Wil && host.Button("DStateWin").Up == 207,
    "state-window image");
Check(host.Control("DStateTabSheet5") is IMir185TabSheet { TabVisible: false }, "fifth state tab hidden");

IMir185ImageButton previous = form.PreviousButton ?? throw new Exception("previous button not created");
IMir185ImageButton next = form.NextButton ?? throw new Exception("next button not created");
Check(host.CreatedButtons == 2 && host.Button("DStateWin").Owned.SequenceEqual(new[] { previous, next }),
    "arrow buttons are created and owned by state window in order");
Check(previous.Designing == false && next.Designing == false &&
      previous.ImageType == Mir185ImageType.PrguseWil && next.ImageType == Mir185ImageType.PrguseWil,
    "arrow design and image mode");
Check(previous.Down == 373 && previous.Left == 7 && previous.Top == 128 &&
      next.Down == 372 && next.Left == 7 && next.Top == 187, "arrow states and locations");
Check(ReferenceEquals(previous.OnGetImage, host.Button("DStateWin").OnGetImage) &&
      ReferenceEquals(next.OnGetImage, host.Button("DStateWin").OnGetImage), "arrow image callbacks copied from state window");
Check(ReferenceEquals(previous.OnClickSound, host.LoginNewClickSound) &&
      ReferenceEquals(next.OnClickSound, host.LoginNewClickSound) &&
      previous.ClickCount == Mir185ClickSound.Glass && next.ClickCount == Mir185ClickSound.Glass,
    "arrow click sound and click count");

host.Page.ActivePageIndex = 0;
previous.OnClick!(null, 1, 2);
Check(host.Page.ActivePageIndex == 3, "previous wraps zero to page three");
host.Page.ActivePageIndex = 2;
previous.OnClick!(null, 1, 2);
Check(host.Page.ActivePageIndex == 1, "previous decrements middle page");
host.Page.ActivePageIndex = 3;
next.OnClick!(null, 1, 2);
Check(host.Page.ActivePageIndex == 0, "next wraps page three to zero");
host.Page.ActivePageIndex = 1;
next.OnClick!(null, 1, 2);
Check(host.Page.ActivePageIndex == 2, "next increments middle page");

form.LoadFromStream(stream);
Check(host.BaseLoadCalls == 2 && host.CreatedButtons == 4 && host.Button("DStateWin").Owned.Count == 4,
    "each stream load runs inherited load and creates a new owned arrow pair");

Console.WriteLine("Mir185Windows source-order, controls, image buttons, ownership, and page-wrap checks passed.");

void CheckButton(string name, int down, int left, int top)
{
    IMir185ImageButton button = host.Button(name);
    Check(button.ImageType == Mir185ImageType.PrguseWil && button.Up == -1 && button.Down == down &&
          button.Left == left && button.Top == top, $"{name} pressed state and location");
}

sealed class Host : IMir185Host
{
    private readonly Dictionary<string, IMir185Control> _controls = new(StringComparer.Ordinal);

    public Host()
    {
        foreach (string name in new[]
        {
            "DLogin", "DImageButtonAccount", "DImageButtonPassWord", "DLoginOK", "DLoginNew", "DLoginChgPw",
            "DLoginClose", "DEdId_", "DEdPasswd_", "DBottomLeftImageButton1", "DMerchantDlgHelp_",
            "DChangeState", "DSWTitleActive", "DSWTitleButton1", "DSWTitleButton2", "DSWTitleButton3",
            "DSWTitleButton4", "DSWTitlePageUp", "DSWTitlePageDown", "DSUSTitleActive", "DSUSTitleButton1",
            "DSUSTitleButton2", "DSUSTitleButton3", "DSUSTitleButton4", "DSUSTitlePageUp", "DSUSTitlePageDown",
            "DUserState1", "DStateWin", "DStatePageControl", "DStateTabSheet5", "DRecallHero", "DMyHeroState", "DMyHeroBag",
            "DRecallDeputyHero"
        })
            _controls.Add(name, name switch
            {
                "DStateTabSheet5" => new TabSheet(),
                "DStatePageControl" => Page,
                "DLoginClose" or "DEdId_" or "DEdPasswd_" => new Control(),
                _ => new Button()
            });

        Button("DStateWin").OnGetImage = _ => ImageCallbackCount++;
        LoginNewClickSound = (_, sound) => LastSound = sound;
    }

    public GuiClientVersion ClientVersion { get; set; }
    public IReadOnlyDictionary<string, IMir185Control> Controls => _controls;
    public Action<object?, Mir185ClickSound>? LoginNewClickSound { get; }
    public int BaseLoadCalls { get; private set; }
    public Stream? LoadedStream { get; private set; }
    public int CreatedButtons { get; private set; }
    public int ImageCallbackCount { get; private set; }
    public Mir185ClickSound? LastSound { get; private set; }
    public PageControl Page { get; } = new();

    public void BaseLoadFromStream(Stream stream) { BaseLoadCalls++; LoadedStream = stream; }

    public IMir185ImageButton CreateImageButton(IMir185ImageButton owner)
    {
        CreatedButtons++;
        return new Button();
    }

    public IMir185Control Control(string name) => _controls[name];
    public Button Button(string name) => (Button)_controls[name];

}

class Control : IMir185Control
{
    public bool Visible { get; set; } = true;
    public int Left { get; set; }
    public int Top { get; set; }
}

sealed class TabSheet : Control, IMir185TabSheet { public bool TabVisible { get; set; } = true; }

sealed class Button : Control, IMir185ImageButton
{
    public Mir185ImageType ImageType { get; set; }
    public int Up { get; set; }
    public int Hot { get; set; }
    public int Down { get; set; }
    public int Disabled { get; set; }
    public int Checked { get; set; }
    public bool Designing { get; set; } = true;
    public Action<IMir185ImageButton>? OnPaint { get; set; }
    public Action<IMir185ImageButton>? OnGetImage { get; set; }
    public Action<object?, int, int>? OnClick { get; set; }
    public Action<object?, Mir185ClickSound>? OnClickSound { get; set; }
    public Mir185ClickSound ClickCount { get; set; }
    public List<IMir185ImageButton> Owned { get; } = [];
    public void AddOwnedButton(IMir185ImageButton button) => Owned.Add(button);
}

sealed class PageControl : Control, IMir185PageControl { public int ActivePageIndex { get; set; } }

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent
{
    public enum GuiClientVersion : byte { Cv176, Cv185, CvHero, CvSerial, CvMirSequel, CvMirNewUi205 }
}
