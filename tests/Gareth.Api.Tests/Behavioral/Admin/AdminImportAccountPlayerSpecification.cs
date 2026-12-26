using System.Net;
using System.Net.Http.Json;
using Gareth.Infrastructure.Providers.Database;
using Gareth.Infrastructure.Providers.Database.DataModels;
using Gareth.Shared;

namespace Gareth.Api.Tests.Behavioral.Admin;

public sealed class AdminImportAccountPlayerSpecification : IDisposable
{
    private readonly BehavioralTestContext<Program> _context = new(WebApplicationFactoryFixture.CommandLineArguments());
    private readonly Mock<IGameDatabaseProvider> _databaseMock;
    private readonly HttpClient _client;
    private readonly AccountDataModel _sourceAccount = new() { Number = 6, Uuid = "source-uuid", DevicePublicKey = "source-key" };
    private AccountDataModel? _targetAccount = new() { Number = 2, Uuid = "target-uuid", DevicePublicKey = "target-key" };
    private readonly PlayerDataModel _source = new()
    {
        Number = 6,
        Name = "Trevor",
        Version = 7,
        RegisteredAt = Defaults.RegisteredAtUnixSeconds,
        Gems = 120,
        Items = [new BalanceDataModel { MasterId = 1020001, Quantity = 40 }],
        Characters = [new CharacterDataModel { CharacterId = "trevor-character", MasterCharacterId = 4000101, Level = 70 }],
        QuestChapters = [new QuestChapterDataModel { MasterQuestChapterId = 10001, ClearCount = 1 }],
        InvitedBy = 3,
        HelperUses = [new HelperUseDataModel { Friend = 4, Count = 1 }],
        QuestBattle = new QuestBattleDataModel { MasterQuestChapterId = 10002, CoopRoomId = "old-room" },
        Rankings = [new RankingDataModel { MasterEventId = 123, ReportedUserIds = [1000004] }],
    };
    private PlayerDataModel _target = new() { Number = 2, Name = "Fresh", Version = 3, RegisteredAt = Defaults.RegisteredAtUnixSeconds };

    public AdminImportAccountPlayerSpecification()
    {
        _databaseMock = _context.Mock<IGameDatabaseProvider>();
        _databaseMock.Setup(database => database.GetAccountByNumberAsync(6)).ReturnsAsync(() => _sourceAccount);
        _databaseMock.Setup(database => database.GetAccountByNumberAsync(2)).ReturnsAsync(() => _targetAccount);
        _databaseMock.Setup(database => database.GetPlayerByNumberAsync(6)).ReturnsAsync(() => _source);
        _databaseMock.Setup(database => database.GetPlayerByNumberAsync(2)).ReturnsAsync(() => _target);
        _databaseMock.Setup(database => database.ReplacePlayerIfVersionAsync(It.IsAny<PlayerDataModel>(), It.IsAny<long>()))
            .Returns((PlayerDataModel saved, long _) =>
            {
                _target = saved;
                return Task.FromResult(PlayerSave.Saved);
            });
        _client = _context.CreateClient();
    }

    public void Dispose() => _context.Dispose();

    [Fact(DisplayName = "Admin import account player should move progress onto an existing device identity without source relationships")]
    public async Task Test1()
    {
        Given("Trevor's exported progress and a fresh account on the destination server");
        var package = await ExportAsync();

        When("I import the package onto the destination account");
        var response = await ImportAsync(new AccountPlayerImportRequest(package, 3));

        Then("I expect his save at the destination number and the device identity unchanged");
        await response.ShouldBeOkWithResponseAsync(new AccountPlayerImportSummary(1000002, "Trevor", 4));
        _target.Number.Should().Be(2);
        _target.Version.Should().Be(4);
        _target.Name.Should().Be("Trevor");
        _target.Gems.Should().Be(120);
        _target.Items.Single().Quantity.Should().Be(40);
        _target.Characters.Single().Level.Should().Be(70);
        _target.QuestChapters.Single().ClearCount.Should().Be(1);
        _target.InvitedBy.Should().Be(0);
        _target.HelperUses.Should().BeEmpty();
        _target.QuestBattle.Should().BeNull();
        _target.Rankings.Single().ReportedUserIds.Should().BeEmpty();
        _source.Number.Should().Be(6);
        _targetAccount!.Uuid.Should().Be("target-uuid");
        _targetAccount.DevicePublicKey.Should().Be("target-key");
        _databaseMock.Verify(database => database.ReplacePlayerIfVersionAsync(It.IsAny<PlayerDataModel>(), 3), Times.Once());
        _databaseMock.Verify(database => database.ReplaceAccountAsync(It.IsAny<AccountDataModel>()), Times.Never());
    }

    [Fact(DisplayName = "Admin import account player should reject a changed destination save")]
    public async Task Test2()
    {
        Given("the dashboard saw destination version 2 before the player continued");
        var package = await ExportAsync();

        When("I import with that stale version");
        var response = await ImportAsync(new AccountPlayerImportRequest(package, 2));

        Then("I expect a conflict and no replacement");
        response.ShouldHaveStatusCode(HttpStatusCode.Conflict);
        _target.Name.Should().Be("Fresh");
        _databaseMock.Verify(database => database.ReplacePlayerIfVersionAsync(It.IsAny<PlayerDataModel>(), It.IsAny<long>()), Times.Never());
    }

    [Fact(DisplayName = "Admin import account player should reject a concurrent destination save")]
    public async Task Test3()
    {
        Given("another request wins the atomic version check during import");
        var package = await ExportAsync();
        _databaseMock.Setup(database => database.ReplacePlayerIfVersionAsync(It.IsAny<PlayerDataModel>(), 3))
            .ReturnsAsync(PlayerSave.Conflict);

        When("I import the exported progress");
        var response = await ImportAsync(new AccountPlayerImportRequest(package, 3));

        Then("I expect a conflict without replacing the player");
        response.ShouldHaveStatusCode(HttpStatusCode.Conflict);
        _target.Name.Should().Be("Fresh");
    }

    [Fact(DisplayName = "Admin import account player should reject an altered transfer file before saving")]
    public async Task Test4()
    {
        Given("the export's checksum has been altered");
        var package = (await ExportAsync()) with { Sha256 = "bad-checksum" };

        When("I submit that file");
        var response = await ImportAsync(new AccountPlayerImportRequest(package, 3));

        Then("I expect a bad request and no replacement");
        await response.ShouldBeTheFollowingServiceExceptionBadRequestAsync(
            "AccountTransferInvalid",
            "This player transfer file is invalid or incompatible with this version of Gareth.",
            "The transfer file's player checksum does not match its contents.");
        _databaseMock.Verify(database => database.ReplacePlayerIfVersionAsync(It.IsAny<PlayerDataModel>(), It.IsAny<long>()), Times.Never());
    }

    [Fact(DisplayName = "Admin import account player should reject an incompatible transfer format")]
    public async Task Test5()
    {
        Given("the file names a future transfer format");
        var package = (await ExportAsync()) with { FormatVersion = 2 };

        When("I submit the unsupported file");
        var response = await ImportAsync(new AccountPlayerImportRequest(package, 3));

        Then("I expect a bad request and no replacement");
        await response.ShouldBeTheFollowingServiceExceptionBadRequestAsync(
            "AccountTransferInvalid",
            "This player transfer file is invalid or incompatible with this version of Gareth.",
            "Expected a Gareth player transfer file with format version 1 and a nonnegative target version.");
        _databaseMock.Verify(database => database.ReplacePlayerIfVersionAsync(It.IsAny<PlayerDataModel>(), It.IsAny<long>()), Times.Never());
    }

    [Fact(DisplayName = "Admin import account player should return not found when the destination device account is missing")]
    public async Task Test6()
    {
        Given("the target account was removed before import");
        var package = await ExportAsync();
        _targetAccount = null;

        When("I import onto that user id");
        var response = await ImportAsync(new AccountPlayerImportRequest(package, 3));

        Then("I expect not found without replacing a player");
        response.ShouldHaveStatusCode(HttpStatusCode.NotFound);
        _databaseMock.Verify(database => database.ReplacePlayerIfVersionAsync(It.IsAny<PlayerDataModel>(), It.IsAny<long>()), Times.Never());
    }

    [Fact(DisplayName = "Admin import account player should require the admin key before reading either account")]
    public async Task Test7()
    {
        Given("a valid player transfer package");
        var package = await ExportAsync();
        _databaseMock.Invocations.Clear();

        When("I import without an admin key");
        var response = await ImportAsync(new AccountPlayerImportRequest(package, 3), key: null);

        Then("I expect unauthorized and no database reads or writes");
        response.ShouldHaveStatusCode(HttpStatusCode.Unauthorized);
        _databaseMock.Verify(database => database.GetAccountByNumberAsync(It.IsAny<long>()), Times.Never());
        _databaseMock.Verify(database => database.ReplacePlayerIfVersionAsync(It.IsAny<PlayerDataModel>(), It.IsAny<long>()), Times.Never());
    }

    private async Task<PlayerTransferPackage> ExportAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/admin/accounts/1000006/export");
        request.Headers.Add(AdminHeaders.ApiKey, Defaults.AdminKey);
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<PlayerTransferPackage>(TestContext.Current.CancellationToken))!;
    }

    private async Task<HttpResponseMessage> ImportAsync(AccountPlayerImportRequest change, string? key = Defaults.AdminKey)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/admin/accounts/1000002/import")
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
