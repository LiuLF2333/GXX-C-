using System.Text.Json;
using GameOfGeeM2.CSharp.Common;

internal static class Program
{
    private const string CrLf = "\r\n";

    private static void Main()
    {
        Equal("20180719", MsSqlCreateTableSql.MSSQL_DBVERSION, "main DB version");
        Equal("20180615", MsSqlCreateTableSql.MSSQL_M2DBVERSION, "M2 DB version");

        Dictionary<string, string> expected = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "expected.json")))!;
        var actual = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [nameof(MsSqlCreateTableSql.MSSQL_DBVERSION)] = MsSqlCreateTableSql.MSSQL_DBVERSION,
            [nameof(MsSqlCreateTableSql.MSSQL_M2DBVERSION)] = MsSqlCreateTableSql.MSSQL_M2DBVERSION,
            [nameof(MsSqlCreateTableSql.MSSQL_CEATE_DB_CONSTANT)] = MsSqlCreateTableSql.MSSQL_CEATE_DB_CONSTANT,
            [nameof(MsSqlCreateTableSql.MSSQL_CREATE_ACCOUNT_TABLES)] = MsSqlCreateTableSql.MSSQL_CREATE_ACCOUNT_TABLES,
            [nameof(MsSqlCreateTableSql.MSSQL_CREATE_ROLEDATA_TABLES)] = MsSqlCreateTableSql.MSSQL_CREATE_ROLEDATA_TABLES,
            [nameof(MsSqlCreateTableSql.MSSQL_CREATE_M2DATA_TABLES)] = MsSqlCreateTableSql.MSSQL_CREATE_M2DATA_TABLES
        };
        Equal(expected.Count, actual.Count, "number of source constants");
        foreach ((string name, string source) in expected)
        {
            Assert(actual.TryGetValue(name, out string? port), $"C# has {name}");
            Equal(source, port, $"exact Pascal/C# value for {name}");
        }

        string constantTable =
            "if object_id('db_constant', 'u') is null " + CrLf +
            "CREATE TABLE db_constant(" + CrLf +
            "  ConstName varchar(30) NOT NULL," + CrLf +
            "  ConstValue INT," + CrLf +
            "  PRIMARY KEY (ConstName) " + CrLf +
            ");";
        Equal(constantTable, MsSqlCreateTableSql.MSSQL_CEATE_DB_CONSTANT, "db constant exact text");
        Equal(0, CountBareLf(MsSqlCreateTableSql.MSSQL_CREATE_ACCOUNT_TABLES), "account bare LF count");
        Equal(0, CountBareLf(MsSqlCreateTableSql.MSSQL_CREATE_ROLEDATA_TABLES), "role bare LF count");
        Equal(0, CountBareLf(MsSqlCreateTableSql.MSSQL_CREATE_M2DATA_TABLES), "M2 bare LF count");

        Assert(MsSqlCreateTableSql.MSSQL_CREATE_ACCOUNT_TABLES.Contains("CREATE TABLE Account  (" + CrLf, StringComparison.Ordinal), "Account schema text");
        Assert(MsSqlCreateTableSql.MSSQL_CREATE_ROLEDATA_TABLES.Contains("CREATE TABLE HeroAbilNG (" + CrLf, StringComparison.Ordinal), "Hero schema text");
        Assert(MsSqlCreateTableSql.MSSQL_CREATE_M2DATA_TABLES.Contains("StorageEx", StringComparison.Ordinal), "M2 schema text");
        Assert(MsSqlCreateTableSql.MSSQL_CREATE_ACCOUNT_TABLES.EndsWith("END", StringComparison.Ordinal), "account script has no trailing newline");

        foreach (string sql in new[]
        {
            MsSqlCreateTableSql.MSSQL_CEATE_DB_CONSTANT,
            MsSqlCreateTableSql.MSSQL_CREATE_ACCOUNT_TABLES,
            MsSqlCreateTableSql.MSSQL_CREATE_ROLEDATA_TABLES,
            MsSqlCreateTableSql.MSSQL_CREATE_M2DATA_TABLES
        })
        {
            Equal(0, CountBareLf(sql), "every line feed has preceding CR");
            Assert(Count(sql, CrLf) > 0, "schema contains Delphi Windows line breaks");
        }

        Console.WriteLine("wave2_020: all six SQL/version constants match Pascal exactly, including CRLFs.");
    }

    private static int CountBareLf(string text)
    {
        int result = 0;
        for (int i = 0; i < text.Length; i++)
            if (text[i] == '\n' && (i == 0 || text[i - 1] != '\r')) result++;
        return result;
    }

    private static int Count(string text, string value)
    {
        int count = 0;
        int start = 0;
        while ((start = text.IndexOf(value, start, StringComparison.Ordinal)) >= 0)
        {
            count++;
            start += value.Length;
        }
        return count;
    }

    private static void Equal<T>(T expected, T actual, string name)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
    }

    private static void Assert(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
    }
}
