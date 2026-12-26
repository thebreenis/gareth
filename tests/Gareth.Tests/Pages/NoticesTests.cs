using Gareth.Components.Pages;
using Gareth.Services;
using Gareth.Shared;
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
}
