using Gareth.Domain.Equipments;
using Gareth.Domain.Gifts;
using Gareth.Domain.Inventories;
using Gareth.Domain.Missions;
using Gareth.Domain.Providers;
using Gareth.Domain.SharedKernel;

namespace Gareth.Domain.Players;

public sealed partial class Player
{
    public void SetGil(int amount) => _wallet.SetLucre(amount);

    public void SetFreeCrystals(int amount) => _wallet.SetGems(amount);

    public void SetTraderPoints(LotteryPointItemMasterInfo pointItem, int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(amount, pointItem.MaxLimit);

        Items.Set(pointItem.MasterLotteryPointItemId, amount);
    }

    public void SetUpgradeItem(UpgradeItemMasterInfo item, int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(amount, item.MaxLimit);

        Items.Set(item.MasterItemId, amount);
    }

    public ItemSale SellItem(Balance sold, int price)
    {
        if (price <= 0 || sold.Quantity <= 0)
        {
            throw new GameException(GameErrorType.ItemNotSellable);
        }

        _wallet.SpendItems([sold]);
        _wallet.ReceivePoints([new Balance(Balances.LucrePointId, price * sold.Quantity)]);

        return new ItemSale(Items.Of(sold.MasterId), Points.Of(Balances.LucrePointId));
    }

    private GrantedRewards Grant(
        IReadOnlyList<QuestRewardMasterInfo> rewards,
        int lucre,
        IEquipmentLotteryService equipmentLotteryService,
        IMasterDataProvider masterDataProvider,
        DateTimeOffset now)
    {
        List<LotteryEquipmentRoll> rolls =
            [.. rewards.Where(reward => reward.IsLotteryEquipment).Select(reward => equipmentLotteryService.Roll(this, reward))];
        var granted = Grant(
            [.. rewards.Select(reward => reward.Reward), .. rolls.SelectMany(roll => roll.RolledRewards).Select(reward => reward.Reward)],
            lucre,
            masterDataProvider,
            now);

        return granted with { LotteryEquipmentRolls = rolls };
    }

    private GrantedRewards Grant(IReadOnlyList<Reward> rewards, int lucre, IMasterDataProvider masterDataProvider, DateTimeOffset now)
    {
        var gems = QuantitiesOf(rewards, RewardType.Gem).Sum(balance => balance.Quantity);
        _wallet.ReceiveGems(gems);
        var (characters, heldCharacters) = KeepCharacters(QuantitiesOf(rewards, RewardType.Character), masterDataProvider, now);
        var (memoryGems, heldMemoryGems) = KeepMemoryGems(QuantitiesOf(rewards, RewardType.MemoryGem), masterDataProvider, now);
        List<long> titleIds = [.. QuantitiesOf(rewards, RewardType.Title).Select(title => title.MasterId)];
        titleIds.ForEach(AddTitle);
        List<long> stampGroupIds = [.. QuantitiesOf(rewards, RewardType.Stamp).Select(stamp => stamp.MasterId).Distinct()];
        stampGroupIds.ForEach(AddStampGroup);
        var points = QuantitiesOf(rewards, RewardType.Point).ToList();
        if (points.Count > 0)
        {
            RecordMissions(points.Select(point => new MissionCount(
                MissionTypes.PointAddTotalQuantity, point.Quantity, mission => mission.ConditionA == point.MasterId)));
        }

        return new(
            _wallet.ReceiveItems(QuantitiesOf(rewards, RewardType.Item)),
            _wallet.ReceivePoints(points.Append(new Balance(Balances.LucrePointId, lucre))),
            gems > 0 ? Gems : null)
        {
            Weapons = KeepWeapons(QuantitiesOf(rewards, RewardType.Weapon).Select(weapon => weapon.MasterId), now),
            OwnedWeapons = OwnedWeaponsOf(masterDataProvider),
            MemoryGems = memoryGems,
            Characters = characters,
            Gifts = [.. heldCharacters, .. heldMemoryGems],
            TitleIds = titleIds,
            StampGroupIds = stampGroupIds,
            Equipments = [.. QuantitiesOf(rewards, RewardType.FixedEquipment)
                .SelectMany(piece => Enumerable.Repeat(piece.MasterId, piece.Quantity))
                .Select(masterFixedEquipmentId => GrantFixedEquipment(masterFixedEquipmentId, masterDataProvider, now))
                .OfType<EquipmentRecord>()],
        };
    }

    private GrantedRewards GrantOrSend(
        IReadOnlyList<(QuestRewardMasterInfo Reward, long ReasonId)> rewards, IMasterDataProvider masterDataProvider, DateTimeOffset now)
    {
        List<GiftRecord> sent =
        [
            .. rewards
                .Where(reward => reward.Reward.IsGift)
                .Select(reward => _giftBox.Send(
                    reward.Reward.RewardType, reward.Reward.RewardItemId, reward.Reward.Quantity, reward.ReasonId, now)),
        ];
        var granted = Grant([.. rewards.Where(reward => !reward.Reward.IsGift).Select(reward => reward.Reward.Reward)], 0, masterDataProvider, now);

        return granted with { Gifts = [.. granted.Gifts, .. sent] };
    }

    private static IEnumerable<Balance> QuantitiesOf(IEnumerable<Reward> rewards, RewardType rewardType) =>
        rewards.Where(reward => reward.Type == rewardType).Select(reward => new Balance(reward.ItemId, reward.Quantity));
}
