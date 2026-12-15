namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public interface IHeroMagicFileLookupHost
{
    bool IsCustomMagic(int magicId);
    bool HasCustomHeroMagic(int magicId);
    bool HasStandardHeroMagic(int magicId);
}

public readonly record struct HeroMagicFileLookupResult(bool Found, bool IsCustomMagic);

/// <summary>
/// Preserves the two separate CheckIsCustomMagic calls made by TCustomHeroMagicMgr.LoadFromFile.
/// The first call chooses which database to query; after a successful lookup, Delphi calls it
/// again to populate THeroMagic.IsCustomMagic.
/// </summary>
public static class HeroMagicFileLookupPolicy
{
    public static HeroMagicFileLookupResult Resolve(int magicId, IHeroMagicFileLookupHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (magicId <= 0) return default;

        bool isCustomForLookup = host.IsCustomMagic(magicId);
        bool found = isCustomForLookup
            ? host.HasCustomHeroMagic(magicId)
            : host.HasStandardHeroMagic(magicId);
        if (!found) return default;

        // Keep this second call: the Delphi implementation does not reuse the lookup result.
        bool isCustomForRecord = host.IsCustomMagic(magicId);
        return new HeroMagicFileLookupResult(true, isCustomForRecord);
    }
}
