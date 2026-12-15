namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Adapter for the editor, candidate combo box, and shared Main resource state.</summary>
public interface IMainResourcesDirectoryChangeHost
{
    void SetResourcesChanged(bool value);
    string GetResourcesDirectoryEditText();
    void ClearClientSaveDirectoryCandidates();
    void AddClientSaveDirectoryCandidate(string value);
    void SetResourcesDirectoryName(string value);
}

/// <summary>
/// Port of TFrmMain.edtResourcesDirChange. It deliberately preserves the source's exact
/// ordering and string concatenation: only the empty string defaults to "Resources", and
/// child paths use a literal backslash (including when the input already ends in one).
/// </summary>
public static class TFrmMainEdtResourcesDirChange
{
    public static void Execute(object? sender, IMainResourcesDirectoryChangeHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        // Keep the Delphi order: flag first, then read and normalize the edit text.
        host.SetResourcesChanged(true);
        string resourcesDir = host.GetResourcesDirectoryEditText();
        if (resourcesDir.Length == 0)
            resourcesDir = "Resources";

        host.ClearClientSaveDirectoryCandidates();
        host.AddClientSaveDirectoryCandidate("Data");
        host.AddClientSaveDirectoryCandidate("Map");
        host.AddClientSaveDirectoryCandidate("Wav");
        host.AddClientSaveDirectoryCandidate("登陆器目录");
        host.AddClientSaveDirectoryCandidate(resourcesDir);
        host.AddClientSaveDirectoryCandidate(resourcesDir + "\\Data");
        host.AddClientSaveDirectoryCandidate(resourcesDir + "\\Map");
        host.AddClientSaveDirectoryCandidate(resourcesDir + "\\Wav");

        // In the original handler, the shared path is assigned only after all combo items.
        host.SetResourcesDirectoryName(resourcesDir);
    }
}
