using System.Numerics;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class CoinTossLayoutTests
{
    [Fact]
    public void CaptainsFaceAcrossMidfieldAndOfficialsFormAnArchAboveThem()
    {
        Vector2[] home = Enumerable.Range(0, 5)
            .Select(index => CoinTossLayout.CaptainPosition(TeamId.Home, index))
            .ToArray();
        Vector2[] away = Enumerable.Range(0, 5)
            .Select(index => CoinTossLayout.CaptainPosition(TeamId.Away, index))
            .ToArray();

        Assert.All(home, position => Assert.Equal(128f, position.X));
        Assert.All(away, position => Assert.Equal(192f, position.X));
        for (int index = 0; index < 5; index++)
        {
            Assert.Equal(66f + index * CoinTossLayout.ShoulderSpacing, home[index].Y);
            Assert.Equal(home[index].Y, away[index].Y);
            Assert.True(CoinTossLayout.CaptainGatherPosition(TeamId.Home, index).X
                < home[index].X);
            Assert.True(CoinTossLayout.CaptainGatherPosition(TeamId.Away, index).X
                > away[index].X);
        }

        Vector2[] officials = Enumerable.Range(0, 4)
            .Select(index => CoinTossLayout.RefereePosition(index,
                new Vector2(160f, 90f))).ToArray();
        Assert.Equal(new Vector2(136f, 52f), officials[0]);
        Assert.Equal(new Vector2(148f, 40f), officials[1]);
        Assert.Equal(new Vector2(172f, 40f), officials[2]);
        Assert.Equal(new Vector2(184f, 52f), officials[3]);
        Assert.Equal(officials[CoinTossLayout.TossRefereeIndex],
            CoinTossLayout.TossRefereePosition);
        Assert.All(officials, position => Assert.True(position.Y < home[0].Y));
    }
}
