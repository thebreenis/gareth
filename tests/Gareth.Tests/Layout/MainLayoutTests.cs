using Bunit.TestDoubles;
using Gareth.Components.Layout;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Gareth.Tests.Layout;

public class MainLayoutTests : BunitContext
{
    private static readonly RenderFragment PageBody = builder => builder.AddMarkupContent(0, "<h1>Accounts</h1>");

    private readonly BunitAuthorizationContext _authorization;

    public MainLayoutTests() => _authorization = AddAuthorization();

    [Fact(DisplayName = "Main layout should render the page inside a focusable main landmark")]
    public void Test1()
    {
        When("I show a page in the main layout");
        var cut = RenderLayout();

        Then("I expect the page inside main, which a skip link can focus");
        var main = cut.Find("main");
        main.Id.Should().Be("main");
        main.GetAttribute("tabindex").Should().Be("-1");
        main.QuerySelector("h1")!.TextContent.Should().Be("Accounts");
    }

    [Theory(DisplayName = "Main layout should point the skip link at the main landmark of the current page when the address ")]
    [InlineData("has no fragment", "accounts", "accounts#main")]
    [InlineData("already has a fragment", "accounts#top", "accounts#main")]
    [InlineData("is the home page", "", "#main")]
    public void Test2(string _, string address, string expectedHref)
    {
        Given("the browser is at the address");
        Services.GetRequiredService<NavigationManager>().NavigateTo(address);

        When("I show a page in the main layout");
        var cut = RenderLayout();

        Then("I expect the skip link to be first and to target main on the same page");
        var skipLink = cut.Find("a.skip-link");
        skipLink.GetAttribute("href").Should().Be(expectedHref);
        skipLink.TextContent.Should().Be("Skip to main content");
    }

    [Fact(DisplayName = "Main layout should name the site in its header and offer the primary navigation")]
    public void Test3()
    {
        When("I show a page in the main layout");
        var cut = RenderLayout();

        Then("I expect the site name and a labelled navigation to the dashboard pages");
        cut.Find("header .site-name").TextContent.Should().Be("Gareth server dashboard");
        var navigation = cut.Find("header nav");
        navigation.GetAttribute("aria-label").Should().Be("Primary");
        navigation.QuerySelectorAll("a").Select(link => (link.TextContent, link.GetAttribute("href")))
            .Should().Equal(("Status", string.Empty), ("Accounts", "accounts"), ("Requests", "requests"), ("Game date", "calendar"), ("Notices", "notices"));
    }

    [Theory(DisplayName = "Main layout should mark only the current page's link as active when the browser is at ")]
    [InlineData("the status page", "", "Status")]
    [InlineData("the accounts page", "accounts", "Accounts")]
    [InlineData("the requests page", "requests", "Requests")]
    [InlineData("the game date page", "calendar", "Game date")]
    [InlineData("the notices page", "notices", "Notices")]
    public void Test4(string _, string address, string expectedActiveLink)
    {
        Given("the browser is at a dashboard page");
        Services.GetRequiredService<NavigationManager>().NavigateTo(address);

        When("I show a page in the main layout");
        var cut = RenderLayout();

        Then("I expect only that page's link to be active");
        cut.FindAll("nav a.active").Select(link => link.TextContent).Should().Equal(expectedActiveLink);
    }

    [Fact(DisplayName = "Main layout should include an error alert with reload and dismiss controls for Blazor to reveal")]
    public void Test5()
    {
        When("I show a page in the main layout");
        var cut = RenderLayout();

        Then("I expect the error alert with a reload link and a labelled dismiss button");
        var alert = cut.Find("#blazor-error-ui");
        alert.GetAttribute("role").Should().Be("alert");
        alert.QuerySelector("a.reload")!.GetAttribute("href").Should().Be(".");
        alert.QuerySelector("button.dismiss")!.GetAttribute("aria-label").Should().Be("Dismiss error");
    }

    [Fact(DisplayName = "Main layout should offer a sign-out button when the operator has signed in")]
    public void Test6()
    {
        Given("a signed-in operator");
        _authorization.SetAuthorized("operator");

        When("I show a page in the main layout");
        var cut = RenderLayout();

        Then("I expect a sign-out form that posts to the dashboard");
        var form = cut.Find("header nav form");
        form.GetAttribute("action").Should().Be("/sign-out");
        form.QuerySelector("button")!.TextContent.Should().Be("Sign out");
    }

    [Fact(DisplayName = "Main layout should leave out the sign-out button when nobody has signed in")]
    public void Test7()
    {
        When("I show a page in the main layout without signing in");
        var cut = RenderLayout();

        Then("I expect no sign-out form");
        cut.FindAll("form").Should().BeEmpty();
    }

    #region Helpers

    private IRenderedComponent<MainLayout> RenderLayout() =>
        Render<MainLayout>(parameters => parameters.Add(layout => layout.Body, PageBody));

    #endregion
}
