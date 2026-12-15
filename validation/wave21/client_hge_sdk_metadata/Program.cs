using System.Xml.Linq;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var cursor = new DirectoryInfo(AppContext.BaseDirectory);
string? sourceProject = null;
while (cursor is not null) { var candidate = Path.Combine(cursor.FullName, "Client-HGE.SDK.Port.csproj"); if (File.Exists(candidate)) { sourceProject = candidate; break; } cursor = cursor.Parent; }
Check(sourceProject is not null, "Client-HGE SDK project missing");
var project = XDocument.Load(sourceProject!);
var properties = project.Root?.Elements("PropertyGroup").SelectMany(g => g.Elements())
    .ToDictionary(e => e.Name.LocalName, e => e.Value, StringComparer.OrdinalIgnoreCase)
    ?? throw new InvalidOperationException("SDK project properties missing");
Check(properties.TryGetValue("TargetFramework", out var tfm) && tfm == "net10.0-windows", "SDK target framework must be net10.0-windows");
Check(properties.TryGetValue("EnableWindowsTargeting", out var windows) && windows.Equals("true", StringComparison.OrdinalIgnoreCase), "Windows targeting must be enabled");
Check(properties.TryGetValue("EnableDefaultCompileItems", out var defaults) && defaults.Equals("false", StringComparison.OrdinalIgnoreCase), "SDK project must disable implicit compile items");
Check(properties.TryGetValue("AssemblyName", out var assembly) && assembly == "GameOfGeeM2.CSharpPort.ClientHgeSdk", "SDK assembly name changed");
var compile = project.Descendants("Compile").Select(e => (string?)e.Attribute("Include")).Where(v => v is not null).ToArray();
Check(compile.Length == compile.Distinct(StringComparer.OrdinalIgnoreCase).Count(), "SDK project contains duplicate compile items");
Check(compile.All(v => !v!.Contains("Bass", StringComparison.OrdinalIgnoreCase)), "BASS source must remain excluded from SDK project");
Check(compile.All(v => !v!.Contains("bin", StringComparison.OrdinalIgnoreCase) && !v!.Contains("obj", StringComparison.OrdinalIgnoreCase)), "generated files must remain excluded");
Console.WriteLine("Client-HGE SDK metadata checks passed.");



