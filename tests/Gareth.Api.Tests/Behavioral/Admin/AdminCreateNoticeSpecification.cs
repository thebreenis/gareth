using System.Net;
using System.Net.Http.Json;
using Gareth.Api.Tests.Behavioral.Notices;
using Gareth.Shared;

using static Gareth.Api.Tests.Behavioral.Notices.NoticeRouteTestHarness;

namespace Gareth.Api.Tests.Behavioral.Admin;

public sealed class AdminCreateNoticeSpecification : IDisposable
{
    private readonly NoticeRouteTestHarness _test = new();

    public void Dispose() => _test.Dispose();
    [Fact(DisplayName = "Admin create notice should save a notice and return its location")]
    public async Task Test1()
    {
        Given("a notice ready to save");
        _test.NoticeServiceMock.Setup(a => a.CreateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTimeOffset>(),
                It.IsAny<DateTimeOffset?>(), It.IsAny<CancellationToken>())).ReturnsAsync(Sample);

        When("I create it through the admin API");
        var response = await _test.AdminAsync(HttpMethod.Post, "/admin/notices",
            new NoticeChange(Sample.Title, Sample.Html, Sample.StartsAt, Sample.EndsAt));

        Then("I expect its location and id");
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location!.OriginalString.Should().Be($"/admin/notices/{Sample.Id}");
        (await response.Content.ReadFromJsonAsync<NoticeRecord>(TestContext.Current.CancellationToken))!.Id.Should().Be(Sample.Id);
    }
}
