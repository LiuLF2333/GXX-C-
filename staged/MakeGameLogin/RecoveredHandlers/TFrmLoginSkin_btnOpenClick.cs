namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host boundary for the TFrmLoginSkin open button. OpenSkinFileReadSharedDenyWrite
/// must open an existing file for read with sharing equivalent to Delphi's
/// fmOpenRead or fmShareDenyWrite (read sharing allowed, concurrent writes denied).
/// LoadSkinFromStream receives the entire .gxxskin file at Position == 0 and should
/// implement the existing versioned skin stream format, returning false for invalid
/// data rather than throwing, as the Delphi wrapper does.
/// </summary>
public interface ITFrmLoginSkinBtnOpenHost
{
    /// <summary>Executes the form's existing DFM-configured dlgOpen component unchanged.</summary>
    bool ExecuteOpenDialog();
    string? OpenDialogFileName { get; }
    object GetSkinObject();
    bool FileExists(string fileName);
    Stream OpenSkinFileReadSharedDenyWrite(string fileName);
    bool LoadSkinFromStream(object skin, Stream skinFileAtBeginning);
    void RefreshLoginSkinUI();
}

/// <summary>Recovered translation of MakeGameLogin/ports/uFrmLoginSkin/TFrmLoginSkin.btnOpenClick.pas.</summary>
public static class TFrmLoginSkin_btnOpenClick
{
    /// <summary>
    /// On dialog acceptance, reads the selected file into a memory stream, seeks to
    /// byte zero, asks the host to load the existing skin format, and refreshes the UI.
    /// The loader Boolean is deliberately ignored by the original file wrapper and by
    /// this event: missing/invalid skins still reach RefreshLoginSkinUI. File I/O errors
    /// propagate after disposing both streams and prevent the refresh.
    /// </summary>
    public static void Execute(ITFrmLoginSkinBtnOpenHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (!host.ExecuteOpenDialog())
            return;

        string fileName = host.OpenDialogFileName ?? string.Empty;
        // The source evaluates GetSkinObject(Self) as the first LoadSkinFromFile argument
        // before its empty-path / FileExists checks; retain that instance-specific lookup.
        object skin = host.GetSkinObject();
        LoadSkinFromFile(host, skin, fileName);

        host.RefreshLoginSkinUI();
    }

    private static void LoadSkinFromFile(ITFrmLoginSkinBtnOpenHost host, object skin, string fileName)
    {
        if (fileName.Length == 0 || !host.FileExists(fileName))
            return;

        // Delphi constructs TMemoryStream before LoadFromFile, then frees it in a
        // finally block. TMemoryStream.LoadFromFile copies the complete file and closes
        // its read-only, deny-write file handle before the skin parser runs.
        using var skinFile = new MemoryStream();
        using (Stream source = host.OpenSkinFileReadSharedDenyWrite(fileName))
        {
            source.CopyTo(skinFile);
        }

        skinFile.Position = 0;
        try
        {
            _ = host.LoadSkinFromStream(skin, skinFile);
        }
        catch
        {
            // LoadSkinFromStream's recovered Delphi wrapper catches all parse exceptions
            // and returns False. The caller ignores that Boolean and refreshes regardless.
        }
    }
}
