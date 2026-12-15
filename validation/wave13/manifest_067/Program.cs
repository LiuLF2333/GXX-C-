using System.Text.Json;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var expected = new Dictionary<string, string>(StringComparer.Ordinal)
{
    ["M2Engine\\uAliyunSendSMSThread.pas"] = "CSharpPort\\staged\\M2Engine\\uAliyunSendSMSThread.cs",
    ["M2Engine\\uCombatPowerUtils.pas"] = "CSharpPort\\staged\\M2Engine\\uCombatPowerUtils.cs",
    ["M2Engine\\uCustomHeroMagic.pas"] = "CSharpPort\\staged\\M2Engine\\uCustomHeroMagic.cs",
    ["M2Engine\\uCustomMagicUtils.pas"] = "CSharpPort\\staged\\M2Engine\\uCustomMagicUtils.cs",
    ["M2Engine\\uCustomMonsterUtils.pas"] = "CSharpPort\\staged\\M2Engine\\uCustomMonsterUtils.cs"
};

using (var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json"))))
{
    var task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "067");
    var files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 067 assigns exactly five Delphi units");
    foreach (var file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(item => item.GetString()!).ToArray();
        Check(expected.TryGetValue(source, out string? candidate) && candidates.Length == 1 && candidates[0] == candidate,
            $"task 067 candidate mapping is exact for {source}");
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(source))),
            $"assigned Delphi evidence is present for {source}");
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(candidate!))),
            $"assigned C# candidate is present for {source}");
    }
}

CheckSourcePair("uAliyunSendSMSThread.pas", "uAliyunSendSMSThread.cs",
    "IniFile.DeleteKey('aliyun', 'Endpoint')", "ini.DeleteKey(section, \"Endpoint\")",
    "IniFile.DeleteKey('aliyun', 'Topic')", "ini.DeleteKey(section, \"Topic\")");
CheckSourcePair("uCombatPowerUtils.pas", "uCombatPowerUtils.cs",
    "C := AnsiCompareText(PCombatPowerVarRecord(FSortVarList[I]).VarName, VarName)",
    "StringComparison.CurrentCultureIgnoreCase",
    "Index := L", "index = low");
CheckSourcePair("uCustomHeroMagic.pas", "uCustomHeroMagic.cs",
    "Index := FList.IndexOf(Item)", "_items.IndexOf(item)",
    "HeroMagic.MagicType = MagicType", "item.MagicType == magicType");
CheckSourcePair("uCustomMagicUtils.pas", "uCustomMagicUtils.cs",
    "MaxCustomMagicLevel = 9", "MaxCustomMagicLevel = 9",
    "MagicWarrNGOptionNames", "MagicWarrNGOptionNames");
CheckSourcePair("uCustomMonsterUtils.pas", "uCustomMonsterUtils.cs",
    "ServerBaseConfig.ViewRange := 8", "\"ViewRange\", 8",
    "ServerBaseConfig.MinAttackNearRange := 1", "\"MinAttackNearRange\", 1");

Console.WriteLine("Wave13 manifest 067 source, mapping, and candidate compilation checks passed.");

static void CheckSourcePair(string sourceName, string candidateName, params string[] requiredPairs)
{
    string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, sourceName));
    string candidate = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, candidateName));
    Check(requiredPairs.Length > 0 && requiredPairs.Length % 2 == 0, $"{sourceName} check pairs are valid");
    for (int index = 0; index < requiredPairs.Length; index += 2)
    {
        Check(source.Contains(requiredPairs[index], StringComparison.Ordinal),
            $"Delphi evidence {sourceName} contains {requiredPairs[index]}");
        Check(candidate.Contains(requiredPairs[index + 1], StringComparison.Ordinal),
            $"staged candidate {candidateName} contains counterpart {requiredPairs[index + 1]}");
    }
}
