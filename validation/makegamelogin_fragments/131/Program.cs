using GameOfGeeM2.CSharp.MakeGameLogin;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var form = new object();
var host = new FormCreateHost();
TFrmLoginSkin_FormCreate.Execute(host, form);

Check(ReferenceEquals(host.AttachedForm, form), "background picture callback is bound to the constructed instance");
Check(ReferenceEquals(host.StoredSkinForm, form), "skin object is stored on the constructed instance, not a global form");
Check(ReferenceEquals(host.StoredSkin, host.InitializedSkin), "the exact stored skin object is initialized");
Check(host.Events.Take(4).SequenceEqual(["background.attach", "skin.create", "skin.assign", "skin.initialize"]),
    "event, skin construction, assignment, and skin defaults follow source order");

TFrmLoginSkinDesignPanelField[] expectedPanels =
[
    TFrmLoginSkinDesignPanelField.PnlCtrlsMain,
    TFrmLoginSkinDesignPanelField.PnlCtrlsSetting,
    TFrmLoginSkinDesignPanelField.PnlCtrlsNewAccount,
    TFrmLoginSkinDesignPanelField.PnlCtrlsChangePassword,
    TFrmLoginSkinDesignPanelField.PnlCtrlsGetBackPassword,
    TFrmLoginSkinDesignPanelField.PnlCtrlsEditServer,
    TFrmLoginSkinDesignPanelField.PnlCtrlsSetting
];
Check(host.PanelLookups.SequenceEqual(expectedPanels), "all DFM panel fields are set up in exact source order, including duplicate Setting pass");
Check(host.Surfaces.All(surface => surface.ActiveWrites.SequenceEqual([true]) ||
                                   (ReferenceEquals(surface, host.Panels[TFrmLoginSkinDesignPanelField.PnlCtrlsSetting].Surface) && surface.ActiveWrites.SequenceEqual([true, true]))),
    "each referenced surface is activated once per original call");
Check(host.Selectors.Where(x => x is not null).Cast<Selector>().All(selector => selector.WidthWrites.All(width => width == 6)),
    "only TJvDesignSelector adapters receive HandleWidth=6");
var expectedSetupEvents = new List<string>();
foreach (TFrmLoginSkinDesignPanelField field in expectedPanels)
{
    expectedSetupEvents.Add("panel.get:" + field);
    expectedSetupEvents.Add("surface.active:True");
    expectedSetupEvents.Add("surface.selector:" + field);
    if (field != TFrmLoginSkinDesignPanelField.PnlCtrlsSetting) expectedSetupEvents.Add("selector.width:6");
}
Check(host.Events.Skip(4).Take(expectedSetupEvents.Count).SequenceEqual(expectedSetupEvents),
    "each panel executes Surface lookup, activation, selector lookup and conditional HandleWidth in source order");
var expectedTail = new List<string> { "page.host", "page.clear", "page.index" };
foreach (LoginSkinEditorObject entry in TFrmLoginSkin_pgcMainChange.GetPageObjects(0))
{
    expectedTail.Add("component.get:" + entry.ComponentField);
    expectedTail.Add("page.add:" + entry.ComponentField);
}
Check(host.Events.Skip(4 + expectedSetupEvents.Count).SequenceEqual(expectedTail),
    "the initial object-list refresh follows all panel setup and resolves/adds each component in source order");

// The DFM explicitly sets ActivePage = tsMain. The final inherited call therefore populates
// main-page rows, preserving references to the supplied controls rather than synthesizing new ones.
Check(host.ActivePageIndex == 0 && host.ObjectRows.Count == 23, "DFM default page is main and populates 23 object rows");
Check(host.ObjectRows[0].DisplayName == "最小化按钮" && host.ObjectRows[0].ComponentField == "btnMinimize", "initial page uses the existing pgcMainChange row order");
Check(host.ObjectRows[^1].DisplayName == "取消更新" && host.ObjectRows[^1].ComponentField == "btnCancel", "initial page last row matches source handler");
Check(ReferenceEquals(host.ObjectRows[0].Component, host.Components["btnMinimize"]), "page rows point at the exact existing DFM component instances");

// FormCreate delegates default values/resources to the established LoginSkinData helper.
// Check only source-recovered byte defaults; unavailable embedded resources remain absent.
LoginSkinData skin = (LoginSkinData)host.InitializedSkin!;
Check(skin.Data.Length == LoginSkinData.InstanceSize && skin.GetByte(4) == 1, "initialized skin block size and active byte");
Check(skin.GetInt32(0x677) == 0x004080FF && skin.GetInt32(0x67B) == 0x0000FF00 && skin.GetInt32(0x67F) == 0x000000FF,
    "recovered color defaults");
Check(skin.GetInt32(5) == 0x395 && skin.GetInt32(9) == 0x05F && skin.GetInt32(13) == 0x01A && skin.GetInt32(17) == 0x01A,
    "first main-page skin bounds default");
Check(skin.GetInt32(5 + 0x37 * 22) == 0x260 && skin.GetInt32(5 + 0x37 * 22 + 12) == 0x29,
    "last documented skin bounds entry");
Check(skin.Data.Span.Slice(0x15, 5).SequenceEqual(new byte[] { 0x04, 0xCB, 0xCE, 0xCC, 0xE5 }),
    "documented GBK Song-font short-string template");
Check(skin.GetByte(5 + 0x37 * 22 + 0x2E) == 0 && skin.GetByte(5 + 0x37 * 23 + 0x2E) == 1,
    "skin record page flags switch at record 23");
Check(skin.GetInt32(0x6CA) == 14 && skin.GetInt32(0x6CE) == 0x737373 && skin.GetInt32(0x6D2) == 0x737373,
    "server-tree type/colour defaults");
Check(skin.MarqueeType == "png" && skin.Streams.Count == 53, "skin stream/default image slots initialized");
string[] buttonNames = ["Minimize", "Close", "StartRun", "Setting", "HomePage", "AddServer", "NewAccount", "ChangePwd", "GetBackPwd", "GameExit", "Cancel"];
var expectedResources = new List<string> { "MainBG" };
for (int i = 0; i < buttonNames.Length; i++)
{
    expectedResources.Add(buttonNames[i] + "0");
    expectedResources.Add(buttonNames[i] + "1");
    expectedResources.Add(buttonNames[i] + "2");
    if (i >= 2 && i != 9) expectedResources.Add(buttonNames[i] + "3");
}
expectedResources.AddRange(["Progress0", "Progress1", "Progress0", "Progress2", "CustomerService0", "CustomerService1", "CustomerService2"]);
Check(host.ResourceNames.SequenceEqual(expectedResources), "documented resource-name and offset initialization sequence; absent executable resources are not fabricated");

// Initialization errors propagate immediately: no panel operation or page refresh may follow.
var failingHost = new FormCreateHost { ThrowDuringSkinInitialize = true };
try
{
    TFrmLoginSkin_FormCreate.Execute(failingHost, form);
    throw new InvalidOperationException("skin initialization failure should propagate");
}
catch (ApplicationException ex) when (ex.Message == "skin init")
{
    Check(failingHost.Events.SequenceEqual(["background.attach", "skin.create", "skin.assign", "skin.initialize"]),
        "skin initialization failure stops before panel setup and initial page refresh");
}

Console.WriteLine("MakeGameLogin fragment 131 FormCreate checks passed.");

sealed class FormCreateHost : ITFrmLoginSkinFormCreateHost, ITFrmLoginSkinPgcMainChangeHost
{
    private readonly object _backgroundChange = new();
    private readonly Dictionary<TFrmLoginSkinDesignPanelField, PanelAdapter> _panels = new();
    private readonly List<Selector> _selectors = [];
    private readonly List<(string DisplayName, string ComponentField, object Component)> _rows = new();

    public FormCreateHost()
    {
        foreach (TFrmLoginSkinDesignPanelField field in Enum.GetValues<TFrmLoginSkinDesignPanelField>().Distinct())
        {
            // DFM confirms these six existing TJvDesignPanel components.
            object selector;
            if (field == TFrmLoginSkinDesignPanelField.PnlCtrlsSetting) selector = new object();
            else
            {
                var designSelector = new Selector(Events);
                _selectors.Add(designSelector);
                selector = designSelector;
            }
            _panels.Add(field, new PanelAdapter(field, new Surface(field, selector, Events)));
        }
        foreach (LoginSkinEditorObject entry in TFrmLoginSkin_pgcMainChange.GetPageObjects(0))
            Components.Add(entry.ComponentField, new Component(entry.ComponentField));
    }

    public List<string> Events { get; } = [];
    public List<TFrmLoginSkinDesignPanelField> PanelLookups { get; } = [];
    public List<Selector> Selectors => _selectors;
    public IReadOnlyList<Surface> Surfaces => _panels.Values.Select(p => p.Surface).ToArray();
    public Dictionary<TFrmLoginSkinDesignPanelField, PanelAdapter> Panels => _panels;
    public Dictionary<string, Component> Components { get; } = new(StringComparer.Ordinal);
    public IReadOnlyList<(string DisplayName, string ComponentField, object Component)> ObjectRows => _rows;
    public List<string> ResourceNames { get; } = [];
    public object? AttachedForm { get; private set; }
    public object? StoredSkinForm { get; private set; }
    public object? StoredSkin { get; private set; }
    public object? InitializedSkin { get; private set; }
    public int ActivePageIndex { get { Events.Add("page.index"); return 0; } } // DFM ActivePage = tsMain.
    public bool ThrowDuringSkinInitialize { get; init; }
    public void NotePageHost() => Events.Add("page.host");

    public void AttachBackgroundChangeHandler(object form)
    {
        Events.Add("background.attach");
        AttachedForm = form;
        _ = _backgroundChange; // host represents the method delegate tied to this same instance.
    }

    public object CreateSkinData()
    {
        Events.Add("skin.create");
        return new LoginSkinData(initializeDefaults: false);
    }

    public void SetSkinData(object form, object skinData)
    {
        Events.Add("skin.assign");
        StoredSkinForm = form;
        StoredSkin = skinData;
    }

    public void InitializeSkinData(object skinData)
    {
        Events.Add("skin.initialize");
        if (ThrowDuringSkinInitialize) throw new ApplicationException("skin init");
        var skin = (LoginSkinData)skinData;
        skin.InitializeDefaults();
        skin.LoadDefaultResources(name => { ResourceNames.Add(name); return null; });
        InitializedSkin = skinData;
    }

    public ITFrmLoginSkinFormCreatePanel GetPanel(object form, TFrmLoginSkinDesignPanelField field)
    {
        Events.Add("panel.get:" + field);
        PanelLookups.Add(field);
        return _panels[field];
    }

    public ITFrmLoginSkinPgcMainChangeHost GetPageChangeHost(object form)
    {
        NotePageHost();
        return this;
    }

    public void ClearObjectItems()
    {
        Events.Add("page.clear");
        _rows.Clear();
    }

    public object GetComponent(string componentField)
    {
        Events.Add("component.get:" + componentField);
        return Components[componentField];
    }

    public void AddObject(string displayName, object component)
    {
        var item = Components.Values.Single(entry => ReferenceEquals(entry, component));
        Events.Add("page.add:" + item.Field);
        _rows.Add((displayName, item.Field, component));
    }

}

sealed class Component(string field)
{
    public string Field { get; } = field;
}

sealed class PanelAdapter(TFrmLoginSkinDesignPanelField field, Surface surface) : ITFrmLoginSkinFormCreatePanel
{
    public TFrmLoginSkinDesignPanelField Field { get; } = field;
    public Surface Surface { get; } = surface;
    ITFrmLoginSkinFormCreateSurface ITFrmLoginSkinFormCreatePanel.Surface => Surface;
}

sealed class Surface(TFrmLoginSkinDesignPanelField field, object? selector, List<string> events) : ITFrmLoginSkinFormCreateSurface
{
    private bool _active;
    public TFrmLoginSkinDesignPanelField Field { get; } = field;
    public List<bool> ActiveWrites { get; } = [];
    public object? Selector
    {
        get { events.Add("surface.selector:" + Field); return selector; }
    }
    public bool Active
    {
        get => _active;
        set { _active = value; ActiveWrites.Add(value); events.Add("surface.active:" + value); }
    }
}

sealed class Selector(List<string> events) : ITFrmLoginSkinFormCreateSelector
{
    private int _handleWidth;
    public List<int> WidthWrites { get; } = [];
    public int HandleWidth
    {
        get => _handleWidth;
        set { _handleWidth = value; WidthWrites.Add(value); events.Add("selector.width:" + value); }
    }
}
