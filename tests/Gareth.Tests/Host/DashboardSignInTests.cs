using System.Net;
using System.Text.RegularExpressions;
using Gareth.Services;
using Gareth.Shared;
using Gareth.Tests.Pages;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Gareth.Tests.Host;

public sealed partial class DashboardSignInTests : IDisposable
{
    private const string Password = "correct horse battery staple";

    private static readonly ServerStatus Status = new("1.0.0", 3, "9f86d081884c7d65", "gareth", null, false);

    private readonly WebApplicationFactory<Program> _factory = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Api:BaseUrl", "http://gareth-api.test/");
            builder.UseSetting("Api:AdminKey", "test-admin-key");
            builder.UseSetting("Dashboard:Password", Password);
            builder.ConfigureTestServices(services => services.AddSingleton<IGarethApiClient>(
                new StubGarethApiClient { Status = () => Task.FromResult(Status) }));
        });

    private readonly HttpClient _client;

    public DashboardSignInTests() =>
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact(DisplayName = "Dashboard should send a visitor to the sign-in page when a password is set and they haven't signed in")]
    public async Task Test1()
    {
        When("I open the status page without signing in");
        var response = await _client.GetAsync("/", Xunit.TestContext.Current.CancellationToken);

        Then("I expect a redirect to the sign-in page that comes back here");
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.PathAndQuery.Should().Be("/sign-in?ReturnUrl=%2F");
    }

    [Fact(DisplayName = "Dashboard should show the sign-in page without signing in")]
    public async Task Test2()
    {
        When("I open the sign-in page");
        var response = await _client.GetAsync("/sign-in", Xunit.TestContext.Current.CancellationToken);

        Then("I expect the form, with its password field");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken);
        html.Should().Contain("<title>Sign in · Gareth</title>").And.Contain("type=\"password\"");
    }

    [Fact(DisplayName = "Dashboard should sign in with the right password and send the operator back to the page they came from")]
    public async Task Test3()
    {
        When("I sign in with the right password, coming from the requests page");
        var signIn = await SignInAsync(Password, "/requests");

        Then("I expect to be sent back there");
        signIn.StatusCode.Should().Be(HttpStatusCode.Redirect);
        signIn.Headers.Location!.OriginalString.Should().Be("/requests");
    }

    [Fact(DisplayName = "Dashboard should show the pages when signed in with the right password")]
    public async Task Test4()
    {
        Given("an operator signed in with the right password");
        await SignInAsync(Password, "/requests");

        When("I open the status page");
        var status = await _client.GetAsync("/", Xunit.TestContext.Current.CancellationToken);

        Then("I expect the status page to open");
        status.StatusCode.Should().Be(HttpStatusCode.OK);
        (await status.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken)).Should().Contain("<h1>Server status</h1>");
    }

    [Fact(DisplayName = "Dashboard should refuse a wrong password and show the sign-in page again, saying so")]
    public async Task Test5()
    {
        When("I sign in with the wrong password");
        var signIn = await SignInAsync("wrong", "/");

        Then("I expect the sign-in page again, saying so");
        signIn.Headers.Location!.OriginalString.Should().Be("/sign-in?failed=true");
    }

    [Fact(DisplayName = "Dashboard should keep the pages closed when signed in with a wrong password")]
    public async Task Test6()
    {
        Given("a sign-in with the wrong password");
        await SignInAsync("wrong", "/");

        When("I open the status page");
        var status = await _client.GetAsync("/", Xunit.TestContext.Current.CancellationToken);

        Then("I expect the status page still closed");
        status.StatusCode.Should().Be(HttpStatusCode.Redirect);
    }

    [Theory(DisplayName = "Dashboard should send a signed-in operator home instead of to an address that isn't the dashboard's, such as ")]
    [InlineData("another site", "https://example.com/")]
    [InlineData("a protocol-relative address", "//example.com/")]
    public async Task Test7(string _, string returnUrl)
    {
        When("I sign in with that address to come back to");
        var signIn = await SignInAsync(Password, returnUrl);

        Then("I expect to be sent to the status page");
        signIn.Headers.Location!.OriginalString.Should().Be("/");
    }

    [Fact(DisplayName = "Dashboard should refuse more than 10 sign-in tries from one address in 15 minutes")]
    public async Task Test8()
    {
        Given("10 wrong tries");
        for (var attempt = 0; attempt < 10; attempt++)
        {
            await SignInAsync("wrong", "/");
        }

        When("I try the right password");
        var signIn = await SignInAsync(Password, "/");

        Then("I expect it refused as too many tries");
        signIn.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact(DisplayName = "Dashboard should close the pages again after signing out")]
    public async Task Test9()
    {
        Given("an operator who signed in and then signed out");
        await SignInAsync(Password, "/");
        var page = await _client.GetStringAsync("/", Xunit.TestContext.Current.CancellationToken);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = TokenOf(page) });
        await _client.PostAsync("/sign-out", form, Xunit.TestContext.Current.CancellationToken);

        When("I open the status page");
        var status = await _client.GetAsync("/", Xunit.TestContext.Current.CancellationToken);

        Then("I expect the status page closed");
        status.StatusCode.Should().Be(HttpStatusCode.Redirect);
    }

    [Fact(DisplayName = "Dashboard should require sign-in before downloading a player export")]
    public async Task Test10()
    {
        When("I request a player export without signing in");
        var response = await _client.GetAsync("/accounts/1000002/export", Xunit.TestContext.Current.CancellationToken);

        Then("I expect the private download to redirect to sign-in");
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.PathAndQuery.Should().Be("/sign-in?ReturnUrl=%2Faccounts%2F1000002%2Fexport");
    }

    private async Task<HttpResponseMessage> SignInAsync(string password, string returnUrl)
    {
        var page = await _client.GetStringAsync("/sign-in", Xunit.TestContext.Current.CancellationToken);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = TokenOf(page),
            ["password"] = password,
            ["returnUrl"] = returnUrl,
        });

        return await _client.PostAsync("/sign-in", form, Xunit.TestContext.Current.CancellationToken);
    }

    private static string TokenOf(string html) => AntiforgeryField().Match(html).Groups[1].Value;

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryField();
}
