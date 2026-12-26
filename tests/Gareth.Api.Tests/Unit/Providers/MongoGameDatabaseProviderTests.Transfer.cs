using Gareth.Infrastructure.Providers.Database;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Gareth.Api.Tests.Unit.Providers;

public sealed partial class MongoGameDatabaseProviderTests
{
    [Fact(DisplayName = "Mongo game database provider should fully replace a player only at the expected version")]
    public async Task Test56()
    {
        Given("a destination player has an old field and version 4");
        await _database.InsertPlayerIfAbsentAsync(_player with { Version = 4 });
        await PlayersCollection().UpdateOneAsync(
            new BsonDocument("_id", 1L),
            new BsonDocument("$set", new BsonDocument("laterPart", new BsonDocument("old", true))),
            cancellationToken: TestContext.Current.CancellationToken);

        When("I replace that player with an imported save based on version 4");
        var save = await _database.ReplacePlayerIfVersionAsync(
            _player with { Name = "Trevor", Version = 5, Items = [] }, 4);

        Then("I expect the new save and no leftover fields from the destination player");
        save.Should().Be(PlayerSave.Saved);
        var stored = (await _database.GetPlayerByNumberAsync(1))!;
        stored.Name.Should().Be("Trevor");
        stored.Version.Should().Be(5);
        stored.Items.Should().BeEmpty();
        var raw = await PlayersCollection().Find(new BsonDocument("_id", 1L)).FirstAsync(TestContext.Current.CancellationToken);
        raw.Contains("laterPart").Should().BeFalse();
    }

    [Fact(DisplayName = "Mongo game database provider should refuse a player replacement made from a stale version")]
    public async Task Test57()
    {
        Given("the destination player has reached version 5");
        await _database.InsertPlayerIfAbsentAsync(_player with { Version = 5 });

        When("I replace it using version 4");
        var save = await _database.ReplacePlayerIfVersionAsync(_player with { Name = "Trevor", Version = 5 }, 4);

        Then("I expect the original save to remain");
        save.Should().Be(PlayerSave.Conflict);
        (await _database.GetPlayerByNumberAsync(1))!.Name.Should().Be("Quilta");
    }
}
