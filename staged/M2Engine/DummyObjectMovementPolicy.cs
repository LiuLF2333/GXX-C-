namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Direction helpers for the staged dummy-object behavior.</summary>
public static class DummyObjectMovementPolicy
{
    /// <summary>Returns the preceding direction in the eight-direction clockwise sequence.</summary>
    public static byte NextCounterClockwiseDirection(byte direction) =>
        (byte)((direction + 7) % 8);
}
