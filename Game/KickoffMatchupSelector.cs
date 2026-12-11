namespace RaylibPixelFootball.Game;

internal readonly record struct KickoffMatchup(
    KickCoveragePlay Kick, KickReturnPlay Return)
{
    public KickReturnPlay CombinedPlay => Return.WithCoverage(Kick);
}

internal sealed class KickoffMatchupSelector
{
    private readonly PlayCatalog _returns;
    private readonly KickCoveragePlay _kick;
    private readonly Random _random;

    public KickoffMatchupSelector(PlayCatalog? returns = null,
        KickCoveragePlay? kick = null, Random? random = null)
    {
        _returns = returns ?? PlayCatalog.Current;
        _kick = kick ?? KickCoveragePlay.Current;
        _random = random ?? Random.Shared;
    }

    public KickoffMatchup Choose(KickoffUserRole role,
        KickReturnPlay? playerReturn = null)
    {
        return role switch
        {
            KickoffUserRole.Kick =>
                new KickoffMatchup(_kick, _returns.PickCpuReturn(_random)),
            KickoffUserRole.Receive when playerReturn is not null =>
                new KickoffMatchup(_kick, playerReturn),
            KickoffUserRole.Receive =>
                throw new ArgumentNullException(nameof(playerReturn)),
            _ => throw new ArgumentOutOfRangeException(nameof(role))
        };
    }
}
