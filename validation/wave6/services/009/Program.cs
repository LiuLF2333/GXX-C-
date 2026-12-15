using GameOfGeeM2.CSharp.LoginSrv.RecoveredSlices;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

static LoginAccountUpdateValidationInput Valid(string password = "Safe9") =>
    new("Player", password, "User", "Q1", "A1", "Q2", "A2", "13800138000", "mail@example.com", "");

var off = new LoginAccountUpdateValidationOptions(false, false, false, false, false, false, false, null);
Check(LoginAccountUpdateValidationPolicy.Validate(Valid(), "Player", off) == 0, "valid update accepted");
Check(LoginAccountUpdateValidationPolicy.Validate(Valid("ab"), "Player", off) == -2, "short password rejected first");
Check(LoginAccountUpdateValidationPolicy.Validate(Valid("a/b"), "Player", off) == -2, "password delimiter rejected");
Check(LoginAccountUpdateValidationPolicy.Validate(Valid("Player"), "Player", off with { DisableIdSamePassword = true }) == -3, "same account password rejected");
Check(LoginAccountUpdateValidationPolicy.Validate(Valid("aaaa"), "Player", off with { DisablePasswordSameCharacter = true }) == -4, "same character password rejected");
Check(LoginAccountUpdateValidationPolicy.Validate(Valid("1234"), "Player", off with { DisablePasswordAllNumbers = true }) == -5, "all numeric password rejected");
Check(LoginAccountUpdateValidationPolicy.Validate(Valid("abcd"), "Player", off with { DisablePasswordAllLetters = true }) == -6, "all letter password rejected");
Check(LoginAccountUpdateValidationPolicy.Validate(Valid("blocker"), "Player", off with { DisabledPasswordFragments = new[] { "lock" } }) == -7, "blocked fragment rejected");

Check(LoginAccountUpdateValidationPolicy.Validate(Valid() with { UserName = "bad@name" }, "Player", off) == -8, "user name delimiter gate");
Check(LoginAccountUpdateValidationPolicy.Validate(Valid() with { Question1 = "bad/name" }, "Player", off) == -9, "question gate order");
Check(LoginAccountUpdateValidationPolicy.Validate(Valid() with { Answer1 = "bad$name" }, "Player", off) == -10, "answer gate");
Check(LoginAccountUpdateValidationPolicy.Validate(Valid() with { MobilePhone = "" }, "Player", off) == 0, "empty mobile is accepted by source vacuous digit loop");
Check(LoginAccountUpdateValidationPolicy.Validate(Valid() with { MobilePhone = "138-1" }, "Player", off) == -13, "mobile digits gate");
Check(LoginAccountUpdateValidationPolicy.Validate(Valid() with { Mail = "bad@ok" }, "Player", off) == 0, "mail permits at sign under CheckStringValid2");
Check(LoginAccountUpdateValidationPolicy.Validate(Valid() with { Mail = "bad/ok" }, "Player", off) == -14, "mail slash rejected");
Check(LoginAccountUpdateValidationPolicy.Validate(Valid() with { Question1 = "same", Answer1 = "SAME" }, "Player", off with { DisableQuizSameAnswer = true }) == -15, "same first answer rejected");
Check(LoginAccountUpdateValidationPolicy.Validate(Valid() with { Question2 = "same", Answer2 = "same" }, "Player", off with { DisableQuizSameAnswer = true }) == -16, "same second answer rejected");
Check(LoginAccountUpdateValidationPolicy.Validate(Valid() with { Level2Password = "a/b" }, "Player", off) == -17, "level2 delimiter gate");
Check(LoginAccountUpdateValidationPolicy.Validate(Valid() with { Level2Password = "PLAYER" }, "Player", off with { DisableIdSameLevel2Password = true }) == -18, "same account level2 rejected");
Check(LoginAccountUpdateValidationPolicy.Validate(Valid() with { Level2Password = "SAFE9" }, "Player", off with { DisableLevel2SamePassword = true }) == -19, "same main and level2 rejected");

// Earlier errors win even when later fields are also invalid.
Check(LoginAccountUpdateValidationPolicy.Validate(Valid("ab") with { UserName = "x/y", MobilePhone = "x" }, "Player", off) == -2, "first error code is retained");
Check(LoginAccountUpdateValidationPolicy.CheckStringValid("abc@def") == false, "general string check rejects at sign");
Check(LoginAccountUpdateValidationPolicy.CheckStringValid2("abc@def"), "mail string check permits at sign");
Console.WriteLine("Login account update validation checks passed.");
