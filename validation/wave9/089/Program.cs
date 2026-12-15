using System.Diagnostics;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string root = FindWorkspaceRoot();
string vendorPath = Path.Combine(root, "GameOfGeeM2", "Client-HGE", "IECache.pas");
string portPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "staged", "Client-HGE", "IECache.cs");
string clientDprPath = Path.Combine(root, "GameOfGeeM2", "Client-HGE", "Client.dpr");
string clientMainPath = Path.Combine(root, "GameOfGeeM2", "Client-HGE", "ClMain.pas");
string clientProjectPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "ClientControls.Port.csproj");
string isolatedProjectPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "iecheck", "IECacheCheck.csproj");
string behaviorProjectPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "validation", "client_slices", "wave6_107", "CacheFilterOptionPolicy.Check.csproj");

string vendor = File.ReadAllText(vendorPath);
string port = File.ReadAllText(portPath);
string clientDpr = File.ReadAllText(clientDprPath);
string clientMain = File.ReadAllText(clientMainPath);
string clientProject = File.ReadAllText(clientProjectPath);
string isolatedProject = File.ReadAllText(isolatedProjectPath);
string behaviorProject = File.ReadAllText(behaviorProjectPath);

Check(vendor.Contains("Per Linds", StringComparison.Ordinal) &&
      vendor.Contains("Christian Lovis", StringComparison.Ordinal) &&
      vendor.Contains("IE CACHE Component v 1.02", StringComparison.Ordinal) &&
      vendor.Contains("First release : January 26, 2000", StringComparison.Ordinal) &&
      vendor.Contains("Last release : January 14, 2001", StringComparison.Ordinal),
    "original Pascal header identifies the external component, contributors, and release period");
Check(vendor.Contains("TIECache = class(TComponent)", StringComparison.Ordinal) &&
      vendor.Contains("RegisterComponents('Internet', [TIECache])", StringComparison.Ordinal),
    "Pascal source is a separately registered Internet component");
Check(clientDpr.Contains("IECache in 'IECache.pas'", StringComparison.Ordinal) &&
      clientMain.Contains("IECache,", StringComparison.Ordinal),
    "Delphi client includes the component unit");
Check(port.Contains("external IE CACHE Component v1.02", StringComparison.Ordinal) &&
      port.Contains("documented in the Delphi source header", StringComparison.Ordinal),
    "existing C# wrapper records third-party provenance");
Check(!clientProject.Contains("IECache.cs", StringComparison.Ordinal) &&
      isolatedProject.Contains("staged\\Client-HGE\\IECache.cs", StringComparison.Ordinal) &&
      behaviorProject.Contains("staged/Client-HGE/IECache.cs", StringComparison.Ordinal),
    "C# wrapper remains outside the production client subset and is covered by isolated projects");

await Run("dotnet", ["build", isolatedProjectPath, "--configuration", "Release", "-warnaserror"]);
await Run("dotnet", ["run", "--project", behaviorProjectPath, "--configuration", "Release"]);

Console.WriteLine("Wave9/089 confirms IECache provenance and standalone C# port scope; strict build and cache-filter checks passed.");

static async Task Run(string executable, IReadOnlyList<string> arguments)
{
    var start = new ProcessStartInfo(executable)
    {
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true
    };
    foreach (string argument in arguments) start.ArgumentList.Add(argument);

    using Process process = Process.Start(start) ?? throw new InvalidOperationException($"Could not start {executable}.");
    Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
    Task<string> stderrTask = process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();
    string stdout = await stdoutTask;
    string stderr = await stderrTask;
    if (process.ExitCode != 0)
        throw new InvalidOperationException($"{executable} {string.Join(' ', arguments)} failed (exit {process.ExitCode}): {stdout}{stderr}");
}

static string FindWorkspaceRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        string marker = Path.Combine(directory.FullName, "GameOfGeeM2", "Client-HGE", "IECache.pas");
        if (File.Exists(marker)) return directory.FullName;
    }

    throw new DirectoryNotFoundException("Could not locate the workspace containing the original IECache unit.");
}
