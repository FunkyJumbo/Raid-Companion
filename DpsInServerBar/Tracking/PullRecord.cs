using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using DpsInServerBar.Combat;
using DpsInServerBar.Native;

namespace DpsInServerBar.Tracking;

public enum PullOutcome
{
    Unknown,
    Kill,
    Wipe,
}

/// <summary>An ultimate phase (1-based) and when it started, in seconds from the pull start.</summary>
public sealed record PhaseStart(int Number, double AtSeconds);

/// <summary>A finished pull, as stored in the history file.</summary>
public sealed class PullRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime StartUtc { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Zone { get; set; } = string.Empty;
    public uint TerritoryId { get; set; }
    public double DurationSeconds { get; set; }
    public PullOutcome Outcome { get; set; }

    public string Job { get; set; } = string.Empty;
    public double YourDps { get; set; }

    /// <summary>Null when rDPS was not available for this pull.</summary>
    public double? YourRdps { get; set; }

    /// <summary>GCD uptime (0-1), null for pulls recorded before it existed.</summary>
    public double? Uptime { get; set; }

    public double UptimeLostSeconds { get; set; }

    /// <summary>Where the lost GCD time went (clipping, late, no GCD, dead); null for older pulls.</summary>
    public GcdAnalysis? Gcd { get; set; }

    /// <summary>Mechanics failed by the party (penalty debuffs), oldest first.</summary>
    public List<MechanicMistake> Mistakes { get; set; } = [];

    /// <summary>Deaths of the whole party and their cause, oldest first.</summary>
    public List<PartyDeath> PartyDeaths { get; set; } = [];

    /// <summary>Job gauge lost to overcapping, per gauge that overcapped.</summary>
    public List<GaugeWaste> GaugeWaste { get; set; } = [];

    /// <summary>Gauge and charges left unused when the pull ended; null for older pulls.</summary>
    public List<LeftoverResource>? Leftovers { get; set; }

    /// <summary>Your positional actions and whether each positional landed, oldest first.</summary>
    public List<PositionalUse> Positionals { get; set; } = [];

    /// <summary>Your combo errors, oldest first.</summary>
    public List<ComboMistake> ComboMistakes { get; set; } = [];

    /// <summary>Skills of your column of the mitigation plan not used in time; null when no plan checked you.</summary>
    public List<PlanMiss>? PlanMisses { get; set; }

    /// <summary>Every check of your column of the mitigation plan (used in time or not); null when no plan checked you.</summary>
    public List<PlanMiss>? PlanChecks { get; set; }

    /// <summary>The checks of the plan: all of them, or for older pulls the misses only.</summary>
    [JsonIgnore] public List<PlanMiss>? PlanResults => PlanChecks ?? PlanMisses;

    /// <summary>Your actions in the pull (and in the 30 s before it, negative times), oldest first; empty for older pulls.</summary>
    public List<RotationUse> Rotation { get; set; } = [];

    /// <summary>The mitigation plan you were checked against.</summary>
    public string PlanName { get; set; } = string.Empty;

    /// <summary>Uptime of each of your DoTs on the boss.</summary>
    public List<DotUptime> DotUptimes { get; set; } = [];

    /// <summary>The boss moving from one tank to another, oldest first.</summary>
    public List<TankSwap> TankSwaps { get; set; } = [];

    /// <summary>Healing and overheal of each party member who healed.</summary>
    public List<HealerOverheal> Overheal { get; set; } = [];

    /// <summary>Mitigations and defensive buffs used by the party.</summary>
    public List<MitigationUse> Mitigations { get; set; } = [];

    /// <summary>Casts started by enemies during the pull (empty for pulls recorded before it existed).</summary>
    public List<BossCast> BossCasts { get; set; } = [];

    /// <summary>Debuffs put on party members during the pull, with when they were applied and ran out.</summary>
    public List<DebuffSpan> Debuffs { get; set; } = [];

    /// <summary>Uptime of each ultimate phase reached in this pull.</summary>
    public List<PhaseUptime> PhaseUptimes { get; set; } = [];

    /// <summary>In an ultimate, when each phase reached started; empty elsewhere and for older pulls.</summary>
    public List<PhaseStart> PhaseStarts { get; set; } = [];

    /// <summary>
    /// <see cref="PhaseUptimes"/> without the bogus entries of older versions: for a fraction of a second after the pull
    /// started, the phase reached in the previous pull was still counted.
    /// </summary>
    [JsonIgnore]
    public IEnumerable<PhaseUptime> ReachedPhases => PhaseUptimes.Where(p => p.Number == 1 || p.AvailableSeconds >= 0.3);

    /// <summary>Seconds (0-1) an enemy was targetable, then seconds your GCD was rolling, for each second of the pull.</summary>
    public float[] UptimeAvailableBySecond { get; set; } = [];

    public float[] UptimeActiveBySecond { get; set; } = [];

    /// <summary>Boss HP left (0-1) when the pull ended, null for older pulls or when no boss was seen.</summary>
    public double? BossHpLeft { get; set; }

    /// <summary>In an ultimate, time spent in the phase reached when the pull ended; null elsewhere and for older pulls.</summary>
    public double? PhaseSeconds { get; set; }

    /// <summary>Left out of the progression view (another group, a test pull...), by the player.</summary>
    public bool ExcludedFromProgression { get; set; }

    /// <summary>The entry into the duty the pull was played in (pulls of one entry share it), null for older pulls.</summary>
    public Guid? InstanceRun { get; set; }

    public string BossName { get; set; } = string.Empty;

    /// <summary>A pull on trash mobs in a dungeon, not on a boss: hidden from the history, summed up under the next boss.</summary>
    public bool Trash { get; set; }

    /// <summary>The last cast an enemy started before the pull ended: how far into the fight it went.</summary>
    public string LastBossCast { get; set; } = string.Empty;

    /// <summary>Action id of <see cref="LastBossCast"/>, 0 for older pulls.</summary>
    public uint LastBossCastId { get; set; }

    /// <summary><see cref="LastBossCast"/> in the plugin language (as saved for older pulls).</summary>
    [JsonIgnore] public string LastBossCastText => UI.GameNames.Action(LastBossCastId, LastBossCast);

    public double PartyDps { get; set; }
    public int Rank { get; set; }

    /// <summary>Your rank by rDPS (0 when unknown).</summary>
    public int RdpsRank { get; set; }
    public int PartySize { get; set; }
    public int Deaths { get; set; }

    /// <summary>What killed you last in this pull, e.g. "Hydrothermal Missile (Living Liquid, 98,432)".</summary>
    public string KilledBy { get; set; } = string.Empty;

    public List<PullCombatant> Combatants { get; set; } = [];

    /// <summary>Cumulative damage at each whole second of the pull (index = second).</summary>
    public double[] YourDamageTimeline { get; set; } = [];

    /// <inheritdoc cref="YourDamageTimeline"/>
    public double[] PartyDamageTimeline { get; set; } = [];

    /// <summary>
    /// The rDPS at each whole second times the seconds elapsed: as cumulative as the damage timelines, for the same
    /// curves (empty without rDPS, and for pulls recorded before it was kept).
    /// </summary>
    public double[] YourRdpsTimeline { get; set; } = [];

    /// <inheritdoc cref="YourRdpsTimeline"/>
    public double[] PartyRdpsTimeline { get; set; } = [];
}

public sealed class PullCombatant
{
    public string Name { get; set; } = string.Empty;
    public string Job { get; set; } = string.Empty;
    public double Dps { get; set; }
    public double? Rdps { get; set; }

    /// <summary>Live diagnostic only, not saved in the history.</summary>
    [JsonIgnore]
    public RdpsDetail? Breakdown { get; set; }
    public double DamagePercent { get; set; }
    public double CritPercent { get; set; }
    public double DirectHitPercent { get; set; }

    /// <summary>Share of hits both critical and direct, null for pulls recorded before it was kept.</summary>
    public double? CritDirectHitPercent { get; set; }
    public int Deaths { get; set; }
    public bool IsYou { get; set; }
}
