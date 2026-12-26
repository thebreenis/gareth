using System.Globalization;
using System.Reflection;
using Gareth.Api.Maintenance;
using Gareth.Api.Protocol;
using Gareth.Application.Calendars;
using Gareth.Application.Identity;
using Gareth.Application.Operations;
using Gareth.Domain.Inventories;
using Gareth.Domain.Players;
using Gareth.Domain.SharedKernel;
using Gareth.Infrastructure.Providers.Signing;
using Gareth.Shared;
using Microsoft.AspNetCore.Mvc;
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
        admin.MapGet(AdminRoutes.Account, GetAccountAsync).WithName("AdminAccount");
        admin.MapGet(AdminRoutes.AccountExport, ExportAccountAsync).WithName("AdminExportAccount");
        admin.MapPost(AdminRoutes.AccountImport, ImportAccountPlayerAsync).WithName("AdminImportAccountPlayer")
            .WithMetadata(new RequestSizeLimitAttribute(22 * 1024 * 1024));
        admin.MapPut(AdminRoutes.AccountGil, SetAccountGilAsync).WithName("AdminSetAccountGil");
        admin.MapPut(AdminRoutes.AccountCrystals, SetAccountCrystalsAsync).WithName("AdminSetAccountCrystals");
        admin.MapPut(AdminRoutes.AccountTraderPoints, SetAccountTraderPointsAsync).WithName("AdminSetAccountTraderPoints");
        admin.MapPut(AdminRoutes.AccountUpgradeItem, SetAccountUpgradeItemAsync).WithName("AdminSetAccountUpgradeItem");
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

    private static async Task<IResult> GetAccountAsync(long userId, IAccountBalanceService balances)
    {
        var id = UserId.From(userId);
        if (id is null || await balances.GetAsync(id) is not { } balance)
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Ok(SummaryOf(balance));
    }

    private static async Task<IResult> ExportAccountAsync(
        long userId, HttpContext context, IAccountPlayerTransferService transfers)
    {
        var id = UserId.From(userId);
        if (id is null || await transfers.ExportAsync(id) is not { } package)
        {
            return TypedResults.NotFound();
        }

        context.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(package);
    }

    private static async Task<IResult> ImportAccountPlayerAsync(
        long userId, AccountPlayerImportRequest request, HttpContext context, IAccountPlayerTransferService transfers)
    {
        var id = UserId.From(userId);
        if (id is null || await transfers.ImportAsync(id, request) is not { } imported)
        {
            return TypedResults.NotFound();
        }

        context.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(imported);
    }

    private static Task<IResult> SetAccountGilAsync(long userId, AccountBalanceChange change, IAccountBalanceService balances) =>
        SetAccountBalanceAsync(userId, change, balances.SetGilAsync);

    private static Task<IResult> SetAccountCrystalsAsync(long userId, AccountBalanceChange change, IAccountBalanceService balances) =>
        SetAccountBalanceAsync(userId, change, balances.SetFreeCrystalsAsync);

    private static async Task<IResult> SetAccountTraderPointsAsync(
        long userId, long masterLotteryPointItemId, AccountBalanceChange change, IAccountBalanceService balances)
    {
        var id = UserId.From(userId);
        if (id is null)
        {
            return TypedResults.NotFound();
        }

        AccountBalanceUpdate update;
        try
        {
            update = await balances.SetTraderPointsAsync(id, masterLotteryPointItemId, change.ExpectedAmount, change.Amount);
        }
        catch (GameException exception) when (exception.ErrorType is GameErrorType.PlayerNotFound or GameErrorType.TraderPointItemNotFound)
        {
            return TypedResults.NotFound();
        }

        if (update.Stale)
        {
            throw new GameException(GameErrorType.AccountBalanceChanged);
        }

        return TypedResults.Ok(SummaryOf(update.Balance));
    }

    private static async Task<IResult> SetAccountUpgradeItemAsync(
        long userId, long masterItemId, AccountBalanceChange change, IAccountBalanceService balances)
    {
        var id = UserId.From(userId);
        if (id is null)
        {
            return TypedResults.NotFound();
        }

        AccountBalanceUpdate update;
        try
        {
            update = await balances.SetUpgradeItemAsync(id, masterItemId, change.ExpectedAmount, change.Amount);
        }
        catch (GameException exception) when (exception.ErrorType is GameErrorType.PlayerNotFound or GameErrorType.UpgradeItemNotFound)
        {
            return TypedResults.NotFound();
        }

        if (update.Stale)
        {
            throw new GameException(GameErrorType.AccountBalanceChanged);
        }

        return TypedResults.Ok(SummaryOf(update.Balance));
    }

    private static async Task<IResult> SetAccountBalanceAsync(
        long userId, AccountBalanceChange change, Func<UserId, int, int, Task<AccountBalanceUpdate>> setAsync)
    {
        var id = UserId.From(userId);
        if (id is null)
        {
            return TypedResults.NotFound();
        }

        if (change.ExpectedAmount is < 0 or > Balances.PointLimit || change.Amount is < 0 or > Balances.PointLimit)
        {
            throw new GameException(GameErrorType.AccountBalanceInvalid);
        }

        AccountBalanceUpdate update;
        try
        {
            update = await setAsync(id, change.ExpectedAmount, change.Amount);
        }
        catch (GameException exception) when (exception.ErrorType == GameErrorType.PlayerNotFound)
        {
            return TypedResults.NotFound();
        }

        if (update.Stale)
        {
            throw new GameException(GameErrorType.AccountBalanceChanged);
        }

        return TypedResults.Ok(SummaryOf(update.Balance));
    }

    private static AccountBalanceSummary SummaryOf(AccountBalanceOverview balance) =>
        new(balance.UserId, balance.Name, balance.Gil, balance.FreeCrystals)
        {
            PlayerVersion = balance.PlayerVersion,
            TraderPoints = balance.TraderPoints.Count == 0
                ? Array.Empty<TraderPointSummary>()
                : [.. balance.TraderPoints.Select(point => new TraderPointSummary(
                    point.MasterLotteryPointItemId, point.Name, point.Quantity, point.MaxLimit, point.IsOpen))],
            UpgradeItems = balance.UpgradeItems.Count == 0
                ? Array.Empty<UpgradeItemSummary>()
                : [.. balance.UpgradeItems.Select(item => new UpgradeItemSummary(
                    item.MasterItemId, item.Name, item.Category, item.Quantity, item.MaxLimit, item.IsOpen))],
        };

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
