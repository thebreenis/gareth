using System.Net;
using Gareth.Components.Pages;
using Gareth.Services;
using Gareth.Shared;
using Microsoft.Extensions.DependencyInjection;

namespace Gareth.Tests.Pages;

public class AccountDetailTests : BunitContext
{
    private const long UserId = 1000001;
    private static readonly AccountBalanceSummary Initial = new(UserId, "Quilta", 1200, 80);

    private static AccountBalanceSummary WithTraderPoints(int releasePoints, int treasurePoints = 0) => new(UserId, "Quilta", 1200, 80)
    {
        TraderPoints =
        [
            new TraderPointSummary(6007002001, "Release Celebration Harvest", releasePoints, 10000, true),
            new TraderPointSummary(6007002002, "Treasure Rush Harvest", treasurePoints, 10000, false),
        ],
    };

    [Fact(DisplayName = "Account detail should show the player's current Gil and free Spirit Crystals")]
    public void Test1()
    {
        Given("the account has two balances");
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient { Account = _ => Task.FromResult(Initial) });

        When("I show the account detail page");
        var cut = Render<AccountDetail>(parameters => parameters.Add(page => page.UserId, UserId));

        Then("I expect the account identity and current balances");
        cut.Find("h1").TextContent.Should().Be("Account 1000001");
        cut.Markup.Should().Contain("Quilta").And.Contain("1,200").And.Contain("80");
        cut.Find("#gil-amount").GetAttribute("value").Should().Be("1200");
        cut.Find("#crystals-amount").GetAttribute("value").Should().Be("80");
    }

    [Fact(DisplayName = "Account detail should save Gil separately and refresh a changed crystal balance")]
    public void Test2()
    {
        Given("a crystal balance changes while Gil is being edited");
        var saved = new List<AccountBalanceChange>();
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Account = _ => Task.FromResult(Initial),
            SetGil = (_, change) =>
            {
                saved.Add(change);
                return Task.FromResult(new AccountBalanceSummary(UserId, "Quilta", 2400, 70));
            },
        });
        var cut = Render<AccountDetail>(parameters => parameters.Add(page => page.UserId, UserId));
        Given("Gil 2400 is entered");
        cut.Find("#gil-amount").Change("2400");

        When("I save Gil");
        cut.FindAll("form")[0].Submit();

        Then("I expect only the Gil request with the previous Gil as a guard");
        saved.Should().Equal(new AccountBalanceChange(1200, 2400));
        cut.Find("#crystals-amount").GetAttribute("value").Should().Be("70");
        cut.Find("[role=status]").TextContent.Should().Be("Gil is now 2,400.");
    }

    [Fact(DisplayName = "Account detail should save free crystals without changing Gil")]
    public void Test3()
    {
        Given("the account has free crystals");
        var saved = new List<AccountBalanceChange>();
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Account = _ => Task.FromResult(Initial),
            SetFreeCrystals = (_, change) =>
            {
                saved.Add(change);
                return Task.FromResult(new AccountBalanceSummary(UserId, "Quilta", 1200, 200));
            },
        });
        var cut = Render<AccountDetail>(parameters => parameters.Add(page => page.UserId, UserId));

        Given("200 free crystals are entered");
        cut.Find("#crystals-amount").Change("200");

        When("I save free crystals");
        cut.FindAll("form")[1].Submit();

        Then("I expect a free crystal request guarded by the original amount");
        saved.Should().Equal(new AccountBalanceChange(80, 200));
        cut.Find("[role=status]").TextContent.Should().Be("Free Spirit Crystals are now 200.");
        cut.Find("#gil-amount").GetAttribute("value").Should().Be("1200");
    }

    [Theory(DisplayName = "Account detail should reject an invalid Gil balance of ")]
    [InlineData("-1")]
    [InlineData("1000000000")]
    [InlineData("1.5")]
    public void Test4(string invalidAmount)
    {
        Given("the account detail page is loaded");
        var calls = 0;
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Account = _ => Task.FromResult(Initial),
            SetGil = (_, _) =>
            {
                calls++;
                return Task.FromResult(Initial);
            },
        });
        var cut = Render<AccountDetail>(parameters => parameters.Add(page => page.UserId, UserId));

        Given("the invalid Gil balance is entered");
        cut.Find("#gil-amount").Change(invalidAmount);

        When("I try to save it");
        cut.FindAll("form")[0].Submit();

        Then("I expect a validation error without an api call");
        calls.Should().Be(0);
        cut.Find("[role=alert]").TextContent.Should().Be("Enter a whole number from 0 to 999,999,999.");
    }

    [Fact(DisplayName = "Account detail should reload current balances after a stale save")]
    public void Test5()
    {
        Given("the account's Gil changes after the page loads");
        var loads = 0;
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Account = _ => Task.FromResult(++loads == 1 ? Initial : new AccountBalanceSummary(UserId, "Quilta", 1500, 75)),
            SetGil = (_, _) => throw new HttpRequestException("Stale amount", null, HttpStatusCode.Conflict),
        });
        var cut = Render<AccountDetail>(parameters => parameters.Add(page => page.UserId, UserId));

        Given("Gil 2400 is entered from the old page state");
        cut.Find("#gil-amount").Change("2400");

        When("I save Gil");
        cut.FindAll("form")[0].Submit();

        Then("I expect a conflict alert and refreshed values");
        loads.Should().Be(2);
        cut.Find("[role=alert]").TextContent.Should().Contain("changed since the page loaded");
        cut.Find("#gil-amount").GetAttribute("value").Should().Be("1500");
        cut.Find("#crystals-amount").GetAttribute("value").Should().Be("75");
    }

    [Fact(DisplayName = "Account detail should explain when an account has no enrolled player")]
    public void Test6()
    {
        Given("the api finds no enrolled player");
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Account = _ => throw new HttpRequestException("Missing", null, HttpStatusCode.NotFound),
        });

        When("I show the account detail page");
        var cut = Render<AccountDetail>(parameters => parameters.Add(page => page.UserId, UserId));

        Then("I expect a not enrolled alert and no balance editor");
        cut.Find("[role=alert]").TextContent.Should().Contain("no enrolled player");
        cut.FindAll("form").Should().BeEmpty();
    }

    [Fact(DisplayName = "Account detail should show the server's validation reason when a save fails")]
    public void Test7()
    {
        Given("the server refuses a crystal change");
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Account = _ => Task.FromResult(Initial),
            SetFreeCrystals = (_, _) => throw new HttpRequestException("Crystal limit exceeded.", null, HttpStatusCode.BadRequest),
        });
        var cut = Render<AccountDetail>(parameters => parameters.Add(page => page.UserId, UserId));

        Given("100 free crystals are entered");
        cut.Find("#crystals-amount").Change("100");

        When("I save free crystals");
        cut.FindAll("form")[1].Submit();

        Then("I expect the server's reason and no success message");
        cut.Find("[role=alert]").TextContent.Should().Be("Crystal limit exceeded.");
        cut.FindAll("[role=status]").Should().BeEmpty();
    }

    [Fact(DisplayName = "Account detail should show a loading message while the api has not responded")]
    public void Test8()
    {
        Given("the api has not responded");
        var response = new TaskCompletionSource<AccountBalanceSummary>();
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient { Account = _ => response.Task });

        When("I show the account detail page");
        var cut = Render<AccountDetail>(parameters => parameters.Add(page => page.UserId, UserId));

        Then("I expect a loading message and no form yet");
        cut.Find("[role=status]").TextContent.Should().Contain("Loading account balances");
        cut.FindAll("form").Should().BeEmpty();
    }

    [Fact(DisplayName = "Account detail should guard a crystal save with a balance refreshed after saving Gil")]
    public void Test9()
    {
        Given("the account's crystals drop while Gil is saved");
        var saved = new List<AccountBalanceChange>();
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Account = _ => Task.FromResult(Initial),
            SetGil = (_, _) => Task.FromResult(new AccountBalanceSummary(UserId, "Quilta", 2400, 70)),
            SetFreeCrystals = (_, change) =>
            {
                saved.Add(change);
                return Task.FromResult(new AccountBalanceSummary(UserId, "Quilta", 2400, 90));
            },
        });
        var cut = Render<AccountDetail>(parameters => parameters.Add(page => page.UserId, UserId));
        cut.Find("#gil-amount").Change("2400");
        cut.FindAll("form")[0].Submit();
        cut.Find("#crystals-amount").Change("90");

        When("I save free crystals");
        cut.FindAll("form")[1].Submit();

        Then("I expect the refreshed crystal amount in the guard");
        saved.Should().Equal(new AccountBalanceChange(70, 90));
    }

    [Fact(DisplayName = "Account detail should edit a selected harvest's zero trader-point balance without changing another harvest")]
    public void Test10()
    {
        Given("one harvest has points and another has none");
        var calls = new List<(long ItemId, AccountBalanceChange Change)>();
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Account = _ => Task.FromResult(WithTraderPoints(2600)),
            SetTraderPoints = (_, itemId, change) =>
            {
                calls.Add((itemId, change));
                return Task.FromResult(WithTraderPoints(2600, 300));
            },
        });
        var cut = Render<AccountDetail>(parameters => parameters.Add(page => page.UserId, UserId));

        Given("I select the zero-balance harvest and enter 300 points");
        cut.Find("#trader-harvest").Change("6007002002");
        cut.Find("#trader-amount").GetAttribute("value").Should().Be("0");
        cut.Find("#trader-amount").Change("300");

        When("I save its trader points");
        cut.FindAll("form")[2].Submit();

        Then("I expect a guarded update for just that harvest and the new balance on screen");
        calls.Should().Equal((6007002002, new AccountBalanceChange(0, 300)));
        cut.Find("#trader-amount").GetAttribute("value").Should().Be("300");
        cut.Find("[role=status]").TextContent.Should().Contain("Treasure Rush Harvest trader points are now 300.");
        cut.Find("#trader-harvest").TextContent.Should().Contain("Release Celebration Harvest · 2,600 points");
        cut.Find("#gil-amount").GetAttribute("value").Should().Be("1200");
    }

    [Fact(DisplayName = "Account detail should refresh trader points after a stale save")]
    public void Test11()
    {
        Given("Release Celebration trader points changed after the page loaded");
        var loads = 0;
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Account = _ => Task.FromResult(++loads == 1 ? WithTraderPoints(2600) : WithTraderPoints(2700)),
            SetTraderPoints = (_, _, _) => throw new HttpRequestException("Stale amount", null, HttpStatusCode.Conflict),
        });
        var cut = Render<AccountDetail>(parameters => parameters.Add(page => page.UserId, UserId));
        cut.Find("#trader-amount").Change("2800");

        When("I save the stale balance");
        cut.FindAll("form")[2].Submit();

        Then("I expect a conflict alert and the refreshed current balance");
        loads.Should().Be(2);
        cut.Find("[role=alert]").TextContent.Should().Contain("changed since the page loaded");
        cut.Find("#trader-amount").GetAttribute("value").Should().Be("2700");
    }

    [Fact(DisplayName = "Account detail should reject trader points above the selected harvest's cap")]
    public void Test12()
    {
        Given("the selected harvest has a 10,000 point cap");
        var calls = 0;
        Services.AddSingleton<IGarethApiClient>(new StubGarethApiClient
        {
            Account = _ => Task.FromResult(WithTraderPoints(2600)),
            SetTraderPoints = (_, _, _) =>
            {
                calls++;
                return Task.FromResult(WithTraderPoints(2600));
            },
        });
        var cut = Render<AccountDetail>(parameters => parameters.Add(page => page.UserId, UserId));
        cut.Find("#trader-amount").Change("10001");

        When("I try to save above the cap");
        cut.FindAll("form")[2].Submit();

        Then("I expect a validation error without changing the account");
        calls.Should().Be(0);
        cut.Find("[role=alert]").TextContent.Should().Be("Enter a whole number from 0 to 10,000.");
    }
}
