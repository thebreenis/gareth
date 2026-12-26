namespace Gareth.Domain.Providers;

public partial interface IMasterDataProvider
{
    int ItemPriceOf(long masterItemId);

    ExchangeItemMasterInfo? FindExchangeItem(long masterExchangeItemId);

    IReadOnlyList<UpgradeItemMasterInfo> UpgradeItems { get; }
}
