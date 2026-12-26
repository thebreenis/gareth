namespace Gareth.Application.Operations;

public sealed record AccountBalanceOverview(long UserId, string? Name, int Gil, int FreeCrystals)
{
    public IReadOnlyList<TraderPointBalanceOverview> TraderPoints { get; init; } = Array.Empty<TraderPointBalanceOverview>();

    public IReadOnlyList<UpgradeItemBalanceOverview> UpgradeItems { get; init; } = Array.Empty<UpgradeItemBalanceOverview>();
}
