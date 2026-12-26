using System.Net;
using Gareth.Infrastructure.Providers.Database;
using Gareth.Infrastructure.Providers.Database.DataModels;
using Gareth.Shared;
using Microsoft.AspNetCore.Http;

namespace Gareth.Api.Tests.Behavioral.Admin;

public sealed class AdminAccountSpecification : IDisposable
{
    private readonly BehavioralTestContext<Program> _context = new(WebApplicationFactoryFixture.CommandLineArguments());
    private readonly Mock<IGameDatabaseProvider> _databaseMock;
    private readonly HttpClient _client;
    private PlayerDataModel? _player = new()
    {
        Number = 1,
        Name = "Quilta",
        RegisteredAt = Defaults.RegisteredAtUnixSeconds,
        Points = [new BalanceDataModel { MasterId = 401010001, Quantity = 200 }],
        Gems = 50,
    };

    public AdminAccountSpecification()
    {
        _databaseMock = _context.Mock<IGameDatabaseProvider>();
        _databaseMock.Setup(database => database.GetPlayerByNumberAsync(1)).ReturnsAsync(() => _player);
        _client = _context.CreateClient();
    }

    public void Dispose() => _context.Dispose();

    [Fact(DisplayName = "Admin account should show the selected player's Gil and free Spirit Crystals")]
    public async Task Test1()
    {
        When("I open the account");
        var response = await GetAsync(1000001);

        Then("I expect the current balances");
        await response.ShouldBeOkWithResponseAsync(new AccountBalanceSummary(1000001, "Quilta", 200, 50));
    }

    [Theory(DisplayName = "Admin account should return not found for a player that ")]
    [InlineData("has not enrolled", 1000001L)]
    [InlineData("has an invalid user id", 1L)]
    public async Task Test2(string _, long userId)
    {
        Given("the player does not exist");
        _player = null;

        When("I open the account");
        var response = await GetAsync(userId);

        Then("I expect no account balances");
        response.ShouldHaveStatusCode(HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Admin account should require the admin key before reading a player")]
    public async Task Test3()
    {
        When("I open the account without an admin key");
        var response = await GetAsync(1000001, key: null);

        Then("I expect unauthorized and no player lookup");
        response.ShouldHaveStatusCode(HttpStatusCode.Unauthorized);
        _databaseMock.Verify(database => database.GetPlayerByNumberAsync(It.IsAny<long>()), Times.Never());
    }

    [Fact(DisplayName = "Admin account should hide balances on the game port")]
    public async Task Test4()
    {
        Given("a server with a separate admin port");
        var arguments = WebApplicationFactoryFixture.CommandLineArguments();
        arguments["Admin:Port"] = 8901;
        using var server = new BehavioralTestContext<Program>(arguments);
        var databaseMock = server.Mock<IGameDatabaseProvider>();

        When("I request account balances on the game port");
        var response = await server.Server.SendAsync(context =>
        {
            context.Request.Method = HttpMethods.Get;
            context.Request.Path = "/admin/accounts/1000001";
            context.Request.Headers[AdminHeaders.ApiKey] = Defaults.AdminKey;
            context.Connection.LocalPort = 8900;
        }, TestContext.Current.CancellationToken);

        Then("I expect not found without a player lookup");
        response.Response.StatusCode.Should().Be((int)HttpStatusCode.NotFound);
        databaseMock.Verify(database => database.GetPlayerByNumberAsync(It.IsAny<long>()), Times.Never());
    }

    private async Task<HttpResponseMessage> GetAsync(long userId, string? key = Defaults.AdminKey)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/admin/accounts/{userId}");
        if (key is not null)
        {
            request.Headers.Add(AdminHeaders.ApiKey, key);
        }

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
