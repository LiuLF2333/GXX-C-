using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace GameOfGeeM2.CSharp.ClientHge.PlugIn;

/// <summary>Pointer to the host's fully initialized legacy TClientAPI table and its exact ABI size.</summary>
public readonly record struct ClientPluginApiBlock(IntPtr Pointer, int Size)
{
    public void Validate()
    {
        if (Pointer == IntPtr.Zero) throw new ArgumentException("The client plug-in API table pointer is null.");
        if (Size <= 0) throw new ArgumentOutOfRangeException(nameof(Size));
    }
}

[UnmanagedFunctionPointer(CallingConvention.StdCall)]
public delegate int TPlugInit(IntPtr clientApi, int apiSize);

[UnmanagedFunctionPointer(CallingConvention.StdCall)]
public delegate void TPlugUnInit();

/// <summary>Loaded native module boundary. Each export is resolved from the owning module.</summary>
public interface IClientPluginModule : IDisposable
{
    TPlugInit? GetInitialize();
    TPlugUnInit? GetUninitialize();
}

/// <summary>Filesystem, native loader, checksum, and debug-output boundary around the client host.</summary>
public interface IClientPluginRuntime
{
    bool FileExists(string path);
    byte[] ReadAllBytes(string path);
    IClientPluginModule? LoadLibrary(string path);
    string RivestFile(string path);
    void DebugOutStr(string message);
}

/// <summary>Real Windows DLL loader for the Delphi CInit/CUnInit exports.</summary>
public sealed class NativeClientPluginRuntime : IClientPluginRuntime
{
    public bool FileExists(string path) => File.Exists(path);
    public byte[] ReadAllBytes(string path) => File.ReadAllBytes(path);

    public IClientPluginModule? LoadLibrary(string path)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Client plug-ins are native Windows DLLs.");
        try { return new NativeClientPluginModule(NativeLibrary.Load(path)); }
        catch (DllNotFoundException) { return null; }
        catch (BadImageFormatException) { return null; }
        catch (FileLoadException) { return null; }
    }

    public string RivestFile(string path) => Convert.ToHexString(MD5.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
    public void DebugOutStr(string message) => System.Diagnostics.Debug.WriteLine(message);

    private sealed class NativeClientPluginModule : IClientPluginModule
    {
        private IntPtr _handle;
        private TPlugInit? _initialize;
        private TPlugUnInit? _uninitialize;

        public NativeClientPluginModule(IntPtr handle) => _handle = handle;

        public TPlugInit? GetInitialize()
        {
            if (_handle == IntPtr.Zero) return null;
            if (_initialize is not null) return _initialize;
            if (!NativeLibrary.TryGetExport(_handle, "CInit", out var address)) return null;
            return _initialize = Marshal.GetDelegateForFunctionPointer<TPlugInit>(address);
        }

        public TPlugUnInit? GetUninitialize()
        {
            if (_handle == IntPtr.Zero) return null;
            if (_uninitialize is not null) return _uninitialize;
            if (!NativeLibrary.TryGetExport(_handle, "CUnInit", out var address)) return null;
            return _uninitialize = Marshal.GetDelegateForFunctionPointer<TPlugUnInit>(address);
        }

        public void Dispose()
        {
            var handle = Interlocked.Exchange(ref _handle, IntPtr.Zero);
            if (handle != IntPtr.Zero) NativeLibrary.Free(handle);
            _initialize = null;
            _uninitialize = null;
            GC.SuppressFinalize(this);
        }
    }
}

/// <summary>Host globals used by the plug-in manager, including the exact ClientAPI pointer.</summary>
public interface IClientPluginHost
{
    string SelfFilePath { get; }
    IList<string> PlugNameList { get; }
    ClientPluginApiBlock ClientApi { get; }
    IClientPluginRuntime Runtime { get; }
}

/// <summary>Equivalent to Delphi TPlugInfo; ImageBytes retain the source memory-stream contents.</summary>
public sealed class TPlugInfo
{
    internal TPlugInfo(string fileName, byte[] imageBytes, IClientPluginModule module, string md5)
    {
        FileName = fileName;
        ImageBytes = imageBytes;
        Module = module;
        MD5 = md5;
    }

    public string FileName { get; }
    public ReadOnlyMemory<byte> ImageBytes { get; }
    public IClientPluginModule Module { get; }
    public string MD5 { get; }
}

/// <summary>
/// Port of the concrete loader/lifecycle portion of Client-HGE/PlugIn/PlugEngine.pas.
/// Its large TClientAPI function table is intentionally an opaque host-provided ABI block;
/// the host must populate every callback using its matching 32-bit Delphi layout before LoadPlugIn.
/// This class does not claim to implement InitializeAPI or the hundreds of graphics/UI/actor callbacks.
/// </summary>
public sealed class TPlugInManage : IDisposable
{
    private readonly IClientPluginHost _host;
    private readonly List<TPlugInfo> _plugList = [];
    private bool _disposed;

    public TPlugInManage(IClientPluginHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _ = Runtime;
    }

    public IList<string> PlugNameList => _host.PlugNameList;
    public IReadOnlyList<TPlugInfo> PlugList => _plugList.AsReadOnly();
    private IClientPluginRuntime Runtime => _host.Runtime ?? throw new InvalidOperationException("A plug-in runtime is required.");

    /// <summary>Loads in configured order. Repeated calls intentionally append duplicates like Delphi.</summary>
    public void LoadPlugIn()
    {
        ThrowIfDisposed();
        var api = _host.ClientApi;
        api.Validate();
        foreach (var configuredName in PlugNameList)
        {
            var name = configuredName.Trim();
            if (name.Length == 0 || name[0] == ';') continue;

            // Delphi concatenated SelfFilePath + "PlugIn\\" + name; Path.Combine preserves that layout
            // while correctly handling hosts whose executable path lacks a trailing separator.
            var fileName = Path.Combine(_host.SelfFilePath, "PlugIn", name);
            if (!Runtime.FileExists(fileName)) continue;

            byte[] imageBytes;
            try { imageBytes = Runtime.ReadAllBytes(fileName); }
            catch { imageBytes = []; } // source catches load failure, clears its stream, then logs case 1
            if (imageBytes.Length == 0)
            {
                Runtime.DebugOutStr($"[Exception] LoadPlugIn 1 {fileName}");
                continue;
            }

            IClientPluginModule? module;
            try { module = Runtime.LoadLibrary(fileName); }
            catch { module = null; }
            if (module is null)
            {
                Runtime.DebugOutStr($"[Exception] LoadPlugIn 2 {fileName}");
                continue;
            }

            TPlugInit? initialize;
            try { initialize = module.GetInitialize(); }
            catch
            {
                module.Dispose();
                throw;
            }
            if (initialize is null)
            {
                Runtime.DebugOutStr($"[Exception] LoadPlugIn 3 {fileName}");
                module.Dispose();
                continue;
            }

            int pluginApiSize;
            try { pluginApiSize = initialize(api.Pointer, api.Size); }
            catch
            {
                // The Delphi code lets plug-in exceptions escape. Releasing the module avoids
                // pinning a partially initialized DLL while preserving exception propagation.
                module.Dispose();
                throw;
            }
            if (pluginApiSize != api.Size)
            {
                Runtime.DebugOutStr($"[Exception] LoadPlugIn 4 {fileName} PLUGAPISIZE:{pluginApiSize} SizeOf(TClientAPI):{api.Size}");
                module.Dispose(); // source does not call CUnInit on a size mismatch
                continue;
            }

            string md5;
            try { md5 = Runtime.RivestFile(fileName); }
            catch
            {
                module.Dispose();
                throw;
            }
            _plugList.Add(new TPlugInfo(fileName, imageBytes, module, md5));
        }
    }

    /// <summary>Calls optional CUnInit before releasing each module and clears registrations.</summary>
    public void UnLoadPlugIn()
    {
        ThrowIfDisposed();
        Exception? firstError = null;
        foreach (var plugin in _plugList)
        {
            try { plugin.Module.GetUninitialize()?.Invoke(); }
            catch (Exception ex) { firstError ??= ex; }
            finally { plugin.Module.Dispose(); }
        }
        _plugList.Clear();
        if (firstError is not null) throw new InvalidOperationException("A plug-in CUnInit export failed.", firstError);
    }

    public void Dispose()
    {
        if (_disposed) return;
        try { UnLoadPlugIn(); }
        finally { _disposed = true; }
        GC.SuppressFinalize(this);
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(TPlugInManage));
    }
}
