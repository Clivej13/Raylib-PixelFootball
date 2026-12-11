using System.Numerics;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class KickoffMatchupTests
{
    [Fact]
    public void CoveragePlayLoadsItsOwnElevenPlayerFormation()
    {
        KickCoveragePlay kick = KickCoveragePlay.Current;
        Assert.Equal("kick-coverage-standard", kick.Id);
        Assert.Equal("STANDARD COVERAGE", kick.Name);
        Assert.Equal(5, kick.KickerIndex);
        Assert.Equal(new Vector2(160f, 150f), kick.Spawn(kick.KickerIndex));
        Assert.Equal(new Vector2(65f, 140f), kick.Spawn(0));
        Assert.Equal(new Vector2(255f, 140f), kick.Spawn(10));
        for (int index = 0; index < 11; index++)
            Assert.Equal(KickReturnAssignment.Coverage,
                kick.Player(index).Assignment);
    }

    [Fact]
    public void KickChoicePairsPlayerCoverageWithCpuReturn()
    {
        var selector = new KickoffMatchupSelector(random: new Random(7));
        KickoffMatchup matchup = selector.Choose(KickoffUserRole.Kick);
        Assert.Same(KickCoveragePlay.Current, matchup.Kick);
        Assert.Contains(PlayCatalog.Current.Slots,
            slot => ReferenceEquals(slot.Play, matchup.Return));
        KickReturnPlay combined = matchup.CombinedPlay;
        Assert.Equal(matchup.Kick.Spawn(0), combined.Spawn(0));
        Assert.Equal(matchup.Return.Spawn(16), combined.Spawn(16));
        Assert.Equal(matchup.Kick.KickerIndex, combined.KickerIndex);
        Assert.Equal(matchup.Return.PrimaryReturnerIndex,
            combined.PrimaryReturnerIndex);
    }

    [Fact]
    public void ReceiveChoicePairsPlayerReturnWithCpuKick()
    {
        KickReturnPlay selected = PlayCatalog.Current.Slots[1].Play!;
        var selector = new KickoffMatchupSelector(random: new Random(3));
        KickoffMatchup matchup = selector.Choose(KickoffUserRole.Receive, selected);
        Assert.Same(selected, matchup.Return);
        Assert.Same(KickCoveragePlay.Current, matchup.Kick);
        Assert.Equal(2, matchup.CombinedPlay.Returners.Count);
        Assert.Equal(new Vector2(180f, -82f),
            matchup.CombinedPlay.Spawn(17));
        Assert.Throws<ArgumentNullException>(() =>
            selector.Choose(KickoffUserRole.Receive));
    }

    [Fact]
    public void CpuCanChooseEitherReturnFormation()
    {
        var random = new Random(11);
        string[] choices = Enumerable.Range(0, 80)
            .Select(_ => PlayCatalog.Current.PickCpuReturn(random).Id)
            .Distinct().ToArray();
        Assert.Equal(2, choices.Length);
    }
}
