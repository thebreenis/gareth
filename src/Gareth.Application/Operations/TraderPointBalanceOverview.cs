namespace Gareth.Application.Operations;

public sealed record TraderPointBalanceOverview(
    long MasterLotteryPointItemId,
    string Name,
    int Quantity,
    int MaxLimit,
    bool IsOpen);
