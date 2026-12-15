using System.Reflection;
using GameOfGeeM2.CSharp.Common;

string root = FindGameRoot();
string pascalPath = Path.Combine(root, "Common", "SqliteCreateTableSql.pas");
Dictionary<string, string> pascalConstants = ParsePascalConstants(File.ReadAllText(pascalPath));
Dictionary<string, string> csharpConstants = typeof(SqliteCreateTableSql)
    .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
    .Where(field => field.IsLiteral && field.FieldType == typeof(string) && field.Name.StartsWith("SQLITE_", StringComparison.Ordinal))
    .ToDictionary(field => field.Name, field => (string)field.GetRawConstantValue()!, StringComparer.Ordinal);

string[] expectedNames =
[
    "SQLITE_DBVERSION",
    "SQLITE_SQL_CEATE_DB_CONSTANT",
    "SQLITE_SQL_CREATE_ACCOUNT_TABLES",
    "SQLITE_CREATE_ROLEDATA_TABLES_HUMAN",
    "SQLITE_CREATE_ROLEDATA_TABLES_HERO1",
    "SQLITE_CREATE_ROLEDATA_TABLES_HERO2",
    "SQLITE_CREATE_ROLEDATA_TABLES_HERO3",
    "SQLITE_CREATE_ROLEDATA_TABLES_HERO4",
    "SQLITE_M2DBVERSION",
    "SQLITE_CREATE_M2DATA_TABLES"
];

Check(pascalConstants.Keys.Order(StringComparer.Ordinal).SequenceEqual(expectedNames.Order(StringComparer.Ordinal)),
    "Pascal active SQL constant set matches the reviewed scope");
Check(csharpConstants.Keys.Order(StringComparer.Ordinal).SequenceEqual(expectedNames.Order(StringComparer.Ordinal)),
    "staged C# active SQL constant set matches the reviewed scope");

foreach (string name in expectedNames)
    Equal(pascalConstants[name], csharpConstants[name], name);

Console.WriteLine($"Wave14 Common/SqliteCreateTableSql strict checks passed ({expectedNames.Length} active SQL constants match exactly).");

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "Common", "SqliteCreateTableSql.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;
    }

    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

static Dictionary<string, string> ParsePascalConstants(string source)
{
    List<Token> tokens = TokenizePascal(source);
    var expressions = new Dictionary<string, List<Token>>(StringComparer.Ordinal);

    for (int i = 0; i + 1 < tokens.Count; i++)
    {
        if (tokens[i].Kind != TokenKind.Identifier || !tokens[i].Value.StartsWith("SQLITE_", StringComparison.Ordinal) ||
            tokens[i + 1].Kind != TokenKind.Equals)
            continue;

        string name = tokens[i].Value;
        int end = i + 2;
        while (end < tokens.Count && tokens[end].Kind != TokenKind.Semicolon)
            end++;

        Check(end < tokens.Count, $"Pascal constant {name} has a terminating semicolon");
        Check(expressions.TryAdd(name, tokens[(i + 2)..end]), $"Pascal constant {name} is declared once");
    }

    var active = new HashSet<string>(expressions.Keys, StringComparer.Ordinal);
    var evaluated = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach (string name in expressions.Keys)
        Evaluate(name, []);
    return evaluated;

    string Evaluate(string name, HashSet<string> visiting)
    {
        if (evaluated.TryGetValue(name, out string? value))
            return value;
        Check(expressions.TryGetValue(name, out List<Token>? expression), $"Pascal constant {name} exists");
        Check(visiting.Add(name), $"Pascal constant {name} has no circular references");

        var result = new System.Text.StringBuilder();
        bool expectTerm = true;
        foreach (Token token in expression!)
        {
            if (expectTerm)
            {
                if (token.Kind == TokenKind.String)
                    result.Append(token.Value);
                else if (token.Kind == TokenKind.Identifier && token.Value == "sLineBreak")
                    result.Append("\r\n");
                else if (token.Kind == TokenKind.Identifier && active.Contains(token.Value))
                    result.Append(Evaluate(token.Value, visiting));
                else
                    throw new InvalidOperationException($"FAILED: unsupported Pascal SQL expression term '{token.Value}' in {name}");
            }
            else
            {
                Check(token.Kind == TokenKind.Plus, $"Pascal SQL constant {name} uses string concatenation");
            }

            expectTerm = !expectTerm;
        }

        Check(!expectTerm, $"Pascal SQL constant {name} ends with a value");
        visiting.Remove(name);
        value = result.ToString();
        evaluated.Add(name, value);
        return value;
    }
}

static List<Token> TokenizePascal(string source)
{
    var tokens = new List<Token>();
    int index = 0;
    while (index < source.Length)
    {
        char current = source[index];
        if (char.IsWhiteSpace(current))
        {
            index++;
            continue;
        }

        if (source.AsSpan(index).StartsWith("//", StringComparison.Ordinal))
        {
            index = source.IndexOf('\n', index) is int lineEnd && lineEnd >= 0 ? lineEnd + 1 : source.Length;
            continue;
        }

        if (current == '{')
        {
            index = SkipBlockComment(source, index, '{', '}');
            continue;
        }

        if (source.AsSpan(index).StartsWith("(*", StringComparison.Ordinal))
        {
            index = SkipBlockComment(source, index, '(', ')', asteriskOpen: true);
            continue;
        }

        if (current == '\'')
        {
            int start = index++;
            var literal = new System.Text.StringBuilder();
            bool closed = false;
            while (index < source.Length)
            {
                if (source[index] == '\'')
                {
                    if (index + 1 < source.Length && source[index + 1] == '\'')
                    {
                        literal.Append('\'');
                        index += 2;
                        continue;
                    }

                    index++;
                    closed = true;
                    break;
                }

                literal.Append(source[index++]);
            }

            Check(closed, $"Pascal string at character {start} is terminated");
            tokens.Add(new Token(TokenKind.String, literal.ToString()));
            continue;
        }

        if (char.IsLetter(current) || current == '_')
        {
            int start = index++;
            while (index < source.Length && (char.IsLetterOrDigit(source[index]) || source[index] == '_'))
                index++;
            tokens.Add(new Token(TokenKind.Identifier, source[start..index]));
            continue;
        }

        TokenKind? kind = current switch
        {
            '=' => TokenKind.Equals,
            '+' => TokenKind.Plus,
            ';' => TokenKind.Semicolon,
            _ => null
        };
        if (kind.HasValue)
            tokens.Add(new Token(kind.Value, current.ToString()));
        index++;
    }

    return tokens;
}

static int SkipBlockComment(string source, int start, char open, char close, bool asteriskOpen = false)
{
    int depth = 1;
    int index = start + (asteriskOpen ? 2 : 1);
    while (index < source.Length && depth > 0)
    {
        bool opens = asteriskOpen
            ? source.AsSpan(index).StartsWith("(*", StringComparison.Ordinal)
            : source[index] == open;
        bool closes = asteriskOpen
            ? source.AsSpan(index).StartsWith("*)", StringComparison.Ordinal)
            : source[index] == close;

        if (opens)
        {
            depth++;
            index += asteriskOpen ? 2 : 1;
        }
        else if (closes)
        {
            depth--;
            index += asteriskOpen ? 2 : 1;
        }
        else
        {
            index++;
        }
    }

    Check(depth == 0, $"Pascal block comment at character {start} is terminated");
    return index;
}

static void Equal(string expected, string actual, string name)
{
    if (StringComparer.Ordinal.Equals(expected, actual))
        return;

    int offset = 0;
    while (offset < expected.Length && offset < actual.Length && expected[offset] == actual[offset])
        offset++;

    const int context = 36;
    string expectedContext = Escape(expected[Math.Max(0, offset - context)..Math.Min(expected.Length, offset + context)]);
    string actualContext = Escape(actual[Math.Max(0, offset - context)..Math.Min(actual.Length, offset + context)]);
    throw new InvalidOperationException(
        $"FAILED: {name} differs at UTF-16 offset {offset} (Pascal length {expected.Length}, C# length {actual.Length}); " +
        $"Pascal='{expectedContext}', C#='{actualContext}'");
}

static string Escape(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal)
    .Replace("\r", "\\r", StringComparison.Ordinal)
    .Replace("\n", "\\n", StringComparison.Ordinal)
    .Replace("\t", "\\t", StringComparison.Ordinal)
    .Replace("'", "\\'", StringComparison.Ordinal);

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

internal enum TokenKind
{
    Identifier,
    String,
    Equals,
    Plus,
    Semicolon
}

internal sealed record Token(TokenKind Kind, string Value);
