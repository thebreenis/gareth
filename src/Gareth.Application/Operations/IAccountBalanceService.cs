using Gareth.Domain.Players;

namespace Gareth.Application.Operations;

public interface IAccountBalanceService
{
    Task<AccountBalanceOverview?> GetAsync(UserId userId);

    Task<AccountBalanceUpdate> SetGilAsync(UserId userId, int expectedAmount, int amount);

    Task<AccountBalanceUpdate> SetFreeCrystalsAsync(UserId userId, int expectedAmount, int amount);

    Task<AccountBalanceUpdate> SetTraderPointsAsync(UserId userId, long masterLotteryPointItemId, int expectedAmount, int amount);

    Task<AccountBalanceUpdate> SetUpgradeItemAsync(UserId userId, long masterItemId, int expectedAmount, int amount);
}
