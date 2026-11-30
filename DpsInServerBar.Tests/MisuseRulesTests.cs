using DpsInServerBar.Tracking;
using Xunit;
using M = DpsInServerBar.Tracking.MisuseRules;

namespace DpsInServerBar.Tests;

public class MisuseRulesTests
{
    private static Misuse? Check(uint job, uint action, ushort[] statuses, bool weaponskill = false, int level = 100,
                                 int gauge = 0, double at = 60) =>
        M.Check(job, action, statuses, weaponskill, level, gauge, at);

    [Fact]
    public void InfuriateOverNascentChaosIsLost()
    {
        Assert.Equal(ComboMistakeKind.UsedWithBuffUp, Check(M.Warrior, M.Infuriate, [M.NascentChaos])!.Kind);
        Assert.Null(Check(M.Warrior, M.Infuriate, []));
    }

    [Fact]
    public void NinjutsuUnderKassatsuShouldBeHyoshoRanryu()
    {
        var raiton = Check(M.Ninja, M.Raiton, [M.Kassatsu])!;
        Assert.Equal((ComboMistakeKind.WeakerChoice, M.HyoshoRanryu, (uint)M.Kassatsu), (raiton.Kind, raiton.Other, raiton.Step));
        Assert.Null(Check(M.Ninja, M.Raiton, []));

        var rabbit = Check(M.Ninja, M.RabbitMedium, [M.Kassatsu])!;
        Assert.Equal((ComboMistakeKind.MudraFailed, (uint)M.Kassatsu), (rabbit.Kind, rabbit.Other));
        Assert.Equal(M.Raiton, Check(M.Ninja, M.Hyoton, [])!.Other);
    }

    [Fact]
    public void AeolianEdgeWantsKazematoi()
    {
        Assert.Equal(M.ArmorCrush, Check(M.Ninja, M.AeolianEdge, [])!.Other);
        Assert.Null(Check(M.Ninja, M.AeolianEdge, [], gauge: 1));
        Assert.Null(Check(M.Ninja, M.AeolianEdge, [], level: 50));
    }

    [Fact]
    public void MonkGcdsWithoutDamageUnderBuffs()
    {
        Assert.Equal((uint)M.PerfectBalance, Check(M.Monk, M.FormShift, [M.PerfectBalance, M.RiddleOfFire])!.Other);
        Assert.Equal((uint)M.RiddleOfFire, Check(M.Monk, 36942, [M.RiddleOfFire])!.Other);
        Assert.Equal(ComboMistakeKind.UsedWithBuffUp, Check(M.Monk, M.FormShift, [M.FormlessFist])!.Kind);
        Assert.Null(Check(M.Monk, M.FormShift, []));
    }

    [Fact]
    public void ABlitzOpeningANadiAlreadyOpenAfterTheOpener()
    {
        Assert.Equal(ComboMistakeKind.NadiOvercap, Check(M.Monk, M.ElixirBurst, [], gauge: M.Lunar)!.Kind);
        Assert.Null(Check(M.Monk, M.ElixirBurst, [], gauge: M.Solar));
        Assert.Null(Check(M.Monk, M.ElixirBurst, [], gauge: M.Lunar, at: 20));
        Assert.Equal(ComboMistakeKind.MixedChakra, Check(M.Monk, M.CelestialRevolution, [])!.Kind);
    }

    [Fact]
    public void LifeSurgeGoesOnTheStrongestWeaponskill()
    {
        const uint trueThrust = 75;
        var spent = Check(M.Dragoon, trueThrust, [M.LifeSurgeStatus], weaponskill: true)!;
        Assert.Equal((ComboMistakeKind.SpentOn, M.LifeSurge, M.HeavensThrust), (spent.Kind, spent.Other, spent.Step));
        Assert.Null(Check(M.Dragoon, M.Drakesbane, [M.LifeSurgeStatus], weaponskill: true));
        Assert.Null(Check(M.Dragoon, trueThrust, [], weaponskill: true));
    }

    [Fact]
    public void SamuraiAndDancerBuffsMisused()
    {
        Assert.Equal(ComboMistakeKind.UsedWithBuffUp, Check(M.Samurai, M.Ikishoten, [M.OgiNamikiriReady])!.Kind);
        Assert.Equal(M.Gekko, Check(M.Samurai, 7477, [M.MeikyoStatus], weaponskill: true)!.Other);
        Assert.Null(Check(M.Samurai, M.Gekko, [M.MeikyoStatus], weaponskill: true));
        Assert.Equal(ComboMistakeKind.OutsideBuff, Check(M.Dancer, M.Devilment, [])!.Kind);
        Assert.Null(Check(M.Dancer, M.Devilment, [M.TechnicalFinish]));
    }

    [Fact]
    public void ReassembleGoesOnTheTools()
    {
        const uint heatedSplitShot = 7411;
        Assert.Equal(ComboMistakeKind.SpentOn, Check(M.Machinist, heatedSplitShot, [M.Reassembled], weaponskill: true)!.Kind);
        Assert.Null(Check(M.Machinist, M.Drill, [M.Reassembled], weaponskill: true));
    }

    [Fact]
    public void RedMageProcsAndDualcast()
    {
        Assert.Equal(ComboMistakeKind.ProcBlocked, Check(M.RedMage, M.VerthunderIII, [M.VerfireReady])!.Kind);
        Assert.Null(Check(M.RedMage, M.VerthunderIII, [M.VerfireReady, M.Acceleration]));
        Assert.Equal(M.VerthunderIII, Check(M.RedMage, M.Verfire, [M.Dualcast])!.Other);
    }

    [Fact]
    public void PortraitsCardsAndGauges()
    {
        Assert.Equal(M.MogOfTheAges, Check(M.Pictomancer, M.WingedMuse, [], gauge: M.Moogle)!.Step);
        Assert.Null(Check(M.Pictomancer, M.WingedMuse, [], gauge: M.Madeen));
        Assert.Equal(ComboMistakeKind.GaugeFull, Check(M.Sage, M.Rhizomata, [], gauge: 3)!.Kind);
        Assert.Equal(ComboMistakeKind.TooSoon, Check(M.Astrologian, M.StellarDetonation, [M.EarthlyDominance])!.Kind);
        Assert.Null(Check(M.Astrologian, M.StellarDetonation, [M.EarthlyDominance, M.GiantDominance]));
        Assert.Equal(M.LordOfCrowns, Check(M.Astrologian, M.AstralDraw, [], gauge: M.CrownCard)!.Step);
    }
}
