namespace GameOfGeeM2.CSharp.M2Engine;

// Isolated compile harness for this form: ordinals/names match Common/Grobal2.pas and
// M2Engine/uCustomMagicUtils.pas without pulling the entire engine into the test project.
public enum CustomMagicPlusLevel { None, Level1To3, Level4To6, Level7To9 }
public static class CustomMagicMetadata
{
    public static readonly string[] MagicPlusLevelNames = ["无强化", "强化1-3重", "强化4-6重", "强化7-9重"];
}
