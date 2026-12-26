using Gareth.Components.Pages;
using Gareth.Services;
using Gareth.Shared;
using Microsoft.Extensions.DependencyInjection;

namespace Gareth.Tests.Pages;

public class AccountsTests : BunitContext
{
    [Fact(DisplayName = "Accounts page should show a row for each account in a captioned table")]
    public void Test1()
    {
        Given("the api returns two accounts");
        IReadOnlyList<AccountSummary> accounts =
        [
            new(1000001, "1000000000000001", "a1b2c3d4e5f60718293a4b5c6d7e8f90", "Quilta", new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero)),
            new(1000002, "1000000000000002", "b2c3d4e5f60718293a4b5c6d7e8f90a1", string.Empty, new DateTimeOffset(2026, 12, 13, 9, 30, 0, TimeSpan.Zero)),
        ];
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient { Accounts = () => Task.FromResult(accounts) });

        When("I show the accounts page");
        var cut = Render<Accounts>();

        Then("I expect a caption that counts the accounts");
        cut.Find("caption").TextContent.Should().Be("2 accounts, oldest first");

        Then("I expect a row for each account");
        var rows = cut.FindAll("tbody tr");
        rows.Should().HaveCount(2);
        rows[0].TextContent.Should().Contain("1000001").And.Contain("Quilta").And.Contain("2026-12-01 08:00:00");
        rows[1].TextContent.Should().Contain("(not named yet)");

        Then("I expect enrolled players to link to their account details");
        rows[0].QuerySelector("a")!.GetAttribute("href").Should().Be("/accounts/1000001");
        rows[1].QuerySelector("a")!.GetAttribute("href").Should().Be("/accounts/1000002");
    }

    [Fact(DisplayName = "Accounts page should give every column header a column scope")]
    public void Test2()
    {
        Given("the api returns an account");
        IReadOnlyList<AccountSummary> accounts =
        [
            new(1000001, "1000000000000001", "a1b2c3d4e5f60718293a4b5c6d7e8f90", "Quilta", new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero)),
        ];
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient { Accounts = () => Task.FromResult(accounts) });

        When("I show the accounts page");
        var cut = Render<Accounts>();

        Then("I expect every header cell to be scoped to its column");
        cut.FindAll("thead th").Should().OnlyContain(header => header.GetAttribute("scope") == "col");
    }

    [Fact(DisplayName = "Accounts page should explain how accounts are created when there are none")]
    public void Test3()
    {
        Given("the api returns no accounts");
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient { Accounts = () => Task.FromResult<IReadOnlyList<AccountSummary>>([]) });

        When("I show the accounts page");
        var cut = Render<Accounts>();

        Then("I expect no table and an explanation");
        cut.FindAll("table").Should().BeEmpty();
        cut.Markup.Should().Contain("A device creates one the first time it starts the game.");
    }

    [Fact(DisplayName = "Accounts page should say when a device has not enrolled a player yet")]
    public void Test5()
    {
        Given("the api returns an account without a player");
        IReadOnlyList<AccountSummary> accounts =
        [
            new(null, "1000000000000003", "c3d4e5f60718293a4b5c6d7e8f90a1b2", null, new DateTimeOffset(2026, 12, 13, 10, 0, 0, TimeSpan.Zero)),
        ];
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient { Accounts = () => Task.FromResult(accounts) });

        When("I show the accounts page");
        var cut = Render<Accounts>();

        Then("I expect the row to say that no player is enrolled");
        cut.Find("tbody tr").TextContent.Should().Contain("Not enrolled yet").And.Contain("None");
        cut.FindAll("tbody tr a").Should().BeEmpty();
    }

    [Fact(DisplayName = "Accounts page should alert when the api is unreachable")]
    public void Test4()
    {
        Given("the api is unreachable");
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient());

        When("I show the accounts page");
        var cut = Render<Accounts>();

        Then("I expect an alert saying the accounts could not be loaded");
        cut.Find("[role=alert]").TextContent.Should().Contain("Could not load the accounts");
    }

    [Fact(DisplayName = "Accounts page should announce that it is loading when the api has not responded yet")]
    public void Test6()
    {
        Given("the api has not responded yet");
        var response = new TaskCompletionSource<IReadOnlyList<AccountSummary>>();
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient { Accounts = () => response.Task });

        When("I show the accounts page");
        var cut = Render<Accounts>();

        Then("I expect a status message saying it is loading, and no table");
        cut.Find("[role=status]").TextContent.Should().Contain("Loading accounts");
        cut.FindAll("table").Should().BeEmpty();
    }
}
