using System.Xml.Linq;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var projectPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "Client-HGE.SDK.Port.csproj"));
var sdkSource = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "SDK.pas"));
var project = XDocument.Load(projectPath);
var property = project.Root?.Element("PropertyGroup")?.Element("EnableDefaultCompileItems")?.Value;
Check(string.Equals(property, "false", StringComparison.OrdinalIgnoreCase), "SDK project must use explicit compile items");
var includes = project.Descendants("Compile")
    .Select(e => (string?)e.Attribute("Include"))
    .Where(v => v is not null)
    .Select(v => v!.Replace('\\', '/'))
    .ToHashSet(StringComparer.OrdinalIgnoreCase);
var required = new[]
{
    "staged/Client-HGE/RecoveredSlices/ClientSdkGlobalState.cs",
    "staged/Client-HGE/RecoveredSlices/ClientSdkViewState.cs",
    "staged/Client-HGE/RecoveredSlices/ClientSdkActionSpeed.cs",
    "staged/Client-HGE/RecoveredSlices/ClientSdkFog.cs",
    "staged/Client-HGE/RecoveredSlices/ClientSdkHashHelpers.cs",
    "staged/Client-HGE/RecoveredSlices/ClientSdkReadBuildTime.cs",
    "staged/Client-HGE/RecoveredSlices/ClientSdkPathHelpers.cs",
    "staged/Client-HGE/RecoveredSlices/ClientSdkStringList.cs",
    "staged/Client-HGE/RecoveredSlices/ClientSdkSortStringList.cs",
    "staged/Client-HGE/ClientSdkUiLoader.cs"
};
foreach (var item in required) Check(includes.Contains(item), "Missing SDK compile item: " + item);
Check(File.Exists(sdkSource), "SDK.pas source anchor is missing");
var pas = File.ReadAllText(sdkSource);
foreach (var anchor in new[] { "function ReadBuildTime", "function TryLoadUIFile", "procedure FogCopy", "function FastCharPos", "function HashPJW", "procedure SetGlobalVersion" })
    Check(pas.Contains(anchor, StringComparison.Ordinal), "Missing SDK.pas anchor: " + anchor);
Console.WriteLine("Client-HGE SDK composition checks passed.");
