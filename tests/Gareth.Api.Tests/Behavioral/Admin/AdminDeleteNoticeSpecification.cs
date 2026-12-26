using System.Net;
using Gareth.Api.Tests.Behavioral.Notices;

using static Gareth.Api.Tests.Behavioral.Notices.NoticeRouteTestHarness;

namespace Gareth.Api.Tests.Behavioral.Admin;

public sealed class AdminDeleteNoticeSpecification : IDisposable
{
    private readonly NoticeRouteTestHarness _test = new();

    public void Dispose() => _test.Dispose();
    [Fact(DisplayName = "Admin delete notice should remove a saved notice")]
    public async Task Test1()
    {
        Given("one saved notice");
        _test.NoticeServiceMock.Setup(a => a.DeleteAsync(Sample.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        When("I delete it through the admin API");
        var response = await _test.AdminAsync(HttpMethod.Delete, $"/admin/notices/{Sample.Id}");

        Then("I expect a no-content response");
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        _test.NoticeServiceMock.Verify(a => a.DeleteAsync(Sample.Id, It.IsAny<CancellationToken>()), Times.Once());
    }
}
