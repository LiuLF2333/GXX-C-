using System.Globalization;
using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DxImageButtonEx.pas"));
string port = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DxImageButtonEx.cs"));
Check(source.Contains("SameText(SName, 'NewopUI')", StringComparison.Ordinal),
    "Delphi uses SameText for the NewopUI markup tag");
Check(port.Contains(
        "Wave9_097_DxImageButtonMarkupComparisonPolicy.SameText(name, \"NewopUI\")",
        StringComparison.Ordinal),
    "the production C# markup parser uses the ASCII-fold comparison policy");

CultureInfo turkish = CultureInfo.GetCultureInfo("tr-TR");
Check(Wave9_097_DxImageButtonMarkupComparisonPolicy.SameText("NewopUI", "NewopUI"),
    "identical image markup tags match");
Check(Wave9_097_DxImageButtonMarkupComparisonPolicy.SameText("newopui", "NewopUI"),
    "ASCII case differences match");
Check(!Wave9_097_DxImageButtonMarkupComparisonPolicy.SameText("NewopUı", "NewopUI"),
    "Turkish dotless I does not match ASCII I");
Check(!Wave9_097_DxImageButtonMarkupComparisonPolicy.SameText("NewopUİ", "NewopUI"),
    "Turkish dotted capital I does not match ASCII I");
Check(!Wave9_097_DxImageButtonMarkupComparisonPolicy.SameText("Ä", "ä"),
    "non-ASCII letters are not case folded");
Check(!Wave9_097_DxImageButtonMarkupComparisonPolicy.SameText("Looks", "DnItems"),
    "different markup names remain distinct");

// Exercise the live parser under different cultures. ASCII folding is stable,
// and non-ASCII lookalikes remain unrecognized.
CultureInfo originalCulture = CultureInfo.CurrentCulture;
try
{
    var environment = new TestEnvironment();
    var font = new ButtonCaptionFont("test", 0, 12, ButtonFontStyle.None, false);
    var fixtures = new (string Culture, string Markup, Type TokenType, int ImageIndex)[]
    {
        ("en-US", "<IMG:4:0>", typeof(ButtonImageToken), 4),
        ("tr-TR", "<looks:10002>", typeof(ButtonImageToken), 2),
        ("tr-TR", "<dnitems:10003>", typeof(ButtonImageToken), 3),
        ("en-US", "<stateitem:10004>", typeof(ButtonImageToken), 4),
        ("tr-TR", "<newopui:5>", typeof(ButtonImageToken), 5),
        ("tr-TR", "<playimg:0:6:1:100>", typeof(ButtonPlayImageToken), 6)
    };

    foreach (var fixture in fixtures)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(fixture.Culture);
        var caption = new DxImageButtonExCaption();
        caption.SetCaptionA(fixture.Markup, font, environment);
        Check(caption.Lines[0].Count == 1 &&
              caption.Lines[0][0].GetType() == fixture.TokenType,
            $"production parser recognizes locale-cased {fixture.Markup} markup");
        int imageIndex = caption.Lines[0][0] is ButtonImageToken image
            ? image.ImageIndex
            : ((ButtonPlayImageToken)caption.Lines[0][0]).StartIndex;
        Check(imageIndex == fixture.ImageIndex,
            $"production parser preserves the image index for {fixture.Markup}");
    }

    CultureInfo.CurrentCulture = turkish;
    var nonAsciiCaption = new DxImageButtonExCaption();
    nonAsciiCaption.SetCaptionA("<NewopUı:5>", font, environment);
    Check(nonAsciiCaption.Lines[0].Tokens.All(token => token is ButtonTextToken) &&
          nonAsciiCaption.Caption == "<NewopUı:5>",
        "production parser leaves a non-ASCII tag lookalike as caption text");
}
finally
{
    CultureInfo.CurrentCulture = originalCulture;
}

Console.WriteLine("Wave9/097 DxImageButtonEx markup comparison checks passed.");

sealed class TestEnvironment : IImageButtonExEnvironment
{
    private readonly TestImages _images = new();
    private readonly TestFont _font = new();

    public int EffectImageCount => 1;
    public IButtonImageCollection? NewopUiImages => _images;
    public string CurrentFontName => "test";
    public int CurrentFontHeight => 12;
    public IButtonFont? CurrentFont => _font;
    public IButtonImageCollection? GetEffectImages(int index) => index == 0 ? _images : null;
    public IButtonImageCollection? GetBankImages(ButtonImageBank bank, int index) => _images;
    public IButtonFont? FindFont(string name, int size, ButtonFontStyle style) => _font;
    public int GetPaletteColor(int paletteIndex) => paletteIndex;
}

sealed class TestImages : IButtonImageCollection
{
    public int Count => 10;

    public bool TryGetImage(int index, out ButtonTexture texture)
    {
        texture = new ButtonTexture(8, 8);
        return index >= 0 && index < Count;
    }

    public bool TryGetCachedImage(int index, out ButtonTexture texture, out int originX, out int originY)
    {
        originX = 0;
        originY = 0;
        return TryGetImage(index, out texture);
    }
}

sealed class TestFont : IButtonFont
{
    public int TextWidth(string text) => text.Length * 8;
    public int TextHeight(string sampleText) => 12;
    public void DrawText(int x, int y, string text, int color) { }
    public void DrawOutlinedText(int x, int y, string text, int foregroundColor, int outlineColor) { }
}
