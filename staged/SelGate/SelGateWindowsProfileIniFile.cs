using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>
/// Win32 profile-file implementation of the SelGate <see cref="ISelGateIniFile"/> seam.
/// Delphi's <c>TIniFile</c> uses the Windows profile APIs, so this adapter keeps the
/// application-facing configuration code independent from a particular INI parser while
/// preserving the legacy Config.ini file and numeric boolean representation.
/// </summary>
public sealed class SelGateWindowsProfileIniFile : ISelGateIniFile
{
    private readonly string _fileName;
    private bool _disposed;

    public SelGateWindowsProfileIniFile(string fileName)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("SelGate profile INI files require Windows.");
        _fileName = Path.GetFullPath(fileName);
    }

    public string ReadString(string section, string ident, string defaultValue)
    {
        ThrowIfDisposed();
        var buffer = new StringBuilder(512);
        while (true)
        {
            uint copied = GetPrivateProfileStringW(section, ident, defaultValue, buffer,
                checked((uint)buffer.Capacity), _fileName);
            if (copied < buffer.Capacity - 1 || buffer.Capacity >= 32_768)
                return buffer.ToString();
            buffer.EnsureCapacity(Math.Min(buffer.Capacity * 2, 32_768));
        }
    }

    public void WriteString(string section, string ident, string value)
    {
        ThrowIfDisposed();
        if (!WritePrivateProfileStringW(section, ident, value, _fileName))
            throw new IOException($"Could not write [{section}] {ident} to {_fileName}.",
                new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
    }

    public int ReadInteger(string section, string ident, int defaultValue)
    {
        ThrowIfDisposed();
        return unchecked((int)GetPrivateProfileIntW(section, ident,
            unchecked((uint)defaultValue), _fileName));
    }

    public void WriteInteger(string section, string ident, int value) =>
        WriteString(section, ident, value.ToString(CultureInfo.InvariantCulture));

    public bool ReadBool(string section, string ident, bool defaultValue)
    {
        // TConfigMgr stores booleans through TIniFile.WriteBool, which is numeric in
        // this Delphi build. Accept textual True/False as TIniFile does for old files.
        string value = ReadString(section, ident, defaultValue ? "1" : "0");
        if (value.Equals("true", StringComparison.OrdinalIgnoreCase)) return true;
        if (value.Equals("false", StringComparison.OrdinalIgnoreCase)) return false;
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.CurrentCulture, out int parsed)
            ? parsed != 0 : defaultValue;
    }

    public void WriteBool(string section, string ident, bool value) => WriteString(section, ident, value ? "1" : "0");

    public double ReadFloat(string section, string ident, double defaultValue)
    {
        string fallback = defaultValue.ToString("G", CultureInfo.CurrentCulture);
        return double.TryParse(ReadString(section, ident, fallback), NumberStyles.Float,
            CultureInfo.CurrentCulture, out double value) ? value : defaultValue;
    }

    public void WriteFloat(string section, string ident, double value) =>
        WriteString(section, ident, value.ToString("G", CultureInfo.CurrentCulture));

    public void Dispose() => _disposed = true;

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    [DllImport("kernel32.dll", EntryPoint = "GetPrivateProfileStringW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetPrivateProfileStringW(string section, string ident, string defaultValue,
        StringBuilder returnedString, uint size, string fileName);

    [DllImport("kernel32.dll", EntryPoint = "GetPrivateProfileIntW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetPrivateProfileIntW(string section, string ident, uint defaultValue, string fileName);

    [DllImport("kernel32.dll", EntryPoint = "WritePrivateProfileStringW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WritePrivateProfileStringW(string section, string ident, string? value, string fileName);
}
