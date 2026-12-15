using System.Reflection;
using System.Runtime.InteropServices;
using System.Xml.Linq;

var foundation = typeof(GameOfGeeM2.CSharp.Common.SqliteCreateTableSql).Assembly;
string[] requiredTypes =
[
    "GameOfGeeM2.CSharp.Common.HardInfo",
    "GameOfGeeM2.CSharp.Common.TTerrainTypes",
    "GameOfGeeM2.CSharp.Common.TTerrainParam",
    "GameOfGeeM2.CSharp.Common.TPath",
    "GameOfGeeM2.CSharp.Common.TPathMapArray",
    "GameOfGeeM2.CSharp.Common.TMapData",
    "GameOfGeeM2.CSharp.Common.TGetCostFunc",
    "GameOfGeeM2.CSharp.Common.ShellDropConstants",
    "GameOfGeeM2.CSharp.Common.TDragFromShell",
    "GameOfGeeM2.CSharp.Common.MySqlCreateTableSql",
    "GameOfGeeM2.CSharp.Common.SqliteCreateTableSql",
    "GameOfGeeM2.CSharp.Common.UnitHash",
    "GameOfGeeM2.CSharp.M2Engine.TUserItem",
    "GameOfGeeM2.CSharp.M2Engine.TStdItem",
    "GameOfGeeM2.CSharp.M2Engine.M2DataConstants"
];

foreach (var fullName in requiredTypes)
{
    if (foundation.GetType(fullName, throwOnError: false) is null)
        throw new InvalidOperationException($"Foundation is missing {fullName}");
}

var allTypes = foundation.GetTypes();
var duplicateNames = allTypes
    .Where(type => type.FullName is not null)
    .GroupBy(type => type.FullName, StringComparer.Ordinal)
    .Where(group => group.Count() > 1)
    .Select(group => group.Key)
    .ToArray();
if (duplicateNames.Length != 0)
    throw new InvalidOperationException("Duplicate Foundation types: " + string.Join(", ", duplicateNames));

if (Enum.GetUnderlyingType(foundation.GetType("GameOfGeeM2.CSharp.Common.TTerrainTypes")!) != typeof(byte))
    throw new InvalidOperationException("UnitPath terrain enum no longer has Delphi's byte width.");
if (Marshal.SizeOf(foundation.GetType("GameOfGeeM2.CSharp.Common.TTerrainParam")!) != 24)
    throw new InvalidOperationException("UnitPath terrain record layout changed.");

string projectPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../Foundation.csproj"));
var project = XDocument.Load(projectPath);
string[] compileItems = project.Descendants().Where(node => node.Name.LocalName == "Compile")
    .Select(node => (string?)node.Attribute("Include"))
    .Where(path => path is not null)
    .Select(path => path!.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar))
    .ToArray();
var duplicates = compileItems.GroupBy(path => path, StringComparer.OrdinalIgnoreCase)
    .Where(group => group.Count() > 1).Select(group => group.Key).ToArray();
if (duplicates.Length != 0)
    throw new InvalidOperationException("Duplicate Compile items: " + string.Join(", ", duplicates));
var missingPaths = compileItems.Where(path => !File.Exists(Path.Combine(Path.GetDirectoryName(projectPath)!, path))).ToArray();
if (missingPaths.Length != 0)
    throw new InvalidOperationException("Missing Compile paths: " + string.Join(", ", missingPaths));

Console.WriteLine($"Foundation contains {requiredTypes.Length} required common/runtime types; {compileItems.Length} Compile items exist with no duplicates; UnitPath enum and record layouts match.");
