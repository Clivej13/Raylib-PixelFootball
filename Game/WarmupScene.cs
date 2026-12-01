using System.Numerics;

namespace RaylibPixelFootball.Game;

// Pregame presentation. Every roster member queues on their team's half,
// with the front player taking a drill turn before returning to the rear.
internal sealed class WarmupScene
{
    public const float CycleSeconds = 7.5f;
    private const float DrillStart = 0.32f;
    private const float DrillEnd = 0.5f;
    private readonly RosterActor[] _actors;
    private readonly List<DrillQueue> _queues = [];
    private bool _clearing;
    private float _elapsed;

    private sealed class DrillQueue
    {
        public required TeamId Team { get; init; }
        public required int Group { get; init; }
        public required RosterActor[] Actors { get; init; }

        public RosterActor Active(int cycle) => Actors[cycle % Actors.Length];

        public Vector2 Position(int index, float fieldTop, int cycle, float phase)
        {
            int place = (index - cycle % Actors.Length + Actors.Length) % Actors.Length;
            Vector2 front = RosterLayout.WarmupQueuePosition(Team, Group, 0, fieldTop);
            float direction = Team == TeamId.Away ? 1f : -1f;
            Vector2 end = front + new Vector2(0f, direction * 32f);
            Vector2 rear = RosterLayout.WarmupQueuePosition(Team, Group,
                Actors.Length - 1, fieldTop);
            if (place != 0)
            {
                float shift = Smooth((phase - 0.04f) / 0.27f);
                return front - new Vector2(0f, direction * (place - shift) * 10f);
            }
            if (phase < DrillStart)
                return Vector2.Lerp(front, end, Smooth(phase / DrillStart));
            if (phase < DrillEnd) return end;
            Vector2 outsideEnd = end + new Vector2(9f, 0f);
            Vector2 outsideRear = rear + new Vector2(9f, 0f);
            if (phase < 0.58f)
                return Vector2.Lerp(end, outsideEnd,
                    Smooth((phase - DrillEnd) / 0.08f));
            if (phase < 0.92f)
                return Vector2.Lerp(outsideEnd, outsideRear,
                    Smooth((phase - 0.58f) / 0.34f));
            return Vector2.Lerp(outsideRear, rear,
                Smooth((phase - 0.92f) / 0.08f));
        }
    }

    public WarmupScene(IReadOnlyList<RosterActor> actors) => _actors = [.. actors];

    public IReadOnlyList<RosterActor> Actors => _actors;
    public int QueueCount => _queues.Count;

    public void Begin(float fieldTop)
    {
        _elapsed = 0f;
        _queues.Clear();
        _clearing = false;
        foreach (TeamId team in Enum.GetValues<TeamId>())
        for (int group = 0; group < RosterLayout.GroupCount; group++)
        {
            RosterActor[] members = _actors
                .Where(actor => actor.Roster.Team == team
                    && actor.Member.GroupIndex == group).ToArray();
            if (members.Length == 0) continue;
            _queues.Add(new DrillQueue
            {
                Team = team,
                Group = group,
                Actors = members
            });
            for (int slot = 0; slot < members.Length; slot++)
                members[slot].Player.Reset(
                    RosterLayout.WarmupQueuePosition(team, group, slot, fieldTop),
                    team == TeamId.Away ? 4 : 0);
        }
    }

    public void Update(float deltaTime, float fieldTop, float fieldBottom)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0f)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        while (deltaTime > 0f)
        {
            float step = Math.Min(deltaTime, 0.05f);
            float previous = _elapsed;
            _elapsed += step;
            deltaTime -= step;
            int cycle = (int)(_elapsed / CycleSeconds);
            float phase = (_elapsed - cycle * CycleSeconds) / CycleSeconds;
            int priorCycle = (int)(previous / CycleSeconds);
            float priorPhase = (previous - priorCycle * CycleSeconds) / CycleSeconds;
            foreach (DrillQueue queue in _queues)
            {
                if (priorCycle == cycle && priorPhase < DrillStart
                    && phase >= DrillStart)
                {
                    PlayerAnimationKind action = DrillAction(queue.Active(cycle).Member);
                    if (action != PlayerAnimationKind.Run)
                        queue.Active(cycle).Player.StartAction(action, interrupt: true);
                }
                for (int index = 0; index < queue.Actors.Length; index++)
                    queue.Actors[index].Player.MoveWarmupTo(
                        queue.Position(index, fieldTop, cycle, phase), step);
            }
        }
    }

    public void BeginClear() => _clearing = true;

    private static PlayerAnimationKind DrillAction(RosterMember member) =>
        member.Position switch
        {
            RosterPosition.QB => PlayerAnimationKind.Throw,
            RosterPosition.K or RosterPosition.P => PlayerAnimationKind.Kick,
            RosterPosition.WR or RosterPosition.RB or RosterPosition.TE =>
                PlayerAnimationKind.CatchRac,
            RosterPosition.OL or RosterPosition.DL or RosterPosition.LB =>
                PlayerAnimationKind.Engage,
            _ => PlayerAnimationKind.Run
        };

    private static float Smooth(float value)
    {
        float t = Math.Clamp(value, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public IEnumerable<(Vector2 Position, int Frame)> VisibleBalls()
    {
        if (_clearing) yield break;
        int cycle = (int)(_elapsed / CycleSeconds);
        float phase = (_elapsed - cycle * CycleSeconds) / CycleSeconds;
        if (phase is < DrillStart or >= DrillEnd) yield break;
        float flight = Math.Clamp((phase - 0.35f) / 0.11f, 0f, 1f);
        foreach (TeamId team in Enum.GetValues<TeamId>())
        {
            PlayerEntity? Find(int group) => _queues
                .FirstOrDefault(queue => queue.Team == team && queue.Group == group)?
                .Active(cycle).Player;
            PlayerEntity? quarterback = Find(RosterLayout.GroupIndex(RosterPosition.QB));
            PlayerEntity? receiver = Find(RosterLayout.GroupIndex(RosterPosition.WR));
            PlayerEntity? kicker = Find(RosterLayout.GroupIndex(RosterPosition.K));
            if (quarterback is not null && receiver is not null)
            {
                Vector2 from = quarterback.Position - new Vector2(0f, 7f);
                Vector2 to = receiver.Position - new Vector2(0f, 8f);
                yield return (Vector2.Lerp(from, to, flight)
                    - new Vector2(0f, 5f * MathF.Sin(flight * MathF.PI)),
                    (int)(phase * 80f) % 8);
            }
            if (kicker is not null)
            {
                float direction = team == TeamId.Away ? 1f : -1f;
                yield return (kicker.Position + new Vector2(8f * flight,
                    direction * 28f * flight
                    - 5f * MathF.Sin(flight * MathF.PI)),
                    8 + (int)(phase * 70f) % 8);
            }
        }
    }
}
