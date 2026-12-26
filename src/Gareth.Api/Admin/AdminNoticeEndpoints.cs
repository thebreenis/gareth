using Gareth.Api.Web;
using Gareth.Application.Notices;
using Gareth.Domain.Notices;
using Gareth.Domain.SharedKernel;
using Gareth.Shared;

namespace Gareth.Api.Admin;

public static class AdminNoticeEndpoints
{
    private const int MaxTitleLength = 160;
    private const int MaxHtmlLength = 20_000;
    private const int MaxImageBytes = 2 * 1024 * 1024;
    private const int MaxImagesPerNotice = 10;

    public static IEndpointRouteBuilder MapNoticeAdminEndpoints(this IEndpointRouteBuilder admin)
    {
        admin.MapGet(AdminRoutes.Notices, ListAsync).WithName("AdminListNotices");
        admin.MapPost(AdminRoutes.Notices, CreateAsync).WithName("AdminCreateNotice");
        admin.MapGet(AdminRoutes.Notices + "/{id}", GetAsync).WithName("AdminGetNotice");
        admin.MapPut(AdminRoutes.Notices + "/{id}", UpdateAsync).WithName("AdminUpdateNotice");
        admin.MapDelete(AdminRoutes.Notices + "/{id}", DeleteAsync).WithName("AdminDeleteNotice");
        admin.MapPost(AdminRoutes.Notices + "/{id}/images", UploadImageAsync).WithName("AdminUploadNoticeImage");
        return admin;
    }

    private static async Task<IResult> ListAsync(INoticeService service, CancellationToken cancellationToken)
    {
        var notices = await service.ListAsync(cancellationToken);
        var safe = new List<NoticeRecord>(notices.Count);
        foreach (var notice in notices)
        {
            safe.Add(await SanitizeStoredAsync(notice, service, cancellationToken));
        }
        return TypedResults.Ok(safe);
    }

    private static async Task<IResult> GetAsync(string id, INoticeService service, CancellationToken cancellationToken) =>
        await service.GetAsync(id, cancellationToken) is { } notice
            ? TypedResults.Ok(await SanitizeStoredAsync(notice, service, cancellationToken))
            : TypedResults.NotFound();

    private static async Task<IResult> CreateAsync(NoticeChange change, INoticeService service, CancellationToken cancellationToken)
    {
        if (ValidationError(change) is { } error)
        {
            return Invalid(error);
        }

        var safeHtml = NoticeHtmlSanitizer.Sanitize(change.Html, string.Empty, new HashSet<string>());
        var notice = await service.CreateAsync(change.Title.Trim(), safeHtml,
            change.StartsAt.ToUniversalTime(), change.EndsAt?.ToUniversalTime(), cancellationToken);
        return TypedResults.Created($"/{AdminRoutes.Notices}/{notice.Id}", ToRecord(notice));
    }

    private static async Task<IResult> UpdateAsync(
        string id, NoticeChange change, INoticeService service, CancellationToken cancellationToken)
    {
        if (ValidationError(change) is { } error)
        {
            return Invalid(error);
        }
        if (await service.GetAsync(id, cancellationToken) is null)
        {
            return TypedResults.NotFound();
        }
        var imageIds = await service.GetImageIdsAsync(id, cancellationToken);
        var safeHtml = NoticeHtmlSanitizer.Sanitize(change.Html, id, imageIds);
        var notice = await service.UpdateAsync(id, change.Title.Trim(), safeHtml,
            change.StartsAt.ToUniversalTime(), change.EndsAt?.ToUniversalTime(), cancellationToken);
        return notice is not null ? TypedResults.Ok(ToRecord(notice)) : TypedResults.NotFound();
    }

    private static async Task<IResult> DeleteAsync(string id, INoticeService service, CancellationToken cancellationToken) =>
        await service.DeleteAsync(id, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<IResult> UploadImageAsync(
        string id, HttpRequest request, INoticeService service, CancellationToken cancellationToken)
    {
        if (await service.GetAsync(id, cancellationToken) is null)
        {
            return TypedResults.NotFound();
        }
        if ((await service.GetImageIdsAsync(id, cancellationToken)).Count >= MaxImagesPerNotice)
        {
            return Invalid($"A notice can have at most {MaxImagesPerNotice} images.");
        }

        var contentType = request.ContentType?.Split(';', 2)[0].Trim().ToLowerInvariant();
        if (contentType is not ("image/png" or "image/jpeg" or "image/webp"))
        {
            return Invalid("Upload a PNG, JPEG, or WebP image.");
        }
        if (request.ContentLength > MaxImageBytes)
        {
            return TypedResults.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        using var content = new MemoryStream();
        var buffer = new byte[64 * 1024];
        int read;
        while ((read = await request.Body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (content.Length + read > MaxImageBytes)
            {
                return TypedResults.StatusCode(StatusCodes.Status413PayloadTooLarge);
            }
            content.Write(buffer, 0, read);
        }

        var data = content.ToArray();
        if (!HasImageSignature(data, contentType))
        {
            return Invalid("The file does not match its image type.");
        }

        var image = await service.UploadImageAsync(id, contentType, data, cancellationToken);
        return image is not null
            ? TypedResults.Ok(new NoticeImageUpload($"/web/notice/image/{id}/{image.Id}"))
            : TypedResults.NotFound();
    }

    private static NoticeRecord ToRecord(Notice notice) =>
        new(notice.Id, notice.Title, notice.Html, notice.StartsAt, notice.EndsAt);

    private static async Task<NoticeRecord> SanitizeStoredAsync(
        Notice notice, INoticeService service, CancellationToken cancellationToken) =>
        ToRecord(notice with
        {
            Html = NoticeHtmlSanitizer.Sanitize(notice.Html, notice.Id,
                await service.GetImageIdsAsync(notice.Id, cancellationToken)),
        });

    private static IResult Invalid(string message) => throw new GameException(GameErrorType.NoticeInvalid, message);

    private static string? ValidationError(NoticeChange change)
    {
        if (string.IsNullOrWhiteSpace(change.Title) || change.Title.Length > MaxTitleLength)
        {
            return $"Give the notice a title of at most {MaxTitleLength} characters.";
        }
        if (change.Html is null || change.Html.Length > MaxHtmlLength)
        {
            return $"Notice HTML must be at most {MaxHtmlLength} characters.";
        }
        if (change.StartsAt == default || change.EndsAt is { } end && end <= change.StartsAt)
        {
            return "The end time must be later than the start time.";
        }
        return null;
    }

    private static bool HasImageSignature(byte[] data, string contentType) => contentType switch
    {
        "image/png" => data.Length >= 8 && data.AsSpan(0, 8).SequenceEqual(
            new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
        "image/jpeg" => data.Length >= 3 && data[0] == 0xff && data[1] == 0xd8 && data[2] == 0xff,
        "image/webp" => data.Length >= 12 && data.AsSpan(0, 4).SequenceEqual("RIFF"u8) &&
            data.AsSpan(8, 4).SequenceEqual("WEBP"u8),
        _ => false,
    };
}
