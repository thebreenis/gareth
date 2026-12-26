using System.Net;
using System.Net.Http.Json;
using Gareth.Infrastructure.Providers.Database;
using Gareth.Infrastructure.Providers.Database.DataModels;
using Gareth.Shared;

namespace Gareth.Api.Tests.Behavioral.Admin;

public sealed class AdminExportAccountSpecification : IDisposable
{
    private readonly BehavioralTestContext<Program> _context = new(WebApplicationFactoryFixture.CommandLineArguments());
    private readonly Mock<IGameDatabaseProvider> _databaseMock;
    private readonly HttpClient _client;
    private AccountDataModel? _account = new()
    {
        Number = 6,
        Uuid = "do-not-export-device-uuid",
        DevicePublicKey = "do-not-export-device-public-key",
    };

    public AdminExportAccountSpecification()
    {
        _databaseMock = _context.Mock<IGameDatabaseProvider>();
        _databaseMock.Setup(database => database.GetAccountByNumberAsync(6)).ReturnsAsync(() => _account);
        _databaseMock.Setup(database => database.GetPlayerByNumberAsync(6)).ReturnsAsync(new PlayerDataModel
        {
            Number = 6,
            Name = "Trevor",
            Version = 7,
            RegisteredAt = Defaults.RegisteredAtUnixSeconds,
            Gems = 120,
            Items = [new BalanceDataModel { MasterId = 1020001, Quantity = 40 }],
            Characters = [new CharacterDataModel { CharacterId = "trevor-character", MasterCharacterId = 4000101, Level = 70 }],
            QuestChapters = [new QuestChapterDataModel { MasterQuestChapterId = 10001, ClearCount = 1 }],
            InvitedBy = 2,
            HelperUses = [new HelperUseDataModel { Friend = 4, Count = 1 }],
            QuestBattle = new QuestBattleDataModel { MasterQuestChapterId = 10002, CoopRoomId = "old-room" },
            Rankings = [new RankingDataModel { MasterEventId = 123, ReportedUserIds = [1000004] }],
        });
        _client = _context.CreateClient();
    }

    public void Dispose() => _context.Dispose();

    [Fact(DisplayName = "Admin export account should download only the selected player's portable progress")]
    public async Task Test1()
    {
        When("I export Trevor's account");
        var response = await GetAsync(1000006);

        Then("I expect his progress without device identity or source server relationships");
        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        var package = await response.Content.ReadFromJsonAsync<PlayerTransferPackage>(TestContext.Current.CancellationToken);
        package.Should().NotBeNull();
        package!.FormatVersion.Should().Be(1);
        package.SourceUserId.Should().Be(1000006);
        package.PlayerName.Should().Be("Trevor");
        var player = package.Player;
        player.GetProperty("number").GetInt64().Should().Be(0);
        player.GetProperty("version").GetInt64().Should().Be(0);
        player.GetProperty("gems").GetInt32().Should().Be(120);
        player.GetProperty("items")[0].GetProperty("quantity").GetInt32().Should().Be(40);
        player.GetProperty("characters")[0].GetProperty("level").GetInt32().Should().Be(70);
        player.GetProperty("questChapters")[0].GetProperty("clearCount").GetInt32().Should().Be(1);
        player.GetProperty("invitedBy").GetInt64().Should().Be(0);
        player.GetProperty("helperUses").GetArrayLength().Should().Be(0);
        player.GetProperty("questBattle").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        player.GetProperty("rankings")[0].GetProperty("reportedUserIds").GetArrayLength().Should().Be(0);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.Should().NotContain("do-not-export-device-uuid").And.NotContain("do-not-export-device-public-key");
    }

    [Fact(DisplayName = "Admin export account should return not found for an account that does not exist")]
    public async Task Test2()
    {
        Given("the device account is missing");
        _account = null;

        When("I request its export");
        var response = await GetAsync(1000006);

        Then("I expect no transfer package");
        response.ShouldHaveStatusCode(HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Admin export account should require the admin key before reading player data")]
    public async Task Test3()
    {
        When("I request Trevor's export without an admin key");
        var response = await GetAsync(1000006, key: null);

        Then("I expect unauthorized without reading his account");
        response.ShouldHaveStatusCode(HttpStatusCode.Unauthorized);
        _databaseMock.Verify(database => database.GetAccountByNumberAsync(It.IsAny<long>()), Times.Never());
    }

    private async Task<HttpResponseMessage> GetAsync(long userId, string? key = Defaults.AdminKey)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/admin/accounts/{userId}/export");
        if (key is not null)
        {
            request.Headers.Add(AdminHeaders.ApiKey, key);
        }

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
