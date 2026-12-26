using System.Text.Json;
using Gareth.Domain.Providers;

namespace Gareth.Infrastructure.Providers.MasterData;

internal sealed partial class MasterDataProvider
{
    private readonly Dictionary<long, LotteryMasterInfo> lotteries = Load("MasterLottery.json", ReadLotteries, options.Directory);
    private readonly Dictionary<long, List<LotteryRateGroup>> rateGroups = Load("MasterLotteryRate.json", ReadRateGroups, options.Directory);
    private readonly Dictionary<long, List<LotteryRewardMasterInfo>> rewards = Load("MasterLotteryReward.json", ReadRewards, options.Directory);
    private readonly Dictionary<long, List<LotteryStepMasterInfo>> lotterySteps = Load("MasterLotteryStep.json", ReadLotterySteps, options.Directory);
    private readonly Dictionary<long, LotteryPointItemRow> lotteryPointItems = Load("MasterLotteryPointItem.json", ReadLotteryPointItems, options.Directory);

    public LotteryMasterInfo? FindLottery(long masterLotteryId) =>
        lotteries.TryGetValue(masterLotteryId, out var lottery) ? lottery : null;

    public IReadOnlyList<LotteryRateGroup> RateGroupsOf(long masterLotteryRateGroupId) =>
        rateGroups.TryGetValue(masterLotteryRateGroupId, out var groups) ? groups : [];

    public IReadOnlyList<LotteryRewardMasterInfo> RewardsOf(long masterLotteryRewardGroupId) =>
        rewards.TryGetValue(masterLotteryRewardGroupId, out var rows) ? rows : [];

    public IReadOnlyList<LotteryStepMasterInfo> LotteryStepsOf(long masterLotteryId) =>
        lotterySteps.TryGetValue(masterLotteryId, out var rows) ? rows : [];

    public LotteryPointItemMasterInfo? FindLotteryPointItem(long masterLotteryShopId) =>
        lotteryPointItems.TryGetValue(masterLotteryShopId, out var row) ? PointItemOf(row) : null;

    public IReadOnlyList<LotteryPointItemMasterInfo> LotteryPointItems =>
        [.. lotteryPointItems.Values.OrderBy(row => row.MasterLotteryPointItemId).Select(PointItemOf)];

    private static Dictionary<long, LotteryMasterInfo> ReadLotteries(Stream stream) =>
        JsonSerializer.Deserialize<List<LotteryRow>>(stream, SerializationOptions)!
            .ToDictionary(row => row.MasterLotteryId, row => new LotteryMasterInfo(
                row.MasterLotteryId,
                row.MasterLotteryShopId,
                row.MasterLotteryRateGroupId,
                row.RewardCount,
                row.GemCost,
                row.TicketCost,
                row.LimitDrawCount,
                row.ConsumeItemId,
                row.Point,
                WholeNumberOf(row.ReplaceRateGroupStep),
                LongNumberOf(row.ReplaceRateGroupStepId)));

    private static Dictionary<long, List<LotteryStepMasterInfo>> ReadLotterySteps(Stream stream) =>
        JsonSerializer.Deserialize<List<LotteryStepRow>>(stream, SerializationOptions)!
            .GroupBy(row => row.MasterLotteryId)
            .ToDictionary(group => group.Key, group => group
                .OrderBy(row => row.Step)
                .Select(row => new LotteryStepMasterInfo(
                    row.MasterLotteryId,
                    row.Step,
                    row.NextStep,
                    row.MasterLotteryRateGroupId,
                    WholeNumberOf(row.ReplaceRateGroupStep),
                    LongNumberOf(row.ReplaceRateGroupStepId),
                    row.RewardCount,
                    row.GemCost,
                    row.TicketCost,
                    row.Point))
                .ToList());

    private static Dictionary<long, LotteryPointItemRow> ReadLotteryPointItems(Stream stream) =>
        JsonSerializer.Deserialize<List<LotteryPointItemRow>>(stream, SerializationOptions)!
            .ToDictionary(row => row.MasterLotteryShopId);

    private LotteryPointItemMasterInfo PointItemOf(LotteryPointItemRow row) =>
        new(
            row.MasterLotteryPointItemId,
            row.MasterLotteryShopId,
            row.MaxLimit,
            row.AutoExchangeRate,
            row.AutoExchangeMasterRewardGroupId,
            string.IsNullOrEmpty(row.AutoExchangeReleaseLabel) ? null : ReleaseOf(row.AutoExchangeReleaseLabel))
        {
            ReleaseLabel = row.ReleaseLabel ?? string.Empty,
            Release = ReleaseOf(row.ReleaseLabel),
        };

    private static Dictionary<long, List<LotteryRateGroup>> ReadRateGroups(Stream stream) =>
        JsonSerializer.Deserialize<List<LotteryRateRow>>(stream, SerializationOptions)!
            .GroupBy(row => row.MasterLotteryRateGroupId)
            .ToDictionary(
                group => group.Key,
                group => group.Select(row => new LotteryRateGroup(row.MasterLotteryRewardGroupId, row.Rate)).ToList());

    private static Dictionary<long, List<LotteryRewardMasterInfo>> ReadRewards(Stream stream) =>
        JsonSerializer.Deserialize<List<LotteryRewardRow>>(stream, SerializationOptions)!
            .GroupBy(row => row.MasterLotteryRewardGroupId)
            .ToDictionary(
                group => group.Key,
                group => group.Select(row => new LotteryRewardMasterInfo(
                    row.MasterLotteryRewardId, row.LotteryRewardType, row.LotteryRewardId)).ToList());

    private sealed record LotteryRow
    {
        public long MasterLotteryId { get; init; }

        public long MasterLotteryShopId { get; init; }

        public long MasterLotteryRateGroupId { get; init; }

        public int RewardCount { get; init; }

        public int GemCost { get; init; }

        public int TicketCost { get; init; }

        public int LimitDrawCount { get; init; }

        public long ConsumeItemId { get; init; }

        public int Point { get; init; }

        public string? ReplaceRateGroupStep { get; init; }

        public string? ReplaceRateGroupStepId { get; init; }
    }

    private sealed record LotteryPointItemRow
    {
        public string? ReleaseLabel { get; init; }

        public long MasterLotteryPointItemId { get; init; }

        public long MasterLotteryShopId { get; init; }

        public int MaxLimit { get; init; }

        public int AutoExchangeRate { get; init; }

        public long AutoExchangeMasterRewardGroupId { get; init; }

        public string? AutoExchangeReleaseLabel { get; init; }
    }

    private sealed record LotteryStepRow
    {
        public long MasterLotteryId { get; init; }

        public int Step { get; init; }

        public int NextStep { get; init; }

        public long MasterLotteryRateGroupId { get; init; }

        public string? ReplaceRateGroupStep { get; init; }

        public string? ReplaceRateGroupStepId { get; init; }

        public int RewardCount { get; init; }

        public int GemCost { get; init; }

        public int TicketCost { get; init; }

        public int Point { get; init; }
    }

    private sealed record LotteryRateRow
    {
        public long MasterLotteryRateGroupId { get; init; }

        public long MasterLotteryRewardGroupId { get; init; }

        public int Rate { get; init; }
    }

    private sealed record LotteryRewardRow
    {
        public long MasterLotteryRewardId { get; init; }

        public long MasterLotteryRewardGroupId { get; init; }

        public int LotteryRewardType { get; init; }

        public long LotteryRewardId { get; init; }
    }
}
