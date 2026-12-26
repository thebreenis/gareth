using System.Net;
using System.Net.Http.Json;
using Gareth.Infrastructure.Providers.Database;
using Gareth.Infrastructure.Providers.Database.DataModels;
using Gareth.Shared;

namespace Gareth.Api.Tests.Behavioral.Admin;

public sealed class AdminSetAccountGilSpecification : IDisposable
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

    public AdminSetAccountGilSpecification()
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

    [Fact(DisplayName = "Admin set account gil should save an absolute amount without changing gems or other points")]
    public async Task Test1()
    {
        Given("an account with Gil, gems and another point type");
        _player = _player! with { Points = [.. _player.Points, new BalanceDataModel { MasterId = 401020001, Quantity = 7 }] };

        When("I set the Gil balance to 350");
        var response = await SetAsync(1000001, new AccountBalanceChange(200, 350));

        Then("I expect the saved balances and the other point unchanged");
        await response.ShouldBeOkWithResponseAsync(new AccountBalanceSummary(1000001, null, 350, 50));
        _player!.Points.Should().ContainEquivalentOf(new BalanceDataModel { MasterId = 401020001, Quantity = 7 });
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Once());
    }

    [Fact(DisplayName = "Admin set account gil should reject a stale displayed balance without saving")]
    public async Task Test2()
    {
        Given("the player gained Gil after the dashboard loaded");
        _player = _player! with { Points = [new BalanceDataModel { MasterId = 401010001, Quantity = 210 }] };

        When("I try to set Gil based on the old value");
        var response = await SetAsync(1000001, new AccountBalanceChange(200, 350));

        Then("I expect a conflict and no save");
        response.ShouldHaveStatusCode(HttpStatusCode.Conflict);
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Never());
    }

    [Theory(DisplayName = "Admin set account gil should reject a balance that is ")]
    [InlineData("negative", -1)]
    [InlineData("above the limit", 1_000_000_000)]
    public async Task Test3(string _, int amount)
    {
        When("I submit an out-of-range balance");
        var response = await SetAsync(1000001, new AccountBalanceChange(200, amount));

        Then("I expect a bad request and no save");
        await response.ShouldBeTheFollowingServiceExceptionBadRequestAsync(
            "AccountBalanceInvalid", "An account balance must be a whole number from zero to 999,999,999.");
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Never());
    }

    [Fact(DisplayName = "Admin set account gil should accept an unchanged balance without writing the player")]
    public async Task Test4()
    {
        When("I save the current value");
        var response = await SetAsync(1000001, new AccountBalanceChange(200, 200));

        Then("I expect the balances and no database write");
        await response.ShouldBeOkWithResponseAsync(new AccountBalanceSummary(1000001, null, 200, 50));
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Never());
    }

    [Fact(DisplayName = "Admin set account gil should return not found when the player has not enrolled")]
    public async Task Test5()
    {
        Given("there is no player record");
        _player = null;

        When("I submit a balance");
        var response = await SetAsync(1000001, new AccountBalanceChange(0, 20));

        Then("I expect not found and no write");
        response.ShouldHaveStatusCode(HttpStatusCode.NotFound);
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Never());
    }

    [Fact(DisplayName = "Admin set account gil should require the admin key before changing a player")]
    public async Task Test6()
    {
        When("I save Gil without an admin key");
        var response = await SetAsync(1000001, new AccountBalanceChange(200, 350), key: null);

        Then("I expect unauthorized and no player read or save");
        response.ShouldHaveStatusCode(HttpStatusCode.Unauthorized);
        _databaseMock.Verify(database => database.GetPlayerByNumberAsync(It.IsAny<long>()), Times.Never());
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Never());
    }

    [Fact(DisplayName = "Admin set account gil should reject a stale value after a concurrent player save")]
    public async Task Test7()
    {
        Given("another request gains Gil while the first save is in progress");
        _databaseMock.Setup(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()))
            .Returns((PlayerDataModel _) =>
            {
                _player = _player! with { Version = 1, Points = [new BalanceDataModel { MasterId = 401010001, Quantity = 210 }] };
                return Task.FromResult(PlayerSave.Conflict);
            });

        When("I save Gil based on the old value");
        var response = await SetAsync(1000001, new AccountBalanceChange(200, 350));

        Then("I expect a conflict and no second save attempt");
        response.ShouldHaveStatusCode(HttpStatusCode.Conflict);
        _player!.Points.Single().Quantity.Should().Be(210);
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Once());
    }

    [Fact(DisplayName = "Admin set account gil should reject an invalid expected balance")]
    public async Task Test8()
    {
        When("I submit a negative expected balance");
        var response = await SetAsync(1000001, new AccountBalanceChange(-1, 350));

        Then("I expect a named bad request and no player save");
        await response.ShouldBeTheFollowingServiceExceptionBadRequestAsync(
            "AccountBalanceInvalid", "An account balance must be a whole number from zero to 999,999,999.");
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Never());
    }

    private async Task<HttpResponseMessage> SetAsync(long userId, AccountBalanceChange change, string? key = Defaults.AdminKey)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/admin/accounts/{userId}/gil") { Content = JsonContent.Create(change) };
        if (key is not null)
        {
            request.Headers.Add(AdminHeaders.ApiKey, key);
        }

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
