using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Game;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using DpsInServerBar.Combat;
using DpsInServerBar.Rdps;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Network;
using Lumina.Excel.Sheets;
using Character = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace DpsInServerBar.Native;

/// <summary>
/// Built-in damage meter: hooks the game's action effect and DoT tick handlers and accumulates
/// damage dealt by party members (pets folded into their owner).
/// All hooks fire on the game thread, as does <see cref="Tick"/>, so no locking is needed.
/// </summary>
public sealed unsafe class NativeCombatTracker : IDisposable
{
    private const uint InvalidId = 0xE0000000;
    private const uint LimitBreakId = 0xFFFFFFFE;
    private const uint ActorControlDeath = 6;
    private const uint ActorControlDotHot = 23;
    private const uint DotHotTypeDamage = 3;
    private const uint DotHotTypeHeal = 4;

    // Kinds of action effect.
    private const byte EffectDamage = 3;
    private const byte EffectHeal = 4;
    private const byte EffectBlockedDamage = 5;
    private const byte EffectParriedDamage = 6;
    private const byte EffectStatusApplied = 14;

    // The party changes rarely: read a few times per second rather than every frame.
    private static readonly TimeSpan PartyRefreshInterval = TimeSpan.FromMilliseconds(250);
    private readonly Dictionary<uint, string> jobAbbreviations = new();
    private DateTime nextPartyRefreshUtc;

    private readonly IObjectTable objectTable;
    private readonly IPartyList partyList;
    private readonly ICondition condition;
    private readonly IClientState clientState;
    private readonly IDataManager dataManager;
    private readonly IPluginLog log;
    private readonly RdpsEngine rdps;
    private readonly DeathRecorder deaths;
    private readonly MistakeRecorder mistakes;
    private readonly PartyDeathLog partyDeaths;
    private readonly HealLog heals = new();
    private readonly MitigationLog mitigations = new();
    private readonly TankSwapLog tankSwaps;

    private readonly Hook<ActionEffectHandler.Delegates.Receive>? effectHook;
    private readonly Hook<PacketDispatcher.Delegates.HandleActorControlPacket>? actorControlHook;

    private readonly HashSet<uint> limitBreakActions;
    private readonly Dictionary<uint, PartyMemberInfo> party = new();
    private readonly Dictionary<uint, ActorStats> actors = new();
    private readonly Dictionary<uint, TargetStats> targets = new();

    private bool active;
    private DateTime firstHitUtc;
    private DateTime lastHitUtc;
    private DateTime nextSnapshotUtc;
    private CombatSnapshot? latest;

    public NativeCombatTracker(
        IGameInteropProvider interop, IObjectTable objectTable, IPartyList partyList, ICondition condition,
        IClientState clientState, IDataManager dataManager, IPlayerState playerState, IPluginLog log)
    {
        this.objectTable = objectTable;
        this.partyList = partyList;
        this.condition = condition;
        this.clientState = clientState;
        this.dataManager = dataManager;
        this.log = log;
        rdps = new RdpsEngine(objectTable, playerState, ResolvePartyOwner);
        deaths = new DeathRecorder(dataManager, log);
        mistakes = new MistakeRecorder(dataManager);
        partyDeaths = new PartyDeathLog(dataManager, log, objectTable, deaths);
        tankSwaps = new TankSwapLog(objectTable);

        limitBreakActions = dataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>()
            .Where(a => a.ActionCategory.RowId == 9)
            .Select(a => a.RowId)
            .ToHashSet();

        try
        {
            effectHook = interop.HookFromAddress<ActionEffectHandler.Delegates.Receive>(
                ActionEffectHandler.Addresses.Receive.Value, OnActionEffect);
            actorControlHook = interop.HookFromAddress<PacketDispatcher.Delegates.HandleActorControlPacket>(
                PacketDispatcher.Addresses.HandleActorControlPacket.Value, OnActorControl);
        }
        catch (Exception ex)
        {
            log.Error(ex, "Failed to create the built-in tracker hooks");
            HookError = ex.Message;
        }
    }

    public string Name => "Built-in";
    public bool IsEnabled => effectHook?.IsEnabled == true;
    /// <summary>The hooks are in place: fights are being recorded.</summary>
    public bool IsReady => IsEnabled;
    public string? HookError { get; }
    public CombatSnapshot? Latest => latest;

    /// <summary>What killed you last (needs the built-in tracker to be running).</summary>
    public DeathRecorder Deaths => deaths;

    public MistakeRecorder Mistakes => mistakes;

    /// <summary>Deaths of the whole party in the current or last fight, with their cause.</summary>
    public PartyDeathLog PartyDeaths => partyDeaths;

    /// <summary>Healing and overheal of the party in the current or last fight.</summary>
    public HealLog Heals => heals;

    /// <summary>Mitigations and defensive buffs used by the party.</summary>
    public MitigationLog Mitigations => mitigations;

    /// <summary>Tank swaps on the boss in the current or last fight.</summary>
    public TankSwapLog TankSwaps => tankSwaps;

    /// <summary>Anything you used landed (action type: 1 = action, 2 = item; its id), raised from the game thread.</summary>
    public event Action<byte, uint>? LocalEffect;

    /// <summary>One of your own actions landed (action id), raised from the game thread.</summary>
    public event Action<uint>? LocalActionUsed;

    /// <summary>One of your own actions landed, with what it landed on (action id, target), raised from the game thread.</summary>
    public event Action<uint, Tracking.ActionTarget>? LocalActionOn;

    /// <summary>An enemy action damaged party members (caster name, action id), raised once per action, from the game thread.</summary>
    public event Action<string, uint>? EnemyHit;

    /// <summary>One of your own actions damaged an enemy: action id, potency bonus in percent (combo, positional), target.</summary>
    public event Action<uint, byte, uint>? LocalDamage;

    /// <summary>One of your own actions damaged an enemy: action id, whether it crit on any target (Monk chakra).</summary>
    public event Action<uint, bool>? LocalHit;

    public string StatusText => HookError is not null
        ? Loc.F("unavailable ({0})", HookError)
        : IsEnabled ? Loc.T("listening") : Loc.T("disabled");

    public void Start()
    {
        effectHook?.Enable();
        actorControlHook?.Enable();
    }

    public void Dispose()
    {
        effectHook?.Dispose();
        actorControlHook?.Dispose();
    }

    /// <summary>Called from the framework update: refreshes the party list, closes encounters and publishes snapshots.</summary>
    public void Tick()
    {
        if (!IsEnabled)
            return;

        var now = DateTime.UtcNow;
        var inCombat = condition[ConditionFlag.InCombat];
        if (now >= nextPartyRefreshUtc)
        {
            nextPartyRefreshUtc = now + PartyRefreshInterval;
            RefreshParty();
        }

        partyDeaths.Tick(party.Select(p => (p.Key, p.Value.Name, p.Value.Job, p.Value.IsLocalPlayer)), inCombat, NameOf);
        mistakes.Tick(inCombat);
        heals.Tick(inCombat);
        mitigations.Tick(inCombat);
        tankSwaps.Tick(party.Select(p => (p.Key, p.Value.Name, p.Value.Job)), inCombat);

        if (!active)
            return;

        if (!inCombat && (now - lastHitUtc).TotalSeconds > 1.5)
        {
            active = false;
            latest = BuildSnapshot(isActive: false, lastHitUtc);
            return;
        }

        if (now >= nextSnapshotUtc)
        {
            nextSnapshotUtc = now.AddSeconds(1);
            latest = BuildSnapshot(isActive: true, now);
        }
    }

    private void OnActionEffect(
        uint casterEntityId, Character* casterPtr, Vector3* targetPos,
        ActionEffectHandler.Header* header, ActionEffectHandler.TargetEffects* effects, GameObjectId* targetEntityIds)
    {
        effectHook!.Original(casterEntityId, casterPtr, targetPos, header, effects, targetEntityIds);

        try
        {
            RecordHitsOnParty(casterEntityId, header, effects, targetEntityIds);
            RecordPenalties(casterEntityId, header, effects, targetEntityIds);
            RecordHeals(casterEntityId, header, effects, targetEntityIds);
            if (header->ActionType == 1 && party.TryGetValue(casterEntityId, out var caster))
            {
                tankSwaps.OnAction(casterEntityId, header->ActionId);
                // The party member it landed on, when it hit only one (a buff on its user, a shield on a tank...).
                var target = header->NumTargets == 1 && party.TryGetValue((uint)targetEntityIds[0].ObjectId, out var on) ? on.Name : string.Empty;
                mitigations.OnAction(caster.Name, caster.Job, caster.IsLocalPlayer, header->ActionId, target);
            }
            var isLocal = casterEntityId != 0 && casterEntityId == objectTable.LocalPlayer?.EntityId;
            if (isLocal)
                LocalEffect?.Invoke((byte)header->ActionType, header->ActionId);
            if (header->ActionType == 1 && isLocal)
            {
                LocalActionUsed?.Invoke(header->ActionId);
                LocalActionOn?.Invoke(header->ActionId, TargetOf(header->NumTargets, targetEntityIds));
                RaiseLocalDamage(header, effects, targetEntityIds);
            }

            var owner = ResolvePartyOwner(casterEntityId);
            if (owner == 0)
                return;

            // ActionType 1 = regular action; LB damage is reported separately.
            if (header->ActionType == 1 && limitBreakActions.Contains(header->ActionId))
                owner = LimitBreakId;

            for (var t = 0; t < header->NumTargets; t++)
            {
                var targetId = targetEntityIds[t].ObjectId;
                if (targetId == 0 || targetId == InvalidId || party.ContainsKey(targetId))
                    continue;

                foreach (ref readonly var effect in effects[t].Effects)
                {
                    // A status applied to the target: remember the buffs a DoT snapshots.
                    if (effect.Type == EffectStatusApplied && owner != LimitBreakId && party.TryGetValue(owner, out var applier))
                    {
                        rdps.OnDotApplied(owner, applier.Job, targetId, effect.Value);
                        continue;
                    }

                    if (!IsDamage(effect.Type))
                        continue;

                    var amount = Amount(effect);
                    var crit = (effect.Param0 & 0x20) != 0;
                    var directHit = (effect.Param0 & 0x40) != 0;
                    AddDamage(owner, targetId, amount, crit, directHit, header->ActionId, dotStatusId: null);
                }
            }
        }
        catch (Exception ex)
        {
            log.Error(ex, "Error while processing an action effect");
        }
    }

    private void OnActorControl(
        uint entityId, uint category, uint arg1, uint arg2, uint arg3, uint arg4,
        uint arg5, uint arg6, uint arg7, uint arg8, GameObjectId targetId, bool isRecorded)
    {
        actorControlHook!.Original(entityId, category, arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, targetId, isRecorded);

        try
        {
            RecordDamageOrDeathOfParty(entityId, category, arg1, arg2, arg3, arg4);
            if (category == ActorControlDotHot && arg2 == DotHotTypeHeal && arg3 > 0)
                RecordHeal(arg4 is 0 or InvalidId ? FindDotSource(entityId, arg1) : arg4, entityId, arg3, arg1, isHot: true);

            switch (category)
            {
                // DoT tick: entity = target, arg1 = status id, arg2 = type, arg3 = amount, arg4 = source (often unknown).
                case ActorControlDotHot when arg2 == DotHotTypeDamage && arg3 > 0:
                    var source = arg4 is 0 or InvalidId ? FindDotSource(entityId, arg1) : arg4;
                    var owner = source == 0 ? 0 : ResolvePartyOwner(source);
                    if (owner != 0 && !party.ContainsKey(entityId))
                        AddDamage(owner, entityId, arg3, false, false, 0, dotStatusId: arg1);
                    break;

                case ActorControlDeath when active && actors.TryGetValue(entityId, out var dead):
                    dead.Deaths++;
                    break;
            }
        }
        catch (Exception ex)
        {
            log.Error(ex, "Error while processing an actor control packet");
        }
    }

    // The first damage your action did, with its potency bonus: tells whether a positional landed.
    private void RaiseLocalDamage(
        ActionEffectHandler.Header* header, ActionEffectHandler.TargetEffects* effects, GameObjectId* targetEntityIds)
    {
        if (header->NumTargets == 0)
            return;

        if (LocalHit is not null)
        {
            var hit = false;
            var crit = false;
            for (var t = 0; t < header->NumTargets; t++)
            {
                foreach (ref readonly var effect in effects[t].Effects)
                {
                    if (!IsDamage(effect.Type))
                        continue;
                    hit = true;
                    crit |= (effect.Param0 & 0x20) != 0;
                }
            }

            if (hit)
                LocalHit(header->ActionId, crit);
        }

        if (LocalDamage is null)
            return;

        foreach (ref readonly var effect in effects[0].Effects)
        {
            if (IsDamage(effect.Type))
            {
                LocalDamage(header->ActionId, effect.Param2, targetEntityIds[0].ObjectId);
                return;
            }
        }
    }

    /// <summary>An enemy action putting a penalty debuff on party members: a failed mechanic.</summary>
    private void RecordPenalties(
        uint casterEntityId, ActionEffectHandler.Header* header, ActionEffectHandler.TargetEffects* effects,
        GameObjectId* targetEntityIds)
    {
        if (party.ContainsKey(ResolvePartyOwner(casterEntityId)))
            return; // a party member's own action

        for (var t = 0; t < header->NumTargets; t++)
        {
            if (!party.TryGetValue(targetEntityIds[t].ObjectId, out var member))
                continue;

            foreach (ref readonly var effect in effects[t].Effects)
            {
                // A status applied to the target; its id is the value.
                if (effect.Type == EffectStatusApplied && mistakes.IsPenalty(effect.Value))
                {
                    mistakes.OnPenalty(member.Name, member.Job, member.IsLocalPlayer, effect.Value,
                                       header->ActionType, header->ActionId, NameOf(casterEntityId), header->NumTargets);
                }
            }
        }
    }

    /// <summary>Heals from party members (and their pets) on anyone, with their overheal.</summary>
    private void RecordHeals(
        uint casterEntityId, ActionEffectHandler.Header* header, ActionEffectHandler.TargetEffects* effects,
        GameObjectId* targetEntityIds)
    {
        for (var t = 0; t < header->NumTargets; t++)
        {
            long amount = 0;
            foreach (ref readonly var effect in effects[t].Effects)
            {
                if (effect.Type == EffectHeal)
                    amount += Amount(effect);
            }

            if (amount > 0)
                RecordHeal(casterEntityId, targetEntityIds[t].ObjectId, amount, header->ActionType == 1 ? header->ActionId : 0);
        }
    }

    private void RecordHeal(uint casterId, uint targetId, long amount, uint sourceId = 0, bool isHot = false)
    {
        var owner = casterId == 0 ? 0 : ResolvePartyOwner(casterId);
        if (!party.TryGetValue(owner, out var member) || objectTable.SearchByEntityId(targetId) is not IBattleChara target)
            return;

        heals.OnHeal(owner, member.Name, member.Job, member.IsLocalPlayer, targetId, amount, (long)target.MaxHp - target.CurrentHp, sourceId, isHot);
    }

    /// <summary>Remembers the hits party members take, to tell what killed them.</summary>
    private void RecordHitsOnParty(
        uint casterEntityId, ActionEffectHandler.Header* header, ActionEffectHandler.TargetEffects* effects,
        GameObjectId* targetEntityIds)
    {
        var hitParty = false;
        for (var t = 0; t < header->NumTargets; t++)
        {
            if (partyDeaths.For(targetEntityIds[t].ObjectId) is not { } recorder)
                continue;

            long amount = 0;
            foreach (ref readonly var effect in effects[t].Effects)
            {
                if (IsDamage(effect.Type))
                    amount += Amount(effect);
            }

            if (amount > 0)
            {
                recorder.OnHitTaken(header->ActionType, header->ActionId, NameOf(casterEntityId), amount);
                hitParty = true;
            }
        }

        // An enemy's action (not a party member's, nor a pet's) that hurt the party: the fight log keeps the ones with no cast bar.
        if (hitParty && header->ActionType == 1 && EnemyHit is not null && ResolvePartyOwner(casterEntityId) == 0)
            EnemyHit(NameOf(casterEntityId), header->ActionId);
    }

    private void RecordDamageOrDeathOfParty(uint entityId, uint category, uint arg1, uint arg2, uint arg3, uint arg4)
    {
        if (partyDeaths.For(entityId) is not { } recorder)
            return;

        if (category == ActorControlDeath)
            recorder.OnDeath();
        else if (category == ActorControlDotHot && arg2 == DotHotTypeDamage && arg3 > 0)
            recorder.OnDotTaken(arg1, arg4 is 0 or InvalidId ? string.Empty : NameOf(arg4), arg3);
    }

    private static bool IsDamage(byte effectType) => effectType is EffectDamage or EffectBlockedDamage or EffectParriedDamage;

    /// <summary>Amount of a damage or heal effect: 16 bits, plus 8 more in Param3 for the big numbers.</summary>
    private static long Amount(in ActionEffectHandler.Effect effect) =>
        (effect.Param4 & 0x40) != 0 ? effect.Value + ((long)effect.Param3 << 16) : effect.Value;

    // What one of your actions landed on: the first target (you, a player, or anything else) and how many it hit.
    private Tracking.ActionTarget TargetOf(int count, GameObjectId* targetEntityIds)
    {
        if (count <= 0)
            return new Tracking.ActionTarget(string.Empty, Tracking.TargetKind.None, 0);
        var id = (uint)targetEntityIds[0].ObjectId;
        if (id == objectTable.LocalPlayer?.EntityId)
            return new Tracking.ActionTarget(string.Empty, Tracking.TargetKind.Self, count);
        var target = objectTable.SearchByEntityId(id);
        var kind = target is Dalamud.Game.ClientState.Objects.SubKinds.IPlayerCharacter ? Tracking.TargetKind.Player : Tracking.TargetKind.Other;
        return new Tracking.ActionTarget(target?.Name.TextValue ?? string.Empty, kind, count);
    }

    private string NameOf(uint entityId) => objectTable.SearchByEntityId(entityId)?.Name.TextValue ?? string.Empty;

    private void AddDamage(uint ownerId, uint targetId, long amount, bool crit, bool directHit, uint actionId, uint? dotStatusId)
    {
        var now = DateTime.UtcNow;
        if (!active)
            StartEncounter(now);

        lastHitUtc = now;

        if (!actors.TryGetValue(ownerId, out var stats))
        {
            stats = ownerId == LimitBreakId
                ? new ActorStats(ownerId, "Limit Break", string.Empty, false)
                : party.TryGetValue(ownerId, out var member)
                    ? new ActorStats(ownerId, member.Name, member.Job, member.IsLocalPlayer)
                    : new ActorStats(ownerId, "Unknown", string.Empty, false);
            actors[ownerId] = stats;
        }

        stats.Damage += amount;
        stats.Hits++;
        if (crit && directHit)
            stats.CritDirectHits++;
        if (crit)
            stats.Crits++;
        if (directHit)
            stats.DirectHits++;

        if (!targets.TryGetValue(targetId, out var target))
        {
            target = new TargetStats(objectTable.SearchByEntityId(targetId)?.Name.TextValue ?? string.Empty);
            targets[targetId] = target;
        }

        target.Damage += amount;

        if (ownerId != LimitBreakId)
        {
            if (dotStatusId is { } statusId)
                rdps.OnDotTick(ownerId, stats.Job, targetId, statusId, amount);
            else
                rdps.OnHit(ownerId, stats.Job, targetId, actionId, amount, crit, directHit);
        }
    }

    private void StartEncounter(DateTime now)
    {
        actors.Clear();
        targets.Clear();
        rdps.Reset();
        active = true;
        firstHitUtc = now;
        nextSnapshotUtc = now;
    }

    /// <summary>Maps a caster (player or pet) to the party member it belongs to, or 0 if it is not ours.</summary>
    private uint ResolvePartyOwner(uint casterId)
    {
        if (party.ContainsKey(casterId))
            return casterId;

        var obj = objectTable.SearchByEntityId(casterId);
        if (obj is not null && obj.OwnerId != 0 && obj.OwnerId != InvalidId && party.ContainsKey(obj.OwnerId))
            return obj.OwnerId;

        return 0;
    }

    /// <summary>When the server does not tell who owns a DoT, look for the status on the target.</summary>
    private uint FindDotSource(uint targetId, uint statusId)
    {
        if (objectTable.SearchByEntityId(targetId) is not IBattleChara target)
            return 0;

        uint found = 0;
        foreach (var status in target.StatusList)
        {
            if (status.StatusId != statusId || !party.ContainsKey(ResolvePartyOwner(status.SourceId)))
                continue;

            // Same DoT applied by two party members: attribution is ambiguous, skip it.
            if (found != 0 && found != status.SourceId)
                return 0;
            found = status.SourceId;
        }

        return found;
    }

    // The party members dead right now (by name), read with the party.
    private readonly HashSet<string> deadNow = new();

    /// <summary>Whether this party member is dead right now (knocked out, not raised yet).</summary>
    public bool IsDead(string name) => deadNow.Contains(name);

    private void RefreshParty()
    {
        party.Clear();
        deadNow.Clear();
        static bool Dead(IGameObject? o) => o is IBattleChara b && (b.IsDead || (b.CurrentHp == 0 && b.MaxHp > 0));

        var local = objectTable.LocalPlayer;
        if (local is not null)
        {
            party[local.EntityId] = new PartyMemberInfo(
                local.Name.TextValue, JobAbbreviation(local.ClassJob.RowId), true);
            if (Dead(local))
                deadNow.Add(local.Name.TextValue);
        }

        for (var i = 0; i < partyList.Length; i++)
        {
            var member = partyList[i];
            if (member is null || member.EntityId == 0 || party.ContainsKey(member.EntityId))
                continue;

            party[member.EntityId] = new PartyMemberInfo(
                member.Name.TextValue, JobAbbreviation(member.ClassJob.RowId), false);
            if (Dead(member.GameObject))
                deadNow.Add(member.Name.TextValue);
        }
    }

    private CombatSnapshot BuildSnapshot(bool isActive, DateTime endUtc)
    {
        var duration = endUtc - firstHitUtc;
        var seconds = Math.Max(1, duration.TotalSeconds);
        var totalDamage = actors.Values.Sum(a => (double)a.Damage);

        var combatants = actors.Values
            .Select(a => new CombatantInfo(
                Name: a.Name,
                Job: a.Job,
                EncDps: a.Damage / seconds,
                RDps: a.Id == LimitBreakId ? a.Damage / seconds : (a.Damage + rdps.NetGain(a.Id)) / seconds,
                Damage: a.Damage,
                DamagePercent: totalDamage > 0 ? a.Damage * 100 / totalDamage : 0,
                CritPercent: Percent(a.Crits, a.Hits),
                DirectHitPercent: Percent(a.DirectHits, a.Hits),
                CritDirectHitPercent: Percent(a.CritDirectHits, a.Hits),
                Deaths: a.Deaths,
                IsYou: a.IsLocalPlayer,
                RdpsBreakdown: a.Id == LimitBreakId ? null : rdps.Detail(a.Id, seconds)))
            .ToList();

        // Name the encounter after the enemy that took the most damage.
        var title = targets.Values.OrderByDescending(t => t.Damage).FirstOrDefault()?.Name ?? string.Empty;
        var zone = dataManager.GetExcelSheet<TerritoryType>().TryGetRow(clientState.TerritoryType, out var row)
            ? row.PlaceName.Value.Name.ExtractText()
            : string.Empty;

        var encounter = new EncounterInfo(title, zone, duration, totalDamage / seconds, totalDamage);
        return new CombatSnapshot(encounter, combatants, isActive, DateTime.UtcNow) { StartUtc = firstHitUtc };
    }

    /// <summary>English abbreviation ("DRK"), whatever the client language.</summary>
    private string JobAbbreviation(uint classJobId)
    {
        if (jobAbbreviations.TryGetValue(classJobId, out var known))
            return known;

        var abbreviation = dataManager.GetExcelSheet<ClassJob>(ClientLanguage.English).TryGetRow(classJobId, out var job)
                               ? job.Abbreviation.ExtractText()
                               : string.Empty;
        jobAbbreviations[classJobId] = abbreviation;
        return abbreviation;
    }

    private static double Percent(int part, int total) => total > 0 ? part * 100.0 / total : 0;

    private sealed record PartyMemberInfo(string Name, string Job, bool IsLocalPlayer);

    private sealed class ActorStats(uint id, string name, string job, bool isLocalPlayer)
    {
        public uint Id { get; } = id;
        public string Name { get; } = name;
        public string Job { get; } = job;
        public bool IsLocalPlayer { get; } = isLocalPlayer;
        public long Damage { get; set; }
        public int Hits { get; set; }
        public int Crits { get; set; }
        public int DirectHits { get; set; }
        public int CritDirectHits { get; set; }
        public int Deaths { get; set; }
    }

    private sealed class TargetStats(string name)
    {
        public string Name { get; } = name;
        public long Damage { get; set; }
    }
}
