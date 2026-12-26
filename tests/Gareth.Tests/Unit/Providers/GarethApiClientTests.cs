using System.Net;
using System.Text;
using System.Text.Json;
using Gareth.Services;
using Gareth.Shared;
using Gareth.Testing;

namespace Gareth.Tests.Unit.Providers;

public sealed class GarethApiClientTests : IDisposable
{
    private readonly GarethApiClient _apiClient;

    private readonly StubHttpMessageHandler _apiStub;

    private HttpStatusCode _statusCode = HttpStatusCode.OK;
    private string _responseContent = """
        {
          "version": "1.0.0",
          "accountCount": 3,
          "signingKeyFingerprint": "9f86d081884c7d65",
          "serverHash": "gareth",
          "catalogHash": null,
          "maintenanceEnabled": false
        }
        """;

    public GarethApiClientTests()
    {
        _apiStub = new StubHttpMessageHandler(() => new HttpResponseMessage(_statusCode)
        {
            Content = new StringContent(_responseContent, Encoding.UTF8, "application/json"),
        });

        _apiClient = new GarethApiClient(new HttpClient(_apiStub)
        {
            BaseAddress = new Uri("https://api.example/"),
        });
    }

    public void Dispose() => _apiStub.Dispose();

    [Fact(DisplayName = "Gareth api client should request the status from the admin status endpoint")]
    public async Task Test1()
    {
        When("I get the status");
        await _apiClient.GetStatusAsync(Xunit.TestContext.Current.CancellationToken);

        Then("I expect one request to the admin status endpoint");
        var request = _apiStub.Requests.Should().ContainSingle().Subject;
        request.Method.Should().Be(HttpMethod.Get);
        request.RequestUri.Should().Be(new Uri("https://api.example/admin/status"));
    }

    [Fact(DisplayName = "Gareth api client should return the status the api responds with")]
    public async Task Test2()
    {
        When("I get the status");
        var status = await _apiClient.GetStatusAsync(Xunit.TestContext.Current.CancellationToken);

        Then("I expect the following status");
        status.Should().Be(new ServerStatus("1.0.0", 3, "9f86d081884c7d65", "gareth", null, false));
    }

    [Fact(DisplayName = "Gareth api client should ask for the given number of requests")]
    public async Task Test3()
    {
        Given("the api responds with no requests");
        _responseContent = "[]";

        When("I list 20 requests");
        await _apiClient.ListRequestsAsync(20, Xunit.TestContext.Current.CancellationToken);

        Then("I expect one request to the admin requests endpoint with the count");
        _apiStub.Requests.Should().ContainSingle().Which.RequestUri.Should().Be(new Uri("https://api.example/admin/requests?count=20"));
    }

    [Fact(DisplayName = "Gareth api client should return no accounts when the api responds with null")]
    public async Task Test4()
    {
        Given("the api responds with null");
        _responseContent = "null";

        When("I list the accounts");
        var accounts = await _apiClient.ListAccountsAsync(Xunit.TestContext.Current.CancellationToken);

        Then("I expect no accounts");
        accounts.Should().BeEmpty();
    }

    [Fact(DisplayName = "Gareth api client should throw when the api rejects the admin key")]
    public async Task Test5()
    {
        Given("the api rejects the admin key");
        _statusCode = HttpStatusCode.Unauthorized;

        When("I get the status");
        var getStatus = () => _apiClient.GetStatusAsync(Xunit.TestContext.Current.CancellationToken);

        Then("I expect an http request error");
        await getStatus.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact(DisplayName = "Gareth api client should get the game date from the admin calendar endpoint")]
    public async Task Test6()
    {
        Given("the api responds with a game date");
        _responseContent = CalendarJson;

        When("I get the game date");
        var calendar = await _apiClient.GetCalendarAsync(Xunit.TestContext.Current.CancellationToken);

        Then("I expect a get from the admin calendar endpoint, and the date it gave");
        _apiStub.Requests.Should().ContainSingle().Which.RequestUri.Should().Be(new Uri("https://api.example/admin/calendar"));
        calendar.Should().BeEquivalentTo(new GameCalendarStatus(236, new DateOnly(2022, 5, 24), []));
    }

    [Fact(DisplayName = "Gareth api client should put the chosen game date to the admin calendar endpoint")]
    public async Task Test7()
    {
        Given("the api takes the date");
        _responseContent = CalendarJson;

        When("I change the game date");
        await _apiClient.ChangeGameDateAsync("2022-05-25", Xunit.TestContext.Current.CancellationToken);

        Then("I expect a put of the date");
        var request = _apiStub.Requests.Should().ContainSingle().Subject;
        request.Method.Should().Be(HttpMethod.Put);
        request.RequestUri.Should().Be(new Uri("https://api.example/admin/calendar"));
        (await request.Content!.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken)).Should().Be("""{"gameDate":"2022-05-25"}""");
    }

    [Fact(DisplayName = "Gareth api client should put the event to open to the admin calendar event endpoint")]
    public async Task Test8()
    {
        Given("the api opens the event");
        _responseContent = CalendarJson;

        When("I open an event");
        await _apiClient.OpenEventAsync(40000001, Xunit.TestContext.Current.CancellationToken);

        Then("I expect a put of the episode");
        var request = _apiStub.Requests.Should().ContainSingle().Subject;
        request.RequestUri.Should().Be(new Uri("https://api.example/admin/calendar/event"));
        (await request.Content!.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken)).Should().Be("""{"masterQuestEpisodeId":40000001}""");
    }

    [Theory(DisplayName = "Gareth api client should give the server's reason when it refuses a change, when the problem has ")]
    [InlineData("a detail", """{"title":"Bad date","detail":"1900-01-01 is not a date the game can show."}""", "1900-01-01 is not a date the game can show.")]
    [InlineData("only a title", """{"title":"Bad date"}""", "Bad date")]
    [InlineData("no title", """{"status":400}""", "The server refused the change.")]
    [InlineData("a body that is not json", "nope", "The server refused the change.")]
    public async Task Test9(string _, string problem, string expectedMessage)
    {
        Given("the api refuses the change");
        _statusCode = HttpStatusCode.BadRequest;
        _responseContent = problem;

        When("I change the game date");
        var change = () => _apiClient.ChangeGameDateAsync("1900-01-01", Xunit.TestContext.Current.CancellationToken);

        Then("I expect the reason in the error");
        (await change.Should().ThrowAsync<HttpRequestException>())
            .Which.Should().Match<HttpRequestException>(exception => exception.Message == expectedMessage && exception.StatusCode == HttpStatusCode.BadRequest);
    }

    [Fact(DisplayName = "Gareth api client should throw when the api fails to change the game date")]
    public async Task Test10()
    {
        Given("the api fails");
        _statusCode = HttpStatusCode.InternalServerError;

        When("I open an event");
        var open = () => _apiClient.OpenEventAsync(40000001, Xunit.TestContext.Current.CancellationToken);

        Then("I expect an http request error");
        await open.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact(DisplayName = "Gareth api client should throw when the api answers a change with no game date")]
    public async Task Test11()
    {
        Given("the api answers with null");
        _responseContent = "null";

        When("I change the game date");
        var change = () => _apiClient.ChangeGameDateAsync(GameDateChange.Today, Xunit.TestContext.Current.CancellationToken);

        Then("I expect an http request error");
        await change.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact(DisplayName = "Gareth api client should throw when the api gives no game date")]
    public async Task Test12()
    {
        Given("the api answers with null");
        _responseContent = "null";

        When("I get the game date");
        var get = () => _apiClient.GetCalendarAsync(Xunit.TestContext.Current.CancellationToken);

        Then("I expect an http request error");
        await get.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact(DisplayName = "Gareth api client should get an account's balances from the admin endpoint")]
    public async Task Test13()
    {
        Given("the api responds with account balances");
        _responseContent = AccountJson;

        When("I get the account");
        var account = await _apiClient.GetAccountAsync(1000001, Xunit.TestContext.Current.CancellationToken);

        Then("I expect the account endpoint and returned balances");
        var request = _apiStub.Requests.Should().ContainSingle().Subject;
        request.Method.Should().Be(HttpMethod.Get);
        request.RequestUri.Should().Be(new Uri("https://api.example/admin/accounts/1000001"));
        account.Should().Be(new AccountBalanceSummary(1000001, "Quilta", 1200, 80));
    }

    [Fact(DisplayName = "Gareth api client should put a guarded Gil balance change")]
    public async Task Test14()
    {
        Given("the api accepts a Gil balance change");
        _responseContent = AccountJson;

        When("I set Gil");
        await _apiClient.SetGilAsync(1000001, new AccountBalanceChange(1000, 1200), Xunit.TestContext.Current.CancellationToken);

        Then("I expect the guarded change at the Gil endpoint");
        var request = _apiStub.Requests.Should().ContainSingle().Subject;
        request.Method.Should().Be(HttpMethod.Put);
        request.RequestUri.Should().Be(new Uri("https://api.example/admin/accounts/1000001/gil"));
        (await request.Content!.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken))
            .Should().Be("""{"expectedAmount":1000,"amount":1200}""");
    }

    [Fact(DisplayName = "Gareth api client should put a guarded free crystal balance change")]
    public async Task Test15()
    {
        Given("the api accepts a crystal balance change");
        _responseContent = AccountJson;

        When("I set free crystals");
        var account = await _apiClient.SetFreeCrystalsAsync(1000001, new AccountBalanceChange(50, 80), Xunit.TestContext.Current.CancellationToken);

        Then("I expect the guarded change at the crystal endpoint and fresh balances");
        var request = _apiStub.Requests.Should().ContainSingle().Subject;
        request.Method.Should().Be(HttpMethod.Put);
        request.RequestUri.Should().Be(new Uri("https://api.example/admin/accounts/1000001/crystals"));
        (await request.Content!.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken))
            .Should().Be("""{"expectedAmount":50,"amount":80}""");
        account.Should().Be(new AccountBalanceSummary(1000001, "Quilta", 1200, 80));
    }

    [Fact(DisplayName = "Gareth api client should surface a conflict and its reason for a stale balance change")]
    public async Task Test16()
    {
        Given("the api rejects a stale Gil change");
        _statusCode = HttpStatusCode.Conflict;
        _responseContent = """{"title":"Conflict","detail":"The balance changed."}""";

        When("I set Gil");
        var change = () => _apiClient.SetGilAsync(1000001, new AccountBalanceChange(1000, 1200), Xunit.TestContext.Current.CancellationToken);

        Then("I expect a conflict error with the server's reason");
        (await change.Should().ThrowAsync<HttpRequestException>()).Which
            .Should().Match<HttpRequestException>(exception => exception.StatusCode == HttpStatusCode.Conflict && exception.Message == "The balance changed.");
    }

    [Fact(DisplayName = "Gareth api client should throw when an account response is empty")]
    public async Task Test17()
    {
        Given("the api returns no account details");
        _responseContent = "null";

        When("I get the account");
        var get = () => _apiClient.GetAccountAsync(1000001, Xunit.TestContext.Current.CancellationToken);

        Then("I expect an http request error");
        await get.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact(DisplayName = "Gareth api client should update one harvest's trader points with the previous balance as a guard")]
    public async Task Test18()
    {
        Given("the api responds with the updated harvest balance");
        _responseContent = """{"userId":1000001,"name":"Quilta","gil":1200,"freeCrystals":80,"traderPoints":[{"masterLotteryPointItemId":6007002001,"name":"Release Celebration Harvest","quantity":2600,"maxLimit":10000,"isOpen":true}]}""";

        When("I set the Release Celebration trader points");
        var account = await _apiClient.SetTraderPointsAsync(1000001, 6007002001, new AccountBalanceChange(200, 2600), Xunit.TestContext.Current.CancellationToken);

        Then("I expect the request to identify only that harvest and return its balance");
        var request = _apiStub.Requests.Should().ContainSingle().Subject;
        request.Method.Should().Be(HttpMethod.Put);
        request.RequestUri.Should().Be(new Uri("https://api.example/admin/accounts/1000001/trader-points/6007002001"));
        (await request.Content!.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken))
            .Should().Be("""{"expectedAmount":200,"amount":2600}""");
        account.TraderPoints.Should().ContainSingle().Which.Should().Be(new TraderPointSummary(6007002001, "Release Celebration Harvest", 2600, 10000, true));
    }

    [Fact(DisplayName = "Gareth api client should update only the specified upgrade item with the previous amount as a guard")]
    public async Task Test19()
    {
        Given("the api responds with the updated serum balance");
        _responseContent = """{"userId":1000001,"name":"Quilta","gil":1200,"freeCrystals":80,"upgradeItems":[{"masterItemId":1120001,"name":"HP Serum","category":"Serums","quantity":9999,"maxLimit":99999,"isOpen":false}]}""";

        When("I set the HP Serum balance");
        var account = await _apiClient.SetUpgradeItemAsync(1000001, 1120001, new AccountBalanceChange(0, 9999), Xunit.TestContext.Current.CancellationToken);

        Then("I expect a guarded request for that item and the refreshed balance");
        var request = _apiStub.Requests.Should().ContainSingle().Subject;
        request.Method.Should().Be(HttpMethod.Put);
        request.RequestUri.Should().Be(new Uri("https://api.example/admin/accounts/1000001/upgrade-items/1120001"));
        (await request.Content!.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken))
            .Should().Be("""{"expectedAmount":0,"amount":9999}""");
        account.UpgradeItems.Should().ContainSingle().Which.Should().Be(new UpgradeItemSummary(1120001, "HP Serum", "Serums", 9999, 99999, false));
    }

    [Fact(DisplayName = "Gareth api client should fetch a single player's export from the admin account route")]
    public async Task Test20()
    {
        Given("the api responds with an export containing player progress");
        _responseContent = """{"formatVersion":1,"sourceUserId":1000002,"playerName":"Trevor","player":{"name":"Trevor","gems":40}}""";

        When("I export Trevor's account");
        var package = await _apiClient.ExportPlayerAsync(1000002, Xunit.TestContext.Current.CancellationToken);

        Then("I expect only Trevor's export route and player data");
        var request = _apiStub.Requests.Should().ContainSingle().Subject;
        request.Method.Should().Be(HttpMethod.Get);
        request.RequestUri.Should().Be(new Uri("https://api.example/admin/accounts/1000002/export"));
        package.SourceUserId.Should().Be(1000002);
        package.Player.GetProperty("gems").GetInt32().Should().Be(40);
    }

    [Fact(DisplayName = "Gareth api client should post an import with the target player's version guard")]
    public async Task Test21()
    {
        Given("the api will import Trevor's progress onto a registered destination account");
        _responseContent = """{"userId":1000001,"name":"Trevor","version":8}""";
        using var player = JsonDocument.Parse("""{"name":"Trevor","gems":40}""");
        var package = new PlayerTransferPackage(1, 1000002, "Trevor", player.RootElement.Clone());

        When("I import with the displayed target version");
        var result = await _apiClient.ImportPlayerAsync(1000001, new AccountPlayerImportRequest(package, 7), Xunit.TestContext.Current.CancellationToken);

        Then("I expect the package and version at the destination account route");
        var request = _apiStub.Requests.Should().ContainSingle().Subject;
        request.Method.Should().Be(HttpMethod.Post);
        request.RequestUri.Should().Be(new Uri("https://api.example/admin/accounts/1000001/import"));
        using var sent = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken));
        sent.RootElement.GetProperty("expectedTargetVersion").GetInt64().Should().Be(7);
        sent.RootElement.GetProperty("package").GetProperty("sourceUserId").GetInt64().Should().Be(1000002);
        result.Should().Be(new AccountPlayerImportSummary(1000001, "Trevor", 8));
    }

    [Fact(DisplayName = "Gareth api client should reject an empty player export response")]
    public async Task Test22()
    {
        Given("the api returns no export package");
        _responseContent = "null";

        When("I request the player export");
        var get = () => _apiClient.ExportPlayerAsync(1000002, Xunit.TestContext.Current.CancellationToken);

        Then("I expect a missing export error");
        (await get.Should().ThrowAsync<HttpRequestException>()).Which.Message.Should().Contain("no player export");
    }

    [Fact(DisplayName = "Gareth api client should reject an empty player import response")]
    public async Task Test23()
    {
        Given("the api returns no import result");
        _responseContent = "null";
        using var player = JsonDocument.Parse("""{"name":"Trevor"}""");
        var package = new PlayerTransferPackage(1, 1000002, "Trevor", player.RootElement.Clone());

        When("I import the player's progress");
        var import = () => _apiClient.ImportPlayerAsync(1000001, new AccountPlayerImportRequest(package, 7), Xunit.TestContext.Current.CancellationToken);

        Then("I expect a missing result error");
        (await import.Should().ThrowAsync<HttpRequestException>()).Which.Message.Should().Contain("no import result");
    }

    [Theory(DisplayName = "Gareth api client should return the import rejection reason for ")]
    [InlineData("an invalid file", HttpStatusCode.BadRequest)]
    [InlineData("a stale target", HttpStatusCode.Conflict)]
    public async Task Test24(string _, HttpStatusCode rejection)
    {
        Given("the api rejects the import with a specific reason");
        _statusCode = rejection;
        _responseContent = """{"title":"Import rejected","detail":"Check this account first."}""";
        using var player = JsonDocument.Parse("""{"name":"Trevor"}""");
        var package = new PlayerTransferPackage(1, 1000002, "Trevor", player.RootElement.Clone());

        When("I post the transfer package");
        var import = () => _apiClient.ImportPlayerAsync(1000001, new AccountPlayerImportRequest(package, 7), Xunit.TestContext.Current.CancellationToken);

        Then("I expect the status and the server's reason");
        var error = (await import.Should().ThrowAsync<HttpRequestException>()).Which;
        error.StatusCode.Should().Be(rejection);
        error.Message.Should().Be("Check this account first.");
    }

    private const string CalendarJson = """{"weeksBack":236,"gameDate":"2022-05-24","events":[]}""";
    private const string AccountJson = """{"userId":1000001,"name":"Quilta","gil":1200,"freeCrystals":80}""";
}
