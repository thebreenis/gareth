using System.Net;
using System.Text.Json;

namespace Gareth.Services;

public static class AccountTransferDownloads
{
    public static RouteHandlerBuilder MapAccountTransferDownloads(this WebApplication app) =>
        app.MapGet("/accounts/{userId:long}/export", DownloadAsync).WithName("DashboardAccountExport");

    private static async Task<IResult> DownloadAsync(long userId, IGarethApiClient api, HttpContext context)
    {
        Gareth.Shared.PlayerTransferPackage transfer;
        try
        {
            transfer = await api.ExportPlayerAsync(userId, context.RequestAborted);
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return Results.NotFound();
        }

        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        var content = JsonSerializer.SerializeToUtf8Bytes(transfer, JsonSerializerOptions.Web);
        return Results.File(content, "application/json", $"gareth-player-{userId}.json");
    }
}
