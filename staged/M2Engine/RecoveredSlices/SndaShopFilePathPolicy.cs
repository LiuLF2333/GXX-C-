namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Path construction used by TSndaShopList.LoadFromFile and SaveToFile.
/// The Delphi source concatenates g_Config.sEnvirDir and the filename verbatim;
/// it does not insert a separator or normalize the result.
/// </summary>
public static class SndaShopFilePathPolicy
{
    public const string FileName = "ShopItemList.txt";

    public static string Build(string? environmentDirectory) =>
        string.Concat(environmentDirectory, FileName);
}
