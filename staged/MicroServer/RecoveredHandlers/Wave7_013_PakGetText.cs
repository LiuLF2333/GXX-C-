namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>The three Delphi strings stored in the packed PAK node record.</summary>
public sealed record Wave7PakNodeTextData(string? FileName, string? PlainPassword, string? CipherPassword);

/// <summary>
/// Required bridge to VirtualTrees. Delphi calls GetNodeData before testing the requested
/// column, and obtains Node.Index only when rendering column zero.
/// </summary>
public interface IWave7PakGetTextHost
{
    Wave7PakNodeTextData? GetNodeData(object sender, object node);
    uint GetNodeIndex(object node);
}

/// <summary>Ports TFrmFileList.vstPakGetText from uFrmFileList.ports.pas.</summary>
public static class Wave7_013_PakGetTextHandler
{
    public static void Handle(
        IWave7PakGetTextHost host,
        object sender,
        object node,
        int column,
        ref string cellText)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(node);

        // This lookup occurs before the case statement, even for columns the source ignores.
        Wave7PakNodeTextData? data = host.GetNodeData(sender, node);
        if (data is null)
            return;

        switch (column)
        {
            case 0:
                // VirtualTrees exposes Index as a Cardinal. The original 32-bit increment wraps.
                cellText = unchecked(host.GetNodeIndex(node) + 1u).ToString(System.Globalization.CultureInfo.InvariantCulture);
                break;
            case 1:
                cellText = data.FileName ?? string.Empty;
                break;
            case 2:
                cellText = data.CipherPassword ?? string.Empty;
                break;
            case 3:
                cellText = data.PlainPassword ?? string.Empty;
                break;
        }
    }
}
