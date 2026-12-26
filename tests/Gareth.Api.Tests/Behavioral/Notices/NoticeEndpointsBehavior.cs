using System.Net;
using System.Net.Http.Json;
using Gareth.Domain.Notices;
using Gareth.Domain.Providers;
using Gareth.Shared;

namespace Gareth.Api.Tests.Behavioral.Notices;

public sealed class NoticeEndpointsBehavior : IDisposable
{
    private static readonly byte[] Png = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 0];
    private readonly BehavioralTestContext<Program> _context = new(WebApplicationFactoryFixture.CommandLineArguments());
    private readonly Dictionary<string, Notice> _notices = [];
    private readonly Dictionary<(string NoticeId, string ImageId), NoticeImage> _images = [];
    private readonly HttpClient _client;
    private DateTimeOffset _now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    public NoticeEndpointsBehavior()
    {
        var repository = _context.Mock<INoticeRepository>();
        repository.Setup(a => a.ListAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => (IReadOnlyList<Notice>)_notices.Values.ToList());
        repository.Setup(a => a.ListActiveAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DateTimeOffset at, CancellationToken _) => (IReadOnlyList<Notice>)_notices.Values
                .Where(notice => notice.StartsAt <= at && (notice.EndsAt is null || notice.EndsAt > at)).ToList());
        repository.Setup(a => a.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string id, CancellationToken _) => _notices.GetValueOrDefault(id));
        repository.Setup(a => a.CreateAsync(It.IsAny<Notice>(), It.IsAny<CancellationToken>()))
            .Returns((Notice notice, CancellationToken _) =>
            {
                _notices.Add(notice.Id, notice);
                return Task.CompletedTask;
            });
        repository.Setup(a => a.ReplaceAsync(It.IsAny<Notice>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Notice notice, CancellationToken _) =>
            {
                if (!_notices.ContainsKey(notice.Id)) return false;
                _notices[notice.Id] = notice;
                return true;
            });
        repository.Setup(a => a.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string id, CancellationToken _) =>
            {
                if (!_notices.Remove(id)) return false;
                foreach (var key in _images.Keys.Where(key => key.NoticeId == id).ToList()) _images.Remove(key);
                return true;
            });
        repository.Setup(a => a.AddImageAsync(It.IsAny<NoticeImage>(), It.IsAny<CancellationToken>()))
            .Returns((NoticeImage image, CancellationToken _) =>
            {
                _images.Add((image.NoticeId, image.Id), image);
                return Task.CompletedTask;
            });
        repository.Setup(a => a.GetImageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string noticeId, string imageId, CancellationToken _) =>
                _images.GetValueOrDefault((noticeId, imageId)));
        repository.Setup(a => a.GetImageIdsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string noticeId, CancellationToken _) => (IReadOnlySet<string>)_images.Keys
                .Where(key => key.NoticeId == noticeId).Select(key => key.ImageId).ToHashSet());

        _context.Mock<IGuidProvider>().Setup(a => a.NewGuid()).Returns(Guid.NewGuid);
        _context.Mock<TimeProvider>().Setup(a => a.GetUtcNow()).Returns(() => _now);
        _client = _context.CreateClient();
    }

    public void Dispose() => _context.Dispose();

    [Theory(DisplayName = "Notice admin routes should require the admin API key for ")]
    [InlineData("listing", "GET", "/admin/notices", false, false)]
    [InlineData("creating", "POST", "/admin/notices", true, false)]
    [InlineData("reading", "GET", "/admin/notices/some-id", false, false)]
    [InlineData("updating", "PUT", "/admin/notices/some-id", true, false)]
    [InlineData("deleting", "DELETE", "/admin/notices/some-id", false, false)]
    [InlineData("uploading an image", "POST", "/admin/notices/some-id/images", false, true)]
    public async Task Test1(string _, string method, string path, bool jsonBody, bool imageBody)
    {
        Given("an admin notice request with no API key");
        using var request = new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = imageBody ? PngContent() : jsonBody ? JsonContent.Create(Change("Private", "<p>Body</p>")) : null,
        };

        When("I call the route");
        var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        Then("I expect unauthorized and no stored changes");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        _notices.Should().BeEmpty();
        _images.Should().BeEmpty();
    }

    [Fact(DisplayName = "Notice admin should create, list, update, and delete scheduled notices")]
    public async Task Test2()
    {
        Given("a notice with start and end times two hours ahead of UTC");
        var start = new DateTimeOffset(2026, 12, 26, 9, 0, 0, TimeSpan.FromHours(2));
        var end = start.AddDays(2);

        When("I create it through the admin API");
        var response = await AdminAsync(HttpMethod.Post, "/admin/notices", new NoticeChange("  Opening  ", "<p>Hello <strong>Mana</strong></p>", start, end));

        Then("I expect it to be stored and manageable with UTC times");
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await response.Content.ReadFromJsonAsync<NoticeRecord>(TestContext.Current.CancellationToken))!;
        created.Id.Should().NotBeNullOrWhiteSpace();
        response.Headers.Location!.OriginalString.Should().Be($"/admin/notices/{created.Id}");
        created.Title.Should().Be("Opening");
        created.Html.Should().Contain("<strong>Mana</strong>");
        created.StartsAt.Should().Be(start.ToUniversalTime());
        created.EndsAt.Should().Be(end.ToUniversalTime());

        var list = await AdminAsync(HttpMethod.Get, "/admin/notices");
        list.StatusCode.Should().Be(HttpStatusCode.OK);
        (await list.Content.ReadFromJsonAsync<List<NoticeRecord>>(TestContext.Current.CancellationToken))!
            .Should().ContainSingle().Which.Id.Should().Be(created.Id);

        var updated = await AdminAsync(HttpMethod.Put, $"/admin/notices/{created.Id}", Change("Revised", "<h2>New body</h2>"));
        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        (await updated.Content.ReadFromJsonAsync<NoticeRecord>(TestContext.Current.CancellationToken))!.Title.Should().Be("Revised");
        var read = await AdminAsync(HttpMethod.Get, $"/admin/notices/{created.Id}");
        (await read.Content.ReadFromJsonAsync<NoticeRecord>(TestContext.Current.CancellationToken))!.Html.Should().Contain("New body");

        (await AdminAsync(HttpMethod.Delete, $"/admin/notices/{created.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await AdminAsync(HttpMethod.Get, $"/admin/notices/{created.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await AdminAsync(HttpMethod.Delete, $"/admin/notices/{created.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var emptyList = await AdminAsync(HttpMethod.Get, "/admin/notices");
        (await emptyList.Content.ReadFromJsonAsync<List<NoticeRecord>>(TestContext.Current.CancellationToken))!
            .Should().BeEmpty();
    }

    [Fact(DisplayName = "Notice pages and images should begin at the UTC start and end at the UTC end")]
    public async Task Test3()
    {
        Given("a scheduled notice with an uploaded image");
        var start = _now.AddSeconds(1);
        var end = start.AddSeconds(2);
        var notice = await CreateAsync("Boundary notice", "<p>Visible now</p>", start, end);
        var image = await UploadAsync(notice.Id);
        var detailPath = $"/web/notice/detail/{notice.Id}";

        When("I open the public pages and image across both schedule boundaries");
        var visibility = new List<bool>();
        visibility.Add(await IsVisibleAsync());
        _now = start;
        visibility.Add(await IsVisibleAsync());
        _now = end.AddTicks(-1);
        visibility.Add(await IsVisibleAsync());
        _now = end;
        visibility.Add(await IsVisibleAsync());

        Then("I expect start inclusive and end exclusive visibility");
        visibility.Should().Equal(false, true, true, false);

        async Task<bool> IsVisibleAsync()
        {
            bool? visible = null;
            foreach (var path in new[] { "/web/notice", "/web/announcement", detailPath })
            {
                var html = await _client.GetStringAsync(path, TestContext.Current.CancellationToken);
                var pageVisible = html.Contains("Boundary notice", StringComparison.Ordinal);
                visible ??= pageVisible;
                pageVisible.Should().Be(visible.Value, $"{path} at {_now:O}");
                html.Contains("No notices on this server.", StringComparison.Ordinal).Should().Be(!pageVisible);
            }
            var imageResponse = await _client.GetAsync(image.Url, TestContext.Current.CancellationToken);
            imageResponse.StatusCode.Should().Be(visible!.Value ? HttpStatusCode.OK : HttpStatusCode.NotFound);
            return visible.Value;
        }
    }

    [Fact(DisplayName = "Notice HTML should preserve formatting and uploaded images while removing executable and external content")]
    public async Task Test4()
    {
        Given("a notice and another notice with uploaded images");
        var notice = await CreateAsync("<img src=x onerror=alert(1)>", "<p>Safe <strong>bold</strong></p><script>alert(1)</script><a href=\"javascript:alert(1)\">bad</a><a href=\"https://example.org\">good</a><img src=\"https://example.org/tracker.png\" onerror=\"alert(1)\">", _now.AddMinutes(-1));
        var image = await UploadAsync(notice.Id);
        var foreign = await CreateAsync("Other", "<p>Other</p>", _now.AddMinutes(-1));
        var foreignImage = await UploadAsync(foreign.Id);
        var html = $"<h2>Pictures</h2><img src=\"{image.Url}\" alt=\"local\"><img src=\"{foreignImage.Url}\"><img src=\"https://example.org/track.png\"><a href=\"javascript:alert(2)\">bad</a><a href=\"https://example.org\">good</a><p onclick=\"alert(3)\">Safe</p>";

        When("I save the HTML");
        var update = await AdminAsync(HttpMethod.Put, $"/admin/notices/{notice.Id}", Change(notice.Title, html));

        Then("I expect safe content and an escaped title on the public page");
        var stored = (await update.Content.ReadFromJsonAsync<NoticeRecord>(TestContext.Current.CancellationToken))!.Html;
        var pageResponse = await _client.GetAsync($"/web/notice/detail/{notice.Id}", TestContext.Current.CancellationToken);
        var page = await pageResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        update.StatusCode.Should().Be(HttpStatusCode.OK);
        stored.Should().Contain("<h2>Pictures</h2>").And.Contain(image.Url).And.Contain("https://example.org");
        stored.Should().NotContain(foreignImage.Url).And.NotContain("track.png").And.NotContain("javascript:").And.NotContain("onclick");
        page.Should().Contain("&lt;img src=x onerror=alert(1)&gt;").And.Contain(image.Url);
        page.Should().NotContain("<script").And.NotContain("onclick").And.NotContain(foreignImage.Url).And.NotContain("track.png");
        pageResponse.Headers.GetValues("Content-Security-Policy").Single().Should().Contain("script-src 'none'");
        pageResponse.Headers.GetValues("X-Content-Type-Options").Single().Should().Be("nosniff");
    }

    [Fact(DisplayName = "Notice image upload should validate PNG bytes and serve them while the notice exists")]
    public async Task Test5()
    {
        Given("an active notice");
        var notice = await CreateAsync("Picture", "<p>Image</p>", _now.AddMinutes(-1));

        Given("an invalid image and an oversized upload are refused");
        var bad = await AdminAsync(HttpMethod.Post, $"/admin/notices/{notice.Id}/images", content: new ByteArrayContent([1, 2, 3], 0, 3)
        {
            Headers = { ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png") },
        });
        var tooLarge = await AdminAsync(HttpMethod.Post, $"/admin/notices/{notice.Id}/images", content: PngContent(new byte[2 * 1024 * 1024 + 1]));

        When("I upload a valid PNG");
        var image = await UploadAsync(notice.Id);

        Then("I expect the image served with its original bytes and removed with its notice");
        await bad.ShouldBeTheFollowingServiceExceptionBadRequestAsync("NoticeInvalid", "The notice is invalid.", "The file does not match its image type.");
        tooLarge.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        image.Url.Should().StartWith($"/web/notice/image/{notice.Id}/");
        var read = await _client.GetAsync(image.Url, TestContext.Current.CancellationToken);
        read.StatusCode.Should().Be(HttpStatusCode.OK);
        read.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        (await read.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)).Should().Equal(Png);

        (await AdminAsync(HttpMethod.Delete, $"/admin/notices/{notice.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _client.GetAsync(image.Url, TestContext.Current.CancellationToken)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Notice admin should reject an empty title and an end time at or before the start")]
    public async Task Test6()
    {
        Given("an empty title is refused");
        var emptyTitle = await AdminAsync(HttpMethod.Post, "/admin/notices", Change(" ", "<p>Body</p>"));

        When("I create a notice whose end is its start");
        var badTime = await AdminAsync(HttpMethod.Post, "/admin/notices", new NoticeChange("Bad time", "<p>Body</p>", _now, _now));

        Then("I expect specific validation errors and no stored notices");
        await emptyTitle.ShouldBeTheFollowingServiceExceptionBadRequestAsync("NoticeInvalid", "The notice is invalid.", "Give the notice a title of at most 160 characters.");
        await badTime.ShouldBeTheFollowingServiceExceptionBadRequestAsync("NoticeInvalid", "The notice is invalid.", "The end time must be later than the start time.");
        _notices.Should().BeEmpty();
    }

    [Fact(DisplayName = "Notice admin should reject invalid edits and updates to missing notices")]
    public async Task Test7()
    {
        Given("an existing notice and an unknown notice id");
        var notice = await CreateAsync("Original", "<p>Keep this</p>", _now.AddMinutes(-1));
        var missing = await AdminAsync(HttpMethod.Put, "/admin/notices/missing", Change("New", "<p>Body</p>"));

        When("I submit an invalid title for the existing notice");
        var invalid = await AdminAsync(HttpMethod.Put, $"/admin/notices/{notice.Id}", Change(" ", "<p>Body</p>"));

        Then("I expect both edits refused and the original notice preserved");
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await invalid.ShouldBeTheFollowingServiceExceptionBadRequestAsync("NoticeInvalid", "The notice is invalid.", "Give the notice a title of at most 160 characters.");
        _notices[notice.Id].Title.Should().Be("Original");
    }

    [Fact(DisplayName = "Notice image upload should reject missing notices, unsupported types, and an eleventh image")]
    public async Task Test8()
    {
        Given("a notice with space for ten uploaded images");
        var notice = await CreateAsync("Picture limit", "<p>Gallery</p>", _now.AddMinutes(-1));
        using var unsupported = ImageContent(Png, "image/gif");
        var missing = await AdminAsync(HttpMethod.Post, "/admin/notices/missing/images", content: PngContent());
        var wrongType = await AdminAsync(HttpMethod.Post, $"/admin/notices/{notice.Id}/images", content: unsupported);
        for (var index = 0; index < 10; index++)
        {
            await UploadAsync(notice.Id);
        }

        When("I upload an eleventh image");
        var eleventh = await AdminAsync(HttpMethod.Post, $"/admin/notices/{notice.Id}/images", content: PngContent());

        Then("I expect the three refusals and exactly ten stored images");
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await wrongType.ShouldBeTheFollowingServiceExceptionBadRequestAsync("NoticeInvalid", "The notice is invalid.", "Upload a PNG, JPEG, or WebP image.");
        await eleventh.ShouldBeTheFollowingServiceExceptionBadRequestAsync("NoticeInvalid", "The notice is invalid.", "A notice can have at most 10 images.");
        _images.Should().HaveCount(10);
    }

    [Fact(DisplayName = "Notice image upload should limit a stream even when its length is unknown")]
    public async Task Test9()
    {
        Given("an active notice and an image stream without a content length");
        var notice = await CreateAsync("Stream limit", "<p>Gallery</p>", _now.AddMinutes(-1));
        var bytes = new byte[2 * 1024 * 1024 + 1];
        Png.CopyTo(bytes, 0);
        using var content = new UnknownLengthContent(bytes);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        content.Headers.ContentLength.Should().BeNull();

        When("I upload beyond the image size limit");
        var response = await AdminAsync(HttpMethod.Post, $"/admin/notices/{notice.Id}/images", content: content);

        Then("I expect the streamed upload rejected without storing it");
        response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        _images.Should().BeEmpty();
    }

    [Fact(DisplayName = "Notice image upload should accept JPEG and WebP signatures and keep their media types")]
    public async Task Test10()
    {
        Given("an active notice and valid JPEG and WebP signatures");
        var notice = await CreateAsync("Image formats", "<p>Gallery</p>", _now.AddMinutes(-1));
        byte[] jpeg = [0xff, 0xd8, 0xff, 0x00];
        byte[] webp = [(byte)'R', (byte)'I', (byte)'F', (byte)'F', 0, 0, 0, 0,
            (byte)'W', (byte)'E', (byte)'B', (byte)'P'];
        var jpegUpload = await AdminAsync(HttpMethod.Post, $"/admin/notices/{notice.Id}/images", content: ImageContent(jpeg, "image/jpeg"));

        When("I upload a WebP after the JPEG");
        var webpUpload = await AdminAsync(HttpMethod.Post, $"/admin/notices/{notice.Id}/images", content: ImageContent(webp, "image/webp"));

        Then("I expect both image types served without byte changes");
        jpegUpload.StatusCode.Should().Be(HttpStatusCode.OK);
        webpUpload.StatusCode.Should().Be(HttpStatusCode.OK);
        var jpegUrl = (await jpegUpload.Content.ReadFromJsonAsync<NoticeImageUpload>(TestContext.Current.CancellationToken))!.Url;
        var webpUrl = (await webpUpload.Content.ReadFromJsonAsync<NoticeImageUpload>(TestContext.Current.CancellationToken))!.Url;
        var jpegRead = await _client.GetAsync(jpegUrl, TestContext.Current.CancellationToken);
        var webpRead = await _client.GetAsync(webpUrl, TestContext.Current.CancellationToken);
        jpegRead.Content.Headers.ContentType!.MediaType.Should().Be("image/jpeg");
        webpRead.Content.Headers.ContentType!.MediaType.Should().Be("image/webp");
        (await jpegRead.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)).Should().Equal(jpeg);
        (await webpRead.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)).Should().Equal(webp);
    }

    private NoticeChange Change(string title, string html) => new(title, html, _now.AddMinutes(-1), null);

    private async Task<NoticeRecord> CreateAsync(string title, string html, DateTimeOffset startsAt, DateTimeOffset? endsAt = null)
    {
        var response = await AdminAsync(HttpMethod.Post, "/admin/notices", new NoticeChange(title, html, startsAt, endsAt));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<NoticeRecord>(TestContext.Current.CancellationToken))!;
    }

    private async Task<NoticeImageUpload> UploadAsync(string noticeId)
    {
        var response = await AdminAsync(HttpMethod.Post, $"/admin/notices/{noticeId}/images", content: PngContent());
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<NoticeImageUpload>(TestContext.Current.CancellationToken))!;
    }

    private static ByteArrayContent PngContent(byte[]? data = null)
    {
        var content = new ByteArrayContent(data ?? Png);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        return content;
    }

    private static ByteArrayContent ImageContent(byte[] data, string contentType)
    {
        var content = new ByteArrayContent(data);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        return content;
    }

    private sealed class UnknownLengthContent(byte[] data) : HttpContent
    {
        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            await stream.WriteAsync(data);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    private async Task<HttpResponseMessage> AdminAsync(HttpMethod method, string path, object? body = null, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method, path)
        {
            Content = content ?? (body is null ? null : JsonContent.Create(body, body.GetType())),
        };
        request.Headers.Add(AdminHeaders.ApiKey, Defaults.AdminKey);
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
