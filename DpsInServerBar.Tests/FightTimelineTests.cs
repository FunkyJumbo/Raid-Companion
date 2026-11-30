using System.Linq;
using DpsInServerBar.Tracking;
using Xunit;

namespace DpsInServerBar.Tests;

public class FightTimelineTests
{
    private const uint M5S = 1257;
    private const uint DeepCutBar = 0xA721, DeepCutHit = 0xA722;

    [Fact]
    public void M5SIsBuiltIn()
    {
        var timeline = FightTimeline.For(M5S)!;
        Assert.Equal("Dancing Green", timeline.Boss);
        Assert.True(timeline.Casts.Count > 80);
    }

    [Fact]
    public void ACastBarCountsAsTheHitOfTheTimeline()
    {
        var timeline = FightTimeline.For(M5S)!;
        Assert.Equal(DeepCutHit, timeline.Canonical(DeepCutBar));
    }

    [Fact]
    public void TimelineCastsStartAtTheirCastBar()
    {
        var casts = FightTimeline.For(M5S)!.AsCasts(id => $"#{id}", id => id == DeepCutBar ? 5f : 0f);
        var first = casts[0];
        Assert.Equal(DeepCutHit, first.ActionId);
        Assert.Equal(5f, first.CastSeconds);
        Assert.Equal(10.3, first.AtSeconds, 3);
    }

    [Fact]
    public void ALoggedPullNumbersItsCastsLikeTheTimeline()
    {
        // A pull logs the cast bar, then (sometimes) a second helper a moment later.
        BossCast[] pull =
        [
            new(10.3, "Dancing Green", DeepCutBar, "Deep Cut", 5),
            new(10.9, "", DeepCutHit, "Deep Cut", 0),
            new(131, "Dancing Green", DeepCutBar, "Deep Cut", 5),
        ];
        var numbered = MitigationPlans.Numbered(FightTimeline.For(M5S)!.Normalize(pull));
        Assert.Equal([1, 2], numbered.Select(n => n.Occurrence));
        Assert.All(numbered, n => Assert.Equal(DeepCutHit, n.Cast.ActionId));
    }

    [Fact]
    public void EveryBuiltInTimelineReads()
    {
        Assert.True(FightTimeline.All.Count > 100);
        Assert.All(FightTimeline.All.Values, t =>
        {
            Assert.NotEmpty(t.AsCasts(_ => string.Empty, _ => 0f));
            Assert.All(t.Casts, c => Assert.NotEmpty(c.Ids));
        });
    }

    [Fact]
    public void APlanMadeBeforeTheTimelinesKeepsItsCount()
    {
        var old = new MitigationPlan { TerritoryId = M5S, Rows = [new MitigationRow { ActionId = DeepCutBar, Occurrence = 1 }] };
        BossCast[] pull = [new(10.3, "Dancing Green", DeepCutBar, "Deep Cut", 5)];
        Assert.Null(old.Timeline());
        Assert.Same(pull, old.Count(pull));

        var empty = new MitigationPlan { TerritoryId = M5S };
        Assert.NotNull(empty.Timeline());
        Assert.Equal(DeepCutHit, empty.Count(pull)[0].ActionId);
    }

    [Fact]
    public void OtherFightsAreLeftAsTheyAre()
    {
        BossCast[] pull = [new(1, "Boss", DeepCutBar, "Deep Cut", 5)];
        Assert.Same(pull, new MitigationPlan { TerritoryId = 1 }.Count(pull));
    }
}
