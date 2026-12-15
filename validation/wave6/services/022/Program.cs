using System.Text;
using GameOfGeeM2.CSharp.TcpListServer;

string root = Path.Combine(AppContext.BaseDirectory, "server-list-check-stream-tests");
Directory.CreateDirectory(root);
try
{
    CheckCase("valid-lower", "[server]\r\nName=abc\r\n", expected: true);
    CheckCase("valid-exact", "[Server]\nName=abc\n", expected: true);
    CheckCase("wrong-section", "[ServerX]\nName=abc\n", expected: false);
    CheckCase("missing-section", "No section here\n", expected: false);
    CheckCase("short-stream", "abcdef", expected: false);
    CheckCase("comment-only", "[Server]\n; only comment\n", expected: true);
    CheckCase("extension-filter", "[Server]\nName=abc\n", expected: false, fileName: "entry.ini");
    CheckCase("top-level-only", "[Server]\nName=abc\n", expected: false, nested: true);
    CheckRelativeDirectoryCheckUsesCurrentDirectory();
    Console.WriteLine("ServerListData.CheckListStream checks passed.");
}
finally
{
    if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
}

void CheckRelativeDirectoryCheckUsesCurrentDirectory()
{
    string folderName = "relative-root-" + Guid.NewGuid().ToString("N");
    string executableRelativeFolder = Path.Combine(AppContext.BaseDirectory, folderName);
    Directory.CreateDirectory(executableRelativeFolder);
    File.WriteAllText(Path.Combine(executableRelativeFolder, "entry.txt"), "[Server]\nName=abc\n", Encoding.UTF8);

    string unrelatedWorkingDirectory = Path.Combine(Path.GetTempPath(), "unrelated-cwd-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(unrelatedWorkingDirectory);
    string previousWorkingDirectory = Environment.CurrentDirectory;
    try
    {
        Environment.CurrentDirectory = unrelatedWorkingDirectory;
        var updates = new List<IReadOnlyList<ListDataInfo>>();
        using var data = new ServerListData(folderName, updates.Add);
        if (data.GetListFileData("entry.txt") is not null || updates.Count != 0)
            throw new InvalidOperationException("Delphi checks the relative input in CWD before enumerating its executable-rooted path");
    }
    finally
    {
        Environment.CurrentDirectory = previousWorkingDirectory;
        Directory.Delete(unrelatedWorkingDirectory, recursive: true);
        Directory.Delete(executableRelativeFolder, recursive: true);
    }
}

void CheckCase(string name, string text, bool expected, string fileName = "entry.txt", bool nested = false)
{
    string caseRoot = Path.Combine(root, name);
    Directory.CreateDirectory(nested ? Path.Combine(caseRoot, "nested") : caseRoot);
    string destination = Path.Combine(nested ? Path.Combine(caseRoot, "nested") : caseRoot, fileName);
    File.WriteAllBytes(destination, Encoding.UTF8.GetBytes(text));
    var updates = new List<IReadOnlyList<ListDataInfo>>();
    string priorCwd = Environment.CurrentDirectory;
    try
    {
        Environment.CurrentDirectory = AppContext.BaseDirectory;
        using var data = new ServerListData(Path.GetRelativePath(AppContext.BaseDirectory, caseRoot), updates.Add);
        byte[]? loaded = data.GetListFileData(fileName.ToLowerInvariant());
        if ((loaded is not null) != expected)
            throw new InvalidOperationException($"{name}: expected loaded={expected}, got {loaded is not null}");
        if (updates.Count > 0 && updates[^1].Count != (expected ? 1 : 0))
            throw new InvalidOperationException($"{name}: update callback did not reflect valid entries");
    }
    finally
    {
        Environment.CurrentDirectory = priorCwd;
    }
}
