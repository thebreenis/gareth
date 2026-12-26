using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using Gareth.Infrastructure.Providers.Database.DataModels;
using MongoDB.Driver;

namespace Gareth.Infrastructure.Providers.Database;

internal sealed class MongoGameDatabaseProvider : IGameDatabaseProvider, IDisposable
{
    public const string DefaultDatabaseName = "gareth";
    public const string AccountsCollectionName = "accounts";
    public const string PlayersCollectionName = "players";
    public const string CountersCollectionName = "counters";
    public const string AccountNumberCounterId = "accountNumber";
    public const string SettingsCollectionName = "settings";
    public const string CalendarSettingId = "calendar";
    public const string UuidIndexName = "uuid_unique";
    public const string DataTransfersCollectionName = "transfers";
    public const string TransferCodeIndexName = "code_unique";
    public const string TransferTokenIndexName = "token";
    public const string FriendshipsCollectionName = "friendships";
    public const string FriendshipPairIndexName = "pair_unique";
    public const string FriendshipApplicantIndexName = "applicant";
    public const string FriendshipTargetIndexName = "target";
    public const string CoopRoomsCollectionName = "coopRooms";
    public const string CoopRoomNumberIndexName = "number_unique";
    public const string CoopRoomListIndexName = "chapter_status_checkedIn";
    public const string CoopRoomHostIndexName = "host";

    private const int OpenCoopRoomStatus = 1;
    private const int ClosedCoopRoomStatus = 3;

    private const string RankOrderField = "rankOrder";
    private const string LastSeenField = "lastSeen";
    private const string AccountsField = "accounts";

    private static readonly string[] CardMembers =
    [
        nameof(PlayerDataModel.Name),
        nameof(PlayerDataModel.FavoriteMasterCharacterId),
        nameof(PlayerDataModel.RankExp),
        nameof(PlayerDataModel.RankLevel),
        nameof(PlayerDataModel.RegisteredAt),
        nameof(PlayerDataModel.MissionsSeenAt),
        nameof(PlayerDataModel.Parties),
        nameof(PlayerDataModel.SelectedPartyId),
    ];

    private static readonly string[] HelperMembers =
    [
        nameof(PlayerDataModel.Name),
        nameof(PlayerDataModel.Comment),
        nameof(PlayerDataModel.Gender),
        nameof(PlayerDataModel.FavoriteMasterCharacterId),
        nameof(PlayerDataModel.Region),
        nameof(PlayerDataModel.RankExp),
        nameof(PlayerDataModel.RankLevel),
        nameof(PlayerDataModel.RegisteredAt),
        nameof(PlayerDataModel.Stamina),
        nameof(PlayerDataModel.EventStamina),
        nameof(PlayerDataModel.SelectedPartyId),
        nameof(PlayerDataModel.SelectedMultiPartyId),
        nameof(PlayerDataModel.SupportSlots),
        nameof(PlayerDataModel.Characters),
        nameof(PlayerDataModel.CharacterSequence),
        nameof(PlayerDataModel.StarterCharacters),
        nameof(PlayerDataModel.CompanionMasterCharacterId),
        nameof(PlayerDataModel.ManaBoards),
        nameof(PlayerDataModel.Weapons),
        nameof(PlayerDataModel.Equipments),
        nameof(PlayerDataModel.EquipmentSequence),
        nameof(PlayerDataModel.MemoryGems),
        nameof(PlayerDataModel.MemoryGemSequence),
    ];

    private static readonly string[] HelperUseMembers =
    [
        nameof(PlayerDataModel.Region),
        nameof(PlayerDataModel.HelperUses),
    ];

    private readonly MongoClient _client;
    private readonly IMongoCollection<AccountDataModel> _accounts;
    private readonly IMongoCollection<PlayerDataModel> _players;
    private readonly IMongoCollection<CounterDataModel> _counters;
    private readonly IMongoCollection<CalendarDataModel> _settings;
    private readonly IMongoCollection<DataTransferDataModel> _transfers;
    private readonly IMongoCollection<FriendshipDataModel> _friendships;
    private readonly IMongoCollection<CoopRoomDataModel> _coopRooms;

    public MongoGameDatabaseProvider(string connectionString)
    {
        MongoMappings.EnsureRegistered();

        var url = MongoUrl.Create(connectionString);
        _client = new MongoClient(url);

        var database = _client.GetDatabase(url.DatabaseName ?? DefaultDatabaseName);
        _accounts = database.GetCollection<AccountDataModel>(AccountsCollectionName);
        _players = database.GetCollection<PlayerDataModel>(PlayersCollectionName);
        _counters = database.GetCollection<CounterDataModel>(CountersCollectionName);
        _settings = database.GetCollection<CalendarDataModel>(SettingsCollectionName);
        _transfers = database.GetCollection<DataTransferDataModel>(DataTransfersCollectionName);
        _friendships = database.GetCollection<FriendshipDataModel>(FriendshipsCollectionName);
        _coopRooms = database.GetCollection<CoopRoomDataModel>(CoopRoomsCollectionName);
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _accounts.Indexes.CreateOneAsync(
            new CreateIndexModel<AccountDataModel>(
                Builders<AccountDataModel>.IndexKeys.Ascending(account => account.Uuid),
                new CreateIndexOptions { Unique = true, Name = UuidIndexName }),
            cancellationToken: cancellationToken);
        await _transfers.Indexes.CreateManyAsync(
            [
                new CreateIndexModel<DataTransferDataModel>(
                    Builders<DataTransferDataModel>.IndexKeys.Ascending(transfer => transfer.Code),
                    new CreateIndexOptions { Unique = true, Name = TransferCodeIndexName }),
                new CreateIndexModel<DataTransferDataModel>(
                    Builders<DataTransferDataModel>.IndexKeys.Ascending(transfer => transfer.Token),
                    new CreateIndexOptions { Name = TransferTokenIndexName }),
            ],
            cancellationToken);
        await _friendships.Indexes.CreateManyAsync(
            [
                new CreateIndexModel<FriendshipDataModel>(
                    Builders<FriendshipDataModel>.IndexKeys.Ascending(friendship => friendship.Pair),
                    new CreateIndexOptions { Unique = true, Name = FriendshipPairIndexName }),
                new CreateIndexModel<FriendshipDataModel>(
                    Builders<FriendshipDataModel>.IndexKeys.Ascending(friendship => friendship.Applicant),
                    new CreateIndexOptions { Name = FriendshipApplicantIndexName }),
                new CreateIndexModel<FriendshipDataModel>(
                    Builders<FriendshipDataModel>.IndexKeys.Ascending(friendship => friendship.Target),
                    new CreateIndexOptions { Name = FriendshipTargetIndexName }),
            ],
            cancellationToken);
        await _coopRooms.Indexes.CreateManyAsync(
            [
                new CreateIndexModel<CoopRoomDataModel>(
                    Builders<CoopRoomDataModel>.IndexKeys.Ascending(room => room.Number),
                    new CreateIndexOptions { Unique = true, Name = CoopRoomNumberIndexName }),
                new CreateIndexModel<CoopRoomDataModel>(
                    Builders<CoopRoomDataModel>.IndexKeys
                        .Ascending(room => room.MasterQuestChapterId)
                        .Ascending(room => room.Status)
                        .Descending(room => room.CheckedInAt),
                    new CreateIndexOptions { Name = CoopRoomListIndexName }),
                new CreateIndexModel<CoopRoomDataModel>(
                    Builders<CoopRoomDataModel>.IndexKeys.Ascending(room => room.Host.Number),
                    new CreateIndexOptions { Name = CoopRoomHostIndexName }),
            ],
            cancellationToken);
    }

    public async Task<long> NextAccountNumberAsync()
    {
        var counter = await _counters.FindOneAndUpdateAsync(
            Builders<CounterDataModel>.Filter.Eq(counter => counter.Id, AccountNumberCounterId),
            Builders<CounterDataModel>.Update.Inc(counter => counter.Sequence, 1),
            new FindOneAndUpdateOptions<CounterDataModel>
            {
                IsUpsert = true,
                ReturnDocument = ReturnDocument.After,
            });

        return counter.Sequence;
    }

    public Task SetAccountNumberFloorAsync(long number) => _counters.UpdateOneAsync(
        Builders<CounterDataModel>.Filter.Eq(counter => counter.Id, AccountNumberCounterId),
        Builders<CounterDataModel>.Update.Max(counter => counter.Sequence, number),
        new UpdateOptions { IsUpsert = true });

    public Task InsertAccountAsync(AccountDataModel account) => _accounts.InsertOneAsync(account);

    public async Task MoveAccountAsync(long from, AccountDataModel account)
    {
        await _accounts.DeleteOneAsync(existing => existing.Number == from);
        await _accounts.InsertOneAsync(account);
    }

    public Task ReplaceAccountAsync(AccountDataModel account) => _accounts.ReplaceOneAsync(
        existing => existing.Number == account.Number,
        account,
        new ReplaceOptions { IsUpsert = true });

    public async Task<DataTransferDataModel?> GetDataTransferByNumberAsync(long number) =>
        await _transfers.Find(transfer => transfer.Number == number).FirstOrDefaultAsync();

    public async Task<DataTransferDataModel?> GetDataTransferByCodeAsync(string code) =>
        await _transfers.Find(transfer => transfer.Code == code).FirstOrDefaultAsync();

    public async Task<DataTransferDataModel?> GetDataTransferByTokenAsync(string token) =>
        await _transfers.Find(transfer => transfer.Token == token).FirstOrDefaultAsync();

    public Task SaveDataTransferAsync(DataTransferDataModel transfer) => _transfers.ReplaceOneAsync(
        existing => existing.Number == transfer.Number,
        transfer,
        new ReplaceOptions { IsUpsert = true });

    public Task DeleteDataTransferAsync(long number) => _transfers.DeleteOneAsync(transfer => transfer.Number == number);

    public async Task<AccountDataModel?> GetAccountByUuidAsync(string uuid) =>
        await _accounts.Find(account => account.Uuid == uuid).FirstOrDefaultAsync();

    public async Task<AccountDataModel?> GetAccountByNumberAsync(long number) =>
        await _accounts.Find(account => account.Number == number).FirstOrDefaultAsync();

    public Task<List<AccountDataModel>> ListAccountsAsync() =>
        _accounts.Find(FilterDefinition<AccountDataModel>.Empty).SortBy(account => account.Number).ToListAsync();

    public async Task<int> CountAccountsAsync() =>
        (int)await _accounts.CountDocumentsAsync(FilterDefinition<AccountDataModel>.Empty);

    public async Task<bool> InsertPlayerIfAbsentAsync(PlayerDataModel player)
    {
        try
        {
            await _players.InsertOneAsync(player);

            return true;
        }
        catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    public async Task<PlayerDataModel?> GetPlayerByNumberAsync(long number) =>
        await _players.Find(player => player.Number == number).FirstOrDefaultAsync();

    public async Task<PlayerSave> UpdatePlayerAsync(PlayerDataModel player)
    {
        var filter = Builders<PlayerDataModel>.Filter;
        var sameVersion = player.Version == 0
            ? filter.Or(filter.Eq(existing => existing.Version, 0), filter.Exists(existing => existing.Version, false))
            : filter.Eq(existing => existing.Version, player.Version);
        var fields = (player with { Version = player.Version + 1 }).ToBsonDocument();
        fields.Remove("_id");
        var result = await _players.UpdateOneAsync(
            filter.And(filter.Eq(existing => existing.Number, player.Number), sameVersion),
            new BsonDocument("$set", fields));

        return result.MatchedCount == 1 ? PlayerSave.Saved : PlayerSave.Conflict;
    }

    public async Task<PlayerSave> ReplacePlayerIfVersionAsync(PlayerDataModel player, long expectedVersion)
    {
        var filter = Builders<PlayerDataModel>.Filter;
        var sameVersion = expectedVersion == 0
            ? filter.Or(filter.Eq(existing => existing.Version, 0), filter.Exists(existing => existing.Version, false))
            : filter.Eq(existing => existing.Version, expectedVersion);
        var result = await _players.ReplaceOneAsync(
            filter.And(filter.Eq(existing => existing.Number, player.Number), sameVersion),
            player);

        return result.MatchedCount == 1 ? PlayerSave.Saved : PlayerSave.Conflict;
    }

    public Task<List<PlayerDataModel>> ListPlayerNamesAsync() =>
        _players.Find(FilterDefinition<PlayerDataModel>.Empty)
            .Project<PlayerDataModel>(Builders<PlayerDataModel>.Projection.Include(player => player.Name))
            .SortBy(player => player.Number)
            .ToListAsync();

    public Task<List<PlayerDataModel>> ListInviteesAsync(long inviter) =>
        _players
            .Find(Builders<PlayerDataModel>.Filter.Eq(player => player.InvitedBy, inviter))
            .Project<PlayerDataModel>(Builders<PlayerDataModel>.Projection.Include(player => player.QuestChapters))
            .SortBy(player => player.Number)
            .ToListAsync();

    public Task<List<PlayerDataModel>> ListRankedPlayersAsync(long masterEventId)
    {
        var ranked = Builders<RankingDataModel>.Filter.And(
            Builders<RankingDataModel>.Filter.Eq(ranking => ranking.MasterEventId, masterEventId),
            Builders<RankingDataModel>.Filter.Ne(ranking => ranking.Best, null));

        return _players
            .Find(Builders<PlayerDataModel>.Filter.ElemMatch(player => player.Rankings, ranked))
            .Project<PlayerDataModel>(Builders<PlayerDataModel>.Projection
                .Include(player => player.Name)
                .Include(player => player.FavoriteMasterCharacterId)
                .Include(player => player.RankExp)
                .Include(player => player.RankLevel)
                .Include(player => player.RegisteredAt)
                .ElemMatch(player => player.Rankings, ranked))
            .SortBy(player => player.Number)
            .ToListAsync();
    }

    public Task<List<PlayerDataModel>> ListPlayerCardsAsync(IReadOnlyCollection<long> numbers) =>
        WithAccount(_players
                .Aggregate()
                .Match(Builders<PlayerDataModel>.Filter.In(player => player.Number, numbers)))
            .Sort(new BsonDocument("_id", 1))
            .Project<PlayerDataModel>(ProjectionOf(CardMembers))
            .ToListAsync();

    public Task<List<PlayerDataModel>> ListSuggestedPlayerCardsAsync(IReadOnlyCollection<long> excluded, int? nearRank, int limit)
    {
        var rankLevel = new BsonDocument("$max", new BsonArray { new BsonDocument("$ifNull", new BsonArray { ElementOf(nameof(PlayerDataModel.RankLevel)), 1 }), 1 });
        var rankOrder = nearRank is { } rank
            ? new BsonDocument("$abs", new BsonDocument("$subtract", new BsonArray { rankLevel, rank }))
            : new BsonDocument("$subtract", new BsonArray { 0, rankLevel });
        var lastSeen = new BsonDocument("$ifNull", new BsonArray
        {
            ElementOf(nameof(PlayerDataModel.MissionsSeenAt)),
            ElementOf(nameof(PlayerDataModel.RegisteredAt)),
        });

        return WithAccount(_players
                .Aggregate()
                .Match(Builders<PlayerDataModel>.Filter.And(
                    Builders<PlayerDataModel>.Filter.Nin(player => player.Number, excluded),
                    Builders<PlayerDataModel>.Filter.Gt(player => player.Name, string.Empty))))
            .AppendStage<BsonDocument>(new BsonDocument("$addFields", new BsonDocument
            {
                { RankOrderField, rankOrder },
                { LastSeenField, lastSeen },
            }))
            .Sort(new BsonDocument
            {
                { RankOrderField, 1 },
                { LastSeenField, -1 },
                { "_id", 1 },
            })
            .Limit(limit)
            .Project<PlayerDataModel>(ProjectionOf(CardMembers))
            .ToListAsync();
    }

    public Task<List<PlayerDataModel>> ListFriendHelpersAsync(IReadOnlyCollection<long> numbers) =>
        _players
            .Find(Builders<PlayerDataModel>.Filter.In(player => player.Number, numbers))
            .Project<PlayerDataModel>(ProjectionOf(HelperMembers))
            .SortBy(player => player.Number)
            .ToListAsync();

    public async Task<PlayerDataModel?> GetHelperUsesAsync(long number) =>
        await _players
            .Find(player => player.Number == number)
            .Project<PlayerDataModel>(ProjectionOf(HelperUseMembers))
            .FirstOrDefaultAsync();

    public Task<List<FriendshipDataModel>> ListFriendshipsAsync(long number) =>
        _friendships
            .Find(Builders<FriendshipDataModel>.Filter.Or(
                Builders<FriendshipDataModel>.Filter.Eq(friendship => friendship.Applicant, number),
                Builders<FriendshipDataModel>.Filter.Eq(friendship => friendship.Target, number)))
            .SortBy(friendship => friendship.AppliedAt)
            .ToListAsync();

    public async Task<bool> InsertFriendshipAsync(FriendshipDataModel friendship)
    {
        try
        {
            await _friendships.InsertOneAsync(friendship);

            return true;
        }
        catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    public async Task<bool> ApproveFriendshipAsync(string id, long approvedAt) =>
        (await _friendships.UpdateOneAsync(
            Builders<FriendshipDataModel>.Filter.And(
                Builders<FriendshipDataModel>.Filter.Eq(friendship => friendship.Id, id),
                Builders<FriendshipDataModel>.Filter.Eq(friendship => friendship.ApprovedAt, null)),
            Builders<FriendshipDataModel>.Update.Set(friendship => friendship.ApprovedAt, approvedAt))).ModifiedCount == 1;

    public async Task<bool> DeleteFriendshipAsync(string id) =>
        (await _friendships.DeleteOneAsync(friendship => friendship.Id == id)).DeletedCount == 1;

    public Task DeleteFriendshipsOfAsync(long number) =>
        _friendships.DeleteManyAsync(Builders<FriendshipDataModel>.Filter.Or(
            Builders<FriendshipDataModel>.Filter.Eq(friendship => friendship.Applicant, number),
            Builders<FriendshipDataModel>.Filter.Eq(friendship => friendship.Target, number)));

    public async Task<bool> InsertCoopRoomAsync(CoopRoomDataModel room)
    {
        try
        {
            await _coopRooms.InsertOneAsync(room);

            return true;
        }
        catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    public async Task<CoopRoomDataModel?> GetCoopRoomAsync(string id) =>
        await _coopRooms.Find(room => room.Id == id).FirstOrDefaultAsync();

    public async Task<CoopRoomDataModel?> GetCoopRoomByNumberAsync(int number) =>
        await _coopRooms.Find(room => room.Number == number).FirstOrDefaultAsync();

    public Task<List<CoopRoomDataModel>> ListOpenCoopRoomsAsync(long? masterQuestChapterId, long checkedInSince, int limit) =>
        _coopRooms
            .Find(room => (masterQuestChapterId == null || room.MasterQuestChapterId == masterQuestChapterId)
                && room.Status == OpenCoopRoomStatus
                && room.CheckedInAt >= checkedInSince)
            .SortByDescending(room => room.CheckedInAt)
            .Limit(limit)
            .ToListAsync();

    public Task ReplaceCoopRoomAsync(CoopRoomDataModel room) =>
        _coopRooms.ReplaceOneAsync(stored => stored.Id == room.Id, room);

    public Task CloseCoopRoomsHostedByAsync(long host) =>
        _coopRooms.UpdateManyAsync(
            room => room.Host.Number == host && room.Status != ClosedCoopRoomStatus,
            Builders<CoopRoomDataModel>.Update.Set(room => room.Status, ClosedCoopRoomStatus));

    public Task DeleteCoopRoomsCheckedInBeforeAsync(long checkedInBefore) =>
        _coopRooms.DeleteManyAsync(room => room.CheckedInAt < checkedInBefore);

    public async Task<CalendarDataModel?> GetCalendarAsync() =>
        await _settings.Find(calendar => calendar.Id == CalendarSettingId).FirstOrDefaultAsync();

    public Task SaveCalendarAsync(CalendarDataModel calendar) => _settings.ReplaceOneAsync(
        stored => stored.Id == CalendarSettingId,
        calendar with { Id = CalendarSettingId },
        new ReplaceOptions { IsUpsert = true });

    public void Dispose() => _client.Dispose();

    private static IAggregateFluent<BsonDocument> WithAccount(IAggregateFluent<PlayerDataModel> players) => players
        .AppendStage<BsonDocument>(new BsonDocument("$lookup", new BsonDocument
        {
            { "from", AccountsCollectionName },
            { "localField", "_id" },
            { "foreignField", "_id" },
            { "as", AccountsField },
        }))
        .Match(new BsonDocument(AccountsField, new BsonDocument("$ne", new BsonArray())));

    private static string ElementOf(string memberName) => "$" + ElementNameOf(memberName);

    private static string ElementNameOf(string memberName) =>
        BsonClassMap.LookupClassMap(typeof(PlayerDataModel)).GetMemberMap(memberName).ElementName;

    private static BsonDocument ProjectionOf(IEnumerable<string> memberNames) =>
        new(memberNames.Select(memberName => new BsonElement(ElementNameOf(memberName), 1)));
}
