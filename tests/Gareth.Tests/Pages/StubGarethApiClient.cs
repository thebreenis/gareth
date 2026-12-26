using Gareth.Services;
using Gareth.Shared;

namespace Gareth.Tests.Pages;

public sealed class StubGarethApiClient : IGarethApiClient
{
    public Func<Task<ServerStatus>> Status { get; init; } = () => throw new HttpRequestException("Not stubbed");

    public Func<Task<IReadOnlyList<AccountSummary>>> Accounts { get; init; } = () => throw new HttpRequestException("Not stubbed");

    public Func<long, Task<AccountBalanceSummary>> Account { get; init; } = _ => throw new HttpRequestException("Not stubbed");

    public Func<long, Task<PlayerTransferPackage>> ExportPlayer { get; init; } = _ => throw new HttpRequestException("Not stubbed");

    public Func<long, AccountPlayerImportRequest, Task<AccountPlayerImportSummary>> ImportPlayer { get; init; } = (_, _) => throw new HttpRequestException("Not stubbed");

    public Func<long, AccountBalanceChange, Task<AccountBalanceSummary>> SetGil { get; init; } = (_, _) => throw new HttpRequestException("Not stubbed");

    public Func<long, AccountBalanceChange, Task<AccountBalanceSummary>> SetFreeCrystals { get; init; } = (_, _) => throw new HttpRequestException("Not stubbed");

    public Func<long, long, AccountBalanceChange, Task<AccountBalanceSummary>> SetTraderPoints { get; init; } = (_, _, _) => throw new HttpRequestException("Not stubbed");

    public Func<long, long, AccountBalanceChange, Task<AccountBalanceSummary>> SetUpgradeItem { get; init; } = (_, _, _) => throw new HttpRequestException("Not stubbed");

    public Func<Task<IReadOnlyList<RequestLogEntry>>> Requests { get; init; } = () => throw new HttpRequestException("Not stubbed");

    public Func<Task<GameCalendarStatus>> Calendar { get; init; } = () => throw new HttpRequestException("Not stubbed");

    public Func<string, Task<GameCalendarStatus>> ChangeGameDate { get; init; } = _ => throw new HttpRequestException("Not stubbed");

    public Func<long, Task<GameCalendarStatus>> OpenEvent { get; init; } = _ => throw new HttpRequestException("Not stubbed");

    public Func<Task<IReadOnlyList<NoticeRecord>>> Notices { get; init; } = () => throw new HttpRequestException("Not stubbed");

    public Func<NoticeChange, Task<NoticeRecord>> CreateNotice { get; init; } = _ => throw new HttpRequestException("Not stubbed");

    public Func<string, NoticeChange, Task<NoticeRecord>> UpdateNotice { get; init; } = (_, _) => throw new HttpRequestException("Not stubbed");

    public Func<string, Task> DeleteNotice { get; init; } = _ => throw new HttpRequestException("Not stubbed");

    public Func<string, Stream, string, Task<NoticeImageUpload>> UploadNoticeImage { get; init; } = (_, _, _) => throw new HttpRequestException("Not stubbed");

    public Task<ServerStatus> GetStatusAsync(CancellationToken cancellationToken = default) => Status();

    public Task<IReadOnlyList<AccountSummary>> ListAccountsAsync(CancellationToken cancellationToken = default) => Accounts();

    public Task<AccountBalanceSummary> GetAccountAsync(long userId, CancellationToken cancellationToken = default) => Account(userId);

    public Task<PlayerTransferPackage> ExportPlayerAsync(long userId, CancellationToken cancellationToken = default) => ExportPlayer(userId);

    public Task<AccountPlayerImportSummary> ImportPlayerAsync(long userId, AccountPlayerImportRequest request, CancellationToken cancellationToken = default) =>
        ImportPlayer(userId, request);

    public Task<AccountBalanceSummary> SetGilAsync(long userId, AccountBalanceChange change, CancellationToken cancellationToken = default) => SetGil(userId, change);

    public Task<AccountBalanceSummary> SetFreeCrystalsAsync(long userId, AccountBalanceChange change, CancellationToken cancellationToken = default) => SetFreeCrystals(userId, change);

    public Task<AccountBalanceSummary> SetTraderPointsAsync(long userId, long masterLotteryPointItemId, AccountBalanceChange change, CancellationToken cancellationToken = default) =>
        SetTraderPoints(userId, masterLotteryPointItemId, change);

    public Task<AccountBalanceSummary> SetUpgradeItemAsync(long userId, long masterItemId, AccountBalanceChange change, CancellationToken cancellationToken = default) =>
        SetUpgradeItem(userId, masterItemId, change);

    public Task<IReadOnlyList<RequestLogEntry>> ListRequestsAsync(int count, CancellationToken cancellationToken = default) => Requests();

    public Task<GameCalendarStatus> GetCalendarAsync(CancellationToken cancellationToken = default) => Calendar();

    public Task<GameCalendarStatus> ChangeGameDateAsync(string gameDate, CancellationToken cancellationToken = default) => ChangeGameDate(gameDate);

    public Task<GameCalendarStatus> OpenEventAsync(long masterQuestEpisodeId, CancellationToken cancellationToken = default) => OpenEvent(masterQuestEpisodeId);

    public Task<IReadOnlyList<NoticeRecord>> ListNoticesAsync(CancellationToken cancellationToken = default) => Notices();

    public Task<NoticeRecord> CreateNoticeAsync(NoticeChange notice, CancellationToken cancellationToken = default) => CreateNotice(notice);

    public Task<NoticeRecord> UpdateNoticeAsync(string id, NoticeChange notice, CancellationToken cancellationToken = default) => UpdateNotice(id, notice);

    public Task DeleteNoticeAsync(string id, CancellationToken cancellationToken = default) => DeleteNotice(id);

    public Task<NoticeImageUpload> UploadNoticeImageAsync(string id, Stream image, string contentType, CancellationToken cancellationToken = default) => UploadNoticeImage(id, image, contentType);
}
