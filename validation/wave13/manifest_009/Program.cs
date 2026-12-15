using System.Buffers.Binary;
using System.Drawing;
using System.Globalization;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;
using GameOfGeeM2.CSharp.ClientHge.DxComponent.GfxFonts;

CheckDelphiFixtures();
CheckTrackBar();
CheckGfxFonts();
CheckGuiManage();
CheckLoginDialog();
Console.WriteLine("wave13 manifest 009 checks passed");

static void CheckDelphiFixtures()
{
    string dir = Path.Combine(AppContext.BaseDirectory, "Delphi");
    string trackBar = File.ReadAllText(Path.Combine(dir, "DXTrackBar.pas"));
    string fonts = File.ReadAllText(Path.Combine(dir, "GfxFonts.pas"));
    string gui = File.ReadAllText(Path.Combine(dir, "GuiManage.pas"));
    string login = File.ReadAllText(Path.Combine(dir, "LoginDlg.pas"));
    Check(trackBar.Contains("Step := nW / (FMax - FMin)", StringComparison.Ordinal) &&
          trackBar.Contains("nY := (vRect.Bottom - vRect.Top - nH) div 2", StringComparison.Ordinal),
        "trackbar fixture retains source thumb mapping and vertical centering");
    Check(fonts.Contains("if Pos(WideCR, Text) > 0", StringComparison.Ordinal) &&
          fonts.Contains("TextList.Text := Text", StringComparison.Ordinal) &&
          fonts.Contains("Result := Max(FFontHeight, FDoubleFontHeight)", StringComparison.Ordinal),
        "font fixture retains source CR line parsing and wide-character height branch");
    Check(gui.Contains("procedure TGuiManage.LoadComponent", StringComparison.Ordinal) &&
          gui.Contains("t_Memo: DxControl := TDxMemo.Create(AOwner)", StringComparison.Ordinal),
        "GUI fixture contains source property reader and supported memo control");
    Check(login.Contains("g_ClientVersion := TClientVersion(IniFile.ReadInteger", StringComparison.Ordinal) &&
          login.Contains("g_ClientVersion := TClientVersion(RadioGroup.ItemIndex)", StringComparison.Ordinal),
        "login fixture uses direct Delphi enum casts");
    Check(fonts.Contains("FList := THashTable.Create(1000)", StringComparison.Ordinal) &&
          fonts.Contains("procedure TGfxFontTextures.Add(const Text: string; Texture: TGfxFontTexture);", StringComparison.Ordinal) &&
          fonts.Contains("FList.Add(Text, Text, Texture)", StringComparison.Ordinal),
        "font cache fixture retains 1000-bucket table and duplicate-preserving Add call");
}

static void CheckTrackBar()
{
    var host = new TrackBarHost();
    var bar = new TDxTrackBar(host);
    var images = new TrackBarImages();
    bar.SliderIndex.Image = images;
    bar.SliderIndex.Up = 0;
    bar.ImageIndex.Image = images;
    bar.ImageIndex.Up = 1;
    bar.ImageIndex.Down = 2;
    bar.Position = 5;
    var changes = 0;
    var changed = 0;
    bar.OnChanggingPosition += _ => changes++;
    bar.OnChangedPosition += _ => changed++;

    bar.Paint();
    Check(host.Paints == 1 && host.Frames == 1 && host.Draws.SequenceEqual(new[] { new Point(55, 26) }),
        "trackbar paints base/frame and maps thumb across travel width");
    Check(host.Clips.Count == 2 && host.Clips[0] == new Rectangle(10, 20, 100, 20) &&
          host.Clips[1].Right == 60, "track background and progress clips match Delphi source geometry");

    bar.MouseMove(0, 60, 30);
    Check(bar.IsHotSlider && host.Moves == 1, "hover detects slider and calls base move");
    bar.MouseDown(TrackBarMouseButton.Right, 0, 60, 30);
    bar.MouseMove(0, 110, 30);
    bar.MouseMove(0, -50, 30);
    Check(bar.Position == 0 && changes == 2 && host.Moves == 1,
        "drag suppresses base move and clamps each changing event");
    bar.MouseUp(TrackBarMouseButton.Right, 0, -50, 30);
    bar.DoMouseUp();
    Check(changed == 2 && host.MouseUps == 2 && bar.CanMove,
        "mouse-up and capture-loss emit changed and release movement lock");
}

static void CheckGfxFonts()
{
    CultureInfo saved = CultureInfo.CurrentCulture;
    try
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        using var fonts = new TGfxTextureFonts();
        fonts.Add("ıFont", 9);
        fonts.Add("IFONT", 9);
        fonts.Add("ifont", 9);
        Check(fonts.Count == 3,
            "font names use Delphi locale-independent ASCII CompareText policy");
        fonts.SetFont("ifont", 9);
        Check(ReferenceEquals(GfxFontGlobals.GfxTextureFont, fonts[2]),
            "SetFont selects the case-insensitive ASCII match");
        fonts.Add("IFONT", 9, GfxFontStyle.Bold);
        Check(fonts.Count == 4, "font size and style are part of identity");
    }
    finally { CultureInfo.CurrentCulture = saved; }

    using var owner = new TGfxTextureFonts();
    var measured = new TGfxTextureFont(owner, new FixedFontRenderer());
    try
    {
        measured.Initialize();
        Check(measured.TextWidth("ab") == 12 && measured.TextWidth("一") == 6,
            "font width follows Delphi UnicodeString/WideString code-unit counts");
        Check(measured.TextHeight("一") == 12 && measured.TextHeight("a") == 12,
            "font height follows Delphi UnicodeString/WideString code-unit counts");
    }
    finally { measured.Dispose(); }
}

static void CheckGuiManage()
{
    var registry = new GuiRuntimeControlRegistry();
    foreach (GuiControlRecordType type in GuiRuntimeControlRegistry.SupportedTypes)
        registry.Register(type, _ => new GuiControl(type));
    var payloads = new FixedPayloadReader(new Dictionary<GuiControlRecordType, int>
    {
        [GuiControlRecordType.Form] = 2,
        [GuiControlRecordType.Button] = 1,
        [GuiControlRecordType.TabSheet] = 0
    });
    var loader = new DxGuiManageLoader(registry, payloads, Encoding.ASCII);
    var owner = new GuiControl(GuiControlRecordType.None) { ImageProvider = (Action)(() => { }) };
    byte[] bytes = Record((byte)GuiControlRecordType.Form, "root", 1, [10, 11])
        .Concat(Record((byte)GuiControlRecordType.Button, "child", 0, [12])).ToArray();
    using var input = new MemoryStream(bytes);
    var roots = loader.LoadFromStream(input, owner, 2022);
    var root = (GuiControl)roots.Single();
    Check(root.Left == 7 && root.Top == 12 && root.Width == 30 && root.Height == 40 && root.Children.Count == 1,
        "GUI loader reads aligned Delphi header and recursive child structure");
    Check(root.Payload.SequenceEqual(new byte[] { 10, 11 }) && ((GuiControl)root.Children[0]).Payload.SequenceEqual(new byte[] { 12 }) &&
          ReferenceEquals(root.ImageProvider, owner.ImageProvider) && input.Position == input.Length,
        "GUI loader delegates exact payload order and inherits image resolver");

    var pageFactory = new GuiRuntimeControlRegistry();
    pageFactory.Register(GuiControlRecordType.PageControl, _ => new PageControl());
    pageFactory.Register(GuiControlRecordType.TabSheet, _ => new GuiControl(GuiControlRecordType.TabSheet));
    using var pages = new MemoryStream(Record((byte)GuiControlRecordType.PageControl, "pages", 1, [])
        .Concat(Record((byte)GuiControlRecordType.TabSheet, "first", 0, [])).ToArray());
    var pageRoot = (PageControl)new DxGuiManageLoader(pageFactory,
        new FixedPayloadReader(new Dictionary<GuiControlRecordType, int>
        {
            [GuiControlRecordType.PageControl] = 0,
            [GuiControlRecordType.TabSheet] = 0
        }), Encoding.ASCII).LoadFromStream(pages, new GuiControl(GuiControlRecordType.None)).Single();
    Check(pageRoot.ActivePageIndex == 0, "first tab activates page zero");
    Check(GuiRuntimeControlRegistry.SupportedTypes.SequenceEqual(new[]
    {
        GuiControlRecordType.Form, GuiControlRecordType.Button, GuiControlRecordType.Edit,
        GuiControlRecordType.Label, GuiControlRecordType.Grid, GuiControlRecordType.ChatMemo,
        GuiControlRecordType.PopupMenu, GuiControlRecordType.ComboBox, GuiControlRecordType.PageControl,
        GuiControlRecordType.TabSheet, GuiControlRecordType.TreeView, GuiControlRecordType.ListView
    }), "registry matches Delphi NewDxControl cases");
}

static void CheckLoginDialog()
{
    var ini = new FakeIni();
    ini.Values[("Setup", "ClientVersion")] = "3";
    ini.Values[("Setup", "D3DFormat")] = "true";
    ini.Values[("Directory", "3")] = "serial-dir";
    ini.Values[("FileNames", "0")] = "main.wil";
    ini.Values[("FileNames", "1")] = "";
    var host = new FakeLoginHost(ini);
    var model = new ClientLoginDialogModel(host);
    model.Load();
    Check(model.RadioIndex == 3 && model.GamePathText == "serial-dir" && model.D3DChecked,
        "login initialization restores enum, path and D3D state");
    Check(model.SelectVersion(0) && model.GamePathText == "default-dir" && !model.SelectVersion(6),
        "radio group changes directory and rejects stale ordinal safely");
    model.SetD3DFormat(false);
    model.GamePathText = " \tchosen-dir\0 \r\n";
    model.Confirm();
    Check(host.MirDataDirectory == "chosen-dir" && host.MirDataDirectories[0] == "chosen-dir" &&
          ini.Values[("Setup", "ClientVersion")] == "0" && ini.Values[("Setup", "D3DFormat")] == "false",
        "OK trims with Delphi SysUtils semantics and writes active settings");
    Check(ini.Values[("Directory", "3")] == "serial-dir" && host.FileNameList.SequenceEqual(new[] { new GuiFileNameEntry("main.wil", 0) }),
        "OK preserves inactive paths and appends configured filenames with source index");

    var cancelHost = new FakeLoginHost(new FakeIni()) { MirDataDirectory = "missing-path", PickerResult = null };
    var cancel = new ClientLoginDialogModel(cancelHost);
    cancel.Load();
    Check(!cancel.Browse(new FakeOwner()) && cancel.IsClosed && cancel.ModalResult == ClientLoginResult.No &&
          cancelHost.PickerInitial == string.Empty, "browse cancel closes with mrNo and clears invalid initial path");
}

static byte[] Header(byte type, string name, int children)
{
    byte[] bytes = new byte[40];
    bytes[0] = type;
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), 7);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), 12);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), 30);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 40);
    bytes[20] = bytes[21] = bytes[22] = bytes[23] = bytes[24] = 1;
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(28), Encoding.ASCII.GetByteCount(name));
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(32), 4);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(36), children);
    return bytes;
}

static byte[] Record(byte type, string name, int children, byte[] payload)
{
    using var stream = new MemoryStream();
    stream.Write(Header(type, name, children));
    stream.Write(Encoding.ASCII.GetBytes(name));
    stream.Write(payload);
    return stream.ToArray();
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Failed: " + message);
}

sealed class TrackBarImages : ITrackBarImages
{
    private readonly IGameTexture[] _textures =
    [new GameTexture(10, 8, nativeHandle: 0), new GameTexture(100, 20, nativeHandle: 1), new GameTexture(100, 20, nativeHandle: 2)];
    public IGameTexture? GetImage(int index, bool grayscale) => (uint)index < (uint)_textures.Length ? _textures[index] : null;
}

sealed class TrackBarHost : IDxTrackBarHost
{
    public Rectangle VirtualRect { get; } = new(10, 20, 100, 20);
    public Rectangle VisibleRect { get; } = new(10, 20, 100, 20);
    public int Width { get; set; } = 100;
    public int Height { get; set; } = 20;
    public bool Enabled => true;
    public bool Designing => true;
    public int BorderColorUp => 0;
    public int BlendMode => 0;
    public Action<TDxTrackBar>? OnStartPaint => null;
    public Action<TDxTrackBar>? OnPaint => null;
    public int Paints { get; private set; }
    public int Frames { get; private set; }
    public int Moves { get; private set; }
    public int MouseUps { get; private set; }
    public List<Rectangle> Clips { get; } = [];
    public List<Point> Draws { get; } = [];
    public void BasePaint() => Paints++;
    public void DrawDesignFrame(Rectangle virtualRect, Rectangle visibleRect, int color) => Frames++;
    public void DrawClippedImage(Rectangle destination, Rectangle virtualRect, Rectangle clipRect, IGameTexture texture, int blendMode) => Clips.Add(clipRect);
    public void DrawImage(int x, int y, IGameTexture texture, int blendMode) => Draws.Add(new Point(x, y));
    public void BaseMouseDown(TrackBarMouseButton button, int shift, int x, int y) { }
    public void BaseMouseMove(int shift, int x, int y) => Moves++;
    public void BaseMouseUp(TrackBarMouseButton button, int shift, int x, int y) => MouseUps++;
    public void BaseDoMouseUp() => MouseUps++;
}

sealed class FixedFontRenderer : IGfxFontRenderer
{
    public GfxFontMetrics Measure(string fontName, int size, GfxFontStyle style) => new(6, 12, 7, 12, 16, 14);
    public IGameTexture? CreateTextTexture(string fontName, int size, GfxFontStyle style, string text, int width, int height) => null;
    public void DrawColor(int x, int y, IGameTexture texture, uint color) { }
    public void FillRect(int x, int y, int width, int height, uint color) { }
    public void ReleaseTexture(IGameTexture texture) { }
}

class GuiControl(GuiControlRecordType type) : IGuiRuntimeControl
{
    private readonly List<IGuiRuntimeControl> _children = [];
    public GuiControlRecordType ControlType { get; } = type;
    public string Name { get; set; } = string.Empty;
    public int Left { get; set; }
    public int Top { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public bool Enabled { get; set; }
    public bool Visible { get; set; }
    public bool Transparent { get; set; }
    public bool EnableFocus { get; set; }
    public bool Floating { get; set; }
    public int Tag { get; set; }
    public Delegate? ImageProvider { get; set; }
    public IReadOnlyList<IGuiRuntimeControl> Children => _children;
    public byte[] Payload { get; private set; } = [];
    public void AddChild(IGuiRuntimeControl child) => _children.Add(child);
    public void ApplySerializedPayload(ReadOnlyMemory<byte> payload, int guiVersion) => Payload = payload.ToArray();
}

sealed class PageControl() : GuiControl(GuiControlRecordType.PageControl), IGuiRuntimePageControl
{
    public int ActivePageIndex { get; set; } = -1;
}

sealed class FixedPayloadReader(IReadOnlyDictionary<GuiControlRecordType, int> lengths) : IGuiRuntimePayloadReader
{
    public ReadOnlyMemory<byte> ReadPayload(Stream stream, GuiControlRecordType type, int guiVersion)
    {
        byte[] result = new byte[lengths[type]];
        stream.ReadExactly(result);
        return result;
    }
}

sealed class FakeIni : IClientConfigIni
{
    public Dictionary<(string Section, string Key), string> Values { get; } = [];
    public int ReadInteger(string section, string key, int defaultValue) => Values.TryGetValue((section, key), out string? value) && int.TryParse(value, out int parsed) ? parsed : defaultValue;
    public bool ReadBoolean(string section, string key, bool defaultValue) => Values.TryGetValue((section, key), out string? value) && bool.TryParse(value, out bool parsed) ? parsed : defaultValue;
    public string ReadString(string section, string key, string defaultValue) => Values.GetValueOrDefault((section, key), defaultValue);
    public IReadOnlyList<string> ReadSection(string section) => Values.Keys.Where(pair => pair.Section == section).Select(pair => pair.Key).ToArray();
    public void WriteInteger(string section, string key, int value) => Values[(section, key)] = value.ToString(CultureInfo.InvariantCulture);
    public void WriteBoolean(string section, string key, bool value) => Values[(section, key)] = value ? "true" : "false";
    public void WriteString(string section, string key, string value) => Values[(section, key)] = value;
}

sealed class FakeLoginHost(FakeIni ini) : IClientLoginHost
{
    public IClientConfigIni Ini { get; } = ini;
    public string MirDataDirectory { get; set; } = "default-dir";
    public GuiClientVersion ClientVersion { get; set; } = GuiClientVersion.CvSerial;
    public bool D3DFormat { get; set; }
    public IList<string> MirDataDirectories { get; } = Enumerable.Repeat(string.Empty, 6).ToList();
    public IList<GuiFileNameEntry> FileNameList { get; } = [];
    public string? PickerResult { get; set; } = "picked-dir";
    public string? PickerInitial { get; private set; }
    public bool DirectoryExists(string path) => path == "default-dir";
    public string? SelectClientDirectory(IWin32Window owner, string caption, string initialDirectory)
    {
        PickerInitial = initialDirectory;
        return PickerResult;
    }
}

sealed class FakeOwner : IWin32Window { public nint Handle => 0; }

