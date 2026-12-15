namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Missing shared ordinals referenced by the ObjDummy combat slice. Values are
/// copied from Common/Grobal2.pas; existing race, direction, and skill values
/// remain in M2GameplayConstants.cs / M2Share.cs.
/// </summary>
public partial class TBaseObject
{
    // Common/Grobal2.pas, JOB_WARR/JOB_WIZARD/JOB_TAOS (lines 69-71).
    public const int JOB_WARR = 0;
    public const int JOB_WIZARD = 1;
    public const int JOB_TAOS = 2;

    // Common/Grobal2.pas, attack mode ordinals (lines 158-165).
    public const int HAM_ALL = 0;
    public const int HAM_PEACE = 1;
    public const int HAM_DEAR = 2;
    public const int HAM_MASTER = 3;
    public const int HAM_GROUP = 4;
    public const int HAM_PKATTACK = 6;
    public const int HAM_NATION = 7;
}
