using System;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// Packed C# representation of Delphi's <c>TWeateherEffect</c> from
/// Client-HGE/uWeatherEffectDef.pas. Delphi Boolean is one byte and
/// ShortString[50] occupies a length byte plus 50 ANSI bytes.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 69)]
public struct TWeateherEffect
{
    [MarshalAs(UnmanagedType.I1)]
    public bool boIsUsed;

    [MarshalAs(UnmanagedType.I1)]
    public bool boIsDark;

    public uint dwIndex;

    /// <summary>Inline Delphi ShortString[50], including its leading length byte.</summary>
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 51, ArraySubType = UnmanagedType.U1)]
    public byte[] sMusic;

    public uint dwStartOffset;
    public uint dwEndOffset;
    public uint dwTick;

    public static TWeateherEffect Create(bool isUsed, bool isDark, uint index,
        string? music, uint startOffset, uint endOffset, uint tick,
        Encoding? legacyEncoding = null)
    {
        var value = new TWeateherEffect
        {
            boIsUsed = isUsed,
            boIsDark = isDark,
            dwIndex = index,
            sMusic = new byte[51],
            dwStartOffset = startOffset,
            dwEndOffset = endOffset,
            dwTick = tick
        };
        value.SetMusic(music, legacyEncoding ?? Encoding.Latin1);
        return value;
    }

    /// <summary>
    /// Sets the Delphi ShortString value. Encoding is explicit because the original
    /// Delphi AnsiString/ShortString bytes depend on the build's active ANSI code page.
    /// </summary>
    public void SetMusic(string? music, Encoding legacyEncoding)
    {
        ArgumentNullException.ThrowIfNull(legacyEncoding);
        sMusic ??= new byte[51];
        if (sMusic.Length != 51)
            throw new InvalidOperationException("sMusic must be the inline 51-byte ShortString[50] buffer.");

        Array.Clear(sMusic);
        if (string.IsNullOrEmpty(music)) return;

        byte[] encoded = legacyEncoding.GetBytes(music);
        int byteCount = Math.Min(encoded.Length, 50);
        sMusic[0] = (byte)byteCount;
        Array.Copy(encoded, 0, sMusic, 1, byteCount);
    }

    /// <summary>Reads the inline ShortString using the caller's legacy ANSI encoding.</summary>
    public readonly string GetMusic(Encoding legacyEncoding)
    {
        ArgumentNullException.ThrowIfNull(legacyEncoding);
        if (sMusic is null || sMusic.Length != 51) return string.Empty;
        int byteCount = Math.Min(sMusic[0], (byte)50);
        return legacyEncoding.GetString(sMusic, 1, byteCount);
    }
}

/// <summary>Global weather-effect table corresponding to Delphi g_WeateherEffect[0..21].</summary>
public static class WeatherEffectDefinitions
{
    public const int SandEffectIndex = 0;
    public const int PetalEffectIndex = 1;
    public const int SnowEffectIndex = 2;
    public const int FirstNumberedEffectIndex = 3;
    public const int LastNumberedEffectIndex = 21;
    public const int EffectCount = 22;

    /// <summary>
    /// Mutable table, as in the Delphi global variable. Entries 0..2 are sand,
    /// petals and snow; entries 3..21 are the 19 numbered weather effects.
    /// </summary>
    public static TWeateherEffect[] g_WeateherEffect = CreateDefaults();

    public static TWeateherEffect[] CreateDefaults()
    {
        var result = new TWeateherEffect[EffectCount];
        result[0] = TWeateherEffect.Create(false, false, 0, string.Empty, 0, 9, 0);
        result[1] = TWeateherEffect.Create(false, false, 0, string.Empty, 0, 9, 0);
        result[2] = TWeateherEffect.Create(false, false, 0, string.Empty, 110, 149, 0);

        uint[] starts =
        [
            0, 30, 60, 90, 120, 150, 180, 210, 240, 270,
            300, 360, 390, 420, 450, 480, 510, 540, 570
        ];
        uint[] ends =
        [
            29, 59, 89, 119, 149, 179, 209, 239, 269, 299,
            359, 389, 419, 449, 479, 509, 539, 569, 599
        ];

        for (int i = 0; i < starts.Length; i++)
            result[FirstNumberedEffectIndex + i] = TWeateherEffect.Create(
                false, false, 0, string.Empty, starts[i], ends[i], 0);

        return result;
    }
}
