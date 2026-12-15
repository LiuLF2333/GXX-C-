using GameOfGeeM2.CSharp.DBServer;

Assert(HumanExportPathPolicy.ExtractFileExtension("account.txt") == "txt", "ordinary extension excludes dot");
Assert(HumanExportPathPolicy.ExtractFileExtension(".txt") == ".txt", "leading dot returns whole Delphi filename");
Assert(HumanExportPathPolicy.ExtractFileExtension(@"C:\exports\.txt") == "txt", "leading dot in a directory path is after path delimiter");
Assert(HumanExportPathPolicy.NormalizeTextFileName(@"C:\exports\.txt") == @"C:\exports\.txt", "dotfile extension remains unchanged");
Assert(HumanExportPathPolicy.NormalizeTextFileName(".txt") == ".txt", "relative dotfile remains unchanged");
Assert(HumanExportPathPolicy.NormalizeTextFileName("account.TXT") == "account.txt", "extension comparison is case-sensitive");
Assert(HumanExportPathPolicy.NormalizeTextFileName("account") == "account.txt", "missing extension is appended");
Assert(HumanExportPathPolicy.NormalizeTextFileName("account.") == "account.txt", "trailing dot is replaced");
Assert(HumanExportPathPolicy.NormalizeTextFileName(@"C:\exports\a.b\account.csv") == @"C:\exports\a.b\account.txt", "last path delimiter protects directory dots");
Console.WriteLine("human export Delphi path policy checks passed");

static void Assert(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}
