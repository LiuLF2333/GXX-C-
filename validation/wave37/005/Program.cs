using System.Globalization;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

string tempDirectory = Path.Combine(Path.GetTempPath(), "wave37-item-effects-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tempDirectory);
try
{
    string sourcePath = Path.Combine(tempDirectory, "EffectList.txt");
    string[] columns = Enumerable.Range(1, 42)
        .Select(value => value.ToString(CultureInfo.InvariantCulture))
        .ToArray();
    columns[0] = "7";
    columns[42 - 1] = "42";
    const string description = "  preserved description  ";
    File.WriteAllText(sourcePath, string.Join('\t', columns) + "\t" + description + Environment.NewLine,
        new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

    using var effects = new ItemEffects();
    effects.LoadFromFile(sourcePath, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    Check(effects.Count == 1 && effects.RecordCount == 1, "one valid source record is loaded");
    ItemEffect effect = effects[0];
    Check(effect.Index == 7, "column 0 maps to Index");
    Check(effect.FileIndex1 == 2 && effect.FileIndex2 == 3 && effect.FileIndex3 == 4,
        "columns 1-3 map to the first three file indexes");
    Check(effect.StartIndex1 == 5 && effect.StartIndex2 == 6 && effect.StartIndex3 == 7,
        "columns 4-6 map to the first three start indexes");
    Check(effect.ImageCount1 == 8 && effect.ImageCount2 == 9 && effect.ImageCount3 == 10,
        "columns 7-9 map to the first three image counts");
    Check(effect.Time1 == 11 && effect.Time2 == 12 && effect.Time3 == 13,
        "columns 10-12 map to the first three times");
    Check(effect.OffSetX1 == 14 && effect.OffSetY1 == 15 && effect.OffSetX2 == 16 && effect.OffSetY2 == 17 &&
          effect.OffSetX3 == 18 && effect.OffSetY3 == 19,
        "columns 13-18 map to offsets");
    Check(effect.NoBlendMode2 && effect.NoSex2 && effect.DrawCenter1 && effect.DrawCenter3,
        "columns 19-22 map to the legacy flags");
    Check(effect.FileIndex4 == 24 && effect.AddEffectDrawOrder == 25 && effect.StartIndex4 == 26 &&
          effect.ImageCount4 == 27 && effect.Time4 == 28,
        "columns 23-27 map to the additional appearance fields");
    Check(effect.AddEffectNoBlendMode && effect.AddEffectDrawCenter && effect.NoBlendMode1 && effect.NoBlendMode3 &&
          effect.EffectBelowItem1,
        "columns 28-32 map to the additional appearance and inner-effect flags");
    Check(effect.FileIndex5 == 34 && effect.StartIndex5 == 35 && effect.ImageCount5 == 36 && effect.Time5 == 37 &&
          effect.OffSetX5 == 38 && effect.OffSetY5 == 39 && effect.DrawCenter5 && effect.NoBlendMode5 &&
          effect.EffectBelowItem5,
        "columns 33-41 map to ground-effect fields");
    Check(effect.EffectDesc == description,
        "the final Delphi tokenizer consumes one separator and preserves subsequent description whitespace");

    var duplicate = new ItemEffect { Index = 7 };
    Check(!effects.Add(duplicate) && effects.Count == 1 && effects.RecordCount == 1,
        "Add rejects an existing Index without changing the collection");
    Check(effects.Find(7) && ReferenceEquals(effects.Get(7), effect), "Get returns the live matching object");
    Check(!effects.Delete(duplicate) && effects.Delete(effect) && effects.Count == 0 && effects.RecordCount == 0,
        "Delete uses object identity and updates the record count");

    string savedPath = Path.Combine(tempDirectory, "roundtrip.txt");
    Check(effects.Add(effect), "the same live object may be re-added after deletion");
    effects.SaveToFile(savedPath, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    string savedLine = File.ReadAllText(savedPath, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
        .TrimEnd('\r', '\n');
    string[] savedParts = savedLine.Split('\t');
    Check(savedParts.Length == 43 && savedParts[0] == "7" && savedParts[23] == "24" && savedParts[33] == "34" &&
          savedParts[41] == "1" && savedParts[42] == description,
        "SaveToFile emits the Delphi 42-column order and retains the description suffix");

    string[] pascalFields = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "sources", "ItemEffects.pas"));
    string pascal = string.Join('\n', pascalFields);
    Check(pascal.Contains("sLineText := GetValidStr3(sLineText, sEfectBelowItem5", StringComparison.Ordinal) &&
          pascal.Contains("ItemEffect.EffectDesc := sLineText;", StringComparison.Ordinal),
        "the directly checked Delphi source extracts the final token before assigning the returned remainder as description");

    Console.WriteLine("Wave37 task 005 ItemEffects checks passed.");
}
finally
{
    Directory.Delete(tempDirectory, recursive: true);
}
