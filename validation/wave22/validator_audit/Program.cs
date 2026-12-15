using System.Xml.Linq;

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", ".."));
var validation = Path.Combine(root, "validation");
var failures = new List<string>();
foreach (var file in Directory.EnumerateFiles(validation, "*.csproj", SearchOption.AllDirectories))
{
    var p = file.Replace('\\', '/');
    if (p.Contains("/bin/") || p.Contains("/obj/") || p.Contains("ClientBass", StringComparison.OrdinalIgnoreCase) || p.Contains("memorymodule", StringComparison.OrdinalIgnoreCase) || p.Contains("Bass", StringComparison.OrdinalIgnoreCase)) continue;
    try
    {
        var doc = XDocument.Load(file);
        var includes = doc.Descendants().Where(e => e.Name.LocalName == "Compile").Select(e => (string?)e.Attribute("Include") ?? "").ToArray();
        var wildcard = includes.Any(i => i.Contains("**") || i.Contains("*.cs", StringComparison.OrdinalIgnoreCase));
        var duplicates = includes.GroupBy(i => i, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1);
        if (wildcard || duplicates) failures.Add($"{Path.GetRelativePath(validation, file)} ({(wildcard ? "wildcard" : "duplicate")})");
    }
    catch (Exception ex) { failures.Add($"{Path.GetRelativePath(validation, file)} ({ex.GetType().Name})"); }
}
if (failures.Count > 0)
{
    Console.Error.WriteLine("Validation projects with wildcard or duplicate explicit Compile items:");
    foreach (var f in failures) Console.Error.WriteLine(f);
    return 1;
}
Console.WriteLine("Wave22 validator audit passed: no non-BASS validation project uses wildcard or duplicate Compile items.");
return 0;
