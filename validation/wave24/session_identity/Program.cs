using System.Reflection;
using GameOfGeeM2.CSharp.M2Engine;

var expected = new Dictionary<string, Type>
{
    ["m_nSocket"] = typeof(int),
    ["m_nGSocketIdx"] = typeof(int),
    ["m_nGateIdx"] = typeof(int),
    ["m_nSoftVersionDate"] = typeof(int),
    ["m_boLoginNoticeOK"] = typeof(bool)
};
foreach (var (name, type) in expected)
{
    var field = typeof(TPlayObject).GetField(name, BindingFlags.Instance | BindingFlags.Public);
    if (field?.FieldType != type)
        throw new InvalidOperationException($"TPlayObject.{name} must be an instance field of type {type.Name}.");
}

var pascal = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "GameOfGeeM2", "M2Engine", "ObjPlayer.pas"));
foreach (var sourceDeclaration in new[]
{
    "m_nSocket: Integer;",
    "m_nGSocketIdx: Integer;",
    "m_nGateIdx: Integer;",
    "m_nSoftVersionDate: Integer;",
    "m_boLoginNoticeOK: Boolean;"
})
    if (!pascal.Contains(sourceDeclaration, StringComparison.Ordinal))
        throw new InvalidOperationException($"Missing Delphi source declaration: {sourceDeclaration}");

var dummy = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "GameOfGeeM2", "CSharpPort", "staged", "M2Engine", "ObjDummy.cs"));
foreach (var assignment in new[]
{
    "m_nSocket = 0;",
    "m_nGSocketIdx = -1;",
    "m_nGateIdx = -1;",
    "m_boDummyObject = true;",
    "m_nSoftVersionDate = CLIENT_VERSION_NUMBER;",
    "m_boLoginNoticeOK = true;"
})
    if (!dummy.Contains(assignment, StringComparison.Ordinal))
        throw new InvalidOperationException($"Missing dummy-constructor initialization: {assignment}");

Console.WriteLine("TPlayObject session identity declarations match Delphi and TDummyObject initialization.");

static string FindRepositoryRoot()
{
    for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        if (Directory.Exists(Path.Combine(directory.FullName, "GameOfGeeM2", "M2Engine")) &&
            Directory.Exists(Path.Combine(directory.FullName, "GameOfGeeM2", "CSharpPort")))
            return directory.FullName;
    throw new DirectoryNotFoundException("Could not locate workspace root.");
}
