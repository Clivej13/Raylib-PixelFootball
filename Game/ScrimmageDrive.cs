using System.Numerics;
using RaylibGameFramework.Input;

namespace RaylibPixelFootball.Game;

internal enum ScrimmagePhase { PreSnap, Handoff, Run, Dead }

internal sealed class ScrimmageDrive
{
    private const float HandoffSeconds = 0.71f;
    private const float MaxRunSeconds = 12f;
    private readonly ScrimmageMatchup _matchup;
    private readonly KickoffBlocking _blocking;
    private readonly TackleHandler _tackleHandler;
    private readonly TackleContactGate _tackleContacts = new();
    private TackleStruggle? _tackleStruggle;
    private PlayerEntity? _struggleTackler;
    private ActionResult? _lastTackleResult;
    private readonly Dictionary<string, PlayerEntity> _offense;
    private readonly Dictionary<string, PlayerEntity> _defense;
    private readonly PlayerEntity[] _players;
    private readonly float _fieldTop;
    private readonly float _fieldBottom;
    private readonly Vector2 _spot;
    private readonly int _direction;
    private readonly PlayerEntity _quarterback;
    private readonly PlayerEntity _runningBack;
    private PlayerEntity _controlledDefender;
    private float _elapsed;

    public ScrimmageDrive(ScrimmageMatchup matchup, Vector2 spot,
        Dictionary<string, PlayerEntity> offense,
        Dictionary<string, PlayerEntity> defense,
        float fieldTop, float fieldBottom,
        ActionResolver? resolver = null)
    {
        _matchup = matchup;
        _spot = spot;
        _offense = offense;
        _defense = defense;
        _players = [.. offense.Values, .. defense.Values];
        _fieldTop = fieldTop;
        _fieldBottom = fieldBottom;
        _direction = FieldPlayBounds.ScoringDirection(matchup.OffenseTeam);
        _quarterback = offense["QB"];
        _runningBack = offense[matchup.OffensePlay.BallCarrierSlot!];
        _controlledDefender = defense["LB-M"];
        ActionResolver sharedResolver = resolver ?? new ActionResolver();
        PlayerEntity[] blockers = offense
            .Where(entry => matchup.OffensePlay.Assignment(entry.Key).Action
                is ScrimmageAction.Block or ScrimmageAction.Stalk)
            .Select(entry => entry.Value).ToArray();
        _blocking = new KickoffBlocking(defense.Values.ToArray(), blockers,
            sharedResolver);
        _tackleHandler = new TackleHandler(sharedResolver);
    }

    public ScrimmagePhase Phase { get; private set; } = ScrimmagePhase.PreSnap;
    public float LinemenElapsed { get; private set; }
    public float SnapElapsed => Phase == ScrimmagePhase.Handoff ? _elapsed : HandoffSeconds;
    public Vector2 Spot => _spot;
    public Vector2 BallPosition => Phase switch
    {
        ScrimmagePhase.PreSnap => _spot,
        ScrimmagePhase.Handoff => _quarterback.Position - new Vector2(0f, 3f),
        _ => _runningBack.Position - new Vector2(0f, 3f)
    };
    public bool BallCarried => Phase is ScrimmagePhase.Handoff or ScrimmagePhase.Run;
    public PlayerEntity? Carrier => Phase switch
    {
        ScrimmagePhase.Handoff => _quarterback,
        ScrimmagePhase.Run => _runningBack,
        _ => null
    };
    public PlayerEntity Quarterback => _quarterback;
    public PlayerEntity RunningBack => _runningBack;
    public PlayerEntity ControlledDefender => _controlledDefender;
    public int ActiveBlockCount => _blocking.ActiveCount;
    public ActionResult? LastBlockResult => _blocking.LastResolution;
    public BlockExchangeOutcome? LastBlockExchange => _blocking.LastExchange;
    public ActionResult? LastTackleResult => _lastTackleResult;
    public int HandoffFrame => Math.Clamp((int)(_elapsed / HandoffSeconds
        * HandoffSpriteAssets.FrameCount), 0, HandoffSpriteAssets.FrameCount - 1);
    public bool HandoffVisible => Phase == ScrimmagePhase.Handoff;
    public bool Complete => Phase == ScrimmagePhase.Dead;
    public string Status => Phase switch
    {
        ScrimmagePhase.PreSnap => "ACE A GAP vs 4-3 COVER 2 MAN  |  K/RT: SNAP",
        ScrimmagePhase.Handoff => "HANDOFF  |  QB TO RUNNING BACK",
        ScrimmagePhase.Run => _matchup.PlayerSide == FormationSide.Offense
            ? "A GAP RUN  |  RUN TOWARD THE END ZONE"
            : "COVER 2 MAN  |  STOP THE RUNNER",
        _ => "PLAY OVER  |  OFFICIAL SPOTTING THE BALL"
    };

    public void Snap()
    {
        if (Phase != ScrimmagePhase.PreSnap)
            throw new InvalidOperationException("The ball has already been snapped.");
        Phase = ScrimmagePhase.Handoff;
        _elapsed = 0f;
        LinemenElapsed = 0f;
        _quarterback.SetBallCarrier(true);
    }

    public bool SwitchDefender()
    {
        if (_matchup.PlayerSide != FormationSide.Defense
            || Phase is ScrimmagePhase.PreSnap or ScrimmagePhase.Dead)
            return false;
        PlayerEntity? nearest = _defense.Values
            .Where(player => !player.IsDowned)
            .OrderBy(player => Vector2.DistanceSquared(
                player.Position, BallPosition))
            .FirstOrDefault();
        if (nearest is null || ReferenceEquals(nearest, _controlledDefender))
            return false;
        _controlledDefender = nearest;
        return true;
    }

    public void Update(InputController? input, float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0f)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        if (Phase == ScrimmagePhase.PreSnap)
        {
            if (input is not null && input.WasPressed("Kick")) Snap();
            else
            {
                LinemenElapsed += deltaTime;
                foreach (PlayerEntity player in _players)
                    player.AnimateInPlace(deltaTime);
                return;
            }
        }
        if (Phase == ScrimmagePhase.Dead)
        {
            foreach (PlayerEntity player in _players)
                player.AnimateInPlace(deltaTime, _players);
            return;
        }

        LinemenElapsed += deltaTime;
        if (input is not null && input.WasPressed("SwitchReturner"))
            SwitchDefender();
        if (_matchup.PlayerSide == FormationSide.Defense && input is not null)
        {
            if (input.WasPressed("BullRush"))
                _controlledDefender.StartAction(PlayerAnimationKind.BullRush);
            var defenderMovement = new Vector2(
                MathF.Abs(input.GetValue("MoveRight"))
                    - MathF.Abs(input.GetValue("MoveLeft")),
                MathF.Abs(input.GetValue("MoveDown"))
                    - MathF.Abs(input.GetValue("MoveUp")));
            _controlledDefender.Update(defenderMovement, deltaTime,
                _fieldTop, _fieldBottom, _players);
        }
        _elapsed += deltaTime;
        if (Phase == ScrimmagePhase.Handoff)
        {
            UpdateHandoffAssignments(deltaTime);
            _quarterback.AnimateInPlace(deltaTime, _players);
            _runningBack.AnimateInPlace(deltaTime, _players);
            if (_elapsed < HandoffSeconds) return;
            _quarterback.SetBallCarrier(false);
            _runningBack.SetBallCarrier(true);
            Phase = ScrimmagePhase.Run;
            _elapsed = 0f;
            return;
        }

        if (Phase != ScrimmagePhase.Run) return;
        Vector2 movement = _matchup.PlayerSide == FormationSide.Offense
            && input is not null
            ? new Vector2(MathF.Abs(input.GetValue("MoveRight"))
                - MathF.Abs(input.GetValue("MoveLeft")),
                MathF.Abs(input.GetValue("MoveDown"))
                - MathF.Abs(input.GetValue("MoveUp")))
            : CpuRunMovement();
        _runningBack.Update(movement, deltaTime, _fieldTop, _fieldBottom, _players);
        _quarterback.AnimateInPlace(deltaTime, _players);

        _blocking.Update(deltaTime, _runningBack.Position, _fieldTop,
            _fieldBottom, _players, _runningBack,
            controlledCoveragePlayer: _matchup.PlayerSide == FormationSide.Defense
                ? _controlledDefender : null);
        ResolveTackle(deltaTime);
        if (Phase != ScrimmagePhase.Run) return;
        if (FieldPlayBounds.CheckCarrier(_runningBack.Position,
            _matchup.OffenseTeam, _fieldTop, _fieldBottom) != KickoffEndReason.None
            || _elapsed >= MaxRunSeconds)
            End();
    }

    private Vector2 CpuRunMovement()
    {
        float gapX = _spot.X + _matchup.OffensePlay.RunGapLateralYards
            * PlayerEntity.WorldUnitsPerYard;
        float targetX = MathF.Abs(_runningBack.Position.Y - _spot.Y) < 35f
            ? gapX : _runningBack.Position.X;
        Vector2 target = new(targetX,
            _runningBack.Position.Y + _direction * 35f);
        Vector2 offset = target - _runningBack.Position;
        return offset.LengthSquared() > 0.001f
            ? Vector2.Normalize(offset) : Vector2.Zero;
    }

    private void UpdateHandoffAssignments(float deltaTime)
    {
        foreach (PlayerEntity player in _offense.Values)
            if (!ReferenceEquals(player, _runningBack)
                && !ReferenceEquals(player, _quarterback))
                player.AnimateInPlace(deltaTime, _players);

        foreach (var (slotId, player) in _defense)
        {
            if (_matchup.PlayerSide == FormationSide.Defense
                && ReferenceEquals(player, _controlledDefender))
                continue;
            ScrimmageAssignment assignment = _matchup.DefensePlay.Assignment(slotId);
            Vector2 target = assignment.Action switch
            {
                ScrimmageAction.Rush => Phase == ScrimmagePhase.Handoff
                    ? _quarterback.Position : _runningBack.Position,
                ScrimmageAction.Man when Phase == ScrimmagePhase.Handoff
                    => _offense[assignment.TargetSlot!].Position
                        + new Vector2(0f, _direction * 4f),
                ScrimmageAction.DeepHalf when Phase == ScrimmagePhase.Handoff
                    => new Vector2(_spot.X + (slotId == "S-L" ? -9f : 9f)
                        * PlayerEntity.WorldUnitsPerYard,
                        _spot.Y + _direction * 12f
                            * PlayerEntity.WorldUnitsPerYard),
                _ => _runningBack.Position
            };
            Vector2 offset = target - player.Position;
            Vector2 move = offset.LengthSquared() > 16f
                ? Vector2.Normalize(offset) : Vector2.Zero;
            player.Update(move, deltaTime, _fieldTop, _fieldBottom, _players);
        }
    }

    private void ResolveTackle(float deltaTime)
    {
        _tackleContacts.Advance(deltaTime);
        if (_tackleStruggle is not null)
        {
            if (_struggleTackler is null || _struggleTackler.IsDowned
                || !KickoffPlay.Near(_struggleTackler.Position,
                    _runningBack.Position, BlockContest.TackleRadius))
            {
                _struggleTackler?.EndEngage();
                _struggleTackler = null;
                _tackleStruggle = null;
            }
            else
            {
                PlayerEntity[] excluded =
                    [.. _tackleContacts.Excluded, _struggleTackler];
                PlayerEntity? assisting = _blocking.TakeTacklerAt(
                    _runningBack.Position, excluded);
                if (assisting is not null)
                {
                    ResolveTackleContact(assisting, assisting: true);
                    if (Complete) return;
                }
                TackleStruggleOutcome outcome =
                    _tackleStruggle!.Update(deltaTime);
                if (_tackleStruggle.LastResult is { } check)
                    _lastTackleResult = check.Action;
                if (outcome == TackleStruggleOutcome.Active) return;
                PlayerEntity tackler = _struggleTackler!;
                tackler.EndEngage();
                if (outcome == TackleStruggleOutcome.Tackled)
                    CompleteTackle(tackler,
                        _tackleStruggle.LastResult?.Effect
                            == TackleEffect.Dominant);
                else
                {
                    _tackleContacts.Mark(tackler);
                    tackler.StartAction(PlayerAnimationKind.BlockLoss,
                        interrupt: true);
                    TackleEffectWeights escape =
                        ActionProfiles.Weights.TackleEffects;
                    _runningBack.ApplyCatchControl(new ActionConsequence(
                        RecoverySeconds: escape.EscapeRecoverySeconds,
                        MomentumRetention: escape.EscapeMomentumRetention));
                    _runningBack.StartAction(
                        BreakTackleAnimations.ForEscapedWrap(),
                        interrupt: true);
                }
                _struggleTackler = null;
                _tackleStruggle = null;
                return;
            }
        }
        PlayerEntity? contact = _blocking.TakeTacklerAt(
            _runningBack.Position, _tackleContacts.Excluded);
        if (contact is not null)
            ResolveTackleContact(contact, assisting: false);
    }

    private void ResolveTackleContact(PlayerEntity tackler, bool assisting)
    {
        _tackleContacts.Mark(tackler);
        TackleResult tackle = _tackleHandler.Resolve(
            tackler.Attributes, _runningBack.Attributes);
        _lastTackleResult = tackle.Action;
        if (!assisting
            && BreakTackleAnimations.ForContact(tackle.Effect)
                is { } response)
            _runningBack.StartAction(response, interrupt: true);
        TackleEffectWeights effects = ActionProfiles.Weights.TackleEffects;
        switch (tackle.Effect)
        {
            case TackleEffect.Miss:
            case TackleEffect.Broken:
                tackler.KnockDown(DownEvent.MissedTackle,
                    effects.MissedTackleDownSeconds,
                    PlayerAnimationKind.BlockLoss);
                break;
            case TackleEffect.Glance:
                _runningBack.ApplyCatchControl(new ActionConsequence(
                    RecoverySeconds: effects.GlanceRecoverySeconds,
                    MomentumRetention: effects.GlanceMomentumRetention));
                break;
            case TackleEffect.Wrap:
            case TackleEffect.Controlled:
                if (!assisting)
                {
                    _tackleStruggle = new TackleStruggle(_tackleHandler,
                        tackler.Attributes, _runningBack.Attributes,
                        tackle.Effect == TackleEffect.Controlled ? 1 : 0);
                    _struggleTackler = tackler;
                    tackler.BeginEngage();
                }
                _runningBack.ApplyCatchControl(new ActionConsequence(
                    RecoverySeconds: effects.WrapRecoverySeconds,
                    MomentumRetention: effects.WrapMomentumRetention));
                break;
            case TackleEffect.Complete:
                CompleteTackle(tackler, dominant: false);
                break;
            case TackleEffect.Dominant:
                CompleteTackle(tackler, dominant: true);
                break;
        }
    }

    private void CompleteTackle(PlayerEntity tackler, bool dominant)
    {
        TackleEffectWeights effects = ActionProfiles.Weights.TackleEffects;
        _runningBack.KnockDown(DownEvent.Tackled, dominant
            ? effects.DominantTackleDownSeconds
            : effects.CompletedTackleDownSeconds);
        tackler.BeginTackleRecovery();
        End();
    }

    private void End()
    {
        Phase = ScrimmagePhase.Dead;
        _blocking.EndPlay();
        _struggleTackler?.EndEngage();
        _tackleStruggle = null;
        _struggleTackler = null;
        _runningBack.SetBallCarrier(false);
        _quarterback.SetBallCarrier(false);
    }
}
