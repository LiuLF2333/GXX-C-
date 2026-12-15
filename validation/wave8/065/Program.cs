using System.Globalization;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(Wave8_065_UserShopViewDelphiTextPolicy.Trim("\u0000\t Shop \r\n") == "Shop",
    "Delphi Trim removes edge control characters through U+0020");
Check(Wave8_065_UserShopViewDelphiTextPolicy.Trim("\u00A0Shop\u00A0") == "\u00A0Shop\u00A0",
    "Delphi Trim retains NBSP");
Check(Wave8_065_UserShopViewDelphiTextPolicy.Trim(" \u2003 ") == "\u2003",
    "Delphi Trim retains Unicode em-space");

CultureInfo turkish = CultureInfo.GetCultureInfo("tr-TR");
Check(Wave8_065_UserShopViewDelphiTextPolicy.SameText("Ipek", "ıPEK", turkish),
    "Delphi SameText follows the active locale");
Check(!Wave8_065_UserShopViewDelphiTextPolicy.SameText("Ipek", "ıPEK", CultureInfo.InvariantCulture),
    "SameText result changes with locale");

var customCulture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
customCulture.DateTimeFormat.DateSeparator = ".";
Check(Wave8_065_UserShopViewDelphiTextPolicy.FormatCreationDate(
    new DateTime(2024, 2, 3), customCulture) == "2024.02.03",
    "Delphi slash token uses the active date separator");
Check(Wave8_065_UserShopViewDelphiTextPolicy.FormatCreationDate(
    new DateTime(2024, 2, 3), CultureInfo.InvariantCulture) == "2024/02/03",
    "Invariant locale date separator remains slash");

Console.WriteLine("Wave8/065 Delphi text policy checks passed.");
