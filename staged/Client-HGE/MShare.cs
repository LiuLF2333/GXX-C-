using System.Text;

namespace GameOfGeeM2.CSharp.Client;

/// <summary>Sink for the WM_COPYDATA notification used by the legacy client.</summary>
public interface IGameCenterCopyDataHost
{
    /// <param name="destinationHandle">The GameCenter/login window handle stored in dwData.</param>
    /// <param name="wParam">MAKEWPARAM(0, identifier), matching MakeLong(Word(0), wIdent).</param>
    /// <param name="dwData">The same destination handle carried in COPYDATASTRUCT.dwData.</param>
    /// <param name="ansiPayloadWithTerminator">ANSI message bytes followed by one NUL byte.</param>
    void SendCopyData(ulong destinationHandle, uint wParam, ulong dwData,
        ReadOnlyMemory<byte> ansiPayloadWithTerminator);
}

/// <summary>
/// Pure utility slice from Client-HGE/MShare.pas: map/actor coordinate conversion,
/// screen scaling, DWORD tick differences, optional integer obfuscation, and the
/// GameCenter WM_COPYDATA payload boundary. The unit's runtime globals, rendering
/// helpers, collections, resource caches, audio state, and game configuration are omitted.
/// </summary>
public static class MShareUtilities
{
    public const int UnitX = 48;
    public const int UnitY = 32;
    public const int HalfX = 24;
    public const int HalfY = 16;
    public const int LogicalMapUnit = 40;

    /// <summary>Returns the original Delphi actor-to-map result using 32-bit unchecked multiplication and truncating division.</summary>
    public static (int X, int Y) ActorXYToMapXY(int actorX, int actorY) =>
        (unchecked(actorX * UnitX) / UnitY, actorY);

    /// <summary>Returns the original Delphi map-to-actor result using integer division.</summary>
    public static (int X, int Y) MapXYToActorXY(int mapX, int mapY) =>
        (unchecked(mapX * UnitY) / UnitX, mapY);

    /// <summary>Matches Delphi Round (nearest, ties to even) used by MapToScreen.</summary>
    public static int MapToScreen(int mapExtent, int screenExtent, int mapCoordinate)
    {
        if (mapExtent == 0) throw new DivideByZeroException();
        int product = unchecked(screenExtent * mapCoordinate);
        return RoundDelphi((double)product / mapExtent);
    }

    /// <summary>Matches Delphi Round (nearest, ties to even) used by ScreenToMap.</summary>
    public static int ScreenToMap(int mapExtent, int screenExtent, int screenCoordinate)
    {
        if (screenExtent == 0) throw new DivideByZeroException();
        int product = unchecked(mapExtent * screenCoordinate);
        return RoundDelphi((double)product / screenExtent);
    }

    /// <summary>
    /// Delphi's source helper intentionally computes High(Cardinal)-start+end on
    /// wrap, omitting the usual +1. Preserve that observable off-by-one behavior.
    /// </summary>
    public static uint TickDiff(uint tickStart, uint tickEnd) =>
        tickEnd >= tickStart ? tickEnd - tickStart : unchecked(uint.MaxValue - tickStart + tickEnd);

    /// <summary>Implements Makecode_T; when ENCRYPOINT is disabled Delphi returns the value unchanged.</summary>
    public static int MakeCode(int value, bool encryptionPointEnabled, Func<int>? nextRandom = null)
    {
        if (!encryptionPointEnabled) return value;
        ArgumentNullException.ThrowIfNull(nextRandom);
        int salt = nextRandom();
        if (salt is < 1 or > 8) throw new ArgumentOutOfRangeException(nameof(nextRandom), "The source chooses Random(8)+1.");
        return unchecked(((value ^ salt) * 10) + salt);
    }

    /// <summary>Implements Cutecode_T with Delphi signed div/mod behavior.</summary>
    public static int Cutecode(int value, bool encryptionPointEnabled)
    {
        if (!encryptionPointEnabled) return value;
        int salt = value % 10;
        return unchecked((value / 10) ^ salt);
    }

    /// <summary>
    /// Sends the message using the Delphi WM_COPYDATA fields. The caller supplies the
    /// process ANSI encoding because Encoding.Default does not represent Delphi's active
    /// Windows ANSI code page consistently across .NET runtimes.
    /// </summary>
    public static void SendGameCenterMessage(ushort identifier, string message, ulong destinationHandle,
        Encoding ansiEncoding, IGameCenterCopyDataHost host)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(ansiEncoding);
        ArgumentNullException.ThrowIfNull(host);
        byte[] encoded = ansiEncoding.GetBytes(message);
        byte[] terminated = new byte[encoded.Length + 1];
        encoded.CopyTo(terminated, 0);
        uint wParam = (uint)identifier << 16;
        host.SendCopyData(destinationHandle, wParam, destinationHandle, terminated);
    }

    private static int RoundDelphi(double value)
    {
        double rounded = Math.Round(value, MidpointRounding.ToEven);
        if (rounded is > int.MaxValue or < int.MinValue || double.IsNaN(rounded))
            throw new OverflowException("Delphi Round result is outside Integer range.");
        return (int)rounded;
    }
}
