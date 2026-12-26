using System.Net;
using Gareth.Api.Tests.Behavioral.Notices;

using static Gareth.Api.Tests.Behavioral.Notices.NoticeRouteTestHarness;

namespace Gareth.Api.Tests.Behavioral.Web;

public sealed class WebNoticesSpecification : IDisposable
{
    private readonly NoticeRouteTestHarness _test = new();

    public void Dispose() => _test.Dispose();
    [Fact(DisplayName = "Web notices should list active notices")]
    public async Task Test1()
    {
        Given("an active notice");
        _test.NoticeServiceMock.Setup(a => a.ListActiveAsync(Now, It.IsAny<CancellationToken>()))
            .ReturnsAsync([Sample]);
        _test.NoticeServiceMock.Setup(a => a.GetImageIdsAsync(Sample.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<string>());

        When("I open the notice page");
        var response = await _test.Client.GetAsync("/web/notice", TestContext.Current.CancellationToken);

        Then("I expect the notice title");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Contain(Sample.Title);
    }
}
