using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine.HeroPathFinding;

/// <summary>One queued TWaveCell with local map coordinates and its predecessor direction.</summary>
public readonly record struct HeroPathCandidate(int X, int Y, int Cost, int Direction);

/// <summary>Result of advancing one exact source wave layer.</summary>
public sealed record HeroPathWaveAdvance(
    IReadOnlyList<HeroPathCandidate> Finalized,
    IReadOnlyList<HeroPathCandidate> NextWave,
    int NextWaveMinimumCost,
    bool Stopped);

/// <summary>
/// Map/navigation contract needed to evaluate and finalize wave candidates. The caller retains
/// map ownership: IsVisited/MarkVisited must update the same distance map used to reconstruct paths.
/// </summary>
public interface IHeroPathTiePolicyHost
{
    bool SearchActive { get; }
    int GetCost(int x, int y, int direction);
    bool IsInside(int x, int y);
    bool IsVisited(int x, int y);

    /// <summary>
    /// Writes distance and direction for this candidate. Return true when it is the target;
    /// the original stops before expanding target neighbours.
    /// </summary>
    bool MarkVisited(HeroPathCandidate candidate);
}

/// <summary>
/// Exact selection/tie policy of PathFind_Hero.TPathMap.FillPathMap for a single TWave layer.
/// TWave.Add preserves append order, MinCost is the first minimum found, and equal-cost nodes
/// are finalized in insertion order. Neighbor enumeration uses directions 0..7 in order. The
/// pathfinder supplies all map geometry and navigability through IHeroPathTiePolicyHost.
/// </summary>
public static class HeroPathTiePolicy
{
    public const int MaxProcessedCandidatesPerWave = 1999;

    /// <summary>Direction decoding shared by wave expansion and predecessor reconstruction.</summary>
    public static int DirToDx(int direction) => direction switch
    {
        0 or 4 => 0,
        1 or 2 or 3 => 1,
        _ => -1
    };

    public static int DirToDy(int direction) => direction switch
    {
        2 or 6 => 0,
        3 or 4 or 5 => 1,
        _ => -1
    };

    /// <summary>Transforms a direction into its step offset; direction values outside 0..7 are masked as Delphi does in movement costs.</summary>
    public static (int Dx, int Dy) DirectionOffset(int direction)
    {
        int normalized = direction & 7;
        return (DirToDx(normalized), DirToDy(normalized));
    }

    /// <summary>
    /// Process candidates in supplied order exactly as TWave.Start/Next. Positive residual-cost
    /// candidates are appended to the next wave at their reduced cost. Zero-residual candidates
    /// claim a tile the first time they occur; later tied duplicates see the host's visited mark
    /// and are ignored. Newly discovered neighbours append immediately, preserving direction order.
    /// </summary>
    public static HeroPathWaveAdvance AdvanceWave(
        IReadOnlyList<HeroPathCandidate> oldWave,
        IHeroPathTiePolicyHost host)
    {
        ArgumentNullException.ThrowIfNull(oldWave);
        ArgumentNullException.ThrowIfNull(host);

        if (oldWave.Count == 0)
            return new HeroPathWaveAdvance(Array.Empty<HeroPathCandidate>(), Array.Empty<HeroPathCandidate>(), int.MaxValue, false);

        int minimumCost = int.MaxValue;
        for (int i = 0; i < oldWave.Count; i++)
            if (oldWave[i].Cost < minimumCost)
                minimumCost = oldWave[i].Cost;

        var finalized = new List<HeroPathCandidate>();
        var nextWave = new List<HeroPathCandidate>();
        int nextMinimumCost = int.MaxValue;
        int processed = 0;
        bool stopped = false;

        void AddNext(HeroPathCandidate candidate)
        {
            nextWave.Add(candidate);
            if (candidate.Cost < nextMinimumCost) nextMinimumCost = candidate.Cost;
        }

        for (int index = 0; index < oldWave.Count; index++)
        {
            if (++processed >= 2000 || !host.SearchActive)
            {
                stopped = true;
                break;
            }

            HeroPathCandidate node = oldWave[index];
            int remainingCost = unchecked(node.Cost - minimumCost);
            if (remainingCost > 0)
            {
                AddNext(node with { Cost = remainingCost });
                continue;
            }

            if (host.IsVisited(node.X, node.Y)) continue;

            finalized.Add(node);
            if (host.MarkVisited(node))
            {
                stopped = true;
                break;
            }

            for (int direction = 0; direction <= 7; direction++)
            {
                int x = node.X + DirToDx(direction);
                int y = node.Y + DirToDy(direction);

                // Preserve Delphi short-circuit order: ask the navigation cost first;
                // only non-blocked positions are checked against map bounds/visited state.
                int cost = host.GetCost(x, y, direction);
                if (cost >= 0 && host.IsInside(x, y) && !host.IsVisited(x, y))
                    AddNext(new HeroPathCandidate(x, y, cost, direction));
            }
        }

        return new HeroPathWaveAdvance(finalized, nextWave, nextMinimumCost, stopped);
    }
}
