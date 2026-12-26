using System.Globalization;
using Gareth.Application.Players;
using Gareth.Domain.Inventories;
using Gareth.Domain.Players;
using Gareth.Domain.Providers;
using Gareth.Domain.SharedKernel;

namespace Gareth.Application.Operations;

internal class AccountBalanceService(
    IPlayerRepository players,
    IPlayerChanges changes,
    IMasterDataProvider masterDataProvider,
    TimeProvider timeProvider) : IAccountBalanceService
{
    public async Task<AccountBalanceOverview?> GetAsync(UserId userId) =>
        await players.GetByNumberAsync(userId.AccountNumber) is { } player ? OverviewOf(player) : null;

    public Task<AccountBalanceUpdate> SetGilAsync(UserId userId, int expectedAmount, int amount) =>
        SetAsync(userId, expectedAmount, amount, player => player.Points.Of(Balances.LucrePointId).Quantity, (player, value) => player.SetGil(value));

    public Task<AccountBalanceUpdate> SetFreeCrystalsAsync(UserId userId, int expectedAmount, int amount) =>
        SetAsync(userId, expectedAmount, amount, player => player.Gems, (player, value) => player.SetFreeCrystals(value));

    public Task<AccountBalanceUpdate> SetTraderPointsAsync(
        UserId userId, long masterLotteryPointItemId, int expectedAmount, int amount)
    {
        var pointItem = PointItems
            .FirstOrDefault(item => item.MasterLotteryPointItemId == masterLotteryPointItemId)
            ?? throw new GameException(GameErrorType.TraderPointItemNotFound);

        var limit = Math.Min(pointItem.MaxLimit, Balances.ItemLimit);
        if (expectedAmount < 0 || expectedAmount > limit || amount < 0 || amount > limit)
        {
            throw new GameException(GameErrorType.TraderPointBalanceInvalid);
        }

        return SetAsync(userId, expectedAmount, amount,
            player => player.Items.Of(masterLotteryPointItemId).Quantity,
            (player, value) => player.SetTraderPoints(pointItem, value));
    }

    public Task<AccountBalanceUpdate> SetUpgradeItemAsync(
        UserId userId, long masterItemId, int expectedAmount, int amount)
    {
        var item = UpgradeItems.FirstOrDefault(allowed => allowed.MasterItemId == masterItemId)
            ?? throw new GameException(GameErrorType.UpgradeItemNotFound);

        var limit = Math.Min(item.MaxLimit, Balances.ItemLimit);
        if (expectedAmount < 0 || expectedAmount > limit || amount < 0 || amount > limit)
        {
            throw new GameException(GameErrorType.UpgradeItemBalanceInvalid);
        }

        return SetAsync(userId, expectedAmount, amount,
            player => player.Items.Of(masterItemId).Quantity,
            (player, value) => player.SetUpgradeItem(item, value));
    }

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

    private AccountBalanceOverview OverviewOf(Player player) =>
        new(player.UserId.Value, string.IsNullOrWhiteSpace(player.Profile.Name) ? null : player.Profile.Name,
            player.Points.Of(Balances.LucrePointId).Quantity, player.Gems)
        {
            PlayerVersion = player.Version,
            TraderPoints = [.. PointItems.Select(item => new TraderPointBalanceOverview(
                item.MasterLotteryPointItemId,
                TraderPointName(item),
                player.Items.Of(item.MasterLotteryPointItemId).Quantity,
                Math.Min(item.MaxLimit, Balances.ItemLimit),
                IsOpen(item, player)))],
            UpgradeItems = [.. UpgradeItems.Select(item => new UpgradeItemBalanceOverview(
                item.MasterItemId,
                item.Name,
                item.Category,
                player.Items.Of(item.MasterItemId).Quantity,
                Math.Min(item.MaxLimit, Balances.ItemLimit),
                item.Release.IsOpenAt(timeProvider.GetUtcNow(), player.Region)))],
        };

    private IReadOnlyList<LotteryPointItemMasterInfo> PointItems => masterDataProvider.LotteryPointItems ?? [];

    private IReadOnlyList<UpgradeItemMasterInfo> UpgradeItems => masterDataProvider.UpgradeItems ?? [];

    private bool IsOpen(LotteryPointItemMasterInfo item, Player player)
    {
        var now = timeProvider.GetUtcNow();
        return item.Release.HasOpenedBy(now, player.Region) &&
            item.AutoExchangeRelease?.HasOpenedBy(now, player.Region) != true;
    }

    private static string TraderPointName(LotteryPointItemMasterInfo item)
    {
        if (item.ReleaseLabel == "release.lottery_202204_release_start")
        {
            return "Release Celebration Harvest";
        }

        const string prefix = "release.lottery_";
        if (!item.ReleaseLabel.StartsWith(prefix, StringComparison.Ordinal))
        {
            return $"Harvest trader points {item.MasterLotteryPointItemId}";
        }

        var parts = item.ReleaseLabel[prefix.Length..].Split('_', 2);
        if (parts.Length != 2 || parts[0].Length != 6 ||
            !int.TryParse(parts[0][..4], CultureInfo.InvariantCulture, out var year) ||
            !int.TryParse(parts[0][4..], CultureInfo.InvariantCulture, out var month) ||
            month is < 1 or > 12)
        {
            return $"Harvest trader points {item.MasterLotteryPointItemId}";
        }

        var kind = parts[1].EndsWith("_start", StringComparison.Ordinal) ? parts[1][..^6] : parts[1];
        var label = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(kind.Replace('_', ' '));
        return $"{label} Harvest ({new DateOnly(year, month, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture)})";
    }
}
