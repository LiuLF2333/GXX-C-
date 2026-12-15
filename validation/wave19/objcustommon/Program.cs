using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

// ObjCustomMon.pas's TCustomMonster.IsProperTarget race-155 branch returns only the race/image
// pair. The enclosing Run loop separately rejects dead actors; the override itself does not.
Check(CustomMonster.IsRace155ProperTarget(108, imageType: 0), "race 108 is accepted regardless of image");
Check(CustomMonster.IsRace155ProperTarget(154, imageType: 156), "race 154 image 156 is accepted");
Check(!CustomMonster.IsRace155ProperTarget(154, imageType: 155), "race 154 requires image 156");
Check(!CustomMonster.IsRace155ProperTarget(80, imageType: 156), "unrelated races are rejected");

Console.WriteLine("ObjCustomMon race-155 target policy checks passed.");
