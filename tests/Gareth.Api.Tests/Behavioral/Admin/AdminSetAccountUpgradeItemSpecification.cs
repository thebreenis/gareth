using System.Net;
using System.Net.Http.Json;
using Gareth.Domain.Providers;
using Gareth.Domain.SharedKernel;
using Gareth.Infrastructure.Providers.Database;
using Gareth.Infrastructure.Providers.Database.DataModels;
using Gareth.Shared;

namespace Gareth.Api.Tests.Behavioral.Admin;

public sealed class AdminSetAccountUpgradeItemSpecification : IDisposable
{
    private const long SmallTomeId = 1020001;
    private const long HpSerumId = 1120001;
    private const long AwakeningOrbId = 1070001;

    private readonly BehavioralTestContext<Program> _context = new(WebApplicationFactoryFixture.CommandLineArguments());
    private readonly Mock<IGameDatabaseProvider> _databaseMock;
    private readonly HttpClient _client;
    private PlayerDataModel _player = new()
    {
        Number = 1,
        RegisteredAt = Defaults.RegisteredAtUnixSeconds,
        Points = [new BalanceDataModel { MasterId = 401010001, Quantity = 250 }],
        Gems = 50,
        Items = [new BalanceDataModel { MasterId = SmallTomeId, Quantity = 40 }],
    };

    public AdminSetAccountUpgradeItemSpecification()
    {
        _databaseMock = _context.Mock<IGameDatabaseProvider>();
        _databaseMock.Setup(database => database.GetPlayerByNumberAsync(1)).ReturnsAsync(() => _player);
        _databaseMock.Setup(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()))
            .Returns((PlayerDataModel saved) =>
            {
                _player = saved;
                return Task.FromResult(PlayerSave.Saved);
            });

        _context.Mock<IMasterDataProvider>().Setup(provider => provider.UpgradeItems).Returns(
        [
            new UpgradeItemMasterInfo(SmallTomeId, "Small Experience Tome", "Experience Tomes", 99999, ReleaseWindow.Always),
            new UpgradeItemMasterInfo(HpSerumId, "HP Serum", "Serums", 99999, ReleaseWindow.Never),
            new UpgradeItemMasterInfo(AwakeningOrbId, "Awakening Orb", "Awakening Orbs", 99999, ReleaseWindow.Always),
        ]);

        _client = _context.CreateClient();
    }

    public void Dispose() => _context.Dispose();

    [Fact(DisplayName = "Admin set account upgrade item should list curated items, including zero and unreleased balances")]
    public async Task Test1()
    {
        When("I open the player's account");
        var response = await GetAsync();

        Then("I expect each upgrade item with its category, stack limit, and release status");
        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var account = await response.Content.ReadFromJsonAsync<AccountBalanceSummary>(TestContext.Current.CancellationToken);
        account.Should().NotBeNull();
        account!.UpgradeItems.Should().BeEquivalentTo(
        [
            new UpgradeItemSummary(SmallTomeId, "Small Experience Tome", "Experience Tomes", 40, 99999, true),
            new UpgradeItemSummary(HpSerumId, "HP Serum", "Serums", 0, 99999, false),
            new UpgradeItemSummary(AwakeningOrbId, "Awakening Orb", "Awakening Orbs", 0, 99999, true),
        ], options => options.WithStrictOrdering());
    }

    [Fact(DisplayName = "Admin set account upgrade item should change one item without changing other balances")]
    public async Task Test2()
    {
        Given("the player owns another upgrade item");
        _player = _player with { Items = [.. _player.Items, new BalanceDataModel { MasterId = AwakeningOrbId, Quantity = 2 }] };

        When("I set Small Experience Tomes to 9999");
        var response = await SetAsync(SmallTomeId, new AccountBalanceChange(40, 9999));

        Then("I expect only the selected item's quantity to change");
        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        _player.Items.Should().ContainEquivalentOf(new BalanceDataModel { MasterId = SmallTomeId, Quantity = 9999 });
        _player.Items.Should().ContainEquivalentOf(new BalanceDataModel { MasterId = AwakeningOrbId, Quantity = 2 });
        _player.Points.Single().Quantity.Should().Be(250);
        _player.Gems.Should().Be(50);
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Once());
    }

    [Fact(DisplayName = "Admin set account upgrade item should assign an item with a zero starting balance")]
    public async Task Test3()
    {
        When("I set an unowned serum to 9999");
        var response = await SetAsync(HpSerumId, new AccountBalanceChange(0, 9999));

        Then("I expect the serum item to be added without changing the tome");
        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        _player.Items.Should().ContainEquivalentOf(new BalanceDataModel { MasterId = HpSerumId, Quantity = 9999 });
        _player.Items.Should().ContainEquivalentOf(new BalanceDataModel { MasterId = SmallTomeId, Quantity = 40 });
    }

    [Fact(DisplayName = "Admin set account upgrade item should reject a stale balance")]
    public async Task Test4()
    {
        When("I submit a quantity based on an old displayed balance");
        var response = await SetAsync(SmallTomeId, new AccountBalanceChange(39, 9999));

        Then("I expect a conflict without saving");
        response.ShouldHaveStatusCode(HttpStatusCode.Conflict);
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Never());
    }

    [Theory(DisplayName = "Admin set account upgrade item should reject a quantity when ")]
    [InlineData("it is negative", -1)]
    [InlineData("it exceeds the stack limit", 100000)]
    public async Task Test5(string _, int amount)
    {
        When("I submit an invalid quantity");
        var response = await SetAsync(SmallTomeId, new AccountBalanceChange(40, amount));

        Then("I expect a bad request without saving");
        await response.ShouldBeTheFollowingServiceExceptionBadRequestAsync(
            "UpgradeItemBalanceInvalid", "The upgrade item balance must be a whole number within this item's stack limit.");
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Never());
    }

    [Fact(DisplayName = "Admin set account upgrade item should reject an item outside the curated catalog")]
    public async Task Test6()
    {
        When("I submit an unrelated inventory item");
        var response = await SetAsync(123456789, new AccountBalanceChange(0, 9999));

        Then("I expect not found without saving");
        response.ShouldHaveStatusCode(HttpStatusCode.NotFound);
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Never());
    }

    [Fact(DisplayName = "Admin set account upgrade item should require the admin key")]
    public async Task Test7()
    {
        When("I submit an edit without an admin key");
        var response = await SetAsync(SmallTomeId, new AccountBalanceChange(40, 9999), key: null);

        Then("I expect unauthorized without reading the player");
        response.ShouldHaveStatusCode(HttpStatusCode.Unauthorized);
        _databaseMock.Verify(database => database.GetPlayerByNumberAsync(It.IsAny<long>()), Times.Never());
    }

    [Fact(DisplayName = "Admin set account upgrade item should reject a concurrent player change")]
    public async Task Test8()
    {
        Given("another request changes the tome balance during the save");
        _databaseMock.Setup(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()))
            .Returns((PlayerDataModel _) =>
            {
                _player = _player with { Version = 1, Items = [new BalanceDataModel { MasterId = SmallTomeId, Quantity = 41 }] };
                return Task.FromResult(PlayerSave.Conflict);
            });

        When("I set the old tome balance to 9999");
        var response = await SetAsync(SmallTomeId, new AccountBalanceChange(40, 9999));

        Then("I expect a conflict and the concurrent balance retained");
        response.ShouldHaveStatusCode(HttpStatusCode.Conflict);
        _player.Items.Single().Quantity.Should().Be(41);
        _databaseMock.Verify(database => database.UpdatePlayerAsync(It.IsAny<PlayerDataModel>()), Times.Once());
    }

    private async Task<HttpResponseMessage> GetAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/admin/accounts/1000001");
        request.Headers.Add(AdminHeaders.ApiKey, Defaults.AdminKey);
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> SetAsync(long itemId, AccountBalanceChange change, string? key = Defaults.AdminKey)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/admin/accounts/1000001/upgrade-items/{itemId}")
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
