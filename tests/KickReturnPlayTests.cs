using System.Numerics;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class KickReturnPlayTests
{
    [Fact]
    public void ExtraReturnerBlocksWhileSelectedCarrierKeepsSoleMovementControl()
    {
        var coverage = new PlayerEntity(null!, new PlayerSpawn(
            new Vector2(160f, 8f), 4, 0f, TeamId.Home));
        var regularBlocker = new PlayerEntity(null!, new PlayerSpawn(
            new Vector2(100f, 0f), 0, 0f, TeamId.Away));
        var extraReturner = new PlayerEntity(null!, new PlayerSpawn(
            new Vector2(160f, 0f), 0, 0f, TeamId.Away));
        var selectedCarrier = new PlayerEntity(null!, new PlayerSpawn(
            new Vector2(190f, 0f), 0, 0f, TeamId.Away));
        var blocks = new KickoffBlocking([coverage], [regularBlocker]);
        blocks.AddBlocker(extraReturner);
        blocks.AddBlocker(selectedCarrier);
        Vector2 carrierStart = selectedCarrier.Position;
        Vector2 supportStart = extraReturner.Position;

        blocks.Update(0.05f, selectedCarrier.Position, -170f, 350f,
            [coverage, regularBlocker, extraReturner, selectedCarrier],
            selectedCarrier, controlledPlayer: selectedCarrier);

        Assert.Equal(carrierStart, selectedCarrier.Position);
        Assert.NotEqual(supportStart, extraReturner.Position);
        Assert.Equal(PlayerPlayState.Blocking, extraReturner.PlayState);
    }

    [Fact]
    public void ControlledCoveragePlayerIsNotMovedByCoverageAi()
    {
        var controlled = new PlayerEntity(null!, new PlayerSpawn(
            new Vector2(160f, 0f), 0, 0f, TeamId.Home));
        var teammate = new PlayerEntity(null!, new PlayerSpawn(
            new Vector2(140f, 0f), 0, 0f, TeamId.Home));
        var blocker = new PlayerEntity(null!, new PlayerSpawn(
            new Vector2(200f, 100f), 4, 0f, TeamId.Away));
        var blocks = new KickoffBlocking([controlled, teammate], [blocker]);
        Vector2 controlledStart = controlled.Position;
        Vector2 teammateStart = teammate.Position;

        blocks.Update(0.05f, new Vector2(160f, 80f), -170f, 350f,
            [controlled, teammate, blocker],
            controlledCoveragePlayer: controlled);

        Assert.Equal(controlledStart, controlled.Position);
        Assert.NotEqual(teammateStart, teammate.Position);
    }

    private static KickReturnPlay Single => PlayCatalog.Current.Slots[0].Play!;
    private static KickReturnPlay Double => PlayCatalog.Current.Slots[1].Play!;

    [Fact]
    public void EachPlayableFormationIsLoadedFromItsOwnJsonFile()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "Assets", "Plays");
        KickReturnPlay single = KickReturnPlay.Load(
            Path.Combine(directory, "kick_return_single.json"));
        KickReturnPlay dual = KickReturnPlay.Load(
            Path.Combine(directory, "kick_return_double.json"));

        Assert.Equal("kick-return-single", single.Id);
        Assert.Equal("kick-return-double", dual.Id);
        Assert.Single(single.Returners);
        Assert.Equal(2, dual.Returners.Count);
        Assert.Equal(16, single.PrimaryReturnerIndex);
        Assert.Equal(16, dual.PrimaryReturnerIndex);
        Assert.Equal(5, single.KickerIndex);
        Assert.Equal(5, dual.KickerIndex);
    }

    [Fact]
    public void FormationKeepsBlockersAssignedWhenBallIsLoose()
    {
        foreach (KickReturnPlay play in new[] { Single, Double })
        {
            Assert.Equal(11 - play.Returners.Count,
                Enumerable.Range(11, 11).Count(index =>
                    play.Assignment(index) == KickReturnAssignment.Blocker));
            foreach (int index in play.Returners)
                Assert.Equal(KickReturnAssignment.Returner,
                    play.Assignment(index));
        }
        Assert.Equal(KickReturnAssignment.Blocker, Single.Assignment(17));
        Assert.Equal(KickReturnAssignment.Returner, Double.Assignment(17));
    }

    [Theory]
    [InlineData("kick-return-single", 1, 10)]
    [InlineData("kick-return-double", 2, 9)]
    public void CardArtDataHasBlockerLineAheadOfReturners(
        string playId, int returnerCount, int blockerCount)
    {
        KickReturnPlay play = PlayCatalog.Current.Slots
            .Single(slot => slot.Play!.Id == playId).Play!;
        int[] blockers = Enumerable.Range(11, 11)
            .Where(index => play.Assignment(index) == KickReturnAssignment.Blocker)
            .ToArray();

        Assert.Equal(returnerCount, play.Returners.Count);
        Assert.Equal(blockerCount, blockers.Length);
        Assert.All(blockers, index => Assert.True(play.Returners.All(returner =>
            play.Spawn(index).Y > play.Spawn(returner).Y)));
    }

    [Fact]
    public void SingleReturnerPreservesTheCurrentFormation()
    {
        for (int index = 0; index < FieldPopulation.FieldCount; index++)
        {
            int column = index % 11;
            float expectedY = index < 11 ? 145f : -28f;
            if (index == 5) expectedY = 150f;
            if (index == Single.PrimaryReturnerIndex) expectedY = -82f;
            Assert.Equal(new Vector2(65f + column * 19f, expectedY),
                Single.Spawn(index));
        }
    }

    [Fact]
    public void TwoReturnersLineUpAtDifferentSidesOfTheField()
    {
        Assert.Equal(new Vector2(160f, -82f),
            Single.Spawn(Single.PrimaryReturnerIndex));
        Vector2 left = Double.Spawn(Double.PrimaryReturnerIndex);
        Vector2 right = Double.Spawn(17);
        Assert.Equal(140f, left.X);
        Assert.Equal(180f, right.X);
        Assert.Equal(left.Y, right.Y);
    }

    [Fact]
    public void DualReturnerSelectionSwitchesOneAtATimeAndResetsToPrimary()
    {
        var field = new FieldScene(40f);
        field.AttachSprites(null!);
        field.Reset(Double, KickoffUserRole.Receive);

        Assert.Equal(1, field.SelectedReturnerNumber);
        Assert.Equal(Double.Spawn(16), field.ControlledReturnerPosition);
        Assert.True(field.SwitchReturner());
        Assert.Equal(2, field.SelectedReturnerNumber);
        Assert.Equal(Double.Spawn(17), field.ControlledReturnerPosition);
        Assert.True(field.SwitchReturner());
        Assert.Equal(1, field.SelectedReturnerNumber);

        field.SwitchReturner();
        field.Reset(Double, KickoffUserRole.Receive);
        Assert.Equal(1, field.SelectedReturnerNumber);
    }

    [Fact]
    public void SingleReturnerCannotSwitch()
    {
        var field = new FieldScene(40f);
        field.AttachSprites(null!);
        field.Reset(Single, KickoffUserRole.Receive);

        Assert.False(field.SwitchReturner());
        Assert.Equal(1, field.SelectedReturnerNumber);
        Assert.Equal(Single.Spawn(16), field.ControlledReturnerPosition);
    }

    [Fact]
    public void SelectedPlayPersistsWhenKickoffResets()
    {
        var field = new FieldScene(40f);
        field.AttachSprites(null!);
        field.Reset(Double);
        Assert.Equal(Double.Id, field.PlayId);
        Assert.Equal(2, field.AssignedReturnerCount);
        field.Reset();
        Assert.Equal(Double.Id, field.PlayId);
        Assert.Equal(2, field.AssignedReturnerCount);
        field.Reset(Single);
        Assert.Equal(1, field.AssignedReturnerCount);
    }
}
