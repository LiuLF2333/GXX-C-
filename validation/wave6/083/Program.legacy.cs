using System.Globalization;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var english = CultureInfo.GetCultureInfo("en-US").CompareInfo;
var englishCommands = new List<UserCommandLocaleEntry>
{
    new("Help", 4), new("HELP", 9), new("Status", 12)
};
Check(UserCommandLocalePolicy.GetFirstIndex(englishCommands, "help", english) == 4,
    "Get returns the first locale-insensitive match when duplicates exist");
Check(UserCommandLocalePolicy.Find(englishCommands, "STATUS", english),
    "Find uses the same locale-aware case-insensitive comparison");
Check(UserCommandLocalePolicy.DeleteFirst(englishCommands, "hElP", english),
    "Delete removes a match");
Check(englishCommands.SequenceEqual(new[] { new UserCommandLocaleEntry("HELP", 9), new UserCommandLocaleEntry("Status", 12) }),
    "Delete removes only the first duplicate and retains order");
Check(UserCommandLocalePolicy.GetFirstIndex(englishCommands, "missing", english) == -1,
    "missing commands return Delphi's -1 sentinel");

var turkish = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
var localeCommands = new List<UserCommandLocaleEntry>
{
    new("I", 1), new("i", 2)
};
Check(UserCommandLocalePolicy.GetFirstIndex(localeCommands, "ı", turkish) == 1,
    "Turkish dotless-i matches uppercase I under supplied locale");
Check(UserCommandLocalePolicy.GetFirstIndex(localeCommands, "i", turkish) == 2,
    "Turkish dotted-i does not collapse with uppercase I");
Check(english.Compare("i", "I", CompareOptions.IgnoreCase) == 0 &&
      turkish.Compare("i", "I", CompareOptions.IgnoreCase) != 0,
    "same command names can compare differently under different host locales");

Expect<ArgumentNullException>(() => UserCommandLocalePolicy.GetFirstIndex(null!, "x", english),
    "command source is required");
Expect<ArgumentNullException>(() => UserCommandLocalePolicy.Find(englishCommands, null!, english),
    "command text is required");
Expect<ArgumentNullException>(() => UserCommandLocalePolicy.Find(englishCommands, "x", null!),
    "locale comparer is required");

Console.WriteLine("UserCommandLocalePolicy checks passed.");

static void Check(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException("Failed: " + detail);
}

static void Expect<TException>(Action action, string detail) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException("Failed: expected " + typeof(TException).Name + ": " + detail);
}
