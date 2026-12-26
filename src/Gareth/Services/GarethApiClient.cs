using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Gareth.Shared;

namespace Gareth.Services;

public class GarethApiClient(HttpClient httpClient) : IGarethApiClient
{
    public async Task<ServerStatus> GetStatusAsync(CancellationToken cancellationToken = default) =>
        await httpClient.GetFromJsonAsync<ServerStatus>(AdminRoutes.Status, cancellationToken)
            ?? throw new HttpRequestException("The API returned no server status.");

    public async Task<IReadOnlyList<AccountSummary>> ListAccountsAsync(CancellationToken cancellationToken = default) =>
        await httpClient.GetFromJsonAsync<List<AccountSummary>>(AdminRoutes.Accounts, cancellationToken) ?? [];

    public async Task<AccountBalanceSummary> GetAccountAsync(long userId, CancellationToken cancellationToken = default) =>
        await httpClient.GetFromJsonAsync<AccountBalanceSummary>($"{AdminRoutes.Accounts}/{userId}", cancellationToken)
            ?? throw new HttpRequestException("The API returned no account balances.");

    public async Task<PlayerTransferPackage> ExportPlayerAsync(long userId, CancellationToken cancellationToken = default) =>
        await httpClient.GetFromJsonAsync<PlayerTransferPackage>($"{AdminRoutes.Accounts}/{userId}/export", cancellationToken)
            ?? throw new HttpRequestException("The API returned no player export.");

    public async Task<AccountPlayerImportSummary> ImportPlayerAsync(long userId, AccountPlayerImportRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync($"{AdminRoutes.Accounts}/{userId}/import", request, cancellationToken);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict)
        {
            throw new HttpRequestException(await ReasonOfAsync(response, cancellationToken), null, response.StatusCode);
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<AccountPlayerImportSummary>(cancellationToken)
            ?? throw new HttpRequestException("The API returned no import result.");
    }

    public Task<AccountBalanceSummary> SetGilAsync(long userId, AccountBalanceChange change, CancellationToken cancellationToken = default) =>
        PutAccountBalanceAsync($"{AdminRoutes.Accounts}/{userId}/gil", change, cancellationToken);

    public Task<AccountBalanceSummary> SetFreeCrystalsAsync(long userId, AccountBalanceChange change, CancellationToken cancellationToken = default) =>
        PutAccountBalanceAsync($"{AdminRoutes.Accounts}/{userId}/crystals", change, cancellationToken);

    public Task<AccountBalanceSummary> SetTraderPointsAsync(long userId, long masterLotteryPointItemId, AccountBalanceChange change, CancellationToken cancellationToken = default) =>
        PutAccountBalanceAsync($"{AdminRoutes.Accounts}/{userId}/trader-points/{masterLotteryPointItemId}", change, cancellationToken);

    public Task<AccountBalanceSummary> SetUpgradeItemAsync(long userId, long masterItemId, AccountBalanceChange change, CancellationToken cancellationToken = default) =>
        PutAccountBalanceAsync($"{AdminRoutes.Accounts}/{userId}/upgrade-items/{masterItemId}", change, cancellationToken);

    public async Task<IReadOnlyList<RequestLogEntry>> ListRequestsAsync(int count, CancellationToken cancellationToken = default) =>
        await httpClient.GetFromJsonAsync<List<RequestLogEntry>>($"{AdminRoutes.Requests}?count={count}", cancellationToken) ?? [];

    public async Task<GameCalendarStatus> GetCalendarAsync(CancellationToken cancellationToken = default) =>
        await httpClient.GetFromJsonAsync<GameCalendarStatus>(AdminRoutes.Calendar, cancellationToken)
            ?? throw new HttpRequestException("The API returned no game date.");

    public Task<GameCalendarStatus> ChangeGameDateAsync(string gameDate, CancellationToken cancellationToken = default) =>
        PutAsync(AdminRoutes.Calendar, new GameDateChange(gameDate), cancellationToken);

    public Task<GameCalendarStatus> OpenEventAsync(long masterQuestEpisodeId, CancellationToken cancellationToken = default) =>
        PutAsync(AdminRoutes.CalendarEvent, new EventOpening(masterQuestEpisodeId), cancellationToken);

    public async Task<IReadOnlyList<NoticeRecord>> ListNoticesAsync(CancellationToken cancellationToken = default) =>
        await httpClient.GetFromJsonAsync<List<NoticeRecord>>(AdminRoutes.Notices, cancellationToken) ?? [];

    public async Task<NoticeRecord> CreateNoticeAsync(NoticeChange notice, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync(AdminRoutes.Notices, notice, cancellationToken);
        return await ReadNoticeAsync(response, cancellationToken);
    }

    public async Task<NoticeRecord> UpdateNoticeAsync(string id, NoticeChange notice, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PutAsJsonAsync(NoticePath(id), notice, cancellationToken);
        return await ReadNoticeAsync(response, cancellationToken);
    }

    public async Task DeleteNoticeAsync(string id, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.DeleteAsync(NoticePath(id), cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<NoticeImageUpload> UploadNoticeImageAsync(string id, Stream image, string contentType, CancellationToken cancellationToken = default)
    {
        using var content = new StreamContent(image);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var response = await httpClient.PostAsync($"{NoticePath(id)}/images", content, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<NoticeImageUpload>(cancellationToken)
            ?? throw new HttpRequestException("The API returned no uploaded image URL.");
    }

    private static string NoticePath(string id) => $"{AdminRoutes.Notices}/{Uri.EscapeDataString(id)}";

    private static async Task<NoticeRecord> ReadNoticeAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<NoticeRecord>(cancellationToken)
            ?? throw new HttpRequestException("The API returned no notice.");
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            throw new HttpRequestException(await ReasonOfAsync(response, cancellationToken), null, response.StatusCode);
        }

        response.EnsureSuccessStatusCode();
    }

    private async Task<GameCalendarStatus> PutAsync<T>(string path, T body, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PutAsJsonAsync(path, body, cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            throw new HttpRequestException(await ReasonOfAsync(response, cancellationToken), null, response.StatusCode);
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<GameCalendarStatus>(cancellationToken)
            ?? throw new HttpRequestException("The API returned no game date.");
    }

    private async Task<AccountBalanceSummary> PutAccountBalanceAsync(string path, AccountBalanceChange change, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PutAsJsonAsync(path, change, cancellationToken);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict)
        {
            throw new HttpRequestException(await ReasonOfAsync(response, cancellationToken), null, response.StatusCode);
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<AccountBalanceSummary>(cancellationToken)
            ?? throw new HttpRequestException("The API returned no account balances.");
    }

    private static async Task<string> ReasonOfAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            if (problem.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String &&
                detail.GetString() is { Length: > 0 } text)
            {
                return text;
            }

            if (problem.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
            {
                foreach (var field in errors.EnumerateObject())
                {
                    if (field.Value.ValueKind == JsonValueKind.Array && field.Value.EnumerateArray().FirstOrDefault() is { ValueKind: JsonValueKind.String } error &&
                        error.GetString() is { Length: > 0 } message)
                    {
                        return message;
                    }
                }
            }

            return problem.GetProperty("title").GetString() ?? "The server refused the change.";
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return "The server refused the change.";
        }
    }
}
