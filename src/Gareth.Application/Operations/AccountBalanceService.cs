using Gareth.Application.Players;
using Gareth.Domain.Inventories;
using Gareth.Domain.Players;

namespace Gareth.Application.Operations;

internal class AccountBalanceService(IPlayerRepository players, IPlayerChanges changes) : IAccountBalanceService
{
    public async Task<AccountBalanceOverview?> GetAsync(UserId userId) =>
        await players.GetByNumberAsync(userId.AccountNumber) is { } player ? OverviewOf(player) : null;

    public Task<AccountBalanceUpdate> SetGilAsync(UserId userId, int expectedAmount, int amount) =>
        SetAsync(userId, expectedAmount, amount, player => player.Points.Of(Balances.LucrePointId).Quantity, (player, value) => player.SetGil(value));

    public Task<AccountBalanceUpdate> SetFreeCrystalsAsync(UserId userId, int expectedAmount, int amount) =>
        SetAsync(userId, expectedAmount, amount, player => player.Gems, (player, value) => player.SetFreeCrystals(value));

    private Task<AccountBalanceUpdate> SetAsync(
        UserId userId,
        int expectedAmount,
        int amount,
        Func<Player, int> currentAmount,
        Action<Player, int> setAmount) =>
        changes.ApplyAsync(userId, player =>
        {
            var current = currentAmount(player);
            if (current != expectedAmount)
            {
                return new AccountBalanceUpdate(OverviewOf(player), Stale: true, Changed: false);
            }

            if (current == amount)
            {
                return new AccountBalanceUpdate(OverviewOf(player), Stale: false, Changed: false);
            }

            setAmount(player, amount);
            return new AccountBalanceUpdate(OverviewOf(player), Stale: false, Changed: true);
        }, result => result.Changed);

    private static AccountBalanceOverview OverviewOf(Player player) =>
        new(player.UserId.Value, string.IsNullOrWhiteSpace(player.Profile.Name) ? null : player.Profile.Name,
            player.Points.Of(Balances.LucrePointId).Quantity, player.Gems);
}
