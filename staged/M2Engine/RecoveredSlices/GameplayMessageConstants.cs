namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Message identifiers shared by server TDummyObject and client CustomActor.
/// Values are anchored in Common/Grobal2.pas and must remain wire-compatible.
/// </summary>
public static class GameplayMessageConstants
{
    public const int SmRush = 6;
    public const int SmBackstep = 9;
    public const int SmTurn = 10;
    public const int SmWalk = 11;
    public const int SmHit = 14;
    public const int SmLightingEx = 18;
    public const int SmDigUp = 20;
    public const int SmDigDown = 21;
    public const int SmStruck = 31;
    public const int SmDeath = 32;
    public const int SmSkeleton = 33;
    public const int SmNowDeath = 34;
    public const int SmAttack01 = 8946;
    public const int SmAttack02 = SmAttack01 + 1;
    public const int SmAttack03 = SmAttack01 + 2;
    public const int SmAttack04 = SmAttack01 + 3;
    public const int SmAttack05 = SmAttack01 + 4;
    public const int SmAttack06 = SmAttack01 + 5;

    public static bool IsCustomAttack(int id) => id >= SmAttack01 && id <= SmAttack06;
    public static bool IsMovement(int id) => id is SmTurn or SmWalk or SmRush or SmBackstep;
    public static int CustomAttackIndex(int id) => IsCustomAttack(id) ? id - SmAttack01 : -1;
}
