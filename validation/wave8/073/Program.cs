using GameOfGeeM2.CSharp.LoginSrv;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(Wave8_073_EditUserInfoDelphiTextPolicy.Trim("\u0000\t account \r\n") == "account", "Delphi trims edge control characters through U+0020.");
Check(Wave8_073_EditUserInfoDelphiTextPolicy.Trim("\u00A0account\u00A0") == "\u00A0account\u00A0", "NBSP is retained by Delphi Trim.");
Check(Wave8_073_EditUserInfoDelphiTextPolicy.Trim("\u2003account\u2003") == "\u2003account\u2003", "em space is retained by Delphi Trim.");
Check(Wave8_073_EditUserInfoDelphiTextPolicy.Trim(" \u00A0 account \u00A0 ") == "\u00A0 account \u00A0", "Only the outer <= U+0020 characters are removed.");
Check(Wave8_073_EditUserInfoDelphiTextPolicy.IsAccountNameAccepted("abcd", accountNameEnabled: true) == false, "Button1Click rejects trimmed lengths <= four.");
Check(Wave8_073_EditUserInfoDelphiTextPolicy.IsAccountNameAccepted("abcde", accountNameEnabled: true), "Button1Click accepts a trimmed length greater than four.");
Check(Wave8_073_EditUserInfoDelphiTextPolicy.IsAccountNameAccepted("", accountNameEnabled: false), "Existing-account edit mode skips account-name validation.");
Check(Wave8_073_EditUserInfoDelphiTextPolicy.CommitEditValue("\t\u00A0x\u00A0\n") == "\u00A0x\u00A0", "Committed field values use Delphi Trim semantics.");

Console.WriteLine("Wave8/073 EditUserInfo Delphi text policy checks passed.");
