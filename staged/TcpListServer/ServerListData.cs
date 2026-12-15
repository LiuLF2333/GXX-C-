using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace GameOfGeeM2.CSharp.TcpListServer;

/// <summary>Metadata exposed for a parsed server-list file.</summary>
public sealed record ListDataInfo(string Name, string Md5, DateTime CreatedAt);

/// <summary>Parsed file content retained for transmission to clients.</summary>
public sealed record ListDataInfoEx(string File, DateTime CreatedAt, string Md5, byte[] Data);

/// <summary>
/// Loads the configured .txt list directory, parses INI files containing a [Server]
/// section, encrypts non-comment lines using the original 20-byte chaining scheme,
/// and exposes the compressed payload indexed by lower-case file name.
///
/// Port notes: this replaces Delphi's TStringList/TMemIniFile and WinSRWLock with
/// .NET equivalents. ANSI text follows Windows code page 936 (GBK), as used by the
/// original Chinese deployment. The callback is a managed delegate; Delphi's raw
/// Code/Data method pointer pair is represented by a closure supplied by the caller.
/// </summary>
public sealed class ServerListData : IDisposable
{
    private const int MinFileSize = 7;
    private const int MaxFileSize = 0x1400000;
    private const string MarkerText = ";++++++++++++++++++++";
    private const string CrLf = "\r\n";
    private static readonly byte[] Key = DeriveDesKey();
    private static readonly Encoding AnsiEncoding = CreateAnsiEncoding();

    private readonly ReaderWriterLockSlim _lock = new(LockRecursionPolicy.NoRecursion);
    private readonly Action<IReadOnlyList<ListDataInfo>>? _onUpdate;
    private Dictionary<string, ListDataInfoEx> _listData = new(StringComparer.Ordinal);
    private bool _disposed;

    public ServerListData(string listDir, Action<IReadOnlyList<ListDataInfo>>? onUpdate = null)
    {
        ListDir = listDir ?? throw new ArgumentNullException(nameof(listDir));
        _onUpdate = onUpdate;
        RootPath = AppContext.BaseDirectory;
        LoadFrom(ListDir);
    }

    public string ListDir { get; }
    private string RootPath { get; }

    public void ReloadListData() => LoadFrom(ListDir);

    /// <summary>Look up a payload using the original case-insensitive, no-trim key rule.</summary>
    public byte[]? GetListFileData(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        ThrowIfDisposed();
        var key = name.ToLowerInvariant();
        _lock.EnterReadLock();
        try
        {
            return _listData.TryGetValue(key, out var info) ? info.Data : null;
        }
        finally
        {
            _lock.ExitReadLock();
        }
    }

    /// <summary>Build an encrypted wire line. The input is encoded using GBK first.</summary>
    public static string EncryptLine(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (line.Length == 0)
            return string.Empty;

        byte[] source = AnsiEncoding.GetBytes(line);
        byte[] state = Enumerable.Repeat((byte)0x8F, 20).ToArray();
        EncryptDesBlock(state.AsSpan(0, 8));
        byte[] transformed = TransformBlock20(source, state);
        return Convert.ToHexString(Encoding.ASCII.GetBytes(Convert.ToBase64String(transformed)));
    }

    /// <summary>
    /// Enumerate and parse a directory, notify with the new valid list, then atomically
    /// replace the lookup table. A missing directory or empty enumeration clears it,
    /// matching the recovered Delphi control flow.
    /// </summary>
    public void LoadFrom(string fileName)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(fileName);
        string fullPath = Path.GetFullPath(RootPath + fileName);
        var files = new List<string>();
        var next = new Dictionary<string, ListDataInfoEx>(StringComparer.Ordinal);
        var display = new List<ListDataInfo>();

        // Original EnumFiles only includes top-level .txt files, lowercases the full path,
        // and does not recurse. Windows path lookup remains case-insensitive.
        // Delphi calls DirectoryExists(AFileName), but passes the rooted path to
        // EnumFiles immediately afterward. Preserve this observable split: when
        // the process CWD differs from the executable directory, a relative path
        // can enumerate under RootPath only if it also exists relative to CWD.
        if (Directory.Exists(fileName))
        {
            foreach (string actualPath in Directory.EnumerateFiles(fullPath, "*", SearchOption.TopDirectoryOnly))
            {
                if (!string.Equals(Path.GetExtension(actualPath), ".txt", StringComparison.OrdinalIgnoreCase))
                    continue;
                files.Add(actualPath.ToLowerInvariant());
            }

            if (files.Count > 0)
            {
                foreach (string path in files)
                {
                    if (!TryParseListFile(path, out var info))
                        continue;

                    string name = Path.GetFileName(path);
                    display.Add(new ListDataInfo(name, info.Md5, info.CreatedAt));
                    next[name.ToLowerInvariant()] = info;
                }
                _onUpdate?.Invoke(display);
            }
        }

        Dictionary<string, ListDataInfoEx>? old = null;
        _lock.EnterWriteLock();
        try
        {
            if (next.Count > 0)
            {
                old = _listData;
                _listData = next;
            }
            else
            {
                _listData.Clear();
            }
        }
        finally
        {
            _lock.ExitWriteLock();
        }
        // Drop the replaced dictionary after releasing the write lock, as Delphi does.
        old?.Clear();
    }

    private static bool TryParseListFile(string filePath, out ListDataInfoEx info)
    {
        info = new ListDataInfoEx(string.Empty, default, string.Empty, Array.Empty<byte>());
        if (!File.Exists(filePath))
            return false;

        var fileInfo = new FileInfo(filePath);
        if (fileInfo.Length > MaxFileSize)
            return false;

        byte[] original = File.ReadAllBytes(filePath);
        if (original.Length < MinFileSize || !ContainsServerSection(original))
            return false;

        string md5 = Convert.ToHexString(MD5.HashData(original));
        DateTime createdAt = DateTime.Now;
        string text = DecodeText(original);
        var encryptedLines = new StringBuilder();
        foreach (string rawLine in SplitLines(text))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line[0] == ';')
                continue;
            encryptedLines.Append(EncryptLine(line)).Append(CrLf);
        }

        if (encryptedLines.Length == 0)
            return false;

        string marked = MarkerText + CrLf + encryptedLines;
        byte[] payload = CompressZlib(AnsiEncoding.GetBytes(marked));
        info = new ListDataInfoEx(filePath, createdAt, md5, payload);
        return true;
    }

    private static bool ContainsServerSection(byte[] bytes)
    {
        if (bytes.Length < MinFileSize)
            return false;

        string text = DecodeText(bytes);
        foreach (string rawLine in SplitLines(text))
        {
            string line = rawLine.Trim();
            if (line.Length >= 2 && line[0] == '[' && line[^1] == ']'
                && string.Equals(line[1..^1], "Server", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static IEnumerable<string> SplitLines(string text)
    {
        using var reader = new StringReader(text);
        string? line;
        while ((line = reader.ReadLine()) is not null)
            yield return line;
    }

    private static string DecodeText(byte[] bytes)
    {
        // TStringList.LoadFromStream recognizes common BOMs; absent a BOM the source
        // uses the Windows ANSI code page. Support UTF-8/UTF-16 BOMs and GBK otherwise.
        if (bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble))
            return Encoding.UTF8.GetString(bytes, Encoding.UTF8.Preamble.Length, bytes.Length - Encoding.UTF8.Preamble.Length);
        if (bytes.AsSpan().StartsWith(Encoding.Unicode.Preamble))
            return Encoding.Unicode.GetString(bytes, Encoding.Unicode.Preamble.Length, bytes.Length - Encoding.Unicode.Preamble.Length);
        if (bytes.AsSpan().StartsWith(Encoding.BigEndianUnicode.Preamble))
            return Encoding.BigEndianUnicode.GetString(bytes, Encoding.BigEndianUnicode.Preamble.Length, bytes.Length - Encoding.BigEndianUnicode.Preamble.Length);
        return AnsiEncoding.GetString(bytes);
    }

    private static byte[] CompressZlib(byte[] input)
    {
        using var output = new MemoryStream();
        // Delphi clDefault is zlib's default compression level. Optimal maps to the
        // corresponding default/normal zlib compression mode in .NET.
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(input, 0, input.Length);
        return output.ToArray();
    }

    private static byte[] TransformBlock20(byte[] source, byte[] state)
    {
        var result = new byte[source.Length];
        int position = 0;
        while (source.Length - position >= 20)
        {
            byte[] block = new byte[20];
            for (int i = 0; i < block.Length; i++)
                block[i] = (byte)(source[position + i] ^ state[i]);
            EncryptDesBlock(block.AsSpan(0, 8));
            Buffer.BlockCopy(block, 0, state, 0, block.Length);
            Buffer.BlockCopy(block, 0, result, position, block.Length);
            position += 20;
        }

        int remaining = source.Length - position;
        if (remaining > 0)
        {
            EncryptDesBlock(state.AsSpan(0, 8));
            for (int i = 0; i < remaining; i++)
                result[position + i] = (byte)(source[position + i] ^ state[i]);
        }
        return result;
    }

    private static void EncryptDesBlock(Span<byte> block)
    {
        using DES des = DES.Create();
        des.Key = Key;
        des.Mode = CipherMode.ECB;
        des.Padding = PaddingMode.None;
        using ICryptoTransform encryptor = des.CreateEncryptor();
        byte[] input = block.ToArray();
        byte[] output = encryptor.TransformFinalBlock(input, 0, input.Length);
        output.CopyTo(block);
    }

    private static byte[] DeriveDesKey()
    {
        // Original computes SHA1(Int64ToStr(0xC08BE531))[0..7]. The Delphi constant
        // is unsigned in the immediate, so its decimal string is "3230393649".
        byte[] digest = SHA1.HashData(Encoding.ASCII.GetBytes("3230393649"));
        return digest[..8];
    }

    private static Encoding CreateAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    public void Dispose()
    {
        if (_disposed)
            return;
        _lock.EnterWriteLock();
        try
        {
            _listData.Clear();
            _disposed = true;
        }
        finally
        {
            _lock.ExitWriteLock();
            _lock.Dispose();
        }
    }
}
