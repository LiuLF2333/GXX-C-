using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string root = FindWorkspaceRoot();
string vendorPath = Path.Combine(root, "GameOfGeeM2", "M2Engine", "MemoryModuleEx.pas");
string portPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "staged", "M2Engine", "MemoryModuleEx.cs");
string productionProjectPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "MemoryModule.Port.csproj");
string existingCheckPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "validation", "memorymodule", "MemoryModule.Verify.csproj");

string vendor = NormalizeWhitespace(File.ReadAllText(vendorPath));
string port = NormalizeWhitespace(File.ReadAllText(portPath));
string productionProject = NormalizeWhitespace(File.ReadAllText(productionProjectPath));
Check(vendor.Contains("Mozilla Public License Version", StringComparison.Ordinal) &&
      vendor.Contains("2.0 (the \"License\")", StringComparison.Ordinal) &&
      vendor.Contains("The Original Code is MemoryModule.c", StringComparison.Ordinal) &&
      vendor.Contains("Copyright (c) 2015 by Fr0sT", StringComparison.Ordinal),
    "Delphi unit identifies its upstream MemoryModule origin and MPL 2.0 license");
Check(port.Contains("Managed compatibility facade for M2Engine/MemoryModuleEx.pas", StringComparison.Ordinal) &&
      port.Contains("only load trusted images", StringComparison.Ordinal) &&
      port.Contains("pointer-only overload because the Delphi API has no image length", StringComparison.Ordinal),
    "staged C# facade documents its source and bounded-buffer/security compatibility boundary");
Check(port.Contains("MemoryModuleLoader.MemoryLoadLibary(image", StringComparison.Ordinal) &&
      port.Contains("does not run TLS callbacks", StringComparison.Ordinal) &&
      port.Contains("unnamed ordinals", StringComparison.Ordinal),
    "C# facade delegates to the shared loader and explicitly records its source-compatibility limits");
Check(productionProject.Contains("staged\\M2Engine\\MemoryModuleEx.cs", StringComparison.Ordinal) &&
      productionProject.Contains("staged\\Common\\MemoryModule.cs", StringComparison.Ordinal) &&
      productionProject.Contains("staged\\Client-HGE\\Bass\\DLLLoader.cs", StringComparison.Ordinal) &&
      !productionProject.Contains("MemoryModuleEx.pas", StringComparison.Ordinal),
    "memory-module production project includes the C# facade without compiling the Delphi vendor source");
Check(File.Exists(existingCheckPath), "existing memory-module backend validator is present");

string memoryBackendPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "staged", "Client-HGE", "Bass", "DLLLoader.cs");
string memoryBackend = File.ReadAllText(memoryBackendPath);
Check(port.Contains("CreateSystemAnsiEncoding()", StringComparison.Ordinal) &&
      port.Contains("Encoding.GetEncoding(codePage)", StringComparison.Ordinal) &&
      memoryBackend.Contains("Marshal.PtrToStringAnsi((IntPtr)start", StringComparison.Ordinal),
    "ANSI symbol input and PE export names use the same system ANSI code page on Windows");
if (OperatingSystem.IsWindows())
{
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    Check(MemoryModuleEx.LegacyEncoding.CodePage == GetACP(),
        "legacy byte symbol names default to the Windows active code page");
}

Check(MemoryModuleEx.LoadedModuleCount == 0, "module registry starts empty");
Check(MemoryModuleEx.MemoryLoadLibrary((byte[]?)null) == IntPtr.Zero &&
      MemoryModuleEx.GetLastError() == 193,
    "null input is rejected with the bad-image error");
Check(MemoryModuleEx.MemoryLoadLibrary(ReadOnlyMemory<byte>.Empty) == IntPtr.Zero &&
      MemoryModuleEx.GetLastError() == 193,
    "empty bounded image is rejected with the bad-image error");
Check(MemoryModuleEx.MemoryLoadLibrary(new byte[10]) == IntPtr.Zero &&
      MemoryModuleEx.GetLastError() == 193 && MemoryModuleEx.LoadedModuleCount == 0,
    "short malformed image is rejected without registering or executing a module");
Check(MemoryModuleEx.MemoryGetProcAddress(new IntPtr(42), "entry") == IntPtr.Zero &&
      MemoryModuleEx.GetLastError() == 127,
    "unknown opaque handle cannot resolve an export");
MemoryModuleEx.MemoryFreeLibrary(IntPtr.Zero);
MemoryModuleEx.MemoryFreeLibrary(new IntPtr(42));
Check(MemoryModuleEx.LoadedModuleCount == 0, "freeing zero or unknown handles leaves the registry empty");

var start = new ProcessStartInfo("dotnet")
{
    UseShellExecute = false,
    RedirectStandardOutput = true,
    RedirectStandardError = true
};
start.ArgumentList.Add("run");
start.ArgumentList.Add("--project");
start.ArgumentList.Add(existingCheckPath);
start.ArgumentList.Add("--configuration");
start.ArgumentList.Add("Release");
using Process process = Process.Start(start) ?? throw new InvalidOperationException("Could not start existing memory-module validator.");
Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
Task<string> stderrTask = process.StandardError.ReadToEndAsync();
await process.WaitForExitAsync();
string stdout = await stdoutTask;
string stderr = await stderrTask;
Check(process.ExitCode == 0 && stdout.Contains("MemoryModule validation stages passed.", StringComparison.Ordinal),
    $"existing MemoryModule backend validation passed (exit {process.ExitCode}): {stdout}{stderr}");

Console.WriteLine("Wave9/094 confirms the third-party MPL scope, compiles the staged facade with warnings as errors, and passes facade/backend checks.");

[DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
static extern uint GetACP();

static string FindWorkspaceRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        string marker = Path.Combine(directory.FullName, "GameOfGeeM2", "M2Engine", "MemoryModuleEx.pas");
        if (File.Exists(marker)) return directory.FullName;
    }

    throw new DirectoryNotFoundException("Could not locate the workspace containing MemoryModuleEx.pas.");
}

static string NormalizeWhitespace(string value) =>
    System.Text.RegularExpressions.Regex.Replace(value, @"\s+", " ");
