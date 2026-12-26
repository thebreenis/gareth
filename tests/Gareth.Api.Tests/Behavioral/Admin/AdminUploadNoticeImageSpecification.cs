using System.Net;
using System.Net.Http.Json;
using Gareth.Api.Tests.Behavioral.Notices;
using Gareth.Domain.Notices;
using Gareth.Shared;

using static Gareth.Api.Tests.Behavioral.Notices.NoticeRouteTestHarness;

namespace Gareth.Api.Tests.Behavioral.Admin;

public sealed class AdminUploadNoticeImageSpecification : IDisposable
{
    private readonly NoticeRouteTestHarness _test = new();

    public void Dispose() => _test.Dispose();
    [Fact(DisplayName = "Admin upload notice image should return a public image URL")]
    public async Task Test1()
    {
        Given("one saved notice and valid PNG bytes");
        _test.NoticeServiceMock.Setup(a => a.GetAsync(Sample.Id, It.IsAny<CancellationToken>())).ReturnsAsync(Sample);
        _test.NoticeServiceMock.Setup(a => a.GetImageIdsAsync(Sample.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<string>());
        var image = new NoticeImage("11111111111111111111111111111111", Sample.Id, "image/png", Png);
        _test.NoticeServiceMock.Setup(a => a.UploadImageAsync(Sample.Id, "image/png", It.IsAny<byte[]>(),
                It.IsAny<CancellationToken>())).ReturnsAsync(image);

        When("I upload the image through the admin API");
        var response = await _test.AdminAsync(HttpMethod.Post, $"/admin/notices/{Sample.Id}/images", content: NoticeRouteTestHarness.PngContent());

        Then("I expect a URL for that image");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<NoticeImageUpload>(TestContext.Current.CancellationToken))!.Url
            .Should().Be($"/web/notice/image/{Sample.Id}/{image.Id}");
    }
}
