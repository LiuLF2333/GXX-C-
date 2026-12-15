namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Numeric server-side gameplay constants shared by ObjDummy and its base
/// actor hierarchy. Values are copied from Common/Grobal2.pas and
/// M2Engine/M2Share.pas, preserving the Delphi wire/state ordinals.
/// </summary>
public partial class TBaseObject
{
    public const int CLIENT_VERSION_NUMBER = 120040918;
    public const int CUSTOM_MAGIC_START_ID = 1000;
    public const int CUSTOM_MAGIC_COUNT = 300;

    public const byte DR_UP = 0;
    public const byte DR_UPRIGHT = 1;
    public const byte DR_RIGHT = 2;
    public const byte DR_DOWNRIGHT = 3;
    public const byte DR_DOWN = 4;
    public const byte DR_DOWNLEFT = 5;
    public const byte DR_LEFT = 6;
    public const byte DR_UPLEFT = 7;

    public const int HAM_GUILD = 5;
    public const int RC_PLAYOBJECT = 0;
    public const int RC_NPC = 10;
    public const int RC_ARCHERGUARD = 112;
    public const int RC_ANIMAL = 50;

    public const int RM_WALK = 20002;
    public const int RM_RUN = 20004;

    public const int SKILL_FIRESWORD = 26;
    public const int SKILL_MOOTEBO = 27;
    public const int SKILL_GROUPDEDING = 39;
    public const int SKILL_42 = 42;
    public const int SKILL_56 = 56;
    public const int SKILL_66 = 66;
    public const int SKILL_75 = 75;
    public const int SKILL_113 = 113;
    public const int SKILL_114 = 114;
    public const int SKILL_115 = 115;

    public const int ET_FIRE = 5;
}
