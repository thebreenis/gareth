using System.Net;
using Gareth.Api.Tests.Behavioral.Notices;
using Gareth.Domain.Notices;

using static Gareth.Api.Tests.Behavioral.Notices.NoticeRouteTestHarness;

namespace Gareth.Api.Tests.Behavioral.Web;

public sealed class WebAnnouncementsSpecification : IDisposable
{
    private readonly NoticeRouteTestHarness _test = new();

    public void Dispose() => _test.Dispose();
    [Fact(DisplayName = "Web announcements should show the no-notices page when nothing is active")]
    public async Task Test1()
    {
        Given("no active notices");
        _test.NoticeServiceMock.Setup(a => a.ListActiveAsync(Now, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Notice>());

        When("I open the announcement page");
        var response = await _test.Client.GetAsync("/web/announcement", TestContext.Current.CancellationToken);

        Then("I expect the no-notices page");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .Should().Contain("No notices on this server.");
    }
}
