using System.Net;
using System.Net.Http.Json;
using Gareth.Domain.Providers;
using Gareth.Domain.SharedKernel;
using Gareth.Infrastructure.Providers.Database;
using Gareth.Infrastructure.Providers.Database.DataModels;
using Gareth.Shared;

namespace Gareth.Api.Tests.Behavioral.Admin;

public sealed class AdminSetAccountTraderPointsSpecification : IDisposable
{
    private const long ReleaseCelebrationPointsId = 6007002001;
    private const long OtherHarvestPointsId = 6007002002;

    private readonly BehavioralTestContext<Program> _context = new(WebApplicationFactoryFixture.CommandLineArguments());
    private readonly Mock<IGameDatabaseProvider> _databaseMock;
    private readonly HttpClient _client;
    private PlayerDataModel _player = new()
    {
        Number = 1,
        RegisteredAt = Defaults.RegisteredAtUnixSeconds,
        Points = [new BalanceDataModel { MasterId = 401010001, Quantity = 500 }],
        Gems = 80,
        Items = [new BalanceDataModel { MasterId = ReleaseCelebrationPointsId, Quantity = 200 }],
    };

    public AdminSetAccountTraderPointsSpecification()
    {
        _databaseMock = _context.Mock<IGameDatabaseProvider>();
        _databaseMock.Setup(database => database.GetPlayerByNumberAsync(1)).ReturnsAsync(() => _player);
        _databaseMock.Setup(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()))
            .Returns((PlayerDataModel saved) =>
            {
                _player = saved;
                return Task.FromResult(PlayerSave.Saved);
            });

        var masterData = _context.Mock<IMasterDataProvider>();
        masterData.Setup(provider => provider.LotteryPointItems).Returns(
        [
            new LotteryPointItemMasterInfo(ReleaseCelebrationPointsId, 6001002001, 10000)
            {
                ReleaseLabel = "release.lottery_202204_release_start",
                Release = ReleaseWindow.Always,
            },
            new LotteryPointItemMasterInfo(OtherHarvestPointsId, 6001002002, 10000)
            {
                ReleaseLabel = "release.lottery_202205_treasure_rush_start",
                Release = ReleaseWindow.Never,
            },
        ]);

        _client = _context.CreateClient();
    }

    public void Dispose() => _context.Dispose();

    [Fact(DisplayName = "Admin set account trader points should list each harvest's points, including an unopened zero balance")]
    public async Task Test1()
    {
        When("I open an account with trader points in one harvest");
        var response = await GetAsync();

        Then("I expect each harvest's separate balance and availability");
        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var account = await response.Content.ReadFromJsonAsync<AccountBalanceSummary>(TestContext.Current.CancellationToken);
        account.Should().NotBeNull();
        account!.TraderPoints.Should().BeEquivalentTo(
        [
            new TraderPointSummary(ReleaseCelebrationPointsId, "Release Celebration Harvest", 200, 10000, true),
            new TraderPointSummary(OtherHarvestPointsId, "Treasure Rush Harvest (May 2022)", 0, 10000, false),
        ], options => options.WithStrictOrdering());
    }

    [Fact(DisplayName = "Admin set account trader points should change one harvest without changing another balance")]
    public async Task Test2()
    {
        Given("the account has points from two harvests");
        _player = _player with
        {
            Items = [.. _player.Items, new BalanceDataModel { MasterId = OtherHarvestPointsId, Quantity = 25 }],
        };

        When("I set Release Celebration trader points to 2600");
        var response = await SetAsync(ReleaseCelebrationPointsId, new AccountBalanceChange(200, 2600));

        Then("I expect only Release Celebration points to change");
        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        _player.Items.Should().ContainEquivalentOf(new BalanceDataModel { MasterId = ReleaseCelebrationPointsId, Quantity = 2600 });
        _player.Items.Should().ContainEquivalentOf(new BalanceDataModel { MasterId = OtherHarvestPointsId, Quantity = 25 });
        _player.Points.Single().Quantity.Should().Be(500);
        _player.Gems.Should().Be(80);
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Once());
    }

    [Fact(DisplayName = "Admin set account trader points should assign points to a harvest with no balance yet")]
    public async Task Test3()
    {
        When("I set an unopened harvest from zero to 40 points");
        var response = await SetAsync(OtherHarvestPointsId, new AccountBalanceChange(0, 40));

        Then("I expect the new balance and the other harvest unchanged");
        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        _player.Items.Should().ContainEquivalentOf(new BalanceDataModel { MasterId = OtherHarvestPointsId, Quantity = 40 });
        _player.Items.Should().ContainEquivalentOf(new BalanceDataModel { MasterId = ReleaseCelebrationPointsId, Quantity = 200 });
    }

    [Fact(DisplayName = "Admin set account trader points should reject an update made from a stale balance")]
    public async Task Test4()
    {
        When("I submit a balance based on an outdated amount");
        var response = await SetAsync(ReleaseCelebrationPointsId, new AccountBalanceChange(199, 2600));

        Then("I expect a conflict without saving");
        response.ShouldHaveStatusCode(HttpStatusCode.Conflict);
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Never());
    }

    [Theory(DisplayName = "Admin set account trader points should reject an amount when ")]
    [InlineData("it is negative", -1)]
    [InlineData("it exceeds the harvest limit", 10001)]
    public async Task Test5(string _, int amount)
    {
        When("I submit an invalid trader-point amount");
        var response = await SetAsync(ReleaseCelebrationPointsId, new AccountBalanceChange(200, amount));

        Then("I expect a bad request without saving");
        await response.ShouldBeTheFollowingServiceExceptionBadRequestAsync(
            "TraderPointBalanceInvalid", "Trader points must be a whole number within this harvest's limit.");
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Never());
    }

    [Fact(DisplayName = "Admin set account trader points should reject an item outside the harvest catalog")]
    public async Task Test6()
    {
        When("I submit an item outside the trader-point catalog");
        var response = await SetAsync(9999, new AccountBalanceChange(0, 40));

        Then("I expect not found without saving");
        response.ShouldHaveStatusCode(HttpStatusCode.NotFound);
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Never());
    }

    [Fact(DisplayName = "Admin set account trader points should require the admin key")]
    public async Task Test7()
    {
        When("I submit an edit without the admin key");
        var response = await SetAsync(ReleaseCelebrationPointsId, new AccountBalanceChange(200, 2600), key: null);

        Then("I expect an unauthorized response without reading the player");
        response.ShouldHaveStatusCode(HttpStatusCode.Unauthorized);
        _databaseMock.Verify(database => database.GetPlayerByNumberAsync(It.IsAny<long>()), Times.Never());
    }

    private async Task<HttpResponseMessage> GetAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/admin/accounts/1000001");
        request.Headers.Add(AdminHeaders.ApiKey, Defaults.AdminKey);
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> SetAsync(long pointItemId, AccountBalanceChange change, string? key = Defaults.AdminKey)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/admin/accounts/1000001/trader-points/{pointItemId}")
        {
            Content = JsonContent.Create(change),
        };
        if (key is not null)
        {
            request.Headers.Add(AdminHeaders.ApiKey, key);
        }

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
