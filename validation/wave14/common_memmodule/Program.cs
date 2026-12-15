using System.Reflection;
using GameOfGeeM2.CSharp.Common;

string root = FindWorkspaceRoot();
string pascal = File.ReadAllText(Path.Combine(root, "GameOfGeeM2", "Common", "MemoryModule.pas"));
string facade = File.ReadAllText(Path.Combine(root, "GameOfGeeM2", "CSharpPort", "staged", "Common", "MemoryModule.cs"));
string loader = File.ReadAllText(Path.Combine(root, "GameOfGeeM2", "CSharpPort", "staged", "Client-HGE", "Bass", "DLLLoader.cs"));

Check(pascal.Contains("ExecuteTLS(Module);", StringComparison.Ordinal) &&
      pascal.IndexOf("ExecuteTLS(Module);", StringComparison.Ordinal) <
      pascal.IndexOf("if IsProcessAttach and", StringComparison.Ordinal),
    "Delphi runs TLS callbacks before the optional process attach entry point");
Check(pascal.Contains("Module.IsInitialized and IsProcessDetach", StringComparison.Ordinal),
    "Delphi detach notification is controlled by IsProcessDetach");
Check(facade.Contains("loader.Load(stream, invokeEntryPoint: isProcessAttach)", StringComparison.Ordinal) &&
      facade.Contains("module.Dispose(invokeDetach: isProcessDetach)", StringComparison.Ordinal),
    "facade forwards attach and detach choices to the PE backend");
Check(loader.Contains("ExecuteTlsCallbacks(headers);", StringComparison.Ordinal) &&
      loader.IndexOf("ExecuteTlsCallbacks(headers);", StringComparison.Ordinal) <
      loader.IndexOf("AttachEntryPoint(headers, invokeEntryPoint);", StringComparison.Ordinal),
    "PE32 TLS callbacks run before the optional entry point");
Check(loader.Contains("Unload(invokeDetach: false);", StringComparison.Ordinal),
    "failed loads release resources without issuing process detach");

int runCode = -1;
Check(MemoryModuleLoader.MemoryLoadLibary(new byte[10], ref runCode) is null && runCode == 0,
    "short input fails at the initial validation stage");
Check(MemoryModuleLoader.MemoryLoadLibary(new byte[64], ref runCode) is null && runCode == 1,
    "invalid DOS signature fails at stage one");
MemoryModuleLoader.MemoryFreeLibrary(null, isProcessDetach: false);

var constructor = typeof(MemoryModule).GetConstructor(
    BindingFlags.Instance | BindingFlags.NonPublic,
    binder: null,
    [typeof(GameOfGeeM2.CSharp.ClientHge.Bass.DllLoader), typeof(Dictionary<int, string>)],
    modifiers: null) ?? throw new MissingMethodException("MemoryModule test constructor was not found.");
var unloaded = (MemoryModule)constructor.Invoke([
    new GameOfGeeM2.CSharp.ClientHge.Bass.DllLoader(), new Dictionary<int, string>()]);
MemoryModuleLoader.MemoryFreeLibrary(unloaded, isProcessDetach: false);
Check(!unloaded.IsLoaded, "detach suppression disposes a module wrapper without invoking native code");

if (OperatingSystem.IsWindows() && !Environment.Is64BitProcess)
{
    // This synthetic image has no entry point, imports, TLS callbacks, or native
    // code. It verifies x86 mapping and the no-attach facade option safely.
    MemoryModule? module = MemoryModuleLoader.MemoryLoadLibary(MinimalPe32(), ref runCode, isProcessAttach: false);
    Check(module is not null && runCode == 19, "x86 maps a minimal image when process attach is suppressed");
    MemoryModuleLoader.MemoryFreeLibrary(module, isProcessDetach: false);
    Check(module is not null && !module!.IsLoaded, "detach suppression still releases the mapped image");
}
else
{
    int expectedStage = Environment.Is64BitProcess ? 4 : 7;
    Check(MemoryModuleLoader.MemoryLoadLibary(MinimalPe32(), ref runCode, isProcessAttach: false) is null && runCode == expectedStage,
        $"the facade retains the documented x86-only backend boundary (64-bit={Environment.Is64BitProcess}, stage={runCode})");
}

Console.WriteLine("Wave14 Common MemoryModule checks passed.");

static byte[] MinimalPe32()
{
    var b = new byte[0x200];
    static void W16(byte[] x, int o, ushort v) { x[o] = (byte)v; x[o + 1] = (byte)(v >> 8); }
    static void W32(byte[] x, int o, uint v) { W16(x, o, (ushort)v); W16(x, o + 2, (ushort)(v >> 16)); }
    W16(b, 0, 0x5A4D); W32(b, 0x3C, 0x40);
    W32(b, 0x40, 0x00004550); W16(b, 0x44, 0x014C); W16(b, 0x46, 1); W16(b, 0x54, 224);
    const int opt = 0x58;
    W16(b, opt, 0x10B); W32(b, opt + 32, 0x1000); W32(b, opt + 56, 0x2000); W32(b, opt + 60, 0x200); W32(b, opt + 92, 16);
    int section = opt + 224;
    W32(b, section + 8, 0x1000); W32(b, section + 12, 0x1000);
    return b;
}

static string FindWorkspaceRoot()
{
    DirectoryInfo? directory = new(AppContext.BaseDirectory);
    while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "GameOfGeeM2", "Common", "MemoryModule.pas")))
        directory = directory.Parent;
    if (directory is not null) return directory.FullName;

    directory = new DirectoryInfo(Environment.CurrentDirectory);
    while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "GameOfGeeM2", "Common", "MemoryModule.pas")))
        directory = directory.Parent;
    return directory?.FullName ?? throw new DirectoryNotFoundException("Could not locate Common/MemoryModule.pas.");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
