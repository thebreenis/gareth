namespace Gareth.Shared;

public sealed record UpgradeItemSummary(
    long MasterItemId,
    string Name,
    string Category,
    int Quantity,
    int MaxLimit,
    bool IsOpen);
