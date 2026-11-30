using System;
using System.Collections.Generic;

namespace DpsInServerBar.Tracking;

/// <summary>
/// Reaper errors beyond the combos and the buffs run out unused. Pure logic, no game access.
/// <list type="bullet">
/// <item>Gibbet and Gallows (and their Executioner versions) each enhance the other: using the one not enhanced while
/// the other is wastes the bonus. Same for Void Reaping and Cross Reaping under Enshroud.</item>
/// <item>Blood Stalk, Grim Swathe and the Unveiled actions bring Soul Reaver back to 1 stack: used while Soul Reaver
/// is up, its stacks are lost.</item>
/// <item>Arcane Circle: Bloodsown Circle must bring at least one stack of Immortal Sacrifice, else the burst (Plentiful
/// Harvest) is lost.</item>
/// <item>Enshroud (level 90): Communio is for the last stack of Lemure Shroud. Used with more left, the reapings left
/// are lost; Enshroud ended by spending every stack without Communio loses Communio.</item>
/// </list>
/// </summary>
public sealed class ReaperRules
{
    public const uint JobId = 39;
    public const uint ShadowOfDeath = 24378, WhorlOfDeath = 24379;
    public const uint Gibbet = 24382, Gallows = 24383, Guillotine = 24384, PlentifulHarvest = 24385;
    public const uint BloodStalk = 24389, UnveiledGibbet = 24390, UnveiledGallows = 24391, GrimSwathe = 24392;
    public const uint VoidReaping = 24395, CrossReaping = 24396, Communio = 24398, ArcaneCircle = 24405;
    public const uint Sacrificium = 36969, ExecutionersGibbet = 36970, ExecutionersGallows = 36971, ExecutionersGuillotine = 36972;
    public const uint Perfectio = 36973;

    public const ushort DeathsDesign = 2586, SoulReaver = 2587, Executioner = 3858;
    public const ushort ImmortalSacrifice = 2592, Enshrouded = 2593;
    public const int CommunioLevel = 90;
    public const ushort EnhancedGibbet = 2588, EnhancedGallows = 2589, EnhancedVoidReaping = 2590, EnhancedCrossReaping = 2591;
    private const ushort BloodsownCircle = 2972, BloodsownCircleOld = 2601;

    // After Bloodsown Circle ends, a little time for the last stack of Immortal Sacrifice to show.
    private const double CircleGrace = 1.5;

    private int soulReaverStacks;
    private bool enhancedGibbet, enhancedGallows, enhancedVoid, enhancedCross;
    private bool bloodsown;
    private int immortalStacks;
    private double? circleStart;
    private double? circleEnd;
    private int circleStartStacks;
    private bool circleGained;
    private bool deadInCircle;
    private int lemure;
    private bool enshrouded;
    private float enshroudLeft;
    private bool communioUsed;
    private double? enshroudEnd;
    private bool enshroudExpired;
    private bool deadInEnshroud;
    private int level;

    // After Enshroud ends, a little time for Communio's hit to show (it ends Enshroud).
    private const double EnshroudGrace = 1.0;

    /// <summary>The action not enhanced was used: time, the action used, the enhanced one that should have been.</summary>
    public event Action<double, uint, uint>? WrongVersion;

    /// <summary>Soul Reaver brought back to 1 stack: time, the action, the stacks it had.</summary>
    public event Action<double, uint, int>? SoulReaverOverwritten;

    /// <summary>Arcane Circle ended without a stack of Immortal Sacrifice (time it was used).</summary>
    public event Action<double>? CircleWasted;

    /// <summary>Communio used with stacks of Lemure Shroud left: time, the stacks lost.</summary>
    public event Action<double, int>? CommunioEarly;

    /// <summary>Enshroud ended (its stacks spent) without Communio (time it ended).</summary>
    public event Action<double>? CommunioMissed;

    /// <summary>Every frame in combat: your statuses (id, time left, param), your level, Lemure Shroud (job gauge),
    /// whether you are dead.</summary>
    public void Update(IReadOnlyList<(ushort Id, float Remaining, int Param)> statuses, int level, int lemure, bool dead, double now)
    {
        this.level = level;
        this.lemure = lemure;
        UpdateEnshroud(statuses, dead, now);

        soulReaverStacks = 0;
        enhancedGibbet = enhancedGallows = enhancedVoid = enhancedCross = false;
        var wasBloodsown = bloodsown;
        bloodsown = false;
        immortalStacks = 0;
        foreach (var (id, _, param) in statuses)
        {
            switch (id)
            {
                case SoulReaver: soulReaverStacks = Math.Max(1, param); break;
                case EnhancedGibbet: enhancedGibbet = true; break;
                case EnhancedGallows: enhancedGallows = true; break;
                case EnhancedVoidReaping: enhancedVoid = true; break;
                case EnhancedCrossReaping: enhancedCross = true; break;
                case BloodsownCircle or BloodsownCircleOld: bloodsown = true; break;
                case ImmortalSacrifice: immortalStacks = Math.Max(1, param); break;
            }
        }

        if (bloodsown && !wasBloodsown)
        {
            circleStart = now;
            circleEnd = null;
            circleStartStacks = immortalStacks;
            circleGained = false;
            deadInCircle = false;
        }

        if (circleStart is null)
            return;

        deadInCircle |= dead;
        circleGained |= immortalStacks > circleStartStacks;
        if (!bloodsown && circleEnd is null)
            circleEnd = now;
        if (circleEnd is { } end && now - end >= CircleGrace)
        {
            if (!circleGained && !deadInCircle)
                CircleWasted?.Invoke(circleStart.Value);
            circleStart = circleEnd = null;
        }
    }

    private void UpdateEnshroud(IReadOnlyList<(ushort Id, float Remaining, int Param)> statuses, bool dead, double now)
    {
        var up = false;
        var left = 0f;
        foreach (var (id, remaining, _) in statuses)
        {
            if (id == Enshrouded)
            {
                up = true;
                left = remaining;
            }
        }

        if (up && !enshrouded)
        {
            communioUsed = false;
            deadInEnshroud = false;
            enshroudEnd = null;
        }
        else if (!up && enshrouded)
        {
            enshroudEnd = now;
            enshroudExpired = enshroudLeft <= 1.0f; // run out: counted with the buffs run out unused
        }

        deadInEnshroud |= dead;
        enshrouded = up;
        if (up)
            enshroudLeft = left;

        if (enshroudEnd is { } end && now - end >= EnshroudGrace)
        {
            if (!communioUsed && !enshroudExpired && !deadInEnshroud && level >= CommunioLevel)
                CommunioMissed?.Invoke(end);
            enshroudEnd = null;
        }
    }

    /// <summary>One of your actions landed (judged on the statuses of the frame before it).</summary>
    public void OnAction(uint actionId, double now)
    {
        if (actionId == Communio)
        {
            communioUsed = true;
            if (lemure > 1)
                CommunioEarly?.Invoke(now, lemure - 1);
        }

        switch (actionId)
        {
            case Gibbet or ExecutionersGibbet when enhancedGallows && !enhancedGibbet:
                WrongVersion?.Invoke(now, actionId, actionId == Gibbet ? Gallows : ExecutionersGallows);
                break;
            case Gallows or ExecutionersGallows when enhancedGibbet && !enhancedGallows:
                WrongVersion?.Invoke(now, actionId, actionId == Gallows ? Gibbet : ExecutionersGibbet);
                break;
            case VoidReaping when enhancedCross && !enhancedVoid:
                WrongVersion?.Invoke(now, actionId, CrossReaping);
                break;
            case CrossReaping when enhancedVoid && !enhancedCross:
                WrongVersion?.Invoke(now, actionId, VoidReaping);
                break;
            case BloodStalk or GrimSwathe or UnveiledGibbet or UnveiledGallows when soulReaverStacks > 0:
                SoulReaverOverwritten?.Invoke(now, actionId, soulReaverStacks);
                break;
        }
    }

    /// <summary>A new fight.</summary>
    public void Reset()
    {
        soulReaverStacks = immortalStacks = 0;
        enhancedGibbet = enhancedGallows = enhancedVoid = enhancedCross = bloodsown = false;
        circleStart = circleEnd = null;
        lemure = 0;
        enshrouded = communioUsed = false;
        enshroudEnd = null;
    }
}
