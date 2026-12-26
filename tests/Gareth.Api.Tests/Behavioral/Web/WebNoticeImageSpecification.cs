using System.Net;
using Gareth.Api.Tests.Behavioral.Notices;
using Gareth.Domain.Notices;

using static Gareth.Api.Tests.Behavioral.Notices.NoticeRouteTestHarness;

namespace Gareth.Api.Tests.Behavioral.Web;

public sealed class WebNoticeImageSpecification : IDisposable
{
    private readonly NoticeRouteTestHarness _test = new();

    public void Dispose() => _test.Dispose();
    [Fact(DisplayName = "Web notice image should serve an active notice's uploaded bytes")]
    public async Task Test1()
    {
        Given("an active notice with a PNG image");
        var image = new NoticeImage("11111111111111111111111111111111", Sample.Id, "image/png", Png);
        _test.NoticeServiceMock.Setup(a => a.GetAsync(Sample.Id, It.IsAny<CancellationToken>())).ReturnsAsync(Sample);
        _test.NoticeServiceMock.Setup(a => a.GetImageAsync(Sample.Id, image.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(image);

        When("I fetch the image");
        var response = await _test.Client.GetAsync($"/web/notice/image/{Sample.Id}/{image.Id}", TestContext.Current.CancellationToken);

        Then("I expect the PNG bytes");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        (await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)).Should().Equal(Png);
    }
}
