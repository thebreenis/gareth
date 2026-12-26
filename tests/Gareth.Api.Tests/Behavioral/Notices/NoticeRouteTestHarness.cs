using System.Net.Http.Json;
using Gareth.Application.Notices;
using Gareth.Domain.Notices;
using Gareth.Shared;

namespace Gareth.Api.Tests.Behavioral.Notices;

internal sealed class NoticeRouteTestHarness : IDisposable
{
    internal static DateTimeOffset Now { get; } = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
    internal static Notice Sample { get; } = new("0123456789abcdef0123456789abcdef", "Holiday notice", "<p>Enjoy the event.</p>", Now.AddDays(-1), null);
    internal static byte[] Png { get; } = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 0];

    private readonly BehavioralTestContext<Program> _context = new(WebApplicationFactoryFixture.CommandLineArguments());
    internal Mock<INoticeService> NoticeServiceMock { get; }
    internal HttpClient Client { get; }

    internal NoticeRouteTestHarness()
    {
        NoticeServiceMock = _context.Mock<INoticeService>();
        _context.Mock<TimeProvider>().Setup(a => a.GetUtcNow()).Returns(Now);
        Client = _context.CreateClient();
    }

    internal async Task<HttpResponseMessage> AdminAsync(HttpMethod method, string path, object? body = null, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method, path)
        {
            Content = content ?? (body is null ? null : JsonContent.Create(body, body.GetType())),
        };
        request.Headers.Add(AdminHeaders.ApiKey, Defaults.AdminKey);
        return await Client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    internal static ByteArrayContent PngContent()
    {
        var content = new ByteArrayContent(Png);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        return content;
    }

    public void Dispose() => _context.Dispose();
}
