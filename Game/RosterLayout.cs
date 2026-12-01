using System.Numerics;

namespace RaylibPixelFootball.Game;

internal static class RosterLayout
{
    public const int GroupCount = 9;

    public static int GroupIndex(RosterPosition position) => position switch
    {
        RosterPosition.QB => 0,
        RosterPosition.RB => 1,
        RosterPosition.WR => 2,
        RosterPosition.TE => 3,
        RosterPosition.OL => 4,
        RosterPosition.DL => 5,
        RosterPosition.LB => 6,
        RosterPosition.CB or RosterPosition.S => 7,
        RosterPosition.K or RosterPosition.P or RosterPosition.LS => 8,
        _ => throw new ArgumentOutOfRangeException(nameof(position))
    };

    private const int SidelineColumns = 4;
    private const float SidelineColumnSpacing = 12f;
    private const float SidelineRowSpacing = 14f;
    private const float SidelineGroupSpacing = 6f;
    private const float HeadCoachGap = 14f;
    // The portrait field is 520 world units tall at gameplay scale.
    private const float SidelineMidfieldOffset = 260f;

    public static Vector2 SidelinePosition(TeamRoster roster, RosterMember member,
        float fieldTop)
    {
        if (!roster.Players.Contains(member))
            throw new ArgumentException("Player is not on this roster.", nameof(member));
        RosterMember[] groupMembers = roster.Players
            .Where(player => player.GroupIndex == member.GroupIndex)
            .OrderBy(player => player.Position)
            .ThenBy(player => player.Depth)
            .ToArray();
        int ordinal = Array.IndexOf(groupMembers, member);
        int coachSlot = groupMembers.Length / 2;
        int slot = ordinal < coachSlot ? ordinal : ordinal + 1;
        return SidelineSlot(roster, member.GroupIndex, slot, fieldTop);
    }

    public static Vector2 CoachSidelinePosition(TeamRoster roster, int groupIndex,
        float fieldTop)
    {
        if (groupIndex is < -1 or >= GroupCount)
            throw new ArgumentOutOfRangeException(nameof(groupIndex));
        if (groupIndex >= 0)
        {
            int coachSlot = roster.Players.Count(player =>
                player.GroupIndex == groupIndex) / 2;
            return SidelineSlot(roster, groupIndex, coachSlot, fieldTop);
        }

        // The head coach stands in the reserved gap between offense and defense.
        int offensiveCount = roster.Players.Count(player => player.GroupIndex == 4);
        Vector2 lastOffense = SidelineSlot(roster, 4, offensiveCount, fieldTop);
        Vector2 firstDefense = SidelineSlot(roster, 5, 0, fieldTop);
        float x = SidelineColumn(roster.Team, 1);
        return new Vector2(x, (lastOffense.Y + firstDefense.Y) / 2f);
    }

    private static Vector2 SidelineSlot(TeamRoster roster, int groupIndex,
        int slot, float fieldTop)
    {
        int[] counts = Enumerable.Range(0, GroupCount)
            .Select(group => roster.Players.Count(player =>
                player.GroupIndex == group)).ToArray();
        int Rows(int count) => (count + 1 + SidelineColumns - 1)
            / SidelineColumns; // One slot belongs to the position coach.
        int precedingRows = counts.Take(groupIndex).Sum(Rows);
        int totalRows = counts.Sum(Rows);
        float span = (totalRows - 1) * SidelineRowSpacing
            + (GroupCount - 1) * SidelineGroupSpacing + HeadCoachGap;
        float firstY = fieldTop + SidelineMidfieldOffset - span / 2f;
        float y = firstY + precedingRows * SidelineRowSpacing
            + groupIndex * SidelineGroupSpacing
            + (groupIndex > 4 ? HeadCoachGap : 0f)
            + slot / SidelineColumns * SidelineRowSpacing;
        return new Vector2(SidelineColumn(roster.Team, slot % SidelineColumns), y);
    }

    private static float SidelineColumn(TeamId team, int column) =>
        team == TeamId.Home
            ? 6f + column * SidelineColumnSpacing
            : 314f - column * SidelineColumnSpacing;

    public static Vector2 WarmupPosition(TeamRoster roster, RosterMember member,
        float fieldTop)
    {
        RosterMember[] group = roster.Players
            .Where(player => player.GroupIndex == member.GroupIndex).ToArray();
        int slot = Array.IndexOf(group, member);
        if (slot < 0)
            throw new ArgumentException("Player is not on this roster.", nameof(member));
        return WarmupQueuePosition(roster.Team, member.GroupIndex, slot, fieldTop);
    }

    public static Vector2 WarmupQueuePosition(TeamId team, int group, int slot,
        float fieldTop)
    {
        if (group is < 0 or >= GroupCount || slot is < 0 or >= 11)
            throw new ArgumentOutOfRangeException();
        // Leave the end zones clear even for the longest position-group queue.
        float frontY = team == TeamId.Away
            ? fieldTop + 190f : fieldTop + 330f;
        float direction = team == TeamId.Away ? 1f : -1f;
        return new Vector2(64f + group * 24f,
            frontY - direction * slot * 10f);
    }

    public static Vector2 CoachWarmupPosition(TeamRoster roster, int groupIndex,
        float fieldTop)
    {
        // The reserved sideline slot keeps each coach clear of the drill queues.
        return CoachSidelinePosition(roster, groupIndex, fieldTop);
    }
}
