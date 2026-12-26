using System.Net;
using System.Net.Http.Json;
using Gareth.Api.Tests.Behavioral.Notices;
using Gareth.Shared;

using static Gareth.Api.Tests.Behavioral.Notices.NoticeRouteTestHarness;

namespace Gareth.Api.Tests.Behavioral.Admin;

public sealed class AdminUpdateNoticeSpecification : IDisposable
{
    private readonly NoticeRouteTestHarness _test = new();

    public void Dispose() => _test.Dispose();
    [Fact(DisplayName = "Admin update notice should return the edited notice")]
    public async Task Test1()
    {
        Given("one saved notice");
        _test.NoticeServiceMock.Setup(a => a.GetAsync(Sample.Id, It.IsAny<CancellationToken>())).ReturnsAsync(Sample);
        _test.NoticeServiceMock.Setup(a => a.GetImageIdsAsync(Sample.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<string>());
        _test.NoticeServiceMock.Setup(a => a.UpdateAsync(Sample.Id, "New title", It.IsAny<string>(),
                It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Sample with { Title = "New title" });

        When("I change its title through the admin API");
        var response = await _test.AdminAsync(HttpMethod.Put, $"/admin/notices/{Sample.Id}",
            new NoticeChange("New title", Sample.Html, Sample.StartsAt, Sample.EndsAt));

        Then("I expect the edited title");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<NoticeRecord>(TestContext.Current.CancellationToken))!.Title.Should().Be("New title");
    }
}
