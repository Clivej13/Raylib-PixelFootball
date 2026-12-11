using System.Numerics;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class KickoffPlayTests
{
    private static readonly Vector2 Kicker = new(160, 150);
    private static readonly Vector2 Returner = new(160, -82);

    [Fact]
    public void KickTravelsToReturnerThenCameraFollowsTheCarrier()
    {
        var play = new KickoffPlay(new ActionResolver(new ScriptedActionRandom(6, 1)),
            kickRandom: new ScriptedActionRandom(0, 0));
        play.Begin(Kicker, Returner);
        for (int i = 0; i < 8; i++) play.Update(0.05f, Returner);
        Assert.Equal(KickoffPhase.Flight, play.Phase);

        for (int i = 0; i < 10; i++) play.Update(0.05f, Returner);
        Assert.InRange(play.BallFrame, 8, 15);
        Assert.True(play.BallPosition.Y < Kicker.Y);
        Assert.Equal(play.BallPosition, play.CameraTarget);

        for (int i = 0; i < 40; i++) play.Update(0.05f, Returner);
        Assert.Equal(KickoffPhase.Return, play.Phase);
        Vector2 moved = Returner + new Vector2(20, 25);
        play.Update(0.05f, moved);
        Assert.Equal(moved + new Vector2(2, -3), play.CameraTarget);
        play.EndReturn();
        Assert.Equal(KickoffPhase.Dead, play.Phase);
    }

    [Fact]
    public void FieldSceneWaitsForPlayerKickBeforeRunup()
    {
        var field = new FieldScene(40f);
        field.AttachSprites(null!);
        field.Reset();
        Assert.True(field.CanAimKick);
        Assert.Equal(KickoffPhase.Windup.ToString(), field.KickoffPhaseName);
        Assert.Contains("Aim and time", field.KickoffStatus);
        Vector2 kickSpot = PlayCatalog.Current.DefaultPlay.Spawn(
            PlayCatalog.Current.DefaultPlay.KickerIndex);
        Assert.True(field.KickerPosition.Y > kickSpot.Y);
        Assert.Equal(kickSpot - new Vector2(0f, KickoffRunup.BallOffset),
            field.KickoffBallPosition);
        Assert.Equal(BallPossessionState.Placed, field.KickoffBallState);

        Assert.True(field.StartPlayerKick());
        Assert.False(field.CanAimKick);
        Assert.False(field.StartPlayerKick());
        field.Update(null!, KickoffRunup.DurationSeconds / 2f);
        Assert.Equal(PlayerAnimationKind.Run, field.KickerAnimation);
        Assert.Contains("running up", field.KickoffStatus);
        field.Update(null!, KickoffRunup.DurationSeconds / 2f);
        Assert.Equal(kickSpot, field.KickerPosition);
        Assert.Equal(PlayerAnimationKind.Kick, field.KickerAnimation);
        Assert.Equal(BallPossessionState.Placed, field.KickoffBallState);
        Assert.Contains("winding up", field.KickoffStatus);
    }

    [Fact]
    public void ReceivingTeamChasesThePlayerKickWithoutReturnerInput()
    {
        var field = new FieldScene(40f);
        field.AttachSprites(null!);
        field.Reset();
        Vector2 start = field.ControlledReturnerPosition;
        Assert.True(field.StartPlayerKick());
        field.Update(null!, KickoffRunup.DurationSeconds);
        for (int frame = 0; frame < 30; frame++)
            field.Update(null!, 0.05f);
        Assert.NotEqual(start, field.ControlledReturnerPosition);
    }

    [Fact]
    public void ReceiveModeStartsCpuKickAndCanSwitchBeforeCatch()
    {
        var field = new FieldScene(40f);
        field.AttachSprites(null!);
        KickReturnPlay doubleReturn = PlayCatalog.Current.Slots[1].Play!;
        field.Reset(doubleReturn, KickoffUserRole.Receive);

        Assert.Equal(KickoffUserRole.Receive, field.UserRole);
        Assert.False(field.CanAimKick);
        Assert.False(field.StartPlayerKick());
        Assert.True(field.CanSwitchReturner);
        Assert.True(field.SwitchReturner());
        Assert.Equal(2, field.SelectedReturnerNumber);
        field.Update(null!, KickoffRunup.DurationSeconds);
        Assert.Equal(PlayerAnimationKind.Kick, field.KickerAnimation);
    }

    [Fact]
    public void KickModeSwitchesFromKickerToAnotherCoveragePlayer()
    {
        var field = new FieldScene(40f);
        field.AttachSprites(null!);
        field.Reset();
        Assert.False(field.CanSwitchCoveragePlayer);
        Assert.True(field.StartPlayerKick());
        field.Update(null!, KickoffRunup.DurationSeconds);
        field.Update(null!, KickoffPlay.WindupSeconds);

        Assert.True(field.CanSwitchCoveragePlayer);
        Vector2 kicker = field.ControlledCoveragePosition;
        Assert.False(field.SwitchCoveragePlayer());
        Assert.Equal(kicker, field.ControlledCoveragePosition);
        bool switched = false;
        for (int frame = 0; frame < 40 && !switched; frame++)
        {
            field.Update(null!, 0.05f);
            switched = field.SwitchCoveragePlayer();
        }
        Assert.True(switched);
        Assert.NotEqual(kicker, field.ControlledCoveragePosition);
        Vector2 nearest = field.ControlledCoveragePosition;
        Assert.False(field.SwitchCoveragePlayer());
        Assert.Equal(nearest, field.ControlledCoveragePosition);
        Assert.False(field.CanSwitchReturner);
    }

    [Fact]
    public void KickerRunsToPlacedBallBeforeKickAnimation()
    {
        var runup = new KickoffRunup();
        runup.Begin(Kicker, Returner);

        Assert.Equal(Kicker + new Vector2(0f, KickoffRunup.Distance),
            runup.StartPosition);
        Assert.Equal(Kicker - new Vector2(0f, KickoffRunup.BallOffset),
            runup.BallPosition);
        Assert.False(runup.Complete);
        Assert.Equal(Kicker + new Vector2(0f, KickoffRunup.Distance / 2f),
            runup.Update(KickoffRunup.DurationSeconds / 2f));
        Assert.False(runup.Complete);
        Assert.Equal(Kicker, runup.Update(KickoffRunup.DurationSeconds / 2f));
        Assert.Equal(Kicker, runup.ContactPosition);
        Assert.True(runup.Complete);
    }

    [Fact]
    public void TimedKickLocksAimAndPowerForTheRunup()
    {
        var control = new KickoffControl();
        control.Update(0.45f, 1f);
        Assert.InRange(control.Direction, 0.674f, 0.676f);
        Assert.InRange(control.Power, 0.499f, 0.501f);

        PlayerKick kick = control.Kick();
        control.Update(1f, -1f);
        Assert.Equal(kick.Direction, control.Direction);
        Assert.Equal(kick.Power, control.Power);
        Assert.True(control.Kicked);
        Assert.Throws<InvalidOperationException>(() => control.Kick());

        control.Reset();
        Assert.False(control.Kicked);
        Assert.Equal(0f, control.Direction);
        Assert.Equal(0f, control.Power);
    }

    [Fact]
    public void PlayerAimAndPowerSetTheKickTarget()
    {
        var shortKick = new KickoffPlay(kickRandom:
            new ScriptedActionRandom(0, 0));
        shortKick.BeginPlayerKick(Kicker, Returner, -1f, 0f);
        Assert.Equal(KickAim.Left, shortKick.Aim);
        Assert.Equal(105f, shortKick.IntendedLandingPosition.X);
        Assert.InRange(shortKick.IntendedDistanceYards, 39.999f, 40.001f);

        var deepKick = new KickoffPlay(kickRandom:
            new ScriptedActionRandom(0, 0));
        deepKick.BeginPlayerKick(Kicker, Returner, 1f, 1f);
        Assert.Equal(KickAim.Right, deepKick.Aim);
        Assert.Equal(215f, deepKick.IntendedLandingPosition.X);
        Assert.True(deepKick.IntendedLandingPosition.Y < -170f);
    }

    [Theory]
    [InlineData(-1, 40, 1, 3, -2)]
    [InlineData(0, 58, 100, -4, 6)]
    [InlineData(1, 65, 100, 5, -7)]
    public void CpuChoosesLaneAndDistanceThenAccuracyMovesLandingPoint(
        int lane, int distanceYards, int choiceRoll, int errorX, int errorY)
    {
        var kicks = new ScriptedActionRandom(lane, choiceRoll, distanceYards,
            errorX, errorY);
        var play = new KickoffPlay(kickRandom: kicks);
        play.BeginCpuKick(Kicker, Returner);

        Vector2 target = new(160f + lane * 55f,
            Kicker.Y - distanceYards * PlayerEntity.WorldUnitsPerYard);
        Assert.Equal(KickoffPhase.Windup, play.Phase);
        Assert.Equal(BallPossessionState.Placed, play.Ball.State);
        Assert.Equal(play.BallPosition, play.Ball.Position);
        Assert.Equal(0, play.BallFrame);
        Assert.Equal((KickAim)lane, play.Aim);
        Assert.Equal(target, play.IntendedLandingPosition);
        Assert.InRange(play.IntendedDistanceYards, distanceYards - 0.001f,
            distanceYards + 0.001f);
        Assert.Equal(target + new Vector2(errorX, errorY), play.LandingPosition);
        Assert.Equal(5, kicks.Calls);
        Assert.True(play.LandingMarkerVisible);

        play.Update(KickoffPlay.WindupSeconds, Returner);
        Assert.Equal(KickoffPhase.Flight, play.Phase);
        Assert.Equal(BallPossessionState.InFlight, play.Ball.State);
    }

    [Fact]
    public void InboundsLooseKickStaysLiveUntilRecovery()
    {
        var play = new KickoffPlay();
        play.Begin(Kicker, Returner);
        play.Update(15f, Returner, []);
        Assert.Equal(KickoffPhase.Loose, play.Phase);
        Assert.Equal(BallPossessionState.LooseBall, play.Ball.State);
        play.Update(15f, Returner, []);
        Assert.Equal(KickoffPhase.Loose, play.Phase);
    }

    [Fact]
    public void ReturnRatingDefaultsToOneForEveryPlayer()
    {
        Assert.Equal(1, new PlayerAttributes().Get(PlayerAttribute.Returning));
        for (int index = 0; index < 11; index++)
        {
            Assert.Equal(1, PlayerAttributes.KickoffCoverage(index)
                .Get(PlayerAttribute.Returning));
            Assert.Equal(1, PlayerAttributes.KickoffReturnTeam(index)
                .Get(PlayerAttribute.Returning));
        }
    }

    [Fact]
    public void StrongReturnerCanPromptCpuTouchbackBeyondEndZone()
    {
        var returner = new PlayerAttributes(new Dictionary<PlayerAttribute, int>
        {
            [PlayerAttribute.Returning] = 8
        });
        var kicks = new ScriptedActionRandom(1, 0, 14);
        var play = new KickoffPlay(kickRandom: kicks);
        play.BeginCpuKick(Kicker, Returner, returner, -170f, 350f);

        Assert.True(play.IntendedLandingPosition.Y < -170f);
        Assert.True(play.LandingPosition.Y < -170f);
        Assert.Equal(3, kicks.Calls);
        play.Update(3f, Returner);
        Assert.Equal(KickoffPhase.Dead, play.Phase);
        Assert.Equal(KickoffEndReason.Touchback, play.EndReason);
        Assert.Equal(BallPossessionState.DeadBall, play.Ball.State);
        Assert.Equal(-170f, play.BallPosition.Y);
        Assert.Equal(0, play.Ball.CatchAttempts);
        Assert.Contains("TOUCHBACK", play.Status);
    }

    [Fact]
    public void KickThatBouncesPastBackLineIsTouchback()
    {
        Vector2 endZoneLanding = new(160f, -160f);
        var play = new KickoffPlay(kickRandom:
            new ScriptedActionRandom(0, 0, 0, -16));
        play.Begin(Kicker, endZoneLanding);
        play.Update(4f, endZoneLanding + new Vector2(30f, 0f));

        Assert.Equal(KickoffPhase.Dead, play.Phase);
        Assert.Equal(KickoffEndReason.Touchback, play.EndReason);
        Assert.Equal(-170f, play.BallPosition.Y);
        Assert.Equal(play.BallPosition, play.Ball.Position);
    }

    [Fact]
    public void KickLandingInsideEndZoneRemainsLive()
    {
        Vector2 endZoneLanding = new(160f, -130f);
        var play = new KickoffPlay(kickRandom:
            new ScriptedActionRandom(0, 0, 0, 0, 0, 0, 0, 0, 0, 0));
        play.Begin(Kicker, endZoneLanding);
        play.Update(3f, endZoneLanding + new Vector2(30f, 0f));

        Assert.NotEqual(KickoffEndReason.Touchback, play.EndReason);
        Assert.NotEqual(KickoffPhase.Dead, play.Phase);
    }

    [Theory]
    [InlineData(45f, 48f)]
    [InlineData(275f, 272f)]
    public void KickCrossingSidelineIsFoul(float targetX, float sidelineX)
    {
        var play = new KickoffPlay(kickRandom: new ScriptedActionRandom(0, 0));
        play.Begin(Kicker, new Vector2(targetX, -82f));
        play.Update(3f, Returner);

        Assert.Equal(KickoffPhase.Dead, play.Phase);
        Assert.Equal(KickoffEndReason.KickOutOfBounds, play.EndReason);
        Assert.Equal(sidelineX, play.BallPosition.X);
        Assert.Equal(play.BallPosition, play.Ball.Position);
        Assert.Contains("FOUL", play.Status);
    }

    [Fact]
    public void KickBouncingAcrossSidelineIsFoul()
    {
        Vector2 landing = new(55f, -82f);
        var play = new KickoffPlay(kickRandom:
            new ScriptedActionRandom(0, 0, -18, 0));
        play.Begin(Kicker, landing);
        play.Update(4f, landing + new Vector2(30f, 0f));

        Assert.Equal(KickoffPhase.Dead, play.Phase);
        Assert.Equal(KickoffEndReason.KickOutOfBounds, play.EndReason);
        Assert.Equal(FieldPlayBounds.LeftSideline, play.BallPosition.X);
    }

    [Theory]
    [InlineData(30f, -200f, 5)]
    [InlineData(45f, -220f, 4)]
    public void FirstBoundaryCrossedDecidesFoulOrTouchback(
        float targetX, float targetY, int expectedReason)
    {
        var play = new KickoffPlay(kickRandom: new ScriptedActionRandom(0, 0));
        play.Begin(Kicker, new Vector2(targetX, targetY));
        play.Update(3f, Returner);
        Assert.Equal((KickoffEndReason)expectedReason, play.EndReason);
    }

    [Fact]
    public void StrongReturnerDoesNotAlwaysTriggerTouchback()
    {
        var returner = new PlayerAttributes(new Dictionary<PlayerAttribute, int>
        {
            [PlayerAttribute.Returning] = 8
        });
        var kicks = new ScriptedActionRandom(100, 0, 100, 55, 0, 0);
        var play = new KickoffPlay(kickRandom: kicks);
        play.BeginCpuKick(Kicker, Returner, returner, -170f, 350f);
        Assert.Equal(KickoffPhase.Windup, play.Phase);
        Assert.Equal(55f, play.IntendedDistanceYards);
        Assert.True(play.LandingPosition.Y > -170f);
        Assert.Equal(6, kicks.Calls);
    }

    [Fact]
    public void KickVariationMovesLandingPointAndMarkerShrinksDuringFlight()
    {
        var kicks = new ScriptedActionRandom(12, -8, 4, -3, -9, 7);
        var play = new KickoffPlay(kickRandom: kicks);
        play.Begin(Kicker, Returner);
        Assert.Equal(Returner + new Vector2(12f, -8f), play.LandingPosition);
        Assert.True(play.LandingMarkerVisible);
        Assert.Equal(32f, play.LandingMarkerSize);

        play.Update(KickoffPlay.WindupSeconds, Returner);
        play.Update(KickoffPlay.FlightSeconds / 2f, Returner);
        Assert.Equal(KickoffPhase.Flight, play.Phase);
        Assert.Equal(20f, play.LandingMarkerSize);
        Assert.Equal(Returner + new Vector2(12f, -8f), play.LandingPosition);

        play.Update(KickoffPlay.FlightSeconds / 2f + 0.05f, Returner);
        Assert.Equal(KickoffPhase.Bounce, play.Phase);
        Assert.True(play.LandingMarkerVisible);
        Assert.Equal(play.LandingPosition, play.MarkerPosition);
        Assert.Equal(play.LandingPosition + new Vector2(4f, -3f), play.PursuitTarget);
        Assert.Equal(play.LandingPosition, play.BallPosition);
        play.Begin(Kicker, Returner);
        Assert.Equal(Returner + new Vector2(-9f, 7f), play.LandingPosition);
    }

    [Fact]
    public void MissedCatchBouncesAndCanBeRecovered()
    {
        var play = new KickoffPlay(new ActionResolver(new ScriptedActionRandom(6, 1)),
            kickRandom: new ScriptedActionRandom(0, 0, 0, 0,
                0, 0, 0, 0, 0, 0));
        play.Begin(Kicker, Returner);
        Vector2 displaced = Returner + new Vector2(20, 0);
        for (int i = 0; i < 60; i++) play.Update(0.05f, displaced);
        Assert.True(play.Phase is KickoffPhase.Bounce or KickoffPhase.Loose);
        Assert.InRange(play.BallFrame, 32, 39);
        for (int i = 0; i < 80 && play.Phase != KickoffPhase.Loose; i++)
            play.Update(0.05f, displaced);
        Assert.Equal(KickoffPhase.Loose, play.Phase);
        play.Update(0.05f, play.BallPosition);
        Assert.Equal(KickoffPhase.Return, play.Phase);
    }

    [Fact]
    public void BounceNearReturnerRemainsLooseUntilCloseContact()
    {
        var play = new KickoffPlay(new ActionResolver(new ScriptedActionRandom(6, 1)),
            kickRandom: new ScriptedActionRandom(0, 0, 0, 0, 0, 0,
                0, 0, 0, 0));
        play.Begin(Kicker, Returner);
        Vector2 outsideInitialCatch = Returner + new Vector2(7f, 0f);
        for (int i = 0; i < 60 && play.Phase != KickoffPhase.Bounce; i++)
            play.Update(0.05f, outsideInitialCatch);
        Assert.Equal(KickoffPhase.Bounce, play.Phase);
        Assert.Equal(0, play.Ball.CatchAttempts);

        Vector2 nearBounce = Returner + new Vector2(5f, 0f);
        for (int i = 0; i < 80 && play.Phase != KickoffPhase.Loose; i++)
            play.Update(0.05f, nearBounce);
        Assert.Equal(KickoffPhase.Loose, play.Phase);
        Assert.Equal(0, play.Ball.CatchAttempts);

        play.Update(0.05f, Returner + new Vector2(3f, 0f));
        Assert.Equal(KickoffPhase.Return, play.Phase);
        Assert.Equal(1, play.Ball.CatchAttempts);
    }

    [Fact]
    public void GroundedKickRepositionsMarkerForEachBounce()
    {
        var play = new KickoffPlay(new ActionResolver(new ScriptedActionRandom(6, 1)),
            kickRandom: new ScriptedActionRandom(0, 0,
                10, -6, 8, 5, -6, 4, 4, -3));
        play.Begin(Kicker, Returner);
        Vector2 distantReturner = Returner + new Vector2(30f, 0f);
        for (int i = 0; i < 60 && play.Phase != KickoffPhase.Bounce; i++)
            play.Update(0.05f, distantReturner);

        Vector2 bounceTarget = Returner + new Vector2(10f, -6f);
        Assert.Equal(KickoffPhase.Bounce, play.Phase);
        Assert.Equal(Returner, play.MarkerPosition);
        Assert.Equal(bounceTarget, play.PursuitTarget);
        float firstRadius = play.BouncePossibilityRadius;
        Assert.InRange(firstRadius, 24f, 25f);
        Assert.True(play.LandingMarkerVisible);
        Assert.Equal(8f, play.LandingMarkerSize);

        play.Update(0.25f, distantReturner);
        Assert.Equal(KickoffPhase.Bounce, play.Phase);
        Assert.True(play.LandingMarkerSize > 32f);
        Assert.Equal(play.BallPosition, play.MarkerPosition);
        Assert.True(play.BallPosition.X > Returner.X);
        Assert.True(play.BallPosition.Y < Returner.Y);
        Assert.Equal(play.BallPosition, play.Ball.Position);

        float firstMarkerPeak = play.LandingMarkerSize;
        play.Update(0.15f, distantReturner);
        Assert.Equal(play.BallPosition, play.MarkerPosition);
        Assert.True(play.LandingMarkerSize < firstMarkerPeak);

        play.Update(0.5f, distantReturner);
        Vector2 secondTarget = bounceTarget + new Vector2(8f, 5f);
        Assert.Equal(KickoffPhase.Bounce, play.Phase);
        Assert.Equal(secondTarget, play.PursuitTarget);
        Assert.InRange(play.MarkerPosition.X, bounceTarget.X, secondTarget.X);
        Assert.True(play.LandingMarkerVisible);
        float secondRadius = play.BouncePossibilityRadius;
        Assert.True(secondRadius < firstRadius);
        Assert.True(play.LandingMarkerSize < firstMarkerPeak);

        play.Update(0.35f, distantReturner);
        Vector2 thirdTarget = secondTarget + new Vector2(-6f, 4f);
        Assert.Equal(thirdTarget, play.PursuitTarget);
        float thirdRadius = play.BouncePossibilityRadius;
        Assert.True(thirdRadius < secondRadius);

        play.Update(0.4f, distantReturner);
        Vector2 finalTarget = thirdTarget + new Vector2(4f, -3f);
        Assert.Equal(finalTarget, play.PursuitTarget);
        Assert.True(play.BouncePossibilityRadius < thirdRadius);

        play.Update(1f, distantReturner);
        Assert.Equal(KickoffPhase.Loose, play.Phase);
        Assert.Equal(finalTarget, play.BallPosition);
        Assert.False(play.LandingMarkerVisible);
        play.Update(0.05f, finalTarget);
        Assert.Equal(KickoffPhase.Return, play.Phase);
    }

    [Fact]
    public void DeflectedCatchStartsBounceWhenBallReachesGround()
    {
        var play = new KickoffPlay(new ActionResolver(new ScriptedActionRandom(1, 6)),
            kickRandom: new ScriptedActionRandom(0, 0, -7, 4));
        play.Begin(Kicker, Returner);
        for (int i = 0; i < 60 && play.Phase != KickoffPhase.Bounce; i++)
            play.Update(0.05f, Returner, new CatchFactors(PassAccuracy: -5));
        Assert.Equal(BallPossessionState.Deflected, play.Ball.State);
        Assert.False(play.LandingMarkerVisible);

        Vector2 distantReturner = Returner + new Vector2(30f, 0f);
        for (int i = 0; i < 80 && !play.LandingMarkerVisible; i++)
            play.Update(0.05f, distantReturner);
        Assert.Equal(KickoffPhase.Bounce, play.Phase);
        Assert.Equal(BallPossessionState.LooseBall, play.Ball.State);
        Assert.Equal(play.BallPosition, play.MarkerPosition);
        Assert.Equal(play.BallPosition + new Vector2(-7f, 4f), play.PursuitTarget);
    }

    [Theory]
    [InlineData(10f, 0f, 16)]
    [InlineData(0f, 20f, 24)]
    [InlineData(20f, 0f, 32)]
    public void MissDirectionSelectsNoseSideOrSkipBounce(float missX, float missY, int firstFrame)
    {
        var play = new KickoffPlay(kickRandom: new ScriptedActionRandom(0, 0, 0, 0));
        play.Begin(Kicker, Returner);
        Vector2 displaced = Returner + new Vector2(missX, missY);
        for (int i = 0; i < 60 && play.Phase != KickoffPhase.Bounce; i++)
            play.Update(0.05f, displaced);
        Assert.Equal(KickoffPhase.Bounce, play.Phase);
        play.Update(0.01f, displaced);
        Assert.Equal(firstFrame, play.BallFrame);
    }

    [Fact]
    public void ReturnTeamBlockerCanRecoverLooseKickAndCarryIt()
    {
        var play = new KickoffPlay(new ActionResolver(new ScriptedActionRandom(6, 1)),
            kickRandom: new ScriptedActionRandom(0, 0, 0, 0, 0, 0, 0, 0));
        play.Begin(Kicker, Returner);
        Vector2 distantReturner = Returner + new Vector2(30f, 0f);
        BallPickupCandidate[] waiting =
        [
            new(16, distantReturner, PlayerAttributes.KickoffReturnTeam(5)),
            new(17, Returner + new Vector2(20f, 0f),
                PlayerAttributes.KickoffReturnTeam(6))
        ];
        play.Update(3f, distantReturner, waiting);
        Assert.True(play.Phase is KickoffPhase.Bounce or KickoffPhase.Loose);

        BallPickupCandidate[] recovering =
        [
            waiting[0],
            waiting[1] with { Position = play.BallPosition }
        ];
        play.Update(0.05f, distantReturner, recovering);
        Assert.Equal(KickoffPhase.Return, play.Phase);
        Assert.Equal(17, play.Ball.CarrierId);
        Assert.Equal(17, play.LastCatchPlayerId);

        Vector2 advanced = play.BallPosition + new Vector2(0f, 12f);
        play.Update(0.05f, distantReturner,
            [recovering[0], recovering[1] with { Position = advanced }]);
        Assert.Equal(advanced + new Vector2(2f, -3f), play.CameraTarget);
    }

    [Fact]
    public void CoveragePlayerCanRecoverKickAndReturnTowardOwnEndZone()
    {
        var play = new KickoffPlay(new ActionResolver(new ScriptedActionRandom(6, 1)),
            kickRandom: new ScriptedActionRandom(0, 0, 0, 0, 0, 0, 0, 0));
        play.Begin(Kicker, Returner);
        Vector2 distantReturner = Returner + new Vector2(30f, 0f);
        play.Update(3f, distantReturner,
            [new BallPickupCandidate(16, distantReturner,
                PlayerAttributes.KickoffReturnTeam(5))]);
        Vector2 recoverySpot = play.BallPosition;
        play.Update(0.05f, distantReturner,
            [new BallPickupCandidate(5, recoverySpot,
                PlayerAttributes.KickoffCoverage(5))]);
        Assert.Equal(KickoffPhase.Return, play.Phase);
        Assert.Equal(5, play.Ball.CarrierId);
        Vector2 advanced = recoverySpot - new Vector2(0f, 12f);
        play.Update(0.05f, distantReturner,
            [new BallPickupCandidate(5, advanced,
                PlayerAttributes.KickoffCoverage(5))]);
        Assert.Equal(KickoffPhase.Return, play.Phase);
        Assert.Equal(advanced + new Vector2(2f, -3f), play.CameraTarget);
        Assert.Equal(KickoffEndReason.None, play.EndReason);
    }

    [Fact]
    public void UnengagedBlockerPursuesLooseBall()
    {
        var player = new PlayerEntity(null!,
            new PlayerSpawn(new Vector2(160f, 0f), 4, 0f, TeamId.Away));
        var blocker = new BlockerAgent(player);
        blocker.Update(0.1f, new Vector2(160f, 30f), null,
            -170f, 350f, [player], pursueLooseBall: true);
        Assert.True(player.Position.Y > 0f);
    }

    [Fact]
    public void PossessionChangeMakesFormerReturnTeamThePursuers()
    {
        var homeCarrier = new PlayerEntity(null!,
            new PlayerSpawn(new Vector2(160f, 0f), 0, 0f, TeamId.Home));
        var awayPursuer = new PlayerEntity(null!,
            new PlayerSpawn(new Vector2(160f, 22f), 4, 0f, TeamId.Away));
        homeCarrier.SetBallCarrier(true);
        var reversedRoles = new KickoffBlocking([awayPursuer], [homeCarrier]);
        for (int step = 0; step < 8; step++)
            reversedRoles.Update(0.05f, homeCarrier.Position, -170f, 350f,
                [homeCarrier, awayPursuer], homeCarrier);

        Assert.True(awayPursuer.Position.Y < 22f);
        Assert.Equal(PlayerPlayState.Running, awayPursuer.PlayState);
        Assert.Equal(PlayerPlayState.Carrying, homeCarrier.PlayState);
        Assert.Same(awayPursuer, reversedRoles.GetTacklerAt(homeCarrier.Position));
    }

    [Fact]
    public void LooseBallReleasesBlockAndBothPlayersEnterRecoveryState()
    {
        var defender = new PlayerEntity(null!,
            new PlayerSpawn(new Vector2(160f, 8f), 4, 0f, TeamId.Home));
        var blocker = new PlayerEntity(null!,
            new PlayerSpawn(new Vector2(160f, 0f), 0, 0f, TeamId.Away));
        var blocks = new KickoffBlocking([defender], [blocker]);
        PlayerEntity[] players = [defender, blocker];
        Vector2 ball = new(160f, -20f);

        blocks.Update(0.05f, ball, -170f, 350f, players);
        Assert.Equal(1, blocks.ActiveCount);
        Assert.Equal(PlayerPlayState.Blocking, blocker.PlayState);

        blocks.Update(0.05f, ball, -170f, 350f, players,
            pursueLooseBall: true);
        Assert.Equal(0, blocks.ActiveCount);
        Assert.Equal(PlayerPlayState.Recovering, defender.PlayState);
        Assert.Equal(PlayerPlayState.Recovering, blocker.PlayState);
        Assert.True(blocker.CanRecoverBall);
    }

    [Fact]
    public void SecondReturnerCanRecoverLiveFumble()
    {
        var play = new KickoffPlay(new ActionResolver(
            new ScriptedActionRandom(6, 1, 6, 1)),
            kickRandom: new ScriptedActionRandom(0, 0));
        play.Begin(Kicker, Returner);
        play.Update(2.7f, Returner);
        Assert.Equal(KickoffPhase.Return, play.Phase);

        Vector2 fumbleSpot = new(160f, 15f);
        play.FumbleAt(fumbleSpot);
        Assert.Equal(KickoffPhase.Loose, play.Phase);
        Assert.Equal(LooseBallOrigin.Fumble, play.Ball.LooseOrigin);
        play.Update(0.05f, Returner,
            [new BallPickupCandidate(17, fumbleSpot,
                PlayerAttributes.KickoffReturnTeam(6))]);

        Assert.Equal(KickoffPhase.Return, play.Phase);
        Assert.Equal(17, play.Ball.CarrierId);
        Assert.Equal(17, play.LastCatchPlayerId);
        Assert.Equal(KickoffEndReason.None, play.EndReason);
    }

    [Fact]
    public void AssignedBlockerContinuesEngagementDuringFumble()
    {
        var defender = new PlayerEntity(null!,
            new PlayerSpawn(new Vector2(160f, 8f), 4, 0f, TeamId.Home));
        var blocker = new PlayerEntity(null!,
            new PlayerSpawn(new Vector2(160f, 0f), 0, 0f, TeamId.Away));
        var blocks = new KickoffBlocking([defender], [blocker]);
        PlayerEntity[] players = [defender, blocker];
        Vector2 ball = new(160f, -20f);
        blocks.Update(0.05f, ball, -170f, 350f, players);
        Assert.Equal(1, blocks.ActiveCount);

        blocks.Update(0.05f, ball, -170f, 350f, players,
            pursueLooseBall: false);
        Assert.Equal(1, blocks.ActiveCount);
        Assert.Equal(PlayerPlayState.Blocking, blocker.PlayState);
        Assert.False(blocker.CanRecoverBall);
    }

    [Fact]
    public void CriticalResultsShedOrPancake()
    {
        var shed = new BlockContest(4, 6, 5, 5,
            new ActionResolver(new ScriptedActionRandom(1, 10)));
        Assert.Equal(BlockOutcome.DefenderPancakes, shed.Update(0.5f,
            new Vector2(0, 8), new Vector2(0, 0), new Vector2(0, -20)));
        Assert.Equal(ActionOutcome.CriticalFailure, shed.LastResult!.Outcome);

        var pancake = new BlockContest(7, 5, 5, 5,
            new ActionResolver(new ScriptedActionRandom(10, 1)));
        Assert.Equal(BlockOutcome.BlockerPancakes, pancake.Update(0.5f,
            new Vector2(0, 8), new Vector2(0, 0), new Vector2(0, -20)));
        Assert.Equal(ActionOutcome.CriticalSuccess, pancake.LastResult!.Outcome);
    }

    [Fact]
    public void GradedPushMovesBothPlayersOverTheFollowingInterval()
    {
        var contest = new BlockContest(5, 5, 6, 5,
            new ActionResolver(new ScriptedActionRandom(8, 4, 5, 5)));
        Vector2 coverage = new(0, 8), blocker = new(0, 0), carrier = new(0, -20);
        Assert.Equal(BlockOutcome.Active, contest.Update(0.5f, coverage, blocker, carrier));
        Assert.Equal(ActionOutcome.MinorSuccess, contest.LastResult!.Outcome);
        Assert.Equal(Vector2.Zero, contest.MovementDelta);
        contest.Update(0.25f, coverage, blocker, carrier);
        Assert.InRange(contest.MovementDelta.Y, 0.3f, 0.7f);
    }

    [Fact]
    public void DefenderGroundWinPushesBothPlayersBackDuringTheNextInterval()
    {
        var contest = new BlockContest(5, 5, 5, 6,
            new ActionResolver(new ScriptedActionRandom(3, 8)));
        Vector2 defender = new(0f, 8f), blocker = Vector2.Zero;
        Assert.Equal(BlockOutcome.Active,
            contest.Update(0.5f, defender, blocker, new Vector2(0f, -20f)));
        Assert.Equal(BlockExchangeOutcome.DefenderGainsGround, contest.LastExchange);
        contest.Update(0.25f, defender, blocker, new Vector2(0f, -20f));
        Assert.True(contest.MovementDelta.Y < 0f);
    }

    [Fact]
    public void BlockChecksUseSimulationTimeAndReleaseAtHoldLimit()
    {
        var largeRandom = new ScriptedActionRandom(5, 5, 5, 5);
        var smallRandom = new ScriptedActionRandom(5, 5, 5, 5);
        var large = new BlockContest(5, 5, 5, 5, new ActionResolver(largeRandom));
        var small = new BlockContest(5, 5, 5, 5, new ActionResolver(smallRandom));
        Vector2 coverage = new(0, 8), blocker = new(0, 0), carrier = new(0, -20);
        large.Update(1.25f, coverage, blocker, carrier);
        for (int i = 0; i < 25; i++) small.Update(0.05f, coverage, blocker, carrier);
        Assert.Equal(BlockOutcome.Released, large.Outcome);
        Assert.Equal(large.Outcome, small.Outcome);
        Assert.Equal(4, largeRandom.Calls);
        Assert.Equal(largeRandom.Calls, smallRandom.Calls);
    }

    [Fact]
    public void BlockReleasesOnSeparationOrCarrierPassing()
    {
        var separated = new BlockContest(5, 5, 5, 5,
            new ActionResolver(new ScriptedActionRandom()));
        Assert.Equal(BlockOutcome.Released, separated.Update(0.05f,
            new Vector2(0, 20), new Vector2(0, 0), new Vector2(0, -20)));
        var passed = new BlockContest(5, 5, 5, 5,
            new ActionResolver(new ScriptedActionRandom()));
        Assert.Equal(BlockOutcome.Released, passed.Update(0.05f,
            new Vector2(0, 8), new Vector2(0, 0), new Vector2(0, 23)));
    }

    [Fact]
    public void EngagementMotionClampsAtFieldEdgesAndOtherPlayers()
    {
        Vector2 shift = EngagementMotion.AllowedShift(new Vector2(0, 5),
            new Vector2(160, 8), new Vector2(160, 0), -170f, 350f, []);
        Assert.Equal(5f, shift.Y);
        Vector2 stopped = EngagementMotion.AllowedShift(new Vector2(0, 5),
            new Vector2(48, 8), new Vector2(48, 0), -170f, 350f,
            [new Vector2(48, 12)]);
        Assert.True(stopped.Y < 5f);
    }

    [Fact]
    public void TackleAndCatchUseDistanceBasedCollision()
    {
        Assert.True(KickoffPlay.Near(new Vector2(0, 0), new Vector2(8f, 0),
            BlockContest.TackleRadius));
        Assert.True(KickoffPlay.Near(new Vector2(0, 0), new Vector2(10.5f, 0),
            BlockContest.TackleRadius));
        Assert.False(KickoffPlay.Near(new Vector2(0, 0), new Vector2(12f, 0),
            BlockContest.TackleRadius));
        Assert.True(KickoffPlay.Near(Returner, Returner + new Vector2(0, 6),
            KickoffPlay.CatchRadius));
        Assert.False(KickoffPlay.Near(Returner, Returner + new Vector2(0, 8),
            KickoffPlay.CatchRadius));
    }
}
