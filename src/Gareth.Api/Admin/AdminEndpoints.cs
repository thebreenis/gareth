using System.Globalization;
using System.Reflection;
using Gareth.Api.Maintenance;
using Gareth.Api.Protocol;
using Gareth.Application.Calendars;
using Gareth.Application.Identity;
using Gareth.Application.Operations;
using Gareth.Domain.SharedKernel;
using Gareth.Infrastructure.Providers.Signing;
using Gareth.Shared;
using Microsoft.Extensions.Options;

namespace Gareth.Api.Admin;

public static class AdminEndpoints
{
    public const int DefaultRequestCount = 100;

    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/").WithTags("Admin")
            .AddEndpointFilter<AdminPortEndpointFilter>()
            .AddEndpointFilter<AdminKeyEndpointFilter>();

        admin.MapGet(AdminRoutes.Status, GetStatusAsync).WithName("AdminStatus");
        admin.MapGet(AdminRoutes.Accounts, ListAccountsAsync).WithName("AdminAccounts");
        admin.MapGet(AdminRoutes.Requests, ListRequestsAsync).WithName("AdminRequests");
        admin.MapPost(AdminRoutes.Imports, ImportAccountAsync).WithName("AdminImportAccount");
        admin.MapGet(AdminRoutes.Calendar, GetCalendar).WithName("AdminCalendar");
        admin.MapPut(AdminRoutes.Calendar, ChangeGameDateAsync).WithName("AdminChangeGameDate");
        admin.MapPut(AdminRoutes.CalendarEvent, OpenEventAsync).WithName("AdminOpenEvent");
        admin.MapNoticeAdminEndpoints();

        return app;
    }

    private static async Task<IResult> GetStatusAsync(
        IAccountOverviewService accountOverviewService,
        IResponseSigningProvider signingProvider,
        IOptions<GameProtocolOptions> gameOptions,
        IOptions<MaintenanceOptions> maintenanceOptions) =>
        TypedResults.Ok(new ServerStatus(
            typeof(AdminEndpoints).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown",
            await accountOverviewService.CountAsync(),
            signingProvider.PublicKeyFingerprint,
            gameOptions.Value.ServerHash,
            string.IsNullOrEmpty(gameOptions.Value.CatalogHash) ? null : gameOptions.Value.CatalogHash,
            maintenanceOptions.Value.Enabled > 0));

    private static async Task<IResult> ListAccountsAsync(IAccountOverviewService accountOverviewService) =>
        TypedResults.Ok((await accountOverviewService.ListAsync())
            .Select(overview => new AccountSummary(
                overview.Player?.UserId.Value,
                overview.Account.XUid.ToString(),
                overview.Account.Uuid.Value,
                overview.Player?.Name,
                overview.Account.RegisteredAt))
            .ToList());

    private static async Task<IResult> ListRequestsAsync(IRequestLogService requestLogService, int? count) =>
        TypedResults.Ok((await requestLogService.ListRecentAsync(count ?? DefaultRequestCount))
            .Select(record => new RequestLogEntry(
                record.At,
                record.Method,
                record.Path,
                record.StatusCode,
                Math.Round(record.Duration.TotalMilliseconds, 1),
                record.PlayerId,
                record.Body,
                record.ClientAddress))
            .ToList());

    private static async Task<IResult> ImportAccountAsync(
        ImportAccountRequestViewModel request,
        IIdentityService identityService)
    {
        var account = await identityService.ImportAsync(
            request.Uuid,
            request.AccountNumber,
            request.DeviceId,
            request.DevicePublicKey);

        return TypedResults.Ok(new ImportedAccountSummary(account.XUid.ToString(), account.Uuid.Value));
    }

    private static IResult GetCalendar(ICalendarService calendarService) =>
        TypedResults.Ok(StatusOf(calendarService.Overview()));

    private static async Task<IResult> ChangeGameDateAsync(GameDateChange change, ICalendarService calendarService)
    {
        if (string.Equals(change.GameDate, GameDateChange.Today, StringComparison.OrdinalIgnoreCase))
        {
            return TypedResults.Ok(StatusOf(await calendarService.ShowTodayAsync()));
        }

        return DateOnly.TryParseExact(change.GameDate, GameDateChange.DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? TypedResults.Ok(StatusOf(await calendarService.ShowDateAsync(date)))
            : throw new GameException(GameErrorType.GameDateOutOfRange, $"Give the game date as {GameDateChange.DateFormat} or {GameDateChange.Today}.");
    }

    private static async Task<IResult> OpenEventAsync(EventOpening opening, ICalendarService calendarService) =>
        TypedResults.Ok(StatusOf(await calendarService.OpenEventAsync(opening.MasterQuestEpisodeId)));

    private static GameCalendarStatus StatusOf(CalendarOverview overview) =>
        new(
            overview.Calendar.Weeks,
            DateOnly.FromDateTime(overview.ShownNow.UtcDateTime),
            [.. overview.Events.Select(scheduled => new ScheduledEventSummary(
                scheduled.Event.MasterQuestEpisodeId,
                EventNames.Of(scheduled.Event.ReleaseLabel),
                scheduled.Event.ReleaseLabel,
                scheduled.Event.OpenAt,
                scheduled.Event.CloseAt,
                scheduled.IsOpen,
                scheduled.Opening is not null))]);
}
