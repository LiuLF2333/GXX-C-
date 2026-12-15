using System.Text;
using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

string root = FindWorkspaceRoot();
string pascalPath = Path.Combine(root, "GameOfGeeM2", "Client-HGE", "SDK.pas");
string pascal = File.ReadAllText(pascalPath);
Check(pascal.Contains("function FastCharPos(const aSource:string; const C:Char; StartPos:Integer):Integer;", StringComparison.Ordinal),
    "FastCharPos source declaration");
Check(pascal.Contains("cmp  Al, [EDI]", StringComparison.Ordinal) && pascal.Contains("mov  ECX, L", StringComparison.Ordinal),
    "FastCharPos source scans byte storage for Length bytes");
Check(pascal.Contains("Result := (Result shl 4) + Ord(Value[I]);", StringComparison.Ordinal),
    "HashPJW source uses Unicode Ord and shift/add");

foreach (string value in new[] { "", "a", "The quick brown fox", "中文", "😀", new string('\uFFFF', 64) })
    Check(ClientSdkHashHelpers.HashPJW(value) == ReferenceHashPjw(value), $"HashPJW UTF-16 vector {value}");
Check(ClientSdkHashHelpers.HashPJW(null) == 0, "nil equivalent hashes as empty/default");
Check(ClientSdkHashHelpers.HashPJW("a") == 97 && ClientSdkHashHelpers.HashPJW("abc") == 26499 &&
      ClientSdkHashHelpers.HashPJW("中") == 20013 && ClientSdkHashHelpers.HashPJW("😀") == 942544,
    "source-level HashPJW known vectors");

Check(ClientSdkHashHelpers.FastCharPos("abc", 'b', 1) == 3, "UTF-16 source is scanned as bytes and returns byte offset");
Check(ClientSdkHashHelpers.FastCharPos("abc", 'b', 3) == 3, "one-based StartPos is applied as a byte offset");
Check(ClientSdkHashHelpers.FastCharPos("abc", 'a', 2) == 0, "search begins at byte offset StartPos minus one");
Check(ClientSdkHashHelpers.FastCharPos("", 'a', 1) == 0, "empty source returns zero");
Check(ClientSdkHashHelpers.FastCharPos("abc", 'a', 4) == 0, "start after Delphi string length returns zero");
Check(ClientSdkHashHelpers.FastCharPos("A中", '\0', 1) == 2, "byte assembly sees ASCII UTF-16 high byte as NUL");
Check(ClientSdkHashHelpers.FastCharPos("A中", 'A', 2) == 0, "assembly length bound is Delphi UTF-16 Length, not byte length");

bool rejectedZeroStart = false;
try { _ = ClientSdkHashHelpers.FastCharPos("abc", 'a', 0); }
catch (ArgumentOutOfRangeException) { rejectedZeroStart = true; }
Check(rejectedZeroStart, "Delphi Assert(StartPos > 0)");

Console.WriteLine("Client SDK HashPJW/FastCharPos compatibility checks passed.");

static int ReferenceHashPjw(string value)
{
    int result = 0;
    unchecked
    {
        foreach (char ch in value)
        {
            result = (result << 4) + ch;
            int high = result & unchecked((int)0xF0000000u);
            if (high != 0) result = (result ^ (int)((uint)high >> 24)) ^ high;
        }
    }
    return result;
}

static string FindWorkspaceRoot()
{
    for (DirectoryInfo? dir = new(Environment.CurrentDirectory); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "GameOfGeeM2", "Client-HGE", "SDK.pas")))
            return dir.FullName;
    throw new DirectoryNotFoundException("Could not find GameOfGeeM2/Client-HGE/SDK.pas.");
}
