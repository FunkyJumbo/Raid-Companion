using System;
using System.Collections.Generic;

namespace DpsInServerBar.Tracking;

/// <summary>A buff of yours that should be spent before it runs out, and the actions that spend it.</summary>
/// <param name="StatusId">The buff.</param>
/// <param name="ShownAction">The action shown for it (icon and name in the list of errors).</param>
/// <param name="Consumers">Actions that spend it (one charge each).</param>
/// <param name="Charged">The buff has charges (its Param): running out with some left is the error, counted with them.</param>
/// <param name="AnyTime">Lost at any time without its action is an error too, not only when it runs out (Gunbreaker
/// continuations: the next GCD replaces them).</param>
public sealed record SpendableBuff(ushort StatusId, uint ShownAction, uint[] Consumers, bool Charged = false, bool AnyTime = false);

/// <summary>
/// Finds the buffs of yours that ran out unused (Paladin: Goring Blade Ready, Divine Might...; Warrior: Inner Release, Primal Rend Ready...). A buff counts as run out
/// when it disappears in its last second and none of its actions landed just then. Pure logic, no game access.
/// </summary>
public sealed class BuffExpiry
{
    // Every Ninja weaponskill spends a stack of Bunshin (Spinning Edge ... Hakke Mujinsatsu, Throwing Dagger, Phantom
    // Kamaitachi, the Raiju).
    private static readonly uint[] NinjaWeaponskills = [2240, 2242, 2255, 3563, 2254, 16488, 2247, 25774, 25777, 25778];

    // Every ninjutsu spends Kassatsu (Fuma Shuriken ... Rabbit Medium, Goka Mekkyaku, Hyosho Ranryu).
    private static readonly uint[] Ninjutsu = [2265, 2266, 2267, 2268, 2269, 2270, 2271, 2272, 16491, 16492];

    // Samurai weaponskills that spend a stack of Meikyo Shisui (the combo ones).
    private static readonly uint[] SamuraiWeaponskills = [7477, 7478, 7479, 7480, 7481, 7482, 7483, 7484, 7485, 7486, 25780, 36963];

    // Tsubame-gaeshi and its versions (Kaeshi: Goken, Setsugekka, Namikiri, the Tendo ones).
    private static readonly uint[] Tsubame = [16483, 16485, 16486, 25782, 36967, 36968];

    private static readonly uint[] MachinistWeaponskills =
    [
        2866, 2868, 2870, 2872, 2873, 7410, 7411, 7412, 7413, 16497, 16498, 16499, 16500, 25786, 25788, 36978, 36981, 36982,
    ];

    private static readonly uint[] BlackMageSpells =
    [
        141, 142, 144, 147, 152, 153, 154, 156, 159, 162, 3576, 3577, 7420, 7422, 7447, 16505, 16506, 16507, 25793, 25794,
        25795, 25797, 36986, 36987, 36989, 173,
    ];

    private static readonly uint[] SummonerSpells =
    [
        163, 172, 173, 3579, 3581, 7426, 7427, 16230, 16511, 25798, 25800, 25802, 25803, 25804, 25805, 25806, 25807, 25822,
        25826, 25838, 25839, 25840, 25883, 25884,
    ];

    private static readonly uint[] RedMageSpells =
    [
        7503, 7505, 7507, 7509, 7510, 7511, 7514, 7523, 7524, 16524, 16525, 16526, 25855, 25856, 37004,
    ];

    // Pictomancer spells: the aetherhue ones (they spend Hyperphantasia), the motifs and the others.
    private static readonly uint[] PictomancerSpells =
    [
        34650, 34651, 34652, 34653, 34654, 34655, 34656, 34657, 34658, 34659, 34660, 34661, 34662, 34663, 34664, 34665,
        34666, 34667, 34668, 34669, 34688, 34681,
    ];

    private const uint SwiftcastAction = 7561;
    private const ushort SwiftcastStatus = 167;

    // Swiftcast run out unused: the job's spells spend it.
    private static SpendableBuff Swiftcast(uint[] spells) => new(SwiftcastStatus, SwiftcastAction, spells);

    // Every Dragoon weaponskill spends Life Surge (True Thrust ... Spiral Blow, Raiden Thrust, Draconian Fury, Drakesbane).
    private static readonly uint[] DragoonWeaponskills =
    [
        75, 78, 84, 86, 87, 88, 90, 3554, 3556, 7397, 16477, 25771, 25772, 36954, 36955, 16479, 25770, 36952,
    ];

    // Every Warrior weaponskill spends a charge of Berserk. Declared before Jobs, which uses it (static fields start in order).
    private static readonly uint[] WarriorWeaponskills =
    [
        31, 37, 41, 42, 45, 46, 49, 51, 16462, FellCleave, Decimate, InnerChaos, ChaoticCyclone, PrimalRend, PrimalRuination,
    ];

    /// <summary>Buffs to spend, per job id.</summary>
    public static readonly IReadOnlyDictionary<uint, SpendableBuff[]> Jobs = new Dictionary<uint, SpendableBuff[]>
    {
        [PaladinRules.JobId] =
        [
            new(PaladinRules.RequiescatStatus, PaladinRules.Requiescat,
                [PaladinRules.Confiteor, PaladinRules.BladeOfFaith, PaladinRules.BladeOfTruth, PaladinRules.BladeOfValor,
                 PaladinRules.HolySpirit, PaladinRules.HolyCircle], Charged: true),
            new(PaladinRules.DivineMightStatus, PaladinRules.HolySpirit, [PaladinRules.HolySpirit, PaladinRules.HolyCircle]),
            new(3847, PaladinRules.GoringBlade, [PaladinRules.GoringBlade]),               // Goring Blade Ready
            new(3831, PaladinRules.BladeOfHonor, [PaladinRules.BladeOfHonor]),             // Blade of Honor Ready
            new(PaladinRules.AtonementReady, PaladinRules.Atonement, [PaladinRules.Atonement]),                   // Atonement Ready
            new(PaladinRules.SupplicationReady, PaladinRules.Supplication, [PaladinRules.Supplication]),             // Supplication Ready
            new(PaladinRules.SepulchreReady, PaladinRules.Sepulchre, [PaladinRules.Sepulchre]),                   // Sepulchre Ready
            new(3019, PaladinRules.Confiteor, [PaladinRules.Confiteor]),                   // Confiteor Ready
        ],
        [WarriorJob] =
        [
            new(1177, InnerRelease, [FellCleave, Decimate], Charged: true),                // Inner Release
            new(86, Berserk, WarriorWeaponskills, Charged: true),                          // Berserk (Inner Release before level 70)
            new(2624, PrimalRend, [PrimalRend]),                                           // Primal Rend Ready
            new(3834, PrimalRuination, [PrimalRuination]),                                 // Primal Ruination Ready
            new(1897, InnerChaos, [InnerChaos, ChaoticCyclone]),                           // Nascent Chaos
            new(3901, PrimalWrath, [PrimalWrath]),                                         // Wrathful
        ],
        [GunbreakerRules.JobId] =
        [
            new(3886, GunbreakerRules.SonicBreak, [GunbreakerRules.SonicBreak]),           // Ready to Break
            new(3840, GunbreakerRules.ReignOfBeasts, [GunbreakerRules.ReignOfBeasts]),     // Ready to Reign
            new(1842, GunbreakerRules.Continuation, [GunbreakerRules.JugularRip], AnyTime: true),    // Ready to Rip
            new(1843, GunbreakerRules.Continuation, [GunbreakerRules.AbdomenTear], AnyTime: true),  // Ready to Tear
            new(1844, GunbreakerRules.Continuation, [GunbreakerRules.EyeGouge], AnyTime: true),        // Ready to Gouge
            new(2686, GunbreakerRules.Continuation, [GunbreakerRules.Hypervelocity], AnyTime: true), // Ready to Blast
            new(3839, GunbreakerRules.Continuation, [GunbreakerRules.FatedBrand], AnyTime: true),    // Ready to Raze
        ],
        [30] = // Ninja
        [
            new(3850, 36960, [36960, 36959]),                                             // Higi: Zesho Meppo, Deathfrog Medium
            new(1186, 7403, [18873, 18874, 18875, 18876, 18877, 18878, 18879, 18880, 18881]), // Ten Chi Jin: its ninjutsu
            new(3851, 36961, [36961]),                                                     // Tenri Jindo Ready
            new(1954, 16493, NinjaWeaponskills, Charged: true),                            // Bunshin (5 stacks)
            new(2723, 25774, [25774]),                                                     // Phantom Kamaitachi Ready
            new(497, 2264, Ninjutsu),                                                      // Kassatsu
            new(3848, 36958, [36958, 2258, 16489]),                                        // Shadow Walker: Kunai's Bane, Trick Attack, Meisui
            new(2689, 7402, [7402, 36960]),                                                // Meisui: Bhavacakra, Zesho Meppo
            new(2690, 25777, [25777, 25778], Charged: true, AnyTime: true),                // Raiju Ready (a melee weaponskill ends it)
        ],
        [ReaperRules.JobId] =
        [
            new(ReaperRules.SoulReaver, ReaperRules.Gibbet, [ReaperRules.Gibbet, ReaperRules.Gallows, ReaperRules.Guillotine],
                Charged: true, AnyTime: true),                                             // Soul Reaver (another weaponskill ends it)
            new(ReaperRules.Executioner, ReaperRules.ExecutionersGibbet,
                [ReaperRules.ExecutionersGibbet, ReaperRules.ExecutionersGallows, ReaperRules.ExecutionersGuillotine],
                Charged: true, AnyTime: true),                                             // Executioner
            new(ReaperRules.ImmortalSacrifice, ReaperRules.PlentifulHarvest, [ReaperRules.PlentifulHarvest]),
            new(2593, ReaperRules.Communio, [ReaperRules.Communio]),                       // Enshrouded
            new(3857, ReaperRules.Sacrificium, [ReaperRules.Sacrificium]),                 // Oblatio
            new(3860, ReaperRules.Perfectio, [ReaperRules.Perfectio]),                     // Perfectio Parata
            new(ReaperRules.EnhancedGibbet, ReaperRules.Gibbet, [ReaperRules.Gibbet, ReaperRules.ExecutionersGibbet]),
            new(ReaperRules.EnhancedGallows, ReaperRules.Gallows, [ReaperRules.Gallows, ReaperRules.ExecutionersGallows]),
            new(ReaperRules.EnhancedVoidReaping, ReaperRules.VoidReaping, [ReaperRules.VoidReaping]),
            new(ReaperRules.EnhancedCrossReaping, ReaperRules.CrossReaping, [ReaperRules.CrossReaping]),
        ],
        [MonkRules.JobId] =
        [
            new(MonkRules.WindsRumination, MonkRules.WindsReply, [MonkRules.WindsReply, 41509]),       // Wind's Rumination
            new(MonkRules.FiresRumination, MonkRules.FiresReply, [MonkRules.FiresReply, 41448]),       // Fire's Rumination
            new(MonkRules.PerfectBalance, MonkRules.PerfectBalanceAction,
                [..MonkRules.OpoOpo, ..MonkRules.Raptor, ..MonkRules.Coeurl], Charged: true),       // Perfect Balance
        ],
        [DragoonRules.JobId] =
        [
            new(1863, DragoonRules.RaidenThrust, [DragoonRules.RaidenThrust, DragoonRules.DraconianFury], AnyTime: true), // Draconian Fire
            new(3845, DragoonRules.RiseOfTheDragon, [DragoonRules.RiseOfTheDragon]),       // Dragon's Flight
            new(3844, DragoonRules.Nastrond, [DragoonRules.Nastrond]),                     // Nastrond Ready
            new(1243, DragoonRules.MirageDive, [DragoonRules.MirageDive]),                 // Dive Ready
            new(3846, DragoonRules.Starcross, [DragoonRules.Starcross]),                   // Starcross Ready
            new(MisuseRules.LifeSurgeStatus, MisuseRules.LifeSurge, DragoonWeaponskills),  // Life Surge
        ],
        [DarkKnightRules.JobId] =
        [
            new(3837, 36932, [36932]),                                                     // Scorn: Disesteem
            new(3836, 7390, [DarkKnightRules.ScarletDelirium, DarkKnightRules.Comeuppance, // Delirium (from level 96)
                             DarkKnightRules.Torcleaver, 36931], Charged: true),
            new(1972, 7390, [7392, 7391], Charged: true),                                  // Delirium (before 96): Bloodspiller, Quietus
        ],
        [34] = // Samurai
        [
            new(1233, 7499, SamuraiWeaponskills, Charged: true),                           // Meikyo Shisui
            new(2959, 25781, [25781]),                                                     // Ogi Namikiri Ready
            new(3855, 36964, [36964]),                                                     // Zanshin Ready
            new(3856, 36966, [36965, 36966]),                                              // Tendo: Tendo Goken, Tendo Setsugekka
            new(3852, 16483, Tsubame),                                                     // Tsubame-gaeshi Ready
            new(4216, 16483, Tsubame),
            new(4217, 16483, Tsubame),
            new(4218, 16483, Tsubame),
        ],
        [41] = // Viper: a finisher's venom is lost when the other finisher replaces it
        [
            new(3645, 34610, [34610], AnyTime: true),                                      // Flankstung Venom: Flanksting Strike
            new(3646, 34611, [34611], AnyTime: true),                                      // Flanksbane Venom: Flanksbane Fang
            new(3647, 34612, [34612], AnyTime: true),                                      // Hindstung Venom: Hindsting Strike
            new(3648, 34613, [34613], AnyTime: true),                                      // Hindsbane Venom: Hindsbane Fang
            new(3649, 34618, [34618], AnyTime: true),                                      // Grimhunter's Venom: Jagged Maw
            new(3650, 34619, [34619], AnyTime: true),                                      // Grimskin's Venom: Bloodied Maw
            new(3672, 34606, [34606, 34614], AnyTime: true),                               // Honed Steel: Steel Fangs, Steel Maw
            new(3772, 34607, [34607, 34615], AnyTime: true),                               // Honed Reavers: Reaving Fangs, Reaving Maw
            new(3657, 34636, [34636]),                                                     // Hunter's Venom: Twinfang Bite
            new(3658, 34637, [34637]),                                                     // Swiftskin's Venom: Twinblood Bite
            new(3659, 34638, [34638]),                                                     // Fellhunter's Venom: Twinfang Thresh
            new(3660, 34639, [34639]),                                                     // Fellskin's Venom: Twinblood Thresh
            new(3665, 34644, [34644]),                                                     // Poised for Twinfang: Uncoiled Twinfang
            new(3666, 34645, [34645]),                                                     // Poised for Twinblood: Uncoiled Twinblood
            new(3671, 34626, [34626]),                                                     // Ready to Reawaken
        ],
        [38] = // Dancer
        [
            new(2693, 15991, [15991, 15995]),                                              // Silken Symmetry: Reverse Cascade, Rising Windmill
            new(3017, 15991, [15991, 15995]),                                              // Flourishing Symmetry
            new(2694, 15992, [15992, 15996]),                                              // Silken Flow: Fountainfall, Bloodshower
            new(3018, 15992, [15992, 15996]),                                              // Flourishing Flow
            new(1820, 16009, [16009]),                                                     // Threefold Fan Dance
            new(2699, 25791, [25791]),                                                     // Fourfold Fan Dance
            new(2700, 25792, [25792]),                                                     // Flourishing Starfall
            new(3867, 36983, [36983]),                                                     // Last Dance Ready
            new(3868, 36984, [36984]),                                                     // Finishing Move Ready
            new(3869, 36985, [36985]),                                                     // Dance of the Dawn Ready
        ],
        [31] = // Machinist
        [
            new(MisuseRules.Reassembled, MisuseRules.Reassemble, MachinistWeaponskills),   // Reassembled
            new(3865, 36981, [36981]),                                                     // Excavator Ready
            new(3866, 36982, [36982]),                                                     // Full Metal Machinist: Full Metal Field
            new(3864, 17209, [17209]),                                                     // Hypercharged: Hypercharge
        ],
        [23] = // Bard
        [
            new(3861, 7409, [7409, 98, 16494, 36974]),                                     // Hawk's Eye: Refulgent Arrow, Shadowbite...
            new(122, 98, [98, 7409, 16494, 36974]),                                        // Straight Shot Ready
            new(128, 107, [7409, 16494]),                                                  // Barrage
            new(3862, 36976, [36976]),                                                     // Resonant Arrow Ready
            new(3863, 36977, [36977]),                                                     // Radiant Encore Ready
            new(2692, 25784, [25784]),                                                     // Blast Arrow Ready
        ],
        [25] = // Black Mage
        [
            new(3870, 36986, [144, 7447, 153, 7420, 36986, 36987]),                       // Thunderhead: the Thunder spells
            new(165, 152, [152]),                                                          // Firestarter: Fire III
            new(MisuseRules.TriplecastStatus, MisuseRules.Triplecast, BlackMageSpells, Charged: true), // Triplecast
            Swiftcast(BlackMageSpells),
        ],
        [27] = // Summoner
        [
            new(2701, 7426, [7426]),                                                       // Further Ruin: Ruin IV
            new(3873, 36991, [36991]),                                                     // Ruby's Glimmer: Searing Flash
            Swiftcast(SummonerSpells),
        ],
        [35] = // Red Mage
        [
            new(MisuseRules.VerfireReady, 7510, [7510]),                                   // Verfire Ready
            new(MisuseRules.VerstoneReady, 7511, [7511]),                                  // Verstone Ready
            new(MisuseRules.Dualcast, 7503, RedMageSpells),                                // Dualcast
            new(MisuseRules.Acceleration, 7518, [7505, 7507, 25855, 25856, 7509, 16526, 16524, 16525]), // Acceleration
            new(3877, 37006, [37006]),                                                     // Grand Impact Ready
            new(3878, 37007, [37007]),                                                     // Prefulgence Ready
            new(3876, 37005, [37005]),                                                     // Thorned Flourish: Vice of Thorns
            Swiftcast(RedMageSpells),
        ],
        [42] = // Pictomancer
        [
            new(3688, 34669, PictomancerSpells, Charged: true),                            // Hyperphantasia
            new(3680, 34678, [34678, 34679, 34680], Charged: true),                        // Hammer Time: the hammer combo
            new(3679, 34688, [34688]),                                                     // Rainbow Bright: Rainbow Drip
            new(3681, 34681, [34681]),                                                     // Starstruck: Star Prism
            new(3690, 34683, [34683]),                                                     // Subtractive Spectrum: Subtractive Palette
            Swiftcast(PictomancerSpells),
        ],
        [24] = // White Mage
        [
            new(3879, 37009, [37009], Charged: true),                                      // Sacred Sight: Glare IV
            new(3881, 37011, [37011]),                                                     // Divine Grace: Divine Caress
            Swiftcast([119, 120, 121, 124, 125, 127, 131, 132, 133, 135, 137, 139, 3568, 7431, 16531, 16532, 16533, 16534,
                       16535, 25859, 25860, 37009, 37010]),
        ],
        [28] = // Scholar
        [
            new(3882, 37012, [37012]),                                                     // Impact Imminent: Baneful Impaction
            Swiftcast([185, 186, 190, 3584, 7435, 16539, 16540, 16541, 17215, 17864, 17865, 17869, 17870, 25865, 25866, 37013]),
        ],
        [40] = // Sage
        [
            new(2611, 24300, [24284, 24286, 24291, 24292, 24318, 37034]),                 // Zoe: the next heal
            Swiftcast([24283, 24284, 24286, 24287, 24289, 24290, 24297, 24304, 24306, 24307, 24312, 24313, 24315, 24316, 24318]),
        ],
        [33] = // Astrologian
        [
            new(3893, 37029, [37029]),                                                     // Divining: Oracle
            Swiftcast([3594, 3595, 3596, 3598, 3599, 3600, 3601, 3603, 3608, 3610, 3615, 7442, 16554, 16555, 25871, 25872,
                       25874, 37030]),
        ],
    };

    private const uint WarriorJob = 21;
    private const uint InnerRelease = 7389, FellCleave = 3549, Decimate = 3550, PrimalRend = 25753, PrimalRuination = 36925,
                       InnerChaos = 16465, ChaoticCyclone = 16463, PrimalWrath = 36924, Berserk = 38;

    // Time left under which a buff that disappears ran out (the game removes it a little after 0), and how close to
    // the disappearance one of its actions must land to have spent it.
    private const float LastSecond = 1.0f;
    private const double Window = 0.6;

    private SpendableBuff[] buffs = [];
    private readonly Dictionary<ushort, (float Remaining, int Param)> seen = new();
    private readonly Dictionary<ushort, (float Remaining, int Param)> now = new();
    private readonly Dictionary<uint, double> lastUse = new();

    /// <summary>Raised with the time, the buff, the charges left (0 for a buff without charges), and whether it was lost
    /// before its end (replaced) rather than run out.</summary>
    public event Action<double, SpendableBuff, int, bool>? Expired;

    /// <summary>The buffs to follow (those of the current job, or none).</summary>
    public void SetJob(uint job)
    {
        buffs = Jobs.TryGetValue(job, out var list) ? list : [];
        Reset();
    }

    /// <summary>Whether the current job has buffs to follow.</summary>
    public bool Active => buffs.Length > 0;

    /// <summary>Every frame in combat: the buffs on you (id, time left, param). <paramref name="dead"/>: buffs fall off with no fault.</summary>
    public void Update(IEnumerable<(ushort Id, float Remaining, int Param)> statuses, bool dead, double time)
    {
        if (buffs.Length == 0)
            return;

        now.Clear();
        foreach (var (id, remaining, param) in statuses)
        {
            foreach (var buff in buffs)
            {
                if (buff.StatusId == id)
                    now[id] = (remaining, param);
            }
        }

        if (!dead)
        {
            foreach (var buff in buffs)
            {
                if (!seen.TryGetValue(buff.StatusId, out var last) || now.ContainsKey(buff.StatusId)
                    || (last.Remaining > LastSecond && !buff.AnyTime))
                    continue;

                var spent = false;
                foreach (var action in buff.Consumers)
                    spent |= lastUse.TryGetValue(action, out var at) && Math.Abs(time - at) <= Window;

                // A charged buff loses its last charge by an action: spent; otherwise the charges left are lost.
                var left = buff.Charged ? Math.Max(1, last.Param) : 0;
                if (spent && (!buff.Charged || left <= 1))
                    continue;
                if (spent)
                    left--;
                Expired?.Invoke(time, buff, left, last.Remaining > LastSecond);
            }
        }

        seen.Clear();
        foreach (var (id, value) in now)
            seen[id] = value;
    }

    /// <summary>One of your actions landed.</summary>
    public void OnAction(uint actionId, double time) => lastUse[actionId] = time;

    /// <summary>A new fight.</summary>
    public void Reset()
    {
        seen.Clear();
        lastUse.Clear();
    }
}
