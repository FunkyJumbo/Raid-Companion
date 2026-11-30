using System.Collections.Generic;
using System.Linq;

namespace DpsInServerBar.Tracking;

/// <summary>An action used when it should not have been: the error, the action, and what it is about.</summary>
/// <param name="Other">The buff it is about (status id), or the better action (see the kind).</param>
/// <param name="Step">A third id when the kind needs one (see <see cref="ComboMistake"/>).</param>
public sealed record Misuse(ComboMistakeKind Kind, uint Action, uint Other, uint Step = 0, string StepName = "");

/// <summary>
/// Single actions that are errors in themselves, judged on your buffs and gauge just before them. Pure logic, no game
/// access.
/// <list type="bullet">
/// <item>Warrior: Infuriate with Nascent Chaos still up (it is lost).</item>
/// <item>Ninja: Rabbit Medium (wrong mudras); Hyoton (Raiton is stronger); Fuma Shuriken, Raiton or Doton under
/// Kassatsu (Hyosho Ranryu is stronger); Aeolian Edge with no Kazematoi (Armor Crush is stronger).</item>
/// <item>Monk: Form Shift under Perfect Balance, a meditation or Form Shift under Riddle of Fire (a GCD without
/// damage); Form Shift, Fire's Reply or a blitz with Formless Fist still up (it is lost); a blitz giving a Nadi
/// already open (after the opener); Celestial Revolution (mixed chakra).</item>
/// <item>Dragoon: Life Surge spent on another weaponskill than Heavens' Thrust (Full Thrust) or Drakesbane.</item>
/// <item>Samurai: Ikishoten with Ogi Namikiri Ready up, Meikyo Shisui over itself, a combo starter under Meikyo
/// Shisui.</item>
/// <item>Dancer: Devilment outside Technical Finish.</item>
/// <item>Machinist: Reassemble spent on a weak weaponskill, or used over itself.</item>
/// <item>Bard: Burst Shot with Hawk's Eye up (Refulgent Arrow is stronger, and a new proc is lost).</item>
/// <item>Black Mage: Triplecast over itself.</item>
/// <item>Red Mage: Verthunder with Verfire Ready (Veraero with Verstone Ready) up out of Acceleration; a short spell
/// under Dualcast.</item>
/// <item>Pictomancer: Subtractive Palette with Monochrome Tones up; a muse giving a portrait not used yet.</item>
/// <item>Sage: Rhizomata with the Addersgall full.</item>
/// <item>Astrologian: Stellar Detonation before the star is grown; a draw with Play I or Lord of Crowns not used.</item>
/// </list>
/// </summary>
public static class MisuseRules
{
    public const uint Warrior = 21, Ninja = 30, Rogue = 29, Monk = 20, Pugilist = 2, Dragoon = 22, Lancer = 4;
    public const uint Samurai = 34, Dancer = 38, Machinist = 31, Bard = 23, Archer = 5, BlackMage = 25, Thaumaturge = 7;
    public const uint RedMage = 35, Pictomancer = 42, Sage = 40, Astrologian = 33;

    public const uint Infuriate = 52;
    public const ushort NascentChaos = 1897;

    public const uint FumaShuriken = 2265, Raiton = 2267, Hyoton = 2268, Doton = 2270, RabbitMedium = 2272, HyoshoRanryu = 16492;
    public const uint AeolianEdge = 2255, ArmorCrush = 3563;
    public const ushort Kassatsu = 497;
    private const int ArmorCrushLevel = 54;

    public const uint FormShift = 4262, CelestialRevolution = 25765, ElixirBurst = 36948;
    public const ushort PerfectBalance = 110, RiddleOfFire = 1181, FormlessFist = 2513;
    private static readonly HashSet<uint> Meditations = [36940, 36941, 36942, 36943];
    private static readonly HashSet<uint> FiresReply = [36950, 41448];

    // Elixir Field / Burst open the Lunar Nadi, Flint Strike / Rising Phoenix the Solar one.
    private static readonly HashSet<uint> LunarBlitz = [3545, ElixirBurst];
    private static readonly HashSet<uint> SolarBlitz = [25882, 25768];
    private static readonly HashSet<uint> Blitzes = [3545, ElixirBurst, 25882, 25768, CelestialRevolution, 25769, 3543];

    /// <summary>The Nadi on the Monk gauge.</summary>
    public const int Lunar = 1, Solar = 2;

    // The opener may open the same Nadi twice on purpose.
    public const double OpenerSeconds = 30;

    public const uint LifeSurge = 83, FullThrust = 84, HeavensThrust = 25771, Drakesbane = 36952;
    public const ushort LifeSurgeStatus = 116;

    // The weaponskills worth Life Surge: the strongest of the combos (by level), and Coerthan Torment on several enemies.
    private static readonly HashSet<uint> LifeSurgeTargets = [FullThrust, HeavensThrust, Drakesbane, 3554, 3556, 16477];

    public const uint Ikishoten = 16482, MeikyoShisui = 7499, Gekko = 7481;
    public const ushort OgiNamikiriReady = 2959, MeikyoStatus = 1233;

    // Hakaze / Gyofu, Jinpu, Shifu, Fuga / Fuko, Enpi: under Meikyo Shisui they spend a stack for a weak hit.
    private static readonly HashSet<uint> SamuraiStarters = [7477, 36963, 7478, 7479, 7483, 25780, 7486];

    public const uint Devilment = 16011;
    public const ushort TechnicalFinish = 1822;
    private const int TechnicalStepLevel = 70;

    public const uint Reassemble = 2876, Drill = 16498, HotShot = 2872;
    public const ushort Reassembled = 851;

    // The tool GCDs (and the AoE ones), else the combo finisher before Drill.
    private static readonly HashSet<uint> ReassembleTargets = [16498, 16500, 25788, 36981, 2872, 25786, 2870];
    private static readonly HashSet<uint> EarlyReassembleTargets = [2873, 7413];
    private const int DrillLevel = 58;

    public const uint BurstShot = 16495, HeavyShot = 97, RefulgentArrow = 7409, StraightShot = 98;
    public const ushort HawksEye = 3861, StraightShotReady = 122;

    public const uint Triplecast = 7421;
    public const ushort TriplecastStatus = 1211;

    public const uint Verthunder = 7505, VerthunderIII = 25855, Veraero = 7507, VeraeroIII = 25856, Verfire = 7510, Verstone = 7511;
    public const ushort VerfireReady = 1234, VerstoneReady = 1235, Acceleration = 1238, Dualcast = 1249;

    // Spells too short to be worth Dualcast: Jolt (all), Verfire, Verstone, Vercure.
    private static readonly HashSet<uint> ShortSpells = [7503, 7524, 37004, Verfire, Verstone, 7514];

    public const uint SubtractivePalette = 34683, WingedMuse = 34671, FangedMuse = 34673, MogOfTheAges = 34676, Retribution = 34677;
    public const ushort MonochromeTones = 3691;

    /// <summary>The portraits on the Pictomancer gauge.</summary>
    public const int Moogle = 1, Madeen = 2;

    public const uint Rhizomata = 24309;
    private const int AddersgallMax = 3;

    public const uint StellarDetonation = 8324, AstralDraw = 37017, UmbralDraw = 37018, PlayI = 37019, LordOfCrowns = 7444;
    public const ushort EarthlyDominance = 1224, GiantDominance = 1248;

    /// <summary>The cards on the Astrologian gauge not played yet.</summary>
    public const int PlayICard = 1, CrownCard = 2;

    /// <summary>The error made by an action, if any.</summary>
    /// <param name="job">Your class or job.</param>
    /// <param name="statuses">Your buffs on the frame before the action.</param>
    /// <param name="weaponskill">Whether the action is a weaponskill.</param>
    /// <param name="gauge">The part of the job gauge the job's rules read: Ninja Kazematoi; Monk Nadi open
    /// (<see cref="Lunar"/>, <see cref="Solar"/>); Pictomancer portraits ready (<see cref="Moogle"/>,
    /// <see cref="Madeen"/>); Sage Addersgall; Astrologian cards not played (<see cref="PlayICard"/>,
    /// <see cref="CrownCard"/>).</param>
    /// <param name="at">Seconds from the start of the fight.</param>
    public static Misuse? Check(uint job, uint action, IReadOnlyCollection<ushort> statuses, bool weaponskill, int level,
                                int gauge, double at)
    {
        switch (job)
        {
            case Warrior when action == Infuriate && statuses.Contains(NascentChaos):
                return new(ComboMistakeKind.UsedWithBuffUp, action, NascentChaos);

            case Ninja or Rogue:
                var kassatsu = statuses.Contains(Kassatsu);
                if (action == RabbitMedium)
                    return new(ComboMistakeKind.MudraFailed, action, kassatsu ? Kassatsu : 0u);
                if (kassatsu && action is FumaShuriken or Raiton or Doton)
                    return new(ComboMistakeKind.WeakerChoice, action, HyoshoRanryu, Kassatsu);
                if (action == Hyoton)
                    return new(ComboMistakeKind.WeakerChoice, action, Raiton);
                if (action == AeolianEdge && gauge == 0 && level >= ArmorCrushLevel && job == Ninja)
                    return new(ComboMistakeKind.WeakerChoice, action, ArmorCrush, 0, "Kazematoi");
                return null;

            case Monk or Pugilist:
                if (action == FormShift && statuses.Contains(PerfectBalance))
                    return new(ComboMistakeKind.WastedGcd, action, PerfectBalance);
                if ((action == FormShift || Meditations.Contains(action)) && statuses.Contains(RiddleOfFire))
                    return new(ComboMistakeKind.WastedGcd, action, RiddleOfFire);
                if ((action == FormShift || FiresReply.Contains(action) || Blitzes.Contains(action)) && statuses.Contains(FormlessFist))
                    return new(ComboMistakeKind.UsedWithBuffUp, action, FormlessFist);
                if (action == CelestialRevolution)
                    return new(ComboMistakeKind.MixedChakra, action, 0);
                if (at >= OpenerSeconds && ((LunarBlitz.Contains(action) && (gauge & Lunar) != 0)
                                            || (SolarBlitz.Contains(action) && (gauge & Solar) != 0)))
                    return new(ComboMistakeKind.NadiOvercap, action, 0);
                return null;

            case Dragoon or Lancer when weaponskill && statuses.Contains(LifeSurgeStatus) && !LifeSurgeTargets.Contains(action):
                return new(ComboMistakeKind.SpentOn, action, LifeSurge, level >= 86 ? HeavensThrust : FullThrust);

            case Samurai:
                if (action == Ikishoten && statuses.Contains(OgiNamikiriReady))
                    return new(ComboMistakeKind.UsedWithBuffUp, action, OgiNamikiriReady);
                if (action == MeikyoShisui && statuses.Contains(MeikyoStatus))
                    return new(ComboMistakeKind.UsedWithBuffUp, action, MeikyoStatus);
                if (SamuraiStarters.Contains(action) && statuses.Contains(MeikyoStatus))
                    return new(ComboMistakeKind.WeakerChoice, action, Gekko, MeikyoStatus);
                return null;

            case Dancer when action == Devilment && level >= TechnicalStepLevel && !statuses.Contains(TechnicalFinish):
                return new(ComboMistakeKind.OutsideBuff, action, TechnicalFinish);

            case Machinist:
                if (action == Reassemble && statuses.Contains(Reassembled))
                    return new(ComboMistakeKind.UsedWithBuffUp, action, Reassembled);
                if (weaponskill && statuses.Contains(Reassembled) && !ReassembleTargets.Contains(action)
                    && !(level < DrillLevel && EarlyReassembleTargets.Contains(action)))
                    return new(ComboMistakeKind.SpentOn, action, Reassemble, level >= DrillLevel ? Drill : HotShot);
                return null;

            case Bard or Archer when action is BurstShot or HeavyShot && (statuses.Contains(HawksEye) || statuses.Contains(StraightShotReady)):
                return new(ComboMistakeKind.ProcBlocked, action, statuses.Contains(HawksEye) ? HawksEye : StraightShotReady);

            case BlackMage or Thaumaturge when action == Triplecast && statuses.Contains(TriplecastStatus):
                return new(ComboMistakeKind.UsedWithBuffUp, action, TriplecastStatus);

            case RedMage:
                if (!statuses.Contains(Acceleration))
                {
                    if (action is Verthunder or VerthunderIII && statuses.Contains(VerfireReady))
                        return new(ComboMistakeKind.ProcBlocked, action, VerfireReady);
                    if (action is Veraero or VeraeroIII && statuses.Contains(VerstoneReady))
                        return new(ComboMistakeKind.ProcBlocked, action, VerstoneReady);
                }

                if (ShortSpells.Contains(action) && statuses.Contains(Dualcast))
                    return new(ComboMistakeKind.WeakerChoice, action, level >= 82 ? VerthunderIII : Verthunder, Dualcast);
                return null;

            case Pictomancer:
                if (action == SubtractivePalette && statuses.Contains(MonochromeTones))
                    return new(ComboMistakeKind.UsedWithBuffUp, action, MonochromeTones);
                if (action == WingedMuse && (gauge & Moogle) != 0)
                    return new(ComboMistakeKind.UnusedLost, action, 0, MogOfTheAges);
                if (action == FangedMuse && (gauge & Madeen) != 0)
                    return new(ComboMistakeKind.UnusedLost, action, 0, Retribution);
                return null;

            case Sage when action == Rhizomata && gauge >= AddersgallMax:
                return new(ComboMistakeKind.GaugeFull, action, 0);

            case Astrologian:
                if (action == StellarDetonation && statuses.Contains(EarthlyDominance) && !statuses.Contains(GiantDominance))
                    return new(ComboMistakeKind.TooSoon, action, GiantDominance);
                if (action is AstralDraw or UmbralDraw && (gauge & PlayICard) != 0)
                    return new(ComboMistakeKind.UnusedLost, action, 0, PlayI);
                if (action is AstralDraw or UmbralDraw && (gauge & CrownCard) != 0)
                    return new(ComboMistakeKind.UnusedLost, action, 0, LordOfCrowns);
                return null;

            default:
                return null;
        }
    }
}
