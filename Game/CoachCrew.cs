using System.Numerics;

namespace RaylibPixelFootball.Game;

internal enum CoachAnimation { PlayCall, Celebrate, Frustrated }

internal sealed class CoachCrew
{
    internal const int CoachesPerTeam = RosterLayout.GroupCount + 1;
    private readonly Coach[] _coaches = [.. Enum.GetValues<TeamId>()
        .SelectMany(team => Enumerable.Range(-1, CoachesPerTeam)
            .Select(group => new Coach(team, group)))];
    private const float WalkSpeed = PlayerEntity.TopSpeedWorldUnitsPerSecond * 0.7f;
    private float _fieldTop;
    private bool _clearing;
    private TeamRoster? _homeRoster;
    private TeamRoster? _awayRoster;

    public void ConfigureRosters(TeamRoster home, TeamRoster away)
    {
        if (home.Team != TeamId.Home || away.Team != TeamId.Away)
            throw new ArgumentException("Coaches need both team rosters.");
        _homeRoster = home;
        _awayRoster = away;
    }

    public IReadOnlyList<Coach> Coaches => _coaches;
    public bool ClearComplete => _clearing && _coaches.All(coach =>
        Vector2.DistanceSquared(coach.Position, SidelineDestination(coach)) <= 0.0001f);

    public void BeginWarmups(float fieldTop)
    {
        _fieldTop = fieldTop;
        _clearing = false;
        foreach (Coach coach in _coaches)
        {
            coach.Position = RosterLayout.CoachWarmupPosition(
                RosterFor(coach.Team), coach.GroupIndex, fieldTop);
            coach.Direction = coach.Team == TeamId.Home ? 0 : 4;
            coach.Reset();
        }
    }

    public void TakeSidelines(float fieldTop)
    {
        _fieldTop = fieldTop;
        _clearing = false;
        foreach (Coach coach in _coaches)
        {
            coach.Position = SidelineDestination(coach);
            coach.Direction = coach.Team == TeamId.Home ? 2 : 6;
            coach.Reset();
        }
    }

    public void BeginClear() => _clearing = true;

    public void Clear(float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0f)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        BeginClear();
        while (deltaTime > 0f)
        {
            float step = Math.Min(deltaTime, 0.05f);
            deltaTime -= step;
            foreach (Coach coach in _coaches)
            {
                Vector2 offset = SidelineDestination(coach) - coach.Position;
                float distance = offset.Length();
                if (distance > 0.0001f)
                {
                    float travel = Math.Min(distance, WalkSpeed * step);
                    coach.Position += offset / distance * travel;
                    coach.Direction = travel >= distance
                        ? coach.Team == TeamId.Home ? 2 : 6
                        : PlayerEntity.DirectionFromMovement(offset);
                }
                else
                    coach.Direction = coach.Team == TeamId.Home ? 2 : 6;
                coach.Update(step);
            }
        }
    }

    private Vector2 SidelineDestination(Coach coach) =>
        RosterLayout.CoachSidelinePosition(RosterFor(coach.Team),
            coach.GroupIndex, _fieldTop);

    private TeamRoster RosterFor(TeamId team) => team == TeamId.Home
        ? _homeRoster ??= TeamRoster.Load(TeamId.Home)
        : _awayRoster ??= TeamRoster.Load(TeamId.Away);

    public void React(TeamId team, CoachAnimation animation)
    {
        foreach (Coach coach in _coaches.Where(coach => coach.Team == team))
            coach.Play(animation);
    }

    public void Update(float deltaTime)
    {
        foreach (Coach coach in _coaches) coach.Update(deltaTime);
    }

    internal sealed class Coach
    {
        private float _elapsed;

        public Coach(TeamId team, int groupIndex)
        {
            Team = team;
            GroupIndex = groupIndex;
        }

        public TeamId Team { get; }
        public int GroupIndex { get; }
        public Vector2 Position { get; internal set; }
        public int Direction { get; internal set; }
        public CoachAnimation Animation { get; private set; }
        public int Frame { get; private set; }
        public int SheetFrame => Direction * 8 + Frame;

        public void Reset()
        {
            Animation = CoachAnimation.PlayCall;
            Frame = 0;
            _elapsed = 0f;
        }

        public void Play(CoachAnimation animation)
        {
            Animation = animation;
            Frame = 0;
            _elapsed = 0f;
        }

        public void Update(float deltaTime)
        {
            if (!float.IsFinite(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            _elapsed += deltaTime;
            const float frameSeconds = 0.1f;
            while (_elapsed + 0.000001f >= frameSeconds)
            {
                _elapsed = Math.Max(0f, _elapsed - frameSeconds);
                if (Frame == 7 && Animation != CoachAnimation.PlayCall)
                {
                    Reset();
                    continue;
                }
                Frame = (Frame + 1) % 8;
            }
        }
    }
}
