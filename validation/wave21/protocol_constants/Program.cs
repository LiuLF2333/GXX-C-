using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string root = FindRoot();
string pascal = File.ReadAllText(Path.Combine(root, "GameOfGeeM2", "Common", "Grobal2.pas"));

var sourceAnchors = new[]
{
    "CGM_DATA = 1", "CGM_COMPDATA = 2", "CGM_ACTIVE = 3",
    "CM_SELECTSERVER = 104", "CM_IDPASSWORD = 2001", "CM_MACHINEID = 5001",
    "SM_OUTOFCONNECTION = 528", "SM_SERVERCLOSE = 10011",
    "RUNGATEMAX = 20", "RUNGATECODE = $AA55AA55",
    "RUNGATECODEX = $AA9AAA9A", "RUN_GATE_MSG_CODE = $AABBCCDD"
};
foreach (string anchor in sourceAnchors)
    Check(pascal.Contains(anchor, StringComparison.Ordinal), $"Missing Pascal anchor: {anchor}");

Check(ServerProtocolConstants.CgmData == 1 && ServerProtocolConstants.CgmCompressedData == 2 && ServerProtocolConstants.CgmActive == 3, "CGM values");
Check(ServerProtocolConstants.CmSelectServer == 104 && ServerProtocolConstants.CmIdPassword == 2001 && ServerProtocolConstants.CmMachineId == 5001, "CM values");
Check(ServerProtocolConstants.CmQueryCharacter == 100 && ServerProtocolConstants.CmNewCharacter == 101 && ServerProtocolConstants.CmDeleteCharacter == 102 && ServerProtocolConstants.CmSelectCharacter == 103, "character CM values");
Check(ServerProtocolConstants.CmSetL2Password == 2007 && ServerProtocolConstants.CmCheckL2Password == 2008 && ServerProtocolConstants.CmGetVerificationCode == 2009 && ServerProtocolConstants.CmPhoneLogin == 2011, "auth CM values");
Check(ServerProtocolConstants.SmOutOfConnection == 528 && ServerProtocolConstants.SmServerClose == 10011, "SM values");
Check(ServerProtocolConstants.SmH5FuncButton == 8882 && ServerProtocolConstants.SmAddButtonEx == 8883 && ServerProtocolConstants.SmDeleteButtonEx == 8884, "mobile SM values");
Check(ServerProtocolConstants.RunGateMax == 20 && ServerProtocolConstants.RunGateCode == 0xAA55AA55u && ServerProtocolConstants.RunGateCodeX == 0xAA9AAA9Au && ServerProtocolConstants.RunGateMessageCode == 0xAABBCCDDu, "RunGate values");

Console.WriteLine("Shared gateway protocol constants checks passed.");

static string FindRoot()
{
    for (DirectoryInfo? dir = new(Environment.CurrentDirectory); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "GameOfGeeM2", "Common", "Grobal2.pas"))) return dir.FullName;
    throw new DirectoryNotFoundException("Workspace root not found.");
}
