using System.Net;
using System.Text;
using Gareth.Application.Notices;
using Gareth.Domain.Notices;

namespace Gareth.Api.Web;

public static class WebEndpoints
{
    private const string NoNoticesPage =
        """
        <!DOCTYPE html>
        <html lang="en">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <link rel="icon" href="data:,">
        <title>Notices</title>
        <style>
        html,body{margin:0;height:100%}
        body{background:#2a1d12;color:#4a3320;font-family:sans-serif;display:flex;align-items:center;justify-content:center}
        main{background:#d8bd92;border:3px solid #8a6238;border-radius:6px;box-shadow:0 0 0 2px #3b2714,0 6px 24px #0008;padding:2em 2.5em;max-width:32em;margin:1em;text-align:center}
        h1{margin:0 0 .6em;font-size:1.4em;color:#fff;background:#6b4a2b;border-radius:4px;padding:.3em .8em;text-shadow:0 1px 2px #000}
        p{margin:0;line-height:1.5}
        </style>
        </head>
        <body>
        <main>
        <h1>Notices</h1>
        <p>No notices on this server.</p>
        </main>
        </body>
        </html>
        """;

    private const string PageStart =
        """
        <!DOCTYPE html>
        <html lang="en">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <link rel="icon" href="data:,">
        <title>Notices</title>
        <style>
        *{box-sizing:border-box}
        body{margin:0;background:#2a1d12;color:#4a3320;font:16px/1.5 sans-serif}
        main{max-width:48rem;margin:1rem auto;padding:0 1rem}
        article{background:#d8bd92;border:3px solid #8a6238;border-radius:6px;box-shadow:0 0 0 2px #3b2714,0 6px 24px #0008;margin-bottom:1.25rem;padding:1rem 1.4rem;overflow-wrap:anywhere}
        h1{margin:0 0 .8rem;background:#6b4a2b;border-radius:4px;color:#fff;padding:.35rem .8rem;text-shadow:0 1px 2px #000;font-size:1.4rem}
        h1 a{color:inherit;text-decoration:none}
        h1 a:hover{text-decoration:underline}
        .notice-body img{max-width:100%;height:auto}
        .notice-body table{border-collapse:collapse;max-width:100%}
        .notice-body td,.notice-body th{border:1px solid #8a6238;padding:.3rem}
        .notice-body pre{white-space:pre-wrap;overflow-wrap:anywhere}
        .notice-body a{color:#4b2611}
        </style>
        </head>
        <body><main>
        """;

    private const string PageEnd = "</main></body></html>";
    private const string ContentSecurityPolicy =
        "default-src 'none'; base-uri 'none'; form-action 'none'; frame-src 'none'; script-src 'none'; connect-src 'none'; style-src 'unsafe-inline'; img-src 'self' data:";

    public static IEndpointRouteBuilder MapWebEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/web/announcement", ListAsync).WithName("WebAnnouncements").ExcludeFromDescription();
        app.MapGet("/web/notice", ListAsync).WithName("WebNotices").ExcludeFromDescription();
        app.MapGet("/web/notice/detail/{id}", DetailAsync).WithName("WebNoticeDetail").ExcludeFromDescription();
        app.MapGet("/web/notice/image/{noticeId}/{imageId}", ImageAsync).WithName("WebNoticeImage").ExcludeFromDescription();
        app.Map("/web/{**rest}", Fallback).WithName("WebPage").ExcludeFromDescription();
        app.MapGet("/favicon.ico", () => Results.NoContent()).WithName("WebFavicon").ExcludeFromDescription();
        return app;
    }

    private static async Task<IResult> ListAsync(
        HttpContext context, INoticeService service, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        var notices = await service.ListActiveAsync(timeProvider.GetUtcNow(), cancellationToken);
        if (notices.Count == 0)
        {
            return Page(context, NoNoticesPage);
        }

        var html = new StringBuilder(PageStart);
        foreach (var notice in notices)
        {
            await AppendNoticeAsync(html, notice, service, cancellationToken);
        }
        html.Append(PageEnd);
        return Page(context, html.ToString());
    }

    private static async Task<IResult> DetailAsync(
        string id, HttpContext context, INoticeService service, TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var notice = await service.GetAsync(id, cancellationToken);
        var now = timeProvider.GetUtcNow();
        if (notice is null || notice.StartsAt > now || notice.EndsAt <= now)
        {
            return Page(context, NoNoticesPage);
        }

        var html = new StringBuilder(PageStart);
        await AppendNoticeAsync(html, notice, service, cancellationToken);
        html.Append(PageEnd);
        return Page(context, html.ToString());
    }

    private static async Task<IResult> ImageAsync(
        string noticeId, string imageId, HttpContext context, INoticeService service, TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var notice = await service.GetAsync(noticeId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        if (notice is null || notice.StartsAt > now || notice.EndsAt <= now)
        {
            return Results.NotFound();
        }

        var image = await service.GetImageAsync(noticeId, imageId, cancellationToken);
        if (image is null)
        {
            return Results.NotFound();
        }

        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers.CacheControl = "no-store";
        return Results.File(image.Data, image.ContentType);
    }

    private static IResult Fallback(HttpContext context) => Page(context, NoNoticesPage);

    private static IResult Page(HttpContext context, string html)
    {
        context.Response.Headers.ContentSecurityPolicy = ContentSecurityPolicy;
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers.CacheControl = "no-store";
        return Results.Content(html, "text/html; charset=utf-8");
    }

    private static async Task AppendNoticeAsync(
        StringBuilder html, Notice notice, INoticeService service, CancellationToken cancellationToken)
    {
        var safeTitle = WebUtility.HtmlEncode(notice.Title);
        var safeId = Uri.EscapeDataString(notice.Id);
        var imageIds = await service.GetImageIdsAsync(notice.Id, cancellationToken);
        var safeBody = NoticeHtmlSanitizer.Sanitize(notice.Html, notice.Id, imageIds);
        html.Append("<article><h1><a href=\"/web/notice/detail/")
            .Append(safeId).Append("\">").Append(safeTitle).Append("</a></h1><div class=\"notice-body\">")
            .Append(safeBody).Append("</div></article>");
    }
}
