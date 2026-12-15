namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Action-table entry fields used by TActor.CalcActorFrame.</summary>
public readonly record struct ActorFrameDescriptor(int Start, int FrameCount, int Skip, uint FrameTime);

/// <summary>Descriptor slots referenced by the ordinary-race branch in Actor.pas.</summary>
public enum ActorFrameActionKind
{
    Stand,
    Walk,
    Attack,
    Struck,
    Die,
    Death
}

/// <summary>
/// Host-provided action data for the current actor. The Delphi actor gets these records
/// from GetRaceByPM; this boundary supplies the same values without importing that table.
/// </summary>
public interface IActorFrameActionRuntime
{
    ActorFrameDescriptor GetAction(ActorFrameActionKind kind);
    uint StruckFrameTime { get; }
}

public readonly record struct ActorFrameInterval(int StartFrame, int EndFrame, uint FrameTime)
{
    public bool Contains(int frame) => frame >= StartFrame && frame <= EndFrame;
}

/// <summary>
/// Pure ordinary-race action/frame interval policy recovered from TActor.CalcActorFrame
/// and its tick gate in TActor.Run. Custom-monster and NPC subclasses select frames in
/// separate Delphi branches and are intentionally outside this policy.
/// </summary>
public static class ActorFramePolicy
{
    // Source constants from ClientActorConstants in the staged TActor port / Actor.pas.
    public const int Turn = 10;
    public const int Walk = 11;
    public const int Rush = 6;
    public const int RushKung = 7;
    public const int Backstep = 9;
    public const int LightingEx = 18;
    public const int Hit = 14;
    public const int Struck = 15;
    public const int Death = 16;
    public const int NowDeath = 17;
    public const int Skeleton = 33;

    /// <summary>
    /// Resolves the ordinary actor's inclusive frame bounds. False means the action is
    /// not handled by the source switch; in that case the output is default and no runtime
    /// descriptor is requested. Arithmetic is unchecked to match Delphi's 32-bit Integer.
    /// </summary>
    public static bool TryResolve(int actionId, int direction, IActorFrameActionRuntime runtime,
        out ActorFrameInterval interval)
    {
        ArgumentNullException.ThrowIfNull(runtime);

        ActorFrameActionKind kind;
        switch (actionId)
        {
            case Turn:
                kind = ActorFrameActionKind.Stand;
                break;
            case Walk:
            case Rush:
            case RushKung:
            case Backstep:
                kind = ActorFrameActionKind.Walk;
                break;
            case LightingEx:
            case Hit:
                kind = ActorFrameActionKind.Attack;
                break;
            case Struck:
                kind = ActorFrameActionKind.Struck;
                break;
            case Death:
            case NowDeath:
                kind = ActorFrameActionKind.Die;
                break;
            case Skeleton:
                kind = ActorFrameActionKind.Death;
                break;
            default:
                interval = default;
                return false;
        }

        ActorFrameDescriptor action = runtime.GetAction(kind);
        uint frameTime = actionId == Struck ? runtime.StruckFrameTime : action.FrameTime;
        unchecked
        {
            int start = actionId switch
            {
                Death => action.Start + direction * (action.FrameCount + action.Skip) + action.FrameCount - 1,
                Skeleton => action.Start + direction,
                _ => action.Start + direction * (action.FrameCount + action.Skip)
            };
            int end = actionId switch
            {
                Death => start,
                _ => start + action.FrameCount - 1
            };
            interval = new ActorFrameInterval(start, end, frameTime);
        }

        return true;
    }

    /// <summary>
    /// TActor.Run advances only when DWORD tick subtraction is strictly greater than
    /// the frame interval. Unsigned subtraction preserves TimeGetTime wraparound.
    /// </summary>
    public static bool IsFrameIntervalElapsed(uint now, uint startTick, uint frameTime) =>
        unchecked(now - startTick) > frameTime;
}
