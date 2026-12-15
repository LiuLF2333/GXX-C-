using GameOfGeeM2.CSharp.ClientHGE.RecoveredSlices;

var expected = new Dictionary<byte, string>
{
    [0] = "",
    [1] = "强化一重",
    [9] = "强化九重",
    [10] = "强化十重",
    [11] = "强化十一重",
    [19] = "强化十九重",
    [20] = "强化二十重",
    [21] = "强化二十一重",
    [99] = "强化九十九重",
    [100] = "强化一百重",
    [101] = "强化一百重",
    [255] = "强化一百重"
};

foreach ((byte level, string label) in expected)
    Check(MagicEnhancementLevelText.Format(level) == label, $"level {level}: expected {label}");

for (int level = 0; level < 256; level++)
{
    string formatted = MagicEnhancementLevelText.Format((byte)level);
    Check(level == 0 ? formatted.Length == 0 : formatted.StartsWith("强化", StringComparison.Ordinal) && formatted.EndsWith("重", StringComparison.Ordinal),
        $"byte domain formatting invariant at {level}");
}

Console.WriteLine("MShare GetNewMagicLevelString checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
