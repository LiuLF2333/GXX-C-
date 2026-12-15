using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var allNames = new[] { "无强化", "强化1-3重", "强化4-6重", "强化7-9重" };
Require(Enum.GetValues<CustomMagicPlusLevel>().Length == 4, "Expected Delphi's four TMagicPlusLevel ordinal values");
for (int i = 0; i < 4; i++)
{
    var source = (CustomMagicPlusLevel)i;
    var options = CustomMagicCopySettingForm.GetDestinationChoices(source);
    Require(options.Count == 3, $"Source {i} must yield three destinations");
    Require(options.All(x => x.Level != source), $"Source {i} appeared as a destination");
    Require(options.Select(x => x.Level).SequenceEqual(Enumerable.Range(0, 4).Where(x => x != i).Select(x => (CustomMagicPlusLevel)x)), "Destination enum order changed");
    Require(options.Select(x => x.DisplayName).SequenceEqual(allNames.Where((_, n) => n != i)), "Destination names/order changed");
    Require(CustomMagicCopySettingForm.GetName(source) == allNames[i], "Source label mismatch");
}

bool invalidRejected = false;
try { CustomMagicCopySettingForm.GetDestinationChoices((CustomMagicPlusLevel)255); }
catch (ArgumentOutOfRangeException) { invalidRejected = true; }
Require(invalidRejected, "Invalid source enum must be rejected");

Console.WriteLine("custom-magic-copy selection boundary checks passed");
