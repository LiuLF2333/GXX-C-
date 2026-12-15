using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool actual, bool expected, string message)
{
    if (actual != expected) throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
}

// The common M2Share rule rejects exactly five characters and accepts all others.
foreach (char forbidden in new[] { '/', '@', '$', '<', '>' })
{
    Check(FunctionConfigValidationPolicy.CheckStringValid($"ab{forbidden}cd"), false, $"reject {forbidden}");
    Check(FunctionConfigValidationPolicy.IsNpcPasswordValid($"ab{forbidden}cd"), false, $"password rejects {forbidden}");
}
foreach (string allowed in new[] { "", "abc", "with space", "中文密码", "!#%^&*()-_=+[]{}\\|;:'\",.?", "line\nfeed", "a\0b" })
    Check(FunctionConfigValidationPolicy.CheckStringValid(allowed), true, $"allow other characters in {Escape(allowed)}");

// CheckStringValid has no intrinsic length bound; only the password call-site has the 3-unit minimum.
Check(FunctionConfigValidationPolicy.CheckStringValid(null), true, "nil WideString is empty to Delphi Length");
Check(FunctionConfigValidationPolicy.IsNpcPasswordValid(null), false, "nil password fails minimum");
Check(FunctionConfigValidationPolicy.IsNpcPasswordValid(""), false, "empty password fails minimum");
Check(FunctionConfigValidationPolicy.IsNpcPasswordValid("ab"), false, "two UTF-16 units fail minimum");
Check(FunctionConfigValidationPolicy.IsNpcPasswordValid("abc"), true, "three units pass inclusive minimum");
Check(FunctionConfigValidationPolicy.IsNpcPasswordValid(" a "), true, "password is not trimmed");
Check(FunctionConfigValidationPolicy.IsNpcPasswordValid(new string('x', 4096)), true, "there is no max length policy");
Check(FunctionConfigValidationPolicy.IsNpcPasswordValid("😀"), false, "supplementary scalar is two UTF-16 units, still below 3");
Check(FunctionConfigValidationPolicy.IsNpcPasswordValid("😀x"), true, "UTF-16 Length reaches 3");
Console.WriteLine("FunctionConfig password validation policy checks passed.");

static string Escape(string value) => value.Replace("\n", "\\n", StringComparison.Ordinal).Replace("\0", "\\0", StringComparison.Ordinal);
