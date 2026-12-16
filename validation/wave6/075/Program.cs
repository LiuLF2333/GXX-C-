using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(string? expected, string actual, string scenario)
{
    if (!string.Equals(expected, actual, StringComparison.Ordinal))
        throw new InvalidOperationException($"{scenario}: expected '{expected}', got '{actual}'");
}

// Source uses g_Config.sEnvirDir + 'ShopItemList.txt' in both LoadFromFile and SaveToFile.
Check(@"C:\Server\Envir\ShopItemList.txt",
    SndaShopFilePathPolicy.Build(@"C:\Server\Envir\"), "configured trailing backslash is retained");
Check(@"C:\Server\EnvirShopItemList.txt",
    SndaShopFilePathPolicy.Build(@"C:\Server\Envir"), "missing separator is not repaired");
Check("ShopItemList.txt", SndaShopFilePathPolicy.Build(string.Empty), "empty environment directory");
Check("ShopItemList.txt", SndaShopFilePathPolicy.Build(null), "nil Delphi string behaves as empty");

// System.IO.Path.Combine would insert a separator here and therefore diverge from the Delphi unit.
var unseparated = SndaShopFilePathPolicy.Build("Envir");
if (unseparated == Path.Combine("Envir", SndaShopFilePathPolicy.FileName))
    throw new InvalidOperationException("The Delphi concatenation behavior must remain distinguishable from Path.Combine.");

var tempRoot = Path.Combine(Path.GetTempPath(), "sndashop-path-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tempRoot);
var trailingSeparatorDirectory = tempRoot + Path.DirectorySeparatorChar;
var unseparatedProductionPath = tempRoot + SndaShopFilePathPolicy.FileName;
try
{
    using var trailingSeparatorShop = new SndaShopList(new EmptyCatalog(), () => trailingSeparatorDirectory);
    trailingSeparatorShop.SaveToFile();
    var combinedPath = Path.Combine(tempRoot, SndaShopFilePathPolicy.FileName);
    if (!File.Exists(combinedPath))
        throw new InvalidOperationException("Production save must append the filename to an environment directory that includes its separator.");
    File.Delete(combinedPath);

    using var unseparatedShop = new SndaShopList(new EmptyCatalog(), () => tempRoot);
    unseparatedShop.SaveToFile();
    if (!File.Exists(unseparatedProductionPath) || File.Exists(combinedPath))
        throw new InvalidOperationException("Production save must preserve the source's missing-separator concatenation behavior.");
}
finally
{
    if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
    if (File.Exists(unseparatedProductionPath)) File.Delete(unseparatedProductionPath);
}

Console.WriteLine("SndaShopFilePathPolicy checks passed.");

sealed class EmptyCatalog : ISndaShopCatalog
{
    public SndaStandardItem? GetStdItem(string name) => null;
}
