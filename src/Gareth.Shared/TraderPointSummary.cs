namespace Gareth.Shared;

public sealed record TraderPointSummary(
    long MasterLotteryPointItemId,
    string Name,
    int Quantity,
    int MaxLimit,
    bool IsOpen);
