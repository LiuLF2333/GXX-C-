namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Protocol identifiers shared by the gateway processes.  These values are
/// declared once here from Common/Grobal2.pas so LoginGate and SelGate cannot
/// silently drift when one project updates a local copy.
/// </summary>
public static class ServerProtocolConstants
{
    public const ushort CgmData = 1;
    public const ushort CgmCompressedData = 2;
    public const ushort CgmActive = 3;

    public const ushort CmSelectServer = 104;
    public const ushort CmQueryCharacter = 100;
    public const ushort CmNewCharacter = 101;
    public const ushort CmDeleteCharacter = 102;
    public const ushort CmSelectCharacter = 103;
    public const ushort CmQueryDeletedCharacter = 105;
    public const ushort CmIdPassword = 2001;
    public const ushort CmAddNewUser = 2002;
    public const ushort CmChangePassword = 2003;
    public const ushort CmUpdateUser = 2004;
    public const ushort CmCheckRandomCode = 2006;
    public const ushort CmChangeRandomCode = 3014;
    public const ushort CmSetL2Password = 2007;
    public const ushort CmCheckL2Password = 2008;
    public const ushort CmGetVerificationCode = 2009;
    public const ushort CmGetBackPassword = 2010;
    public const ushort CmPhoneLogin = 2011;
    public const ushort CmRealName = 2012;
    public const ushort CmGetPasswordBackPhone = 2013;
    public const ushort CmGetPasswordBack = 2014;
    public const ushort CmChangePhone = 2015;
    public const ushort CmChangePasswordNew = 2016;
    public const ushort CmCreateAccount = 2017;
    public const ushort CmBindPhone = 2018;
    public const ushort CmQuickLogin = 2019;
    public const ushort CmRunGateSendFilterMessage = 174;
    public const ushort CmRunGateHeartbeat = 500;
    public const ushort CmMachineId = 5001;

    public const ushort SmOutOfConnection = 528;
    public const ushort SmH5FuncButton = 8882;
    public const ushort SmAddButtonEx = 8883;
    public const ushort SmDeleteButtonEx = 8884;
    public const ushort SmServerClose = 10011;

    public const int RunGateMax = 20;
    public const uint RunGateCode = 0xAA55AA55u;
    public const uint RunGateCodeX = 0xAA9AAA9Au;
    public const uint RunGateMessageCode = 0xAABBCCDDu;
}
