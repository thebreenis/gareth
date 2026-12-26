using System.Net;
using Gareth.Api.Tests.Behavioral.Notices;

using static Gareth.Api.Tests.Behavioral.Notices.NoticeRouteTestHarness;

namespace Gareth.Api.Tests.Behavioral.Web;

public sealed class WebNoticeDetailSpecification : IDisposable
{
    private readonly NoticeRouteTestHarness _test = new();

    public void Dispose() => _test.Dispose();
    [Fact(DisplayName = "Web notice detail should show an active notice")]
    public async Task Test1()
    {
        Given("an active notice");
        _test.NoticeServiceMock.Setup(a => a.GetAsync(Sample.Id, It.IsAny<CancellationToken>())).ReturnsAsync(Sample);
        _test.NoticeServiceMock.Setup(a => a.GetImageIdsAsync(Sample.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<string>());

        When("I open its detail page");
        var response = await _test.Client.GetAsync($"/web/notice/detail/{Sample.Id}", TestContext.Current.CancellationToken);

        Then("I expect the notice body");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Contain(Sample.Html);
    }
}
