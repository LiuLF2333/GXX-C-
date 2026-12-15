using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.Common;

string root = FindGameRoot();
Dictionary<string, string> source = ParsePascalConstants(
    File.ReadAllText(Path.Combine(root, "Common", "MsSqlCreateTableSql.pas")));
FieldInfo[] fields = typeof(MsSqlCreateTableSql).GetFields(BindingFlags.Public | BindingFlags.Static);
Check(fields.Length == source.Count, $"C# exposes {source.Count} SQL/version constants (found {fields.Length})");

foreach (FieldInfo field in fields)
{
    Check(source.TryGetValue(field.Name, out string? expected), $"Pascal source contains {field.Name}");
    string? actual = field.GetValue(null) as string;
    Check(actual is not null, $"C# {field.Name} is a string");
    Equal(expected!, actual!, field.Name);
}

string[] scripts =
[
    MsSqlCreateTableSql.MSSQL_CEATE_DB_CONSTANT,
    MsSqlCreateTableSql.MSSQL_CREATE_ACCOUNT_TABLES,
    MsSqlCreateTableSql.MSSQL_CREATE_ROLEDATA_TABLES,
    MsSqlCreateTableSql.MSSQL_CREATE_M2DATA_TABLES
];
foreach (string script in scripts)
{
    Check(CountBareLf(script) == 0, "SQL line breaks preserve Delphi CRLFs");
    Check(script.Contains("\r\n", StringComparison.Ordinal), "SQL contains Delphi line breaks");
}

int identityColumns = Count(MsSqlCreateTableSql.MSSQL_CREATE_ROLEDATA_TABLES +
    MsSqlCreateTableSql.MSSQL_CREATE_M2DATA_TABLES, "IDENTITY(");
int defaultClauses = Count(string.Join("\r\n", scripts), " DEFAULT ");
int primaryKeys = Count(string.Join("\r\n", scripts), "PRIMARY KEY (");
int indexStatements = Count(string.Join("\r\n", scripts), "CREATE INDEX ") +
    Count(string.Join("\r\n", scripts), "CREATE UNIQUE INDEX ");
Console.WriteLine($"Wave14 SQL schema strict checks passed: {source.Count} constants; " +
    $"{identityColumns} identity clauses, {defaultClauses} defaults, " +
    $"{primaryKeys} primary keys, {indexStatements} index statements, exact source order/text.");

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "Common", "MsSqlCreateTableSql.pas")) &&
            File.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged", "Common", "MsSqlCreateTableSql.cs")))
            return directory.FullName;

    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

static Dictionary<string, string> ParsePascalConstants(string text)
{
    MatchCollection declarations = Regex.Matches(text, @"(?im)^\s*(MSSQL_[A-Z0-9_]+)\s*=");
    Dictionary<string, string> evaluated = new(StringComparer.Ordinal);
    foreach (Match declaration in declarations)
    {
        int offset = declaration.Index + declaration.Length;
        StringBuilder value = new();
        while (offset < text.Length)
        {
            SkipTrivia(text, ref offset);
            if (offset >= text.Length)
                throw new InvalidDataException($"Missing semicolon in {declaration.Groups[1].Value}");

            char current = text[offset];
            if (current == ';')
            {
                offset++;
                break;
            }
            if (current == '+')
            {
                offset++;
                continue;
            }
            if (current == '\'')
            {
                value.Append(ReadPascalString(text, ref offset));
                continue;
            }

            Match identifier = Regex.Match(text[offset..], @"\A[A-Za-z_][A-Za-z0-9_]*");
            if (!identifier.Success)
                throw new InvalidDataException($"Unexpected Pascal token at offset {offset} in {declaration.Groups[1].Value}");

            string token = identifier.Value;
            offset += token.Length;
            if (token.Equals("sLineBreak", StringComparison.OrdinalIgnoreCase))
                value.Append("\r\n");
            else if (evaluated.TryGetValue(token, out string? referenced))
                value.Append(referenced);
            else
                throw new InvalidDataException($"Unknown Pascal constant {token} in {declaration.Groups[1].Value}");
        }

        string name = declaration.Groups[1].Value;
        Check(evaluated.TryAdd(name, value.ToString()), $"Pascal source assigns {name} once");
    }

    Check(evaluated.Count > 0, "Pascal source contains SQL constants");
    return evaluated;
}

static void SkipTrivia(string text, ref int offset)
{
    while (offset < text.Length)
    {
        if (char.IsWhiteSpace(text[offset]))
        {
            offset++;
            continue;
        }
        if (text[offset] == '/' && offset + 1 < text.Length && text[offset + 1] == '/')
        {
            int end = text.IndexOf('\n', offset);
            offset = end < 0 ? text.Length : end + 1;
            continue;
        }
        return;
    }
}

static string ReadPascalString(string text, ref int offset)
{
    StringBuilder value = new();
    offset++;
    while (offset < text.Length)
    {
        char current = text[offset++];
        if (current == '\'')
        {
            if (offset < text.Length && text[offset] == '\'')
            {
                value.Append('\'');
                offset++;
            }
            else
            {
                return value.ToString();
            }
        }
        else
        {
            value.Append(current);
        }
    }

    throw new InvalidDataException("Unterminated Pascal string literal.");
}

static int CountBareLf(string text)
{
    int count = 0;
    for (int i = 0; i < text.Length; i++)
        if (text[i] == '\n' && (i == 0 || text[i - 1] != '\r')) count++;
    return count;
}

static int Count(string text, string value)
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

static void Equal(string expected, string actual, string name)
{
    if (!StringComparer.Ordinal.Equals(expected, actual))
    {
        int mismatch = 0;
        int limit = Math.Min(expected.Length, actual.Length);
        while (mismatch < limit && expected[mismatch] == actual[mismatch]) mismatch++;
        throw new InvalidOperationException(
            $"FAILED: {name} differs from Pascal at character {mismatch} (source length {expected.Length}, C# length {actual.Length}).");
    }
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}
