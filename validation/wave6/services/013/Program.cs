using GameOfGeeM2.CSharp.MircroServer.RecoveredSlices;

var values = new Dictionary<string, string>(StringComparer.Ordinal);
PakPasswordDictionaryPolicy.AddUnique(values, "data/a.pak", "cipher");
Check(values.Count == 1 && values["data/a.pak"] == "cipher", "first key/value is inserted");
Throws<ArgumentException>(() => PakPasswordDictionaryPolicy.AddUnique(values, "data/a.pak", "replacement"), "duplicate key follows Dictionary.Add and does not overwrite");
Check(values["data/a.pak"] == "cipher", "duplicate failure leaves original value");
PakPasswordDictionaryPolicy.AddUnique(null, "ignored", "ignored");
Check(values.Count == 1, "nil dictionary is a no-op like Delphi nil guard");
Throws<ArgumentNullException>(() => PakPasswordDictionaryPolicy.AddUnique(values, null!, "x"), "nil key is rejected by managed dictionary boundary");
Throws<ArgumentNullException>(() => PakPasswordDictionaryPolicy.AddUnique(values, "x", null!), "nil value is rejected by managed dictionary boundary");
Console.WriteLine("PakPasswordDictionaryPolicy checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Throws<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException(message);
}
