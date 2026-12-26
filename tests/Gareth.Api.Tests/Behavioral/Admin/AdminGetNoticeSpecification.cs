using System.Net;
using System.Net.Http.Json;
using Gareth.Api.Tests.Behavioral.Notices;
using Gareth.Shared;

using static Gareth.Api.Tests.Behavioral.Notices.NoticeRouteTestHarness;

namespace Gareth.Api.Tests.Behavioral.Admin;

public sealed class AdminGetNoticeSpecification : IDisposable
{
    private readonly NoticeRouteTestHarness _test = new();

    public void Dispose() => _test.Dispose();
    [Fact(DisplayName = "Admin get notice should return a saved notice")]
    public async Task Test1()
    {
        Given("one saved notice");
        _test.NoticeServiceMock.Setup(a => a.GetAsync(Sample.Id, It.IsAny<CancellationToken>())).ReturnsAsync(Sample);
        _test.NoticeServiceMock.Setup(a => a.GetImageIdsAsync(Sample.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<string>());

        When("I fetch it through the admin API");
        var response = await _test.AdminAsync(HttpMethod.Get, $"/admin/notices/{Sample.Id}");

        Then("I expect its title");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<NoticeRecord>(TestContext.Current.CancellationToken))!.Title.Should().Be(Sample.Title);
    }
}
