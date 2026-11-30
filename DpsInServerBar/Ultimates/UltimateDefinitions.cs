using System.Collections.Generic;
using System.Linq;

namespace DpsInServerBar.Ultimates;

/// <summary>
/// One phase of an ultimate. A boss phase starts when one (or all) of its tracked bosses become targetable and ends when
/// they are all dead, or as soon as the next boss phase starts, even though the fight itself goes on. Only the tracked
/// bosses count for the DPS check: adds spawned during the phase are ignored.
/// A transition (no tracked boss) starts when the previous phase ends and lasts until the next boss phase starts.
/// </summary>
/// <param name="Key">Stable id, used to store the enrage time in the configuration (e.g. "TEA:P1").</param>
/// <param name="Label">Short name shown in the bar and the summaries ("P1", "Limit Cut").</param>
/// <param name="Name">Longer description, shown in the tooltip and the settings.</param>
/// <param name="TrackedBosses">English names (BNpcName) of the bosses whose HP make the DPS check; empty for a transition.</param>
/// <param name="StartWhenAllTargetable">
/// Start only once every tracked boss is targetable (several bosses arriving together), instead of the first one.
/// </param>
/// <param name="BuiltInEnrage">Known enrage time, in seconds from the phase start; the one entered in the settings wins.</param>
/// <param name="EndAtHp">
/// For a boss pushed before it dies: the share of its HP left when the phase ends (0.15 = pushed at 15%). The phase
/// then ends there, and only the HP above it count for the DPS check.
/// </param>
public sealed record UltimatePhase(
    string Key, string Label, string Name, IReadOnlyList<string> TrackedBosses, bool StartWhenAllTargetable = false,
    double? BuiltInEnrage = null, double? EndAtHp = null)
{
    /// <summary>Share of the bosses' HP to deal in this phase (1 unless it is pushed before they die).</summary>
    public double CheckShare => 1 - (EndAtHp ?? 0);

    /// <summary>A transition between two boss phases: no DPS check, no enrage.</summary>
    public bool IsTransition => TrackedBosses.Count == 0;
}

public sealed record UltimateFight(string Key, string Name, uint TerritoryId, IReadOnlyList<UltimatePhase> Phases);

/// <summary>
/// Ultimates and their phases, added one at a time. Territory ids come from the game data;
/// boss names are resolved to name ids through the English BNpcName sheet.
/// </summary>
public static class UltimateDefinitions
{
    public static readonly IReadOnlyList<UltimateFight> All =
    [
        new("TEA", "The Epic of Alexander", 887,
        [
            // Living Liquid summons Liquid Hand (and Liquid Rage): only Living Liquid is part of the check.
            new("TEA:P1", "P1", "Living Liquid", ["Living Liquid"]),

            // From Living Liquid's death until Brute Justice and Cruise Chaser are both targetable.
            new("TEA:LC", "Limit Cut", "Limit Cut (transition)", []),

            // Brute Justice and Cruise Chaser: starts when both are targetable, both count for the check.
            new("TEA:P2", "P2", "Brute Justice & Cruise Chaser", ["Brute Justice", "Cruise Chaser"], StartWhenAllTargetable: true),

            // Alexander Prime: starts when he becomes targetable after Brute Justice and Cruise Chaser die.
            // Enrage 4:35 from the phase start; the HP is read in game the first time.
            new("TEA:P3", "P3", "Alexander Prime", ["Alexander Prime"], BuiltInEnrage: 275),

            // From Alexander Prime's death until Perfect Alexander is targetable (the cutscene).
            new("TEA:INT", "Intermission", "Intermission (transition)", []),

            // Perfect Alexander: starts when he becomes targetable. Enrage (Temporal Prison) not built in: entered in
            // the settings, or "Use last wipe".
            new("TEA:P4", "P4", "Perfect Alexander", ["Perfect Alexander"]),
        ]),

        // No enrage is built in: entered in the settings, or "Use last wipe".
        new("UCOB", "The Unending Coil of Bahamut", 733,
        [
            // Twintania is pushed rather than killed: if she stays in the arena untargetable, the phase ends when Nael
            // becomes targetable and the transition is skipped.
            new("UCOB:P1", "P1", "Twintania", ["Twintania"]),
            new("UCOB:T1", "Transition 1", "Transition to Nael deus Darnus", []),

            // Nael deus Darnus: starts when she becomes targetable after Dalamud Dive.
            new("UCOB:P2", "P2", "Nael deus Darnus", ["Nael deus Darnus"]),
            new("UCOB:T2", "Transition 2", "Transition to Bahamut Prime", []),

            // Bahamut Prime: Quickmarch, Blackfire, Fellruin, Heavensfall, Tenstrike and Grand Octet. He is not killed:
            // the phase ends when Twintania and Nael are both targetable again.
            new("UCOB:P3", "P3", "Bahamut Prime", ["Bahamut Prime"]),

            // Adds phase: Twintania and Nael together, both count for the check.
            new("UCOB:P4", "P4", "Adds (Twintania & Nael deus Darnus)", ["Twintania", "Nael deus Darnus"], StartWhenAllTargetable: true),
            new("UCOB:T3", "Transition 3", "Transition to Golden Bahamut (Teraflare)", []),

            // Golden Bahamut keeps the Bahamut Prime name in the game data.
            new("UCOB:P5", "P5", "Golden Bahamut", ["Bahamut Prime"]),
        ]),

        // No enrage is built in: entered in the settings, or "Use last wipe".
        new("UWU", "The Weapon's Refrain", 777,
        [
            // Garuda: Suparna, Chirada and the plumes are adds, only Garuda is part of the check.
            new("UWU:P1", "P1", "Garuda", ["Garuda"]),
            new("UWU:T1", "Transition 1", "Transition to Ifrit", []),

            // Ifrit: the Infernal Nails are adds.
            new("UWU:P2", "P2", "Ifrit", ["Ifrit"]),
            new("UWU:T2", "Transition 2", "Transition to Titan", []),

            // Titan: the bomb boulders are adds.
            new("UWU:P3", "P3", "Titan", ["Titan"]),

            // From Titan's death until the Ultima Weapon is targetable: Lahabrea and the Magitek Bits.
            new("UWU:INT", "Intermission", "Intermission (Lahabrea, transition)", []),

            // The Ultima Weapon: Ultimate Predation, Annihilation, Suppression, the primals' finale and the enrage.
            // The primals summoned again are not part of the check.
            new("UWU:P4", "P4", "The Ultima Weapon", ["The Ultima Weapon"]),
        ]),

        // No enrage is built in for the fights below (cactbot timelines give them, still to be checked in game).
        new("DSR", "Dragonsong's Reprise", 968,
        [
            // Ser Adelphel and Ser Grinnaux; Ser Charibert is not part of the check.
            new("DSR:P1", "P1", "Ser Adelphel & Ser Grinnaux", ["Ser Adelphel", "Ser Grinnaux"], StartWhenAllTargetable: true),
            new("DSR:T1", "Transition 1", "Transition to King Thordan", []),

            // King Thordan: the knights are adds.
            new("DSR:P2", "P2", "King Thordan", ["King Thordan"]),
            new("DSR:T2", "Transition 2", "Transition to Nidhogg", []),

            new("DSR:P3", "P3", "Nidhogg", ["Nidhogg"]),
            new("DSR:T3", "Transition 3", "Transition to the Eyes", []),

            // The Eyes of Nidhogg: both count for the check.
            new("DSR:P4", "P4", "Left Eye & Right Eye", ["Left Eye", "Right Eye"], StartWhenAllTargetable: true),
            new("DSR:T4", "Transition 4", "Transition to the intermission (Haurchefant)", []),

            // The intermission's check: the Spear of the Fury, before its Pierce.
            new("DSR:INT", "Intermission", "Spear of the Fury", ["Spear of the Fury"]),
            new("DSR:T5", "Transition 5", "Transition to King Thordan II", []),

            // King Thordan again (Alternative End): only a new copy of him (or him coming back) starts it.
            new("DSR:P5", "P5", "King Thordan II", ["King Thordan"]),
            new("DSR:T6", "Transition 6", "Transition to Nidhogg & Hraesvelgr", []),

            new("DSR:P6", "P6", "Nidhogg & Hraesvelgr", ["Nidhogg", "Hraesvelgr"], StartWhenAllTargetable: true),
            new("DSR:T7", "Transition 7", "Transition to Dragon-king Thordan (Wroth Flames)", []),

            new("DSR:P7", "P7", "Dragon-king Thordan", ["Dragon-king Thordan"]),
        ]),

        new("TOP", "The Omega Protocol", 1122,
        [
            // Omega (the beetle).
            new("TOP:P1", "P1", "Omega", ["Omega"]),
            new("TOP:T1", "Transition 1", "Transition to Omega-M & Omega-F", []),

            new("TOP:P2", "P2", "Omega-M & Omega-F", ["Omega-M", "Omega-F"], StartWhenAllTargetable: true),
            new("TOP:T2", "Transition 2", "Transition to Final Omega", []),

            // Final Omega (named Omega in the game data); the arm units are adds.
            new("TOP:P3", "P3", "Final Omega", ["Omega"]),
            new("TOP:T3", "Transition 3", "Transition to Blue Screen", []),

            // Blue Screen: Omega again, a pure DPS check.
            new("TOP:P4", "P4", "Blue Screen (Omega)", ["Omega"]),
            new("TOP:T4", "Transition 4", "Transition to Run: Dynamis", []),

            // Run: Dynamis: Omega-M and Omega-F again.
            new("TOP:P5", "P5", "Run: Dynamis (Omega-M & Omega-F)", ["Omega-M", "Omega-F"], StartWhenAllTargetable: true),
            new("TOP:T5", "Transition 5", "Transition to Alpha Omega", []),

            // Alpha Omega: the Cosmo Meteors are adds.
            new("TOP:P6", "P6", "Alpha Omega", ["Alpha Omega"]),
        ]),

        new("FRU", "Futures Rewritten", 1238,
        [
            // Fatebreaker: Fatebreaker's Images are adds.
            new("FRU:P1", "P1", "Fatebreaker", ["Fatebreaker"]),
            new("FRU:T1", "Transition 1", "Transition to Usurper of Frost", []),

            new("FRU:P2", "P2", "Usurper of Frost", ["Usurper of Frost"]),

            // Adds phase: the Ice Veil's Endless Ice Age stops once it is under 50%: that is the check (the crystals are
            // adds). The phase ends there; the rest, until the Oracle of Darkness, is a transition.
            new("FRU:INT", "Intermission", "Ice Veil (adds phase)", ["Ice Veil"], EndAtHp: 0.5),
            new("FRU:T2", "Transition 2", "Transition to Oracle of Darkness", []),

            new("FRU:P3", "P3", "Oracle of Darkness", ["Oracle of Darkness"]),
            new("FRU:T3", "Transition 3", "Transition to Usurper of Frost & Oracle of Darkness", []),

            // Usurper of Frost and Oracle of Darkness: starts with the first one, both count for the check.
            new("FRU:P4", "P4", "Usurper of Frost & Oracle of Darkness", ["Usurper of Frost", "Oracle of Darkness"]),
            new("FRU:T4", "Transition 4", "Transition to Pandora (cutscene)", []),

            new("FRU:P5", "P5", "Pandora", ["Pandora"]),
        ]),

        new("DM", "Dancing Mad", 1363,
        [
            // Kefka is pushed at 15% (Light of Judgment otherwise).
            new("DM:P1", "P1", "Kefka", ["Kefka"], EndAtHp: 0.15),
            new("DM:T1", "Transition 1", "Transition to God Kefka", []),

            // God Kefka (named Kefka in the game data), down to 0%.
            new("DM:P2", "P2", "God Kefka", ["Kefka"]),
            new("DM:T2", "Transition 2", "Transition to Chaos & Exdeath", []),

            new("DM:P3", "P3", "Chaos & Exdeath", ["Chaos", "Exdeath"], StartWhenAllTargetable: true),
            new("DM:T3", "Transition 3", "Transition to Kefka with Chaos & Neo Exdeath", []),

            // Kefka with Chaos and Neo Exdeath: only Kefka counts, pushed at 20%.
            new("DM:P4", "P4", "Kefka (with Chaos & Neo Exdeath)", ["Kefka"], EndAtHp: 0.2),
            new("DM:T4", "Transition 4", "Transition to the last Kefka phase", []),

            new("DM:P5", "P5", "Kefka", ["Kefka"]),
        ]),
    ];

    /// <summary>Label of the n-th phase (1-based) of the ultimate played in this territory.</summary>
    public static string Label(uint territory, int number) =>
        All.FirstOrDefault(f => f.TerritoryId == territory)?.Phases.ElementAtOrDefault(number - 1)?.Label ?? $"P{number}";
}
