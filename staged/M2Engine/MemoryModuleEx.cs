// Managed compatibility facade for M2Engine/MemoryModuleEx.pas.
//
// Delphi's unit maps PE images directly into the current process and supports
// both I386 and AMD64 builds, including TLS callbacks and DIR64 relocations in
// its x64 build. This facade reuses the checked PE32 backend in
// Common/MemoryModule.cs -> Client-HGE/Bass/DLLLoader.cs. The current backend
// only executes PE32/I386 on Windows x86; it does not run TLS callbacks, expose
// unnamed ordinals, or suppress DllMain on attach/detach. These limitations are
// rejected/documented instead of silently claiming binary compatibility.
// Loading a native DLL executes arbitrary code; only load trusted images.

using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using GameOfGeeM2.CSharp.Common;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Source-compatible opaque handle for the Delphi <c>TMemoryModule</c> value.
/// It is a managed registry token, not the native image base address.
/// </summary>
public static class MemoryModuleEx
{
    private const int ErrorBadExeFormat = 193;
    private const int ErrorOutOfMemory = 8;
    private const int ErrorProcNotFound = 127;
    private const int ErrorDllInitFailed = 1114;

    private static readonly ConcurrentDictionary<nint, MemoryModule> Modules = new();
    private static long _nextHandle;
    private static readonly ThreadLocal<int> LastError = new(() => 0);
    private static Encoding _legacyEncoding = CreateSystemAnsiEncoding();

    /// <summary>
    /// Encoding used when a legacy ANSI name is supplied as bytes. The Delphi
    /// project is Unicode, but this API's exported symbol name is PAnsiChar.
    /// </summary>
    public static Encoding LegacyEncoding
    {
        get => Volatile.Read(ref _legacyEncoding);
        set => Volatile.Write(ref _legacyEncoding, value ?? throw new ArgumentNullException(nameof(value)));
    }

    /// <summary>Gets the last Win32-shaped error code on this thread.</summary>
    public static int GetLastError() => LastError.Value;

    /// <summary>Loads a memory image. Empty or malformed images return a zero handle.</summary>
    public static IntPtr MemoryLoadLibrary(byte[]? data)
    {
        if (data is null)
        {
            SetLastError(ErrorBadExeFormat);
            return IntPtr.Zero;
        }
        return MemoryLoadLibrary(data.AsMemory());
    }

    /// <summary>
    /// Loads <paramref name="image"/> and returns an opaque handle. This safe
    /// overload requires a bounded managed buffer; there is deliberately no
    /// pointer-only overload because the Delphi API has no image length.
    /// </summary>
    public static IntPtr MemoryLoadLibrary(ReadOnlyMemory<byte> image)
    {
        SetLastError(0);
        if (image.IsEmpty)
        {
            SetLastError(ErrorBadExeFormat);
            return IntPtr.Zero;
        }

        int runCode = 0;
        MemoryModule? module = MemoryModuleLoader.MemoryLoadLibary(image, ref runCode);
        if (module is null)
        {
            // MemoryModuleLoader reports detailed validation stages 0..6 and
            // a combined backend stage 7. The original unit sets Win32 errors;
            // the shared backend does not expose every native failure stage.
            SetLastError(runCode <= 6 ? ErrorBadExeFormat : ErrorDllInitFailed);
            return IntPtr.Zero;
        }

        nint handle = Register(module);
        if (handle == 0)
        {
            module.Dispose();
            SetLastError(ErrorOutOfMemory);
            return IntPtr.Zero;
        }
        return new IntPtr(handle);
    }

    /// <summary>Resolves an exported function by name.</summary>
    public static IntPtr MemoryGetProcAddress(IntPtr module, string? name)
    {
        SetLastError(0);
        if (!Modules.TryGetValue(module, out MemoryModule? loaded) || string.IsNullOrEmpty(name))
        {
            SetLastError(ErrorProcNotFound);
            return IntPtr.Zero;
        }

        IntPtr address = loaded.GetProcAddress(name);
        if (address == IntPtr.Zero) SetLastError(ErrorProcNotFound);
        return address;
    }

    /// <summary>Resolves a legacy ANSI symbol name by its bounded byte representation.</summary>
    public static IntPtr MemoryGetProcAddress(IntPtr module, ReadOnlySpan<byte> ansiName)
    {
        int zero = ansiName.IndexOf((byte)0);
        if (zero >= 0) ansiName = ansiName[..zero];
        return MemoryGetProcAddress(module, LegacyEncoding.GetString(ansiName));
    }

    /// <summary>
    /// Resolves a name or a MAKEINTRESOURCE-style ordinal. Unnamed ordinal
    /// exports are unavailable through the current backend and return zero.
    /// </summary>
    public static IntPtr MemoryGetProcAddress(IntPtr module, IntPtr nameOrOrdinal)
    {
        nuint value = unchecked((nuint)nameOrOrdinal);
        if (value <= ushort.MaxValue)
            return MemoryGetProcAddress(module, checked((int)value));

        string name = System.Runtime.InteropServices.Marshal.PtrToStringAnsi(nameOrOrdinal) ?? string.Empty;
        return MemoryGetProcAddress(module, name);
    }

    /// <summary>Resolves a named ordinal in the image's export table.</summary>
    public static IntPtr MemoryGetProcAddress(IntPtr module, int ordinal)
    {
        SetLastError(0);
        if (!Modules.TryGetValue(module, out MemoryModule? loaded) || ordinal < 0)
        {
            SetLastError(ErrorProcNotFound);
            return IntPtr.Zero;
        }

        IntPtr address = loaded.GetProcAddress(ordinal);
        if (address == IntPtr.Zero) SetLastError(ErrorProcNotFound);
        return address;
    }

    /// <summary>
    /// Releases a loaded image. The Delphi <c>isProcessDetach=false</c> option
    /// cannot be honored by the current backing loader and is rejected.
    /// </summary>
    public static void MemoryFreeLibrary(IntPtr module, bool isProcessDetach = true)
    {
        if (module == IntPtr.Zero) return;
        if (!isProcessDetach)
            throw new PlatformNotSupportedException("The current PE32 backend cannot suppress DLL_PROCESS_DETACH.");

        if (Modules.TryRemove(module, out MemoryModule? loaded))
            MemoryModuleLoader.MemoryFreeLibrary(loaded);
    }

    /// <summary>Number of currently registered mapped images.</summary>
    public static int LoadedModuleCount => Modules.Count;

    private static nint Register(MemoryModule module)
    {
        for (int attempt = 0; attempt < 8; attempt++)
        {
            long next = Interlocked.Increment(ref _nextHandle);
            nint token = unchecked((nint)next);
            if (token == 0) continue;
            if (Modules.TryAdd(token, module)) return token;
        }
        return 0;
    }

    private static void SetLastError(int error) => LastError.Value = error;

    private static Encoding CreateSystemAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : 1252;
        return Encoding.GetEncoding(codePage);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}
