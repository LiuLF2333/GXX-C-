using System.Text.RegularExpressions;

var root = FindRoot();
var pascal = File.ReadAllText(Path.Combine(root, "DBServer", "MySqlRoleDB.pas"));
var csharp = File.ReadAllText(Path.Combine(root, "CSharpPort", "staged", "DBServer", "MySqlRoleDB.cs"));
var roleDb = File.ReadAllText(Path.Combine(root, "CSharpPort", "staged", "DBServer", "RoleDB.cs"));

Require(pascal.Contains("where (a.Level >= ?) LIMIT ?;", StringComparison.Ordinal), "Delphi level query keeps threshold then limit placeholders");
Require(csharp.Contains("minimumLevel, limitCount", StringComparison.Ordinal), "C# level query binds threshold before limit");
Require(pascal.Contains("SELECT DISTINCT MobileNumber FROM  Human WHERE Length(MobileNumber) > 0;", StringComparison.OrdinalIgnoreCase), "Delphi all-mobile filter");
Require(pascal.Contains("IsMobileBind = 1", StringComparison.Ordinal), "Delphi bound-mobile filter");
Require(csharp.Contains("DISTINCT MobileNumber", StringComparison.OrdinalIgnoreCase) && csharp.Contains("Length(MobileNumber) > 0", StringComparison.Ordinal), "C# mobile projection preserves distinct/non-empty filter");
Require(csharp.Contains("IsMobileBind = 1", StringComparison.Ordinal), "C# bound-mobile projection preserves binding filter");
Require(csharp.Contains("column is not (\"a.Account\" or \"a.HumanName\")", StringComparison.Ordinal), "C# account/name search uses whitelisted columns");
Require(csharp.Contains("a.HumanID = b.HumanID", StringComparison.Ordinal), "C# hero search retains Human/Hero join");
Require(Regex.IsMatch(roleDb, @"public int SearchByLevel\([^)]*\)\s*=>\s*Guard\(0", RegexOptions.CultureInvariant), "RoleDB search wrapper catches backend failures");
Require(Regex.IsMatch(roleDb, @"public int GetMobileNumbers\([^)]*\)\s*=>\s*Guard\(0", RegexOptions.CultureInvariant), "RoleDB mobile wrapper catches backend failures");
Console.WriteLine("RoleDB/MySqlRoleDB query parity checks passed.");

static string FindRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null)
    {
        var candidate = Path.Combine(directory.FullName, "GameOfGeeM2", "DBServer", "MySqlRoleDB.pas");
        if (File.Exists(candidate)) return Path.Combine(directory.FullName, "GameOfGeeM2");
        directory = directory.Parent;
    }
    throw new DirectoryNotFoundException("GameOfGeeM2 source root not found.");
}

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
