using System.Text.Json;
using Raylib_cs;
using RaylibGameFramework.Configuration;
using RaylibGameFramework.Input;
using RaylibGameFramework.Logging;
using RaylibGameFramework.Menus;
using RaylibPixelFootball.Game;
using RaylibGameFramework.TwoD;

namespace RaylibPixelFootball.Application;

public sealed class GameApplication
{
    private readonly GameConfig _window;
    private readonly PixelGameConfig _gameConfig;
    private readonly GameSettings _settings;
    private readonly RotatingFileLogger _log;
    private readonly InputController _input;
    private readonly InputConfig _inputConfig;
    private readonly MenuConfig _menuConfig;
    private readonly MenuManager _mainMenu;
    private readonly MenuManager _pauseMenu;
    private readonly FieldScene _field;
    private readonly PregameSequence _pregame = new();
    private readonly PlaySelection _playSelection = new();
    private readonly KickoffMatchupSelector _matchupSelector = new();
    private KickReturnPlay? _selectedMatchupPlay;
    private ScrimmageMatchup? _scrimmageMatchup;
    private ScrimmageSpot? _scrimmageSpot;
    private bool _scrimmageSelectionConfirmed;
    private readonly CoinFlip _coinFlip = new();
    private KickoffUserRole _selectedKickoffRole = KickoffUserRole.Kick;
    private readonly GameFlow _flow = new();
    private PixelViewport? _viewport;
    private bool _exitRequested;

    public GameApplication(GameConfig window, PixelGameConfig gameConfig,
        InputConfig inputConfig, MenuConfig menuConfig, GameSettings settings, RotatingFileLogger log)
    {
        _window = window;
        _gameConfig = gameConfig;
        _field = new FieldScene(gameConfig.ScrollEdgeBuffer, gameConfig.ScrollScoringLead);
        _settings = settings;
        _log = log;
        _input = new InputController(inputConfig);
        _inputConfig = inputConfig;
        _menuConfig = menuConfig;
        foreach (var item in menuConfig.Menus.Values.SelectMany(menu => menu.Items))
        {
            if (item.Function == "SetFullscreen")
                item.Value = JsonSerializer.SerializeToElement(window.Fullscreen);
            else if (item.Function == "SetVSync")
                item.Value = JsonSerializer.SerializeToElement(window.VSync);
            else if (item.Function == "SetDebug")
                item.Value = JsonSerializer.SerializeToElement(gameConfig.DrawGameplayDebug);
            else if (item.Function == "SetWindowResolution")
                item.Value = JsonSerializer.SerializeToElement(
                    DisplayResolutions.Label(window.WindowWidth, window.WindowHeight));
            else if (item.Function == "SetRenderResolution")
                item.Value = JsonSerializer.SerializeToElement(
                    DisplayResolutions.Label(gameConfig.LogicalWidth, gameConfig.LogicalHeight));
            else if (item.Function is "SetHomeKitColor" or "SetAwayKitColor")
                item.Value = JsonSerializer.SerializeToElement(item.Function == "SetHomeKitColor"
                    ? gameConfig.HomeKitColor : gameConfig.AwayKitColor);
        }
        _mainMenu = new MenuManager(menuConfig, _input, inputConfig);
        _pauseMenu = new MenuManager(
            new MenuConfig { StartMenu = "Pause", Menus = menuConfig.Menus }, _input, inputConfig);
    }

    public void Run()
    {
        ConfigFlags flags = 0;
        if (_window.VSync) flags |= ConfigFlags.VSyncHint;
        if (_window.Fullscreen) flags |= ConfigFlags.FullscreenMode;
        if (flags != 0) Raylib.SetConfigFlags(flags);
        Raylib.InitWindow(Math.Max(640, _window.WindowWidth),
            Math.Max(360, _window.WindowHeight), _window.WindowTitle);
        Raylib.SetExitKey(KeyboardKey.Null);
        Raylib.SetTargetFPS(Math.Max(1, _window.TargetFps));
        ConfigureWindowResolutions();
        _log.Write("INFO", $"Window ready: {Raylib.GetScreenWidth()}x{Raylib.GetScreenHeight()}");
        try
        {
            using var viewport = new PixelViewport(_gameConfig.LogicalWidth, _gameConfig.LogicalHeight)
            {
                ClearColor = new Color(19, 46, 36, 255)
            };
            _viewport = viewport;
            Raylib.BeginDrawing();
            Raylib.ClearBackground(new Color(4, 9, 18, 255));
            Raylib.DrawText("Loading stadium artwork...", 24, 24, 24, Color.White);
            Raylib.EndDrawing();
            using var artwork = new StadiumArtwork();
            _field.AttachArtwork(artwork);
            using var sprites = new PlayerSpriteAssets(_gameConfig.HomeKitColor, _gameConfig.AwayKitColor);
            _field.AttachSprites(sprites);
            using var ballSprites = new BallSpriteAssets();
            _field.AttachBall(ballSprites);
            using var kickoffArt = new KickoffControlArtwork();
            _field.AttachKickoffArtwork(kickoffArt);
            using var playerMarkers = new PlayerMarkerAssets();
            _field.AttachMarkers(playerMarkers);
            using var refereeSprites = new RefereeSpriteAssets();
            _field.AttachReferees(refereeSprites);
            using var coachSprites = new CoachSpriteAssets(
                _gameConfig.HomeKitColor, _gameConfig.AwayKitColor);
            _field.AttachCoaches(coachSprites);
            using var playSelectionArtwork = new PlaySelectionArtwork();
            using var coinFlipArtwork = new CoinFlipArtwork();
            using var kickoffRoleArtwork = new KickoffRoleArtwork();
            using var scrimmageArtwork = new ScrimmageSelectionArtwork();
            _log.Write("INFO", "Loaded player, handoff, linemen, ball, and play selection artwork");
            while (!_exitRequested && !Raylib.WindowShouldClose())
            {
                _input.Update();
                Update(Raylib.GetFrameTime());
                Raylib.BeginDrawing();
                Raylib.ClearBackground(Color.Black);
                viewport.Draw(() =>
                {
                    if (_flow.State == GameState.CoinFlip)
                    {
                        artwork.DrawGameplayField();
                        _field.DrawCoinCaptains();
                        coinFlipArtwork.Draw(_coinFlip);
                    }
                    else if (_flow.State == GameState.MainMenu
                        || _flow.IsKickoffRoleSelection || _flow.IsKickoffSelection)
                        artwork.DrawMenuBackground();
                    else if (_flow.IsScrimmageSelection)
                    {
                        if (_field.HasScrimmagePresentation)
                            _field.DrawScrimmage();
                        else
                            _field.Draw();
                    }
                    else if (_flow.State == GameState.Pregame)
                    {
                        artwork.DrawPregame(_pregame);
                        if ((_pregame.Stage == PregameStage.FieldZoom
                                && _pregame.StageProgress > 0.15f)
                            || _pregame.Stage is PregameStage.Warmups
                                or PregameStage.FieldClear)
                            _field.DrawWarmups(_pregame.PortraitZoom);
                        else if (_pregame.Stage is PregameStage.CaptainGather
                            or PregameStage.CaptainWalk or PregameStage.CoinZoom)
                        {
                            float zoom = _pregame.PortraitZoom;
                            _field.DrawPregameCaptains(zoom);
                        }
                    }
                    else if (_flow.IsKickoffLineup) _field.DrawLineup();
                    else if (_flow.IsScrimmageLineup || _flow.IsScrimmageLive
                        || _flow.State == GameState.Paused
                            && _flow.Phase == GamePhase.Scrimmage)
                        _field.DrawScrimmage();
                    else _field.Draw();
                }, _flow.UsesGameplayCamera ? _field.CameraTop : 0f,
                    _flow.UsesGameplayCamera ? _field.CameraViewHeight : 180f);
                if (_flow.IsKickoffRoleSelection)
                    kickoffRoleArtwork.Draw(_selectedKickoffRole);
                if (_flow.IsScrimmageSelection)
                    scrimmageArtwork.Draw(_scrimmageMatchup!,
                        _scrimmageSelectionConfirmed);
                if (_flow.IsKickoffSelection)
                {
                    if (_selectedKickoffRole == KickoffUserRole.Kick)
                        playSelectionArtwork.DrawKick(KickCoveragePlay.Current);
                    else
                        playSelectionArtwork.Draw(_playSelection, _selectedKickoffRole);
                }
                if (_flow.State == GameState.CoinFlip)
                    DrawCoinFlip();
                if (_flow.State is GameState.MainMenu or GameState.Paused)
                {
                    Raylib.DrawRectangle(0, 0, Raylib.GetScreenWidth(), Raylib.GetScreenHeight(),
                        new Color(5, 13, 23, 215));
                    (_flow.State == GameState.Paused ? _pauseMenu : _mainMenu).Draw();
                }
                if (_flow.IsKickoffLive)
                {
                    if (_field.CanAimKick)
                        kickoffArt.DrawMeter(_field.KickPower, _field.KickDirection);
                    DrawKickoffStatus();
                }
                if (_flow.IsScrimmageLive || _flow.IsScrimmageLineup)
                    DrawScrimmageStatus();
                if (_gameConfig.DrawGameplayDebug)
                    DrawDebug(viewport);
                Raylib.EndDrawing();
            }
        }
        catch (Exception exception)
        {
            _log.Write("FATAL", $"Game loop failed; state={_flow.State}; phase={_flow.Phase}/{_flow.Kickoff}; menu={ActiveMenuName}", exception);
            throw;
        }
        finally
        {
            _viewport = null;
            Raylib.CloseWindow();
        }
    }

    private string ActiveMenuName => _flow.IsScrimmageSelection
            ? "ScrimmagePlaySelect"
        : _flow.IsKickoffRoleSelection ? "KickOrReceive"
        : _flow.IsKickoffSelection
            ? _selectedKickoffRole == KickoffUserRole.Kick
                ? "KickPlaySelect" : "ReturnPlaySelect"
        : _flow.State == GameState.CoinFlip ? "CoinFlip"
        : _flow.State == GameState.Paused
            ? _pauseMenu.CurrentMenuName : _mainMenu.CurrentMenuName;

    private void Update(float deltaTime)
    {
        if (!_input.IsRebinding && _input.WasPressed("ToggleDebug"))
            SetDebug(!_gameConfig.DrawGameplayDebug);

        switch (_flow.State)
        {
            case GameState.MainMenu:
                HandleMenu(_mainMenu.Update());
                break;
            case GameState.Pregame:
                if (_input.WasPressed("MenuBack"))
                {
                    _mainMenu.ReturnToStartMenu();
                    Transition(_flow.ReturnToMenu);
                }
                else if (_input.WasPressed("MenuConfirm") || _input.WasPressed("Throw"))
                {
                    _pregame.Skip();
                    _field.SkipPregameToCoin();
                    _coinFlip.Reset();
                    Transition(_flow.BeginCoinFlip);
                }
                else
                {
                    _field.UpdatePregameOfficials(deltaTime);
                    if (_pregame.Stage is PregameStage.Skyline
                        or PregameStage.Stadium or PregameStage.FieldZoom
                        or PregameStage.Warmups)
                        _field.UpdateWarmups(deltaTime);
                    if (_pregame.Stage == PregameStage.FieldClear)
                    {
                        _field.BeginFieldClear();
                        _field.UpdateFieldClear(deltaTime);
                    }
                    else if (_pregame.Stage == PregameStage.CaptainGather)
                        _field.UpdateCaptainGather(deltaTime);
                    else if (_pregame.Stage == PregameStage.CaptainWalk)
                        _field.UpdateCaptainEntrance(deltaTime);
                    _pregame.Update(deltaTime, _field.PregameFieldClearComplete,
                        _field.CaptainsGathered, _field.CaptainsArrived);
                    if (_pregame.IsComplete)
                    {
                        _coinFlip.Reset();
                        Transition(_flow.BeginCoinFlip);
                    }
                }
                break;
            case GameState.CoinFlip:
                _field.UpdatePregameOfficials(deltaTime);
                _coinFlip.Update(deltaTime);
                if (_input.WasPressed("MenuBack"))
                {
                    _mainMenu.ReturnToStartMenu();
                    Transition(_flow.ReturnToMenu);
                }
                else if (_coinFlip.Result is null)
                {
                    if (_input.WasPressed("MenuLeft"))
                        _coinFlip.Choose(CoinSide.Heads);
                    else if (_input.WasPressed("MenuRight"))
                        _coinFlip.Choose(CoinSide.Tails);
                    if (_input.WasPressed("MenuConfirm"))
                    {
                        _coinFlip.Flip();
                        _field.BeginCoinToss();
                    }
                }
                else if (_coinFlip.ReadyToContinue
                    && (_input.WasPressed("MenuConfirm")
                        || _coinFlip.ShouldAutoContinue))
                    Transition(_flow.BeginKickoff);
                break;
            case GameState.Game:
                if (_flow.IsKickoffRoleSelection)
                {
                    if (_input.WasPressed("MenuBack"))
                    {
                        _mainMenu.ReturnToStartMenu();
                        Transition(_flow.ReturnToMenu);
                    }
                    else
                    {
                        if (_input.WasPressed("MenuLeft")
                            || _input.WasPressed("MenuRight"))
                            _selectedKickoffRole = _selectedKickoffRole
                                == KickoffUserRole.Kick
                                ? KickoffUserRole.Receive : KickoffUserRole.Kick;
                        if (_input.WasPressed("MenuConfirm"))
                        {
                            _playSelection.Reset();
                            _selectedMatchupPlay = null;
                            Transition(_flow.ChooseKickoffRole);
                        }
                    }
                }
                else if (_flow.IsKickoffSelection)
                {
                    if (_input.WasPressed("MenuBack"))
                    {
                        _mainMenu.ReturnToStartMenu();
                        Transition(_flow.ReturnToMenu);
                    }
                    else
                    {
                        if (_selectedKickoffRole == KickoffUserRole.Receive)
                        {
                            if (_input.WasPressed("MenuLeft")) _playSelection.Move(-1, 0);
                            else if (_input.WasPressed("MenuRight")) _playSelection.Move(1, 0);
                            if (_input.WasPressed("MenuUp")) _playSelection.Move(0, -1);
                            else if (_input.WasPressed("MenuDown")) _playSelection.Move(0, 1);
                        }
                        if (_input.WasPressed("MenuConfirm")
                            && (_selectedKickoffRole == KickoffUserRole.Kick
                                || _playSelection.CanStart))
                        {
                            KickoffMatchup matchup = _matchupSelector.Choose(
                                _selectedKickoffRole,
                                _selectedKickoffRole == KickoffUserRole.Receive
                                    ? _playSelection.Selected.Play : null);
                            _selectedMatchupPlay = matchup.CombinedPlay;
                            _log.Write("INFO", $"Kickoff matchup: kick={matchup.Kick.Id}; return={matchup.Return.Id}; player={_selectedKickoffRole}");
                            _field.BeginLineup(_selectedMatchupPlay);
                            Transition(_flow.StartKickoffLineup);
                        }
                    }
                }
                else if (_flow.IsKickoffLineup)
                {
                    _field.UpdateLineup(deltaTime);
                    if (_field.LineupArrived)
                    {
                        _field.Reset(_selectedMatchupPlay!, _selectedKickoffRole);
                        Transition(_flow.StartKickoffPlay);
                    }
                }
                else if (_flow.IsKickoffLive)
                {
                    if (_input.WasPressed("Pause"))
                    {
                        _pauseMenu.ReturnToStartMenu();
                        Transition(_flow.Pause);
                    }
                    else
                    {
                        _field.Update(_input, deltaTime);
                        if (_field.IsKickoffDead
                            && _field.NextScrimmageSpot is { } spot)
                        {
                            _field.UpdateDeadBall(_input, 0f);
                            TeamId playerTeam = _selectedKickoffRole
                                == KickoffUserRole.Kick ? TeamId.Home : TeamId.Away;
                            _scrimmageSpot = spot;
                            _scrimmageMatchup = new ScrimmageMatchup(
                                spot.Possession, playerTeam);
                            _scrimmageSelectionConfirmed = false;
                            Transition(_flow.BeginScrimmage);
                        }
                        else if (_field.IsKickoffDead
                            && _field.PostPlayFieldClearComplete
                            && _input.WasPressed("Kick"))
                        {
                            _playSelection.Reset();
                            _selectedMatchupPlay = null;
                            Transition(_flow.ReplayKickoff);
                        }
                    }
                }
                else if (_flow.IsScrimmageSelection)
                {
                    if (!_field.CanBeginScrimmageLineup)
                        _field.UpdateDeadBall(_input, deltaTime);
                    if (_input.WasPressed("MenuBack"))
                    {
                        _mainMenu.ReturnToStartMenu();
                        Transition(_flow.ReturnToMenu);
                    }
                    else
                    {
                        if (_input.WasPressed("MenuConfirm"))
                            _scrimmageSelectionConfirmed = true;
                        if (_scrimmageSelectionConfirmed
                            && _field.CanBeginScrimmageLineup)
                        {
                            _scrimmageSpot = new ScrimmageSpot(
                                _scrimmageMatchup!.OffenseTeam,
                                _field.ScrimmageSpotPosition);
                            _field.BeginScrimmageLineup(
                                _scrimmageMatchup, _scrimmageSpot.Value);
                            _log.Write("INFO",
                                $"Scrimmage: offense={_scrimmageMatchup!.OffenseTeam}/{_scrimmageMatchup.OffensePlay.Id}; defense={_scrimmageMatchup.DefenseTeam}/{_scrimmageMatchup.DefensePlay.Id}");
                            Transition(_flow.StartScrimmageLineup);
                        }
                    }
                }
                else if (_flow.IsScrimmageLineup)
                {
                    _field.UpdateScrimmageLineup(deltaTime);
                    if (_field.ScrimmageLineupArrived)
                    {
                        _field.StartScrimmagePlay();
                        Transition(_flow.StartScrimmagePlay);
                    }
                }
                else if (_flow.IsScrimmageLive)
                {
                    if (_input.WasPressed("Pause"))
                    {
                        _pauseMenu.ReturnToStartMenu();
                        Transition(_flow.Pause);
                    }
                    else
                    {
                        _field.UpdateScrimmage(_input, deltaTime);
                        if (_field.ScrimmagePhase == ScrimmagePhase.Dead)
                        {
                            _scrimmageSpot = new ScrimmageSpot(
                                _scrimmageMatchup!.OffenseTeam,
                                new System.Numerics.Vector2(160f,
                                    _field.DeadScrimmageSpotPosition.Y));
                            _scrimmageMatchup = new ScrimmageMatchup(
                                _scrimmageSpot.Value.Possession,
                                _scrimmageMatchup.PlayerTeam);
                            _scrimmageSelectionConfirmed = false;
                            Transition(_flow.NextScrimmagePlay);
                        }
                    }
                }
                break;
            case GameState.Paused:
                if (_pauseMenu.CurrentMenuName == "Pause" && _input.WasPressed("Pause"))
                    Transition(_flow.Resume);
                else
                    HandleMenu(_pauseMenu.Update());
                break;
        }
    }

    private void HandleMenu(MenuAction? action)
    {
        if (action is null) return;
        _log.Write("INFO", $"Menu action: {action.Function}; value={action.Value}");
        switch (action.Function)
        {
            case "StartGame":
                _field.BeginWarmups();
                _pregame.Reset();
                _coinFlip.Reset();
                _selectedKickoffRole = KickoffUserRole.Kick;
                _selectedMatchupPlay = null;
                _scrimmageMatchup = null;
                _scrimmageSpot = null;
                _scrimmageSelectionConfirmed = false;
                Transition(_flow.StartPregame);
                break;
            case "Resume":
                Transition(_flow.Resume);
                break;
            case "MainMenu":
                _mainMenu.ReturnToStartMenu();
                Transition(_flow.ReturnToMenu);
                break;
            case "ExitGame":
                _exitRequested = true;
                break;
            case "SetWindowResolution" when action.Value is string windowResolution:
                SetWindowResolution(windowResolution);
                break;
            case "SetRenderResolution" when action.Value is string renderResolution:
                SetRenderResolution(renderResolution);
                break;
            case "SetFullscreen" when action.Value is bool fullscreen:
                if (_window.Fullscreen != fullscreen)
                {
                    Raylib.ToggleFullscreen();
                    _window.Fullscreen = fullscreen;
                    if (!fullscreen) ApplyWindowSize();
                    _settings.Save(_window, _gameConfig);
                }
                break;
            case "SetVSync" when action.Value is bool vsync:
                if (_window.VSync != vsync)
                {
                    if (vsync) Raylib.SetWindowState(ConfigFlags.VSyncHint);
                    else Raylib.ClearWindowState(ConfigFlags.VSyncHint);
                    _window.VSync = vsync;
                    _settings.Save(_window, _gameConfig);
                }
                break;
            case "SetDebug" when action.Value is bool debug:
                SetDebug(debug);
                break;
            case "SetHomeKitColor" when action.Value is string homeColor:
                SetTeamColor(TeamId.Home, homeColor);
                break;
            case "SetAwayKitColor" when action.Value is string awayColor:
                SetTeamColor(TeamId.Away, awayColor);
                break;
        }
    }

    private MenuItemDefinition FindMenuItem(string function) =>
        _menuConfig.Menus.Values.SelectMany(menu => menu.Items)
            .Single(item => item.Function == function);

    private void ConfigureWindowResolutions()
    {
        int monitorWidth = Raylib.GetMonitorWidth(0);
        int monitorHeight = Raylib.GetMonitorHeight(0);
        var available = DisplayResolutions.WindowOptions
            .Where(option => DisplayResolutions.TryParse(option, out int width, out int height)
                && width <= monitorWidth && height <= monitorHeight)
            .ToList();
        if (available.Count == 0)
            available.Add(DisplayResolutions.WindowOptions[0]);

        MenuItemDefinition item = FindMenuItem("SetWindowResolution");
        item.Options.Clear();
        item.Options.AddRange(available);
        string selected = DisplayResolutions.Label(_window.WindowWidth, _window.WindowHeight);
        if (!available.Contains(selected))
        {
            selected = available[^1];
            DisplayResolutions.TryParse(selected, out int width, out int height);
            _window.WindowWidth = width;
            _window.WindowHeight = height;
            if (!_window.Fullscreen) ApplyWindowSize();
            _settings.Save(_window, _gameConfig);
        }
        item.Value = JsonSerializer.SerializeToElement(selected);
    }

    private void ApplyWindowSize()
    {
        Raylib.SetWindowSize(_window.WindowWidth, _window.WindowHeight);
        var origin = Raylib.GetMonitorPosition(0);
        Raylib.SetWindowPosition(
            (int)origin.X + (Raylib.GetMonitorWidth(0) - _window.WindowWidth) / 2,
            (int)origin.Y + (Raylib.GetMonitorHeight(0) - _window.WindowHeight) / 2);
    }

    private void SetWindowResolution(string choice)
    {
        MenuItemDefinition item = FindMenuItem("SetWindowResolution");
        if (!item.Options.Contains(choice)
            || !DisplayResolutions.TryParse(choice, out int width, out int height))
            return;
        if (_window.WindowWidth == width && _window.WindowHeight == height) return;
        _window.WindowWidth = width;
        _window.WindowHeight = height;
        if (!_window.Fullscreen) ApplyWindowSize();
        _log.Write("INFO", $"Window resolution: {choice}");
        _settings.Save(_window, _gameConfig);
    }

    private void SetRenderResolution(string choice)
    {
        if (!DisplayResolutions.RenderOptions.Contains(choice)
            || !DisplayResolutions.TryParse(choice, out int width, out int height))
            return;
        if (_gameConfig.LogicalWidth == width && _gameConfig.LogicalHeight == height) return;
        _viewport?.Resize(width, height);
        _gameConfig.LogicalWidth = width;
        _gameConfig.LogicalHeight = height;
        _log.Write("INFO", $"Render resolution: {choice}");
        _settings.Save(_window, _gameConfig);
    }

    private void SetTeamColor(TeamId team, string choice)
    {
        if (!TeamKits.IsOption(choice)) return;
        if (team == TeamId.Home) _gameConfig.HomeKitColor = choice;
        else _gameConfig.AwayKitColor = choice;
        _field.SetTeamColors(_gameConfig.HomeKitColor, _gameConfig.AwayKitColor);
        _settings.Save(_window, _gameConfig);
    }

    private void SetDebug(bool enabled)
    {
        if (_gameConfig.DrawGameplayDebug == enabled) return;
        _gameConfig.DrawGameplayDebug = enabled;
        foreach (var item in _menuConfig.Menus.Values.SelectMany(menu => menu.Items))
            if (item.Function == "SetDebug")
                item.Value = JsonSerializer.SerializeToElement(enabled);
        _log.Write("INFO", $"Debug overlay: {enabled}");
        _settings.Save(_window, _gameConfig);
    }

    private void Transition(Action transition)
    {
        string previous = $"{_flow.State}/{_flow.Phase}/{_flow.Kickoff}";
        transition();
        string current = $"{_flow.State}/{_flow.Phase}/{_flow.Kickoff}";
        if (previous != current)
            _log.Write("INFO", $"State {previous} -> {current}");
    }

    private void DrawCoinFlip()
    {
        int width = Raylib.GetScreenWidth();
        int height = Raylib.GetScreenHeight();
        float scale = MathF.Min(width / 1280f, height / 720f);
        int titleSize = Math.Max(20, (int)MathF.Round(30f * scale));
        int detailSize = Math.Max(14, (int)MathF.Round(20f * scale));
        int bandHeight = Math.Max(48, (int)MathF.Round(84f * scale));
        Raylib.DrawRectangle(0, 0, width, bandHeight,
            new Color(5, 13, 23, 220));
        Raylib.DrawRectangle(0, height - bandHeight, width, bandHeight,
            new Color(5, 13, 23, 220));

        void Center(string value, int y, int size, Color color) =>
            Raylib.DrawText(value, (width - Raylib.MeasureText(value, size)) / 2,
                y, size, color);

        Center("COIN FLIP", Math.Max(8, bandHeight / 4), titleSize, Color.White);
        string status = _coinFlip.Result is null
            ? $"AWAY CALLS: {_coinFlip.Call.ToString().ToUpperInvariant()}"
            : !_coinFlip.ReadyToContinue
                ? "COIN IN THE AIR"
                : $"{_coinFlip.Result.Value.ToString().ToUpperInvariant()} - {_coinFlip.Winner} WINS THE TOSS";
        Center(status, height - bandHeight + 9, detailSize, Color.White);
        string instruction = _coinFlip.Result is null
            ? "LEFT / RIGHT: CALL    ENTER: FLIP    ESC: BACK"
            : _coinFlip.ReadyToContinue
                ? "KICK OR RECEIVE NEXT    ENTER: CONTINUE    ESC: BACK"
                : "WAIT FOR THE COIN";
        Center(instruction, height - bandHeight + detailSize + 15,
            Math.Max(11, (int)MathF.Round(15f * scale)), Color.Yellow);
    }

    private void DrawKickoffStatus()
    {
        int width = Math.Min(Raylib.GetScreenWidth() - 16, 560);
        int y = Raylib.GetScreenHeight() - 44;
        Raylib.DrawRectangle(8, y, width, 36, new Color(3, 10, 17, 220));
        Raylib.DrawText(_field.KickoffStatus, 16, y + 4, 16, Color.White);
        if (_field.CanSwitchReturner)
            Raylib.DrawText($"{DebugBinding("SwitchReturner")}: SWITCH RETURNER {_field.SelectedReturnerNumber}/{_field.AssignedReturnerCount}",
                16, y + 21, 12, Color.Yellow);
        else if (_field.CanSwitchCoveragePlayer)
            Raylib.DrawText($"{DebugBinding("SwitchReturner")}: SWITCH TO NEAREST COVERAGE PLAYER",
                16, y + 21, 12, Color.Yellow);
    }

    private void DrawScrimmageStatus()
    {
        int width = Math.Min(Raylib.GetScreenWidth() - 16, 560);
        int y = Raylib.GetScreenHeight() - 44;
        Raylib.DrawRectangle(8, y, width, 36,
            new Color(3, 10, 17, 220));
        Raylib.DrawText(_field.ScrimmageStatus, 16, y + 4, 15, Color.White);
        if (_field.ScrimmagePhase == ScrimmagePhase.Run
            && _scrimmageMatchup?.PlayerSide == FormationSide.Defense)
            Raylib.DrawText("E: NEAREST DEFENDER    B: BULL RUSH",
                16, y + 21, 12, Color.Yellow);
    }

    private void DrawDebug(PixelViewport viewport)
    {
        Raylib.DrawRectangle(8, 8, 500, 162, new Color(3, 10, 17, 220));
        Raylib.DrawText($"FPS: {Raylib.GetFPS()}  State: {_flow.State}/{_flow.Phase}/{_flow.Kickoff}", 16, 14, 18, Color.White);
        Raylib.DrawText($"Player: {_field.PlayerTeam} at {_field.PlayerPosition.X:0.0}, {_field.PlayerPosition.Y:0.0}",
            16, 36, 18, Color.White);
        Raylib.DrawText($"Logical: {viewport.Width}x{viewport.Height}  Scale: {viewport.Scale:0.##}",
            16, 58, 18, Color.White);
        Raylib.DrawText($"{_field.KickoffPhaseName}: {_field.PlayerPlayStateName}/{_field.PlayerAnimation} dir={_field.PlayerDirection} frame={_field.PlayerFrame}",
            16, 80, 18, Color.White);
        if (_flow.IsKickoffLive)
        {
            Raylib.DrawText($"Ball: {_field.BallStateName}  Recovery: {_field.ReturnerRecovery:0.00}s  Blocks: {_field.ActiveBlockCount}",
                16, 102, 15, Color.White);
            ActionResult? result = _field.LatestActionResult;
            string action = result is null ? "Action: waiting" :
                $"{_field.LatestActionName}: {result.Outcome}  score {result.Score:+0.#;-0.#;0}";
            Raylib.DrawText(action, 16, 124, 15, Color.White);
            string rolls = result is null ?
                $"Camera Y: {_field.CameraTop:0.0}  Edge: {_gameConfig.ScrollEdgeBuffer:0.#}  Score lead: {_gameConfig.ScrollScoringLead:0.#}" :
                $"Skill {result.PrimarySkill} vs {result.OpposingSkill}  dice {result.PrimaryRoll}/{result.OpposingRoll}  mod {result.ModifierTotal:+0;-0;0}";
            Raylib.DrawText(rolls, 16, 146, 15, Color.White);
        }
        else
        {
            string detail = _flow.State == GameState.Pregame
                ? $"Intro: {_pregame.Stage} {_pregame.Elapsed:0.0}/{PregameSequence.TotalSeconds:0.0}s"
                : _flow.IsKickoffSelection
                    ? _selectedKickoffRole == KickoffUserRole.Kick
                        ? $"Play: {KickCoveragePlay.Current.Name} (ready)"
                        : $"Play: {_playSelection.Selected.Name} ({(_playSelection.CanStart ? "ready" : "upcoming")})"
                    : $"Menu: {ActiveMenuName}";
            Raylib.DrawText(detail, 16, 102, 18, Color.White);
            Raylib.DrawText($"Roster: {_field.RosterPlayerCount}  Field: {_field.FieldPlayerCount}  Sidelines: {_field.SidelinePlayerCount}  Coaches: {_field.CoachCount}",
                16, 124, 18, Color.White);
            Raylib.DrawText($"Camera Y: {_field.CameraTop:0.0}  Edge: {_gameConfig.ScrollEdgeBuffer:0.#}  Score lead: {_gameConfig.ScrollScoringLead:0.#}",
                16, 146, 18, Color.White);
        }
        DrawDebugBindings();
    }

    private void DrawDebugBindings()
    {
        (string Action, string Label)[] actions =
            _flow.Phase == GamePhase.Scrimmage
            ? _scrimmageMatchup?.PlayerSide == FormationSide.Offense
                ? [
                    ("MoveUp", "Move Up"), ("MoveDown", "Move Down"),
                    ("MoveLeft", "Move Left"), ("MoveRight", "Move Right"),
                    ("Kick", "Snap"), ("Pause", "Pause"),
                    ("ToggleDebug", "Debug")
                ]
                : [
                    ("MoveUp", "Move Up"), ("MoveDown", "Move Down"),
                    ("MoveLeft", "Move Left"), ("MoveRight", "Move Right"),
                    ("SwitchReturner", "Nearest Defender"),
                    ("BullRush", "Bull Rush"), ("Kick", "Snap"),
                    ("Pause", "Pause"), ("ToggleDebug", "Debug")
                ]
            : _field.UserRole == KickoffUserRole.Kick
            ? [
                ("MoveUp", "Move Up"), ("MoveDown", "Move Down"),
                ("MoveLeft", _field.CanAimKick ? "Aim Left" : "Move Left"),
                ("MoveRight", _field.CanAimKick ? "Aim Right" : "Move Right"),
                ("SwitchReturner", "Nearest Cover"),
                ("BullRush", "Bull Rush"), ("Kick", "Kick / Replay"),
                ("Pause", "Pause"), ("ToggleDebug", "Debug")
            ]
            : [
                ("MoveUp", "Move Up"), ("MoveDown", "Move Down"),
                ("MoveLeft", "Move Left"), ("MoveRight", "Move Right"),
                ("SwitchReturner", "Switch Returner"),
                ("CatchStationary", "Catch Still"),
                ("CatchRac", "Catch & Run"), ("Pause", "Pause"),
                ("ToggleDebug", "Debug")
            ];
        const int rows = 5;
        Raylib.DrawRectangle(8, 180, Math.Min(624, Raylib.GetScreenWidth() - 16), 104,
            new Color(3, 10, 17, 220));
        Raylib.DrawText("CONTROLS  KEYBOARD / CONTROLLER", 16, 184, 14, Color.White);
        for (int index = 0; index < actions.Length; index++)
        {
            var (action, label) = actions[index];
            int x = index < rows ? 16 : 322;
            int y = 202 + index % rows * 13;
            Raylib.DrawText($"{label}: {DebugBinding(action)}", x, y, 11, Color.White);
        }
    }

    private string DebugBinding(string action)
    {
        string keyboard = string.Join("/", _inputConfig.Bindings
            .Where(binding => binding.Action == action && binding.Device.ToString() == "Keyboard")
            .Select(binding => ShortInput(binding.Input.ToString())));
        string controller = string.Join("/", _inputConfig.Bindings
            .Where(binding => binding.Action == action && binding.Device.ToString() != "Keyboard")
            .Select(binding => ShortInput(binding.Input.ToString())));
        return controller.Length == 0 ? keyboard : $"{keyboard} / {controller}";
    }

    private static string ShortInput(string input) => input switch
    {
        "RightFaceDown" => "A", "RightFaceLeft" => "X",
        "RightFaceRight" => "B", "RightFaceUp" => "Y",
        "LeftTrigger2" => "LT", "RightTrigger2" => "RT",
        "LeftTrigger1" => "LB", "RightTrigger1" => "RB",
        "MiddleLeft" => "Select", "MiddleRight" => "Start",
        "LeftYNegative" => "LS Up", "LeftYPositive" => "LS Down",
        "LeftXNegative" => "LS Left", "LeftXPositive" => "LS Right",
        _ => input
    };
}
