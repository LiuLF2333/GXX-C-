// C# port of GameOfGeeM2/DBServer/PlugIn.pas.
// The source keeps its TPlugInfo records in a VCL TList; this managed version
// preserves the same load/validate/keep and unload order while isolating Win32 DLL
// loading and PlugList.txt encoding behind IPluginLibraryHost.

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.DBServer.RecoveredHandlers;

namespace GameOfGeeM2.CSharp.DBServer;

[UnmanagedFunctionPointer(CallingConvention.StdCall)]
public delegate int TFunctionValue();

[UnmanagedFunctionPointer(CallingConvention.StdCall)]
public delegate void TConvert(nint oldData, nint newData);

/// <summary>Managed representation of a successfully validated DBServer plugin.</summary>
public sealed class TPlugInfo
{
    internal TPlugInfo(string dllName, nint module, TFunctionValue oldVersion,
        TFunctionValue newVersion, TFunctionValue oldVersionSize,
        TFunctionValue newVersionSize, TConvert convert)
    {
        DllName = dllName;
        Module = module;
        OldVersion = oldVersion;
        NewVersion = newVersion;
        OldVersionSize = oldVersionSize;
        NewVersionSize = newVersionSize;
        Convert = convert;
    }

    public string DllName { get; }

    /// <summary>The Pascal field sDesc is not populated by PlugIn.pas and remains empty.</summary>
    public string Description => string.Empty;

    /// <summary>Native handle, valid until TPlugInManage.UnLoadPlugIn is called.</summary>
    public nint Module { get; }

    // Keeping typed delegate references here roots all exported callbacks for the
    // entire module lifetime, matching Delphi's function-pointer fields.
    public TFunctionValue OldVersion { get; }
    public TFunctionValue NewVersion { get; }
    public TFunctionValue OldVersionSize { get; }
    public TFunctionValue NewVersionSize { get; }
    public TConvert Convert { get; }
}

/// <summary>Host boundary for file access, Delphi ANSI text, and native DLL exports.</summary>
public interface IPluginLibraryHost
{
    bool FileExists(string path);
    IEnumerable<string> ReadPlugList(string path);
    nint LoadLibrary(string path);
    TDelegate? GetProcAddress<TDelegate>(nint module, string exportName) where TDelegate : Delegate;
    void FreeLibrary(nint module);
}

/// <summary>Windows implementation for the DBServer Win32 plugin ABI.</summary>
public sealed class WindowsPluginLibraryHost : IPluginLibraryHost
{
    private readonly Encoding _legacyEncoding;

    public WindowsPluginLibraryHost(Encoding? legacyEncoding = null)
    {
        _legacyEncoding = legacyEncoding ?? GetWindowsAnsiEncoding();
    }

    public bool FileExists(string path) => File.Exists(path);

    public IEnumerable<string> ReadPlugList(string path) => File.ReadAllLines(path, _legacyEncoding);

    public nint LoadLibrary(string path)
    {
        try { return NativeLibrary.Load(path); }
        catch (DllNotFoundException) { return 0; }
        catch (BadImageFormatException) { return 0; }
        catch (FileLoadException) { return 0; }
        catch (ArgumentException) { return 0; }
        catch (NotSupportedException) { return 0; }
    }

    public TDelegate? GetProcAddress<TDelegate>(nint module, string exportName) where TDelegate : Delegate
    {
        if (module == 0 || !NativeLibrary.TryGetExport(module, exportName, out nint address)) return null;
        try { return Marshal.GetDelegateForFunctionPointer<TDelegate>(address); }
        catch (ArgumentException) { return null; }
    }

    public void FreeLibrary(nint module)
    {
        if (module != 0) NativeLibrary.Free(module);
    }

    private static Encoding GetWindowsAnsiEncoding()
    {
        if (!OperatingSystem.IsWindows()) return Encoding.Latin1;
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        // TStringList.LoadFromFile on Delphi's Unicode build decodes the
        // BOM-less PlugList.txt through the process Windows ACP. The managed
        // current culture can be different (and Encoding.Default is UTF-8 on
        // modern .NET), so query GetACP rather than the user locale.
        return Encoding.GetEncoding(checked((int)GetACP()),
            EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}

/// <summary>
/// C# port of TPlugInManage. PlugList.txt is read in order; trimmed blank/comment
/// entries and missing libraries are ignored. A DLL is retained only when all five
/// required exports exist. Unload disposes each entry and frees its module, then clears
/// the list, matching the source's deterministic UnLoadPlugIn sequence.
/// </summary>
public sealed class TPlugInManage : IDisposable
{
    private readonly IPluginLibraryHost _host;
    private readonly string _filePath;
    private bool _disposed;

    public TPlugInManage(string filePath, IPluginLibraryHost host)
    {
        _filePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    public List<TPlugInfo> PlugList { get; } = new();

    /// <summary>Uses the same literal path concatenation as g_sFilePath + 'PlugList.txt'.</summary>
    public void LoadPlugIn()
    {
        ThrowIfDisposed();
        string listPath = _filePath + "PlugList.txt";
        if (!_host.FileExists(listPath)) return;

        foreach (string rawLine in _host.ReadPlugList(listPath))
        {
            string libraryName = PluginEntryTrimPolicy.TrimLikeDelphi(rawLine);
            if (libraryName.Length == 0 || libraryName[0] == ';') continue;

            string libraryPath = _filePath + libraryName;
            if (!_host.FileExists(libraryPath)) continue;

            nint module = _host.LoadLibrary(libraryPath);
            // Delphi's LoadLibrary result check is literally THandle > 32.
            if (module <= 32) continue;

            try
            {
                TFunctionValue? oldVersion = _host.GetProcAddress<TFunctionValue>(module, "OldVersion");
                TFunctionValue? newVersion = _host.GetProcAddress<TFunctionValue>(module, "NewVersion");
                TFunctionValue? oldVersionSize = _host.GetProcAddress<TFunctionValue>(module, "OldVersionSize");
                TFunctionValue? newVersionSize = _host.GetProcAddress<TFunctionValue>(module, "NewVersionSize");
                TConvert? convert = _host.GetProcAddress<TConvert>(module, "Convert");
                if (oldVersion is not null && newVersion is not null &&
                    oldVersionSize is not null && newVersionSize is not null && convert is not null)
                {
                    PlugList.Add(new TPlugInfo(libraryPath, module, oldVersion, newVersion,
                        oldVersionSize, newVersionSize, convert));
                    module = 0; // ownership transferred to PlugList
                }
            }
            finally
            {
                // Invalid/incomplete plugins are immediately unloaded, as in Pascal.
                if (module > 32) _host.FreeLibrary(module);
            }
        }
    }

    public void UnLoadPlugIn()
    {
        ThrowIfDisposed();
        foreach (TPlugInfo plugin in PlugList)
            _host.FreeLibrary(plugin.Module);
        PlugList.Clear();
    }

    public void Dispose()
    {
        if (_disposed) return;
        if (PlugList.Count > 0) UnLoadPlugIn();
        _disposed = true;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
