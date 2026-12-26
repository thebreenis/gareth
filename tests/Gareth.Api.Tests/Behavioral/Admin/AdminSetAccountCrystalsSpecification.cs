using System.Net;
using System.Net.Http.Json;
using Gareth.Infrastructure.Providers.Database;
using Gareth.Infrastructure.Providers.Database.DataModels;
using Gareth.Shared;

namespace Gareth.Api.Tests.Behavioral.Admin;

public sealed class AdminSetAccountCrystalsSpecification : IDisposable
{
    private readonly BehavioralTestContext<Program> _context = new(WebApplicationFactoryFixture.CommandLineArguments());
    private readonly Mock<IGameDatabaseProvider> _databaseMock;
    private readonly HttpClient _client;
    private PlayerDataModel? _player = new()
    {
        Number = 1,
        RegisteredAt = Defaults.RegisteredAtUnixSeconds,
        Points = [new BalanceDataModel { MasterId = 401010001, Quantity = 200 }],
        Gems = 50,
    };

    public AdminSetAccountCrystalsSpecification()
    {
        _databaseMock = _context.Mock<IGameDatabaseProvider>();
        _databaseMock.Setup(database => database.GetPlayerByNumberAsync(1)).ReturnsAsync(() => _player);
        _databaseMock.Setup(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()))
            .Returns((PlayerDataModel saved) =>
            {
                _player = saved;
                return Task.FromResult(PlayerSave.Saved);
            });
        _client = _context.CreateClient();
    }

    public void Dispose() => _context.Dispose();

    [Fact(DisplayName = "Admin set account crystals should save free crystals without changing Gil or spend history")]
    public async Task Test1()
    {
        When("I set the crystal balance to 75");
        var response = await SetAsync(new AccountBalanceChange(50, 75));

        Then("I expect crystals saved and Gil unchanged");
        await response.ShouldBeOkWithResponseAsync(new AccountBalanceSummary(1000001, null, 200, 75));
        _player!.GemSpends.Should().BeEmpty();
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Once());
    }

    [Fact(DisplayName = "Admin set account crystals should reject a stale displayed balance")]
    public async Task Test2()
    {
        Given("the player spent crystals after the dashboard loaded");
        _player = _player! with { Gems = 30 };

        When("I submit an old expected balance");
        var response = await SetAsync(new AccountBalanceChange(50, 75));

        Then("I expect a conflict and no save");
        response.ShouldHaveStatusCode(HttpStatusCode.Conflict);
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Never());
    }

    [Fact(DisplayName = "Admin set account crystals should reject negative crystals")]
    public async Task Test3()
    {
        When("I submit a negative balance");
        var response = await SetAsync(new AccountBalanceChange(50, -1));

        Then("I expect a bad request and no save");
        await response.ShouldBeTheFollowingServiceExceptionBadRequestAsync(
            "AccountBalanceInvalid", "An account balance must be a whole number from zero to 999,999,999.");
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Never());
    }

    private async Task<HttpResponseMessage> SetAsync(AccountBalanceChange change)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, "/admin/accounts/1000001/crystals") { Content = JsonContent.Create(change) };
        request.Headers.Add(AdminHeaders.ApiKey, Defaults.AdminKey);
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
