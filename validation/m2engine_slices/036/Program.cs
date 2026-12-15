using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var status = new int[BaseObjectStatePolicy.MaximumStatusAttributes];
var statusPower = new int[BaseObjectStatePolicy.MaximumStatusAttributes];
int result = BaseObjectStatePolicy.CalculateCharacterStatus(status, statusPower, 0, 2, false, false, 0, 0);
Assert(result == 0, "inactive status arrays produce zero");

status[0] = 1;
statusPower[3] = 4;
status[7] = -1;
result = BaseObjectStatePolicy.CalculateCharacterStatus(status, statusPower, 0, 2, false, false, 0, 0);
Assert(unchecked((uint)result) == 0x9000_0000u, "status and status-power durations set corresponding high bits; negative durations do not");

Array.Clear(status);
Array.Clear(statusPower);
int transparentBit = unchecked((int)(0x8000_0000u >> BaseObjectStatePolicy.TransparentStatusIndex));
result = BaseObjectStatePolicy.CalculateCharacterStatus(status, statusPower, 0, BaseObjectStatePolicy.PlayerRace, true, false, 0, 0);
Assert(result == transparentBit, "extended hide mode forces player transparency");
result = BaseObjectStatePolicy.CalculateCharacterStatus(status, statusPower, 0, BaseObjectStatePolicy.HeroRace, true, false, 0, 0);
Assert(result == transparentBit, "extended hide mode forces hero transparency");
result = BaseObjectStatePolicy.CalculateCharacterStatus(status, statusPower, 0, 2, true, false, 0, 0);
Assert(result == 0, "other race does not get hide-mode transparency");
status[BaseObjectStatePolicy.TransparentStatusIndex] = 1;
result = BaseObjectStatePolicy.CalculateCharacterStatus(status, statusPower, 0, 2, false, false, 0, 0);
Assert(result == transparentBit, "timed transparency applies to every race");

Array.Clear(status);
status[BaseObjectStatePolicy.BubbleDefenseStatusIndex] = 1;
int state16Bit = unchecked((int)(0x8000_0000u >> BaseObjectStatePolicy.LevelFourBubbleDefenseStatusIndex));
int bubbleBit = unchecked((int)(0x8000_0000u >> BaseObjectStatePolicy.BubbleDefenseStatusIndex));
Assert(BaseObjectStatePolicy.CalculateCharacterStatus(status, statusPower, 0, 2, false, false, 1, 0) == bubbleBit,
    "legacy-effect option gates level-four status");
Assert(BaseObjectStatePolicy.CalculateCharacterStatus(status, statusPower, 0, 2, false, true, 0, 3) == bubbleBit,
    "level three does not add level-four status");
Assert(BaseObjectStatePolicy.CalculateCharacterStatus(status, statusPower, 0, 2, false, true, 0, 4) == (bubbleBit | state16Bit),
    "magic bubble-defense level above three adds state 16");
Assert(BaseObjectStatePolicy.CalculateCharacterStatus(status, statusPower, 0, 2, false, true, 1, 0) == (bubbleBit | state16Bit),
    "new magic bubble-defense level above zero adds state 16");
Array.Clear(status);
Assert(BaseObjectStatePolicy.CalculateCharacterStatus(status, statusPower, 0, 2, false, true, 1, 4) == 0,
    "level-four effect requires bubble status bit 11 already active");

int extended = BaseObjectStatePolicy.CalculateCharacterStatus(status, statusPower, unchecked((int)0xFFF0_0000), 0, false, false, 0, 0);
Assert(unchecked((uint)extended) == 0u, "extended status preserves only source low 20 bits");
Assert(BaseObjectStatePolicy.CalculateCharacterStatus(status, statusPower, -1, 0, false, false, 0, 0) == 0x000F_FFFF,
    "negative extended status is masked as a 32-bit Delphi Integer");
Assert(BaseObjectStatePolicy.CalculateCharacterStatus(status, statusPower, 0x1234_5678, 0, false, false, 0, 0) == 0x0004_5678,
    "extended status keeps exactly the source low 20 bits");

try
{
    BaseObjectStatePolicy.CalculateCharacterStatus(new int[17], statusPower, 0, 0, false, false, 0, 0);
    throw new Exception("short status array should be rejected");
}
catch (ArgumentException ex) when (ex.ParamName == "remainingStatusSeconds") { }
try
{
    BaseObjectStatePolicy.CalculateCharacterStatus(status, new int[17], 0, 0, false, false, 0, 0);
    throw new Exception("short status-power array should be rejected");
}
catch (ArgumentException ex) when (ex.ParamName == "remainingStatusPowerSeconds") { }
Console.WriteLine("BaseObjectStatePolicy compatibility checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new Exception("Failed: " + message);
}


