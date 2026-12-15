namespace GameOfGeeM2.CSharp.MicroServer.RecoveredSlices;

public enum CacheCandidateKind
{
    Raw = 0,
    Wzl = 1,
    Pak = 2
}

public enum CacheShareKind : byte
{
    Pak = 0,
    Wzl = 1,
    Wav = 2,
    Map = 3,
    Other = 4
}

public readonly record struct CacheCandidate(CacheCandidateKind Kind, CacheShareKind ShareKind);

/// <summary>Ports uCacheBuild's 11 source-directory filters and shared-resource classification.</summary>
public static class CacheCandidatePolicy
{
    public static bool IsRawCacheExtension(string? extension) => extension is not null &&
        (extension.Equals(".map", StringComparison.OrdinalIgnoreCase) ||
         extension.Equals(".mmap", StringComparison.OrdinalIgnoreCase) ||
         extension.Equals(".uib", StringComparison.OrdinalIgnoreCase) ||
         extension.Equals(".wav", StringComparison.OrdinalIgnoreCase) ||
         extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase));

    public static bool TryClassify(string? fullPath, int walkIndex, out CacheCandidate candidate)
    {
        candidate = default;
        if (fullPath is null || (uint)walkIndex > 10)
            return false;

        string extension = Path.GetExtension(fullPath);
        string fileName = Path.GetFileName(fullPath);
        CacheCandidateKind kind;
        switch (walkIndex)
        {
            case 0:
                if (EqualsExt(extension, ".wzl")) kind = CacheCandidateKind.Wzl;
                else if (IsRawCacheExtension(extension)) kind = CacheCandidateKind.Raw;
                else return false;
                break;
            case 1:
            case 2:
                if (!EqualsExt(extension, ".uib")) return false;
                kind = CacheCandidateKind.Raw;
                break;
            case 3:
                if (!EqualsExt(extension, ".mmap")) return false;
                kind = CacheCandidateKind.Raw;
                break;
            case 4:
            case 7:
                if (!EqualsExt(extension, ".map")) return false;
                kind = CacheCandidateKind.Raw;
                break;
            case 5:
                if (!EqualsExt(extension, ".wav") &&
                    !(EqualsExt(extension, ".lst") && fileName.Equals("sound.lst", StringComparison.OrdinalIgnoreCase)))
                    return false;
                kind = CacheCandidateKind.Raw;
                break;
            case 6:
            case 10:
                if (!EqualsExt(extension, ".pak")) return false;
                kind = CacheCandidateKind.Pak;
                break;
            case 8:
                if (EqualsExt(extension, ".wzl")) kind = CacheCandidateKind.Wzl;
                else if (EqualsExt(extension, ".pak")) kind = CacheCandidateKind.Pak;
                else return false;
                break;
            case 9:
                if (!EqualsExt(extension, ".wzl")) return false;
                kind = CacheCandidateKind.Wzl;
                break;
            default:
                return false;
        }

        CacheShareKind shareKind = kind switch
        {
            CacheCandidateKind.Pak => CacheShareKind.Pak,
            CacheCandidateKind.Wzl => CacheShareKind.Wzl,
            _ when EqualsExt(extension, ".wav") || fileName.Equals("sound.lst", StringComparison.OrdinalIgnoreCase) => CacheShareKind.Wav,
            _ when EqualsExt(extension, ".map") => CacheShareKind.Map,
            _ => CacheShareKind.Other
        };
        candidate = new CacheCandidate(kind, shareKind);
        return true;
    }

    private static bool EqualsExt(string extension, string expected) =>
        extension.Equals(expected, StringComparison.OrdinalIgnoreCase);
}
