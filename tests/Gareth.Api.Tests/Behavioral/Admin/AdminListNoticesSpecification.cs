using System.Net;
using System.Net.Http.Json;
using Gareth.Api.Tests.Behavioral.Notices;
using Gareth.Shared;

using static Gareth.Api.Tests.Behavioral.Notices.NoticeRouteTestHarness;

namespace Gareth.Api.Tests.Behavioral.Admin;

public sealed class AdminListNoticesSpecification : IDisposable
{
    private readonly NoticeRouteTestHarness _test = new();

    public void Dispose() => _test.Dispose();
    [Fact(DisplayName = "Admin list notices should return the saved notices")]
    public async Task Test1()
    {
        Given("one saved notice");
        _test.NoticeServiceMock.Setup(a => a.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([Sample]);
        _test.NoticeServiceMock.Setup(a => a.GetImageIdsAsync(Sample.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<string>());

        When("I list notices through the admin API");
        var response = await _test.AdminAsync(HttpMethod.Get, "/admin/notices");

        Then("I expect that notice in the response");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<List<NoticeRecord>>(TestContext.Current.CancellationToken))!
            .Should().ContainSingle().Which.Id.Should().Be(Sample.Id);
    }
}
