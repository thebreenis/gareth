namespace Gareth.Shared;

public sealed record AccountBalanceSummary(long UserId, string? Name, int Gil, int FreeCrystals)
{
    public IReadOnlyList<TraderPointSummary> TraderPoints { get; init; } = Array.Empty<TraderPointSummary>();

    public IReadOnlyList<UpgradeItemSummary> UpgradeItems { get; init; } = Array.Empty<UpgradeItemSummary>();
}
