namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>The VCL page references and button setters touched by TFrmFileList.pgMainChange.</summary>
public interface IWave7FileListPageChangeHost
{
    object? GetActivePage();
    object? GetPakPage();
    void SetSaveButtonVisible(bool visible);
    void SetLoadPasswordButtonVisible(bool visible);
}

/// <summary>
/// Ports TFrmFileList.pgMainChange. Delphi compares page object pointers and writes the two
/// Visible properties in source order. It re-reads ActivePage and tsPak for each assignment.
/// </summary>
public static class Wave7_009_FileListPageChange
{
    public static void Handle(IWave7FileListPageChangeHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.SetSaveButtonVisible(ReferenceEquals(host.GetActivePage(), host.GetPakPage()));
        host.SetLoadPasswordButtonVisible(ReferenceEquals(host.GetActivePage(), host.GetPakPage()));
    }
}
