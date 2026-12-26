namespace Gareth.Application.Operations;

public sealed record UpgradeItemBalanceOverview(
    long MasterItemId,
    string Name,
    string Category,
    int Quantity,
    int MaxLimit,
    bool IsOpen);
