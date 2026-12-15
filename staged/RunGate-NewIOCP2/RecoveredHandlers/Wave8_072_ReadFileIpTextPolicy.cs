namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>
/// Captures the six path/URL text values saved by TFrmReadFileIP in source order,
/// applying Delphi SysUtils.Trim semantics to each field.
/// </summary>
public sealed record Wave8_072_ReadFileIpTextFields(
    string ReadDenyIpFile,
    string DownloadDenyIpUrl,
    string ReadPassIpFile,
    string DownloadPassIpUrl,
    string ReadDenyMacFile,
    string DownloadDenyMacUrl);

public static class Wave8_072_ReadFileIpTextPolicy
{
    public static Wave8_072_ReadFileIpTextFields Normalize(
        string readDenyIpFile,
        string downloadDenyIpUrl,
        string readPassIpFile,
        string downloadPassIpUrl,
        string readDenyMacFile,
        string downloadDenyMacUrl) => new(
            Wave8_034_DelphiTrimPolicy.Trim(readDenyIpFile),
            Wave8_034_DelphiTrimPolicy.Trim(downloadDenyIpUrl),
            Wave8_034_DelphiTrimPolicy.Trim(readPassIpFile),
            Wave8_034_DelphiTrimPolicy.Trim(downloadPassIpUrl),
            Wave8_034_DelphiTrimPolicy.Trim(readDenyMacFile),
            Wave8_034_DelphiTrimPolicy.Trim(downloadDenyMacUrl));
}
