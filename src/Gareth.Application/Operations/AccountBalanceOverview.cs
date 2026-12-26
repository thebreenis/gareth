namespace Gareth.Application.Operations;

public sealed record AccountBalanceOverview(long UserId, string? Name, int Gil, int FreeCrystals)
{
    public long PlayerVersion { get; init; }

    public IReadOnlyList<TraderPointBalanceOverview> TraderPoints { get; init; } = Array.Empty<TraderPointBalanceOverview>();

    public IReadOnlyList<UpgradeItemBalanceOverview> UpgradeItems { get; init; } = Array.Empty<UpgradeItemBalanceOverview>();
}
