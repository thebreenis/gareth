using Gareth.Domain.Notices;
using Gareth.Infrastructure.Notices;
using MongoDB.Driver;

namespace Gareth.Api.Tests.Unit.Providers;

public sealed class MongoNoticeStoreTests : IClassFixture<MongoDbContainerFixture>, IAsyncLifetime
{
    private static readonly DateTimeOffset Start = new(2026, 12, 26, 18, 0, 0, TimeSpan.FromHours(2));
    private readonly string _connectionString;
    private readonly MongoNoticeStore _store;

    public MongoNoticeStoreTests(MongoDbContainerFixture mongoDb)
    {
        _connectionString = mongoDb.ConnectionStringFor($"gareth-tests-{Guid.NewGuid():N}");
        _store = new MongoNoticeStore(_connectionString);
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        _store.Dispose();
        using var client = new MongoClient(_connectionString);
        await client.DropDatabaseAsync(MongoUrl.Create(_connectionString).DatabaseName, TestContext.Current.CancellationToken);
    }

    [Fact(DisplayName = "Mongo notice store should keep notices after a restart and enforce UTC schedule boundaries")]
    public async Task Test1()
    {
        Given("an open-ended notice and one with an end, stored out of start-time order");
        var open = new Notice("open", "Open", "<p>Open</p>", Start, null);
        var bounded = new Notice("bounded", "Bounded", "<p>Bounded</p>", Start.AddMinutes(-1), Start.AddMinutes(1));
        await _store.CreateAsync(open, TestContext.Current.CancellationToken);
        await _store.CreateAsync(bounded, TestContext.Current.CancellationToken);

        Given("a new store connects to the same database");
        using var restarted = new MongoNoticeStore(_connectionString);

        When("I list the notices active at the open-ended notice's start");
        var atStart = await restarted.ListActiveAsync(Start, TestContext.Current.CancellationToken);

        Then("I expect persistence, descending order, and inclusive starts but exclusive ends");
        var all = await restarted.ListAsync(TestContext.Current.CancellationToken);
        var before = await restarted.ListActiveAsync(Start.AddMinutes(-1), TestContext.Current.CancellationToken);
        var atEnd = await restarted.ListActiveAsync(Start.AddMinutes(1), TestContext.Current.CancellationToken);
        all.Select(notice => notice.Id).Should().Equal("open", "bounded");
        all[0].StartsAt.Should().Be(Start.ToUniversalTime());
        all[0].EndsAt.Should().BeNull();
        all[1].EndsAt.Should().Be(Start.AddMinutes(1).ToUniversalTime());
        before.Select(notice => notice.Id).Should().Equal("bounded");
        atStart.Select(notice => notice.Id).Should().Equal("open", "bounded");
        atEnd.Select(notice => notice.Id).Should().Equal("open");
    }

    [Fact(DisplayName = "Mongo notice store should replace an existing notice without creating a second one")]
    public async Task Test2()
    {
        Given("a saved notice");
        var original = new Notice("notice-1", "Before", "<p>Before</p>", Start, null);
        await _store.CreateAsync(original, TestContext.Current.CancellationToken);
        var changed = original with
        {
            Title = "After",
            Html = "<p>After</p>",
            EndsAt = Start.AddDays(1),
        };

        When("I replace it");
        var replaced = await _store.ReplaceAsync(changed, TestContext.Current.CancellationToken);

        Then("I expect only the saved notice to change");
        var missing = await _store.ReplaceAsync(changed with { Id = "missing" }, TestContext.Current.CancellationToken);
        replaced.Should().BeTrue();
        missing.Should().BeFalse();
        (await _store.GetAsync(original.Id, TestContext.Current.CancellationToken))
            .Should().BeEquivalentTo(changed with
            {
                StartsAt = changed.StartsAt.ToUniversalTime(),
                EndsAt = changed.EndsAt?.ToUniversalTime(),
            });
        (await _store.GetAsync("missing", TestContext.Current.CancellationToken)).Should().BeNull();
        (await _store.ListAsync(TestContext.Current.CancellationToken)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Mongo notice store should remove a deleted notice's images without removing another notice's images")]
    public async Task Test3()
    {
        Given("two notices with an uploaded image each");
        var first = new Notice("first", "First", "<p>First</p>", Start, null);
        var second = new Notice("second", "Second", "<p>Second</p>", Start, null);
        var firstImage = new NoticeImage("image-1", first.Id, "image/png", [1, 2, 3]);
        var secondImage = new NoticeImage("image-2", second.Id, "image/jpeg", [4, 5, 6]);
        await _store.CreateAsync(first, TestContext.Current.CancellationToken);
        await _store.CreateAsync(second, TestContext.Current.CancellationToken);
        await _store.AddImageAsync(firstImage, TestContext.Current.CancellationToken);
        await _store.AddImageAsync(secondImage, TestContext.Current.CancellationToken);

        Given("the images can be read only through their own notice");
        var ownImage = await _store.GetImageAsync(first.Id, firstImage.Id, TestContext.Current.CancellationToken);
        var foreignImage = await _store.GetImageAsync(second.Id, firstImage.Id, TestContext.Current.CancellationToken);
        var ownIds = await _store.GetImageIdsAsync(first.Id, TestContext.Current.CancellationToken);

        When("I delete the first notice");
        var deleted = await _store.DeleteAsync(first.Id, TestContext.Current.CancellationToken);

        Then("I expect the first image and notice gone while the second pair remains");
        var missing = await _store.DeleteAsync(first.Id, TestContext.Current.CancellationToken);
        ownImage.Should().BeEquivalentTo(firstImage);
        foreignImage.Should().BeNull();
        ownIds.Should().BeEquivalentTo(new[] { firstImage.Id });
        deleted.Should().BeTrue();
        missing.Should().BeFalse();
        (await _store.GetAsync(first.Id, TestContext.Current.CancellationToken)).Should().BeNull();
        (await _store.GetImageAsync(first.Id, firstImage.Id, TestContext.Current.CancellationToken)).Should().BeNull();
        (await _store.GetImageIdsAsync(first.Id, TestContext.Current.CancellationToken)).Should().BeEmpty();
        (await _store.GetAsync(second.Id, TestContext.Current.CancellationToken)).Should().NotBeNull();
        (await _store.GetImageAsync(second.Id, secondImage.Id, TestContext.Current.CancellationToken))
            .Should().BeEquivalentTo(secondImage);
    }
}
