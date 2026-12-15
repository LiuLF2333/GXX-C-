using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Equal(string expected, string? input, string label)
{
    string actual = ClMain2023PropertyTextPolicy.Process(input);
    if (!string.Equals(expected, actual, StringComparison.Ordinal))
        throw new InvalidOperationException($"{label}: expected [{expected}], got [{actual}]");
}

Equal("name", "<img:4>name", "leading image directive removed");
Equal("leftitemmiddleright", "left<Looks:human>{item|7}middle<Countdown:10>right", "each pass removes a render tag and valid indexed metadata");
Equal("keep<other:tag>", "keep<other:tag>", "unrecognized angle element kept");
Equal("a<ordinary>b", "a<ordinary>b", "ordinary angle element kept");
Equal("shown", "{shown|0}", "zero index accepted");
Equal("shown", "{shown|255}", "last byte index accepted");
Equal("{shown|256}", "{shown|256}", "index above byte range kept");
Equal("{shown|-1}", "{shown|-1}", "negative index kept");
Equal("{shown|oops}", "{shown|oops}", "noninteger index kept");
Equal("{shown}", "{shown}", "missing index separator kept");
Equal("a{bad|x}b", "a{bad|x}b", "malformed brace metadata kept");
Equal("ashownb", "a{shown|+12}b", "signed decimal index accepted");
Equal("ashownb", "a{shown| $FF }b", "Delphi hex index with whitespace accepted");
Equal("a{shown|256}b", "a{shown|256}b", "out of range token retained in text");
Equal("<img:4>", "<img:1><img:2><img:3><img:4>", "only three repeated passes remove render tags");
Equal("<img:4>fourth", "<img:1><img:2><img:3><img:4>fourth", "only three repeated passes are performed");
Equal("ordinary  tail", "ordinary <img:1> tail", "middle supported tag removed");
Equal("", null, "nil Delphi string maps to empty managed string");

Console.WriteLine("ClMain20230516.ProcessElementNewPropertyText checks passed.");
