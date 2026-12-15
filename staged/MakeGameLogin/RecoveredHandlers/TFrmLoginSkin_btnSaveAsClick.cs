using GameOfGeeM2.CSharp.MakeGameLogin;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host boundary for the recovered Save As handler. ExecuteSaveDialog must apply
/// the supplied TSaveDialog filter/default extension and preserve the host dialog's
/// cancel and overwrite-confirmation behavior. The returned output stream must have
/// TFileStream(fmCreate) semantics (create or truncate) and ownership transfers to
/// the handler, which always disposes it.
/// </summary>
public interface ITFrmLoginSkinSaveAsHost
{
    bool ExecuteSaveDialog(string filter, string title, string defaultExtension);
    string SaveDialogFileName { get; }
    LoginSkinData SkinData { get; }
    void ApplyUiToSkin();
    Stream CreateOverwriteFile(string fileName);
}

/// <summary>
/// Recovered translation of TFrmLoginSkin.btnSaveAsClick. On dialog acceptance,
/// it captures the UI first, reads the selected path, forces the .gxxskin extension,
/// serializes using the existing login-skin codec, then creates/truncates and writes
/// the target. Exceptions propagate in source order; no write stream is opened until
/// the complete serialized skin bytes are available.
/// </summary>
public static class TFrmLoginSkin_btnSaveAsClick
{
    public const string SaveFilter = "皮肤文件(*.gxxskin)|*.gxxskin";
    public const string DialogTitle = "";
    public const string DefaultExtension = "geeskin";
    public const string ForcedExtension = ".gxxskin";

    public static void Execute(ITFrmLoginSkinSaveAsHost host) => Execute(host, LoginSkinFile.Save);

    /// <summary>
    /// Serializer injection is an observation/test seam; production defaults to
    /// LoginSkinFile.Save, the existing exact byte-layout writer.
    /// </summary>
    public static void Execute(ITFrmLoginSkinSaveAsHost host, Func<LoginSkinData, byte[]> serialize)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(serialize);

        if (!host.ExecuteSaveDialog(SaveFilter, DialogTitle, DefaultExtension))
            return;

        host.ApplyUiToSkin();
        string selectedPath = host.SaveDialogFileName;
        string targetPath = ChangeFileExtension(selectedPath, ForcedExtension);
        LoginSkinData skin = host.SkinData ?? throw new InvalidOperationException("The host has no skin data object.");
        byte[] serializedSkin = serialize(skin);
        using Stream output = host.CreateOverwriteFile(targetPath)
            ?? throw new InvalidOperationException("The host returned no output stream.");
        output.Write(serializedSkin, 0, serializedSkin.Length);
    }

    /// <summary>Delphi SysUtils.ChangeFileExt behavior for a path and explicit extension.</summary>
    public static string ChangeFileExtension(string fileName, string extension)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(extension);
        int lastSeparator = Math.Max(fileName.LastIndexOf('\\'), fileName.LastIndexOf('/'));
        int lastDot = fileName.LastIndexOf('.');
        return lastDot > lastSeparator ? fileName[..lastDot] + extension : fileName + extension;
    }
}
