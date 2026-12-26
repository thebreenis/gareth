using Gareth.Domain.Notices;
using Gareth.Infrastructure.Providers.Database;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace Gareth.Infrastructure.Notices;

public sealed class MongoNoticeStore : INoticeRepository, IDisposable
{
    private readonly MongoClient _client;
    private readonly IMongoCollection<NoticeData> _notices;
    private readonly IMongoCollection<NoticeImageData> _images;

    public MongoNoticeStore(string connectionString)
    {
        var url = MongoUrl.Create(connectionString);
        _client = new MongoClient(url);
        var database = _client.GetDatabase(url.DatabaseName ?? MongoGameDatabaseProvider.DefaultDatabaseName);
        _notices = database.GetCollection<NoticeData>("notices");
        _images = database.GetCollection<NoticeImageData>("noticeImages");
    }

    public async Task<IReadOnlyList<Notice>> ListAsync(CancellationToken cancellationToken = default) =>
        (await _notices.Find(FilterDefinition<NoticeData>.Empty)
            .SortByDescending(notice => notice.StartsAtUtc)
            .ToListAsync(cancellationToken))
        .Select(ToRecord).ToList();

    public async Task<IReadOnlyList<Notice>> ListActiveAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        var utc = now.UtcDateTime;
        var notices = await _notices.Find(notice => notice.StartsAtUtc <= utc &&
                (notice.EndsAtUtc == null || notice.EndsAtUtc > utc))
            .SortByDescending(notice => notice.StartsAtUtc)
            .ToListAsync(cancellationToken);
        return notices.Select(ToRecord).ToList();
    }

    public async Task<Notice?> GetAsync(string id, CancellationToken cancellationToken = default) =>
        (await _notices.Find(notice => notice.Id == id).FirstOrDefaultAsync(cancellationToken)) is { } notice
            ? ToRecord(notice)
            : null;

    public Task CreateAsync(Notice notice, CancellationToken cancellationToken = default) =>
        _notices.InsertOneAsync(ToData(notice), cancellationToken: cancellationToken);

    public async Task<bool> ReplaceAsync(Notice notice, CancellationToken cancellationToken = default) =>
        (await _notices.ReplaceOneAsync(current => current.Id == notice.Id, ToData(notice),
            cancellationToken: cancellationToken)).MatchedCount == 1;

    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var deleted = await _notices.DeleteOneAsync(notice => notice.Id == id, cancellationToken);
        if (deleted.DeletedCount == 0)
        {
            return false;
        }

        await _images.DeleteManyAsync(image => image.NoticeId == id, cancellationToken);
        return true;
    }

    public Task AddImageAsync(NoticeImage image, CancellationToken cancellationToken = default) =>
        _images.InsertOneAsync(new NoticeImageData
        {
            Id = image.Id,
            NoticeId = image.NoticeId,
            ContentType = image.ContentType,
            Data = image.Data,
        }, cancellationToken: cancellationToken);

    public async Task<NoticeImage?> GetImageAsync(string noticeId, string imageId, CancellationToken cancellationToken = default) =>
        (await _images.Find(image => image.Id == imageId && image.NoticeId == noticeId)
            .FirstOrDefaultAsync(cancellationToken)) is { } image
            ? new NoticeImage(image.Id, image.NoticeId, image.ContentType, image.Data)
            : null;

    public async Task<IReadOnlySet<string>> GetImageIdsAsync(string noticeId, CancellationToken cancellationToken = default) =>
        (await _images.Find(image => image.NoticeId == noticeId)
            .Project(image => image.Id)
            .ToListAsync(cancellationToken)).ToHashSet(StringComparer.Ordinal);

    public void Dispose() => _client.Dispose();

    private static Notice ToRecord(NoticeData data) => new(
        data.Id,
        data.Title,
        data.Html,
        new DateTimeOffset(DateTime.SpecifyKind(data.StartsAtUtc, DateTimeKind.Utc)),
        data.EndsAtUtc is { } end ? new DateTimeOffset(DateTime.SpecifyKind(end, DateTimeKind.Utc)) : null);

    private static NoticeData ToData(Notice notice) => new()
    {
        Id = notice.Id,
        Title = notice.Title,
        Html = notice.Html,
        StartsAtUtc = notice.StartsAt.UtcDateTime,
        EndsAtUtc = notice.EndsAt?.UtcDateTime,
    };

    private sealed class NoticeData
    {
        [BsonId] public string Id { get; set; } = string.Empty;
        [BsonElement("title")] public string Title { get; set; } = string.Empty;
        [BsonElement("html")] public string Html { get; set; } = string.Empty;
        [BsonElement("startsAtUtc")] public DateTime StartsAtUtc { get; set; }
        [BsonElement("endsAtUtc")] public DateTime? EndsAtUtc { get; set; }
    }

    private sealed class NoticeImageData
    {
        [BsonId] public string Id { get; set; } = string.Empty;
        [BsonElement("noticeId")] public string NoticeId { get; set; } = string.Empty;
        [BsonElement("contentType")] public string ContentType { get; set; } = string.Empty;
        [BsonElement("data")] public byte[] Data { get; set; } = [];
    }
}
