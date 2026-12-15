using GameOfGeeM2.CSharp.MicroServer.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static CacheCandidate Classify(string path, int walk)
{
    Check(CacheCandidatePolicy.TryClassify(path, walk, out CacheCandidate candidate), $"{path} included at walk {walk}");
    return candidate;
}

static void Excluded(string path, int walk) =>
    Check(!CacheCandidatePolicy.TryClassify(path, walk, out _), $"{path} excluded at walk {walk}");

Check(CacheCandidatePolicy.IsRawCacheExtension(".MAP"), "raw extension comparison is case-insensitive");
Check(CacheCandidatePolicy.IsRawCacheExtension(".mp3"), "mp3 belongs to raw extension family");
Check(!CacheCandidatePolicy.IsRawCacheExtension(".pak"), "pak does not belong to raw extension family");
Check(!CacheCandidatePolicy.IsRawCacheExtension(null), "nil extension is rejected");

Check(Classify(@"Data\x.wzl", 0) == new CacheCandidate(CacheCandidateKind.Wzl, CacheShareKind.Wzl), "Data accepts WZL before raw family");
Check(Classify(@"Data\x.mp3", 0) == new CacheCandidate(CacheCandidateKind.Raw, CacheShareKind.Other), "Data raw extension maps to other share tree");
Excluded(@"Data\x.mp3", 1);
Check(Classify(@"Data\ui\x.UIB", 1) == new CacheCandidate(CacheCandidateKind.Raw, CacheShareKind.Other), "ui walk accepts only UIB case-insensitively");
Check(Classify(@"Data\books\x.uib", 2).Kind == CacheCandidateKind.Raw, "books walk accepts UIB");
Excluded(@"Data\books\x.wzl", 2);
Check(Classify(@"Data\minimap\x.mmap", 3).ShareKind == CacheShareKind.Other, "minimap maps to other tree");
Check(Classify(@"Map\x.map", 4).ShareKind == CacheShareKind.Map, "map files map to map tree");
Check(Classify(@"Wav\x.wav", 5).ShareKind == CacheShareKind.Wav, "wave files map to wav tree");
Check(Classify(@"Wav\sound.LST", 5).ShareKind == CacheShareKind.Wav, "only sound.lst gets list exception and WAV share kind");
Excluded(@"Wav\other.lst", 5);
Check(Classify(@"Res\Data\x.pak", 6).Kind == CacheCandidateKind.Pak, "resource data accepts pak");
Check(Classify(@"Res\Map\x.map", 7).ShareKind == CacheShareKind.Map, "resource map accepts map");
Check(Classify(@"Res\Graphics\x.wzl", 8).Kind == CacheCandidateKind.Wzl, "graphics accepts WZL");
Check(Classify(@"Res\Graphics\x.pak", 8).Kind == CacheCandidateKind.Pak, "graphics accepts pak");
Check(Classify(@"Res\HMapData\x.wzl", 9).Kind == CacheCandidateKind.Wzl, "height map accepts WZL only");
Excluded(@"Res\HMapData\x.pak", 9);
Check(Classify(@"Res\Mir3MapData\x.pak", 10).Kind == CacheCandidateKind.Pak, "Mir3 map data accepts pak");
Excluded(@"Res\Mir3MapData\x.map", 10);
Check(!CacheCandidatePolicy.TryClassify("x.map", -1, out _), "negative walk index rejected");
Check(!CacheCandidatePolicy.TryClassify("x.map", 11, out _), "walk index beyond 10 rejected");
Check(!CacheCandidatePolicy.TryClassify(null, 0, out _), "null path rejected");

Console.WriteLine("Cache candidate classification checks passed.");
