using Ganss.Xss;

namespace Gareth.Api.Web;

public static class NoticeHtmlSanitizer
{
    private static readonly string[] Tags =
    [
        "h1", "h2", "h3", "h4", "p", "br", "hr", "div", "span",
        "strong", "b", "em", "i", "u", "s", "code", "pre",
        "ul", "ol", "li", "blockquote", "a", "img",
        "table", "thead", "tbody", "tr", "th", "td",
    ];

    public static string Sanitize(string html, string noticeId, IReadOnlySet<string> imageIds)
    {
        var options = HtmlSanitizerOptions.Empty();
        foreach (var tag in Tags)
        {
            options.AllowedTags.Add(tag);
        }

        foreach (var attribute in new[] { "href", "src", "alt", "title", "colspan", "rowspan" })
        {
            options.AllowedAttributes.Add(attribute);
        }

        options.UriAttributes.Add("href");
        options.UriAttributes.Add("src");
        options.AllowedSchemes.Add("https");

        var sanitizer = new HtmlSanitizer(options);
        sanitizer.FilterUrl += (_, args) =>
        {
            if (args.Tag.LocalName.Equals("a", StringComparison.OrdinalIgnoreCase))
            {
                if (!Uri.TryCreate(args.OriginalUrl, UriKind.Absolute, out var uri) ||
                    !uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                {
                    args.SanitizedUrl = null;
                }
            }
            else if (args.Tag.LocalName.Equals("img", StringComparison.OrdinalIgnoreCase))
            {
                const string prefix = "/web/notice/image/";
                var expectedPrefix = prefix + noticeId + "/";
                var url = args.OriginalUrl;
                var imageId = url.StartsWith(expectedPrefix, StringComparison.Ordinal)
                    ? url[expectedPrefix.Length..]
                    : string.Empty;
                if (!Guid.TryParseExact(imageId, "N", out var parsedImageId) ||
                    parsedImageId.ToString("N") != imageId || !imageIds.Contains(imageId))
                {
                    args.SanitizedUrl = null;
                }
            }
            else
            {
                args.SanitizedUrl = null;
            }
        };

        return sanitizer.Sanitize(html);
    }
}
