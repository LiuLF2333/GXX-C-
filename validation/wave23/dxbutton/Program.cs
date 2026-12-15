using System;
using System.IO;

static string Find(string relative)
{
    var dir = new DirectoryInfo(Environment.CurrentDirectory);
    while (dir is not null)
    {
        var candidate = Path.Combine(dir.FullName, relative);
        if (File.Exists(candidate)) return candidate;
        dir = dir.Parent;
    }
    throw new FileNotFoundException(relative);
}

var pas = File.ReadAllText(Find("GameOfGeeM2/Client-HGE/DxComponent/DxControls.pas"));
var cs = File.ReadAllText(Find("GameOfGeeM2/CSharpPort/staged/Client-HGE/DxComponent/DxSwitchButton.cs"));

Check(pas.Contains("OnGetImage := TDxImageIndex(Source).OnGetImage;", StringComparison.Ordinal),
    "Delphi image index Assign order anchor missing");
Check(pas.Contains("ImageType := TDxImageIndex(Source).ImageType;", StringComparison.Ordinal),
    "Delphi image type Assign anchor missing");
Check(cs.Contains("set { _onGetImage = value; Resolve(); _changed(); }", StringComparison.Ordinal),
    "SwitchButton OnGetImage must notify after resolver, including null/same-image results");
Check(cs.Contains("Image = source.Image;", StringComparison.Ordinal) &&
      cs.Contains("OnGetImage = source.OnGetImage;", StringComparison.Ordinal) &&
      cs.Contains("ImageType = source.ImageType;", StringComparison.Ordinal),
    "SwitchButton image index Assign order is not source-compatible");

Console.WriteLine("Wave23 DX button Assign checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
