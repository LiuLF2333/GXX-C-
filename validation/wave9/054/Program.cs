using System.Diagnostics;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string root = FindWorkspaceRoot();
string vendorPath = Path.Combine(root, "GameOfGeeM2", "Client-HGE", "DxComponent", "AsphyreTimer.pas");
string portPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "staged", "Client-HGE", "DxComponent", "AsphyreTimer.cs");
string clientProjectPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "ClientControls.Port.csproj");
string legacyProjectPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "validation", "wave2_041", "Wave2_041.Check.csproj");
string legacyProgramPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "validation", "wave2_041", "Program.cs");

string vendor = File.ReadAllText(vendorPath);
string port = File.ReadAllText(portPath);
string clientProject = File.ReadAllText(clientProjectPath);
string legacyProject = File.ReadAllText(legacyProjectPath);
string legacyProgram = File.ReadAllText(legacyProgramPath);
Check(vendor.Contains("AsphyreTimer.pas", StringComparison.Ordinal) &&
      vendor.Contains("Mozilla Public License", StringComparison.Ordinal) &&
      vendor.Contains("Version 1.1", StringComparison.Ordinal),
    "original AsphyreTimer unit carries its MPL 1.1 notice");
Check(port.Contains("C# port of Client-HGE/DxComponent/AsphyreTimer.pas", StringComparison.Ordinal),
    "staged counterpart identifies the original AsphyreTimer unit");
Check(clientProject.Contains("staged\\Client-HGE\\DxComponent\\AsphyreTimer.cs", StringComparison.Ordinal),
    "client production project includes the staged C# counterpart");
Check(legacyProject.Contains("staged/Client-HGE/DxComponent/AsphyreTimer.cs", StringComparison.Ordinal) &&
      !legacyProject.Contains("AsphyreTimer.pas", StringComparison.Ordinal) &&
      legacyProgram.Contains("AsphyreTimer compatibility checks passed.", StringComparison.Ordinal),
    "existing compatibility test compiles only the staged C# counterpart");

var start = new ProcessStartInfo("dotnet")
{
    UseShellExecute = false,
    RedirectStandardOutput = true,
    RedirectStandardError = true
};
start.ArgumentList.Add("run");
start.ArgumentList.Add("--project");
start.ArgumentList.Add(legacyProjectPath);
start.ArgumentList.Add("--configuration");
start.ArgumentList.Add("Release");

using Process process = Process.Start(start) ?? throw new InvalidOperationException("Could not start existing timer compatibility check.");
Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
Task<string> stderrTask = process.StandardError.ReadToEndAsync();
await process.WaitForExitAsync();
string stdout = await stdoutTask;
string stderr = await stderrTask;
Check(process.ExitCode == 0 && stdout.Contains("AsphyreTimer compatibility checks passed.", StringComparison.Ordinal),
    $"existing timer compatibility check passed (exit {process.ExitCode}): {stdout}{stderr}");

Console.WriteLine("Wave9/054 confirms third-party MPL scope and passes the existing AsphyreTimer C# compatibility checks.");

static string FindWorkspaceRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        string marker = Path.Combine(directory.FullName, "GameOfGeeM2", "Client-HGE", "DxComponent", "AsphyreTimer.pas");
        if (File.Exists(marker)) return directory.FullName;
    }

    throw new DirectoryNotFoundException("Could not locate the workspace containing the original AsphyreTimer unit.");
}
