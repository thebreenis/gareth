using Gareth.Components.Pages;
using Gareth.Services;
using Gareth.Shared;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;

namespace Gareth.Tests.Pages;

public sealed class NoticesTests : BunitContext
{
    private static readonly NoticeRecord Live = new(
        "notice-1", "Welcome", "<p>Welcome back.</p>",
        new DateTimeOffset(2022, 1, 1, 0, 0, 0, TimeSpan.Zero), null);

    public NoticesTests() => Services.AddSingleton(TimeProvider.System);

    [Fact(DisplayName = "Notices page should list notices and render their titles as text")]
    public void Test1()
    {
        Given("the server has a live notice with markup in its title");
        var notice = Live with { Title = "<script>Welcome</script>" };
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Notices = () => Task.FromResult<IReadOnlyList<NoticeRecord>>([notice]),
        });

        When("I open the notices page");
        var cut = Render<Notices>();

        Then("I expect the notice listed, without the title becoming executable markup");
        cut.Find("tbody tr td").TextContent.Should().Be("<script>Welcome</script>");
        cut.FindAll("script").Should().BeEmpty();
        cut.Find("tbody tr .badge").TextContent.Should().Be("Live");
    }

    [Fact(DisplayName = "Notices page should create a notice with explicit UTC start and end times")]
    public void Test2()
    {
        Given("the server has no notices");
        var notices = new List<NoticeRecord>();
        NoticeChange? submitted = null;
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Notices = () => Task.FromResult<IReadOnlyList<NoticeRecord>>(notices),
            CreateNotice = change =>
            {
                submitted = change;
                var saved = new NoticeRecord("notice-2", change.Title, change.Html, change.StartsAt, change.EndsAt);
                notices.Add(saved);
                return Task.FromResult(saved);
            },
        });
        var cut = Render<Notices>();

        Given("a title, HTML, and UTC time window");
        cut.Find("#notice-title").Input("  Maintenance  ");
        cut.Find("#notice-html").Change("<p>Tomorrow</p>");
        cut.Find("#notice-start").Change("2026-12-26T16:05:00");
        cut.Find("#notice-end").Change("2026-12-31T16:00:00");

        When("I save the notice");
        cut.Find("form.notice-form").Submit();

        Then("I expect an exact UTC schedule and a visible confirmation");
        submitted.Should().Be(new NoticeChange(
            "Maintenance", "<p>Tomorrow</p>",
            new DateTimeOffset(2026, 12, 26, 16, 5, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 31, 16, 0, 0, TimeSpan.Zero)));
        cut.Find("[role=status].notice-ok").TextContent.Should().Be("Notice added.");
        cut.Find("tbody tr td").TextContent.Should().Be("Maintenance");
    }

    [Fact(DisplayName = "Notices page should reject an end before the start without calling the API")]
    public void Test3()
    {
        Given("the server has no notices");
        var called = false;
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Notices = () => Task.FromResult<IReadOnlyList<NoticeRecord>>([]),
            CreateNotice = _ =>
            {
                called = true;
                return Task.FromResult(Live);
            },
        });
        var cut = Render<Notices>();
        cut.Find("#notice-title").Input("Notice");
        cut.Find("#notice-html").Change("<p>Body</p>");
        cut.Find("#notice-start").Change("2026-12-28T14:00:00");
        cut.Find("#notice-end").Change("2026-12-27T13:30:00");

        When("I save the notice");
        cut.Find("form.notice-form").Submit();

        Then("I expect validation to stop it");
        called.Should().BeFalse();
        cut.Find("[role=alert]").TextContent.Should().Contain("later than the start");
    }

    [Fact(DisplayName = "Notices page should edit a saved notice")]
    public void Test4()
    {
        Given("the server has a notice");
        var notices = new List<NoticeRecord> { Live };
        NoticeChange? updated = null;
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Notices = () => Task.FromResult<IReadOnlyList<NoticeRecord>>(notices),
            UpdateNotice = (id, change) =>
            {
                id.Should().Be(Live.Id);
                updated = change;
                var saved = new NoticeRecord(id, change.Title, change.Html, change.StartsAt, change.EndsAt);
                notices[0] = saved;
                return Task.FromResult(saved);
            },
        });
        var cut = Render<Notices>();

        Given("I edit the notice title");
        cut.FindAll("tbody tr button").Single(button => button.TextContent == "Edit").Click();
        cut.Find("#notice-title").Input("Updated welcome");

        When("I save the change");
        cut.Find("form.notice-form").Submit();

        Then("I expect the edit saved");
        updated!.Title.Should().Be("Updated welcome");
        cut.Find("[role=status].notice-ok").TextContent.Should().Be("Notice updated.");
    }

    [Fact(DisplayName = "Notices page should delete a notice only after confirmation")]
    public void Test5()
    {
        Given("the server has a notice");
        var notices = new List<NoticeRecord> { Live };
        string? deleted = null;
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Notices = () => Task.FromResult<IReadOnlyList<NoticeRecord>>(notices),
            DeleteNotice = id =>
            {
                deleted = id;
                notices.Clear();
                return Task.CompletedTask;
            },
        });
        var cut = Render<Notices>();

        Given("I ask to delete the notice");
        cut.FindAll("tbody tr button").Single(button => button.TextContent == "Delete").Click();
        deleted.Should().BeNull();
        cut.Find("tbody tr td").TextContent.Should().Be("Welcome");

        When("I confirm deletion");
        cut.FindAll("tbody tr button").Single(button => button.TextContent == "Confirm delete").Click();

        Then("I expect only that notice removed");
        deleted.Should().Be(Live.Id);
        cut.FindAll("tbody tr").Should().BeEmpty();
    }

    [Fact(DisplayName = "Notices page should show when it cannot load the saved notices")]
    public void Test6()
    {
        Given("the admin API is unavailable");
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Notices = () => throw new HttpRequestException("Unavailable"),
        });

        When("I open the notices page");
        var cut = Render<Notices>();

        Then("I expect an error instead of an empty list that suggests no notices exist");
        cut.Find("[role=alert]").TextContent.Should().Contain("Could not load notices");
        cut.FindAll("form.notice-form").Should().BeEmpty();
    }

    [Fact(DisplayName = "Notices page should distinguish scheduled and ended notices from live ones")]
    public void Test7()
    {
        Given("the server has notices with different time windows");
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Notices = () => Task.FromResult<IReadOnlyList<NoticeRecord>>([
                Live,
                Live with { Id = "future", Title = "Future", StartsAt = new DateTimeOffset(2099, 1, 1, 0, 0, 0, TimeSpan.Zero) },
                Live with { Id = "ended", Title = "Ended", EndsAt = new DateTimeOffset(2023, 1, 1, 0, 0, 0, TimeSpan.Zero) },
            ]),
        });

        When("I open the notices page");
        var cut = Render<Notices>();

        Then("I expect the time windows to be clear before I edit them");
        cut.FindAll("tbody tr .badge").Select(badge => badge.TextContent)
            .Should().Equal("Live", "Scheduled", "Ended");
        cut.FindAll("tbody tr .badge").Select(badge => badge.ClassName)
            .Should().Equal("badge badge-ok", "badge badge-warning", "badge badge-failed");
    }

    [Theory(DisplayName = "Notices page should report an invalid UTC field without sending a notice: ")]
    [InlineData("invalid start", "bad start", "", "valid UTC start")]
    [InlineData("invalid end", "2026-12-26T16:05", "bad end", "valid UTC end")]
    public void Test8(string _, string start, string end, string expectedError)
    {
        Given("a notice with an invalid UTC field");
        var called = false;
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Notices = () => Task.FromResult<IReadOnlyList<NoticeRecord>>([]),
            CreateNotice = _ => { called = true; return Task.FromResult(Live); },
        });
        var cut = Render<Notices>();
        cut.Find("#notice-title").Input("Dates");
        cut.Find("#notice-html").Change("<p>Dates</p>");
        cut.Find("#notice-start").Change(start);
        cut.Find("#notice-end").Change(end);

        When("I save the notice");
        cut.Find("form.notice-form").Submit();

        Then("I expect a specific error and no API call");
        cut.Find("[role=alert]").TextContent.Should().Contain(expectedError);
        called.Should().BeFalse();
    }

    [Theory(DisplayName = "Notices page should preserve the draft when the api returns ")]
    [InlineData(System.Net.HttpStatusCode.BadRequest, "The server rejected the schedule.")]
    [InlineData(System.Net.HttpStatusCode.InternalServerError, "Could not save the notice.")]
    public void Test9(System.Net.HttpStatusCode status, string expectedMessage)
    {
        Given("the API refuses to save a valid draft");
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Notices = () => Task.FromResult<IReadOnlyList<NoticeRecord>>([]),
            CreateNotice = _ => throw new HttpRequestException("The server rejected the schedule.", null, status),
        });
        var cut = Render<Notices>();
        cut.Find("#notice-title").Input("Keep this draft");
        cut.Find("#notice-html").Change("<p>Text</p>");

        When("I save it");
        cut.Find("form.notice-form").Submit();

        Then("I expect an error and the draft still ready to retry");
        cut.Find("[role=alert]").TextContent.Should().Contain(expectedMessage);
        cut.Find("#notice-title").GetAttribute("value").Should().Be("Keep this draft");
        cut.Find("button[type=submit]").HasAttribute("disabled").Should().BeFalse();
    }

    [Fact(DisplayName = "Notices page should cancel deletion and retain a notice when deletion fails")]
    public void Test10()
    {
        Given("the API has a saved notice but cannot delete it");
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Notices = () => Task.FromResult<IReadOnlyList<NoticeRecord>>([Live]),
            DeleteNotice = _ => throw new HttpRequestException("Unavailable"),
        });
        var cut = Render<Notices>();
        cut.FindAll("tbody tr button").Single(button => button.TextContent == "Delete").Click();
        cut.FindAll("tbody tr button").Single(button => button.TextContent == "Cancel").Click();
        cut.FindAll("tbody tr button").Single(button => button.TextContent == "Delete").Click();

        When("I confirm deletion after cancelling once");
        cut.FindAll("tbody tr button").Single(button => button.TextContent == "Confirm delete").Click();

        Then("I expect the notice to remain and the failure to be shown");
        cut.Find("tbody tr td").TextContent.Should().Be("Welcome");
        cut.Find("[role=alert]").TextContent.Should().Contain("Could not delete");
    }

    [Fact(DisplayName = "Notices page should add an uploaded image tag to the unsaved draft")]
    public void Test11()
    {
        Given("a saved notice and a valid image");
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Notices = () => Task.FromResult<IReadOnlyList<NoticeRecord>>([Live]),
            UploadNoticeImage = (id, image, type) =>
            {
                id.Should().Be(Live.Id);
                type.Should().Be("image/png");
                image.ReadByte().Should().Be(137);
                return Task.FromResult(new NoticeImageUpload("/web/notice/image/notice-1/image-1"));
            },
        });
        var cut = Render<Notices>();
        cut.FindAll("tbody tr button").Single(button => button.TextContent == "Edit").Click();

        When("I upload a PNG");
        cut.FindComponent<InputFile>().UploadFiles(
            InputFileContent.CreateFromBinary([137, 80, 78, 71], "picture.png", contentType: "image/png"));

        Then("I expect its tag in the editor and an instruction to save again");
        cut.Find("#notice-html").GetAttribute("value").Should().Contain("/web/notice/image/notice-1/image-1");
        cut.Find("[role=status].notice-ok").TextContent.Should().Contain("Save changes");
    }

    [Theory(DisplayName = "Notices page should reject an upload that has ")]
    [InlineData("an unsupported type", "image/gif", 1)]
    [InlineData("no bytes", "image/png", 0)]
    [InlineData("more than two megabytes", "image/png", 2097153)]
    public void Test12(string _, string contentType, int size)
    {
        Given("a saved notice and an image that cannot be uploaded");
        var uploaded = false;
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Notices = () => Task.FromResult<IReadOnlyList<NoticeRecord>>([Live]),
            UploadNoticeImage = (_, _, _) => { uploaded = true; return Task.FromResult(new NoticeImageUpload("/image")); },
        });
        var cut = Render<Notices>();
        cut.FindAll("tbody tr button").Single(button => button.TextContent == "Edit").Click();

        When("I select the image");
        cut.FindComponent<InputFile>().UploadFiles(
            InputFileContent.CreateFromBinary(new byte[size], "picture", contentType: contentType));

        Then("I expect a format or size error before the API call");
        cut.Find("[role=alert]").TextContent.Should().Contain("Choose a PNG");
        uploaded.Should().BeFalse();
    }
}
