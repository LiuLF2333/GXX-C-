using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using GameOfGeeM2.CSharp.Launcher.ClientDatBuilder;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Subset of the packed 3,794-byte tail record that the recovered handler reads.</summary>
public sealed record LoginTailRecordFields(
    bool MainFormAvailable,
    int PatchMode,
    string LinkName,
    string Tcp1,
    int TcpPort1,
    string TcpFile1,
    string Tcp2,
    int TcpPort2,
    string TcpFile2,
    string ClientFileName,
    string ClientDataFileName,
    string ResourcesDirectoryName,
    string GamePlan,
    string UpdatePassword,
    string LoginConfigFileName,
    string CheckServerListKey,
    string ClientDirectoryName,
    string SetupSection,
    string ServerSection,
    string UpgradeSection);

/// <summary>
/// Application boundary for the recovered button handler. Methods corresponding to
/// still-unrecovered Delphi/VCL subsystems are required operations, not no-op defaults.
/// </summary>
public interface IMakeGameLoginGenerationHost
{
    int GuiEditPatchModeIndex { get; }
    int PatchMode { get; set; }
    string AppDirectory { get; }
    string ExecutableName { get; }
    string OutputDirectory { get; set; }
    string LinkIconText { get; }
    string LinkNameText { get; }
    string GamePlanText { get; }
    bool GamePlanChecked { get; }
    bool RadioPackersChecked { get; }
    string ConfigUrlText { get; }
    bool ResourcesChanged { get; set; }
    string ServerListFile { get; }
    bool ServerListEnabled { get; }
    Encoding LegacyAnsiEncoding { get; }

    byte[]? GetSkinStreamBytes();
    bool SelectOutputDirectory(ref string directory);
    void SetGenerateButtonEnabled(bool enabled);
    void SetProgress(int position);
    void SetMainPageIndex(int index);
    void Trace(string message);
    int ShowMessage(string text, string caption, uint flags);
    void SaveAllConfig();

    IGenerationIniFile CreateIniFile(string fileName);
    Stream OpenResource(string resourceName, string resourceType);
    bool FileExists(string path);
    bool DirectoryExists(string path);
    byte[] ReadAllBytes(string path);
    void SaveStreamToFile(Stream source, string path);

    /// <summary>Calls the recovered TIcoFile operation; its return value is ignored.</summary>
    int ApplyIconToExecutable(string iconPath, string executablePath);

    /// <summary>Populate the current Client.dat data record at the source TODO boundary.</summary>
    void BuildClientDataRecord(Stream clientResourceCopy, Stream clientDataStream);

    /// <summary>Merge NewUI resource/file blocks at the source TODO boundary.</summary>
    void MergeNewUiBlocks(string executableDirectory, string appDirectory, Stream executable,
        GenerationStreams streams);

    /// <summary>
    /// Run the VCLZip/Path.zip operation at the recovered source boundary. The adapter owns
    /// the original directory enumeration, missing-folder notification and archive behavior.
    /// </summary>
    void BuildPatchArchive(string patchDirectory, string archivePath, Stream workStream);

    /// <summary>Reads [Setup] server-list path for the tail container when no path is configured.</summary>
    string ReadServerListPath(string configIniPath);

    LoginTailRecordFields GetTailRecordFields();
    void FillRandomBytes(Span<byte> destination);

    nint LoadNativeLibrary(string path);
    HijackDelegate? FindProcessHijack(nint module, string exportName);
    void FreeNativeLibrary(nint module);

    /// <summary>Loads the in-memory PE and calls GnGameLogin; only reached if the original gate opens.</summary>
    int CallEmbeddedPacker(Stream packerResource, Stream executable, string outputPath, string iconPath);
}

public interface IGenerationIniFile : IDisposable
{
    void WriteString(string section, string key, string value);
}

public delegate void HijackDelegate(byte[] executableBytes, int size);

/// <summary>The nine memory streams created by the original native segment.</summary>
public sealed class GenerationStreams
{
    public MemoryStream Work { get; } = new();
    public MemoryStream ClientData { get; } = new();
    public MemoryStream UiBlock { get; } = new();
    public MemoryStream B4 { get; } = new();
    public MemoryStream B8 { get; } = new();
    public MemoryStream C0 { get; } = new();
    public MemoryStream BC { get; } = new();
    public MemoryStream C4 { get; } = new();
    public MemoryStream C8 { get; } = new();
}

/// <summary>
/// Translation of MakeGameLogin/ports/Main/TFrmMain.btnMakeGameLoginClick.pas.
/// Its recovered ordering, path concatenation, early exits, and exception propagation are
/// retained. The Client.dat record, NewUI block internals, VCLZip operation and tail-block
/// body are exposed as required host seams where the source itself marks them unrecovered.
/// </summary>
public static class TFrmMain_btnMakeGameLoginClick
{
    public const string InvalidPatchFileNameMessage = "补丁文件名不能含有 \"/\" 或 \"\\\"";
    public const int TailBufferLength = 11_007_168;
    public const int TailPaddingLength = 18;
    public const int TailKeyOffset = 0x20;
    private const string SetupSection = "Setup";
    private const uint MessageIconAsterisk = 0x40;
    private const uint MessageYesNoQuestion = 0x24;

    private static readonly byte[] ContainerMagic =
    [0x80, 0xBB, 0x59, 0x18, 0x00, 0x2F, 0x10, 0x3C, 0x80, 0xD4, 0x1A, 0x6D, 0x00, 0xE4, 0x70, 0x3D];

    private static readonly byte[] TailAnchor =
    [0x5F, 0x6A, 0x5E, 0x41, 0x43, 0xDD, 0x9A, 0xDF, 0x4D, 0x32, 0x49, 0x78];

    public static void Execute(IMakeGameLoginGenerationHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.Trace(">>> btnMakeGameLoginClick 进入");

        // The GUI mode index only maps 0 -> 3 and 1 -> 5; all other values leave it alone.
        int modeIndex = host.GuiEditPatchModeIndex;
        if (modeIndex == 0)
            host.PatchMode = 3;
        else if (modeIndex == 1)
            host.PatchMode = 5;

        string outputDirectory = host.OutputDirectory;
        if (!host.SelectOutputDirectory(ref outputDirectory))
            return;

        host.SetGenerateButtonEnabled(false);
        host.SetProgress(0);
        try
        {
            byte[]? skin = host.GetSkinStreamBytes();
            if (skin is not null)
            {
                using var skinSource = new MemoryStream(skin, writable: false);
                host.SaveStreamToFile(skinSource, host.AppDirectory + "loginskin");
            }

            host.OutputDirectory = outputDirectory;
            if (host.OutputDirectory.Length > 0 && host.OutputDirectory[^1] != '\\')
                host.OutputDirectory += "\\";

            string iniPath = host.AppDirectory + "Config.ini";
            using (IGenerationIniFile ini = host.CreateIniFile(iniPath))
                ini.WriteString(SetupSection, "SaveFilePath", host.OutputDirectory);

            // Resource creation is required and outside the optional-resource fallback catch.
            using Stream clientResource = host.OpenResource("Client", "exe");
            var dataStream = new MemoryStream();
            clientResource.CopyTo(dataStream);
            var dataStream2 = new MemoryStream();

            // KERNEL127 is optional; only its open failure triggers GameLogin2 fallback.
            Stream? kernelResource;
            try
            {
                kernelResource = host.OpenResource("KERNEL127", "exe");
            }
            catch
            {
                kernelResource = null;
            }

            if (kernelResource is not null)
            {
                using (kernelResource)
                    kernelResource.CopyTo(dataStream2);
            }
            else
            {
                using Stream compressed = host.OpenResource("GameLogin2", "exe");
                using var inflater = new ZLibStream(compressed, CompressionMode.Decompress, leaveOpen: true);
                inflater.CopyTo(dataStream2);
            }

            host.SetProgress(20);
            host.Trace("    VM 缺口: GameLogin2 资源已 zlib 解压进 DataStream2(第二段加密变换未移植)");
            host.Trace("    VM 缺口 0x0060BB2F..0x0060BC39 (267 B) 之后恢复原生码");

            var streams = new GenerationStreams();
            string finalName = string.Empty;
            string iconPath = TrimDelphi(host.LinkIconText);
            if (iconPath.Length > 0 && host.FileExists(iconPath))
            {
                finalName = ComputeTargetName(host.LinkNameText, host.PatchMode, finalName);
                string targetPath = host.OutputDirectory + finalName;
                SaveStream(host, dataStream2, targetPath);
                _ = host.ApplyIconToExecutable(iconPath, targetPath); // Delphi ignores the return value.
                LoadIntoStream(host, dataStream2, targetPath);
                AppendSentinelTable(dataStream2, 0x5000, 0xF000);
            }

            string dllName = "GxxEx.dll";
            string dllPath = ExtractFilePath(host.ExecutableName) + dllName;
            if (host.FileExists(dllPath))
            {
                nint module = host.LoadNativeLibrary(dllPath);
                if (unchecked((nuint)module) > 0x20u)
                {
                    HijackDelegate? hijack = host.FindProcessHijack(module, "ProcessHijack");
                    if (hijack is not null)
                    {
                        byte[] bytes = dataStream2.GetBuffer();
                        // Delphi passes only the low 32 bits of the TMemoryStream Int64 Size.
                        hijack(bytes, unchecked((int)(uint)dataStream2.Length));
                    }
                    // Deliberately not in finally: native code frees this only after the call returns.
                    host.FreeNativeLibrary(module);
                }
            }

            CopyToEnd(dataStream, streams.ClientData);
            streams.ClientData.Position = 0;
            host.BuildClientDataRecord(dataStream, streams.ClientData);
            host.MergeNewUiBlocks(ExtractFilePath(host.ExecutableName), host.AppDirectory, dataStream2, streams);

            // Required NewopUI.Pak validation occurs before Path.zip and before progress=40.
            string patchName = TrimDelphi(host.GamePlanText);
            if (host.GamePlanChecked)
            {
                if (patchName.Contains('\\') || patchName.Contains('/'))
                {
                    UpdatePatchMode(host, InvalidPatchFileNameMessage);
                    return;
                }

                string patchPath = host.AppDirectory + patchName;
                if (!host.FileExists(patchPath))
                {
                    UpdatePatchMode(host, $"没有发现补丁文件 {patchPath}！");
                    return;
                }

                byte[] patchBytes = host.ReadAllBytes(patchPath);
                streams.Work.Position = streams.Work.Length;
                streams.Work.Write(patchBytes, 0, patchBytes.Length);
            }

            host.BuildPatchArchive(host.AppDirectory + "补丁文件夹\\", host.AppDirectory + "Path.zip", streams.Work);
            host.SetProgress(40);

            // The source creates BlockStream here but the content assembly is explicitly unresolved.
            // Preserve the recovered observable result: an empty block is appended at this point.
            var blockStream = new MemoryStream();
            dataStream2.Position = dataStream2.Length;
            blockStream.Position = 0;
            blockStream.CopyTo(dataStream2);

            AppendTail(host, dataStream2, ExtractFilePath(host.ExecutableName));
            host.SetProgress(80);

            finalName = ComputeTargetName(host.LinkNameText, host.PatchMode, finalName);

            // Original byte+0x57 gate was observed to stay zero. Keep this false even if
            // the Delphi RadioPackers control reports Checked (Delphi/VCL layout differs).
            const bool packerGateByteAt57 = false;
            if (packerGateByteAt57 && host.RadioPackersChecked)
            {
                using Stream packer = host.OpenResource("BLACKMOON_LIB", "LIB");
                string targetPath = host.OutputDirectory + finalName;
                int code = host.CallEmbeddedPacker(packer, dataStream2, targetPath, iconPath);
                if (code != 0)
                    UpdatePatchMode(host, $"登录器加壳失败,错误代码ncode={code}！");
            }
            else
            {
                string targetPath = host.OutputDirectory + finalName;
                host.SetProgress(95);
                SaveStream(host, dataStream2, targetPath);
            }

            string url = host.ConfigUrlText;
            UpdatePatchMode(host, $"配置成功 ！\r\n\r\n请把\"{ExtractLastPathSegment(url)}\"上传到你的网站，并确保下面的地址可以正常下载\r\n{url}");
            if (host.ResourcesChanged)
            {
                int result = host.ShowMessage("配置信息已经被修改，是否要重新保存配置信息？", "询问", MessageYesNoQuestion);
                if (result == 6) // IDYES
                {
                    host.SaveAllConfig();
                    UpdatePatchMode(host, "配置信息保存成功！");
                }
                host.ResourcesChanged = false;
            }

            host.SetProgress(100);
            host.SetMainPageIndex(0);
            host.Trace("<<< btnMakeGameLoginClick 主线结束");
        }
        finally
        {
            host.SetGenerateButtonEnabled(true);
        }
    }

    /// <summary>Delphi Copy(RawName, Length(RawName)-3, 4) is case-sensitive.</summary>
    public static string ComputeTargetName(string rawName, int patchMode, string previousFinalName = "")
    {
        rawName = TrimDelphi(rawName);
        if (rawName.Length == 0)
        {
            return patchMode switch
            {
                0 => "GxxM2_176登录器.exe",
                1 => "GxxM2_185登录器.exe",
                2 => "GxxM2_合击登录器.exe",
                3 => "GameLogin.exe",
                4 => "GxxM2_传奇续章登录器.exe",
                5 => "GxxM2_13周年登录器.exe",
                _ => previousFinalName // Delphi's default branch does not assign.
            };
        }

        return rawName.EndsWith(".exe", StringComparison.Ordinal) ? rawName : rawName + ".exe";
    }

    /// <summary>Delphi Trim removes bytes/code points at or below ASCII space only.</summary>
    public static string TrimDelphi(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        int start = 0;
        int end = value.Length - 1;
        while (start <= end && value[start] <= ' ')
            start++;
        while (end >= start && value[end] <= ' ')
            end--;
        return value.Substring(start, end - start + 1);
    }

    /// <summary>Only forward slash is recognized; a path without slash yields an empty string.</summary>
    public static string ExtractLastPathSegment(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        int slash = path.LastIndexOf('/');
        return slash < 0 ? string.Empty : path[(slash + 1)..];
    }

    /// <summary>Delphi ExtractFilePath returns the prefix through the last path separator.</summary>
    public static string ExtractFilePath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        int slash = Math.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
        return slash < 0 ? string.Empty : path[..(slash + 1)];
    }

    /// <summary>Equivalent to the recovered helper: round Abs(to-from) up to dwords, fill $7FFFFFFF.</summary>
    public static void AppendSentinelTable(Stream stream, int from, int to)
    {
        ArgumentNullException.ThrowIfNull(stream);
        int words = (Math.Abs(to - from) + 3) >> 2;
        if (words == 0)
            return;
        stream.Position = stream.Length;
        Span<byte> encoded = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(encoded, 0x7FFFFFFF);
        for (int i = 0; i < words; i++)
            stream.Write(encoded);
    }

    private static void UpdatePatchMode(IMakeGameLoginGenerationHost host, string text) =>
        _ = host.ShowMessage(text, "提示", MessageIconAsterisk);

    private static void SaveStream(IMakeGameLoginGenerationHost host, MemoryStream stream, string path)
    {
        using var snapshot = new MemoryStream(stream.ToArray(), writable: false);
        host.SaveStreamToFile(snapshot, path);
    }

    private static void LoadIntoStream(IMakeGameLoginGenerationHost host, MemoryStream stream, string path)
    {
        stream.SetLength(0);
        stream.Position = 0;
        byte[] bytes = host.ReadAllBytes(path);
        stream.Write(bytes, 0, bytes.Length);
        stream.Position = 0;
    }

    private static void CopyToEnd(Stream source, MemoryStream destination)
    {
        source.Position = 0;
        destination.Position = destination.Length;
        source.CopyTo(destination);
    }

    private static void AppendTail(IMakeGameLoginGenerationHost host, MemoryStream executable, string executableDirectory)
    {
        using var container = new MemoryStream();
        TailLoadResource(host, container, "HDR16");
        TailLoadResource(host, container, "IMAGE");
        TailLoadResource(host, container, "HEAD");
        TailAppendSkinAll(host, container, executableDirectory + "loginskin");
        TailAppendListAndRecord(host, container, executableDirectory);

        byte[] containerBytes = container.ToArray();
        using var compressed = new MemoryStream();
        container.Position = 0;
        using (var compressor = new ZLibStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
            container.CopyTo(compressor);
        byte[] compressedBytes = compressed.ToArray();

        int skip;
        byte[] spill;
        int storedLength;
        if (compressedBytes.Length <= TailBufferLength)
        {
            skip = TailBufferLength - compressedBytes.Length;
            spill = [];
            storedLength = compressedBytes.Length;
        }
        else
        {
            skip = TailPaddingLength;
            storedLength = TailBufferLength - TailPaddingLength;
            spill = compressedBytes.AsSpan(storedLength).ToArray();
        }

        var payload = new byte[TailBufferLength];
        compressedBytes.AsSpan(0, storedLength).CopyTo(payload);
        var trailer = new byte[4128];
        host.FillRandomBytes(trailer.AsSpan(TailKeyOffset, 4096));
        for (int i = 0; i < payload.Length; i++)
            payload[i] ^= trailer[TailKeyOffset + (i & 0xFFF)];
        for (int i = 0; i < spill.Length; i++)
            spill[i] ^= trailer[TailKeyOffset + (i & 0xFFF)];

        uint crcPayload = Crc32(payload.AsSpan(0, TailBufferLength - skip), 0xDBC66688);
        uint crcContainer = Crc32(containerBytes, 0xDBC66688);
        ContainerMagic.CopyTo(trailer, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(trailer.AsSpan(0x10), TailBufferLength);
        BinaryPrimitives.WriteUInt32LittleEndian(trailer.AsSpan(0x14), unchecked((uint)skip));
        BinaryPrimitives.WriteUInt32LittleEndian(trailer.AsSpan(0x18), crcPayload);
        BinaryPrimitives.WriteUInt32LittleEndian(trailer.AsSpan(0x1C), crcContainer);

        executable.Position = executable.Length;
        executable.Write(payload);
        executable.Write(trailer);
        executable.Write(spill);
    }

    private static void TailLoadResource(IMakeGameLoginGenerationHost host, Stream destination, string resourceName)
    {
        using Stream resource = host.OpenResource(resourceName, "CONT");
        resource.CopyTo(destination);
    }

    private static void TailAppendSkinAll(IMakeGameLoginGenerationHost host, Stream destination, string skinPath)
    {
        if (host.FileExists(skinPath))
        {
            byte[] skin = host.ReadAllBytes(skinPath);
            int png = FindPngSignature(skin);
            if (png >= 0)
            {
                destination.Write(skin, png, skin.Length - png);
                return;
            }
        }

        using (Stream pngResource = host.OpenResource("SKINPNG", "CONT"))
            pngResource.CopyTo(destination);
        TailAppendRecord(host, destination, fromAnchor: false);
    }

    private static void TailAppendRecord(IMakeGameLoginGenerationHost host, Stream destination, bool fromAnchor)
    {
        byte[] frozen;
        using (Stream resource = host.OpenResource("TAIL", "CONT"))
        {
            using var copy = new MemoryStream();
            resource.CopyTo(copy);
            frozen = copy.ToArray();
        }

        int at = -1;
        int hits = 0;
        for (int i = 0; i <= frozen.Length - TailAnchor.Length; i++)
        {
            if (!frozen.AsSpan(i, TailAnchor.Length).SequenceEqual(TailAnchor))
                continue;
            hits++;
            if (at < 0)
                at = i;
        }

        if (hits == 1 && fromAnchor)
            destination.Write(frozen, at, frozen.Length - at);
        else if (hits == 1)
        {
            if (at > 0)
                destination.Write(frozen, 0, at);
        }
        else
            destination.Write(frozen);
    }

    private static void TailAppendListAndRecord(IMakeGameLoginGenerationHost host, MemoryStream destination, string executableDirectory)
    {
        if (destination.Length <= 0)
            return;

        byte[] encrypted;
        using (Stream resource = host.OpenResource("TAIL", "CONT"))
        {
            using var copy = new MemoryStream();
            resource.CopyTo(copy);
            encrypted = copy.ToArray();
        }
        if (encrypted.Length != 3794)
            return;

        byte[] record = UnitDes.DecryptDes(encrypted, Encoding.ASCII.GetBytes("3230393649"));
        string listFile = host.ServerListFile;
        if (listFile.Length == 0 && executableDirectory.Length > 0)
            listFile = host.ReadServerListPath(executableDirectory + "Config.ini");

        byte[] listBytes = [];
        if (host.ServerListEnabled && listFile.Length > 0 && host.FileExists(listFile))
            listBytes = GetTStringListTextBytes(host.ReadAllBytes(listFile), host.LegacyAnsiEncoding);

        int listOffset = checked((int)destination.Length);
        if (listBytes.Length > 0)
            destination.Write(listBytes);
        BinaryPrimitives.WriteUInt32LittleEndian(record.AsSpan(3485), unchecked((uint)listOffset));
        BinaryPrimitives.WriteUInt32LittleEndian(record.AsSpan(3489), unchecked((uint)listBytes.Length));

        LoginTailRecordFields fields = host.GetTailRecordFields();
        if (fields.MainFormAvailable)
        {
            record[0] = unchecked((byte)fields.PatchMode);
            PutShortString(record, 1, 30, fields.LinkName, host.LegacyAnsiEncoding);
            PutCString(record, 3033, 60, fields.Tcp1, host.LegacyAnsiEncoding);
            BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(3093), unchecked((ushort)fields.TcpPort1));
            PutCString(record, 3095, 60, fields.TcpFile1, host.LegacyAnsiEncoding);
            PutCString(record, 3155, 60, fields.Tcp2, host.LegacyAnsiEncoding);
            BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(3215), unchecked((ushort)fields.TcpPort2));
            PutCString(record, 3217, 60, fields.TcpFile2, host.LegacyAnsiEncoding);
            PutShortString(record, 3277, 30, fields.ClientFileName, host.LegacyAnsiEncoding);
            PutShortString(record, 3316, 30, fields.ClientDataFileName, host.LegacyAnsiEncoding);
            PutShortString(record, 3355, 50, fields.ResourcesDirectoryName, host.LegacyAnsiEncoding);
            PutShortString(record, 3406, 30, TrimDelphi(fields.GamePlan), host.LegacyAnsiEncoding);
            PutShortString(record, 3493, 50, fields.UpdatePassword, host.LegacyAnsiEncoding);
            PutShortString(record, 3544, 20, fields.LoginConfigFileName, host.LegacyAnsiEncoding);
        }
        // These globals are populated regardless of whether the main form exists.
        PutShortString(record, 3631, 20, fields.CheckServerListKey, host.LegacyAnsiEncoding);
        PutShortString(record, 3652, 30, fields.ClientDirectoryName, host.LegacyAnsiEncoding);
        PutShortString(record, 3731, 20, fields.SetupSection, host.LegacyAnsiEncoding);
        PutShortString(record, 3752, 20, fields.ServerSection, host.LegacyAnsiEncoding);
        PutShortString(record, 3773, 20, fields.UpgradeSection, host.LegacyAnsiEncoding);

        byte[] cipher = UnitDes.EncryptDes(record, Encoding.ASCII.GetBytes("3230393649"));
        destination.Write(cipher);
    }

    private static byte[] GetTStringListTextBytes(byte[] fileBytes, Encoding encoding)
    {
        string text = encoding.GetString(fileBytes);
        string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
        string[] lines = normalized.Split('\n');
        if (lines.Length > 0 && lines[^1].Length == 0)
            lines = lines[..^1];
        string result = lines.Length == 0 ? string.Empty : string.Join("\r\n", lines) + "\r\n";
        return encoding.GetBytes(result);
    }

    private static void PutShortString(byte[] buffer, int offset, int fieldLength, string value, Encoding encoding)
    {
        buffer.AsSpan(offset, fieldLength).Clear();
        byte[] bytes = encoding.GetBytes(value);
        int count = Math.Min(bytes.Length, fieldLength - 1);
        buffer[offset] = unchecked((byte)count);
        bytes.AsSpan(0, count).CopyTo(buffer.AsSpan(offset + 1, count));
    }

    private static void PutCString(byte[] buffer, int offset, int fieldLength, string value, Encoding encoding)
    {
        buffer.AsSpan(offset, fieldLength).Clear();
        byte[] bytes = encoding.GetBytes(value);
        int count = Math.Min(bytes.Length, fieldLength - 1);
        bytes.AsSpan(0, count).CopyTo(buffer.AsSpan(offset, count));
    }

    private static int FindPngSignature(ReadOnlySpan<byte> bytes)
    {
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        return bytes.IndexOf(signature);
    }

    private static uint Crc32(ReadOnlySpan<byte> bytes, uint seed)
    {
        uint crc = seed ^ 0xFFFFFFFF;
        foreach (byte value in bytes)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
        }
        return crc ^ 0xFFFFFFFF;
    }
}
