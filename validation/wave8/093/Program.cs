using GameOfGeeM2.CSharp.LoginSrv;

static void Equal(string expected, string actual, string context)
{
    if (!string.Equals(expected, actual, StringComparison.Ordinal))
        throw new InvalidOperationException($"{context}: expected [{expected}], got [{actual}]");
}

Equal("Gate" + new string(' ', 12), Wave8_093_GenSpaceStringPolicy.Format("Gate", 15), "ASCII padding");
Equal("中文" + new string(' ', 14), Wave8_093_GenSpaceStringPolicy.Format("中文", 15), "UTF-16 character count");
Equal("🙂" + new string(' ', 14), Wave8_093_GenSpaceStringPolicy.Format("🙂", 15), "surrogate-pair UTF-16 count");
Equal("x ", Wave8_093_GenSpaceStringPolicy.Format("x", 0), "minimum one trailing space below width");
Equal(new string(' ', 4), Wave8_093_GenSpaceStringPolicy.Format("", 3), "empty value padding");

Console.WriteLine("LSShare GenSpaceString Delphi-length compatibility checks passed.");
