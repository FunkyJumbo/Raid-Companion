using System;
using System.Collections.Generic;

namespace DpsInServerBar.Tracking;

/// <summary>
/// Errors with role actions. Pure logic, no game access.
/// <list type="bullet">
/// <item>Melee: True North ending with no positional landed under it (it was for nothing).</item>
/// <item>Melee and physical ranged: Second Wind used at full HP.</item>
/// </list>
/// </summary>
public sealed class RoleRules
{
    public const uint TrueNorth = 7546, SecondWind = 7541;
    public const ushort TrueNorthStatus = 1250;

    // Pugilist, Lancer, Rogue and their jobs, Samurai, Reaper, Viper; Archer, Bard, Machinist, Dancer.
    private static readonly HashSet<uint> Melee = [2, 4, 29, 20, 22, 30, 34, 39, 41];
    private static readonly HashSet<uint> PhysicalRanged = [5, 23, 31, 38];

    // A positional landing just after True North fell off was still under it (the hit shows a little after the press).
    private const double Grace = 0.8;

    private bool melee;
    private bool physical;
    private bool trueNorthUp;
    private double trueNorthStart;
    private double? trueNorthEnd;
    private double lastPositional = double.MinValue;
    private bool fullHp;

    /// <summary>True North ended with no positional under it (time it was put up).</summary>
    public event Action<double>? TrueNorthWasted;

    /// <summary>Second Wind used at full HP (time).</summary>
    public event Action<double>? SecondWindAtFullHp;

    public void SetJob(uint job)
    {
        melee = Melee.Contains(job);
        physical = melee || PhysicalRanged.Contains(job);
        Reset();
    }

    /// <summary>Whether the current job has rules here.</summary>
    public bool Active => physical;

    /// <summary>Every frame in combat: True North on you, your HP, whether you are dead.</summary>
    public void Update(bool trueNorth, uint hp, uint maxHp, bool dead, double now)
    {
        fullHp = maxHp > 0 && hp >= maxHp;
        if (!melee)
            return;

        if (trueNorth && !trueNorthUp)
        {
            trueNorthStart = now;
            trueNorthEnd = null;
        }
        else if (!trueNorth && trueNorthUp)
        {
            trueNorthEnd = dead ? null : now;
        }

        trueNorthUp = trueNorth;
        if (trueNorthEnd is { } end && now - end >= Grace)
        {
            if (lastPositional < trueNorthStart || lastPositional > end + Grace)
                TrueNorthWasted?.Invoke(trueNorthStart);
            trueNorthEnd = null;
        }
    }

    /// <summary>One of your actions landed (judged on your HP of the frame before it).</summary>
    public void OnAction(uint actionId, double now)
    {
        if (melee && PositionalTracker.IsPositional(actionId))
            lastPositional = now;
        if (physical && actionId == SecondWind && fullHp)
            SecondWindAtFullHp?.Invoke(now);
    }

    /// <summary>A new fight.</summary>
    public void Reset()
    {
        trueNorthUp = false;
        trueNorthEnd = null;
        lastPositional = double.MinValue;
    }
}
