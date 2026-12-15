namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>The two observable VCL/global operations in TfrmMain.edtGateAddrChange.</summary>
public interface IUpdateGateAddressEditHost
{
    string? ReadGateAddressText();
    void WriteGlobalGateAddress(string value);
}

/// <summary>Ports the source handler: read Text, Delphi Trim, then assign g_GateAddr.</summary>
public static class Wave7_076_GateAddressChangePolicy
{
    public static void OnTextChange(IUpdateGateAddressEditHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        string text = host.ReadGateAddressText() ?? string.Empty;
        host.WriteGlobalGateAddress(TrimDelphi(text));
    }

    /// <summary>Delphi SysUtils.Trim for the source's ANSI string: six ASCII whitespace bytes.</summary>
    public static string TrimDelphi(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        static bool IsDelphiWhitespace(char c) => c is ' ' or '\t' or '\r' or '\n' or '\v' or '\f';
        int start = 0;
        int end = value.Length;
        while (start < end && IsDelphiWhitespace(value[start])) start++;
        while (end > start && IsDelphiWhitespace(value[end - 1])) end--;
        return value.Substring(start, end - start);
    }
}
