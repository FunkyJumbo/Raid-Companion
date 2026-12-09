using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace DpsInServerBar.Tracking;

/// <summary>Gauge lost to overcapping in a pull, for one resource.</summary>
/// <param name="Resource">Gauge name, e.g. "Blood".</param>
/// <param name="Wasted">Amount lost, in the gauge's units (stacks for stack gauges).</param>
/// <param name="Count">Number of times it overcapped.</param>
/// <param name="Actions">Actions that overcapped, most first, e.g. "Souleater ×2"; empty for time-based gauges.</param>
public sealed record GaugeWaste(string Resource, int Max, double Wasted, int Count, string Actions);

/// <summary>What kind of resource was left unused when the fight ended.</summary>
public enum LeftoverKind
{
    Gauge,
    Charges,
    Proc,
    Cooldown,
}

/// <summary>A resource left unused when the fight ended: some gauge, charges of an action, a proc still up, a cooldown ready.</summary>
/// <param name="Resource">Gauge name, e.g. "Blood"; empty for the others.</param>
/// <param name="ActionId">The action (charges, cooldown) or the action shown for the proc; 0 for a gauge.</param>
/// <param name="Value">Gauge or charges left, a proc's stacks (0 without stacks), 1 for a cooldown.</param>
/// <param name="StatusId">The proc's status, 0 for the others.</param>
public sealed record LeftoverResource(LeftoverKind Kind, string Resource, uint ActionId, int Value, int Max, ushort StatusId = 0);

/// <summary>
/// Measures the job gauge you lose by overcapping. Gauges filled by actions: the gain of each action is learned
/// from what it gave while the gauge had room (the most frequent gain), then an action used with the gauge too
/// full for that gain counts the overflow as wasted. Gauges filled over time (lilies, Addersgall, Polyglot): the
/// time spent full, in units of their refill time. Monk chakra (opened by critical weaponskills): a weaponskill that
/// crit (or any under Meditative Brotherhood) with the chakra full and none opening. Game thread only.
/// </summary>
public sealed class GaugeTracker
{
    // A gauge change this long after an action is still that action's.
    private static readonly TimeSpan AttributionWindow = TimeSpan.FromSeconds(1.0);

    private readonly IJobGauges gauges;
    private readonly IObjectTable objectTable;
    private readonly CombatClock combat;
    private readonly IDataManager dataManager;

    // Gains learned per job, gauge and action (kept for the session): every gain seen.
    private readonly Dictionary<(string Job, string Resource, uint Action), List<int>> learned = new();

    private readonly Dictionary<string, ResourceState> states = new();
    private string job = string.Empty;
    private DateTime lastFrameUtc;
    private int revision;
    private int publishedRevision = -1;
    private IReadOnlyList<GaugeWaste> published = [];

    // Actions used in the fight (for their charges left), and what was left the last time it was read in combat.
    private readonly HashSet<uint> usedActions = [];
    private readonly Dictionary<uint, ushort> maxCharges = new();
    private readonly Dictionary<uint, bool> longCooldowns = new();
    private List<LeftoverResource> leftovers = [];
    private DateTime leftoversReadUtc;

    public GaugeTracker(IJobGauges gauges, IObjectTable objectTable, CombatClock combat, IDataManager dataManager)
    {
        this.gauges = gauges;
        this.objectTable = objectTable;
        this.combat = combat;
        this.dataManager = dataManager;
    }

    /// <summary>Gauge lost in the fight in progress, or in the last one: only the gauges that overcapped.</summary>
    public IReadOnlyList<GaugeWaste> Current
    {
        get
        {
            if (publishedRevision != revision)
            {
                publishedRevision = revision;
                published = states.Values.Where(s => s.Wasted > 0)
                                  .Select(s => new GaugeWaste(s.Def.Name, s.Def.Max, s.Wasted, s.Count,
                                                               string.Join(", ", s.ByAction.OrderByDescending(a => a.Value)
                                                                                  .Select(a => a.Value > 1 ? $"{ActionName(a.Key)} ×{a.Value}" : ActionName(a.Key)))))
                                  .ToList();
            }

            return published;
        }
    }

    /// <summary>Resources left unused at the end of the fight in progress, or of the last one (read in combat).</summary>
    public IReadOnlyList<LeftoverResource> Leftovers => leftovers;

    /// <summary>One of your actions landed (from the action effect hook).</summary>
    public void OnActionUsed(uint actionId)
    {
        if (!combat.InCombat)
            return;

        usedActions.Add(actionId);

        var now = DateTime.UtcNow;
        foreach (var state in states.Values)
        {
            if (state.Def.RegenSeconds is not null || state.Def.OnCrit || state.Last is not { } value)
                continue;
            if (state.Def.Gains is { } fixedGains)
            {
                if (!fixedGains.ContainsKey(actionId))
                    continue;
                // The gauge already rose for this action: judged on the value before.
                if (now - state.ChangedUtc < AttributionWindow && value > state.Before)
                    value = state.Before;
            }

            state.Pending.Add(new PendingAction(actionId, now, value));
        }
    }

    // Monk: Six-sided Star's crits open no chakra.
    private const uint SixSidedStar = 16476;
    private const ushort Brotherhood = 1185, MeditativeBrotherhood = 1182;
    private const int EnhancedBrotherhoodLevel = 88;

    /// <summary>One of your actions damaged an enemy (from the action effect hook): whether it crit.</summary>
    public void OnHit(uint actionId, bool crit)
    {
        if (!combat.InCombat || objectTable.LocalPlayer is not { } player)
            return;

        foreach (var state in states.Values)
        {
            if (!state.Def.OnCrit || state.Last is not { } value || actionId == SixSidedStar || !IsWeaponskill(actionId))
                continue;

            var brotherhood = false;
            var meditative = false;
            foreach (var status in player.StatusList)
            {
                brotherhood |= status.StatusId == Brotherhood && status.SourceId == player.EntityId;
                meditative |= status.StatusId == MeditativeBrotherhood && status.SourceId == player.EntityId;
            }

            if (!crit && !(meditative && player.Level >= EnhancedBrotherhoodLevel))
                continue;

            // The gauge may show the chakra this hit opened a moment before the hit: judged on the value before.
            var now = DateTime.UtcNow;
            var before = now - state.ChangedUtc < AttributionWindow ? state.Before : value;
            var max = brotherhood ? 10 : state.Def.Max;
            if (before >= max)
                state.Pending.Add(new PendingAction(actionId, now, before));
        }
    }

    private readonly Dictionary<uint, bool> weaponskills = new();

    private bool IsWeaponskill(uint actionId)
    {
        if (!weaponskills.TryGetValue(actionId, out var ws))
        {
            ws = dataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>().TryGetRow(actionId, out var row) && row.ActionCategory.RowId == 3;
            weaponskills[actionId] = ws;
        }

        return ws;
    }

    private uint currentJobId;
    private string currentJobName = string.Empty;

    /// <summary>Called every frame.</summary>
    public void Update()
    {
        var now = DateTime.UtcNow;
        var inCombat = combat.InCombat;
        var player = objectTable.LocalPlayer;
        // The abbreviation is only read again when the job changes.
        var jobId = player?.ClassJob.RowId ?? 0;
        if (jobId != currentJobId)
        {
            currentJobId = jobId;
            currentJobName = player?.ClassJob.ValueNullable?.Abbreviation.ExtractText() ?? string.Empty;
        }

        var currentJob = currentJobName;

        if (combat.Started)
            Reset(currentJob);
        else if (currentJob != job)
            Reset(currentJob);

        var dt = (now - lastFrameUtc).TotalSeconds;
        lastFrameUtc = now;
        if (!inCombat || player is null)
            return;

        foreach (var state in states.Values)
        {
            int value;
            try
            {
                value = state.Def.Read(gauges);
            }
            catch
            {
                continue; // gauge not readable right now (job change in progress)
            }

            if (state.Def.RegenSeconds is { } regen)
                TrackTimeAtCap(state, value, regen, dt, player.IsDead);
            else if (state.Def.OnCrit)
                TrackCrits(state, value, now);
            else
                TrackActions(state, value, now);

            if (state.Last is { } last && last != value)
            {
                state.Before = last;
                state.ChangedUtc = now;
            }

            state.Last = value;
        }

        // Twice a second is enough: the last read before combat ends is what was left.
        if (now - leftoversReadUtc >= TimeSpan.FromSeconds(0.5) && !player.IsDead)
        {
            leftoversReadUtc = now;
            ReadLeftovers(player);
        }
    }

    private unsafe void ReadLeftovers(Dalamud.Game.ClientState.Objects.SubKinds.IPlayerCharacter player)
    {
        var list = states.Values.Where(s => s.Last is > 0)
                         .Select(s => new LeftoverResource(LeftoverKind.Gauge, s.Def.Name, 0, s.Last!.Value, s.Def.Max)).ToList();

        // Procs: the job's buffs that should be spent, still on you.
        if (BuffExpiry.Jobs.TryGetValue(player.ClassJob.RowId, out var buffs))
        {
            foreach (var status in player.StatusList)
            {
                if (status.SourceId != player.EntityId)
                    continue;
                foreach (var buff in buffs)
                {
                    if (buff.StatusId != status.StatusId)
                        continue;
                    list.Add(new LeftoverResource(LeftoverKind.Proc, string.Empty, buff.ShownAction, buff.Charged ? status.Param : 0, 0,
                                                  buff.StatusId));
                    break;
                }
            }
        }

        // Charges left, and cooldowns (20 s or more) ready, of the actions used in the fight.
        var manager = ActionManager.Instance();
        if (manager != null)
        {
            foreach (var id in usedActions)
            {
                if (!maxCharges.TryGetValue(id, out var max))
                    maxCharges[id] = max = ActionManager.GetMaxCharges(id, player.Level);
                if (max > 1)
                {
                    var charges = (int)manager->GetCurrentCharges(id);
                    if (charges > 0)
                        list.Add(new LeftoverResource(LeftoverKind.Charges, string.Empty, id, charges, max));
                }
                else if (IsLongCooldown(id) && manager->IsActionOffCooldown(ActionType.Action, id))
                {
                    list.Add(new LeftoverResource(LeftoverKind.Cooldown, string.Empty, id, 1, 1));
                }
            }
        }

        leftovers = list;
    }

    // Sprint is left out: it is not a resource of the job.
    private const uint Sprint = 3;

    private bool IsLongCooldown(uint actionId)
    {
        if (!longCooldowns.TryGetValue(actionId, out var longCd))
        {
            longCd = actionId != Sprint && dataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>().TryGetRow(actionId, out var row)
                     && row.IsPlayerAction && !row.IsPvP && row.Recast100ms >= 200;
            longCooldowns[actionId] = longCd;
        }

        return longCd;
    }

    private void TrackTimeAtCap(ResourceState state, int value, double regen, double dt, bool dead)
    {
        if (dt <= 0 || dt > 1 || dead)
            return;

        var full = value >= state.Def.Max;
        if (full)
        {
            if (!state.WasFull)
                state.Count++;
            state.Wasted += dt / regen;
            revision++;
        }

        state.WasFull = full;
    }

    private void TrackActions(ResourceState state, int value, DateTime now)
    {
        // A rise goes to the latest action used just before it.
        if (state.Last is { } last && value > last
            && state.Pending.LastOrDefault(p => p.Gain == 0 && now - p.TimeUtc <= AttributionWindow) is { } owner)
        {
            owner.Gain = value - last;
            var key = (job, state.Def.Name, owner.ActionId);
            if (!learned.TryGetValue(key, out var gains))
                learned[key] = gains = [];
            gains.Add(owner.Gain);
            if (gains.Count > 50)
                gains.RemoveAt(0);
        }

        // Actions old enough to be settled: did they overflow?
        for (var i = state.Pending.Count - 1; i >= 0; i--)
        {
            var pending = state.Pending[i];
            if (now - pending.TimeUtc <= AttributionWindow)
                continue;

            state.Pending.RemoveAt(i);
            int expected;
            if (state.Def.Gains is { } fixedGains)
            {
                expected = fixedGains[pending.ActionId];
            }
            else
            {
                if (!learned.TryGetValue((job, state.Def.Name, pending.ActionId), out var gains) || gains.Count == 0)
                    continue; // gain not known yet
                expected = gains.GroupBy(g => g).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).First().Key;
            }

            var overflow = pending.ValueAtUse + expected - state.Def.Max;
            if (overflow <= 0 || pending.Gain >= expected)
                continue;

            state.Wasted += Math.Min(overflow, expected);
            state.Count++;
            state.ByAction[pending.ActionId] = state.ByAction.GetValueOrDefault(pending.ActionId) + 1;
            revision++;
        }
    }

    // Crits at full chakra: lost unless the gauge still rose just after (the hit was judged too early).
    private void TrackCrits(ResourceState state, int value, DateTime now)
    {
        if (state.Last is { } last && value > last)
            state.Pending.Clear();

        for (var i = state.Pending.Count - 1; i >= 0; i--)
        {
            var pending = state.Pending[i];
            if (now - pending.TimeUtc <= AttributionWindow)
                continue;

            state.Pending.RemoveAt(i);
            state.Wasted += 1;
            state.Count++;
            state.ByAction[pending.ActionId] = state.ByAction.GetValueOrDefault(pending.ActionId) + 1;
            revision++;
        }
    }

    private void Reset(string newJob)
    {
        job = newJob;
        states.Clear();
        usedActions.Clear();
        maxCharges.Clear();
        longCooldowns.Clear();
        leftovers = [];
        foreach (var def in Definitions(newJob))
            states[def.Name] = new ResourceState(def);
        revision++;
    }

    private string ActionName(uint actionId) =>
        dataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>().TryGetRow(actionId, out var row) && row.Name.ExtractText() is { Length: > 0 } name
            ? name
            : $"#{actionId}";

    /// <summary>Whether some gauge of this job (English abbreviation) is watched.</summary>
    public static bool Tracks(string job) => Definitions(job.ToUpperInvariant()).Any();

    /// <summary>The gauges worth watching for a job. Gauges filled by crits or by chance are left out.</summary>
    private static IEnumerable<ResourceDef> Definitions(string job) => job switch
    {
        "MNK" => [new(Loc.T("Chakra"), 5, g => g.Get<MNKGauge>().Chakra, OnCrit: true),
                  new(Loc.T("Opo-opo's Fury"), 1, g => g.Get<MNKGauge>().OpoOpoFury),
                  new(Loc.T("Raptor's Fury"), 1, g => g.Get<MNKGauge>().RaptorFury),
                  new(Loc.T("Coeurl's Fury"), 2, g => g.Get<MNKGauge>().CoeurlFury)],
        "PGL" => [new(Loc.T("Chakra"), 5, g => g.Get<MNKGauge>().Chakra, OnCrit: true)],
        "DRK" => [new(Loc.T("Blood"), 100, g => g.Get<DRKGauge>().Blood)],
        "WAR" => [new(Loc.T("Beast Gauge"), 100, g => g.Get<WARGauge>().BeastGauge)],
        "GNB" => [new(Loc.T("Cartridges"), 3, g => g.Get<GNBGauge>().Ammo)],
        "DRG" => [new(Loc.T("Firstminds' Focus"), 2, g => g.Get<DRGGauge>().FirstmindsFocusCount)],
        "NIN" => [new(Loc.T("Ninki"), 100, g => g.Get<NINGauge>().Ninki), new(Loc.T("Kazematoi"), 5, g => g.Get<NINGauge>().Kazematoi),
                  new(UI.GameNames.Status(RaijuReady, "Raiju Ready"), 3, _ => StatusStacks(RaijuReady))],
        "SAM" => [new(Loc.T("Kenki"), 100, g => g.Get<SAMGauge>().Kenki), new(Loc.T("Meditation"), 3, g => g.Get<SAMGauge>().MeditationStacks)],
        "DNC" => [new(Loc.T("Esprit"), 100, g => g.Get<DNCGauge>().Esprit)],
        "SMN" => [new(Loc.T("Aetherflow"), 2, g => g.Get<SMNGauge>().AetherflowStacks, Gains: AetherflowGains)],
        "RPR" => [new(Loc.T("Soul"), 100, g => g.Get<RPRGauge>().Soul), new(Loc.T("Shroud"), 100, g => g.Get<RPRGauge>().Shroud)],
        "VPR" => [new(Loc.T("Rattling Coils"), 3, g => g.Get<VPRGauge>().RattlingCoilStacks), new(Loc.T("Serpent Offerings"), 100, g => g.Get<VPRGauge>().SerpentOffering)],
        "MCH" => [new(Loc.T("Heat"), 100, g => g.Get<MCHGauge>().Heat), new(Loc.T("Battery"), 100, g => g.Get<MCHGauge>().Battery)],
        "RDM" => [new(Loc.T("White Mana"), 100, g => g.Get<RDMGauge>().WhiteMana), new(Loc.T("Black Mana"), 100, g => g.Get<RDMGauge>().BlackMana)],
        "PCT" => [new(Loc.T("Palette"), 100, g => g.Get<PCTGauge>().PalleteGauge), new(Loc.T("Paint"), 5, g => g.Get<PCTGauge>().Paint)],
        "SCH" => [new(Loc.T("Fae Aether"), 100, g => g.Get<SCHGauge>().FairyGauge)],
        "WHM" => [new(Loc.T("Lilies"), 3, g => g.Get<WHMGauge>().Lily, RegenSeconds: 20), new(Loc.T("Blood Lily"), 3, g => g.Get<WHMGauge>().BloodLily)],
        "SGE" => [new(Loc.T("Addersgall"), 3, g => g.Get<SGEGauge>().Addersgall, RegenSeconds: 20)],
        "BLM" => [new(Loc.T("Polyglot"), 3, g => g.Get<BLMGauge>().PolyglotStacks, RegenSeconds: 30)],
        _ => [],
    };

    private const uint RaijuReady = 2690;

    // Summoner: Energy Drain and Energy Siphon, two stacks each.
    private static readonly Dictionary<uint, int> AetherflowGains = new() { [16508] = 2, [16510] = 2 };

    // Stacks of one of your statuses (0 when it is not on you): stacks kept as a status rather than on the gauge.
    private static int StatusStacks(uint statusId)
    {
        if (Plugin.ObjectTable.LocalPlayer is not { } player)
            return 0;
        foreach (var status in player.StatusList)
        {
            if (status.StatusId == statusId)
                return Math.Max(1, (int)status.Param);
        }

        return 0;
    }

    // Gains: the only actions filling the gauge and what each gives, for a gauge whose rise can show before the action
    // is seen (then credited to the action before it): nothing learned, and the value before that rise is the one used.
    private sealed record ResourceDef(string Name, int Max, Func<IJobGauges, int> Read, double? RegenSeconds = null, bool OnCrit = false,
                                      IReadOnlyDictionary<uint, int>? Gains = null);

    private sealed class ResourceState(ResourceDef def)
    {
        public ResourceDef Def { get; } = def;
        public int? Last { get; set; }
        public int Before { get; set; }
        public DateTime ChangedUtc { get; set; }
        public bool WasFull { get; set; }
        public double Wasted { get; set; }
        public int Count { get; set; }
        public List<PendingAction> Pending { get; } = [];
        public Dictionary<uint, int> ByAction { get; } = new();
    }

    private sealed class PendingAction(uint actionId, DateTime timeUtc, int valueAtUse)
    {
        public uint ActionId { get; } = actionId;
        public DateTime TimeUtc { get; } = timeUtc;
        public int ValueAtUse { get; } = valueAtUse;
        public int Gain { get; set; }
    }
}
