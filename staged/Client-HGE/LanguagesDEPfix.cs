using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>Managed projection of SysUtils.TLangRec used by LanguagesDEPfix.pas.</summary>
public sealed record LegacyLangRec(string Name, uint Lcid, string Abbreviation);

/// <summary>
/// Narrow native boundary for the two Windows locale APIs used by the Delphi
/// callback. A failed GetLocaleInfo call returns an empty string, as the source
/// wrappers do; the boolean enumeration result is retained for observation but
/// deliberately does not control the resulting list.
/// </summary>
public interface ILanguageLocaleApi
{
    bool EnumerateSupportedLocales(Action<string> callback);
    string GetLocaleString(uint lcid, uint type);
}

/// <summary>
/// Safe managed equivalent of the locale-enumeration behavior in the legacy
/// LanguagesDEPfix unit. The original unit's 32-bit machine-code patch to
/// SysUtils.Languages is deliberately not reproduced: .NET has no compatible
/// TLanguages entry point or Delphi RTL object layout to patch.
/// </summary>
public static class LanguagesDEPfix
{
    private const uint LcidSupported = 0x0002;
    private const uint LocaleSLanguage = 0x00000002;
    private const uint LocaleSAbbrevLangName = 0x00000003;

    private delegate bool EnumLocalesProc([MarshalAs(UnmanagedType.LPWStr)] string localeId);

    [DllImport("kernel32.dll", EntryPoint = "EnumSystemLocalesW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumSystemLocales(EnumLocalesProc callback, uint flags);

    [DllImport("kernel32.dll", EntryPoint = "GetLocaleInfoW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetLocaleInfo(uint locale, uint lcType, StringBuilder data, int dataLength);

    /// <summary>
    /// Enumerates Windows' supported locales, preserving the source's LCID
    /// parsing and the LOCALE_SLANGUAGE / LOCALE_SABBREVLANGNAME fields.
    /// </summary>
    public static IReadOnlyList<LegacyLangRec> EnumerateSupported()
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Windows locale enumeration requires kernel32.dll.");

        return EnumerateSupported(new WindowsLocaleApi());
    }

    /// <summary>
    /// Runs the Delphi callback policy against an injectable locale API. The Pascal
    /// constructor ignores EnumSystemLocales' return value, and its Unicode
    /// GetLocaleDataW wrapper ignores GetLocaleInfoW's status and returns the
    /// buffer (empty when the call fails).
    /// </summary>
    public static IReadOnlyList<LegacyLangRec> EnumerateSupported(ILanguageLocaleApi localeApi)
    {
        ArgumentNullException.ThrowIfNull(localeApi);

        var languages = new List<LegacyLangRec>();
        localeApi.EnumerateSupportedLocales(localeId =>
        {
            if (!TryParseLegacyLcid(localeId, out uint lcid)) return;
            string abbreviation = localeApi.GetLocaleString(lcid, LocaleSAbbrevLangName);
            if (abbreviation.Length == 0) return;
            string name = localeApi.GetLocaleString(lcid, LocaleSLanguage);
            languages.Add(new LegacyLangRec(name, lcid, abbreviation));
        });
        return new ReadOnlyCollection<LegacyLangRec>(languages);
    }

    /// <summary>
    /// Reproduces Copy(LocaleID, 5, 4) + hexadecimal parsing from the Delphi
    /// callback, without relying on the machine's active ANSI code page.
    /// </summary>
    public static bool TryParseLegacyLcid(string? localeId, out uint lcid)
    {
        lcid = 0;
        if (localeId is null || localeId.Length < 8) return false;
        ReadOnlySpan<char> suffix = localeId.AsSpan(4, 4);
        return uint.TryParse(suffix, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out lcid);
    }

    /// <summary>
    /// The legacy function overwrites SysUtils.Languages with an x86 near jump
    /// and modifies executable memory. That RTL patch cannot safely target a
    /// managed runtime and is intentionally unsupported on every architecture.
    /// </summary>
    [Obsolete("The Delphi RTL entry-point patch is unsafe and unsupported in managed .NET code. Use EnumerateSupported().")]
    public static void ApplyLegacyRtlEntryPatch() =>
        throw new PlatformNotSupportedException(
            "LanguagesDEPfix.pas patches an old 32-bit Delphi SysUtils.Languages entry point; no equivalent .NET RTL target exists.");

    private sealed class WindowsLocaleApi : ILanguageLocaleApi
    {
        public bool EnumerateSupportedLocales(Action<string> callback)
        {
            ArgumentNullException.ThrowIfNull(callback);
            EnumLocalesProc nativeCallback = localeId =>
            {
                callback(localeId);
                return true;
            };
            bool result = EnumSystemLocales(nativeCallback, LcidSupported);
            GC.KeepAlive(nativeCallback);
            return result;
        }

        public string GetLocaleString(uint lcid, uint type)
        {
            var buffer = new StringBuilder(1024);
            int length = GetLocaleInfo(lcid, type, buffer, buffer.Capacity);
            return length <= 0 ? string.Empty : buffer.ToString(0, length - 1);
        }
    }
}
