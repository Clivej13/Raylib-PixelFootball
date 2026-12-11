using System.Numerics;
using RaylibGameFramework.Input;

namespace RaylibPixelFootball.Game;

internal enum ScrimmageArrivalStage { Inactive, Gather, Huddle, Formation }

// A playable kickoff with full team rosters and position-group sidelines.
internal sealed class FieldScene
{
    private PlayerEntity[] _fieldPlayers = [];
    private PlayerEntity[] _sidelinePlayers = [];
    private RosterActor[] _rosterActors = [];
    private Dictionary<PlayerEntity, RosterActor> _rosterByPlayer = [];
    private WarmupScene? _warmups;
    private readonly CoachCrew _coaches = new();
    private CoachSpriteAssets? _coachSprites;
    private readonly HashSet<PlayerEntity> _returnedToSideline = [];
    private float _sidelineElapsed;
    private PlayerEntity? _runner;
    private PlayerEntity? _kicker;
    private PlayerEntity? _controlledCoverage;
    private readonly KickoffRunup _kickRunup = new();
    private readonly KickoffControl _kickControl = new();
    private KickoffUserRole _userRole = KickoffUserRole.Kick;
    private KickoffControlArtwork? _kickoffArtwork;
    private KickReturnPlay _play = PlayCatalog.Current.DefaultPlay;
    private PlayerEntity[] _assignedReturners = [];
    private int _selectedReturnerIndex;
    private PlayerEntity? ControlledReturner => _kickoff.Ball.IsCarried
        && _runner?.Team == TeamId.Away ? _runner
        : _assignedReturners.Length == 0
            ? null : _assignedReturners[_selectedReturnerIndex];
    private StadiumArtwork? _artwork;
    private PlayerSpriteAssets? _sprites;
    private BallSpriteAssets? _ballSprites;
    private PlayerMarkerAssets? _markers;
    private RefereeSpriteAssets? _refereeSprites;
    private readonly RefereeCrew _referees = new();
    private readonly ActionResolver _resolver = new();
    private readonly KickoffPlay _kickoff;
    private readonly TackleHandler _tackleHandler;
    private readonly BallSecurityHandler _securityHandler;
    private TackleStruggle? _tackleStruggle;
    private PlayerEntity? _struggleTackler;
    private PlayerEntity? _contactTackler;
    private PlayerEntity? _contactVictim;
    private TackleContactMovement? _contactMovement;
    private readonly TackleContactCue _contactCue = new();
    private readonly TackleContactGate _tackleContacts = new();
    private readonly PileRecoveryQueue _recoveryQueue = new();
    private readonly PostPlayExit _postPlayExit = new();
    private readonly PostPlaySpot _postPlaySpot = new();
    private PlayerEntity? _postPlayThrower;
    private readonly PostPlayExit _pregameExit = new();
    private readonly PostPlayExit _captainGather = new();
    private readonly Dictionary<PlayerEntity, Vector2> _captainWalkStarts = [];
    private bool _captainWalkActive;
    private float _captainWalkElapsed;
    private readonly PostPlayExit _captainExit = new();
    private readonly PostPlayExit _lineupEntrance = new();
    private readonly PostPlayExit _captainLineupEntrance = new();
    private KickReturnPlay? _pendingPlay;
    private ScrimmageMatchup? _scrimmageMatchup;
    private ScrimmageDrive? _scrimmageDrive;
    private readonly PostPlayExit _scrimmageGather = new();
    private readonly PostPlayExit _scrimmageLineup = new();
    private readonly PostPlayExit _scrimmageCornerLineup = new();
    private readonly Dictionary<PlayerEntity, Vector2> _scrimmageHuddleTargets = [];
    private readonly Dictionary<PlayerEntity, Vector2> _scrimmageFormationTargets = [];
    private ScrimmageArrivalStage _scrimmageArrival;
    private float _scrimmageHuddleElapsed;
    private readonly Dictionary<string, PlayerEntity> _scrimmageOffense = [];
    private readonly Dictionary<string, PlayerEntity> _scrimmageDefense = [];
    private Vector2 _scrimmageSpot;
    private int _observedCatchAttempts;
    private KickoffBlocking? _blocks;
    private KickoffBlocking? _reverseBlocks;
    private bool HomeHasReturnAssignment => _runner?.Team == TeamId.Home
        && (_kickoff.Phase == KickoffPhase.Return
            || _kickoff.Phase == KickoffPhase.Loose
                && _kickoff.Ball.LooseOrigin == LooseBallOrigin.Fumble);
    private KickoffBlocking? ActiveBlocks => HomeHasReturnAssignment
        ? _reverseBlocks : _blocks;
    private readonly FieldScroller _scroller;
    private readonly MarkerPlayback _markerPlayback = new();
    private readonly List<Vector2> _cameraTargets = [];

    public FieldScene(float scrollEdgeBuffer, float scrollScoringLead = 65f)
    {
        _scroller = new FieldScroller(180f, scrollEdgeBuffer,
            PlayerEntity.DisplaySize, scrollScoringLead);
        _kickoff = new KickoffPlay(_resolver);
        _tackleHandler = new TackleHandler(_resolver);
        _securityHandler = new BallSecurityHandler(_resolver);
    }

    public int FieldPlayerCount => _fieldPlayers.Length;
    public string PlayId => _play.Id;
    public int AssignedReturnerCount => _assignedReturners.Length;
    public KickoffUserRole UserRole => _userRole;
    public bool CanSwitchReturner => _userRole == KickoffUserRole.Receive
        && _assignedReturners.Length > 1
        && !HomeHasReturnAssignment && !_kickoff.Ball.IsCarried
        && _kickoff.Phase is not (KickoffPhase.Return or KickoffPhase.Dead);
    public int SelectedReturnerNumber => _selectedReturnerIndex + 1;
    public Vector2 ControlledReturnerPosition => ControlledReturner?.Position ?? PlayerPosition;
    public Vector2 ControlledCoveragePosition => _controlledCoverage?.Position ?? KickerPosition;
    public bool CanSwitchCoveragePlayer => _userRole == KickoffUserRole.Kick
        && _kickRunup.Complete
        && _kickoff.Phase is KickoffPhase.Flight or KickoffPhase.Bounce
            or KickoffPhase.Loose or KickoffPhase.Return;
    public int SidelinePlayerCount => _sidelinePlayers.Length + _returnedToSideline.Count;
    public int RosterPlayerCount => _rosterActors.Length;
    public int CaptainCount => _rosterActors.Count(actor => actor.Member.Captain);
    public IReadOnlyList<Vector2> CaptainPositions => _rosterActors
        .Where(actor => actor.Member.Captain)
        .Select(actor => actor.Player.Position).ToArray();
    public int CoachCount => _coaches.Coaches.Count;
    public bool PregameFieldClearComplete => _pregameExit.Active
        && _pregameExit.RemainingCount == 0 && _coaches.ClearComplete;
    public bool CaptainsGathered => _captainGather.Active
        && _captainGather.RemainingCount == 0;
    public bool CaptainsArrived => _captainWalkActive
        && _captainWalkElapsed >= CoinTossLayout.CaptainWalkSeconds;
    public bool LineupArrived => _lineupEntrance.Active
        && _lineupEntrance.RemainingCount == 0
        && _captainExit.Active && _captainExit.RemainingCount == 0
        && _captainLineupEntrance.Active
        && _captainLineupEntrance.RemainingCount == 0;
    public bool PostPlayFieldClearComplete => _postPlaySpot.Complete
        && _postPlayExit.Active && _postPlayExit.RemainingCount == 0;
    public bool ScrimmageLineupArrived => _scrimmageArrival
        == ScrimmageArrivalStage.Formation
        && _scrimmageLineup.RemainingCount == 0
        && _scrimmageCornerLineup.Active
        && _scrimmageCornerLineup.RemainingCount == 0;
    public bool ScrimmageFieldClearComplete => _scrimmageDrive?.Complete == true
        && _postPlaySpot.Complete && _postPlayExit.Active
        && _postPlayExit.RemainingCount == 0;
    public bool CanBeginScrimmageLineup => _scrimmageDrive is null
        ? PostPlayFieldClearComplete : ScrimmageFieldClearComplete;
    public bool HasScrimmagePresentation => _scrimmageDrive is not null;
    public Vector2 DeadScrimmageSpotPosition => _scrimmageDrive?.BallPosition
        ?? throw new InvalidOperationException("No scrimmage play has ended.");
    public string ScrimmageStatus => _scrimmageDrive?.Status
        ?? (_scrimmageArrival switch
        {
            ScrimmageArrivalStage.Gather => "OFFENSE HUDDLING  |  DEFENSE SETTING UP",
            ScrimmageArrivalStage.Huddle => "PLAY CALL IN THE HUDDLE",
            ScrimmageArrivalStage.Formation => "BREAK HUDDLE  |  LINE UP",
            _ => "PLAYERS COMING TO THE LINE OF SCRIMMAGE"
        });
    public ScrimmagePhase ScrimmagePhase => _scrimmageDrive?.Phase
        ?? ScrimmagePhase.PreSnap;
    public Vector2 ScrimmageSpotPosition => _postPlaySpot.SpotPosition;
    public ScrimmageSpot? NextScrimmageSpot => KickoffScrimmageSpot.Resolve(
        _kickoff.EndReason, _kickoff.Ball.WasPossessed ? _runner?.Team : null,
        _kickoff.BallPosition, FieldTop, FieldBottom);
    public Vector2 PlayerPosition => _runner?.Position ?? new Vector2(160, -82);
    public Vector2 KickerPosition => _kicker?.Position ?? Vector2.Zero;
    public PlayerAnimationKind KickerAnimation => _kicker?.Animation ?? PlayerAnimationKind.Idle;
    public bool CanAimKick => _userRole == KickoffUserRole.Kick
        && !_kickControl.Kicked && _kickoff.Phase == KickoffPhase.Windup;
    public float KickPower => _kickControl.Power;
    public float KickDirection => _kickControl.Direction;
    public string PlayerTeam => _runner?.Team.ToString() ?? "Away";
    public string PlayerAnimation => _runner?.AnimationName ?? "Idle";
    public string PlayerPlayStateName => _runner?.PlayState.ToString() ?? "Running";
    public int PlayerDirection => _runner?.DirectionIndex ?? 4;
    public int PlayerFrame => _runner?.FrameIndex ?? 0;
    public float CameraTop => _scroller.Top;
    public float CameraViewHeight => _scroller.ViewHeight;
    public string KickoffStatus => CanAimKick
        ? "KICKOFF  |  Aim and time your kick"
        : _kickoff.Phase == KickoffPhase.Dead
        && !_postPlaySpot.Complete
        ? _postPlaySpot.Stage switch
        {
            PostPlaySpotStage.Approach => "PLAY OVER  |  Official coming for the ball",
            PostPlaySpotStage.Throw => "PLAY OVER  |  Ball to the official",
            PostPlaySpotStage.Carry => "PLAY OVER  |  Official spotting the ball",
            _ => "PLAY OVER  |  Waiting for the official"
        }
        : _kickoff.Phase == KickoffPhase.Dead && !PostPlayFieldClearComplete
            ? "PLAY OVER  |  Players leaving the field"
            : _kickoff.Phase == KickoffPhase.Windup && !_kickRunup.Complete
                ? "KICKOFF  |  Kicker running up to the ball"
                : _userRole == KickoffUserRole.Receive
                    && _kickoff.Phase == KickoffPhase.Return
                    && _runner?.Team == TeamId.Away
                    ? "RETURN  |  Run toward the scoring end zone"
                    : _kickoff.Status;
    public string KickoffPhaseName => _kickoff.Phase.ToString();
    public bool IsKickoffDead => _kickoff.Phase == KickoffPhase.Dead;
    public int ActiveBlockCount => ActiveBlocks?.ActiveCount ?? 0;
    public string BallStateName => _kickoff.Ball.State.ToString();
    public BallPossessionState KickoffBallState => _kickoff.Ball.State;
    public Vector2 KickoffBallPosition => _kickoff.BallPosition;
    public float ReturnerRecovery => _runner?.RecoveryRemaining ?? 0f;
    public ActionResult? LastBlockResult => ActiveBlocks?.LastResolution;
    public ActionResult? LastCatchResult => _kickoff.LastCatchResult;
    public ActionResult? LastTackleResult { get; private set; }
    public ActionResult? LastSecurityResult { get; private set; }
    public ActionResult? LatestActionResult { get; private set; }
    public string LatestActionName { get; private set; } = "None";
    public float LastEngagementSeconds => ActiveBlocks?.LastEngagementSeconds ?? 0f;
    public float LastBlockDisplacementYards => ActiveBlocks?.LastDisplacementYards ?? 0f;

    public void AttachArtwork(StadiumArtwork artwork)
    {
        _artwork = artwork;
        _scroller.SetFieldBounds(artwork.GameplayFieldTop, artwork.GameplayFieldBottom);
    }

    public void AttachSprites(PlayerSpriteAssets assets)
    {
        _sprites = assets;
        TeamRoster home = TeamRoster.Load(TeamId.Home);
        TeamRoster away = TeamRoster.Load(TeamId.Away);
        _coaches.ConfigureRosters(home, away);
        _rosterActors = [.. new[] { home, away }.SelectMany(roster =>
            roster.Players.Select(member =>
            {
                Vector2 position = RosterLayout.SidelinePosition(roster, member, FieldTop);
                var spawn = new PlayerSpawn(position,
                    roster.Team == TeamId.Home ? 2 : 6, member.Depth % 8 * 0.1f,
                    roster.Team);
                PlayerAttributes attributes = member.KickoffSlot < 0
                    ? new PlayerAttributes()
                    : roster.Team == TeamId.Home
                        ? PlayerAttributes.KickoffCoverage(member.KickoffSlot)
                        : PlayerAttributes.KickoffReturnTeam(member.KickoffSlot);
                return new RosterActor(roster, member,
                    new PlayerEntity(assets, spawn, PlayerAnimationKind.Idle, attributes));
            }))];
        _rosterByPlayer = _rosterActors.ToDictionary(actor => actor.Player);
        _fieldPlayers = [.. new[] { home, away }.SelectMany(roster =>
            roster.KickoffLineup.Select(member =>
                _rosterActors.Single(actor => ReferenceEquals(actor.Member, member)).Player))];
        _sidelinePlayers = [.. _rosterActors
            .Where(actor => actor.Member.KickoffSlot < 0)
            .Select(actor => actor.Player)];
        _warmups = new WarmupScene(_rosterActors);
        _coaches.TakeSidelines(FieldTop);
        _kicker = _fieldPlayers[_play.KickerIndex];
        _runner = _fieldPlayers[_play.PrimaryReturnerIndex];
        _assignedReturners = _play.Returners.Select(index => _fieldPlayers[index]).ToArray();
        _selectedReturnerIndex = 0;
        _blocks = new KickoffBlocking(_fieldPlayers.Take(11).ToArray(),
            _fieldPlayers.Skip(11).ToArray(), _resolver);
        _reverseBlocks = new KickoffBlocking(_fieldPlayers.Skip(11).ToArray(),
            _fieldPlayers.Take(11).ToArray(), _resolver);
    }

    public void AttachBall(BallSpriteAssets ballSprites) => _ballSprites = ballSprites;

    public void AttachKickoffArtwork(KickoffControlArtwork artwork) =>
        _kickoffArtwork = artwork;

    public void AttachMarkers(PlayerMarkerAssets markers) => _markers = markers;

    public void AttachReferees(RefereeSpriteAssets referees) => _refereeSprites = referees;

    public void AttachCoaches(CoachSpriteAssets coaches) => _coachSprites = coaches;

    private void RestoreKickoffRoster()
    {
        if (_rosterActors.Length == 0) return;
        _fieldPlayers = [.. new[] { TeamId.Home, TeamId.Away }
            .SelectMany(team => _rosterActors
                .Where(actor => actor.Roster.Team == team
                    && actor.Member.KickoffSlot >= 0)
                .OrderBy(actor => actor.Member.KickoffSlot)
                .Select(actor => actor.Player))];
        _sidelinePlayers = _rosterActors
            .Where(actor => actor.Member.KickoffSlot < 0)
            .Select(actor => actor.Player).ToArray();
        _returnedToSideline.Clear();
        _scrimmageDrive = null;
        _scrimmageMatchup = null;
        _scrimmageOffense.Clear();
        _scrimmageDefense.Clear();
        _scrimmageGather.Reset();
        _scrimmageLineup.Reset();
        _scrimmageCornerLineup.Reset();
        _scrimmageHuddleTargets.Clear();
        _scrimmageFormationTargets.Clear();
        _scrimmageArrival = ScrimmageArrivalStage.Inactive;
        _postPlayExit.Reset();
        _postPlaySpot.Reset();
        _kicker = _fieldPlayers[_play.KickerIndex];
        _runner = _fieldPlayers[_play.PrimaryReturnerIndex];
        _assignedReturners = _play.Returners
            .Select(index => _fieldPlayers[index]).ToArray();
        _selectedReturnerIndex = 0;
    }

    public void BeginWarmups()
    {
        RestoreKickoffRoster();
        _pregameExit.Reset();
        _captainGather.Reset();
        _captainWalkStarts.Clear();
        _captainWalkActive = false;
        _captainWalkElapsed = 0f;
        _captainExit.Reset();
        _lineupEntrance.Reset();
        _captainLineupEntrance.Reset();
        _warmups?.Begin(FieldTop);
        _coaches.BeginWarmups(FieldTop);
        _referees.BeginConference(new Vector2(160f,
            (FieldTop + FieldBottom) / 2f));
    }

    public void UpdatePregameOfficials(float deltaTime) =>
        _referees.UpdateConference(deltaTime);

    public void BeginCoinToss() => _referees.BeginCoinToss();

    public void UpdateWarmups(float deltaTime)
    {
        _warmups?.Update(deltaTime, FieldTop, FieldBottom);
        _coaches.Update(deltaTime);
    }

    public void BeginFieldClear()
    {
        if (_pregameExit.Active) return;
        _warmups?.BeginClear();
        _coaches.BeginClear();
        _pregameExit.Begin(_rosterActors.Select(actor => actor.Player).ToArray(),
            [], [], FieldTop, FieldBottom,
            player => _rosterByPlayer[player].SidelinePosition(FieldTop));
    }

    public void UpdateFieldClear(float deltaTime)
    {
        _pregameExit.Update(deltaTime, FieldTop, FieldBottom,
            _rosterActors.Select(actor => actor.Player).ToArray(),
            openLanes: true, speedMultiplier: 1.5f);
        _coaches.Clear(deltaTime);
    }

    public void DrawWarmups(float zoomProgress)
    {
        if (_warmups is null || _artwork is null) return;
        float scale = _artwork.ZoomScale(zoomProgress);
        int playerSize = Math.Max(1, (int)MathF.Round(PlayerEntity.DisplaySize * scale));
        foreach (RosterActor actor in _warmups.Actors)
            actor.Player.DrawAt(_artwork.ToZoomedGameplayPosition(
                actor.Player.Position, zoomProgress), playerSize);
        if (_coachSprites is not null)
            foreach (CoachCrew.Coach coach in _coaches.Coaches)
                _coachSprites.Draw(coach, _artwork.ToZoomedGameplayPosition(
                    coach.Position, zoomProgress), PlayerEntity.DisplaySize * scale);
        if (_refereeSprites is not null)
            for (int index = 0; index < _referees.Officials.Count; index++)
            {
                RefereeCrew.Official official = _referees.Officials[index];
                _refereeSprites.DrawAt(official,
                    _artwork.ToZoomedGameplayPosition(
                        official.Position, zoomProgress),
                    RefereeCrew.DisplaySize * scale);
            }
        if (_ballSprites is not null)
            foreach (var (position, frame) in _warmups.VisibleBalls())
                _ballSprites.Draw(_artwork.ToZoomedGameplayPosition(position, zoomProgress),
                    frame, BallSpriteAssets.DisplaySize * scale);
    }

    public void SetTeamColors(string homeColor, string awayColor)
    {
        _sprites?.SetColors(homeColor, awayColor);
        _coachSprites?.SetColors(homeColor, awayColor);
    }

    public void BeginCaptainGather()
    {
        if (_captainGather.Active) return;
        PlayerEntity[] captains = _rosterActors
            .Where(actor => actor.Member.Captain)
            .Select(actor => actor.Player).ToArray();
        _captainGather.Begin(captains, [], [], FieldTop, FieldBottom,
            CaptainGatherPosition);
        _referees.MoveToTossFormation();
    }

    public void UpdateCaptainGather(float deltaTime)
    {
        BeginCaptainGather();
        _captainGather.Update(deltaTime, FieldTop, FieldBottom,
            _rosterActors.Select(actor => actor.Player).ToArray(),
            openLanes: true, speedMultiplier: 2f);
        if (CaptainsGathered)
            foreach (RosterActor actor in _rosterActors.Where(actor => actor.Member.Captain))
                actor.Player.FaceIdle(actor.Roster.Team == TeamId.Home ? 2 : 6);
    }

    public void BeginCaptainEntrance()
    {
        if (_captainWalkActive) return;
        _captainWalkStarts.Clear();
        foreach (RosterActor actor in _rosterActors.Where(actor => actor.Member.Captain))
            _captainWalkStarts.Add(actor.Player, actor.Player.Position);
        _captainWalkElapsed = 0f;
        _captainWalkActive = true;
    }

    public void UpdateCaptainEntrance(float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0f)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        BeginCaptainEntrance();
        _captainWalkElapsed = Math.Min(CoinTossLayout.CaptainWalkSeconds,
            _captainWalkElapsed + deltaTime);
        float progress = _captainWalkElapsed / CoinTossLayout.CaptainWalkSeconds;
        foreach (RosterActor actor in _rosterActors.Where(actor => actor.Member.Captain))
        {
            PlayerEntity player = actor.Player;
            player.MoveWarmupTo(Vector2.Lerp(_captainWalkStarts[player],
                CaptainTossPosition(player), progress), deltaTime);
            if (CaptainsArrived)
                player.FaceIdle(actor.Roster.Team == TeamId.Home ? 2 : 6);
        }
    }

    private Vector2 CaptainGatherPosition(PlayerEntity player)
    {
        RosterActor actor = _rosterByPlayer[player];
        int index = _rosterActors
            .Where(candidate => candidate.Roster.Team == player.Team
                && candidate.Member.Captain)
            .ToList().IndexOf(actor);
        return CoinTossLayout.CaptainGatherPosition(player.Team, index);
    }

    private Vector2 CaptainTossPosition(PlayerEntity player)
    {
        RosterActor actor = _rosterByPlayer[player];
        int index = _rosterActors
            .Where(candidate => candidate.Roster.Team == player.Team
                && candidate.Member.Captain)
            .ToList().IndexOf(actor);
        return CoinTossLayout.CaptainPosition(player.Team, index);
    }

    public void SkipPregameToCoin()
    {
        foreach (RosterActor actor in _rosterActors)
            actor.Player.Reset(actor.SidelinePosition(FieldTop),
                actor.Roster.Team == TeamId.Home ? 2 : 6);
        _coaches.TakeSidelines(FieldTop);
        _referees.PlaceAtTossFormation();
        _pregameExit.Reset();
        _captainGather.Reset();
        _captainWalkStarts.Clear();
        _captainWalkActive = true;
        _captainWalkElapsed = CoinTossLayout.CaptainWalkSeconds;
        foreach (RosterActor actor in _rosterActors.Where(actor => actor.Member.Captain))
        {
            actor.Player.Reset(CaptainTossPosition(actor.Player),
                actor.Roster.Team == TeamId.Home ? 2 : 6);
        }
    }

    public void DrawCoinCaptains() => DrawPregameCaptains(1f);

    public void DrawPregameCaptains(float zoom)
    {
        // Captains are roster players, so the presentation uses their actual positions.
        DrawWarmups(zoom);
    }

    public void BeginScrimmageLineup(ScrimmageMatchup matchup,
        ScrimmageSpot spot)
    {
        if (!CanBeginScrimmageLineup)
            throw new InvalidOperationException(
                "The previous play must be spotted and the field cleared first.");
        if (matchup.OffenseTeam != spot.Possession)
            throw new ArgumentException("The offense must have possession.");
        _scrimmageMatchup = matchup;
        _scrimmageDrive = null;
        _scrimmageSpot = spot.Position;
        _scrimmageOffense.Clear();
        _scrimmageDefense.Clear();
        _scrimmageHuddleTargets.Clear();
        _scrimmageFormationTargets.Clear();
        int direction = FieldPlayBounds.ScoringDirection(spot.Possession);
        AddLineup(matchup.OffenseFormation, matchup.OffenseTeam,
            _scrimmageOffense);
        AddLineup(matchup.DefenseFormation, matchup.DefenseTeam,
            _scrimmageDefense);
        _fieldPlayers = [.. _scrimmageOffense.Values, .. _scrimmageDefense.Values];
        _sidelinePlayers = _rosterActors
            .Where(actor => !_fieldPlayers.Contains(actor.Player))
            .Select(actor => actor.Player).ToArray();
        _returnedToSideline.Clear();
        _postPlayExit.Reset();
        _postPlaySpot.Reset();
        _scrimmageGather.Reset();
        _scrimmageLineup.Reset();
        _scrimmageCornerLineup.Reset();
        _scrimmageHuddleElapsed = 0f;
        foreach (PlayerEntity player in _fieldPlayers)
            player.Reset(player.Position,
                player.Team == matchup.OffenseTeam
                    ? direction > 0 ? 4 : 0
                    : direction > 0 ? 0 : 4);
        PlayerEntity quarterback = _scrimmageOffense["QB"];
        _scrimmageHuddleTargets.Add(quarterback,
            ScrimmageHuddleLayout.Offense(_scrimmageSpot, direction, -1, 10,
                FieldTop, FieldBottom));
        string[] offenseRing = _scrimmageOffense.Keys
            .Where(slot => slot != "QB").ToArray();
        for (int index = 0; index < offenseRing.Length; index++)
            _scrimmageHuddleTargets.Add(_scrimmageOffense[offenseRing[index]],
                ScrimmageHuddleLayout.Offense(_scrimmageSpot, direction,
                    index, offenseRing.Length, FieldTop, FieldBottom));
        _scrimmageHuddleTargets.Add(_scrimmageDefense["LB-M"],
            ScrimmageHuddleLayout.Defense(_scrimmageSpot, direction, -1, 8,
                FieldTop, FieldBottom));
        string[] defenseRing = _scrimmageDefense.Keys
            .Where(slot => slot != "LB-M" && !slot.StartsWith("CB-"))
            .ToArray();
        for (int index = 0; index < defenseRing.Length; index++)
            _scrimmageHuddleTargets.Add(_scrimmageDefense[defenseRing[index]],
                ScrimmageHuddleLayout.Defense(_scrimmageSpot, direction,
                    index, defenseRing.Length, FieldTop, FieldBottom));
        foreach (string cornerSlot in new[] { "CB-L", "CB-R" })
        {
            ScrimmageAssignment assignment = matchup.DefensePlay.Assignment(cornerSlot);
            float lateral = matchup.OffenseFormation.Slot(
                assignment.TargetSlot!).LateralYards;
            _scrimmageHuddleTargets.Add(_scrimmageDefense[cornerSlot],
                ScrimmageHuddleLayout.CornerWait(_scrimmageSpot,
                    direction, lateral, FieldTop, FieldBottom));
        }
        _scrimmageGather.Begin(_fieldPlayers, [], [],
            FieldTop, FieldBottom, player => _scrimmageHuddleTargets[player]);
        _scrimmageArrival = ScrimmageArrivalStage.Gather;
        _scroller.Reset();
        _scroller.Follow(_scrimmageSpot.Y);

        void AddLineup(ScrimmageFormation formation, TeamId team,
            Dictionary<string, PlayerEntity> lineup)
        {
            foreach (FormationSlot slot in formation.Slots)
            {
                RosterActor actor = _rosterActors.Single(candidate =>
                    candidate.Roster.Team == team
                    && candidate.Member.Position == slot.Position
                    && candidate.Member.Depth == slot.Depth
                    && candidate.Member.GameDayActive);
                lineup.Add(slot.Id, actor.Player);
                Vector2 position = slot.WorldPosition(_scrimmageSpot, direction);
                _scrimmageFormationTargets.Add(actor.Player, new Vector2(
                    Math.Clamp(position.X, FieldPlayBounds.LeftSideline + 3f,
                        FieldPlayBounds.RightSideline - 3f),
                    Math.Clamp(position.Y, FieldTop + 18f,
                        FieldBottom - 6f)));
            }
        }
    }

    public void UpdateScrimmageLineup(float deltaTime)
    {
        if (_scrimmageArrival == ScrimmageArrivalStage.Inactive) return;
        switch (_scrimmageArrival)
        {
            case ScrimmageArrivalStage.Gather:
                _scrimmageGather.Update(deltaTime, FieldTop, FieldBottom,
                    _fieldPlayers, openLanes: true, speedMultiplier: 3f);
                if (_scrimmageGather.RemainingCount == 0)
                {
                    _scrimmageArrival = ScrimmageArrivalStage.Huddle;
                    foreach (PlayerEntity player in _fieldPlayers)
                    {
                        Vector2 center = player.Team == _scrimmageMatchup!.OffenseTeam
                            ? _scrimmageHuddleTargets[_scrimmageOffense["QB"]]
                            : _scrimmageHuddleTargets[_scrimmageDefense["LB-M"]];
                        if (_scrimmageDefense.Values.Contains(player)
                            && _rosterByPlayer[player].Member.Position == RosterPosition.CB)
                            center = _scrimmageFormationTargets[
                                _scrimmageOffense[_scrimmageMatchup.DefensePlay
                                    .Assignment(_scrimmageDefense.Single(pair =>
                                        ReferenceEquals(pair.Value, player)).Key)
                                    .TargetSlot!]];
                        player.FaceIdle(PlayerEntity.DirectionFromMovement(
                            center - player.Position));
                    }
                }
                break;
            case ScrimmageArrivalStage.Huddle:
                foreach (PlayerEntity player in _fieldPlayers)
                    player.AnimateInPlace(deltaTime);
                _scrimmageHuddleElapsed += deltaTime;
                if (_scrimmageHuddleElapsed >= ScrimmageHuddleLayout.HoldSeconds)
                {
                    PlayerEntity[] corners =
                    [
                        _scrimmageDefense["CB-L"], _scrimmageDefense["CB-R"]
                    ];
                    _scrimmageLineup.Begin(_fieldPlayers
                        .Where(player => !corners.Contains(player)).ToArray(),
                        [], [], FieldTop, FieldBottom,
                        player => _scrimmageFormationTargets[player]);
                    _scrimmageArrival = ScrimmageArrivalStage.Formation;
                }
                break;
            case ScrimmageArrivalStage.Formation:
                _scrimmageLineup.Update(deltaTime, FieldTop, FieldBottom,
                    _fieldPlayers, openLanes: true, speedMultiplier: 3f);
                if (!_scrimmageCornerLineup.Active
                    && new[] { "WR-L", "WR-R" }.All(slot =>
                        ScrimmageHuddleLayout.ReceiverHasBroken(
                            _scrimmageOffense[slot].Position,
                            _scrimmageHuddleTargets[_scrimmageOffense[slot]])))
                    _scrimmageCornerLineup.Begin(
                        [_scrimmageDefense["CB-L"], _scrimmageDefense["CB-R"]],
                        [], [], FieldTop, FieldBottom,
                        player => _scrimmageFormationTargets[player]);
                _scrimmageCornerLineup.Update(deltaTime, FieldTop, FieldBottom,
                    _fieldPlayers, openLanes: true, speedMultiplier: 3f);
                break;
        }
        _scroller.CenterOn(_scrimmageSpot.Y);
        _referees.Update(deltaTime, _scrimmageSpot, FieldTop, FieldBottom);
        UpdateSidelines(deltaTime);
    }

    public void StartScrimmagePlay()
    {
        if (!ScrimmageLineupArrived || _scrimmageMatchup is null)
            throw new InvalidOperationException(
                "The scrimmage lineup must arrive before the snap.");
        int offenseFacing = FieldPlayBounds.ScoringDirection(
            _scrimmageMatchup.OffenseTeam) > 0 ? 4 : 0;
        foreach (PlayerEntity player in _scrimmageOffense.Values)
            player.FaceIdle(offenseFacing);
        foreach (PlayerEntity player in _scrimmageDefense.Values)
            player.FaceIdle((offenseFacing + 4) % 8);
        _scrimmageDrive = new ScrimmageDrive(_scrimmageMatchup,
            _scrimmageSpot, _scrimmageOffense, _scrimmageDefense,
            FieldTop, FieldBottom);
    }

    public void UpdateScrimmage(InputController input, float deltaTime)
    {
        ScrimmageDrive drive = _scrimmageDrive
            ?? throw new InvalidOperationException("No scrimmage play is active.");
        if (!drive.Complete)
            drive.Update(input, deltaTime);
        if (drive.Complete)
        {
            if (!_postPlaySpot.Active)
                _postPlaySpot.Begin(drive.RunningBack, drive.BallPosition,
                    _referees, FieldTop, FieldBottom);
            if (!_postPlayExit.Active)
                _postPlayExit.Begin(_fieldPlayers, [], [], FieldTop, FieldBottom,
                    player => _rosterByPlayer[player].SidelinePosition(FieldTop));
            _postPlayExit.Update(deltaTime, FieldTop, FieldBottom, _fieldPlayers,
                heldPlayer: _postPlaySpot.BallReceived
                    ? null : drive.RunningBack);
            if (!_postPlaySpot.Complete)
                _postPlaySpot.Update(deltaTime, drive.RunningBack.Position,
                    FieldTop, FieldBottom);
            foreach (PlayerEntity player in _fieldPlayers)
                if (_postPlayExit.HasExited(player)
                    && _returnedToSideline.Add(player))
                    player.Reset(_rosterByPlayer[player].SidelinePosition(FieldTop),
                        player.Team == TeamId.Home ? 2 : 6);
        }
        else
            _referees.Update(deltaTime, drive.BallPosition,
                FieldTop, FieldBottom);
        if (drive.Complete)
        {
            _scroller.RestoreDefaultView(deltaTime);
            _scroller.CenterOn(_postPlaySpot.BallPosition.Y);
        }
        else
            _scroller.Follow(drive.BallPosition.Y,
                FieldPlayBounds.ScoringDirection(_scrimmageMatchup!.OffenseTeam));
        UpdateSidelines(deltaTime);
    }

    public void UpdateDeadBall(InputController input, float deltaTime)
    {
        if (_scrimmageDrive is null) Update(input, deltaTime);
        else UpdateScrimmage(input, deltaTime);
    }

    public void DrawScrimmage()
    {
        if (_artwork is null)
            throw new InvalidOperationException("Field artwork is not attached.");
        _artwork.DrawGameplayField();
        ScrimmageDrive? drive = _scrimmageDrive;
        PlayerEntity? selected = drive is null ? null
            : _scrimmageMatchup!.PlayerSide == FormationSide.Offense
                ? drive.RunningBack : drive.ControlledDefender;
        if (selected is not null && _markers is not null && !drive!.Complete)
        {
            if (ReferenceEquals(selected, drive.Carrier))
                _markers.DrawPair(selected.Position, _markerPlayback.Frame);
            else
            {
                _markers.DrawControlled(selected.Position, _markerPlayback.Frame);
                if (drive.Carrier is { } carrier)
                    _markers.DrawCarrier(carrier.Position, _markerPlayback.Frame);
            }
        }
        foreach (PlayerEntity player in _sidelinePlayers)
            player.Draw();
        foreach (PlayerEntity player in _returnedToSideline)
            player.Draw();
        if (_ballSprites is not null)
            foreach (var (position, frame) in SidelinePracticeBalls())
                _ballSprites.Draw(position, frame);
        if (_coachSprites is not null)
            foreach (CoachCrew.Coach coach in _coaches.Coaches)
                _coachSprites.Draw(coach, coach.Position);
        if (_refereeSprites is not null)
            foreach (RefereeCrew.Official official in _referees.Officials)
                _refereeSprites.Draw(official);
        foreach (PlayerEntity player in _fieldPlayers
            .Where(player => !_postPlayExit.HasExited(player))
            .OrderBy(player => player.Position.Y))
        {
            if (drive?.HandoffVisible == true
                && (ReferenceEquals(player, drive.Quarterback)
                    || ReferenceEquals(player, drive.RunningBack))
                && _sprites is not null)
                _sprites.DrawHandoff(
                    ReferenceEquals(player, drive.Quarterback)
                        ? HandoffRole.Quarterback : HandoffRole.RunningBack,
                    player.Team, drive.HandoffFrame,
                    player.Position, PlayerEntity.DisplaySize);
            else if (drive is not null
                && (drive.Phase == ScrimmagePhase.PreSnap
                    || drive.HandoffVisible
                        && ReferenceEquals(player, _scrimmageOffense["C"]))
                && _sprites is not null && _scrimmageMatchup is not null
                && player.Team == _scrimmageMatchup.OffenseTeam
                && _rosterByPlayer[player].Member.Position == RosterPosition.OL)
            {
                bool centerSnap = drive.HandoffVisible;
                _sprites.DrawLinemen(centerSnap ? LinemenAnimation.Snap
                        : LinemenAnimation.BlockingStance,
                    player.Team, player.DirectionIndex,
                    centerSnap ? drive.SnapElapsed : drive.LinemenElapsed,
                    player.Position, PlayerEntity.DisplaySize);
            }
            else
                player.Draw();
        }
        if (_postPlaySpot.BallVisible)
            _ballSprites?.Draw(_postPlaySpot.BallPosition, _postPlaySpot.BallFrame);
        else if (drive is null || !drive.BallCarried)
            _ballSprites?.Draw(drive?.BallPosition ?? _scrimmageSpot, 0);
    }

    public void BeginLineup(KickReturnPlay play)
    {
        _pendingPlay = play;
        PlayerEntity[] captains = _rosterActors
            .Where(actor => actor.Member.Captain)
            .Select(actor => actor.Player).ToArray();
        _captainExit.Begin(captains, [], [], FieldTop, FieldBottom,
            player => _rosterByPlayer[player].SidelinePosition(FieldTop));
        _captainLineupEntrance.Reset();
        _lineupEntrance.Begin(_fieldPlayers
                .Where(player => !_rosterByPlayer[player].Member.Captain).ToArray(),
            [], [], FieldTop, FieldBottom,
            player => play.Spawn(Array.IndexOf(_fieldPlayers, player)));
        _scroller.Reset();
        _scroller.Follow(play.Spawn(play.KickerIndex).Y);
    }

    public void UpdateLineup(float deltaTime)
    {
        if (!_lineupEntrance.Active) return;
        _captainExit.Update(deltaTime, FieldTop, FieldBottom,
            _rosterActors.Select(actor => actor.Player).ToArray(),
            openLanes: true, speedMultiplier: 3f);
        _lineupEntrance.Update(deltaTime, FieldTop, FieldBottom,
            _fieldPlayers, openLanes: true, speedMultiplier: 3f);
        if (_captainExit.RemainingCount == 0
            && !_captainLineupEntrance.Active && _pendingPlay is not null)
            _captainLineupEntrance.Begin(_fieldPlayers
                    .Where(player => _rosterByPlayer[player].Member.Captain).ToArray(),
                [], [], FieldTop, FieldBottom,
                player => _pendingPlay.Spawn(Array.IndexOf(_fieldPlayers, player)));
        _captainLineupEntrance.Update(deltaTime, FieldTop, FieldBottom,
            _fieldPlayers, openLanes: true, speedMultiplier: 3f);
        if (_pendingPlay is not null)
            _scroller.Follow(_pendingPlay.Spawn(_pendingPlay.KickerIndex).Y);
    }

    public void DrawLineup()
    {
        if (_artwork is null) return;
        _artwork.DrawFieldOverview();
        float scale = _artwork.ZoomScale(0f);
        int playerSize = Math.Max(1,
            (int)MathF.Round(PlayerEntity.DisplaySize * scale));
        foreach (RosterActor actor in _rosterActors.OrderBy(actor => actor.Player.Position.Y))
            actor.Player.DrawAt(_artwork.ToZoomedGameplayPosition(
                actor.Player.Position, 0f), playerSize);
        if (_ballSprites is not null && _pendingPlay is not null)
        {
            Vector2 contact = _pendingPlay.Spawn(_pendingPlay.KickerIndex);
            Vector2 returner = _pendingPlay.Spawn(_pendingPlay.PrimaryReturnerIndex);
            Vector2 direction = Vector2.Normalize(returner - contact);
            _ballSprites.Draw(_artwork.ToZoomedGameplayPosition(
                contact + direction * KickoffRunup.BallOffset, 0f), 0,
                BallSpriteAssets.DisplaySize * scale);
        }
        if (_coachSprites is not null)
            foreach (CoachCrew.Coach coach in _coaches.Coaches)
                _coachSprites.Draw(coach, _artwork.ToZoomedGameplayPosition(
                    coach.Position, 0f), PlayerEntity.DisplaySize * scale);
    }

    public void Reset(KickReturnPlay? play = null,
        KickoffUserRole role = KickoffUserRole.Kick)
    {
        if (_runner is null || _kicker is null) return;
        if (!Enum.IsDefined(role)) throw new ArgumentOutOfRangeException(nameof(role));
        _userRole = role;
        if (play is not null) _play = play;
        _returnedToSideline.Clear();
        _sidelineElapsed = 0f;
        foreach (PlayerEntity player in _sidelinePlayers)
        {
            RosterActor actor = _rosterByPlayer[player];
            player.Reset(actor.SidelinePosition(FieldTop),
                player.Team == TeamId.Home ? 2 : 6);
        }
        _coaches.TakeSidelines(FieldTop);
        _kicker = _fieldPlayers[_play.KickerIndex];
        _controlledCoverage = _kicker;
        _blocks?.EndPlay();
        _reverseBlocks?.EndPlay();
        _runner = _fieldPlayers[_play.PrimaryReturnerIndex];
        for (int index = 0; index < _fieldPlayers.Length; index++)
        {
            _fieldPlayers[index].Reset(_play.Spawn(index),
                index < 11 ? 0 : 4);
        }
        _assignedReturners = _play.Returners
            .Select(index => _fieldPlayers[index]).ToArray();
        _selectedReturnerIndex = _play.Returners.ToList().IndexOf(_play.PrimaryReturnerIndex);
        _blocks = new KickoffBlocking(_fieldPlayers.Take(11).ToArray(),
            _fieldPlayers.Where((player, index) => index >= 11
                && _play.Assignment(index) == KickReturnAssignment.Blocker).ToArray(), _resolver);
        _reverseBlocks = new KickoffBlocking(_fieldPlayers.Skip(11).ToArray(),
            _fieldPlayers.Take(11).ToArray(), _resolver);
        _observedCatchAttempts = 0;
        _markerPlayback.Reset();
        _tackleContacts.Reset();
        _recoveryQueue.Reset();
        _postPlayExit.Reset();
        _postPlaySpot.Reset();
        _postPlayThrower = null;
        _lineupEntrance.Reset();
        _captainExit.Reset();
        _captainLineupEntrance.Reset();
        _pendingPlay = null;
        _tackleStruggle = null;
        _struggleTackler = null;
        _contactTackler = null;
        _contactVictim = null;
        _contactMovement = null;
        _contactCue.Reset();
        LastTackleResult = null;
        LastSecurityResult = null;
        LatestActionResult = null;
        LatestActionName = "None";
        Vector2 kickSpot = _kicker.Position;
        _kickRunup.Begin(kickSpot, _runner.Position);
        _kickControl.Reset();
        if (_userRole == KickoffUserRole.Kick)
            _kickoff.BeginPlayerKick(_kickRunup.BallPosition, _runner.Position,
                0f, 0.5f, _runner.Attributes, FieldTop, FieldBottom);
        else
            _kickoff.BeginCpuKick(_kickRunup.BallPosition, _runner.Position,
                _runner.Attributes, FieldTop, FieldBottom);
        _kicker.Reset(_kickRunup.StartPosition,
            PlayerEntity.DirectionFromMovement(kickSpot - _kickRunup.StartPosition));
        _referees.Reset(kickSpot, FieldTop, FieldBottom);
        _scroller.Reset();
        _scroller.Follow(_kickoff.CameraTarget.Y);
    }

    public bool StartPlayerKick()
    {
        if (_kicker is null || _runner is null || !CanAimKick) return false;
        PlayerKick kick = _kickControl.Kick();
        _kickoff.BeginPlayerKick(_kickRunup.BallPosition, _runner.Position,
            kick.Direction, kick.Power, _runner.Attributes, FieldTop, FieldBottom);
        return true;
    }

    public void Update(InputController input, float deltaTime)
    {
        if (_runner is null || _kicker is null) return;
        _markerPlayback.Update(deltaTime);
        KickoffPhase previousPhase = _kickoff.Phase;
        if (_kickoff.Phase == KickoffPhase.Dead)
        {
            if (!_postPlaySpot.Active)
                _postPlaySpot.Begin(_postPlayThrower,
                    _postPlayThrower?.Position ?? _kickoff.BallPosition,
                    _referees, FieldTop, FieldBottom,
                    NextScrimmageSpot?.Position);
            if (!_postPlayExit.Active)
                _postPlayExit.Begin(_fieldPlayers, [], [], FieldTop, FieldBottom,
                    player => _rosterByPlayer[player].SidelinePosition(FieldTop));
            _postPlayExit.Update(deltaTime, FieldTop, FieldBottom, _fieldPlayers,
                heldPlayer: _postPlaySpot.BallReceived ? null : _postPlayThrower);
            if (_contactTackler is { } tackler && _contactVictim is { } deadVictim
                && _contactCue.Consume(deadVictim.Animation, deadVictim.FrameIndex))
                CompleteTackleAtContact(tackler);
            if (_contactMovement is { } deadContactMovement)
            {
                deadContactMovement.Update(deltaTime, FieldTop, FieldBottom);
                if (deadContactMovement.Complete) _contactMovement = null;
            }
            if (!_postPlaySpot.Complete)
                _postPlaySpot.Update(deltaTime, _runner.Position, FieldTop, FieldBottom);
            else
                _referees.Update(deltaTime, _runner.Position, FieldTop, FieldBottom);
            foreach (PlayerEntity player in _fieldPlayers)
                if (_postPlayExit.HasExited(player) && _returnedToSideline.Add(player))
                    player.Reset(_rosterByPlayer[player].SidelinePosition(FieldTop),
                        player.Team == TeamId.Home ? 2 : 6);
            _scroller.RestoreDefaultView(deltaTime);
            _scroller.CenterOn(_postPlaySpot.BallPosition.Y);
            UpdateSidelines(deltaTime);
            return;
        }

        if (_userRole == KickoffUserRole.Kick && !_kickControl.Kicked)
        {
            float horizontal = MathF.Abs(input.GetValue("MoveRight"))
                - MathF.Abs(input.GetValue("MoveLeft"));
            _kickControl.Update(deltaTime, horizontal);
            if (input.WasPressed("Kick")) StartPlayerKick();
            foreach (PlayerEntity player in _fieldPlayers)
                player.AnimateInPlace(deltaTime);
            UpdateSidelines(deltaTime);
            _referees.Update(deltaTime, _kickoff.BallPosition, FieldTop, FieldBottom);
            return;
        }

        if (!_kickRunup.Complete)
        {
            Vector2 next = _kickRunup.Update(deltaTime);
            _kicker.MoveWarmupTo(next, deltaTime);
            if (_kickRunup.Complete)
                _kicker.StartAction(PlayerAnimationKind.Kick);
            foreach (PlayerEntity player in _fieldPlayers)
                if (!ReferenceEquals(player, _kicker))
                    player.AnimateInPlace(deltaTime);
            UpdateSidelines(deltaTime);
            _referees.Update(deltaTime, _kickoff.BallPosition, FieldTop, FieldBottom);
            return;
        }

        if (input is not null && input.WasPressed("SwitchReturner"))
        {
            if (_userRole == KickoffUserRole.Receive) SwitchReturner();
            else SwitchCoveragePlayer();
        }
        PlayerEntity? controlledReturner = ControlledReturner;
        bool manualReturn = _userRole == KickoffUserRole.Receive
            && !HomeHasReturnAssignment && controlledReturner is not null;
        bool manualCoverage = _userRole == KickoffUserRole.Kick
            && _kickoff.Phase != KickoffPhase.Windup
            && _controlledCoverage is not null;
        float x = input is null ? 0f : MathF.Abs(input.GetValue("MoveRight"))
            - MathF.Abs(input.GetValue("MoveLeft"));
        float y = input is null ? 0f : MathF.Abs(input.GetValue("MoveDown"))
            - MathF.Abs(input.GetValue("MoveUp"));
        if (manualReturn && _kickoff.Phase == KickoffPhase.Return && input is not null)
            HandleActionInput(input, controlledReturner!);
        float previousRunnerY = _runner.Position.Y;
        int scoringDirection = FieldPlayBounds.ScoringDirection(_runner.Team);
        if (manualReturn)
        {
            if (_kickoff.Phase != KickoffPhase.Return)
                controlledReturner!.SetPlayState(PlayerPlayState.Recovering);
            controlledReturner!.Update(new Vector2(x, y), deltaTime,
                FieldTop, FieldBottom, _fieldPlayers);
        }
        if (manualCoverage)
        {
            if (input is not null && input.WasPressed("BullRush"))
                _controlledCoverage!.StartAction(PlayerAnimationKind.BullRush);
            _controlledCoverage!.SetPlayState(
                _kickoff.Phase is KickoffPhase.Bounce or KickoffPhase.Loose
                    ? PlayerPlayState.Recovering : PlayerPlayState.Running);
            _controlledCoverage.Update(new Vector2(x, y), deltaTime,
                FieldTop, FieldBottom, _fieldPlayers);
        }
        if (_kickoff.Phase == KickoffPhase.Return
            && !manualReturn
            && (!manualCoverage || !ReferenceEquals(_runner, _controlledCoverage)))
            _runner.Update(CpuCarrierMovement(_runner), deltaTime,
                FieldTop, FieldBottom, _fieldPlayers);
        bool movingTowardScore = _kickoff.Phase == KickoffPhase.Return
            && _kickoff.Ball.IsCarried
            && (_runner.Position.Y - previousRunnerY) * scoringDirection > 0.001f;
        if (_contactTackler is { } contactTackler && _contactVictim is { } victim
            && _contactCue.Consume(victim.Animation, victim.FrameIndex))
            CompleteTackleAtContact(contactTackler);

        SituationalWeights situation = ActionProfiles.Weights.Situational;
        bool contested = manualReturn && _fieldPlayers.Take(11).Any(player =>
            KickoffPlay.Near(player.Position, controlledReturner!.Position,
                situation.CatchCoverageRadius));
        var controlledCatchFactors = new CatchFactors(
            BallVelocity: situation.CatchBallVelocity,
            DefensiveCoverage: contested ? situation.CatchDefensiveCoverage : 0,
            DefensiveContact: manualReturn && _fieldPlayers.Take(11).Any(player =>
                KickoffPlay.Near(player.Position, controlledReturner!.Position,
                    situation.CatchContactRadius))
                ? situation.CatchDefensiveContact : 0,
            ReceiverMovement: x * x + y * y
                > situation.CatchMovementThresholdSquared
                ? situation.CatchReceiverMovement : 0,
            BodyPosition: manualReturn && controlledReturner!.DirectionIndex == 4
                ? situation.CatchBodyPosition : 0,
            CatchRadius: manualReturn
                && Vector2.DistanceSquared(controlledReturner!.Position,
                    _kickoff.PursuitTarget)
                    > situation.CatchRadiusPenaltyDistanceSquared
                ? situation.CatchRadius : 0);
        BallPickupCandidate[] candidates = _fieldPlayers
            .Select((player, index) => new { player, index })
            .Where(entry => entry.player.CanRecoverBall)
            .Select(entry => new BallPickupCandidate(entry.index, entry.player.Position,
                entry.player.Attributes,
                manualReturn && ReferenceEquals(entry.player, controlledReturner)
                    ? controlledCatchFactors
                    : new CatchFactors(BallVelocity: situation.CatchBallVelocity)))
            .ToArray();
        _kickoff.Update(deltaTime,
            controlledReturner?.Position ?? _runner.Position, candidates);
        if (_kickoff.Ball.CatchAttempts > _observedCatchAttempts
            && _kickoff.LastCatchResult is { } catchResult)
        {
            _observedCatchAttempts = _kickoff.Ball.CatchAttempts;
            LatestActionResult = catchResult;
            LatestActionName = "Catch";
            PlayerEntity catcher = _fieldPlayers[_kickoff.LastCatchPlayerId!.Value];
            catcher.ApplyCatchControl(ActionProfiles.Catching.ConsequenceFor(catchResult.Outcome));
            PlayerAnimationKind animation = catchResult.Outcome switch
            {
                ActionOutcome.CriticalFailure => PlayerAnimationKind.CatchDive,
                ActionOutcome.MinorSuccess or ActionOutcome.MajorSuccess => PlayerAnimationKind.CatchRac,
                ActionOutcome.CriticalSuccess => PlayerAnimationKind.CatchHigh,
                _ => PlayerAnimationKind.CatchStationary
            };
            catcher.StartAction(animation, interrupt: true);
            if (_kickoff.Ball.IsCarried)
            {
                catcher.SetBallCarrier(true);
                int assignedIndex = Array.IndexOf(_assignedReturners, catcher);
                if (assignedIndex >= 0) _selectedReturnerIndex = assignedIndex;
                if (catcher.Team == TeamId.Away)
                    foreach (PlayerEntity returner in _assignedReturners)
                        _blocks?.AddBlocker(returner);
                if (catcher.Team != _runner.Team)
                    ActiveBlocks?.EndPlay();
                _runner = catcher;
                scoringDirection = FieldPlayBounds.ScoringDirection(catcher.Team);
                movingTowardScore = false;
            }
        }

        SyncBallCarriers();
        if (_kickoff.Phase == KickoffPhase.Return)
        {
            KickoffEndReason boundary = FieldPlayBounds.CheckCarrier(
                _runner.Position, _runner.Team, FieldTop, FieldBottom);
            if (boundary != KickoffEndReason.None)
                _kickoff.EndReturn(boundary);
        }
        if (_kickoff.Phase != KickoffPhase.Dead)
            UpdateAi(deltaTime);
        if (_kickoff.Phase == KickoffPhase.Return)
            ResolveTackle(deltaTime);
        if (_contactMovement is { } contactMovement)
        {
            contactMovement.Update(deltaTime, FieldTop, FieldBottom);
            if (contactMovement.Complete) _contactMovement = null;
        }
        SyncBallCarriers();
        if (_kickoff.Phase == KickoffPhase.Dead)
        {
            _blocks?.EndPlay();
            _reverseBlocks?.EndPlay();
            _struggleTackler?.EndEngage();
            _tackleStruggle = null;
            _struggleTackler = null;
        }
        movingTowardScore |= _kickoff.Phase == KickoffPhase.Return
            && _kickoff.Ball.IsCarried
            && (_runner.Position.Y - previousRunnerY) * scoringDirection > 0.001f;
        if (_kickoff.Phase is KickoffPhase.Flight or KickoffPhase.Bounce
            or KickoffPhase.Loose)
            FrameKickCamera(deltaTime);
        else
        {
            _scroller.RestoreDefaultView(deltaTime);
            _scroller.Follow(_kickoff.CameraTarget.Y, scoringDirection,
                movingTowardScore);
        }
        UpdateSidelines(deltaTime);
        Vector2 refereeFocus = _kickoff.Phase is KickoffPhase.Windup
            or KickoffPhase.Flight or KickoffPhase.Bounce or KickoffPhase.Loose
            ? _kickoff.BallPosition : _runner.Position;
        _referees.Update(deltaTime, refereeFocus, FieldTop, FieldBottom);
        if (previousPhase != KickoffPhase.Dead && _kickoff.Phase == KickoffPhase.Dead)
        {
            _postPlayThrower = previousPhase == KickoffPhase.Return ? _runner : null;
            if (_kickoff.EndReason == KickoffEndReason.KickOutOfBounds)
                _referees.Signal(RefereeCall.FlagThrow, _kickoff.BallPosition);
            _referees.Signal(RefereeCall.Whistle, _runner.Position);
            ReactCoachesToPlayEnd();
        }
    }

    private void ReactCoachesToPlayEnd()
    {
        if (_runner is null) return;
        TeamId winner = _kickoff.EndReason switch
        {
            KickoffEndReason.EndZone => _runner.Team,
            KickoffEndReason.Safety or KickoffEndReason.Tackled
                or KickoffEndReason.OutOfBounds => _runner.Team == TeamId.Home
                    ? TeamId.Away : TeamId.Home,
            KickoffEndReason.KickOutOfBounds => TeamId.Away,
            _ => _runner.Team
        };
        if (_kickoff.EndReason is KickoffEndReason.EndZone
            or KickoffEndReason.Safety or KickoffEndReason.Tackled
            or KickoffEndReason.OutOfBounds or KickoffEndReason.KickOutOfBounds)
        {
            _coaches.React(winner, CoachAnimation.Celebrate);
            _coaches.React(winner == TeamId.Home ? TeamId.Away : TeamId.Home,
                CoachAnimation.Frustrated);
        }
    }

    private void UpdateSidelines(float deltaTime)
    {
        float previous = _sidelineElapsed;
        _sidelineElapsed += deltaTime;
        for (int index = 0; index < _rosterActors.Length; index++)
        {
            RosterActor actor = _rosterActors[index];
            PlayerEntity player = actor.Player;
            if (_fieldPlayers.Contains(player)
                && !_returnedToSideline.Contains(player))
                continue;
            player.AnimateInPlace(deltaTime);
            if (player.Animation != PlayerAnimationKind.Idle) continue;
            float offset = index * 0.19f;
            if ((int)((previous + offset) / 3f)
                == (int)((_sidelineElapsed + offset) / 3f))
                continue;
            PlayerAnimationKind action = actor.Member.Position switch
            {
                RosterPosition.QB => PlayerAnimationKind.Throw,
                RosterPosition.K or RosterPosition.P => PlayerAnimationKind.Kick,
                RosterPosition.WR or RosterPosition.RB or RosterPosition.TE =>
                    PlayerAnimationKind.CatchStationary,
                RosterPosition.OL or RosterPosition.DL or RosterPosition.LB =>
                    PlayerAnimationKind.Engage,
                _ => PlayerAnimationKind.CatchRac
            };
            player.StartAction(action);
        }
        if ((int)(previous / 3f) != (int)(_sidelineElapsed / 3f))
            StartSidelinePracticeCycle();
        _coaches.Update(deltaTime);
    }

    private void StartSidelinePracticeCycle()
    {
        foreach (TeamId team in Enum.GetValues<TeamId>())
        {
            RosterActor? Find(RosterPosition position, int depth) =>
                _rosterActors.FirstOrDefault(actor => actor.Roster.Team == team
                    && actor.Member.Position == position
                    && actor.Member.Depth == depth
                    && (!_fieldPlayers.Contains(actor.Player)
                        || _returnedToSideline.Contains(actor.Player)));
            Find(RosterPosition.QB, 1)?.Player.StartAction(
                PlayerAnimationKind.Throw, interrupt: true);
            Find(RosterPosition.QB, 2)?.Player.StartAction(
                PlayerAnimationKind.CatchStationary, interrupt: true);
            (Find(RosterPosition.K, 1) ?? Find(RosterPosition.P, 1))?.Player
                .StartAction(PlayerAnimationKind.Kick, interrupt: true);
        }
    }

    private IEnumerable<(Vector2 Position, int Frame)> SidelinePracticeBalls()
    {
        float phase = _sidelineElapsed % 3f;
        foreach (TeamId team in Enum.GetValues<TeamId>())
        {
            RosterActor? Find(RosterPosition position, int depth) =>
                _rosterActors.FirstOrDefault(actor => actor.Roster.Team == team
                    && actor.Member.Position == position && actor.Member.Depth == depth
                    && (!_fieldPlayers.Contains(actor.Player)
                        || _returnedToSideline.Contains(actor.Player)));
            RosterActor? passer = Find(RosterPosition.QB, 1);
            RosterActor? receiver = Find(RosterPosition.QB, 2);
            if (passer is not null && receiver is not null
                && phase is >= 0.35f and <= 1.1f)
            {
                float fraction = (phase - 0.35f) / 0.75f;
                Vector2 position = Vector2.Lerp(passer.Player.Position,
                    receiver.Player.Position, fraction)
                    - new Vector2(0f, 4f * MathF.Sin(fraction * MathF.PI));
                yield return (position, (int)(phase * 16f) % 8);
            }
            RosterActor? kicker = Find(RosterPosition.K, 1)
                ?? Find(RosterPosition.P, 1);
            if (kicker is not null && phase is >= 0.45f and <= 1.35f)
            {
                float fraction = (phase - 0.45f) / 0.9f;
                Vector2 position = kicker.Player.Position
                    + new Vector2(team == TeamId.Home ? 3f : -3f,
                        -24f * fraction - 4f * MathF.Sin(fraction * MathF.PI));
                yield return (position, 8 + (int)(phase * 14f) % 8);
            }
        }
    }

    private void FrameKickCamera(float deltaTime)
    {
        _cameraTargets.Clear();
        _cameraTargets.Add(_kickoff.BallPosition);
        PlayerEntity? focusPlayer = _userRole == KickoffUserRole.Kick
            ? _controlledCoverage
            : HomeHasReturnAssignment ? _runner : ControlledReturner;
        if (focusPlayer is not null)
            _cameraTargets.Add(focusPlayer.Position);
        _scroller.FrameTargets(_cameraTargets, deltaTime);
    }

    private void SyncBallCarriers()
    {
        for (int index = 0; index < _fieldPlayers.Length; index++)
            _fieldPlayers[index].SetBallCarrier(_kickoff.Ball.IsCarried
                && _kickoff.Ball.CarrierId == index);
    }

    private Vector2 CpuCarrierMovement(PlayerEntity carrier)
    {
        Vector2 target = FieldPlayBounds.ScoringTarget(carrier.Position,
            carrier.Team, FieldTop, FieldBottom);
        Vector2[] obstacles = _fieldPlayers
            .Where(player => !ReferenceEquals(player, carrier) && player.BlocksMovement)
            .Select(player => player.Position).ToArray();
        Vector2 waypoint = PlayerSteering.AroundPlayers(carrier.Position, target,
            obstacles, carrier.Position.X < 160f ? -1f : 1f, 0.0001f);
        Vector2 offset = waypoint - carrier.Position;
        return offset.LengthSquared() > 0.01f ? Vector2.Normalize(offset) : Vector2.Zero;
    }

    private float FieldTop => _artwork?.GameplayFieldTop ?? -170f;
    private float FieldBottom => _artwork?.GameplayFieldBottom ?? 350f;

    private void ResolveTackle(float deltaTime)
    {
        if (_runner is null || _contactTackler is not null) return;
        _tackleContacts.Advance(deltaTime);
        if (_tackleStruggle is not null
            && (_struggleTackler is null || _struggleTackler.IsDowned
                || !KickoffPlay.Near(_struggleTackler.Position, _runner.Position,
                    BlockContest.TackleRadius)))
        {
            _struggleTackler?.EndEngage();
            _tackleStruggle = null;
            _struggleTackler = null;
        }
        if (_tackleStruggle is not null)
        {
            // A second defender can finish a tackle while the first is still wrapping up.
            // Exclude the original tackler even after its retry timer expires.
            PlayerEntity[] excluded = [.. _tackleContacts.Excluded, _struggleTackler!];
            PlayerEntity? assistingTackler = ActiveBlocks?.TakeTacklerAt(
                _runner.Position, excluded);
            if (assistingTackler is not null)
            {
                ResolveTackleContact(assistingTackler, assisting: true);
                if (_contactTackler is not null) return;
            }
            TackleStruggleOutcome outcome = _tackleStruggle.Update(deltaTime);
            if (_tackleStruggle.LastResult is { } check && !ReferenceEquals(LastTackleResult, check.Action))
            {
                LastTackleResult = check.Action;
                LatestActionResult = check.Action;
                LatestActionName = "Tackle struggle";
            }
            if (outcome == TackleStruggleOutcome.Active) return;
            _struggleTackler?.EndEngage();
            if (outcome == TackleStruggleOutcome.Tackled && _struggleTackler is not null)
                BeginCompletedTackle(_struggleTackler,
                    _tackleStruggle.LastResult?.Effect == TackleEffect.Dominant);
            else
            {
                if (_struggleTackler is not null)
                    _tackleContacts.Mark(_struggleTackler);
                _struggleTackler?.StartAction(PlayerAnimationKind.BlockLoss, interrupt: true);
                TackleEffectWeights escape = ActionProfiles.Weights.TackleEffects;
                _runner.ApplyCatchControl(new ActionConsequence(
                    RecoverySeconds: escape.EscapeRecoverySeconds,
                    MomentumRetention: escape.EscapeMomentumRetention));
                _runner.StartAction(BreakTackleAnimations.ForEscapedWrap(),
                    interrupt: true);
            }
            _tackleStruggle = null;
            _struggleTackler = null;
            return;
        }

        PlayerEntity? tackler = ActiveBlocks?.TakeTacklerAt(
            _runner.Position, _tackleContacts.Excluded);
        if (tackler is not null)
            ResolveTackleContact(tackler, assisting: false);
    }

    private void ResolveTackleContact(PlayerEntity tackler, bool assisting)
    {
        if (_runner is null) return;
        _tackleContacts.Mark(tackler);
        TackleResult tackle = _tackleHandler.Resolve(tackler.Attributes, _runner.Attributes,
            [new ActionModifier("Unsecured ball",
                _kickoff.Ball.State == BallPossessionState.UnsecuredPossession
                    ? ActionProfiles.Weights.Situational.UnsecuredBall : 0)]);
        LastTackleResult = tackle.Action;
        LatestActionResult = tackle.Action;
        LatestActionName = assisting ? "Assist tackle" : "Tackle";
        if (!assisting
            && BreakTackleAnimations.ForContact(tackle.Effect) is { } carrierAnimation)
            _runner.StartAction(carrierAnimation, interrupt: true);
        switch (tackle.Effect)
        {
            case TackleEffect.Miss:
            case TackleEffect.Broken:
                tackler.KnockDown(DownEvent.MissedTackle,
                    ActionProfiles.Weights.TackleEffects.MissedTackleDownSeconds,
                    PlayerAnimationKind.BlockLoss);
                break;
            case TackleEffect.Glance:
                TackleEffectWeights glance = ActionProfiles.Weights.TackleEffects;
                _runner.ApplyCatchControl(new ActionConsequence(
                    RecoverySeconds: glance.GlanceRecoverySeconds,
                    MomentumRetention: glance.GlanceMomentumRetention));
                break;
            case TackleEffect.Wrap:
            case TackleEffect.Controlled:
                if (!assisting)
                {
                    _tackleStruggle = new TackleStruggle(_tackleHandler,
                        tackler.Attributes, _runner.Attributes,
                        tackle.Effect == TackleEffect.Controlled ? 1 : 0);
                    _struggleTackler = tackler;
                    tackler.BeginEngage();
                }
                TackleEffectWeights wrap = ActionProfiles.Weights.TackleEffects;
                _runner.ApplyCatchControl(new ActionConsequence(
                    RecoverySeconds: wrap.WrapRecoverySeconds,
                    MomentumRetention: wrap.WrapMomentumRetention));
                break;
            case TackleEffect.Complete:
                BeginCompletedTackle(tackler, dominant: false);
                break;
            case TackleEffect.Dominant:
                BeginCompletedTackle(tackler, dominant: true);
                break;
        }
    }

    private void BeginCompletedTackle(PlayerEntity tackler, bool dominant)
    {
        if (_runner is null) return;
        if (_struggleTackler is not null
            && !ReferenceEquals(_struggleTackler, tackler))
            _struggleTackler.EndEngage();
        _tackleStruggle = null;
        _struggleTackler = null;
        _contactTackler = tackler;
        _contactVictim = _runner;
        _contactCue.Arm();
        tackler.BeginEngage();
        TackleEffectWeights effects = ActionProfiles.Weights.TackleEffects;
        _runner.KnockDown(DownEvent.Tackled, dominant
            ? effects.DominantTackleDownSeconds : effects.CompletedTackleDownSeconds);
        bool fumbled = false;
        if (dominant)
        {
            LastSecurityResult = _securityHandler.Resolve(_runner.Attributes, tackler.Attributes);
            LatestActionResult = LastSecurityResult;
            LatestActionName = "Ball security";
            fumbled = BallSecurityHandler.IsFumble(LastSecurityResult);
            if (fumbled)
            {
                _kickoff.FumbleAt(_runner.Position);
                _observedCatchAttempts = 0;
            }
        }
        if (!fumbled) _kickoff.EndReturn(KickoffEndReason.Tackled);
    }

    private void CompleteTackleAtContact(PlayerEntity tackler)
    {
        _contactTackler = null;
        PlayerEntity? victim = _contactVictim;
        _contactVictim = null;
        if (victim is null) return;
        _contactMovement = new TackleContactMovement(tackler, victim,
            ActionProfiles.Weights.TackleEffects.ContactMoveSeconds);
        var pile = _fieldPlayers.Where(player => player.IsDowned
            && !ReferenceEquals(player, victim)
            && Vector2.DistanceSquared(player.Position, victim.Position)
                <= PlayerCollision.MinimumSeparation * PlayerCollision.MinimumSeparation)
            .ToList();
        pile.Add(victim);
        pile.Add(tackler);
        _recoveryQueue.Register(pile);
        foreach (PlayerEntity player in pile)
            player.JoinRecoveryQueue(_recoveryQueue);
        tackler.BeginTackleRecovery();
    }

    public bool SwitchCoveragePlayer()
    {
        if (!CanSwitchCoveragePlayer) return false;
        PlayerEntity? nearest = _fieldPlayers.Take(11)
            .Where(player => !player.IsDowned)
            .OrderBy(player => Vector2.DistanceSquared(
                player.Position, _kickoff.BallPosition))
            .FirstOrDefault();
        if (nearest is null || ReferenceEquals(nearest, _controlledCoverage))
            return false;
        _controlledCoverage = nearest;
        return true;
    }

    public bool SwitchReturner()
    {
        if (!CanSwitchReturner) return false;
        for (int offset = 1; offset < _assignedReturners.Length; offset++)
        {
            int next = (_selectedReturnerIndex + offset) % _assignedReturners.Length;
            if (_assignedReturners[next].IsDowned) continue;
            _selectedReturnerIndex = next;
            return true;
        }
        return false;
    }

    private void HandleActionInput(InputController input, PlayerEntity controlled)
    {
        if (input.WasPressed("Throw")) controlled.StartAction(PlayerAnimationKind.Throw);
        else if (input.WasPressed("CatchStationary")) controlled.StartAction(PlayerAnimationKind.CatchStationary);
        else if (input.WasPressed("CatchRac")) controlled.StartAction(PlayerAnimationKind.CatchRac);
        else if (input.WasPressed("CatchHigh")) controlled.StartAction(PlayerAnimationKind.CatchHigh);
        else if (input.WasPressed("CatchDive")) controlled.StartAction(PlayerAnimationKind.CatchDive);
        else if (input.WasPressed("Kick")) controlled.StartAction(PlayerAnimationKind.Kick);
        else if (input.WasPressed("BullRush")) controlled.StartAction(PlayerAnimationKind.BullRush);
        else if (input.WasPressed("Engage")) controlled.StartAction(PlayerAnimationKind.Engage);
        else if (input.WasPressed("BlockLoss")) controlled.StartAction(PlayerAnimationKind.BlockLoss);
    }

    private void UpdateAi(float deltaTime)
    {
        if (_runner is null) return;
        if (_kickoff.Phase == KickoffPhase.Windup)
        {
            foreach (PlayerEntity player in _fieldPlayers)
                if (_userRole != KickoffUserRole.Receive
                    || !ReferenceEquals(player, ControlledReturner))
                    player.AnimateInPlace(deltaTime);
            return;
        }

        Vector2 pursuitTarget = _kickoff.Phase == KickoffPhase.Return
            ? _runner.Position : _kickoff.PursuitTarget;
        KickoffBlocking? blocks = ActiveBlocks;
        ActionResult? previousBlock = blocks?.LastResolution;
        bool looseAfterPossession = _kickoff.Ball.WasPossessed
            && (_kickoff.Phase is KickoffPhase.Bounce or KickoffPhase.Loose);
        blocks?.Update(deltaTime, pursuitTarget, FieldTop, FieldBottom, _fieldPlayers,
            _runner, pursueLooseBall: looseAfterPossession,
            controlledPlayer: _userRole == KickoffUserRole.Receive
                && !HomeHasReturnAssignment ? ControlledReturner
                : _userRole == KickoffUserRole.Kick && HomeHasReturnAssignment
                    ? _controlledCoverage : null,
            controlledCoveragePlayer: _userRole == KickoffUserRole.Kick
                && !HomeHasReturnAssignment ? _controlledCoverage : null);
        UpdateAssignedReturners(deltaTime);
        if (blocks?.LastResolution is { } block && !ReferenceEquals(block, previousBlock))
        {
            LatestActionResult = block;
            LatestActionName = blocks.LastExchange switch
            {
                BlockExchangeOutcome.DefenderGainsGround => "Defender gains ground",
                BlockExchangeOutcome.DefenderPancakes => "Defender pancakes blocker",
                BlockExchangeOutcome.BlockerGainsGround => "Blocker gains ground",
                BlockExchangeOutcome.BlockerPancakes => "Blocker pancakes defender",
                _ => "Block holds"
            };
        }
    }

    private void UpdateAssignedReturners(float deltaTime)
    {
        if (_runner is null || HomeHasReturnAssignment
            || _kickoff.Phase == KickoffPhase.Return
            || _kickoff.Ball.WasPossessed) return;

        foreach (PlayerEntity returner in _assignedReturners)
        {
            if (_userRole == KickoffUserRole.Receive
                && ReferenceEquals(returner, ControlledReturner)) continue;
            if (_kickoff.Phase == KickoffPhase.Windup || returner.IsDowned
                || _userRole == KickoffUserRole.Receive
                    && _kickoff.Phase == KickoffPhase.Flight)
            {
                returner.AnimateInPlace(deltaTime, _fieldPlayers);
                continue;
            }
            returner.SetPlayState(PlayerPlayState.Recovering);
            Vector2 target = _kickoff.PursuitTarget;
            Vector2[] obstacles = _fieldPlayers
                .Where(player => !ReferenceEquals(player, returner)
                    && player.BlocksMovement)
                .Select(player => player.Position).ToArray();
            Vector2 waypoint = PlayerSteering.AroundPlayers(returner.Position,
                target, obstacles, returner.Position.X < 160f ? -1f : 1f,
                0.0001f);
            Vector2 offset = waypoint - returner.Position;
            Vector2 movement = offset.LengthSquared() > 4f
                ? Vector2.Normalize(offset) : Vector2.Zero;
            returner.Update(movement, deltaTime, FieldTop, FieldBottom, _fieldPlayers);
        }
    }

    public void Draw()
    {
        if (_artwork is null)
            throw new InvalidOperationException("Field artwork must be attached before drawing.");
        _artwork.DrawGameplayField();
        if (CanAimKick)
            _kickoffArtwork?.DrawArrow(_kickRunup.BallPosition,
                _kickControl.Direction);
        if ((_userRole == KickoffUserRole.Receive || _kickControl.Kicked)
            && _kickoff.LandingMarkerVisible)
        {
            Vector2 markerCenter = _kickoff.Phase == KickoffPhase.Bounce
                ? BallSpriteAssets.VisualCenter(_kickoff.MarkerPosition)
                : _kickoff.MarkerPosition;
            _ballSprites?.DrawLandingMarker(markerCenter,
                _kickoff.LandingMarkerSize, _markerPlayback.Frame);
        }
        if (_kickoff.Phase != KickoffPhase.Dead && _markers is not null)
        {
            PlayerEntity? selected = _userRole == KickoffUserRole.Receive
                ? HomeHasReturnAssignment ? null : ControlledReturner
                : !_kickControl.Kicked || !_kickRunup.Complete
                    ? _kicker : _controlledCoverage;
            PlayerEntity? carrier = _kickoff.Ball.IsCarried
                && _kickoff.Ball.CarrierId is int carrierId
                && (uint)carrierId < (uint)_fieldPlayers.Length
                ? _fieldPlayers[carrierId] : null;
            if (selected is not null && ReferenceEquals(selected, carrier))
                _markers.DrawPair(selected.Position, _markerPlayback.Frame);
            else
            {
                if (selected is not null) _markers.DrawControlled(
                    selected.Position, _markerPlayback.Frame);
                if (carrier is not null) _markers.DrawCarrier(
                    carrier.Position, _markerPlayback.Frame);
            }
        }
        foreach (PlayerEntity player in _sidelinePlayers)
            player.Draw();
        foreach (PlayerEntity player in _returnedToSideline)
            player.Draw();
        if (_ballSprites is not null)
            foreach (var (position, frame) in SidelinePracticeBalls())
                _ballSprites.Draw(position, frame);
        if (_coachSprites is not null)
            foreach (CoachCrew.Coach coach in _coaches.Coaches)
                _coachSprites.Draw(coach, coach.Position);
        if (_refereeSprites is not null)
            foreach (RefereeCrew.Official official in _referees.Officials)
                _refereeSprites.Draw(official);
        foreach (PlayerEntity player in _fieldPlayers
            .Where(player => !_postPlayExit.HasExited(player))
            .OrderBy(player => player.IsDowned ? 0 : 1)
            .ThenBy(player => player.Position.Y)
            .ThenBy(player => _recoveryQueue.Depth(player)))
            player.Draw();
        if (_postPlaySpot.BallVisible)
            _ballSprites?.Draw(_postPlaySpot.BallPosition, _postPlaySpot.BallFrame);
        else if (!_kickoff.Ball.IsCarried
            && _kickoff.Ball.State != BallPossessionState.DeadBall)
            _ballSprites?.Draw(_kickoff.BallPosition, _kickoff.BallFrame);
    }
}
