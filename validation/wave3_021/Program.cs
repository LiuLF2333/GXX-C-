using GameOfGeeM2.CSharp.ClientHge;

Assert(LanguagesDEPfix.TryParseLegacyLcid("00000409", out uint enUs) && enUs == 0x0409, "legacy LCID suffix parse");
Assert(LanguagesDEPfix.TryParseLegacyLcid("xxXXABcd", out uint suffix) && suffix == 0xABCD, "only characters 5..8 are parsed");
Assert(!LanguagesDEPfix.TryParseLegacyLcid(null, out _), "null locale ID rejected");
Assert(!LanguagesDEPfix.TryParseLegacyLcid("000409", out _), "short locale ID rejected");
Assert(!LanguagesDEPfix.TryParseLegacyLcid("0000G409", out _), "non-hex locale ID rejected");

bool patchRejected = false;
try
{
#pragma warning disable CS0618
    LanguagesDEPfix.ApplyLegacyRtlEntryPatch();
#pragma warning restore CS0618
}
catch (PlatformNotSupportedException error)
{
    patchRejected = error.Message.Contains("old 32-bit Delphi", StringComparison.Ordinal);
}
Assert(patchRejected, "legacy executable-memory patch is explicitly unsupported");

if (OperatingSystem.IsWindows())
{
    IReadOnlyList<LegacyLangRec> locales = LanguagesDEPfix.EnumerateSupported();
    Assert(locales.Count > 0, "supported locales enumerated");
    Assert(locales.All(x => x.Name.Length > 0 && x.Abbreviation.Length > 0), "locale records contain source fields");
    Assert(locales.All(x => x.Lcid <= ushort.MaxValue), "LCIDs preserve legacy 16-bit locale identifiers");
    Console.WriteLine($"Enumerated {locales.Count} supported Windows locales.");
}
else
{
    Console.WriteLine("Windows native locale enumeration skipped on this platform.");
}

Console.WriteLine("LanguagesDEPfix safe-behavior checks passed; RTL patch intentionally unsupported.");

static void Assert(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException($"Assertion failed: {label}");
}
