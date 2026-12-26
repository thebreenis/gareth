using Gareth.Shared;

namespace Gareth.Services;

public interface IGarethApiClient
{
    Task<ServerStatus> GetStatusAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AccountSummary>> ListAccountsAsync(CancellationToken cancellationToken = default);

    Task<AccountBalanceSummary> GetAccountAsync(long userId, CancellationToken cancellationToken = default);

    Task<PlayerTransferPackage> ExportPlayerAsync(long userId, CancellationToken cancellationToken = default);

    Task<AccountPlayerImportSummary> ImportPlayerAsync(long userId, AccountPlayerImportRequest request, CancellationToken cancellationToken = default);

    Task<AccountBalanceSummary> SetGilAsync(long userId, AccountBalanceChange change, CancellationToken cancellationToken = default);

    Task<AccountBalanceSummary> SetFreeCrystalsAsync(long userId, AccountBalanceChange change, CancellationToken cancellationToken = default);

    Task<AccountBalanceSummary> SetTraderPointsAsync(long userId, long masterLotteryPointItemId, AccountBalanceChange change, CancellationToken cancellationToken = default);

    Task<AccountBalanceSummary> SetUpgradeItemAsync(long userId, long masterItemId, AccountBalanceChange change, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RequestLogEntry>> ListRequestsAsync(int count, CancellationToken cancellationToken = default);

    Task<GameCalendarStatus> GetCalendarAsync(CancellationToken cancellationToken = default);

    Task<GameCalendarStatus> ChangeGameDateAsync(string gameDate, CancellationToken cancellationToken = default);

    Task<GameCalendarStatus> OpenEventAsync(long masterQuestEpisodeId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NoticeRecord>> ListNoticesAsync(CancellationToken cancellationToken = default);

    Task<NoticeRecord> CreateNoticeAsync(NoticeChange notice, CancellationToken cancellationToken = default);

    Task<NoticeRecord> UpdateNoticeAsync(string id, NoticeChange notice, CancellationToken cancellationToken = default);

    Task DeleteNoticeAsync(string id, CancellationToken cancellationToken = default);

    Task<NoticeImageUpload> UploadNoticeImageAsync(string id, Stream image, string contentType, CancellationToken cancellationToken = default);
}
