using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GameOfGeeM2.CSharp.Common;

string referencePath = Path.Combine(AppContext.BaseDirectory, "reference.json");
using JsonDocument reference = JsonDocument.Parse(File.ReadAllText(referencePath));
var expectedVersions = reference.RootElement.GetProperty("versions");
Check(MySqlCreateTableSql.MYSQL_DBVERSION == expectedVersions.GetProperty("MYSQL_DBVERSION").GetString(), "account schema version");
Check(MySqlCreateTableSql.MYSQL_M2DBVERSION == expectedVersions.GetProperty("MYSQL_M2DBVERSION").GetString(), "M2 schema version");

JsonElement expectedConstants = reference.RootElement.GetProperty("constants");
foreach (FieldInfo field in typeof(MySqlCreateTableSql).GetFields(BindingFlags.Public | BindingFlags.Static))
{
    if (!expectedConstants.TryGetProperty(field.Name, out JsonElement expected))
        throw new InvalidOperationException($"Missing reference for {field.Name}");
    string actual = (string)(field.GetRawConstantValue() ?? throw new InvalidOperationException($"Null constant: {field.Name}"));
    byte[] bytes = Encoding.UTF8.GetBytes(actual);
    string hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    Check(bytes.Length == expected.GetProperty("length").GetInt32(), $"byte length: {field.Name}");
    Check(hash == expected.GetProperty("sha256").GetString(), $"SHA-256 exact SQL bytes: {field.Name}");
}
Check(typeof(MySqlCreateTableSql).GetFields(BindingFlags.Public | BindingFlags.Static).Length == expectedConstants.EnumerateObject().Count(), "all active constants checked");
Console.WriteLine("Wave2_019 exact SQL byte checks passed for all active constants and schema versions.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Check failed: " + message);
}
