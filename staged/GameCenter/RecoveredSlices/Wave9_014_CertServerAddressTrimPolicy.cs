namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>
/// Mirrors SysUtils.Trim at the GCertServerSet address-validation boundary:
/// strip only leading/trailing UTF-16 code units from U+0000 through U+0020.
/// </summary>
public static class Wave9_014_CertServerAddressTrimPolicy
{
    public static string TrimDelphi(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value.Substring(start, end - start);
    }

    public static bool IsAddressValid(string? value) =>
        CertificateServerValidation.IsLegacyIpv4(TrimDelphi(value));
}
