using System.Diagnostics;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string root = FindWorkspaceRoot();
string sourcePath = Path.Combine(root, "GameOfGeeM2", "RunGate-NewIOCP2", "WinHttp.pas");
string portPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "staged", "RunGate-NewIOCP2", "WinHttp.cs");
string productionProjectPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "RunGateProcessBlacklist.Port.csproj");
string validatorPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "validation", "winhttp", "WinHttpCheck.csproj");

string source = File.ReadAllText(sourcePath);
string port = File.ReadAllText(portPath);
string productionProject = File.ReadAllText(productionProjectPath);
string validator = File.ReadAllText(validatorPath);

Check(source.Contains("unit WinHttp;", StringComparison.Ordinal) &&
      source.Contains("<huan_2004@163.com>", StringComparison.Ordinal) &&
      source.Contains("v1.0 <2010-01-15>", StringComparison.Ordinal) &&
      source.Contains("v1.7 <2014-7-28>", StringComparison.Ordinal),
    "original WinHttp unit carries author and release-history provenance");
Check(port.Contains("C# port of GameOfGeeM2/RunGate-NewIOCP2/WinHttp.pas", StringComparison.Ordinal),
    "staged C# source identifies the Delphi unit it maps");
Check(productionProject.Contains("staged\\RunGate-NewIOCP2\\WinHttp.cs", StringComparison.Ordinal) &&
      !productionProject.Contains("RunGate-NewIOCP2\\WinHttp.pas", StringComparison.Ordinal),
    "production project includes the staged C# port and excludes the Delphi vendor source");
Check(validator.Contains("../../staged/RunGate-NewIOCP2/WinHttp.cs", StringComparison.Ordinal) &&
      !validator.Contains("WinHttp.pas", StringComparison.Ordinal) &&
      validator.Contains("<EnableDefaultCompileItems>false</EnableDefaultCompileItems>", StringComparison.Ordinal),
    "existing WinHttp validator compiles only the staged C# mapping");

var start = new ProcessStartInfo("dotnet")
{
    UseShellExecute = false,
    RedirectStandardOutput = true,
    RedirectStandardError = true
};
start.ArgumentList.Add("build");
start.ArgumentList.Add(validatorPath);
start.ArgumentList.Add("-warnaserror");
start.ArgumentList.Add("--nologo");
start.ArgumentList.Add("-v:quiet");

using Process process = Process.Start(start) ?? throw new InvalidOperationException("Could not start the existing WinHttp compatibility build.");
Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
Task<string> stderrTask = process.StandardError.ReadToEndAsync();
await process.WaitForExitAsync();
string stdout = await stdoutTask;
string stderr = await stderrTask;
Check(process.ExitCode == 0,
    $"existing WinHttp C# compile check passes with warnings treated as errors (exit {process.ExitCode}): {stdout}{stderr}");

Console.WriteLine("Wave9/088 confirms WinHttp provenance and C# source exclusion/mapping; strict compile passed.");

static string FindWorkspaceRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        string marker = Path.Combine(directory.FullName, "GameOfGeeM2", "RunGate-NewIOCP2", "WinHttp.pas");
        if (File.Exists(marker)) return directory.FullName;
    }

    throw new DirectoryNotFoundException("Could not locate the workspace containing the original WinHttp unit.");
}
