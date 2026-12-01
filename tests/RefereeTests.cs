using System.Buffers.Binary;
using System.Numerics;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class RefereeTests
{
    [Fact]
    public void CallSheetContainsThreeEightFrameClips()
    {
        string path = Path.Combine(AppContext.BaseDirectory,
            "Assets", "Sprites", "Officials", "football_referee_calls.png");
        using var stream = File.OpenRead(path);
        byte[] header = new byte[26];
        stream.ReadExactly(header);
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, header[..8]);
        Assert.Equal(24 * RefereeCrew.FrameSize,
            BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4)));
        Assert.Equal(RefereeCrew.FrameSize,
            BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4)));
    }

    [Fact]
    public void IdleSheetContainsEightDirectionsOfEightFrames()
    {
        string path = Path.Combine(AppContext.BaseDirectory,
            "Assets", "Sprites", "Officials", "football_referee_idle.png");
        using var stream = File.OpenRead(path);
        byte[] header = new byte[26];
        stream.ReadExactly(header);
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, header[..8]);
        Assert.Equal(64 * RefereeCrew.FrameSize,
            BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4)));
        Assert.Equal(RefereeCrew.FrameSize,
            BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4)));
    }

    [Fact]
    public void RunSheetContainsEightDirectionsOfEightFrames()
    {
        string path = Path.Combine(AppContext.BaseDirectory,
            "Assets", "Sprites", "Officials", "football_referee_run.png");
        using var stream = File.OpenRead(path);
        byte[] header = new byte[26];
        stream.ReadExactly(header);
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, header[..8]);
        Assert.Equal(64 * RefereeCrew.FrameSize,
            BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4)));
        Assert.Equal(RefereeCrew.FrameSize,
            BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4)));
    }

    [Fact]
    public void RunningOfficialsUseNorthAndSouthStripsAtSeventyMilliseconds()
    {
        var crew = new RefereeCrew();
        crew.Reset(new Vector2(160f, 100f), -170f, 350f);
        RefereeCrew.Official official = crew.Officials[0];
        crew.Update(0.069f, new Vector2(160f, 200f), -170f, 350f);
        Assert.True(official.IsRunning);
        Assert.Equal(4, official.Direction);
        Assert.Equal(32, official.RunSheetFrame);
        crew.Update(0.001f, new Vector2(160f, 200f), -170f, 350f);
        Assert.Equal(33, official.RunSheetFrame);
        crew.Update(0.49f, new Vector2(160f, 200f), -170f, 350f);
        Assert.Equal(32, official.RunSheetFrame);
        crew.Update(0.07f, new Vector2(160f, -100f), -170f, 350f);
        Assert.Equal(0, official.Direction);
        Assert.Equal(1, official.RunSheetFrame);
        crew.Update(0.07f, new Vector2(160f, official.Position.Y + 58f), -170f, 350f);
        Assert.False(official.IsRunning);
        Assert.Equal(0, official.RunFrame);
    }

    [Fact]
    public void IdleCyclesInLastTravelDirectionAndResetsWhenRunning()
    {
        var crew = new RefereeCrew();
        crew.Reset(new Vector2(160f, 100f), -170f, 350f);
        RefereeCrew.Official official = crew.Officials[0];
        crew.Update(0.099f, new Vector2(160f, 100f), -170f, 350f);
        Assert.False(official.IsRunning);
        Assert.Equal(32, official.IdleSheetFrame);
        crew.Update(0.001f, new Vector2(160f, 100f), -170f, 350f);
        Assert.Equal(33, official.IdleSheetFrame);
        crew.Update(0.7f, new Vector2(160f, 100f), -170f, 350f);
        Assert.Equal(32, official.IdleSheetFrame);

        crew.Update(0.05f, new Vector2(160f, -100f), -170f, 350f);
        Assert.True(official.IsRunning);
        Assert.Equal(0, official.Direction);
        Assert.Equal(0, official.IdleSheetFrame);
        crew.Update(0.1f, new Vector2(160f, official.Position.Y + 58f),
            -170f, 350f);
        Assert.False(official.IsRunning);
        Assert.Equal(1, official.IdleSheetFrame);
    }

    [Fact]
    public void OfficialsWaitAtMidfieldThenMoveToTheTossArch()
    {
        var crew = new RefereeCrew();
        crew.BeginConference(new Vector2(160f, 90f));
        Assert.Equal(4, crew.Officials.Count);
        Assert.Equal(4, crew.Officials.Select(official => official.Position)
            .Distinct().Count());
        Assert.All(crew.Officials, official =>
        {
            Assert.InRange(official.Position.X, 136f, 184f);
            Assert.Equal(90f, official.Position.Y);
            Assert.False(official.IsRunning);
            Assert.Null(official.Call);
        });
        Vector2[] positions = crew.Officials.Select(official => official.Position).ToArray();
        Assert.All(positions, position => Assert.Equal(90f, position.Y));
        crew.UpdateConference(0.1f);
        Assert.All(crew.Officials, official => Assert.Equal(1, official.IdleFrame));
        for (int index = 0; index < crew.Officials.Count; index++)
            Assert.Equal(positions[index], crew.Officials[index].Position);

        crew.MoveToTossFormation();
        for (int frame = 0; frame < 60; frame++)
            crew.UpdateConference(0.05f);
        for (int index = 0; index < crew.Officials.Count; index++)
            Assert.InRange(Vector2.Distance(crew.Officials[index].Position,
                CoinTossLayout.RefereePosition(index, new Vector2(160f, 90f))),
                0f, 0.01f);
        Assert.Equal(CoinTossLayout.TossRefereePosition,
            crew.Officials[CoinTossLayout.TossRefereeIndex].Position);

        crew.BeginCoinToss();
        RefereeCrew.Official tosser = crew.Officials[CoinTossLayout.TossRefereeIndex];
        Assert.Equal(RefereeCall.FlagThrow, tosser.Call);
        Assert.True(tosser.CoinToss);
        crew.UpdateConference(0.2f);
        Assert.True(tosser.CallSheetFrame > 0);
        Assert.All(crew.Officials.Where(official => !ReferenceEquals(official, tosser)),
            official => Assert.Null(official.Call));
        crew.UpdateConference(2f);
        Assert.Null(tosser.Call);
        Assert.False(tosser.CoinToss);

        crew.Reset(new Vector2(160f, 100f), -170f, 350f);
        Assert.All(crew.Officials, official =>
            Assert.True(official.Position.X < FieldPlayBounds.LeftSideline
                || official.Position.X > FieldPlayBounds.RightSideline));
    }

    [Fact]
    public void OfficialsFollowThePlayAndStayOutsideTheSidelines()
    {
        var crew = new RefereeCrew();
        crew.Reset(new Vector2(160f, 100f), -170f, 350f);
        Vector2 initial = crew.Officials[0].Position;
        crew.Update(1f, new Vector2(160f, 200f), -170f, 350f);
        Assert.True(crew.Officials[0].Position.Y > initial.Y);
        Assert.All(crew.Officials, official =>
            Assert.True(official.Position.X < FieldPlayBounds.LeftSideline
                || official.Position.X > FieldPlayBounds.RightSideline));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 8)]
    [InlineData(2, 16)]
    public void EachCallUsesItsOwnClipAndReturnsToStanding(
        int callValue, int firstFrame)
    {
        RefereeCall call = (RefereeCall)callValue;
        var crew = new RefereeCrew();
        crew.Reset(new Vector2(160f, 100f), -170f, 350f);
        crew.Signal(call, new Vector2(40f, 100f));
        RefereeCrew.Official official = crew.Officials.Single(entry => entry.Call == call);
        Assert.Equal(firstFrame, official.CallSheetFrame);
        crew.Update(0.1f, new Vector2(160f, 100f), -170f, 350f);
        Assert.True(official.CallSheetFrame > firstFrame);
        crew.Update(2f, new Vector2(160f, 100f), -170f, 350f);
        Assert.Null(official.Call);
        Assert.Equal(32, official.IdleSheetFrame);
    }
}
