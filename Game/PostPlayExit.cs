using System.Numerics;

namespace RaylibPixelFootball.Game;

// The next-play lists are empty for now. This keeps the selection rule ready
// for substitutions while walking every current player to their own sideline.
internal sealed class PostPlayExit
{
    private readonly List<(PlayerEntity Player, Vector2 Destination)> _departing = [];
    private readonly HashSet<PlayerEntity> _exited = [];
    private readonly HashSet<PlayerEntity> _departingPlayers = [];
    private readonly Dictionary<PlayerEntity, (float AnchorDistance, float StalledSeconds)> _stall = [];

    public int YieldCount { get; private set; }
    public (PlayerEntity Walker, PlayerEntity Yielded)? LastYieldPair { get; private set; }
    public bool Active { get; private set; }
    public int RemainingCount => _departing.Count - _exited.Count;
    public bool HasExited(PlayerEntity player) => _exited.Contains(player);

    public void Begin(IReadOnlyList<PlayerEntity> current,
        IReadOnlyCollection<PlayerEntity> nextHome,
        IReadOnlyCollection<PlayerEntity> nextAway,
        float fieldTop, float fieldBottom,
        Func<PlayerEntity, Vector2>? destinationForPlayer = null)
    {
        Reset();
        Active = true;
        for (int index = 0; index < current.Count; index++)
        {
            PlayerEntity player = current[index];
            bool stays = player.Team == TeamId.Home
                ? nextHome.Contains(player) : nextAway.Contains(player);
            if (stays) continue;
            // An engage clip loops for the live contest; release it for walk-off
            // even if an interrupted contest no longer has an active block record.
            if (player.Animation == PlayerAnimationKind.Engage)
                player.EndEngage();
            float x = player.Team == TeamId.Home ? 24f : 296f;
            float y = Math.Clamp(player.Position.Y + (index % 7 - 3) * 10f,
                fieldTop + PlayerEntity.DisplaySize,
                fieldBottom - PlayerEntity.DisplaySize);
            Vector2 destination = destinationForPlayer?.Invoke(player) ?? new Vector2(x, y);
            _departing.Add((player, destination));
            _departingPlayers.Add(player);
        }
    }

    public void Update(float deltaTime, float fieldTop, float fieldBottom,
        IReadOnlyList<PlayerEntity> fieldPlayers, bool openLanes = false,
        float speedMultiplier = 1f, PlayerEntity? heldPlayer = null)
    {
        if (!Active) return;
        PlayerEntity[] activePlayers = fieldPlayers
            .Where(player => !_exited.Contains(player)).ToArray();
        foreach (var (player, destination) in _departing)
        {
            if (_exited.Contains(player)) continue;
            if (ReferenceEquals(player, heldPlayer))
            {
                player.AnimateInPlace(deltaTime, activePlayers);
                continue;
            }
            player.WalkToSideline(destination, deltaTime, fieldTop, fieldBottom,
                openLanes ? [player] : activePlayers, speedMultiplier);
            if (!player.IsDowned
                && Vector2.DistanceSquared(player.Position, destination) <= 4f)
            {
                player.StandIdle();
                _exited.Add(player);
                _stall.Remove(player);
                continue;
            }
            if (!openLanes)
                ResolveStalledPair(player, destination, deltaTime, activePlayers);
        }
    }

    private void ResolveStalledPair(PlayerEntity walker, Vector2 destination,
        float deltaTime, IReadOnlyList<PlayerEntity> activePlayers)
    {
        if (walker.IsDowned || walker.Animation is not
            (PlayerAnimationKind.Idle or PlayerAnimationKind.Run
                or PlayerAnimationKind.RunWithBall))
        {
            _stall.Remove(walker);
            return;
        }

        PostPlayExitWeights weights = ActionProfiles.Weights.PostPlayExit;
        if (!_stall.TryGetValue(walker, out var state))
            state = (Vector2.Distance(walker.Position, destination), 0f);
        float distance = Vector2.Distance(walker.Position, destination);
        if (state.AnchorDistance - distance >= weights.MinimumProgress)
        {
            _stall[walker] = (distance, 0f);
            return;
        }

        state.StalledSeconds += deltaTime;
        if (state.StalledSeconds < weights.StallSeconds)
        {
            _stall[walker] = state;
            return;
        }

        float contact = PlayerCollision.MinimumSeparation + weights.ContactMargin;
        Vector2 exitDirection = Vector2.Normalize(destination - walker.Position);
        PlayerEntity? blocker = activePlayers
            .Where(other => !ReferenceEquals(other, walker)
                && _departingPlayers.Contains(other) && other.BlocksMovement
                && Vector2.DistanceSquared(other.Position, walker.Position)
                    <= contact * contact
                && Vector2.Dot(other.Position - walker.Position, exitDirection)
                    >= -weights.ContactMargin)
            .OrderBy(other => Vector2.DistanceSquared(other.Position, walker.Position))
            .FirstOrDefault();
        _stall[walker] = (distance, 0f);
        if (blocker is null) return;

        blocker.KnockDown(DownEvent.PostPlayCollision,
            weights.YieldDownSeconds, PlayerAnimationKind.BlockLoss);
        _stall.Remove(blocker);
        LastYieldPair = (walker, blocker);
        YieldCount++;
    }

    public void Reset()
    {
        Active = false;
        _departing.Clear();
        _exited.Clear();
        _departingPlayers.Clear();
        _stall.Clear();
        LastYieldPair = null;
        YieldCount = 0;
    }
}
