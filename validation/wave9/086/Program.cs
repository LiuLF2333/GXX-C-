using System.Globalization;
using GameOfGeeM2.CSharp.ClientHge.DxComponent.GfxFonts;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

CultureInfo originalCulture = CultureInfo.CurrentCulture;
try
{
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
    using (var fonts = new TGfxTextureFonts())
    {
        fonts.Add("ıFont", 9);
        Check(fonts.Count == 2, "font is added after the default font");

        fonts.Add("IFONT", 9);
        Check(fonts.Count == 3, "ASCII I does not fold to non-ASCII dotless i");

        fonts.SetFont("IFONT", 9);
        Check(ReferenceEquals(GfxFontGlobals.GfxTextureFont, fonts[2]),
            "SetFont selects the exact ASCII-case match");

        fonts.Add("ifont", 9);
        Check(fonts.Count == 3, "ASCII case variants match even under Turkish culture");
        fonts.SetFont("ifont", 9);
        Check(ReferenceEquals(GfxFontGlobals.GfxTextureFont, fonts[2]),
            "SetFont uses the same ASCII-only comparison policy");

        fonts.Add("ıFont", 10);
        fonts.Add("ıFont", 9, GfxFontStyle.Bold);
        Check(fonts.Count == 5, "font size and style remain part of lookup identity");
    }

    CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    using (var fonts = new TGfxTextureFonts())
    {
        fonts.Add("iFont", 9);
        fonts.Add("IFONT", 9);
        Check(fonts.Count == 2, "ASCII case matching is culture-independent");
        fonts.Add("ıFont", 9);
        Check(fonts.Count == 3, "non-ASCII letters are not case-folded");

        fonts.SetFont("IFONT", 9);
        Check(ReferenceEquals(GfxFontGlobals.GfxTextureFont, fonts[1]),
            "SetFont selects the ASCII-case match");
    }
}
finally
{
    CultureInfo.CurrentCulture = originalCulture;
}

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiGfxFonts.pas"));
Check(delphi.Contains("CompareText(Fonts[nIndex].Name, FontName)", StringComparison.Ordinal),
    "Delphi Add uses CompareText");
Check(delphi.Contains("CompareText(GfxTextureFont.Name, FontName)", StringComparison.Ordinal),
    "Delphi SetFont uses CompareText");

Console.WriteLine("Wave9/086 GfxFonts locale lookup checks passed.");
