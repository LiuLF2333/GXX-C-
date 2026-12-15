using System;
using System.Collections.Generic;
using System.IO;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>Small runtime projection of SDK.pas UI fallback state and file probe.</summary>
public sealed class ClientSdkUiLoader
{
    public const string DefaultUiDirectory = @".\Gui\";

    /// <summary>Becomes true when a custom UI request falls back to a built-in .GUI/.UI file.</summary>
    public bool FellBackToBuiltInUi { get; private set; }

    /// <summary>
    /// Ports SDK.TryLoadUIFile candidate ordering. Each existing candidate is cleared/read
    /// independently so corrupt/locked files do not prevent later candidates from loading.
    /// </summary>
    public bool TryLoadUiFile(ref MemoryStream? stream, string name, bool useCustomUi,
        string executableDirectory, out string loadedFile,
        Func<string, bool>? fileExists = null,
        Func<string, byte[]>? readAllBytes = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(executableDirectory);
        fileExists ??= File.Exists;
        readAllBytes ??= File.ReadAllBytes;
        loadedFile = string.Empty;
        stream ??= new MemoryStream();

        string baseName = Path.GetFileNameWithoutExtension(name);
        string directory = Path.GetDirectoryName(name) ?? string.Empty;
        if (directory.Length == 0) directory = DefaultUiDirectory;
        directory = EnsureTrailingSeparator(directory);
        string requestedExtension = Path.GetExtension(name);
        executableDirectory = EnsureTrailingSeparator(executableDirectory);

        var extensions = new List<string>(3);
        if (useCustomUi)
        {
            extensions.Add(".ui");
            extensions.Add(".UI");
            extensions.Add(".GUI");
        }
        else
        {
            if (requestedExtension.Length != 0) extensions.Add(requestedExtension);
            extensions.Add(".GUI");
            extensions.Add(".UI");
        }

        var directories = new List<string>(2) { directory };
        if (!string.Equals(directory, executableDirectory, StringComparison.CurrentCultureIgnoreCase))
            directories.Add(executableDirectory);

        foreach (string candidateDirectory in directories)
        foreach (string extension in extensions)
        {
            string candidate = candidateDirectory + baseName + extension;
            if (!fileExists(candidate)) continue;
            try
            {
                // Delphi clears the destination stream before each LoadFromFile
                // attempt.  Keep that observable state even when the candidate
                // is corrupt/locked and the read throws; otherwise a failed
                // probe would leave stale bytes from the previous UI loaded.
                stream.SetLength(0);
                stream.Position = 0;
                byte[] bytes = readAllBytes(candidate);
                stream.Write(bytes, 0, bytes.Length);
                stream.Position = 0;
                loadedFile = candidate;
                if (useCustomUi && !string.Equals(extension, ".ui", StringComparison.CurrentCultureIgnoreCase))
                    FellBackToBuiltInUi = true;
                return true;
            }
            catch
            {
                loadedFile = string.Empty;
                // Delphi catches each candidate separately, then continues probing.
            }
        }

        return false;
    }

    public void ResetFallbackState() => FellBackToBuiltInUi = false;

    private static string EnsureTrailingSeparator(string path) =>
        path.EndsWith(Path.DirectorySeparatorChar) || path.EndsWith(Path.AltDirectorySeparatorChar)
            ? path
            : path + Path.DirectorySeparatorChar;
}
