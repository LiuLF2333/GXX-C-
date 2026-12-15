using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

var decoder = new RecordingDecoder();
var firstDecoded = "Official-Launcher.One";
decoder.Values[WhiteListPolicy.EncryptedCandidates[0]] = firstDecoded;
decoder.Values[WhiteListPolicy.EncryptedCandidates[1]] = "Second-Entry";
Check(WhiteListPolicy.IsWhitelisted(firstDecoded.ToUpperInvariant(), decoder), "decoded value matches case-insensitively");
Check(decoder.Calls.Count == 1, "first match stops decryption scan");

decoder.Calls.Clear();
Check(WhiteListPolicy.IsWhitelisted("!" + firstDecoded, decoder), "bang-prefixed decoded value matches");
Check(decoder.Calls.Count == 1, "bang match stops scan");

decoder.Calls.Clear();
Check(!WhiteListPolicy.IsWhitelisted("unknown", decoder), "unknown value is rejected");
Check(decoder.Calls.Count == WhiteListPolicy.EncryptedCandidates.Count, "miss scans all ten entries in source order");
Check(decoder.Calls.SequenceEqual(WhiteListPolicy.EncryptedCandidates), "decrypt calls preserve embedded entry order");

Check(!WhiteListPolicy.IsWhitelisted(null, decoder), "null input is rejected without a decrypt call");
bool threw = false;
try { WhiteListPolicy.IsWhitelisted("x", null!); } catch (ArgumentNullException ex) { threw = ex.ParamName == "decoder"; }
Check(threw, "null decoder is an explicit boundary");

Console.WriteLine("RunGate CheckInWhiteList policy checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RecordingDecoder : IWhiteListDecoder
{
    public Dictionary<string, string> Values { get; } = [];
    public List<string> Calls { get; } = [];
    public string Decode(string encrypted)
    {
        Calls.Add(encrypted);
        return Values.TryGetValue(encrypted, out var value) ? value : "decoded:" + encrypted;
    }
}
