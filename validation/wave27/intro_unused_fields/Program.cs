using System.Text.RegularExpressions;

string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "IntroScn.pas"));
string csharp = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "IntroScn.cs"));

// These are the five CS0414 fields reported by the staged Client-HGE build.
// Retain them in the warning inventory and ensure they have no source read site
// before considering any behavior change or warning cleanup.
string[] fields = ["m_boNowOpening", "m_nCurFrame", "m_boOpenFirst", "CreateChrMode", "m_nMaxFrame"];
foreach (string field in fields)
{
    var pascalReads = FindReads(pascal, field, pascal: true);
    var csharpReads = FindReads(csharp, field, pascal: false);
    Check(pascalReads.Count == 0,
        $"Delphi {field} is not read in IntroScn.pas; unexpected read(s): {string.Join(" | ", pascalReads)}");
    Check(csharpReads.Count == 0,
        $"C# {field} is not read in IntroScn.cs; unexpected read(s): {string.Join(" | ", csharpReads)}");
}

Check(CountAssignments(pascal, "m_nCurFrame", pascal: true) == 2 &&
      CountAssignments(csharp, "m_nCurFrame", pascal: false) == 2,
    "both m_nCurFrame fields retain their original scene-opening resets");
Check(CountAssignments(pascal, "m_nMaxFrame", pascal: true) == 2 &&
      CountAssignments(csharp, "m_nMaxFrame", pascal: false) == 2,
    "both m_nMaxFrame fields retain their original scene-opening resets");
Check(CountAssignments(pascal, "m_boNowOpening", pascal: true) == 3 &&
      CountAssignments(csharp, "m_boNowOpening", pascal: false) == 3,
    "login door transition writes to m_boNowOpening are preserved");
Check(CountAssignments(pascal, "m_boOpenFirst", pascal: true) == 1 &&
      CountAssignments(csharp, "m_boOpenFirst", pascal: false) == 1,
    "login scene initial m_boOpenFirst state is preserved");
Check(CountAssignments(pascal, "CreateChrMode", pascal: true) == 4 &&
      CountAssignments(csharp, "CreateChrMode", pascal: false) == 3,
    "CreateChrMode transitions are preserved; Delphi's constructor false is C#'s default bool value");

Console.WriteLine("IntroScn field audit passed: all five CS0414 fields are assignment-only in the Delphi source and staged C# slice; no behavior was fabricated.");

static List<string> FindReads(string source, string field, bool pascal)
{
    string code = StripComments(source, pascal);
    var reads = new List<string>();
    string token = $@"\b{Regex.Escape(field)}\b";
    string[] lines = code.Split('\n');
    for (int index = 0; index < lines.Length; index++)
    {
        string line = lines[index];
        foreach (Match match in Regex.Matches(line, token))
        {
            string prefix = line[..match.Index].TrimEnd();
            string suffix = line[(match.Index + match.Length)..].TrimStart();
            bool declaration = pascal
                ? Regex.IsMatch(line, $@"^\s*{Regex.Escape(field)}\s*:(?!\=)\s*[A-Za-z]")
                : Regex.IsMatch(line, @"^\s*(private|internal|protected|public)\s+") &&
                  !line.Contains('=');
            bool assignment = pascal
                ? suffix.StartsWith(":=", StringComparison.Ordinal)
                : suffix.StartsWith("=", StringComparison.Ordinal) && !suffix.StartsWith("==", StringComparison.Ordinal);
            if (!declaration && !assignment)
                reads.Add($"{index + 1}: {line.Trim()}");
        }
    }
    return reads;
}

static int CountAssignments(string source, string field, bool pascal)
{
    string code = StripComments(source, pascal);
    int count = 0;
    foreach (string line in code.Split('\n'))
    {
        string assignmentOperator = pascal ? @":=" : @"=(?!=)";
        if (Regex.IsMatch(line, $@"\b{Regex.Escape(field)}\s*{assignmentOperator}")) count++;
    }
    return count;
}

static string StripComments(string source, bool pascal)
{
    string withoutBlocks = pascal
        ? Regex.Replace(source, @"\{.*?\}|\(\*.*?\*\)", string.Empty, RegexOptions.Singleline)
        : Regex.Replace(source, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
    string commentStart = pascal ? @"//" : @"//";
    return Regex.Replace(withoutBlocks, commentStart + @".*$", string.Empty, RegexOptions.Multiline);
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}
