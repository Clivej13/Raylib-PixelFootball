using System.Numerics;

namespace RaylibPixelFootball.Game;

// Ceremony positions share the same world scale as the player and referee sprites.
internal static class CoinTossLayout
{
    public const int TossRefereeIndex = 2;
    public const float ShoulderSpacing = 12f;
    public const float CaptainWalkSeconds = 2.4f;
    private static readonly Vector2 Midfield = new(160f, 90f);

    public static Vector2 CaptainPosition(TeamId team, int index)
    {
        if (index is < 0 or >= 5)
            throw new ArgumentOutOfRangeException(nameof(index));
        return new Vector2(team == TeamId.Home ? 128f : 192f,
            66f + index * ShoulderSpacing);
    }

    public static Vector2 CaptainGatherPosition(TeamId team, int index)
    {
        if (index is < 0 or >= 5)
            throw new ArgumentOutOfRangeException(nameof(index));
        return new Vector2(team == TeamId.Home ? 80f : 240f,
            66f + index * ShoulderSpacing);
    }

    public static Vector2 WarmupRefereePosition(int index, Vector2 midfield)
    {
        if (index is < 0 or >= 4)
            throw new ArgumentOutOfRangeException(nameof(index));
        return midfield + new Vector2(-18f + index * ShoulderSpacing, 0f);
    }

    public static Vector2 RefereePosition(int index, Vector2 midfield)
    {
        if (index is < 0 or >= 4)
            throw new ArgumentOutOfRangeException(nameof(index));
        Vector2[] arch =
        [
            new(-24f, -38f), new(-12f, -50f),
            new(12f, -50f), new(24f, -38f)
        ];
        return midfield + arch[index];
    }

    public static Vector2 TossRefereePosition =>
        RefereePosition(TossRefereeIndex, Midfield);
}
