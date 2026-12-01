using RaylibPixelFootball.Game;

namespace RaylibPixelFootball.Application;

internal enum GameState { MainMenu, Pregame, CoinFlip, Game, Paused }
internal enum GamePhase { Kickoff }
internal enum KickoffState { PlaySelection, Lineup, Live }

// Owns the match-level states; play selection and live play belong to kickoff.
internal sealed class GameFlow
{
    public GameState State { get; private set; } = GameState.MainMenu;
    public GamePhase Phase { get; private set; } = GamePhase.Kickoff;
    public KickoffState Kickoff { get; private set; } = KickoffState.PlaySelection;
    public bool IsKickoffSelection => State == GameState.Game
        && Phase == GamePhase.Kickoff && Kickoff == KickoffState.PlaySelection;
    public bool IsKickoffLineup => State == GameState.Game
        && Phase == GamePhase.Kickoff && Kickoff == KickoffState.Lineup;
    public bool IsKickoffLive => State == GameState.Game
        && Phase == GamePhase.Kickoff && Kickoff == KickoffState.Live;
    public bool UsesGameplayCamera => IsKickoffLive || State == GameState.Paused
        && Phase == GamePhase.Kickoff && Kickoff == KickoffState.Live;
    public bool IsFieldVisible => IsKickoffLineup || UsesGameplayCamera;

    public void StartPregame()
    {
        Kickoff = KickoffState.PlaySelection;
        Phase = GamePhase.Kickoff;
        State = GameState.Pregame;
    }

    public void BeginCoinFlip()
    {
        Require(GameState.Pregame);
        State = GameState.CoinFlip;
    }

    public void BeginKickoff()
    {
        Require(GameState.CoinFlip);
        Phase = GamePhase.Kickoff;
        Kickoff = KickoffState.PlaySelection;
        State = GameState.Game;
    }

    public void StartKickoffLineup()
    {
        if (!IsKickoffSelection)
            throw new InvalidOperationException("A kickoff play must be selected first.");
        Kickoff = KickoffState.Lineup;
    }

    public void StartKickoffPlay()
    {
        if (!IsKickoffLineup)
            throw new InvalidOperationException("The lineup must arrive before the kick.");
        Kickoff = KickoffState.Live;
    }

    public void ReplayKickoff()
    {
        if (!IsKickoffLive)
            throw new InvalidOperationException("Only a live kickoff can be replayed.");
        Kickoff = KickoffState.PlaySelection;
    }

    public void Pause()
    {
        if (!IsKickoffLive)
            throw new InvalidOperationException("Only live gameplay can be paused.");
        State = GameState.Paused;
    }

    public void Resume()
    {
        Require(GameState.Paused);
        State = GameState.Game;
    }

    public void ReturnToMenu()
    {
        State = GameState.MainMenu;
        Kickoff = KickoffState.PlaySelection;
    }

    private void Require(GameState state)
    {
        if (State != state)
            throw new InvalidOperationException(
                $"Cannot leave {State} as though it were {state}.");
    }
}

internal enum CoinSide { Heads, Tails }

// The coin result is kept separate from kickoff setup until team choice is supported.
internal sealed class CoinFlip
{
    private readonly Random _random;

    public CoinFlip(Random? random = null) => _random = random ?? Random.Shared;

    public const float TossSeconds = 1.2f;
    public CoinSide Call { get; private set; } = CoinSide.Heads;
    public CoinSide? Result { get; private set; }
    public float TossElapsed { get; private set; }
    public bool ReadyToContinue => Result is not null && TossElapsed >= TossSeconds;
    public CoinSide VisibleSide => Result is null ? Call
        : ReadyToContinue ? Result.Value
        : (int)(TossElapsed / 0.1f) % 2 == 0 ? CoinSide.Heads : CoinSide.Tails;
    public TeamId? Winner => Result is null ? null
        : Result == Call ? TeamId.Away : TeamId.Home;

    public void Choose(CoinSide side)
    {
        if (Result is null) Call = side;
    }

    public void Flip()
    {
        if (Result is not null)
            throw new InvalidOperationException("The coin has already been flipped.");
        Result = _random.Next(2) == 0 ? CoinSide.Heads : CoinSide.Tails;
        TossElapsed = 0f;
    }

    public void Update(float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0f)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        if (Result is not null)
            TossElapsed = Math.Min(TossSeconds, TossElapsed + deltaTime);
    }

    public void Reset()
    {
        Call = CoinSide.Heads;
        Result = null;
        TossElapsed = 0f;
    }
}
