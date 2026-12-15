using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;
using GameOfGeeM2.CSharp.ClientHge.DxComponent.Memo;
using MainBottom = GameOfGeeM2.CSharp.ClientHge.DxComponent.MainBottomForm;
using Page = GameOfGeeM2.CSharp.ClientHge.DxComponent.PageControl;

CheckSexPanelResolverFanOut();
CheckMainBottomResolverFanOut();
CheckPageControlTransitions();
CheckPopupMenuMetadataAndRows();
CheckMemoMarkupAndSourceNoOps();
Console.WriteLine("wave13 manifest 008 checks passed");

static void CheckSexPanelResolverFanOut()
{
    var images = new FakeImages(new GameTexture(8, 9));
    var panel = new DxSexPanel();
    int calls = 0;
    GetImageHandler resolver = (object sender, ImageType type, ref IGameImages? result) =>
    {
        calls++;
        result = images;
    };

    panel.OnGetImage = resolver;

    Check(ReferenceEquals(panel.SexImageSetting.OnGetImage, resolver), "sex resolver reaches primary setting");
    Check(ReferenceEquals(panel.SexImageSetting2.OnGetImage, resolver), "sex resolver reaches secondary setting");
    Check(ReferenceEquals(panel.SexImageSetting.Image, images) && ReferenceEquals(panel.SexImageSetting2.Image, images),
        "direct property assignment resolves both image libraries");
    Check(calls == 2, "direct property assignment invokes each setting resolver once");
}

static void CheckMainBottomResolverFanOut()
{
    var images = new FakeImages(new GameTexture(8, 9));
    var form = new MainBottom.DxMainBottomForm(new FakeCanvas());
    int calls = 0;
    form.OnGetImage = (sender, type) =>
    {
        calls++;
        return images;
    };

    Check(calls == 9, "main-bottom resolver fans out to five image settings and four animations");
    Check(ReferenceEquals(form.LeftImage.Image, images) && ReferenceEquals(form.RightImage.Image, images) &&
          ReferenceEquals(form.BottomImage.Image, images) && ReferenceEquals(form.CenterSetting.FillImage.Image, images) &&
          ReferenceEquals(form.CenterSetting.StretchImage.Image, images), "main-bottom image settings resolve");
    Check(form.Animations.All(animation => ReferenceEquals(animation.Image, images)), "all main-bottom animations resolve");
}

static void CheckPageControlTransitions()
{
    var pages = new Page.DxPageControl();
    int created = 0, changed = 0;
    pages.OnTabSheetCreate += _ => created++;
    pages.OnActivePageChange += _ => changed++;

    Page.DxTabSheet first = pages.Add();
    Page.DxTabSheet second = pages.Add();
    Check(created == 0 && pages.PageCount == 2 && pages.VisiblePages.Count == 2, "page creation populates visible tabs without raising Delphi's unused callback");

    int destroyed = 0;
    pages.OnTabSheetDestroy += _ => destroyed++;
    first.Dispose();
    Check(destroyed == 0, "TabSheet destruction does not raise OnTabSheetDestroy in Delphi source");
    Check(pages.PageCount == 1 && pages.VisiblePages.Count == 1 && ReferenceEquals(pages[0], second),
        "destroyed TabSheet is removed from owner and visible page list");

    pages.ActivePageIndex = 0;
    Check(ReferenceEquals(pages.ActivePage, second) && second.Visible,
        "active-page index switches the selected sheet");
    Check(changed == 1, "active-page change raises one callback");
}

static void CheckPopupMenuMetadataAndRows()
{
    using var menu = new TDxPopupMenu(new FakePopupHost(), new FakePopupRenderer());
    menu.Items.AddObject("Open", 1);
    menu.Items.AddObject("-");
    menu.Items.AddObject("Hidden", 2);
    menu.Items.SetVisible(2, false);

    Check(menu.ItemCount == 2 && menu.Height == 66,
        "visible rows exclude hidden items while direct metadata changes do not trigger list change sizing");
    menu.VisibleRect = new Rectangle(0, 0, 150, menu.Height);
    menu.VirtualRect = new Rectangle(0, 0, 150, menu.Height);
    IReadOnlyList<DxPopupMenuDrawCommand> plan = menu.BuildPaintPlan();
    Check(plan.Any(command => command.Kind == DxPopupMenuDrawKind.Separator && command.ItemIndex == 1),
        "dash metadata renders a separator row");
    Check(!plan.Any(command => command.Text == "Hidden"), "invisible metadata omits the row from painting");
}

static void CheckMemoMarkupAndSourceNoOps()
{
    var memo = new TDxChatMemo(new FakeMemoHost());
    memo.Resize(300, 36);
    memo.Add("before {bag/42} after", 0xFF, 0);

    DxMemoDrawLine row = memo.GetVisibleRows().Single();
    Check(row.Tokens.Any(token => token.Type == DxMemoTokenType.Item && token.Text == "bag" && token.Flag == 42),
        "chat memo preserves item markup tokens and flags");

    // These two source methods are intentionally empty in TDxChatMemo.pas.
    int count = memo.Count;
    memo.Insert(0, "ignored", 0xFF, 0);
    memo.InsertTop(0, "ignored", 0xFF, 0, 1);
    Check(memo.Count == count && memo.TopCount == 0, "Insert and InsertTop preserve source no-op behavior");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeImages(params IGameTexture?[] textures) : IGameImages
{
    public IGameTexture? this[int index] => (uint)index < (uint)textures.Length ? textures[index] : null;
}

sealed class FakeCanvas : IGameCanvas
{
    public int BlendDefault => 0;
    public int BlendSrcAlphaColor => 1;
    public void Draw(int x, int y, Rectangle source, IGameTexture texture, int blendMode) { }
    public void Draw(int x, int y, IGameTexture texture, int blendMode) { }
    public void StretchDraw(Rectangle destination, Rectangle source, IGameTexture texture, int blendMode) { }
    public void FillRectAlpha(Rectangle rectangle, int color, byte alpha) { }
    public void FrameRect(Rectangle rectangle, int color) { }
    public void Draw(int x, int y, IGameTexture texture, ImageBlendMode blend) { }
    public void Draw(int x, int y, Rectangle source, IGameTexture texture, ImageBlendMode blend) { }
    public void FillRectAlpha(Rectangle rectangle, Color color, byte alpha) { }
    public void FrameRect(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, Color color) { }
}

sealed class FakePopupHost : IDxPopupMenuHost
{
    public bool Designing => false;
    public int CurrentFontHeight => 12;
    public int RootHeight => 480;
    public bool HasPopupMenu => false;
    public bool OwnerIsPopupMenu => false;
    public void BringToFront() { }
    public void SetFocus() { }
    public void FocusPopupMenu() { }
    public void SetActiveMenu(TDxPopupMenu? menu) { }
    public void ClearActiveMenu(TDxPopupMenu menu) { }
    public void SetOwnerVisible(bool visible) { }
    public void PaintVisibleChildren() { }
}

sealed class FakePopupRenderer : IDxPopupMenuRenderer
{
    public bool Enabled => true;
    public bool MouseDowned => false;
    public bool MouseMoveed => false;
    public void BeforePaint() { }
    public bool HasFont(DxPopupMenuTextState state) => true;
    public Size MeasureText(DxPopupMenuTextState state, string text) => new(text.Length * 8, 16);
    public int TextHeight(DxPopupMenuTextState state, string sample) => 16;
    public void Draw(DxPopupMenuDrawCommand command, Rectangle virtualRect, Rectangle visibleRect) { }
}

sealed class FakeMemoHost : IDxMemoHost
{
    public IDxMemoRenderer Renderer { get; } = new FakeMemoRenderer();
    public int ColorIndexToColor(int colorIndex) => colorIndex;
    public IReadOnlyList<string> ReadAllLines(string fileName) => Array.Empty<string>();
    public bool FileExists(string fileName) => false;
    public uint TickCount => 0;
}

sealed class FakeMemoRenderer : IDxMemoRenderer
{
    public int MeasureText(string fontName, int fontSize, string text) => text.Length * 8;
    public void DrawToken(DxMemoDrawLine row, DxMemoToken token, Rectangle bounds,
        Rectangle visibleBounds, bool selected, bool fontBackTransparent) { }
}
